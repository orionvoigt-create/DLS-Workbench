using System;
using System.Collections.Generic;
using System.Linq;
using DLS.Description;
using DLS.Game;
using DLS.Simulation;
using Seb.Helpers;
using Seb.Types;
using Seb.Vis;
using Seb.Vis.UI;
using UnityEngine;

namespace DLS.Graphics
{
	public static class ContextMenu
	{
		const int pad = 10;
		const string menuDividerString = "#--#";
		static string interactionContextName;
		static bool bottomBarItemIsCollection;
		static Vector2 mouseOpenMenuPos;
		static Vector2 mouseOpenMenuWorldPos;

		static MenuEntry[] activeContextMenuEntries;
		static readonly MenuEntry dividerMenuEntry = new(menuDividerString, null, null);
		static bool wasMouseOverMenu;
		static string contextMenuHeader;

		static readonly MenuEntry[] pinColEntries = ((PinColour[])Enum.GetValues(typeof(PinColour))).Select(col =>
			new MenuEntry(Format(Enum.GetName(typeof(PinColour), col)), () => SetCol(col), CanSetCol)
		).ToArray();


		static readonly MenuEntry deleteEntry = new(Format("DELETE"), Delete, CanDelete);
		static readonly MenuEntry openChipEntry = new(Format("OPEN IN TAB"), OpenChip, CanOpenChip); // (a chip from a list: it has no state, so it goes in a tab of its own)
		static readonly MenuEntry openPageEntry = new(Format("OPEN"), OpenPage, CanOpenPage); // (a part on the board: on a page of its own, starting from what it's doing now)
		static readonly MenuEntry pinoutEntry = new(Format("PINOUT"), ShowPinout, CanShowPinout);
		static readonly MenuEntry labelChipEntry = new(Format("LABEL"), OpenChipLabelPopup, CanLabelChip);
		static readonly MenuEntry rotateEntry = new(Format("ROTATE"), () => Controller.Turn(false), CanEditCurrentChip);
		static readonly MenuEntry mirrorEntry = new(Format("MIRROR"), () => Controller.Turn(true), CanEditCurrentChip);
		static readonly MenuEntry flipEntry = new(Format("FLIP"), () => Controller.Turn(true), CanEditCurrentChip); // (for things that only have two directions)
		static readonly MenuEntry replaceChipEntry = new(Format("REPLACE CHIP"), OpenReplaceMenu, CanEditCurrentChip);

		static readonly MenuEntry[] entries_customSubchip =
		{
			new(Format("VIEW"), EnterViewMode, CanEnterViewMode),
			openPageEntry,
			openChipEntry,
			pinoutEntry,
			new(Format("TRUTH TABLE"), () => TruthTableMenu.Open(((SubChipInstance)interactionContext).OriginalDescription, false), () => true),
			new(Format("EXPLAIN"), () => TruthTableMenu.Open(((SubChipInstance)interactionContext).OriginalDescription, true), () => true),
			labelChipEntry,
			rotateEntry,
			mirrorEntry,
			replaceChipEntry,
			new(Format("UNPACK"), () => Controller.Unpack((SubChipInstance)interactionContext), CanEditCurrentChip),
			deleteEntry
		};

		static readonly MenuEntry[] entries_builtinSubchip =
		{
			pinoutEntry,
			labelChipEntry,
			rotateEntry,
			mirrorEntry,
			replaceChipEntry,
			deleteEntry
		};

		static readonly MenuEntry changeBitsEntry = new(Format("BITS"), () => PartBitsMenu.Open((IMoveable)interactionContext), CanEditCurrentChip);

		static readonly MenuEntry[] entries_builtinConverter = new[] { changeBitsEntry }.Concat(entries_builtinSubchip).ToArray();

		static readonly MenuEntry[] entries_builtinRam = new[] { new MenuEntry(Format("SIZE"), () => PartBitsMenu.Open((IMoveable)interactionContext), CanEditCurrentChip) }.Concat(entries_builtinSubchip).ToArray();

		static readonly MenuEntry[] entries_builtinClock = new[] { new MenuEntry(Format("SPEED"), () => UIDrawer.SetActiveMenu(UIDrawer.MenuType.ClockSpeed), CanEditCurrentChip) }.Concat(entries_builtinSubchip).ToArray();

		static readonly MenuEntry[] entries_builtinLED = entries_builtinSubchip.Concat(new[] { dividerMenuEntry }).Concat(pinColEntries).ToArray();

