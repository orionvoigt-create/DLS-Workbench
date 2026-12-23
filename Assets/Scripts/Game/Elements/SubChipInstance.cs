using System;
using System.Collections.Generic;
using System.Linq;
using DLS.Description;
using DLS.Graphics;
using DLS.SaveSystem;
using Seb.Helpers;
using Seb.Types;
using UnityEngine;
using Exception = System.Exception;

namespace DLS.Game
{
	public class SubChipInstance : IMoveable
	{
		public readonly PinInstance[] AllPins;
		public readonly ChipType ChipType;
		public readonly ChipDescription OriginalDescription; // from the library
		public readonly int[][] FoldedPins; // null if there aren't any

		public readonly List<DisplayInstance> Displays;
		public readonly SubChipDescription InitialSubChipDesc;
		public readonly PinInstance[] InputPins;

		public readonly uint[] InternalData;
		public readonly bool IsBus;

		public readonly string MultiLineName;
		public readonly PinInstance[] OutputPins;
		public string activationKeyString; // input char for the 'key chip' type (stored as string to avoid allocating when drawing)
		public string Label;
		public string ProgramName; // name of the program that's stored in a ROM (may be null)
		public string ProgramSource; // the program in words that was loaded into a ROM, and its language (may be null)
		public string ProgramLanguage;
		public RowNote[] RowNotes; // notes beside the rows of a ROM (may be null)

		public SubChipInstance(ChipDescription description, SubChipDescription subChipDesc)
		{
			InitialSubChipDesc = subChipDesc;
			ChipType = description.ChipType;
			OriginalDescription = description;
			FoldedPins = PinFolding.GetValidFolds(description, subChipDesc.FoldedPins);
			Description = PinFolding.CreateFoldedVersion(description, FoldedPins);
			Position = subChipDesc.Position;
			ID = subChipDesc.ID;
			Label = subChipDesc.Label;
			ProgramName = subChipDesc.ProgramName;
			ProgramSource = subChipDesc.ProgramSource;
			ProgramLanguage = subChipDesc.ProgramLanguage;
			RowNotes = subChipDesc.RowNotes;
			IsBus = ChipTypeHelper.IsBusType(ChipType);
			Orientation = new Orientation(subChipDesc.Turns, subChipDesc.IsMirrored);
			MultiLineName = CreateMultiLineName(description.Name);

			InputPins = CreatePinInstances(Description.InputPins, true);
			OutputPins = CreatePinInstances(Description.OutputPins, false);
			AllPins = InputPins.Concat(OutputPins).ToArray();
			UpdatePinLayout();
			LoadOutputPinColours(subChipDesc.OutputPinColourInfo);
			LoadUnusedPins(subChipDesc.UnusedPins);

			// Displays
			Displays = CreateDisplayInstances(description);

			// Load internal data (or create default in case missing)
			if (subChipDesc.InternalData == null || subChipDesc.InternalData.Length == 0)
			{
				InternalData = DescriptionCreator.CreateDefaultInstanceData(description.ChipType);
			}
			else
			{
				InternalData = new uint[subChipDesc.InternalData.Length];
				Array.Copy(subChipDesc.InternalData, InternalData, InternalData.Length);

				if (ChipType == ChipType.Key)
				{
					SetKeyChipActivationChar((char)subChipDesc.InternalData[0]);
				}

				if (IsBus && InternalData.Length > 1)
				{
					foreach (PinInstance pin in AllPins)
					{
						pin.SetBusFlip(BusIsFlipped);
					}
				}
			}

			PinInstance[] CreatePinInstances(PinDescription[] pinDescriptions, bool isInputPin)
			{
				int num = pinDescriptions.Length;
				PinInstance[] pins = new PinInstance[pinDescriptions.Length];

				for (int i = 0; i < num; i++)
				{
					PinDescription desc = pinDescriptions[i];
					PinAddress address = new(subChipDesc.ID, desc.ID);
					pins[i] = new PinInstance(desc, address, this, !isInputPin);
				}

				return pins;
			}
		}

		// Same as in the library, except that pins which have been folded are a single one here
		public ChipDescription Description { get; private set; }

