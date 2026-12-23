using System;
using System.Collections.Generic;
using System.Linq;
using DLS.Description;
using DLS.Game;
using DLS.Simulation;
using Seb.Helpers;
using Seb.Types;
using Seb.Vis;
using Seb.Vis.Text.Rendering;
using Seb.Vis.UI;
using UnityEngine;
using static DLS.Graphics.DrawSettings;
using ChipTypeHelper = DLS.Description.ChipTypeHelper;

namespace DLS.Graphics
{
	public static class DevSceneDrawer
	{
		public static readonly Color HeldInputCol = new(1, 0.55f, 0.1f);
		const float HeldInputRingWidth = 0.05f;

		public const int DisplayOffState = 0;
		public const int DisplayOnState = 1;
		public const int DisplayHighlightState = 2;
		const float SevenSegmentHeightAspect = 1.75f;
		static readonly Color SelectedPinCol = new(1, 0.8f, 0.2f);

		static readonly string[] BitNumbers = Enumerable.Range(0, PinState.MaxBitCount).Select(i => i.ToString()).ToArray();
		static readonly Color UnnamedBitCol = new(1, 1, 1, 0.4f);

		static readonly List<WireInstance> orderedWires = new();
		static readonly Comparison<WireInstance> WireComparison = WireOrderCompare;

		// State
		static ChipInteractionController controller;
		static bool playerControlsInputs;
		static bool fadeSmallText;
		static SignalNames signalNames; // (null when not drawing the active scene)
		static Bounds2D visibleWorldBounds;
		static Vector2? sidewaysDisplayCentre; // if this is set, then displays are drawn turned by 90 degrees around this point
		static List<WireCrossings.Hop> wireHops; // places where the wire that's currently being drawn goes over others (null if none)

		public static void DrawActiveScene()
		{
			signalNames = Project.ActiveProject.ViewedChip.SignalNames;
			PanelParts.BeginFrame();
			fadeSmallText = true;
			DrawActiveSceneElements();
			fadeSmallText = false;
			signalNames = null;
		}

		static void DrawActiveSceneElements()
		{
			WorldDrawer.DrawGridIfActive(ActiveTheme.GridCol);

			controller = Project.ActiveProject.controller;
			playerControlsInputs = !Project.ActiveProject.IsLookingInside;

			TraceHighlight.Update(Project.ActiveProject);
			NoteDrawer.DrawNotes(controller);
			DrawWires();
			DrawWireEditPoints(controller.wireToEdit);
			DrawWireLabels();

			// Draw dev pins and subchips (non-selected only)
			DrawMoveableElements(false);

			if (controller.IsMovingSelection) DrawAllPinNamesAndChipLabels(); // Draw labels under moving elements

			// Draw selected items on top
			Draw.StartLayer(Vector2.zero, 1, false);
			DrawMoveableElements(true);

			if (!controller.IsMovingSelection) DrawAllPinNamesAndChipLabels();
			TraceHighlight.DrawDimmedParts(controller.ActiveDevChip);

			if (InteractionState.PinUnderMouse != null && controller.HasControl && !controller.IsMovingSelection && !controller.IsCreatingSelectionBox)
			{
				DrawPin(InteractionState.PinUnderMouse);
			}

			if (controller.IsCreatingMultipleWires) DrawMultipleWiresPreview();
			FindHighlight.Draw();
			FaultsPanel.DrawMarkers(controller.ActiveDevChip);
			CompareOverlay.DrawMarkers(Project.ActiveProject);

			// Draw selection box
			if (controller.IsCreatingSelectionBox)
			{
				Draw.Quad(controller.SelectionBoxCentre, controller.SelectionBoxSize, ActiveTheme.SelectionBoxCol);
			}
		}

		static void DrawWires()
		{
			DevChipInstance chip = controller.ActiveDevChip;

			// Create list of wires sorted by draw order
			orderedWires.Clear();
			orderedWires.AddRange(chip.Wires);
			if (controller.WireToPlace != null && !controller.IsCreatingMultipleWires) orderedWires.Add(controller.WireToPlace);

			foreach (WireInstance wire in orderedWires)
			{
				wire.drawOrder = WireDrawOrder(wire);
			}

			orderedWires.Sort(WireComparison);

			bool haveWiresMoved = WireCrossings.Update(chip);
			WireLabels.Update(chip, haveWiresMoved);

			Vector2 viewSize = new Vector2(InputHelper.WorldCam.aspect, 1) * (InputHelper.WorldCam.orthographicSize * 2);
			visibleWorldBounds = Bounds2D.CreateFromCentreAndSize(InputHelper.WorldCam.transform.position, viewSize + Vector2.one);

			// Don't bother with the crossings if they'd be too small to see
			const float minRadiusInPixels = 2;
			bool drawCrossings = !Project.ActiveProject.description.Prefs_PlainWireCrossings && WireCrossings.HopRadius * PixelsPerUnit > minRadiusInPixels;

			// Draw
			foreach (WireInstance wire in orderedWires)
			{
				if (drawCrossings)
				{
					wireHops = WireCrossings.GetHops(wire);
					DrawGapsAroundWire(wire);
				}

				TraceHighlight.DrawGlowUnder(wire);
				DrawWire(wire);
				wireHops = null;
			}

			foreach (WireInstance wire in chip.Wires)
			{
				DrawWireJoints(wire);
			}

			foreach (WireInstance wire in controller.DuplicatedWires)
			{
				DrawWire(wire);
			}
		}

		// While connecting multiple pins at once, show which of them belong together
		static void DrawMultipleWiresPreview()
		{
			const float thickness = 0.03f;
			List<(PinInstance from, PinInstance to)> connections = controller.GetMultipleWireConnections();

			foreach (PinInstance pin in controller.SelectedPins)
			{
				(PinInstance from, PinInstance to) connection = connections.Find(c => c.from == pin);

				if (connection.to != null)
				{
					Draw.Line(pin.GetWorldPos(), connection.to.GetWorldPos(), thickness, SelectedPinCol);
					Draw.Point(connection.to.GetWorldPos(), PinRadius, SelectedPinCol);
				}
				else if (connections.Count == 0)
				{
					// Not over another pin yet
					Vector2 offset = pin.GetWorldPos() - controller.WireToPlace.FirstPin.GetWorldPos();
					Draw.Line(pin.GetWorldPos(), InputHelper.MousePosWorld + offset, thickness, new Color(SelectedPinCol.r, SelectedPinCol.g, SelectedPinCol.b, 0.4f));
				}
			}
		}

		static float PixelsPerUnit => Screen.height / (InputHelper.WorldCam.orthographicSize * 2);

		static float GetTotalWireWidth(WireInstance wire) => WireLayoutHelper.GetTotalWidth(wire.bitCount);

		// Cut off all wires going underneath this one a little bit before they get there
		static void DrawGapsAroundWire(WireInstance wire)
		{
			List<WireCrossings.Crossing> crossings = WireCrossings.GetGaps(wire);
			if (crossings == null) return;

			const float gap = 0.05f;
			float halfWidth = GetTotalWireWidth(wire) / 2 + gap;

			foreach (WireCrossings.Crossing crossing in crossings)
			{
				if (!visibleWorldBounds.PointInBounds(crossing.Point)) continue;

				// (if not at a right angle, then the wire underneath takes up more space)
				float cos = Mathf.Abs(Vector2.Dot(crossing.UnderDir, crossing.OverDir));
				float sin = Mathf.Sqrt(Mathf.Max(0.01f, 1 - cos * cos));
				float halfLength = (GetTotalWireWidth(crossing.Under) / 2 + halfWidth * cos) / sin + 0.01f;

				Vector2 size = new(halfLength * 2, halfWidth * 2);
				bool isHorizontal = Mathf.Abs(crossing.OverDir.y) < 0.001f;
				bool isVertical = Mathf.Abs(crossing.OverDir.x) < 0.001f;

				if (isHorizontal) Draw.Quad(crossing.Point, size, ActiveTheme.BackgroundCol);
				else if (isVertical) Draw.Quad(crossing.Point, new Vector2(size.y, size.x), ActiveTheme.BackgroundCol);
				else
				{
					// (two triangles, since quads can't be rotated)
					Vector2 along = crossing.OverDir * halfLength;
					Vector2 across = new Vector2(-crossing.OverDir.y, crossing.OverDir.x) * halfWidth;
					Draw.Triangle(crossing.Point - along - across, crossing.Point - along + across, crossing.Point + along + across, ActiveTheme.BackgroundCol);
					Draw.Triangle(crossing.Point - along - across, crossing.Point + along + across, crossing.Point + along - across, ActiveTheme.BackgroundCol);
				}
			}
		}

		// Draw dots where this wire is connected to other wires
		static void DrawWireJoints(WireInstance wire)
		{
			if (wire.SourceConnectionInfo.IsConnectedAtWire) DrawJoint(wire.GetWirePoint(0));
			if (wire.TargetConnectionInfo.IsConnectedAtWire) DrawJoint(wire.GetWirePoint(wire.WirePointCount - 1));

			void DrawJoint(Vector2 pos)
			{
				if (!visibleWorldBounds.PointInBounds(pos)) return;

				if (wire.bitCount == PinBitCount.Bit1)
				{
					Draw.Point(pos, 0.08f, wire.GetColour(0));
				}
				else
				{
					Draw.Point(pos, 0.11f, Color.black);
					Draw.Point(pos, 0.07f, Color.white);
				}
			}
		}