		static readonly MenuEntry[] entries_builtinBus =
		{
			changeBitsEntry,
			flipEntry,
			pinoutEntry,
			labelChipEntry,
			new(Format("REPLACE CHIP"), null, () => false), // (there isn't anything that could take the place of a bus)
			deleteEntry
		};

		static readonly MenuEntry[] entries_builtinKeySubchip =
		{
			new(Format("REBIND"), OpenKeyBindMenu, CanEditCurrentChip),
			pinoutEntry,
			labelChipEntry,
			rotateEntry,
			mirrorEntry,
			replaceChipEntry,
			deleteEntry
		};

		static readonly MenuEntry[] entries_builtinRomSubchip =
		{
			new(Format("EDIT"), OpenRomEditMenu, CanEditCurrentChip),
			pinoutEntry,
			labelChipEntry,
			rotateEntry,
			mirrorEntry,
			replaceChipEntry,
			deleteEntry
		};

		static readonly MenuEntry[] entries_builtinPulseChip =
		{
			new(Format("EDIT"), OpenPulseEditMenu, CanEditCurrentChip),
			pinoutEntry,
			labelChipEntry,
			rotateEntry,
			mirrorEntry,
			replaceChipEntry,
			deleteEntry
		};


		static readonly MenuEntry recordEntry = new(Format("RECORD"), Record, () => true);
		static readonly MenuEntry stopWhenEntry = new(Format("STOP WHEN"), OpenStopWhen, () => true);
		static readonly MenuEntry probeEntry = new(Format("PROBE"), CreateProbe, CanEditCurrentChip);
		static readonly MenuEntry traceEntry = new(Format("TRACE"), () => StartTrace(false), () => true);
		static readonly MenuEntry traceBackEntry = new(Format("TRACE BACK"), () => StartTrace(true), () => true);

		static readonly MenuEntry[] entries_probe =
		{
			new(Format("BINARY"), () => Controller.SetProbeFormat((NoteInstance)interactionContext, ProbeFormat.Binary), CanEditCurrentChip),
			new(Format("HEX"), () => Controller.SetProbeFormat((NoteInstance)interactionContext, ProbeFormat.Hex), CanEditCurrentChip),
			new(Format("DECIMAL"), () => Controller.SetProbeFormat((NoteInstance)interactionContext, ProbeFormat.Decimal), CanEditCurrentChip),
			new(Format("DELETE"), Delete, CanDelete)
		};

		static readonly MenuEntry[] entries_wire =
		{
			recordEntry,
			stopWhenEntry,
			probeEntry,
			traceEntry,
			traceBackEntry,
			new(Format("LABEL"), OpenWireLabelPopup, CanEditWire),
			new(Format("EDIT"), EditWire, CanEditWire),
			new(Format("TIDY"), () => Controller.TidyWires(new[] { (WireInstance)interactionContext }), CanEditWire),
			new(Format("DELETE"), Delete, CanDelete)
		};

		static readonly MenuEntry[] entries_multipleParts =
		{
			new(Format("COPY"), () => Controller.CopySelection(), () => true),
			rotateEntry,
			mirrorEntry,
			new("Tidy wires", () => Controller.TidySelection(), CanEditCurrentChip),
			new("Make chip", () => Controller.MakeChipFromSelection(), CanEditCurrentChip),
			new(Format("DELETE"), () => Controller.DeleteSelectedElements(), CanDelete)
		};

		static readonly MenuEntry[] entries_canvas =
		{
			new(Format("NOTE"), () => Controller.CreateNote(mouseOpenMenuWorldPos, false), CanEditCurrentChip),
			new(Format("AREA"), () => Controller.CreateNote(mouseOpenMenuWorldPos, true), CanEditCurrentChip),
			new(Format("PASTE"), () => Controller.Paste(), () => Controller.CanPaste)
		};

		static readonly MenuEntry[] entries_note =
		{
			new(Format("EDIT"), () => Controller.EditNote((NoteInstance)interactionContext), CanEditCurrentChip),
			new(Format("DELETE"), Delete, CanDelete)
		};

		static readonly MenuEntry[] entries_area =
		{
			new(Format("EDIT"), () => Controller.EditNote((NoteInstance)interactionContext), CanEditCurrentChip),
			new(Format("SELECT INSIDE"), () => Controller.SelectInside((NoteInstance)interactionContext), () => true),
			new(Format("DELETE"), Delete, CanDelete)
		};

		static readonly MenuEntry[] entries_bottomBarChip =
		{
			openChipEntry,
			pinoutEntry,
			new(Format("UN-STAR"), UnstarBottomBarEntry, () => true)
		};