		public int LinkedBusPairID => IsBus ? (int)InternalData[0] : -1;
		public bool BusIsFlipped => IsBus && InternalData.Length > 1 && InternalData[1] == 1;
		public Vector2 Size => Orientation.ApplyToSize(Description.Size);

		// Which way has this been turned? (buses can only be flipped, see FlipBus)
		public Orientation Orientation { get; private set; }

		public void SetOrientation(Orientation orientation)
		{
			if (IsBus) return;
			Orientation = orientation;
			UpdatePinLayout();
		}

		public Vector2 MinSize => PinLayoutHelper.CalculateMinChipSize(OriginalDescription);
		public bool HasPrintedPinNames { get; private set; }
		public bool HasPrintedPinNumbers => Description.PinLabels == PinLabelMode.OnChipNumbered;
		public PinLayoutHelper.LabelInsets LabelInsets { get; private set; }
		public PinLayoutHelper.LabelInsets UnturnedLabelInsets { get; private set; } // (without taking the orientation into account)
		public Vector2 Position { get; set; }

		public Vector2 MoveStartPosition { get; set; }
		public Vector2 StraightLineReferencePoint { get; set; }
		public int ID { get; }

		public bool IsSelected { get; set; }
		public bool HasReferencePointForStraightLineMovement { get; set; }
		public bool IsValidMovePos { get; set; }

		public Bounds2D BoundingBox => CreateBoundingBox(0);
		public Bounds2D SelectionBoundingBox => CreateBoundingBox(DrawSettings.SelectionBoundsPadding);
		public bool IsObstacle => true;

		public Vector2 SnapPoint
		{
			get
			{
				if (AllPins.Length == 0) return Position;

				// Wires leave horizontally from pins on the left/right edges, and vertically from pins on the top/bottom edges.
				// So, we want the former to be aligned with the grid on the y axis, and the latter on the x axis.
				Vector2 snapPoint = AllPins[0].GetWorldPos();
				PinInstance verticalEdgePin = Array.Find(AllPins, p => p.IsOnVerticalEdge);
				PinInstance horizontalEdgePin = Array.Find(AllPins, p => !p.IsOnVerticalEdge);
				if (verticalEdgePin != null) snapPoint.y = verticalEdgePin.GetWorldPos().y;
				if (horizontalEdgePin != null) snapPoint.x = horizontalEdgePin.GetWorldPos().x;
				return snapPoint;
			}
		}

		public bool ShouldBeIncludedInSelectionBox(Vector2 selectionCentre, Vector2 selectionSize) => Maths.PointInBox2D(Position, selectionCentre, selectionSize);

		public void SetLinkedBusPair(SubChipInstance busPair)
		{
			if (!IsBus) throw new Exception("Can't link bus to non-bus chip");

			InternalData[0] = (uint)busPair.ID;
		}

		public void SetKeyChipActivationChar(char c)
		{
			if (ChipType != ChipType.Key) throw new Exception("Expected KeyChip type, but instead got: " + ChipType);
			activationKeyString = c.ToString();
			InternalData[0] = c;
		}

		// Update pins to match the layout, names, and label settings currently stored in the chip description
		public void UpdatePinLayout()
		{
			if (FoldedPins != null)
			{
				UpdateFoldedPinLayout();
				return;
			}

			PinLayoutHelper.PinPlacement[] placements = PinLayoutHelper.CalculateLayout(Description);
			int[] pinNumbers = PinLayoutHelper.CalculatePinNumbers(placements);

			for (int i = 0; i < AllPins.Length; i++)
			{
				AllPins[i].Name = PinLayoutHelper.GetPin(Description, i).Name;
				PinLayoutHelper.PinPlacement placement = Orientation.Apply(placements[i]);
				AllPins[i].Side = placement.Side;
				AllPins[i].EdgeOffset = placement.EdgeOffset;
				AllPins[i].NumberLabel = pinNumbers[i].ToString();
			}

			HasPrintedPinNames = PinLayoutHelper.ShouldPrintPinNames(Description);
			UnturnedLabelInsets = PinLayoutHelper.CalculateLabelInsets(Description);
			LabelInsets = Orientation.Apply(UnturnedLabelInsets);
		}