		static void DrawWireLabels()
		{
			float valueAlpha = GetSmallTextAlpha(FontSizeWireLabel);
			bool showValues = !Project.ActiveProject.description.Prefs_HideWireValues && valueAlpha > 0;
			if (WireLabels.All.Count == 0) return;

			Draw.StartLayer(Vector2.zero, 1, false);

			foreach (WireLabels.Label label in WireLabels.All)
			{
				string name = label.Wire.Name;
				bool hasValue = label.HasValue && showValues;
				if ((name == null && !hasValue) || !visibleWorldBounds.PointInBounds(label.Position)) continue;

				float length = WireLabels.GetLabelLength(label.Wire, hasValue);
				Vector2 size = new(length, FontSizeWireLabel + 0.04f);
				float alpha = name == null ? valueAlpha : 1;
				Draw.Quad(label.Position, label.IsVertical ? new Vector2(size.y, size.x) : size, new Color(0.06f, 0.06f, 0.06f, 0.9f * alpha));

				// (vertical text is read from bottom to top)
				Vector2 dir = label.IsVertical ? Vector2.up : Vector2.right;
				Vector2 offset = dir * (length / 2 - WireLabels.Padding);

				if (name != null) DrawLabelText(name, label.Position - offset, Anchor.TextCentreLeft, Color.white, label.IsVertical);
				if (hasValue) DrawLabelText(WireInfo.GetHexString(label.Wire.SignalState, label.Wire.bitCount), label.Position + offset, Anchor.TextCentreRight, new Color(1, 0.8f, 0.2f, valueAlpha), label.IsVertical);
			}

			Draw.StartLayer(Vector2.zero, 1, false);

			static void DrawLabelText(string text, Vector2 pos, Anchor anchor, Color col, bool isVertical)
			{
				if (isVertical) Draw.TextVertical(FontBold, text, FontSizeWireLabel, pos, anchor, col);
				else Draw.Text(FontBold, text, FontSizeWireLabel, pos, anchor, col);
			}
		}

		static void DrawAllPinNamesAndChipLabels()
		{
			DevChipInstance chip = Project.ActiveProject.controller.ActiveDevChip;
			Draw.StartLayer(Vector2.zero, 1, false);

			// -- Draw names of all pins (when mode is set to always). Also draw decimal displays for multi-bit pins --
			chip.UpdatePinNumbers();
			bool drawAllDevPinLabels = Project.ActiveProject.AlwaysDrawDevPinLabels;
			bool drawAllSubchipPinNames = Project.ActiveProject.AlwaysDrawSubChipPinNames;

			foreach (IMoveable element in chip.Elements)
			{
				if (element is DevPinInstance devPin)
				{
					if (drawAllDevPinLabels) DrawPinTag(devPin.Pin);
					if (devPin.BitCount != PinBitCount.Bit1) DrawPinDecValue(devPin);
				}
				else if (element is SubChipInstance subchip)
				{
					// (if names are printed on the chip itself then there's no need to display them again)
					if (drawAllSubchipPinNames && !subchip.HasPrintedPinNames)
					{
						foreach (PinInstance subChipPin in subchip.AllPins)
						{
							DrawPinLabel(subChipPin);
						}
					}

					DrawSubChipLabel(subchip);
				}
			}

			// Names of bits that are displayed in two rows don't fit next to them, so show the one under the mouse instead
			if (controller.CanInteractWithPin && InteractionState.ElementUnderMouse == null) DrawNameOfBitUnderMouse(chip);

			// -- Draw name of pin under mouse (when mode is set to hover) --
			fadeSmallText = false;
			if (InteractionState.ElementUnderMouse is PinInstance highlightedPin && controller.CanInteractWithPin)
			{
				bool drawHighlightedPinName = false;
				drawHighlightedPinName |= highlightedPin.parent is SubChipInstance { HasPrintedPinNames: false } && Project.ActiveProject.description.Prefs_ChipPinNamesDisplayMode == PreferencesMenu.DisplayMode_OnHover;
				bool drawHighlightedPinTag = highlightedPin.parent is DevPinInstance && Project.ActiveProject.description.Prefs_MainPinLabelsDisplayMode == PreferencesMenu.DisplayMode_OnHover;

				// If player has written something about this pin, show that as well
				string notes = highlightedPin.Notes;

				if (!string.IsNullOrEmpty(notes))
				{
					Draw.StartLayer(Vector2.zero, 1, false);
					DrawPinNotes(highlightedPin, notes);
				}
				else if (drawHighlightedPinName)
				{
					Draw.StartLayer(Vector2.zero, 1, false);
					DrawPinLabel(highlightedPin);
				}
				else if (drawHighlightedPinTag)
				{
					Draw.StartLayer(Vector2.zero, 1, false);
					DrawPinTag(highlightedPin);
				}
			}

			fadeSmallText = true;
		}

		static void DrawNameOfBitUnderMouse(DevChipInstance chip)
		{
			foreach (IMoveable element in chip.Elements)
			{
				if (element is not DevPinInstance { IsTall: false } devPin) continue;
				int bitIndex = devPin.GetBitAt(InputHelper.MousePosWorld);
				if (bitIndex == -1) continue;

				string name = signalNames.GetBitName(devPin, bitIndex) ?? "BIT " + bitIndex;
				Vector2 size = Draw.CalculateTextBoundsSize(name, FontSizePinLabel, FontBold) + LabelBackgroundPadding;
				Vector2 centre = new(devPin.GetBitPosition(bitIndex).x, devPin.BoundingBox.Top + size.y / 2 + 0.05f);
				Draw.StartLayer(Vector2.zero, 1, false);
				Draw.Quad(centre, size, new Color(0, 0, 0, 0.9f));
				Draw.Text(FontBold, name, FontSizePinLabel, centre, Anchor.TextCentre, Color.white);
				return;
			}
		}

		// Small text isn't readable anymore when zoomed out, and only makes everything look cluttered. So, it fades away.
		static float GetSmallTextAlpha(float fontSize)
		{
			const float hiddenSize = 5;
			const float fullyVisibleSize = 8;
			if (!fadeSmallText) return 1;

			float sizeInPixels = fontSize * PixelsPerUnit;
			return Mathf.InverseLerp(hiddenSize, fullyVisibleSize, sizeInPixels);
		}

		static Color FadeSmall(Color col, float fontSize) => new(col.r, col.g, col.b, col.a * GetSmallTextAlpha(fontSize));

		// Draw text that fades away when zooming out, and which is shrunk to fit if there's a limited amount of space for it
		static void DrawSmallText(string text, float fontSize, Vector2 pos, Anchor anchor, Color col, bool isVertical = false, float maxLength = float.MaxValue)
		{
			if (string.IsNullOrWhiteSpace(text)) return;

			if (maxLength != float.MaxValue)
			{
				float length = Draw.CalculateTextBoundsSize(text, fontSize, FontBold).x;
				if (length > maxLength) fontSize *= maxLength / length;
			}

			col = FadeSmall(col, fontSize);
			if (col.a <= 0) return;

			if (isVertical) Draw.TextVertical(FontBold, text, fontSize, pos, anchor, col);
			else Draw.Text(FontBold, text, fontSize, pos, anchor, col);
		}

		// Draw all moveable elements (either non-selected only, or selected only)
		static void DrawMoveableElements(bool drawSelectedOnly)
		{
			DevChipInstance chip = controller.ActiveDevChip;
			List<IMoveable> elements = drawSelectedOnly ? controller.SelectedElements : chip.Elements;
			bool allValidPlacement = true;

			foreach (IMoveable element in elements)
			{
				if (element.IsSelected == drawSelectedOnly)
				{
					switch (element)
					{
						case DevPinInstance pin:
							DrawDevPin(pin);
							break;
						case SubChipInstance subchip:
						{
							DrawSubChip(subchip);
							break;
						}
					}
				}

				allValidPlacement &= element.IsValidMovePos;
			}

			// -- Draw selection boxes and subchip displays -- (start new layer to draw above chip names)
			Draw.StartLayer(Vector2.zero, 1, false);

			foreach (IMoveable element in elements)
			{
				if (element.IsSelected == drawSelectedOnly)
				{
					// Draw displays
					if (element is SubChipInstance subchip)
					{
						// Get sim representation of this subchip (note: if the subchip has not yet been placed, this will be null)
						SimChip sim = chip.SimChip.TryGetSubChipFromID(subchip.ID).chip;
						DrawSubchipDisplays(subchip, sim);
					}

					if (element.IsSelected && element is not NoteInstance)
					{
						Color boxCol = ActiveTheme.SelectionBoxCol;
						if (controller.IsMovingSelection)
						{
							if (!element.IsValidMovePos) boxCol = ActiveTheme.SelectionBoxInvalidCol;
							else if (!allValidPlacement) boxCol = ActiveTheme.SelectionBoxOtherIsInvaldCol;
							else boxCol = ActiveTheme.SelectionBoxMovingCol;
						}

						Draw.Quad(element.SelectionBoundingBox.Centre, element.SelectionBoundingBox.Size, boxCol);
					}
				}
			}
		}

		public static void DrawPinLabel(PinInstance pin)
		{
			string text = pin.Name;
			if (string.IsNullOrWhiteSpace(text)) return;

			const float offset = PinRadius + 0.05f;
			FontType font = FontBold;

			Vector2 size = Draw.CalculateTextBoundsSize(text, FontSizePinLabel, font) + LabelBackgroundPadding;
			Vector2 centre = pin.GetWorldPos() + pin.ForwardDir * (size.x / 2 + offset);
			if (GetSmallTextAlpha(FontSizePinLabel) <= 0) return;

			Draw.Quad(centre, pin.IsOnVerticalEdge ? size : new Vector2(size.y, size.x), FadeSmall(ActiveTheme.PinLabelCol, FontSizePinLabel));
			DrawSmallText(text, FontSizePinLabel, centre, Anchor.TextFirstLineCentre, Color.white, !pin.IsOnVerticalEdge);
		}