		static readonly MenuEntry[] entries_collectionPopupChip =
		{
			openChipEntry,
			pinoutEntry
		};

		static readonly MenuEntry[] entries_bottomBarCollection =
		{
			new(Format("UN-STAR"), UnstarBottomBarEntry, () => true)
		};

		public static bool IsOpen { get; private set; }
		public static IInteractable interactionContext { get; private set; }
		static ChipInteractionController Controller => Project.ActiveProject.controller;


		static string Format(string s)
		{
			s = char.ToUpper(s[0]) + s.Substring(1).ToLower();
			return s.PadRight(pad);
		}

		public static void Update()
		{
			bool inMenu = !(UIDrawer.ActiveMenu is UIDrawer.MenuType.None or UIDrawer.MenuType.BottomBarMenuPopup or UIDrawer.MenuType.ChipCustomization);
			if (inMenu)
			{
				CloseContextMenu();
			}
			else
			{
				HandleOpenMenuInput();

				// Draw
				if (IsOpen) DrawContextMenu(activeContextMenuEntries);

				// Close menu input
				if (InputHelper.IsMouseDownThisFrame(MouseButton.Left) || KeyboardShortcuts.CancelShortcutTriggered)
				{
					CloseContextMenu();
				}
			}
		}

		static void HandleOpenMenuInput()
		{
			// Open menu input
			// (opens when the right button is let go of, unless it was dragged, since that moves the view)
			if (CameraController.RightClickedThisFrame && !InteractionState.MouseIsOverUI)
			{
				bool inCustomizeMenu = UIDrawer.ActiveMenu == UIDrawer.MenuType.ChipCustomization;
				IInteractable hoverElement = InteractionState.ElementUnderMouse;

				// Input/output pins can be right-clicked anywhere, including on their light and their label
				if (!inCustomizeMenu && hoverElement is not (PinInstance or DevPinInstance or SubChipInstance or WireInstance)) hoverElement = GetDevPinUnderMouse() ?? hoverElement;

				if (!inCustomizeMenu && hoverElement is IMoveable { IsSelected: true } && Controller.SelectedElements.Count > 1)
				{
					interactionContextName = string.Empty;
					interactionContext = hoverElement;
					activeContextMenuEntries = WithFoldEntries(entries_multipleParts, Controller.SelectedElements.OfType<SubChipInstance>().ToArray());
					SetContextMenuOpen(Controller.SelectedElements.Count + " PARTS");
					return;
				}

				bool openSubChipContextMenu = hoverElement is SubChipInstance && !inCustomizeMenu;
				bool openDevPinContextMenu = (hoverElement is PinInstance pin && pin.parent is DevPinInstance) || hoverElement is DevPinInstance;
				bool openWireContextMenu = hoverElement is WireInstance;
				bool openSubchipPinContextMenu = hoverElement is PinInstance pin2 && pin2.parent is SubChipInstance && !pin2.IsBusPin && !inCustomizeMenu;

				if (openSubChipContextMenu || openDevPinContextMenu || openWireContextMenu || openSubchipPinContextMenu)
				{
					interactionContextName = string.Empty;
					interactionContext = hoverElement;
					string headerName = string.Empty;

					if (openSubChipContextMenu)
					{
						SubChipInstance subChip = (SubChipInstance)hoverElement;
						interactionContextName = subChip.Description.Name;

						if (subChip.ChipType == ChipType.Custom)
						{
							headerName = subChip.Description.Name;
							activeContextMenuEntries = entries_customSubchip;
						}
						else // builtin type
						{
							headerName = ChipTypeHelper.IsBusType(subChip.ChipType) ? "BUS" : subChip.Description.Name;
							if (subChip.ChipType is ChipType.Key) activeContextMenuEntries = entries_builtinKeySubchip;
							else if (ChipTypeHelper.IsRomType(subChip.ChipType)) activeContextMenuEntries = entries_builtinRomSubchip;
							else if (subChip.ChipType is ChipType.Pulse) activeContextMenuEntries = entries_builtinPulseChip;
							else if (subChip.ChipType is ChipType.Clock) activeContextMenuEntries = entries_builtinClock;
							else if (subChip.ChipType is ChipType.Ram) activeContextMenuEntries = entries_builtinRam;
							else if (ChipTypeHelper.IsBusType(subChip.ChipType)) activeContextMenuEntries = entries_builtinBus;
							else if (ChipTypeHelper.IsConversionType(subChip.ChipType)) activeContextMenuEntries = entries_builtinConverter;
							else if (subChip.ChipType is ChipType.DisplayLED or ChipType.LedBar) activeContextMenuEntries = entries_builtinLED;
							else activeContextMenuEntries = entries_builtinSubchip;
						}

						activeContextMenuEntries = WithFoldEntries(activeContextMenuEntries, new[] { subChip });

						// PROGRAM opens the MPU window, for a ROM and for every chip with a ROM inside of it
						ProgramTarget programTarget = ProgramTarget.Find(Project.ActiveProject, subChip);
						if (programTarget != null) activeContextMenuEntries = activeContextMenuEntries.Prepend(new MenuEntry(Format("PROGRAM"), () => MpuWindow.Open(Project.ActiveProject, programTarget), () => true)).ToArray();

						Project.ActiveProject.controller.Select(interactionContext as IMoveable, false);
					}
					else if (openDevPinContextMenu)
					{
						if (interactionContext is DevPinInstance devPinInstance) interactionContext = devPinInstance.Pin;

						PinInstance activePin = (PinInstance)interactionContext;
						headerName = CreatePinHeaderName(activePin);
						interactionContextName = activePin.Name;
						Project.ActiveProject.controller.Select(activePin.parent, false);
						activeContextMenuEntries = CreateDevPinEntries((DevPinInstance)activePin.parent);
					}
					else if (openWireContextMenu)
					{
						WireInstance wire = (WireInstance)interactionContext;
						if (wire.IsBusWire) headerName = "BUS LINE";
						else headerName = CreateWireHeaderString(wire);

						activeContextMenuEntries = entries_wire;
					}
					else if (openSubchipPinContextMenu)
					{
						PinInstance pinContext = (PinInstance)interactionContext;
						headerName = CreatePinHeaderName(pinContext);
						activeContextMenuEntries = CreateSubChipPinEntries(pinContext);
					}

					if (!inCustomizeMenu && !Project.ActiveProject.CanEditViewedChip) activeContextMenuEntries = WithoutChanges(activeContextMenuEntries);
					SetContextMenuOpen(headerName);
				}
				else if (hoverElement is NoteInstance note && !inCustomizeMenu)
				{
					interactionContext = note;
					activeContextMenuEntries = note.IsProbe ? entries_probe : note.IsArea ? entries_area : entries_note;
					if (!Project.ActiveProject.CanEditViewedChip) activeContextMenuEntries = WithoutChanges(activeContextMenuEntries);
					Controller.Select(note, false);
					SetContextMenuOpen(note.IsProbe ? "PROBE" : note.IsArea ? "AREA" : "NOTE");
				}
				else if (hoverElement == null && !inCustomizeMenu && CanEditCurrentChip())
				{
					interactionContext = null;
					activeContextMenuEntries = entries_canvas;
					SetContextMenuOpen("ADD HERE");
				}
				else
				{
					CloseContextMenu();
				}
			}
		}