		void UpdateFoldedPinLayout()
		{
			Description = PinFolding.CreateFoldedVersion(OriginalDescription, FoldedPins);
			PinFolding.PlacedPin[] placedPins = PinFolding.CalculateLayout(OriginalDescription, Description, FoldedPins);

			HasPrintedPinNames = PinLayoutHelper.ShouldPrintPinNames(OriginalDescription);
			PinLayoutHelper.LabelInsets insets = PinLayoutHelper.CalculateLabelInsets(OriginalDescription);

			for (int i = 0; i < AllPins.Length; i++)
			{
				PinInstance pin = AllPins[i];
				pin.Name = PinLayoutHelper.GetPin(Description, i).Name;
				pin.ShortName = null;

				if (HasPrintedPinNames && placedPins[i].NumberLabel == null)
				{
					// If there's no space for the name, then leave out the numbers
					PinLayoutHelper.LabelInsets largerInsets = PinLayoutHelper.AddLabel(insets, placedPins[i].Placement.Side, pin.Name);
					if (!PinLayoutHelper.HasSpaceForName(OriginalDescription, largerInsets)) pin.ShortName = PinFolding.RemoveNumbers(pin.Name);
					insets = PinLayoutHelper.AddLabel(insets, placedPins[i].Placement.Side, pin.PrintedName);
				}

				PinLayoutHelper.PinPlacement placement = Orientation.Apply(placedPins[i].Placement);
				pin.Side = placement.Side;
				pin.EdgeOffset = placement.EdgeOffset;
				pin.NumberLabel = placedPins[i].NumberLabel;
			}

			UnturnedLabelInsets = insets;
			LabelInsets = Orientation.Apply(insets);
		}

		// Min chip height based on input and output pins
		public static float MinChipHeightForPins(PinDescription[] inputs, PinDescription[] outputs) => Mathf.Max(MinChipHeightForPins(inputs), MinChipHeightForPins(outputs));

		public static float MinChipHeightForPins(PinDescription[] pins)
		{
			if (pins == null || pins.Length == 0) return 0;
			return CalculateDefaultPinLayout(pins.Select(p => p.BitCount).ToArray()).chipHeight;
		}

		// Calculate minimal height of chip to fit the given pins, and calculate their y positions (in grid space)
		public static (float chipHeight, float[] pinGridY) CalculateDefaultPinLayout(PinBitCount[] pins)
		{
			int gridY = 0; // top
			float[] pinGridYVals = new float[pins.Length];

			for (int i = 0; i < pins.Length; i++)
			{
				int pinGridHeight = PinLayoutHelper.PinCellCount(pins[i]);

				pinGridYVals[i] = gridY - pinGridHeight / 2f;
				gridY -= pinGridHeight;
			}

			float height = Mathf.Abs(gridY) * DrawSettings.GridSize;
			return (height, pinGridYVals);
		}

		static List<DisplayInstance> CreateDisplayInstances(ChipDescription chipDesc)
		{
			List<DisplayInstance> list = new();
			if (chipDesc.HasDisplay())
			{
				foreach (DisplayDescription displayDesc in chipDesc.Displays)
				{
					try
					{
						list.Add(CreateDisplayInstance(displayDesc, chipDesc));
					}
					catch (Exception e)
					{
						Debug.Log("Failed to create display (this is expected if display has been deleted by player). Error: " + e.Message);
					}
				}
			}

			return list;
		}

		static DisplayInstance CreateDisplayInstance(DisplayDescription displayDesc, ChipDescription chipDesc)
		{
			DisplayInstance instance = new();
			instance.Desc = displayDesc;
			instance.DisplayType = chipDesc.ChipType;

			if (chipDesc.ChipType == ChipType.Custom)
			{
				ChipDescription childDesc = GetDescriptionOfDisplayedSubChip(chipDesc, displayDesc.SubChipID);
				instance.ChildDisplays = CreateDisplayInstances(childDesc);
			}


			return instance;
		}