		// Draw the number and name of a pin belonging to the chip that's being edited.
		// This goes on the outside (behind the handle of an input/output pin, or off the edge of a chip that's being customized) so that it doesn't cover up any wires.
		public static void DrawPinTag(PinInstance pin, bool includeName = true)
		{
			(Vector2 start, Vector2 dir) = GetPinTagStart(pin);
			float numberLength = CalculatePinTagTextLength(pin.NumberLabel, PinTagNumberFontSize);
			float nameLength = includeName ? CalculatePinTagTextLength(pin.Name, FontSizePinLabel) : 0;
			if (numberLength + nameLength == 0 || GetSmallTextAlpha(FontSizePinLabel) <= 0) return;

			Bounds2D bounds = GetPinTagBounds(pin, includeName);
			Draw.Quad(bounds.Centre, bounds.Size, FadeSmall(ActiveTheme.PinLabelCol, FontSizePinLabel));

			// Number is always closest to the pin
			bool isHorizontal = dir.x != 0;
			Anchor anchor = dir.x + dir.y > 0 ? Anchor.TextCentreLeft : Anchor.TextCentreRight;
			Vector2 pos = start + dir * (LabelBackgroundPadding.x / 2);

			DrawTagText(pin.NumberLabel, numberLength, PinTagNumberFontSize, ActiveTheme.PinTagNumberCol);
			DrawTagText(pin.Name, nameLength, FontSizePinLabel, Color.white);

			void DrawTagText(string text, float length, float fontSize, Color col)
			{
				if (length == 0) return;
				DrawSmallText(text, fontSize, pos, anchor, col, !isHorizontal);
				pos += dir * (length + PinTagSpacing);
			}
		}

		public static Bounds2D GetPinTagBounds(PinInstance pin, bool includeName = true)
		{
			(Vector2 start, Vector2 dir) = GetPinTagStart(pin);
			float numberLength = CalculatePinTagTextLength(pin.NumberLabel, PinTagNumberFontSize);
			float nameLength = includeName ? CalculatePinTagTextLength(pin.Name, FontSizePinLabel) : 0;

			float spacing = numberLength > 0 && nameLength > 0 ? PinTagSpacing : 0;
			float length = numberLength + nameLength + spacing + LabelBackgroundPadding.x;
			float thickness = pin.parent is DevPinInstance ? FontSizePinLabel + 0.1f : GridSize * 2 - 0.02f; // (must fit next to neighbouring pins on a chip)

			Vector2 size = dir.x != 0 ? new Vector2(length, thickness) : new Vector2(thickness, length);
			return Bounds2D.CreateFromCentreAndSize(start + dir * (length / 2), size);
		}

		static (Vector2 start, Vector2 dir) GetPinTagStart(PinInstance pin)
		{
			const float offset = 0.05f;
			if (pin.parent is DevPinInstance devPin) return (devPin.HandlePosition - devPin.faceDir * (DevPinHandleWidth / 2 + offset), -devPin.faceDir);
			return (pin.GetWorldPos() + pin.ForwardDir * (PinRadius + offset), pin.ForwardDir);
		}

		static float CalculatePinTagTextLength(string text, float fontSize) => string.IsNullOrWhiteSpace(text) ? 0 : Draw.CalculateTextBoundsSize(text, fontSize, FontBold).x;

		// Draw box next to pin containing its name, along with the player's notes about it
		static void DrawPinNotes(PinInstance pin, string notes)
		{
			const float offset = PinRadius + 0.05f;
			const float lineSpacing = 0.05f;
			const int maxCharsPerLine = 30;

			string text = UI.LineBreakByCharCount(notes, maxCharsPerLine).TrimEnd();
			Vector2 nameSize = string.IsNullOrWhiteSpace(pin.Name) ? Vector2.zero : Draw.CalculateTextBoundsSize(pin.Name, FontSizePinLabel, FontBold) + Vector2.up * lineSpacing;
			Vector2 textSize = Draw.CalculateTextBoundsSize(text, FontSizeOnChipPinLabel, FontRegular);

			Vector2 size = new Vector2(Mathf.Max(nameSize.x, textSize.x), nameSize.y + textSize.y) + LabelBackgroundPadding * 1.5f;
			Vector2 centre = pin.GetWorldPos() + Vector2.Scale(pin.ForwardDir, size / 2 + Vector2.one * offset);

			// Keep inside of the screen
			Camera cam = InputHelper.WorldCam;
			Vector2 maxOffset = Vector2.Max(Vector2.zero, new Vector2(cam.orthographicSize * cam.aspect, cam.orthographicSize) - size / 2);
			Vector2 camPos = cam.transform.position;
			centre = camPos + Vector2.Max(-maxOffset, Vector2.Min(maxOffset, centre - camPos));

			Vector2 textTopLeft = centre + new Vector2(-size.x, size.y) / 2 + new Vector2(LabelBackgroundPadding.x, -LabelBackgroundPadding.y) * 0.75f;
			Draw.Quad(centre, size, new Color(0, 0, 0, 0.9f));
			Draw.Text(FontBold, pin.Name, FontSizePinLabel, textTopLeft, Anchor.TopLeft, Color.white);
			Draw.Text(FontRegular, text, FontSizeOnChipPinLabel, textTopLeft + Vector2.down * nameSize.y, Anchor.TopLeft, new Color(0.8f, 0.8f, 0.8f));
		}

		// Draw names (and optionally numbers) of pins inside the body of the chip, right next to each pin
		static void DrawOnChipPinLabels(SubChipInstance chip, Color col)
		{
			Color numberCol = new(col.r, col.g, col.b, 0.6f);

			foreach (PinInstance pin in chip.AllPins)
			{
				// Inner edge of chip body at the location of this pin
				Vector2 edge = pin.GetWorldPos() - pin.ForwardDir * (ChipOutlineWidth / 2 - SubChipPinInset);
				Vector2 pos = edge - pin.ForwardDir * OnChipPinLabelPadding;

				// Text starts at the edge for pins on the left/bottom, and ends at the edge for pins on the right/top
				Anchor anchor = pin.Side is PinSide.Left or PinSide.Bottom ? Anchor.TextCentreLeft : Anchor.TextCentreRight;

				if (chip.HasPrintedPinNumbers) DrawLabel(pin.NumberLabel, FontSizePinNumber, pos, numberCol);
				DrawLabel(pin.PrintedName, FontSizeOnChipPinLabel, pos - pin.ForwardDir * chip.LabelInsets.NumberColumn, col);

				void DrawLabel(string text, float fontSize, Vector2 labelPos, Color labelCol)
				{
					DrawSmallText(text, fontSize, labelPos, anchor, labelCol, !pin.IsOnVerticalEdge);
				}
			}
		}

		// Legs of splitters and mergers are labelled with the signals that they carry, or otherwise simply with the number of the bit
		static void DrawConversionChipLabels(SubChipInstance chip, Color col)
		{
			PinInstance[] legs = SignalNames.GetLegs(chip);
			float nameLength = chip.Description.Size.x * 0.56f;
			bool isVertical = !legs[0].IsOnVerticalEdge;

			for (int i = 0; i < legs.Length; i++)
			{
				PinInstance leg = legs[i];
				Vector2 pos = leg.GetWorldPos() - leg.ForwardDir * (ChipOutlineWidth / 2 - SubChipPinInset + OnChipPinLabelPadding);
				Anchor anchor = leg.Side is PinSide.Left or PinSide.Bottom ? Anchor.TextCentreLeft : Anchor.TextCentreRight;

				string name = signalNames?.GetLegName(leg);
				Color nameCol = col;

				if (name == null)
				{
					int lowestBit = SignalNames.GetLowestBitOfLeg(legs, i);
					name = leg.bitCount == PinBitCount.Bit1 ? BitNumbers[lowestBit] : $"{lowestBit + (int)leg.bitCount - 1}-{lowestBit}";
					nameCol = UnnamedBitCol;
				}

				DrawSmallText(name, FontSizeOnChipPinLabel, pos, anchor, nameCol, isVertical, nameLength);
			}

			// Name of the chip goes on the other side ("8-1BIT" is shortened to "8-1")
			string chipName = chip.Description.Name.Replace("BIT", string.Empty);
			float edgeDst = Mathf.Max(chip.Description.Size.x * 0.21f, Draw.CalculateTextBoundsSize(chipName, FontSizePinLabel, FontBold).x / 2 + OnChipPinLabelPadding * 2);
			Vector2 namePos = chip.Position - legs[0].ForwardDir * (chip.Description.Size.x / 2 - edgeDst);
			if (isVertical) Draw.TextVertical(FontBold, chipName, FontSizePinLabel, namePos, Anchor.TextCentre, col);
			else Draw.Text(FontBold, chipName, FontSizePinLabel, namePos, Anchor.TextCentre, col);
		}

		public static void DrawSubChipLabel(SubChipInstance chip)
		{
			string text = chip.Label;
			if (string.IsNullOrWhiteSpace(text)) return;

			const float offsetY = 0.2f;
			FontType font = FontBold;

			Vector2 size = Draw.CalculateTextBoundsSize(text, FontSizePinLabel, font) + LabelBackgroundPadding;
			Vector2 centre = chip.Position + Vector2.down * (chip.Size.y / 2 + offsetY);

			Draw.Quad(centre, size, ActiveTheme.PinLabelCol);
			Draw.Text(font, text, FontSizePinLabel, centre, Anchor.TextFirstLineCentre, Color.white);
		}