		static MenuEntry[] CreateDevPinEntries(DevPinInstance devPin)
		{
			List<MenuEntry> entries = new()
			{
				new MenuEntry("Label & number", OpenPinEditMenu, CanEditCurrentChip),
				new MenuEntry("Description", () => OpenPinEditMenu(true), CanEditCurrentChip),
				new MenuEntry("Direction & bits", () => PartBitsMenu.Open(devPin), CanEditCurrentChip),
				recordEntry,
				stopWhenEntry,
				probeEntry,
				traceEntry,
				traceBackEntry
			};

			int bitIndex = devPin.GetBitAt(InputHelper.MousePosWorld);
			if (bitIndex != -1) entries.Insert(0, new MenuEntry("Label bit " + bitIndex, () => OpenBitLabelPopup(devPin, bitIndex), CanEditCurrentChip));

			entries.Add(flipEntry);
			if (devPin.CanBeButton) entries.Add(new MenuEntry(Format(devPin.IsButton ? "SWITCH" : "PUSH BUTTON"), () => devPin.SetIsButton(!devPin.IsButton), CanEditCurrentChip));

			if (devPin.IsTall) entries.Add(new MenuEntry(Format("SMALL"), () => devPin.SetTall(false), CanEditCurrentChip));
			else if (devPin.BitCount != PinBitCount.Bit1)
			{
				bool hasSpace = Project.ActiveProject.ViewedChip.HasSpaceToBeTall(devPin);
				entries.Add(new MenuEntry(hasSpace ? Format("TALL") : "Tall (no space)", () => devPin.SetTall(true), () => hasSpace && CanEditCurrentChip()));
			}

			entries.Add(new MenuEntry(Format("DELETE"), Delete, CanDelete));

			entries.Add(dividerMenuEntry);
			entries.AddRange(pinColEntries);
			return entries.ToArray();
		}