		static ChipDescription GetDescriptionOfDisplayedSubChip(ChipDescription chipDesc, int subchipID)
		{
			ChipLibrary library = Project.ActiveProject.chipLibrary;

			foreach (SubChipDescription subchipDesc in chipDesc.SubChips)
			{
				if (subchipDesc.ID == subchipID)
				{
					return library.GetChipDescription(subchipDesc.Name);
				}
			}

			throw new Exception("Chip for display not found " + chipDesc.Name + " subchip id: " + subchipID);
		}

		// Everything that the player can change about this subchip must be included here (except for its position, see ChipContentHash)
		public void AddToHash(ref ChipContentHash.Hasher hasher)
		{
			hasher.Add(Description.Name);
			hasher.Add(Label);
			hasher.Add(ProgramName);
			hasher.Add(ProgramSource);
			hasher.Add(ProgramLanguage);
			foreach (RowNote note in RowNotes ?? Array.Empty<RowNote>())
			{
				hasher.Add(note.Row);
				hasher.Add(note.Text);
			}

			hasher.Add(Orientation.Turns);
			hasher.Add(Orientation.IsMirrored);

			if (InternalData != null)
			{
				foreach (uint value in InternalData) hasher.Add(value);
			}

			foreach (int[] fold in FoldedPins ?? Array.Empty<int[]>())
			{
				hasher.Add(fold.Length);
				foreach (int pinID in fold) hasher.Add(pinID);
			}

			foreach (PinInstance pin in AllPins)
			{
				if (pin.IsMarkedUnused) hasher.Add(pin.Address.PinID);
			}

			if (IsBus) return; // (colour of a bus depends on the signal it receives)
			foreach (PinInstance pin in OutputPins) hasher.Add((int)pin.Colour);
			foreach (PinInstance pin in InputPins)
			{
				if (pin.IsTwoWay) hasher.Add((int)pin.Colour);
			}
		}

		// Set everything that the player can change about this subchip (except for its position)
		public void ApplyProperties(SubChipDescription desc)
		{
			Label = desc.Label;
			ProgramName = desc.ProgramName;
			ProgramSource = desc.ProgramSource;
			ProgramLanguage = desc.ProgramLanguage;
			RowNotes = desc.RowNotes;
			LoadOutputPinColours(desc.OutputPinColourInfo);
			LoadUnusedPins(desc.UnusedPins);
			SetOrientation(new Orientation(desc.Turns, desc.IsMirrored));
			if (InternalData == null || desc.InternalData == null) return;

			if (IsBus)
			{
				if (InternalData.Length > 1 && desc.InternalData[1] != InternalData[1]) FlipBus();
				return;
			}

			Array.Copy(desc.InternalData, InternalData, InternalData.Length);
			if (ChipType == ChipType.Key) Project.ActiveProject.NotifyKeyChipBindingChanged(this, (char)InternalData[0]);
			else if (ChipType == ChipType.Pulse) Project.ActiveProject.NotifyPulseWidthChanged(this, InternalData[0]);
			else if (ChipType == ChipType.Clock) Project.ActiveProject.NotifyClockSpeedChanged(this, InternalData[0]);
			else if (ChipType is ChipType.DisplayLED or ChipType.LedBar) Project.ActiveProject.NotifyLEDColourChanged(this, InternalData[0]);
			else if (ChipType == ChipType.Rom_256x16) Project.ActiveProject.NotifyRomContentsEdited(this);
		}

		void LoadUnusedPins(int[] pinIDs)
		{
			foreach (PinInstance pin in AllPins) pin.IsMarkedUnused = pinIDs != null && Array.IndexOf(pinIDs, pin.Address.PinID) != -1;
		}

		Bounds2D CreateBoundingBox(float pad)
		{
			Vector2 halfSize = (Size + Vector2.one * (DrawSettings.ChipOutlineWidth + pad)) / 2;
			Vector2 min = Position - halfSize;
			Vector2 max = Position + halfSize;

			// Extend bounds on the sides that have pins sticking out
			bool inputsHidden = ChipTypeHelper.IsBusOriginType(ChipType);
			bool left = false, right = false, top = false, bottom = false;

			foreach (PinInstance pin in AllPins)
			{
				if (inputsHidden && !pin.IsSourcePin) continue;
				left |= pin.Side == PinSide.Left;
				right |= pin.Side == PinSide.Right;
				top |= pin.Side == PinSide.Top;
				bottom |= pin.Side == PinSide.Bottom;
			}

			if (left) min.x -= DrawSettings.PinRadius;
			if (right) max.x += DrawSettings.PinRadius;
			if (top) max.y += DrawSettings.PinRadius;
			if (bottom) min.y -= DrawSettings.PinRadius;

			return new Bounds2D(min, max);
		}