		public static void DrawPinDecValue(DevPinInstance pin)
		{
			if (pin.pinValueDisplayMode == PinValueDisplayMode.Off) return;

			int charCount;

			if (!pin.IsValueKnown)
			{
				pin.decimalDisplayCharBuffer[0] = '?';
				charCount = 1;
			}
			else if (pin.pinValueDisplayMode != PinValueDisplayMode.HEX)
			{
				charCount = StringHelper.CreateIntegerStringNonAlloc(pin.decimalDisplayCharBuffer, pin.GetStateDecimalDisplayValue());
			}

			else
			{
				charCount = StringHelper.CreateHexStringNonAlloc(pin.decimalDisplayCharBuffer, (int)pin.GetStateDecimalDisplayValue());
			}

			FontType font = FontBold;
			Bounds2D parentBounds = pin.BoundingBox;
			const float offsetY = 0.225f;
			float centreX = pin.StateDisplayPosition.x;
			Vector2 labelSize = new(pin.IsTall ? 0.7f : pin.StateGridSize.x, 0.2f);
			if (pin.IsTall) centreX = (pin.HandlePosition.x + pin.PinPosition.x) / 2;

			Vector2 labelCentre = new(centreX, parentBounds.Bottom + labelSize.y / 2 - offsetY);

			Draw.Quad(labelCentre, labelSize, FadeSmall(new Color(0, 0, 0, 0.17f), FontSizePinLabel));
			Draw.Text(font, pin.decimalDisplayCharBuffer, charCount, FontSizePinLabel, labelCentre, Anchor.TextFirstLineCentre, FadeSmall(Color.white, FontSizePinLabel));
		}

		static Color GetChipOutlineCol(Color chipCol) => ColHelper.GetValue_HSV(chipCol) < 0.075f ? ColHelper.Brighten(chipCol, 0.15f) : ColHelper.Darken(chipCol, 0.15f);

		static Color GetChipDisplayBorderCol(Color chipCol)
		{
			const float a = -0.13f;
			bool useBlackText = ColHelper.ShouldUseBlackText(chipCol);
			return useBlackText ? ColHelper.Darken(chipCol, a) : ColHelper.Brighten(chipCol, a);
		}

		public static void DrawSubChip(SubChipInstance subchip)
		{
			ChipDescription desc = subchip.Description;
			Color chipCol = desc.Colour;
			Vector2 pos = subchip.Position;
			Vector2 size = subchip.Size;
			bool isKeyChip = subchip.ChipType == ChipType.Key;

			if (isKeyChip)
			{
				// Key changes colour when pressed down
				if (PinState.FirstBitHigh(subchip.OutputPins[0].State)) chipCol = Color.white;
			}

			Color outlineCol = GetChipOutlineCol(chipCol);
			bool useBlackText = ColHelper.ShouldUseBlackText(chipCol);

			Color nameTextCol = useBlackText ? Color.black : Color.white;
			bool hasOnChipPinLabels = subchip.HasPrintedPinNames;

			bool isSymbol = desc.Shape != ChipShape.Box;
			if (isSymbol) GateSymbol.DrawLines(subchip);

			// Draw pins
			for (int i = 0; i < subchip.AllPins.Length; i++)
			{
				// Hide input pin on bus origin chips, since player connects to the bus wire instead (input pin is only used behind the scenes)
				if (i == 0 && ChipTypeHelper.IsBusOriginType(subchip.Description.ChipType)) continue;

				DrawPin(subchip.AllPins[i]);
				if (subchip.AllPins[i].IsMarkedUnused) DrawUnusedPinMark(subchip.AllPins[i]);
			}


			// Draw outline and body
			if (isSymbol) GateSymbol.DrawBody(subchip, chipCol, outlineCol);
			else
			{
				Draw.Quad(pos, size + Vector2.one * ChipOutlineWidth, outlineCol);
				Draw.Quad(pos, size, chipCol);
			}

			// Mouse over detection
			if (InputHelper.MouseInsideBounds_World(pos, size))
			{
				// If mouse is over one of this chip's pins, then prioritize keeping the pin highlighted (so interaction is not too fiddly)
				if (InteractionState.PinUnderMouse == null || InteractionState.PinUnderMouse.parent != subchip)
				{
					InteractionState.NotifyElementUnderMouse(subchip);
				}
			}

			if (isSymbol) return;

			// Draw pin names
			if (ChipTypeHelper.IsConversionType(subchip.ChipType))
			{
				DrawConversionChipLabels(subchip, nameTextCol);
				return;
			}

			if (hasOnChipPinLabels) DrawOnChipPinLabels(subchip, nameTextCol);

			// Draw name
			if (isKeyChip || desc.NameLocation != NameDisplayLocation.Hidden)
			{
				// Region of chip that is not taken up by pin names
				PinLayoutHelper.LabelInsets insets = subchip.LabelInsets;
				Vector2 nameRegionCentre = pos + new Vector2(insets.Left - insets.Right, insets.Bottom - insets.Top) / 2;
				Vector2 nameRegionSize = subchip.Size - new Vector2(insets.Left + insets.Right, insets.Bottom + insets.Top);

				// Display on single line if name fits comfortably, otherwise use 'formatted' version (split across multiple lines)
				string displayName = isKeyChip ? subchip.activationKeyString : subchip.MultiLineName;
				if (ChipTypeHelper.IsConstantType(subchip.ChipType)) displayName = subchip.ChipType == ChipType.Constant_1 ? "1" : "0";
				else if (Draw.CalculateTextBoundsSize(subchip.Description.Name, FontSizeChipName, FontBold).x < nameRegionSize.x - PinRadius * 2.5f)
				{
					displayName = subchip.Description.Name;
				}

				// Use vertical text if the chip is turned sideways and has become too narrow for its name
				bool nameCentre = desc.NameLocation == NameDisplayLocation.Centre || isKeyChip;
				bool isVertical = false;

				if (subchip.Orientation.IsSideways)
				{
					Vector2 nameSize = CalculateChipNameBounds(displayName);
					isVertical = !nameCentre || nameSize.x > nameRegionSize.x || nameSize.y > nameRegionSize.y;
					if (isVertical) displayName = displayName == subchip.MultiLineName ? desc.Name : displayName;
				}

				Anchor textAnchor = nameCentre ? Anchor.TextCentre : Anchor.CentreTop;
				Vector2 textPos = nameCentre ? nameRegionCentre : nameRegionCentre + Vector2.up * (nameRegionSize.y / 2 - GridSize / 2);
				bool isTopTurned = !nameCentre && subchip.Orientation.Turns != 0;

				if (isTopTurned)
				{
					// The top of the chip is on a different side now
					Vector2 topDir = subchip.Orientation.Apply(Vector2.up);
					float textHeight = CalculateChipNameBounds(displayName).y;
					float distance = Mathf.Abs(Vector2.Dot(nameRegionSize, topDir)) / 2 - GridSize / 2 - textHeight / 2;
					textAnchor = Anchor.TextCentre;
					textPos = nameRegionCentre + topDir * distance;

					if (!hasOnChipPinLabels)
					{
						float edgeDistance = Mathf.Abs(Vector2.Dot(size, topDir)) / 2;
						float bandWidth = (edgeDistance - Vector2.Dot(textPos - pos, topDir)) * 2;
						Vector2 bandSize = topDir.x != 0 ? new Vector2(bandWidth, size.y) : new Vector2(size.x, bandWidth);
						Draw.Quad(pos + topDir * (edgeDistance - bandWidth / 2), bandSize, GetChipDisplayBorderCol(chipCol));
					}
				}

				// Draw background band behind text if placed at top (so it doesn't look out of place..)
				if (desc.NameLocation == NameDisplayLocation.Top && !hasOnChipPinLabels && !isTopTurned)
				{
					Color bgBandCol = GetChipDisplayBorderCol(chipCol);
					Vector2 topLeft = pos + new Vector2(-size.x / 2, size.y / 2);
					TextRenderer.BoundingBox textBounds = Draw.CalculateTextBounds(displayName, FontBold, FontSizeChipName, textPos, textAnchor);
					float h = (topLeft.y - textBounds.Centre.y) * 2;

					Vector2 s = new(size.x, h);
					Vector2 c = topLeft + new Vector2(s.x, -s.y) / 2;
					Draw.Quad(c, s, bgBandCol);
				}

				// Names of built-in chips may have to be shrunk to make space for the names of their pins (others are always large enough)
				float fontSize = FontSizeChipName;
				float maxNameWidth = (isVertical ? nameRegionSize.y : nameRegionSize.x) - 0.06f;
				string setting = BuiltinSettingText.Get(subchip);
				bool isSettingBelowName = setting != null && Mathf.Min(size.x, size.y) < GridSize * 4;
				if (isSettingBelowName) fontSize = FontSizeOnChipPinLabel;

				if (subchip.ChipType != ChipType.Custom)
				{
					float nameWidth = Draw.CalculateTextBoundsSize(displayName, fontSize, FontBold, ChipNameLineSpacing).x;
					if (nameWidth > maxNameWidth) fontSize *= maxNameWidth / nameWidth;
				}

				if (isSettingBelowName)
				{
					Vector2 textUpDir = isVertical ? Vector2.left : Vector2.up;
					float textSpace = isVertical ? size.x : size.y;
					textPos += textUpDir * (textSpace * 0.17f);
					DrawSmallText(setting, FontSizeChipSetting, textPos - textUpDir * (textSpace * 0.4f), Anchor.TextCentre, ActiveTheme.PinTagNumberCol, isVertical, maxNameWidth);
				}
				else if (setting != null)
				{
					DrawSmallText(setting, FontSizeChipSetting, pos + Vector2.down * (size.y / 2 - GridSize), Anchor.TextCentre, ActiveTheme.PinTagNumberCol, false, size.x - GridSize);
				}

				if (isVertical) Draw.TextVertical(FontBold, displayName, fontSize, textPos, Anchor.TextCentre, nameTextCol);
				else Draw.Text(FontBold, displayName, fontSize, textPos, textAnchor, nameTextCol, ChipNameLineSpacing);
			}
		}