		static MenuEntry[] CreateSubChipPinEntries(PinInstance pin)
		{
			bool isConnected = Project.ActiveProject.ViewedChip.Nets.GetNet(pin) != null;
			SubChipInstance part = (SubChipInstance)pin.parent;
			int[] group = PinFolding.FindGroups(part).FirstOrDefault(g => Array.IndexOf(g, pin.Address.PinID) != -1);
			bool isFolded = PinFolding.GetFold(part.FoldedPins, pin.Address.PinID) != null;

			List<MenuEntry> entries = new() { recordEntry, stopWhenEntry, probeEntry, traceEntry, traceBackEntry, new MenuEntry(Format(pin.IsMarkedUnused ? "USED" : "NOT USED"), () => pin.IsMarkedUnused = !pin.IsMarkedUnused, () => !isConnected && CanEditCurrentChip()) };

			if (group != null)
			{
				string name = PinFolding.GetRangeName(group.Select(id => part.AllPins.First(p => p.Address.PinID == id).Name).ToArray());
				entries.Insert(0, CreateFoldEntry("Fold " + name, new[] { part }, () => Controller.FoldPins(part, group), folder => folder.TryFold(part.ID, group, true)));
			}
			else if (isFolded) entries.Insert(0, CreateFoldEntry("Unfold", new[] { part }, () => Controller.UnfoldPin(part, pin), folder => folder.Unfold(part.ID, pin.Address.PinID)));

			if (GetPinsToSetColOf(pin).Any())
			{
				entries.Add(dividerMenuEntry);
				entries.AddRange(pinColEntries);
			}

			return entries.ToArray();
		}

		// Add entries for folding the pins of the given chips (if they have any pins for which that's possible)
		static MenuEntry[] WithFoldEntries(MenuEntry[] menuEntries, SubChipInstance[] parts)
		{
			List<MenuEntry> entries = menuEntries.ToList();
			int index = entries.FindIndex(e => e.Text == mirrorEntry.Text) + 1;

			SubChipInstance[] foldedParts = parts.Where(p => p.FoldedPins != null).ToArray();
			SubChipInstance[] foldableParts = parts.Where(p => PinFolding.FindGroups(p).Length > 0).ToArray();

			if (foldedParts.Length > 0)
			{
				entries.Insert(index, CreateFoldEntry(Format("UNFOLD PINS"), foldedParts, () => Controller.UnfoldAllPins(foldedParts), folder =>
				{
					foreach (SubChipInstance part in foldedParts) folder.UnfoldAll(part.ID);
				}));
			}

			if (foldableParts.Length > 0) entries.Insert(index, new MenuEntry(Format("FOLD PINS"), () => Controller.FoldAllPins(foldableParts), CanEditCurrentChip));
			return entries.ToArray();
		}

		// Two-way pins may lose some of their wires, so say how many that would be
		static MenuEntry CreateFoldEntry(string text, SubChipInstance[] parts, Action onPress, Action<PinFolder> change)
		{
			DevChipInstance chip = Project.ActiveProject.ViewedChip;

			if (parts.Any(part => part.AllPins.Any(p => p.IsTwoWay && chip.Nets.GetNet(p) != null)))
			{
				PinFolder folder = new(chip.CreateCopy());
				change(folder);
				if (folder.LostWireCount > 0) text = $"{text.TrimEnd()} (removes {folder.LostWireCount} {(folder.LostWireCount == 1 ? "wire" : "wires")})";
			}

			return new MenuEntry(text, onPress, CanEditCurrentChip);
		}

		static void OpenBitLabelPopup(DevPinInstance devPin, int bitIndex)
		{
			ChipLabelMenu.Open(devPin.GetBitLabel(bitIndex), label => devPin.SetBitLabel(bitIndex, label));
		}

		static string CreateWireHeaderString(WireInstance wire)
		{
			string pinName = wire.Name ?? wire.SourcePin.Name;
			if (string.IsNullOrWhiteSpace(pinName)) return "WIRE";

			return "WIRE: " + pinName;
		}

		static string CreatePinHeaderName(PinInstance pin)
		{
			string header = string.IsNullOrEmpty(pin.NumberLabel) ? "PIN" : "PIN " + pin.NumberLabel;
			return string.IsNullOrWhiteSpace(pin.Name) ? header : header + ": " + pin.Name;
		}