		// Min size for a chip with the classic pin layout, and no on-chip pin labels (otherwise see PinLayoutHelper.CalculateMinChipSize)
		public static Vector2 CalculateMinChipSize(PinDescription[] inputPins, PinDescription[] outputPins, string unformattedName)
		{
			float minHeightForPins = MinChipHeightForPins(inputPins, outputPins);
			string multiLineName = CreateMultiLineName(unformattedName);
			bool hasMultiLineName = multiLineName != unformattedName;
			float minNameHeight = DrawSettings.GridSize * (hasMultiLineName ? 4 : 3);

			Vector2 nameDrawBoundsSize = DevSceneDrawer.CalculateChipNameBounds(multiLineName);

			float sizeX = Mathf.Max(nameDrawBoundsSize.x + DrawSettings.GridSize, DrawSettings.PinRadius * 4);
			float sizeY = Mathf.Max(minNameHeight, minHeightForPins);

			return new Vector2(sizeX, sizeY);
		}


		public static float PinHeightFromBitCount(PinBitCount bitCount)
		{
			return bitCount switch
			{
				PinBitCount.Bit1 => DrawSettings.PinRadius * 2,
				<= PinBitCount.Bit4 => DrawSettings.PinHeight4Bit,
				_ => DrawSettings.PinHeight8Bit
			};
		}

		// Split chip name into two lines (if contains a space character)
		public static string CreateMultiLineName(string name)
		{
			// If name is short, or contains no spaces, then just keep on single line
			if (name.Length <= 6 || !name.Contains(' ')) return name;

			string[] lines = { name };
			float bestSplitPenalty = float.MaxValue;

			for (int i = 0; i < name.Length; i++)
			{
				if (name[i] == ' ')
				{
					string lineA = name.Substring(0, i).Trim();
					string lineB = name.Substring(i).Trim();
					int lenDiff = lineA.Length - lineB.Length;
					float splitPenalty = Mathf.Abs(lenDiff);
					if (splitPenalty < bestSplitPenalty)
					{
						lines = new[] { lineA, lineB };
						bestSplitPenalty = splitPenalty;
					}
				}
			}


			// Pad lines with spaces to centre justify
			string formatted = "";
			int longestLine = lines.Max(l => l.Length);

			for (int i = 0; i < lines.Length; i++)
			{
				string line = lines[i];
				int numPadChars = longestLine - line.Length;
				int numPadLeft = numPadChars / 2;
				int numPadRight = numPadChars - numPadLeft;
				line = line.PadLeft(line.Length + numPadLeft, ' ');
				line = line.PadRight(line.Length + numPadRight, ' ');

				// Add half space tag to center if padding is uneven
				if (numPadLeft < numPadRight)
				{
					line = "<halfSpace>" + line;
				}

				formatted += line;
				if (i < lines.Length - 1) formatted += "\n";
			}

			return formatted;
		}

		public void FlipBus()
		{
			if (!IsBus) throw new Exception("Can't flip non-bus type");

			bool isFlipped = !BusIsFlipped;
			InternalData[1] = isFlipped ? 1u : 0;

			foreach (PinInstance pin in AllPins)
			{
				pin.SetBusFlip(isFlipped);
			}
		}

		// All pins that can send a signal, for which the colour can thus be chosen by the player
		public IEnumerable<PinInstance> GetSendingPins() => OutputPins.Concat(InputPins.Where(p => p.IsTwoWay));

		void LoadOutputPinColours(OutputPinColourInfo[] cols)
		{
			if (cols == null) return;

			foreach (PinInstance pin in GetSendingPins())
			{
				foreach (OutputPinColourInfo colInfo in cols)
				{
					if (colInfo.PinID == pin.Address.PinID)
					{
						pin.Colour = colInfo.PinColour;
					}
				}
			}
		}
	}
}