		public static void DrawSubchipDisplays(SubChipInstance subchip, SimChip sim = null, bool outOfBoundsDisplay = false)
		{
			if (subchip.Displays.Count == 0) return;
			Bounds2D subchipMask = Bounds2D.CreateFromCentreAndSize(subchip.Position, subchip.Size);

			Span<Bounds2D> allBounds = outOfBoundsDisplay ? stackalloc Bounds2D[subchip.Displays.Count] : null;

			(Vector2 displayOffset, float displayScale) = GetBuiltinDisplayTransform(subchip);

			// When a chip is turned or mirrored, the displays move along as a group, but stay readable (either upright, or from bottom to top)
			if (!subchip.Orientation.IsDefault)
			{
				Bounds2D group = Bounds2D.CreateEmpty();
				foreach (DisplayInstance display in subchip.Displays) group = Bounds2D.Grow(group, CalculateDisplayBounds(display, displayOffset, displayScale));
				Vector2 groupCentre = subchip.Orientation.Apply(group.Centre);
				displayOffset += groupCentre - group.Centre;
				if (subchip.Orientation.IsSideways) sidewaysDisplayCentre = subchip.Position + groupCentre;
			}

			using (Draw.BeginMaskScope(subchipMask.Min, subchipMask.Max))
			{
				// Draw displays
				for (int i = 0; i < subchip.Displays.Count; i++)
				{
					DisplayInstance display = subchip.Displays[i];
					Bounds2D bounds = DrawDisplayWithBackground(display, subchip.Position + displayOffset, subchip, sim, displayScale);
					if (outOfBoundsDisplay) allBounds[i] = bounds;
				}
			}

			sidewaysDisplayCentre = null;

			if (outOfBoundsDisplay)
			{
				Color outOfBoundsCol = new(1, 0, 0, 0.24f);
				Bounds2D maskBounds = Bounds2D.CreateFromCentreAndSize(subchip.Position, subchip.Size);

				foreach (Bounds2D bounds in allBounds)
				{
					if (bounds.EntirelyInside(maskBounds)) continue;
					Draw.Quad(bounds.Centre, bounds.Size, outOfBoundsCol);
				}
			}
		}

		// The display of a built-in chip is moved to the side (and made smaller if necessary) to make space for the names of the pins.
		// Note: this is not part of its description, because that would affect all chips which have this display on them as well.
		static (Vector2 offset, float scale) GetBuiltinDisplayTransform(SubChipInstance subchip)
		{
			if (subchip.ChipType == ChipType.Custom || !subchip.HasPrintedPinNames || subchip.Displays.Count == 0) return (Vector2.zero, 1);

			const float border = GridSize * 0.5f;
			float left = Mathf.Max(border, subchip.UnturnedLabelInsets.Left);
			float right = Mathf.Max(border, subchip.UnturnedLabelInsets.Right);
			float scale = Mathf.Min(1, (subchip.Description.Size.x - left - right) / subchip.Displays[0].Desc.Scale);
			return (Vector2.right * ((left - right) / 2), scale);
		}

		static Bounds2D CalculateDisplayBounds(DisplayInstance display, Vector2 posParent, float parentScale)
		{
			Vector2 pos = posParent + display.Desc.Position * parentScale;
			float scale = display.Desc.Scale * parentScale;

			if (display.DisplayType is ChipType.Custom)
			{
				Bounds2D bounds = Bounds2D.CreateEmpty();
				foreach (DisplayInstance child in display.ChildDisplays) bounds = Bounds2D.Grow(bounds, CalculateDisplayBounds(child, pos, scale));
				return bounds;
			}

			float height = display.DisplayType switch
			{
				ChipType.SevenSegmentDisplay => SevenSegmentHeightAspect,
				ChipType.HexDisplay => HexDisplayHeightAspect,
				_ => PanelParts.Aspect(display.DisplayType)
			};
			return Bounds2D.CreateFromCentreAndSize(pos, new Vector2(scale, scale * height));
		}

		// ---- Drawing of displays that may be turned sideways ----
		static Vector2 TurnDisplayPoint(Vector2 point)
		{
			if (sidewaysDisplayCentre == null) return point;
			Vector2 offset = point - sidewaysDisplayCentre.Value;
			return sidewaysDisplayCentre.Value + new Vector2(-offset.y, offset.x);
		}

		static Vector2 TurnDisplaySize(Vector2 size) => sidewaysDisplayCentre == null ? size : new Vector2(size.y, size.x);
		static Bounds2D CreateDisplayBounds(Vector2 centre, Vector2 size) => Bounds2D.CreateFromCentreAndSize(TurnDisplayPoint(centre), TurnDisplaySize(size));
		static void DrawDisplayQuad(Vector2 centre, Vector2 size, Color col) => Draw.Quad(TurnDisplayPoint(centre), TurnDisplaySize(size), col);
		static void DrawDisplayDiamond(Vector2 centre, Vector2 size, Color col) => Draw.Diamond(TurnDisplayPoint(centre), TurnDisplaySize(size), col);

		public static Bounds2D DrawDisplayWithBackground(DisplayInstance display, Vector2 pos, SubChipInstance rootChip, SimChip sim = null, float scale = 1)
		{
			Color borderCol = GetChipDisplayBorderCol(rootChip.Description.Colour);

			Draw.ID displayBorderID = Draw.ReserveQuad();
			Draw.ID displayBackingID = Draw.ReserveQuad();


			Bounds2D bounds = DrawDisplay(display, pos, scale, rootChip, sim);

			// Border colour around display
			Draw.ModifyQuad(displayBorderID, bounds.Centre, bounds.Size + Vector2.one * 0.03f, borderCol);
			// Black background behind display to fill any gaps
			Draw.ModifyQuad(displayBackingID, bounds.Centre, bounds.Size, Color.black);

			return bounds;
		}

		public static Bounds2D DrawDisplay(DisplayInstance display, Vector2 posParent, float parentScale, SubChipInstance rootChip, SimChip sim = null)
		{
			Bounds2D bounds = Bounds2D.CreateEmpty();

			Vector2 posLocal = display.Desc.Position;
			Vector2 posWorld = posParent + posLocal * parentScale;
			float scaleWorld = display.Desc.Scale * parentScale;

			// Right after a chip has been replaced, the simulation might still have the old one for a moment
			if (display.DisplayType is not ChipType.Custom && sim?.ChipType != display.DisplayType) sim = null;

			if (display.DisplayType is ChipType.Custom)
			{
				sim = sim?.TryGetSubChipFromID(display.Desc.SubChipID).chip;

				foreach (DisplayInstance child in display.ChildDisplays)
				{
					Bounds2D childBounds = DrawDisplay(child, posWorld, scaleWorld, rootChip, sim);
					bounds = Bounds2D.Grow(bounds, childBounds);
				}
			}
			else if (display.DisplayType is ChipType.SevenSegmentDisplay)
			{
				bool simActive = sim != null;
				// if this is the builtin 7Seg, highlight segments when mouse is over corresponding pin
				bool hoverActive = rootChip.ChipType == ChipType.SevenSegmentDisplay;
				PinInstance pin = InteractionState.PinUnderMouse;
				int colOffset = simActive && sim.InputPins[7].FirstBitHigh ? 3 : 0;

				int A = (simActive && sim.InputPins[0].FirstBitHigh ? DisplayOnState : hoverActive && pin == rootChip.AllPins[0] ? DisplayHighlightState : DisplayOffState) + colOffset;
				int B = (simActive && sim.InputPins[1].FirstBitHigh ? DisplayOnState : hoverActive && pin == rootChip.AllPins[1] ? DisplayHighlightState : DisplayOffState) + colOffset;
				int C = (simActive && sim.InputPins[2].FirstBitHigh ? DisplayOnState : hoverActive && pin == rootChip.AllPins[2] ? DisplayHighlightState : DisplayOffState) + colOffset;
				int D = (simActive && sim.InputPins[3].FirstBitHigh ? DisplayOnState : hoverActive && pin == rootChip.AllPins[3] ? DisplayHighlightState : DisplayOffState) + colOffset;
				int E = (simActive && sim.InputPins[4].FirstBitHigh ? DisplayOnState : hoverActive && pin == rootChip.AllPins[4] ? DisplayHighlightState : DisplayOffState) + colOffset;
				int F = (simActive && sim.InputPins[5].FirstBitHigh ? DisplayOnState : hoverActive && pin == rootChip.AllPins[5] ? DisplayHighlightState : DisplayOffState) + colOffset;
				int G = (simActive && sim.InputPins[6].FirstBitHigh ? DisplayOnState : hoverActive && pin == rootChip.AllPins[6] ? DisplayHighlightState : DisplayOffState) + colOffset;
				bounds = DrawDisplay_SevenSegment(posWorld, scaleWorld, A, B, C, D, E, F, G);
			}
			else if (display.DisplayType == ChipType.HexDisplay)
			{
				bounds = DrawDisplay_Hex(posWorld, scaleWorld, sim);
			}
			else if (display.DisplayType == ChipType.DisplayRGB)
			{
				bounds = DrawDisplay_RGB(posWorld, scaleWorld, sim);
			}
			else if (display.DisplayType == ChipType.DisplayDot)
			{
				bounds = DrawDisplay_Dot(posWorld, scaleWorld, sim);
			}
			else if (display.DisplayType == ChipType.DisplayLED)
			{
				bool simActive = sim != null;
				Color col = Color.black;
				if (simActive)
				{
					bool isOn = sim.InputPins[0].FirstBitHigh;
					uint displayColIndex = sim.InternalState[0];
					col = GetStateColour(isOn, displayColIndex);
				}

				bounds = DrawDisplay_LED(posWorld, scaleWorld, col);
			}
			else if (PanelParts.IsPanelPart(display.DisplayType))
			{
				bounds = PanelParts.Draw(display, posWorld, scaleWorld, rootChip, sim, sidewaysDisplayCentre);
			}

			display.LastDrawBounds = bounds;
			return bounds;
		}


		public static float CalculateOnChipPinLabelWidth(string name) => Draw.CalculateTextBoundsSize(name, FontSizeOnChipPinLabel, FontBold).x;
		public static float CalculatePinNumberWidth(string number) => Draw.CalculateTextBoundsSize(number, FontSizePinNumber, FontBold).x;