		static DevPinInstance GetDevPinUnderMouse()
		{
			Vector2 mousePos = InputHelper.MousePosWorld;
			bool labelsVisible = Project.ActiveProject.AlwaysDrawDevPinLabels;

			foreach (IMoveable element in Project.ActiveProject.ViewedChip.Elements)
			{
				if (element is not DevPinInstance devPin) continue;
				if (devPin.BoundingBox.PointInBounds(mousePos)) return devPin;
				if (labelsVisible && DevSceneDrawer.GetPinTagBounds(devPin.Pin).PointInBounds(mousePos)) return devPin;
			}

			return null;
		}

		public static void OpenBottomBarContextMenu(string name, bool isCollection, bool isFromInsideCollection)
		{
			interactionContextName = name;
			bottomBarItemIsCollection = isCollection;
			interactionContext = null;
			SetContextMenuOpen(name);

			if (isCollection)
			{
				activeContextMenuEntries = entries_bottomBarCollection;
			}
			else
			{
				activeContextMenuEntries = isFromInsideCollection ? entries_collectionPopupChip : entries_bottomBarChip;
			}
		}

		// Put the wire or pin that was right-clicked into the signal recorder
		static void Record()
		{
			Project project = Project.ActiveProject;
			if (interactionContext is WireInstance wire) RecorderPanel.AddRow(project, wire.SourcePin, wire.Name ?? wire.SourcePin.Name);
			else if (interactionContext is PinInstance pin) RecorderPanel.AddRow(project, pin, pin.Name);
		}

		static void StartTrace(bool backwards)
		{
			if (interactionContext is WireInstance wire) TraceHighlight.Start(wire, backwards);
			else if (interactionContext is PinInstance pin) TraceHighlight.Start(pin, backwards);
		}

		static void CreateProbe()
		{
			if (interactionContext is WireInstance wire) Controller.CreateProbe(wire.SourcePin, mouseOpenMenuWorldPos);
			else if (interactionContext is PinInstance pin) Controller.CreateProbe(pin, mouseOpenMenuWorldPos);
		}

		static void OpenStopWhen()
		{
			Project project = Project.ActiveProject;
			if (interactionContext is WireInstance wire) StopWhenMenu.Open(project, wire.SourcePin, wire.Name ?? wire.SourcePin.Name);
			else if (interactionContext is PinInstance pin) StopWhenMenu.Open(project, pin, pin.Name);
		}

		// A condition for stopping, in the recorder panel
		public static void OpenStopConditionMenu(StopCondition condition)
		{
			interactionContext = null;
			SetContextMenuOpen(condition.Describe());
			activeContextMenuEntries = new[]
			{
				new MenuEntry(Format(condition.Enabled ? "SWITCH OFF" : "SWITCH ON"), () => condition.Enabled = !condition.Enabled, () => true),
				new MenuEntry(Format("REMOVE"), () => StopConditions.Remove(Project.ActiveProject, condition), () => true)
			};
		}

		// Row of the signal recorder
		public static void OpenRecorderRowMenu(int row, string name)
		{
			interactionContext = null;
			interactionContextName = name;
			SetContextMenuOpen(name);
			activeContextMenuEntries = new[]
			{
				new MenuEntry(Format("RENAME"), () => RecorderPanel.RenameRow(row), () => true),
				new MenuEntry(Format("MOVE UP"), () => SimWatch.Move(row, row - 1), () => row > 0),
				new MenuEntry(Format("MOVE DOWN"), () => SimWatch.Move(row, row + 1), () => row < SimWatch.Rows.Count - 1),
				new MenuEntry(Format("REMOVE"), () => SimWatch.Remove(row), () => true)
			};
		}

		// Chip or folder in the parts panel
		public static void OpenPartsPanelContextMenu(string name, bool isFolder)
		{
			interactionContextName = name;
			bottomBarItemIsCollection = isFolder;
			interactionContext = null;
			SetContextMenuOpen(name);

			bool isStarred = Project.ActiveProject.description.StarredList.Any(s => s.IsCollection == isFolder && ChipDescription.NameMatch(s.Name, name));
			MenuEntry starEntry = new(Format(isStarred ? "UN-STAR" : "STAR"), () => Project.ActiveProject.SetStarred(name, !isStarred, isFolder), () => true);
			activeContextMenuEntries = isFolder ? new[] { starEntry } : new[] { openChipEntry, pinoutEntry, starEntry };
		}

		static void SetContextMenuOpen(string header)
		{
			mouseOpenMenuPos = UI.ScreenToUISpace(InputHelper.MousePos);
			mouseOpenMenuWorldPos = InputHelper.MousePosWorld;
			contextMenuHeader = header.PadRight(pad);
			IsOpen = true;
		}