		public static Vector2 CalculateChipNameBounds(string name) => Draw.CalculateTextBoundsSize(name, FontSizeChipName, FontBold, ChipNameLineSpacing);

		public static Bounds2D DrawDisplay_RGB(Vector2 centre, float scale, SimChip simSource)
		{
			const int pixelsPerRow = 16;
			const float borderFrac = 0.95f;
			const float pixelSizeT = 0.925f;
			// Draw background
			DrawDisplayQuad(centre, Vector2.one * scale, Color.black);
			float size = scale * borderFrac;

			bool useSim = simSource != null;

			Vector2 bottomLeft = centre - Vector2.one * size / 2;
			float pixelSize = size / pixelsPerRow;
			Vector2 pixelDrawSize = Vector2.one * (pixelSize * pixelSizeT);
			Color col = ColHelper.MakeCol(0.1f);

			for (int y = 0; y < 16; y++)
			{
				for (int x = 0; x < 16; x++)
				{
					if (useSim)
					{
						int address = y * 16 + x;
						uint pixelState = simSource.InternalState[address];
						float red = Unpack4BitColChannel(pixelState);
						float green = Unpack4BitColChannel(pixelState >> 4);
						float blue = Unpack4BitColChannel(pixelState >> 8);
						col = new Color(red, green, blue);
					}

					Vector2 pos = bottomLeft + Vector2.one * pixelSize / 2 + Vector2.right * (pixelSize * x) + Vector2.up * (pixelSize * y);
					DrawDisplayQuad(pos, pixelDrawSize, col);
				}
			}

			return CreateDisplayBounds(centre, Vector2.one * scale);

			float Unpack4BitColChannel(uint raw)
			{
				return (raw & 0b1111) / 15f;
			}
		}

		public static Bounds2D DrawDisplay_Dot(Vector2 centre, float scale, SimChip simSource)
		{
			const int pixelsPerRow = 16;
			const float borderFrac = 0.95f;
			const float pixelSizeT = 0.925f;
			// Draw background
			DrawDisplayQuad(centre, Vector2.one * scale, Color.black);
			float size = scale * borderFrac;

			bool useSim = simSource != null;

			Vector2 bottomLeft = centre - Vector2.one * size / 2;
			float pixelSize = size / pixelsPerRow;
			Vector2 pixelDrawSize = Vector2.one * (pixelSize * pixelSizeT);

			Color col = ColHelper.MakeCol(0.1f);

			for (int y = 0; y < 16; y++)
			{
				for (int x = 0; x < 16; x++)
				{
					if (useSim)
					{
						int address = y * 16 + x;
						uint pixelState = simSource.InternalState[address];
						float v = pixelState;
						col = new Color(pixelState, pixelState, pixelState);
					}

					Vector2 pos = bottomLeft + Vector2.one * pixelSize / 2 + Vector2.right * (pixelSize * x) + Vector2.up * (pixelSize * y);
					Draw.Point(TurnDisplayPoint(pos), pixelDrawSize.x / 2, col);
				}
			}

			return CreateDisplayBounds(centre, Vector2.one * scale);
		}

		public static Bounds2D DrawDisplay_SevenSegment(Vector2 centre, float scale, int A, int B, int C, int D, int E, int F, int G)
		{
			const float segmentThicknessFac = 0.165f;
			const float segmentVerticalSpacingFac = 0.07f;
			const float displayInsetFac = 0.2f;

			float boundsWidth = scale;
			float boundsHeight = boundsWidth * SevenSegmentHeightAspect;
			float segmentThickness = scale * segmentThicknessFac;

			// Width of horizontal segments
			float segmentWidth = boundsWidth - segmentThickness - scale * displayInsetFac;
			// Distance between the centres of the bottom-most and top-most segments
			float segmentRegionHeight = boundsHeight - segmentThickness - scale * displayInsetFac;
			// Height of the vertical segments
			float segmentHeight = segmentRegionHeight / 2 - scale * segmentVerticalSpacingFac;

			Vector2 segmentSizeVertical = new(segmentThickness, segmentHeight);
			Vector2 segmentSizeHorizontal = new(segmentWidth, segmentThickness);
			Vector2 offsetX = Vector2.right * segmentWidth / 2;
			Vector2 offsetY = Vector2.up * segmentRegionHeight / 4;

			Color[] cols = ActiveTheme.SevenSegCols;

			// Draw bounds
			Vector2 boundsSize = new(boundsWidth, boundsHeight);
			DrawDisplayQuad(centre, boundsSize, Color.black);

			// Draw horizontal segments
			DrawDisplayDiamond(centre, new Vector2(segmentWidth, segmentThickness), cols[G]); // mid
			DrawDisplayDiamond(centre + Vector2.up * segmentRegionHeight / 2, segmentSizeHorizontal, cols[A]); // top
			DrawDisplayDiamond(centre - Vector2.up * segmentRegionHeight / 2, segmentSizeHorizontal, cols[D]); // bottom

			// Draw vertical segments
			DrawDisplayDiamond(centre - offsetX + offsetY, segmentSizeVertical, cols[F]); // left top
			DrawDisplayDiamond(centre - offsetX - offsetY, segmentSizeVertical, cols[E]); // left bottom
			DrawDisplayDiamond(centre + offsetX + offsetY, segmentSizeVertical, cols[B]); // right top
			DrawDisplayDiamond(centre + offsetX - offsetY, segmentSizeVertical, cols[C]); // right bottom

			return CreateDisplayBounds(centre, boundsSize);
		}

		// Which segments are used for each digit (starting with segment A, which is the lowest bit)
		static readonly byte[] hexDigitSegments = { 0x3F, 0x06, 0x5B, 0x4F, 0x66, 0x6D, 0x7D, 0x07, 0x7F, 0x6F, 0x77, 0x7C, 0x39, 0x5E, 0x79, 0x71 };
		const byte UnknownDigitSegments = 0x40;

		// Two digits next to each other. They stay dark if nothing is sent to them, and show a line if it's not clear what they should be
		public static Bounds2D DrawDisplay_Hex(Vector2 centre, float scale, SimChip simSource)
		{
			Vector2 size = new(scale, scale * HexDisplayHeightAspect);
			DrawDigit(4, -1);
			DrawDigit(0, 1);
			return CreateDisplayBounds(centre, size);

			void DrawDigit(int lowestBit, int direction)
			{
				int segments = simSource == null ? 0 : GetSegments(simSource.InputPins[0].State >> lowestBit);
				DrawDisplay_SevenSegment(centre + Vector2.right * (direction * scale / 4), scale / 2, Col(0), Col(1), Col(2), Col(3), Col(4), Col(5), Col(6));

				int Col(int index) => ((segments >> index) & 1) == 1 ? DisplayOnState : DisplayOffState;
			}

			static int GetSegments(ulong state)
			{
				const int numBits = 4;
				if (PinState.GetDisconnectedBits(state, numBits) == PinState.GetBitMask(numBits)) return 0;
				if (PinState.GetUndefinedBits(state, numBits) != 0) return UnknownDigitSegments;
				return hexDigitSegments[PinState.GetBitStates(state) & PinState.GetBitMask(numBits)];
			}
		}

		public static Bounds2D DrawDisplay_LED(Vector2 centre, float scale, Color col)
		{
			const float pixelSizeT = 0.975f;
			Vector2 pixelDrawSize = Vector2.one * (scale * pixelSizeT);
			
			DrawDisplayQuad(centre, Vector2.one * scale, Color.black);
			DrawDisplayQuad(centre, pixelDrawSize, col);
			
			return CreateDisplayBounds(centre, Vector2.one * scale);
		}

		public static void DrawDevPin(DevPinInstance devPin)
		{
			if (devPin.BitCount == PinBitCount.Bit1)
			{
				Draw1BitDevPin(devPin);
			}
			else
			{
				DrawMultiBitDevPin(devPin);
			}
		}

		public static void Draw1BitDevPin(DevPinInstance devPin)
		{
			// Line between state display and pin
			Draw.Line(devPin.StateDisplayPosition, devPin.PinPosition, 0.03f, Color.black);

			// ---- State indicator circle ----
			// Toggle state on mouse down
			bool mouseOverStateIndicator = devPin.PointIsInStateIndicatorBounds(InputHelper.MousePosWorld);
			bool canHold = devPin.IsInputPin && controller.CanHoldInputs;
			bool interactingWithStateDisplay = mouseOverStateIndicator && devPin.IsInputPin && (controller.CanInteractWithPinStateDisplay || canHold);
			Color stateCol = devPin.Pin.GetStateCol(0, interactingWithStateDisplay, playerControlsInputs);

			// Highlight on hover and toggle on mouse down
			if (interactingWithStateDisplay)
			{
				InteractionState.NotifyUnspecifiedElementUnderMouse();
				if (InputHelper.IsMouseDownThisFrame(MouseButton.Left))
				{
					if (canHold) controller.CycleHeldInput(devPin, 0);
					else controller.ToggleDevPinState(devPin, 0);
				}
			}

			// Inputs that the player holds while looking inside of the chip get a ring around them
			if (devPin.IsInputPin && controller.IsHeld(devPin)) Draw.Point(devPin.StateDisplayPosition, DevPinStateDisplayRadius + DevPinStateDisplayOutline + HeldInputRingWidth, HeldInputCol);

			if (devPin.IsButton)
			{
				// Looks like a button with a light in it, which gets pushed in a little
				bool isPressed = PinState.FirstBitHigh(devPin.Pin.PlayerInputState);
				Draw.Point(devPin.StateDisplayPosition, DevPinStateDisplayRadius + DevPinStateDisplayOutline, Color.black);
				Draw.Point(devPin.StateDisplayPosition, DevPinStateDisplayRadius, ColHelper.MakeCol(isPressed ? 0.4f : 0.6f));
				Draw.Point(devPin.StateDisplayPosition, DevPinStateDisplayRadius * (isPressed ? 0.62f : 0.72f) + 0.015f, Color.black);
				Draw.Point(devPin.StateDisplayPosition, DevPinStateDisplayRadius * (isPressed ? 0.62f : 0.72f), stateCol);
			}
			else
			{
				Draw.Point(devPin.StateDisplayPosition, DevPinStateDisplayRadius + DevPinStateDisplayOutline, ColHelper.Darken(stateCol, 1.25f));
				Draw.Point(devPin.StateDisplayPosition, DevPinStateDisplayRadius, stateCol);
			}

			// Draw pin and handle
			if (devPin.IsTwoWay) DrawDirectionArrow(devPin);
			DrawPin(devPin.Pin);
			DrawPinHandle(devPin, devPin.HandlePosition, devPin.GetHandleSize());
		}

		public static void DrawMultiBitDevPin(DevPinInstance devPin)
		{
			// Line between state display and pin
			Draw.Line(devPin.StateDisplayPosition, devPin.PinPosition, 0.03f, Color.black);
			if (devPin.IsTall) DrawTallDevPinBody(devPin);

			// ---- State indicator grid ----
			const float squareDisplayScaleT = 0.9f;
			Vector2 squareDisplaySize = Vector2.one * (MultiBitPinStateDisplaySquareSize * squareDisplayScaleT);
			Vector2 inputGridSize = devPin.StateGridSize;
			Vector2 centre = devPin.StateDisplayPosition;
			if (devPin.IsInputPin && controller.IsHeld(devPin)) Draw.Quad(centre, inputGridSize + Vector2.one * (HeldInputRingWidth * 2), HeldInputCol);
			Draw.Quad(centre, inputGridSize, Color.black);

			bool mouseOverStateGrid = InputHelper.MouseInsideBounds_World(centre, inputGridSize);
			bool canHold = devPin.IsInputPin && controller.CanHoldInputs;
			bool isInteractable = (controller.CanInteractWithPinStateDisplay && devPin.IsInputPin) || canHold;

			// If mouse over state grid, register it so that player can't draw selection box here (annoying when trying to toggle states)
			// (individual toggles are tested for mouse input below, but this is a catch-all for when mouse is in gap in between)
			if (mouseOverStateGrid && isInteractable) InteractionState.NotifyUnspecifiedElementUnderMouse();

			for (int bitIndex = (int)devPin.BitCount - 1; bitIndex >= 0; bitIndex--)
			{
				Vector2 pos = devPin.GetBitPosition(bitIndex);

				// Highlight on hover, toggle on press
				bool mouseOverStateToggle = InputHelper.MouseInsideBounds_World(pos, squareDisplaySize);
				bool isInteractingWithStateDisplay = mouseOverStateToggle && isInteractable;
				Color stateCol = devPin.Pin.GetStateCol(bitIndex, isInteractingWithStateDisplay, playerControlsInputs);

				if (isInteractingWithStateDisplay)
				{
					InteractionState.NotifyUnspecifiedElementUnderMouse();

					if (InputHelper.IsMouseDownThisFrame(MouseButton.Left))
					{
						if (canHold) controller.CycleHeldInput(devPin, bitIndex);
						else controller.ToggleDevPinState(devPin, bitIndex);
					}
				}

				Draw.Quad(pos, squareDisplaySize, stateCol);
			}

			// Draw pin and handle
			if (devPin.IsTwoWay) DrawDirectionArrow(devPin);
			DrawPin(devPin.Pin);
			DrawPinHandle(devPin, devPin.HandlePosition, devPin.GetHandleSize());
		}


		// Draw names of the individual bits, each on its own row
		static void DrawTallDevPinBody(DevPinInstance devPin)
		{
			float handleEdge = devPin.HandlePosition.x + devPin.faceDir.x * DevPinHandleWidth / 2;
			float squareEdge = devPin.StateDisplayPosition.x - devPin.faceDir.x * devPin.StateGridSize.x / 2;
			Draw.Quad(new Vector2((handleEdge + squareEdge) / 2, devPin.HandlePosition.y), new Vector2(Mathf.Abs(handleEdge - squareEdge), devPin.BoundsHeight()), ActiveTheme.TallDevPinCol);

			const float padding = 0.05f;
			float maxNameLength = Mathf.Abs(handleEdge - squareEdge) - padding * 2;
			Anchor anchor = devPin.faceDir.x > 0 ? Anchor.TextCentreRight : Anchor.TextCentreLeft;

			for (int i = 0; i < (int)devPin.BitCount; i++)
			{
				string name = signalNames?.GetBitName(devPin, i);
				Vector2 pos = new(squareEdge - devPin.faceDir.x * padding, devPin.GetBitPosition(i).y);
				DrawSmallText(name ?? BitNumbers[i], FontSizeOnChipPinLabel, pos, anchor, name == null ? UnnamedBitCol : Color.white, false, maxNameLength);
			}
		}

		// Show whether the player is currently sending to a two-way pin, or receiving from it (click to change)
		static void DrawDirectionArrow(DevPinInstance devPin)
		{
			bool isSending = playerControlsInputs && devPin.Pin.IsPlayerSending;
			bool isHovering = controller.CanInteractWithPinStateDisplay && devPin.PointIsOnDirectionArrow(InputHelper.MousePosWorld);

			if (isHovering)
			{
				InteractionState.NotifyUnspecifiedElementUnderMouse();
				if (InputHelper.IsMouseDownThisFrame(MouseButton.Left)) controller.ToggleDevPinDirection(devPin);
			}

			Vector2 dir = isSending ? devPin.faceDir : -devPin.faceDir;
			Vector2 tip = devPin.DirectionArrowPosition + dir * (DevPinDirectionArrowRadius * 0.7f);
			Vector2 back = devPin.DirectionArrowPosition - dir * (DevPinDirectionArrowRadius * 0.7f);
			Vector2 side = Vector2.up * DevPinDirectionArrowRadius;
			Draw.Triangle(tip, back + side, back - side, isHovering ? ActiveTheme.PinHighlightCol : ActiveTheme.PinCol);
		}

		static void DrawPinHandle(IInteractable item, Vector2 pos, Vector2 size)
		{
			// ---- Movement handle ----
			bool mouseOverHandle = InputHelper.MouseInsideBounds_World(pos, size);
			bool isInteracting = mouseOverHandle && (controller.CanInteractWithPinHandle || InteractionState.ElementUnderMousePrevFrame == item);
			Color handleCol = isInteracting ? ActiveTheme.DevPinHandleHighlighted : ActiveTheme.DevPinHandle;
			Draw.Quad(pos, size, handleCol);

			if (isInteracting)
			{
				InteractionState.NotifyElementUnderMouse(item);
			}
		}

		public static void DrawWire(WireInstance wire)
		{
			if (wire.bitCount == PinBitCount.Bit1)
			{
				DrawSingleBitWire(wire);
			}
			else
			{
				DrawMultiBitWire(wire);
			}
		}

		// Wire should be highlighted if mouse is over it or if in edit mode
		static bool ShouldHighlightWire(WireInstance wire)
		{
			if (InteractionState.MouseIsOverUI) return false;
			if (wire == controller.wireToEdit) return true;

			if (InteractionState.ElementUnderMousePrevFrame is WireInstance wireUnderMouse && wire == wireUnderMouse)
			{
				if (controller.IsCreatingWire)
				{
					return controller.CanCompleteWireConnection(wire, out PinInstance _);
				}

				return true;
			}

			return false;
		}

		static void DrawSingleBitWire(WireInstance wire)
		{
			bool highlightWire = ShouldHighlightWire(wire);
			float thickness = highlightWire ? WireHighlightedThickness : WireThickness;

			Vector2 mousePos = InputHelper.MousePosWorld;
			const float highlightDstThreshold = WireHighlightedThickness + (WireHighlightedThickness - WireThickness) * 0.8f;
			const float sqrDstThreshold = highlightDstThreshold * highlightDstThreshold;
			bool canInteract = controller.CanInteractWithWire(wire);

			// Init and populate points array
			if (wire.BitWires[0].Points.Length != wire.WirePointCount)
			{
				wire.BitWires[0].Points = new Vector2[wire.WirePointCount];
			}

			for (int i = 0; i < wire.WirePointCount; i++)
			{
				wire.BitWires[0].Points[i] = wire.GetWirePoint(i);
			}


			// Draw
			Color col = TraceHighlight.Dim(wire, wire.GetColour(0));
			float interactSqrDst = wireHops == null
				? WireDrawer.DrawWireStraight(wire.BitWires[0].Points, thickness, col, mousePos)
				: WireDrawer.DrawWireWithHops(wire.BitWires[0].Points, wireHops, thickness, col, mousePos);

			// Draw connection points (if connects to wire)
			float radius = highlightWire ? 0.07f : 0.06f;
			if (wire.SourceConnectionInfo.IsConnectedAtWire) Draw.Point(wire.BitWires[0].Points[0], radius, col);
			if (wire.TargetConnectionInfo.IsConnectedAtWire) Draw.Point(wire.BitWires[0].Points[^1], radius, col);

			if (canInteract && interactSqrDst < sqrDstThreshold)
			{
				InteractionState.NotifyElementUnderMouse(wire);
			}
		}

		static void DrawMultiBitWire(WireInstance wire)
		{
			float normalThickness = WireLayoutHelper.GetBitThickness(wire.bitCount);
			float thickness = ShouldHighlightWire(wire) ? normalThickness + WireHighlightedThickness - WireThickness : normalThickness;

			Vector2 mousePos = InputHelper.MousePosWorld;
			const float highlightDstThreshold = WireHighlightedThickness + (WireHighlightedThickness - WireThickness) * 0.8f;
			const float sqrDstThreshold = highlightDstThreshold * highlightDstThreshold;
			bool canInteract = controller.CanInteractWithWire(wire);

			WireLayoutHelper.CreateMultiBitWireLayout(wire.BitWires, wire, normalThickness);

			// Draw
			for (int bitIndex = 0; bitIndex < wire.BitWires.Length; bitIndex++)
			{
				WireInstance.BitWire bitWire = wire.BitWires[bitIndex];
				Color col = TraceHighlight.Dim(wire, wire.GetColour(bitIndex));
				float sqrInteractDst = WireDrawer.DrawWireStraight(bitWire.Points, thickness, col, mousePos);
				if (canInteract && sqrInteractDst < sqrDstThreshold) InteractionState.NotifyElementUnderMouse(wire);
			}
		}