		static void DrawContextMenu(MenuEntry[] menuEntries)
		{
			Draw.StartLayer(Vector2.zero, 1, true);

			const float textOffsetX = 0.45f;
			ButtonTheme theme = DrawSettings.ActiveUITheme.MenuPopupButtonTheme;
			ButtonTheme headerTheme = DrawSettings.ActiveUITheme.MenuPopupButtonTheme;
			headerTheme.buttonCols.inactive = ColHelper.MakeCol(0.18f);
			headerTheme.textCols.inactive = Color.white;

			float menuWidth = Draw.CalculateTextBoundsSize(contextMenuHeader, theme.fontSize, theme.font).x + 1;
			foreach (MenuEntry entry in menuEntries)
			{
				menuWidth = Mathf.Max(menuWidth, Draw.CalculateTextBoundsSize(entry.Text, theme.fontSize, theme.font).x + 1);
			}

			Draw.ID panelID = UI.ReservePanel();
			Vector2 buttonSize = new(menuWidth, 2);


			Vector2 pos = mouseOpenMenuPos;
			if (pos.x + menuWidth > UI.Width)
			{
				pos.x = UI.Width - menuWidth;
			}

			bool expandDown = pos.y >= UI.Height * 0.35f;
			float dirY = expandDown ? -1 : 1;
			Anchor anchor = expandDown ? Anchor.TopLeft : Anchor.BottomLeft;

			using (UI.BeginBoundsScope(true))
			{
				for (int i = 0; i < menuEntries.Length; i++)
				{
					int index = expandDown ? i : menuEntries.Length - i - 1;
					MenuEntry entry = menuEntries[index];

					if (index == 0 && expandDown) DrawHeader();

					if (entry.Text == menuDividerString)
					{
						pos.y += 0.5f * dirY;
						UI.DrawPanel(pos, new Vector2(menuWidth, 0.15f), ColHelper.MakeCol(0.6f), Anchor.CentreLeft);
						pos.y += 0.5f * dirY;
					}
					else
					{
						if (UI.Button(entry.Text, theme, pos, buttonSize, entry.IsEnabled(), false, false, anchor, true, textOffsetX))
						{
							entry.OnPress();
						}

						pos.y += buttonSize.y * dirY;
					}

					if (index == 0 && !expandDown) DrawHeader();
				}

				Bounds2D bounds = UI.GetCurrentBoundsScope();
				Vector2 menuSize = new(menuWidth, bounds.Height);
				UI.ModifyPanel(panelID, bounds.Centre, menuSize + Vector2.one * 0.5f, ColHelper.MakeCol(0.91f));
			}

			wasMouseOverMenu = UI.MouseInsideBounds(UI.PrevBounds);

			void DrawHeader()
			{
				UI.Button(contextMenuHeader, headerTheme, pos, buttonSize, false, false, false, anchor, true, textOffsetX);
				pos.y += buttonSize.y * dirY;
			}
		}

		static bool IsCustomChip() => !Project.ActiveProject.chipLibrary.IsBuiltinChip(interactionContextName);
		static bool CanEnterViewMode() => IsCustomChip();
		static bool CanLabelChip() => Project.ActiveProject.CanEditViewedChip;
		static void EnterViewMode() => Project.ActiveProject.EnterViewMode(interactionContext as SubChipInstance);

		static bool CanDelete() => Project.ActiveProject.CanEditViewedChip;

		static bool CanSetCol()
		{
			if (!Project.ActiveProject.CanEditViewedChip || UIDrawer.ActiveMenu == UIDrawer.MenuType.ChipCustomization) return false;
			if (interactionContext is PinInstance pin) return GetPinsToSetColOf(pin).Any();
			if (interactionContext is SubChipInstance subchip) return subchip.ChipType is ChipType.DisplayLED or ChipType.LedBar;

			return false;
		}

		// The colour of a signal is decided by the pin that's sending it. So when choosing a colour for an output pin, it's applied to whatever is connected to that.
		static IEnumerable<PinInstance> GetPinsToSetColOf(PinInstance pin)
		{
			if (pin.IsSourcePin || pin.IsTwoWay) return new[] { pin };
			return Project.ActiveProject.ViewedChip.Nets.GetConnectedPins(pin).Where(p => !p.IsBusPin && (p.IsSourcePin || p.IsTwoWay));
		}

		static void SetCol(PinColour col)
		{
			if (interactionContext is PinInstance pin)
			{
				foreach (PinInstance sendingPin in GetPinsToSetColOf(pin)) sendingPin.Colour = col;
			}
			else if (interactionContext is SubChipInstance subchip)
			{
				Project.ActiveProject.NotifyLEDColourChanged(subchip, (uint)col);
			}
			
		}