		static void DrawWireEditPoints(WireInstance wire)
		{
			// Wire edit points
			if (wire == null) return;
			if (!controller.isMovingWireEditPoint) controller.wireEditPointIndex = -1;
			controller.wireEditCanInsertPoint = false;
			bool canInteract = controller.CanInteractWithWire(wire);

			// Can't edit first and last point in wire (unless that point connects to another wire instead of a pin)
			int startIndex = wire.SourceConnectionInfo.IsConnectedAtWire ? 0 : 1;
			int endIndex = wire.TargetConnectionInfo.IsConnectedAtWire ? wire.WirePointCount - 1 : wire.WirePointCount - 2;

			const float r = 0.07f;
			const float rBG = r + 0.02f;

			for (int i = startIndex; i <= endIndex; i++)
			{
				Vector2 p = wire.GetWirePoint(i);
				// Mouse over (but ignore if already moving another point)
				bool highlighted = (InputHelper.MousePosWorld - p).sqrMagnitude < rBG * rBG && !controller.isMovingWireEditPoint;
				// Currently moving this point (mouse may not be over due to snapping, etc)
				highlighted |= controller.wireToEdit != null && controller.wireEditPointIndex == i;
				highlighted &= canInteract;

				Color editPointCol = DrawSettings.GetStateColour(highlighted, (uint)wire.SignalColour);

				Draw.Point(p, rBG, Color.white);
				Draw.Point(p, r, editPointCol);

				if (highlighted)
				{
					InteractionState.NotifyUnspecifiedElementUnderMouse();
					controller.wireEditPointIndex = i;
				}
			}

			// If no highlighted point, and mouse over wire, then draw insertion point
			if (controller.wireEditPointIndex == -1 && InteractionState.ElementUnderMouse == wire && canInteract)
			{
				const float insertionPointDisplayRadius = 0.04f;
				(Vector2 insertionPoint, int segmentIndex) = WireLayoutHelper.GetClosestPointOnWire(wire, InputHelper.MousePosWorld);
				float dstFromExistingPoint = Mathf.Min((insertionPoint - wire.GetWirePoint(segmentIndex)).magnitude, (insertionPoint - wire.GetWirePoint(segmentIndex + 1)).magnitude);
				if (dstFromExistingPoint > rBG)
				{
					controller.wireEditCanInsertPoint = true;
					Draw.Point(insertionPoint, insertionPointDisplayRadius, Color.white);
				}
			}
		}

		static void DrawPin(PinInstance pin)
		{
			if (pin.bitCount == PinBitCount.Bit1)
			{
				DrawSingleBitPin(pin);
			}
			else
			{
				DrawMultiBitPin(pin);
			}
		}

		static void DrawUnusedPinMark(PinInstance pin)
		{
			const float size = 0.055f;
			const float thickness = 0.015f;
			Color col = new(0.85f, 0.85f, 0.85f);
			Vector2 centre = pin.GetWorldPos() + pin.ForwardDir * (PinRadius + size + 0.02f);

			Draw.Line(centre + new Vector2(-size, -size), centre + new Vector2(size, size), thickness, col);
			Draw.Line(centre + new Vector2(-size, size), centre + new Vector2(size, -size), thickness, col);
		}

		static void DrawSingleBitPin(PinInstance pin)
		{
			Vector2 pinPos = pin.GetWorldPos();
			Vector2 pinSelectionBoundsPos = pinPos + pin.ForwardDir * 0.02f;
			float pinSelectionBoundsRadius = PinRadius + 0.015f;

			bool mouseOverPin = !InteractionState.MouseIsOverUI && InputHelper.MouseInsidePoint_World(pinSelectionBoundsPos, pinSelectionBoundsRadius);

			if (mouseOverPin) InteractionState.NotifyElementUnderMouse(pin);
			bool canInteract = controller.CanInteractWithPin;

			Color pinCol = mouseOverPin && canInteract ? ActiveTheme.PinHighlightCol : ActiveTheme.PinCol;
			if (controller.SelectedPins.Contains(pin)) pinCol = SelectedPinCol;

			// If hovering over pin while creating a wire, colour should indicate whether it is a valid connection
			if (mouseOverPin && canInteract && controller.IsCreatingWire && !controller.CanCompleteWireConnection(pin))
			{
				pinCol = ActiveTheme.PinInvalidCol;
			}

			Draw.Point(pinPos, PinRadius, pinCol);
		}

		static void DrawMultiBitPin(PinInstance pin)
		{
			Vector2 pinPos = pin.GetWorldPos();
			Vector2 pinSelectionBoundsPos = pinPos + pin.ForwardDir * 0.02f;
			const float pinWidth = PinRadius * 2 * 0.95f;
			float pinHeight = SubChipInstance.PinHeightFromBitCount(pin.bitCount);
			Vector2 pinSize = pin.IsOnVerticalEdge ? new Vector2(pinWidth, pinHeight) : new Vector2(pinHeight, pinWidth);

			bool mouseOverPin = !InteractionState.MouseIsOverUI && InputHelper.MouseInsideBounds_World(pinSelectionBoundsPos, pinSize);

			if (mouseOverPin) InteractionState.NotifyElementUnderMouse(pin);
			bool canInteract = controller.CanInteractWithPin;

			Color pinCol = mouseOverPin && canInteract ? ActiveTheme.PinHighlightCol : ActiveTheme.PinCol;
			if (controller.SelectedPins.Contains(pin)) pinCol = SelectedPinCol;

			// If hovering over pin while creating a wire, colour should indicate whether it is a valid connection
			if (mouseOverPin && canInteract && controller.IsCreatingWire && !controller.CanCompleteWireConnection(pin))
			{
				pinCol = ActiveTheme.PinInvalidCol;
			}

			Draw.Quad(pinPos, pinSize, pinCol);
		}

		public static void DrawGrid(Color gridCol)
		{
			float thickness = GridThickness;

			Camera cam = InputHelper.WorldCam;
			float screenHalfHeight = cam.orthographicSize;
			float screenHalfWidth = cam.orthographicSize * cam.aspect;
			Vector2 worldCentre = cam.transform.position;

			float left = ToGrid(-screenHalfWidth + worldCentre.x, GridSize) - GridSize;
			float right = ToGrid(screenHalfWidth + worldCentre.x, GridSize) + GridSize;
			float top = ToGrid(screenHalfHeight + worldCentre.y, GridSize) + GridSize;
			float bottom = ToGrid(-screenHalfHeight + worldCentre.y, GridSize) - GridSize;

			int skip = cam.orthographicSize < 8 ? 1 : cam.orthographicSize < 32 ? 4 : 16;

			for (float px = left; px < right; px += GridSize)
			{
				int xInt = Mathf.RoundToInt(px / GridSize);
				if (xInt % skip == 0)
				{
					Draw.Line(new Vector2(px, bottom), new Vector2(px, top), thickness, gridCol);
				}
			}

			for (float py = bottom; py < top; py += GridSize)
			{
				int yInt = Mathf.RoundToInt(py / GridSize);
				if (yInt % skip == 0)
				{
					Draw.Line(new Vector2(left, py), new Vector2(right, py), thickness, gridCol);
				}
			}

			return;

			static float ToGrid(float v, float gridSize)
			{
				int intV = (int)(v / gridSize);
				return intV * gridSize;
			}
		}

		static int WireOrderCompare(WireInstance a, WireInstance b)
		{
			int result = a.drawOrder.CompareTo(b.drawOrder);
			return result == 0 ? a.spawnOrder.CompareTo(b.spawnOrder) : result;
		}

		// Compare which wire is drawn on top, if at least one of them is thick (in which case this doesn't depend on the signals that they're carrying)
		public static int WireOrderCompareIgnoringSignal(WireInstance a, WireInstance b)
		{
			int result = a.IsBusWire.CompareTo(b.IsBusWire);
			if (result == 0) result = a.bitCount.CompareTo(b.bitCount);
			if (result == 0) result = b.ConnectedWireRecursionDepth.CompareTo(a.ConnectedWireRecursionDepth);
			return result == 0 ? a.spawnOrder.CompareTo(b.spawnOrder) : result;
		}

		static int WireDrawOrder(WireInstance wire)
		{
			// Wire in placement mode should be drawn on top of all other wires
			if (!wire.IsFullyConnected) return int.MaxValue;

			if (wire == controller.wireToEdit) return int.MaxValue - 1;

			// Bus wires should be drawn on top of regular wires
			if (wire.IsBusWire) return int.MaxValue - 2;

			// Draw wires carrying high signal above those carrying low signal (for single bit wires)
			bool wireIsHigh = wire.bitCount == PinBitCount.Bit1 && PinState.FirstBitHigh(wire.SignalState);
			int drawPriority_signalHigh = wireIsHigh ? 1000 : 0;

			// Draw multi-bit wires above single bit wires
			int drawPriority_bitCount = (int)wire.bitCount * 1000;

			// If a wire is connected to another wire, it should be drawn beneath it
			// (mainly important for multi-bit wires, since these look strange otherwise)
			int drawPriority_childWire = -wire.ConnectedWireRecursionDepth;

			return (drawPriority_childWire + drawPriority_signalHigh + drawPriority_bitCount) * 100 + wire.spawnOrder;
		}
	}
}