		static void OpenChipLabelPopup()
		{
			SubChipInstance subChip = (SubChipInstance)interactionContext;
			ChipLabelMenu.Open(subChip.Label, label => subChip.Label = label);
		}

		static void OpenWireLabelPopup()
		{
			WireInstance wire = (WireInstance)interactionContext;
			ChipLabelMenu.Open(wire.Name, label => wire.Name = string.IsNullOrWhiteSpace(label) ? null : label.Trim());
		}

		public static void EditWire()
		{
			Project.ActiveProject.controller.EnterWireEditMode((WireInstance)interactionContext);
		}

		static void Delete()
		{
			if (interactionContext is IMoveable moveable)
			{
				Project.ActiveProject.controller.Delete(moveable);
			}
			else if (interactionContext is WireInstance wire)
			{
				Project.ActiveProject.controller.DeleteWire(wire);
			}
			else if (interactionContext is PinInstance pin)
			{
				Project.ActiveProject.controller.Delete(pin.parent);
			}
		}

		static void OpenKeyBindMenu()
		{
			UIDrawer.SetActiveMenu(UIDrawer.MenuType.RebindKeyChip);
		}

		static void OpenReplaceMenu() => UIDrawer.SetActiveMenu(UIDrawer.MenuType.ChipReplace);

		static void OpenRomEditMenu() => RomEditMenu.Open(false);

		// While only looking inside of a chip, menus have just the entries that don't change it (and some that only make sense there)
		static MenuEntry[] WithoutChanges(MenuEntry[] entries)
		{
			List<MenuEntry> kept = new();

			foreach (MenuEntry entry in entries)
			{
				if (entry.OnPress == OpenRomEditMenu) kept.Add(new MenuEntry(Format("SHOW CONTENTS"), () => RomEditMenu.Open(true), () => true));
				else if (entry.OnPress != null && entry.IsEnabled != null && entry.IsEnabled()) kept.Add(entry);
			}

			// An input that's held at a value of the player's own can be given back to the outer chip
			if (interactionContext is PinInstance { parent: DevPinInstance devPin } && Controller.IsHeld(devPin))
			{
				kept.Insert(0, new MenuEntry(Format("LET GO"), () => Simulator.SetHeldInput(Project.ActiveProject.ViewedChip.SimChip, devPin.ID, null), () => true));
			}

			return kept.ToArray();
		}

		static void OpenPulseEditMenu() => UIDrawer.SetActiveMenu(UIDrawer.MenuType.PulseEdit);

		static bool CanEditCurrentChip() => Project.ActiveProject.CanEditViewedChip;

		static bool CanEditWire() => CanEditCurrentChip();

		static void OpenPinEditMenu() => OpenPinEditMenu(false);

		static void OpenPinEditMenu(bool atDescription)
		{
			PinEditMenu.SetTargetPin((DevPinInstance)((PinInstance)interactionContext).parent, atDescription);
			UIDrawer.SetActiveMenu(UIDrawer.MenuType.PinRename);
		}

		static void OpenChip()
		{
			Project.ActiveProject.OpenInTab(interactionContextName);
		}

		static bool CanOpenChip() => IsCustomChip() && !Project.ActiveProject.IsOnPage; // (an opened chip's page has no tabs: BACK first)

		static void OpenPage() => Project.ActiveProject.OpenPage(interactionContext as SubChipInstance);

		static bool CanOpenPage() => IsCustomChip() && interactionContext is SubChipInstance;

		static void ShowPinout() => ChipLibraryMenu.OpenAtChip(interactionContextName);

		static bool CanShowPinout() => true; // (while viewing the inside of a chip, the library only shows things: see ChipLibraryMenu.IsLookOnly)

		public static void Reset()
		{
			CloseContextMenu();
		}

		public static void CloseContextMenu()
		{
			IsOpen = false;
		}

		public static bool HasFocus() => IsOpen && wasMouseOverMenu;

		public static void UnstarBottomBarEntry()
		{
			Project.ActiveProject.SetStarred(interactionContextName, false, bottomBarItemIsCollection, true);
		}

		public readonly struct MenuEntry
		{
			public readonly string Text;
			public readonly Action OnPress;
			public readonly Func<bool> IsEnabled;

			public MenuEntry(string text, Action onPress, Func<bool> isEnabled)
			{
				Text = text;
				OnPress = onPress;
				IsEnabled = isEnabled;
			}
		}
	}
}