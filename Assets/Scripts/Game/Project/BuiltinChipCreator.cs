using System;
using System.Collections.Generic;
using System.Linq;
using DLS.Description;
using Seb.Vis.Text.Rendering;
using UnityEngine;
using static DLS.Graphics.DrawSettings;

namespace DLS.Game
{
	public static class BuiltinChipCreator
	{
		static readonly Color ChipCol_Memory = new(0.25f, 0.35f, 0.5f);
		static readonly Color ChipCol_SplitMerge = new(0.1f, 0.1f, 0.1f); //new(0.8f, 0.8f, 0.8f);

		// Names for the adjustable pin (the first one is used, unless the player has made a chip with that name)
		public static readonly string[] PossiblePinNames = { ChipTypeHelper.GetName(ChipType.Pin), "I/O PIN", "ADJUSTABLE PIN" };

		public static string GetPinName(string[] customChipNames) => PossiblePinNames.FirstOrDefault(n => customChipNames == null || !customChipNames.Contains(n, ChipDescription.NameComparer)) ?? PossiblePinNames[0];

		public static ChipDescription[] CreateAllBuiltinChipDescriptions(string[] customChipNames = null)
		{
			return new[]
			{
				// ---- I/O Pins ----
				CreateAdjustablePin(GetPinName(customChipNames)),
				CreateButton(),
				CreateInputKeyChip(),
				CreatePanelPart(ChipType.Switches),
				CreatePanelPart(ChipType.Dial),
				CreatePanelPart(ChipType.NumberPad),
				// ---- Basic Chips ----
				CreateNand(),
				CreateTristateBuffer(),
				CreateClock(),
				CreatePulse(),
				CreateDice(),
				CreateConstant(ChipType.Constant_1),
				CreateConstant(ChipType.Constant_0),
				// ---- Memory ----
				dev_CreateRAM_8(),
				CreateROM_8(),
				CreateVariablePart(VariablePart.Ram(8, 8)),
				// ---- Merge / Split ----
				CreateVariablePart(VariablePart.Split(4, 1)),
				CreateVariablePart(VariablePart.Split(8, 4)),
				CreateVariablePart(VariablePart.Split(8, 1)),
				CreateVariablePart(VariablePart.Merge(1, 8)),
				CreateVariablePart(VariablePart.Merge(1, 4)),
				CreateVariablePart(VariablePart.Merge(4, 8)),
				// ---- Displays ----
				CreateDisplay7Seg(),
				CreateHexDisplay(),
				CreateDisplayRGB(),
				CreateDisplayDot(),
				CreateDisplayLED(),
				CreateLedBar(),
				CreateTextScreen(),
				// ---- Bus ----
				CreateVariablePart(VariablePart.Bus(1)),
				CreateVariablePart(VariablePart.Bus(4)),
				CreateVariablePart(VariablePart.Bus(8)),
				// ---- Audio ----
				CreateBuzzer()
			};
		}

		// Create a part that can have any number of bits (these aren't necessarily listed in the library)
		public static ChipDescription CreateVariablePart(VariablePart part)
		{
			return part.Type switch
			{
				ChipType.Pin => CreatePin(part),
				ChipType.Bus => CreateBus(part),
				ChipType.BusTerminus => CreateBusTerminus(part),
				ChipType.Ram => CreateRam(part.RamSize),
				_ => CreateBitConversionChip(part)
			};
		}

		static ChipDescription CreateNand()
		{
			Color col = new(0.73f, 0.26f, 0.26f);
			Vector2 size = new(CalculateGridSnappedWidth(GridSize * 8), GridSize * 4);

			PinDescription[] inputPins = { Described(CreatePinDescription("A", 0), "Input A"), Described(CreatePinDescription("B", 1), "Input B") };
			PinDescription[] outputPins = { Described(CreatePinDescription("Y", 2), "Off only while A and B are both on") };

			ChipDescription desc = CreateBuiltinChipDescription(ChipType.Nand, size, col, inputPins, outputPins, pinLabels: PinLabelMode.OnChip, canEnlarge: false);
			desc.Shape = ChipShape.Nand;
			return desc;
		}

		static ChipDescription CreateBuzzer()
		{
			Color col = new(0, 0, 0);

			PinDescription[] inputPins =
			{
				CreatePinDescription("PITCH", 1, PinBitCount.Bit8),
				CreatePinDescription("VOLUME", 0, PinBitCount.Bit4),
			};

			float height = SubChipInstance.MinChipHeightForPins(inputPins, null);
			Vector2 size = new(CalculateGridSnappedWidth(GridSize * 9), height);

			return CreateBuiltinChipDescription(ChipType.Buzzer, size, col, inputPins, null, null, pinLabels: PinLabelMode.OnChip);
		}

		static ChipDescription dev_CreateRAM_8()
		{
			Color col = new(0.85f, 0.45f, 0.3f);

			PinDescription[] inputPins =
			{
				CreatePinDescription("ADDRESS", 0, PinBitCount.Bit8),
				CreatePinDescription("DATA", 1, PinBitCount.Bit8),
				CreatePinDescription("WRITE", 2),
				CreatePinDescription("RESET", 3),
				CreatePinDescription("CLOCK", 4)
			};
			PinDescription[] outputPins = { CreatePinDescription("OUT", 5, PinBitCount.Bit8) };
			Vector2 size = new(GridSize * 10, SubChipInstance.MinChipHeightForPins(inputPins, outputPins));

			return CreateBuiltinChipDescription(ChipType.dev_Ram_8Bit, size, col, inputPins, outputPins, pinLabels: PinLabelMode.OnChip);
		}

		// Every bit has a pin of its own, and keeps it if the size is changed. They are folded into wide pins by default (see PinFolding).
		static ChipDescription CreateRam(RamSize size)
		{
			Color col = ChipCol_Memory;
			PinDescription[] inputPins = CreateNumberedPins("D", FirstDataPinID, size.BitCount).Concat(CreateNumberedPins("A", FirstAddressPinID, size.AddressBitCount, true)).Concat(new[]
			{
				CreatePinDescription("WE", 0),
				CreatePinDescription("CLK", 1)
			}).ToArray();

			PinDescription[] outputPins = CreateNumberedPins("Q", FirstOutputPinID, size.BitCount);
			int sizeTextLength = size.Name.Length - size.Name.IndexOf(' ') - 1;
			Vector2 chipSize = new(GridSize * Mathf.Max(12, sizeTextLength * 2 + 2), SubChipInstance.MinChipHeightForPins(inputPins, outputPins));
			return CreateBuiltinChipDescription(ChipType.Ram, chipSize, col, inputPins, outputPins, pinLabels: PinLabelMode.OnChip, name: size.Name);
		}

		const int FirstDataPinID = 100;
		const int FirstAddressPinID = 200;
		const int FirstOutputPinID = 300;

		// Create pins such as D7 to D0 (a single pin is just called D, unless it must be numbered as well)
		static PinDescription[] CreateNumberedPins(string name, int firstID, int count, bool alwaysNumbered = false)
		{
			if (count == 1 && !alwaysNumbered) return new[] { CreatePinDescription(name, firstID) };
			return Enumerable.Range(0, count).Reverse().Select(i => CreatePinDescription(name + StyledChar.Create(i.ToString(), CharStyle.Subscript), firstID + i)).ToArray();
		}

		static ChipDescription CreateROM_8()
		{
			PinDescription[] inputPins =
			{
				CreatePinDescription("ADDRESS", 0, PinBitCount.Bit8)
			};
			PinDescription[] outputPins =
			{
				CreatePinDescription("OUT B", 1, PinBitCount.Bit8),
				CreatePinDescription("OUT A", 2, PinBitCount.Bit8)
			};

			Color col = ChipCol_Memory;
			Vector2 size = new(GridSize * 12, SubChipInstance.MinChipHeightForPins(inputPins, outputPins));

			return CreateBuiltinChipDescription(ChipType.Rom_256x16, size, col, inputPins, outputPins, pinLabels: PinLabelMode.OnChip);
		}

		static ChipDescription CreateInputKeyChip()
		{
			Color col = new(0.1f, 0.1f, 0.1f);
			PinDescription[] outputPins = { CreatePinDescription("OUT", 0) };

			return CreateBuiltinChipDescription(ChipType.Key, SizeWithPinNames(GridSize * 3, GridSize * 3, null, outputPins), col, null, outputPins, null, NameDisplayLocation.Hidden, PinLabelMode.OnChip);
		}


		static ChipDescription CreateTristateBuffer()
		{
			Color col = new(0.1f, 0.1f, 0.1f);
			Vector2 size = new(CalculateGridSnappedWidth(1.5f), GridSize * 5);

			PinDescription[] inputPins = { Described(CreatePinDescription("IN", 0), "The value to pass through"), Described(CreatePinDescription("ENABLE", 1), "Enable: OUT gives IN while on, and lets go of the wire while off") };
			PinDescription[] outputPins = { Described(CreatePinDescription("OUT", 2), "IN, while ENABLE is on (otherwise not driven, so other parts can use the wire)") };

			return CreateBuiltinChipDescription(ChipType.TriStateBuffer, size, col, inputPins, outputPins, pinLabels: PinLabelMode.OnChip);
		}

		static ChipDescription CreateClock()
		{
			Vector2 size = new(GridHelper.SnapToGrid(1), GridSize * 3);
			Color col = new(0.1f, 0.1f, 0.1f);
			PinDescription[] outputPins = { CreatePinDescription("CLK", 0) };

			return CreateBuiltinChipDescription(ChipType.Clock, size, col, null, outputPins, pinLabels: PinLabelMode.OnChip, canEnlarge: false);
		}

		static ChipDescription CreateConstant(ChipType type)
		{
			Color col = new(0.1f, 0.1f, 0.1f);
			PinDescription[] outputPins = { CreatePinDescription("OUT", 0) };

			// (name of the pin isn't printed on it, since the large 1 or 0 already says everything)
			return CreateBuiltinChipDescription(type, Vector2.one * (GridSize * 3), col, null, outputPins);
		}

		static ChipDescription CreatePulse()
		{
			Color col = new(0.1f, 0.1f, 0.1f);
			PinDescription[] inputPins = { CreatePinDescription("IN", 0) };
			PinDescription[] outputPins = { CreatePinDescription("OUT", 1) };
			Vector2 size = SizeWithPinNames(GridSize * 5, GridSize * 3, inputPins, outputPins);

			return CreateBuiltinChipDescription(ChipType.Pulse, size, col, inputPins, outputPins, pinLabels: PinLabelMode.OnChip, canEnlarge: false);
		}

		static ChipDescription CreateBitConversionChip(VariablePart part)
		{
			bool isMerger = part.Type == ChipType.Merge;
			int[] legSizes = part.GetLegSizes();
			PinDescription[] wholePin = { CreatePinDescription(GetPinName(0, 1, !isMerger), isMerger ? legSizes.Length : 0, (PinBitCount)part.BitCount) };
			PinDescription[] legs = legSizes.Select((size, i) => CreatePinDescription(GetPinName(i, legSizes.Length, isMerger), isMerger ? i : i + 1, (PinBitCount)size)).ToArray();

			PinDescription[] inputPins = isMerger ? legs : wholePin;
			PinDescription[] outputPins = isMerger ? wholePin : legs;
			float height = SubChipInstance.MinChipHeightForPins(inputPins, outputPins);
			Vector2 size = new(GridSize * 9, height);

			return CreateBuiltinChipDescription(part.Type, size, ChipCol_SplitMerge, inputPins, outputPins, name: part.Name);
		}

		static string GetPinName(int pinIndex, int pinCount, bool isInput)
		{
			const int numLetters = 26;
			string name = isInput ? "IN" : "OUT";
			if (pinCount == 1) return name;

			int index = pinCount - pinIndex - 1;
			return name + " " + (pinCount <= numLetters ? (char)('A' + index) : index);
		}

		static ChipDescription CreateDisplay7Seg()
		{
			PinDescription[] inputPins =
			{
				CreatePinDescription("A", 0),
				CreatePinDescription("B", 1),
				CreatePinDescription("C", 2),
				CreatePinDescription("D", 3),
				CreatePinDescription("E", 4),
				CreatePinDescription("F", 5),
				CreatePinDescription("G", 6),
				CreatePinDescription("COL", 7)
			};

			Color col = new(0.1f, 0.1f, 0.1f);
			float height = SubChipInstance.MinChipHeightForPins(inputPins, null);
			Vector2 size = new(GridSize * 10, height);
			float displayWidth = size.x - GridSize * 2;

			DisplayDescription[] displays =
			{
				new()
				{
					Position = Vector2.zero,
					Scale = displayWidth,
					SubChipID = -1
				}
			};
			return CreateBuiltinChipDescription(ChipType.SevenSegmentDisplay, size, col, inputPins, null, displays, NameDisplayLocation.Hidden, PinLabelMode.OnChip, false);
		}

		static ChipDescription CreateHexDisplay()
		{
			PinDescription[] inputPins = { CreatePinDescription("IN", 0, PinBitCount.Bit8) };

			Color col = new(0.1f, 0.1f, 0.1f);
			const float displayWidth = GridSize * 12;
			float height = displayWidth * HexDisplayHeightAspect + GridSize;
			Vector2 size = SizeWithPinNames(displayWidth, Mathf.CeilToInt(height / GridSize) * GridSize, inputPins, null);

			DisplayDescription[] displays =
			{
				new()
				{
					Position = Vector2.zero,
					Scale = displayWidth,
					SubChipID = -1
				}
			};

			return CreateBuiltinChipDescription(ChipType.HexDisplay, size, col, inputPins, null, displays, NameDisplayLocation.Hidden, PinLabelMode.OnChip, false);
		}

		static ChipDescription CreateDisplayRGB()
		{
			float height = GridSize * 21;
			float displayWidth = height - GridSize * 2;

			Color col = new(0.1f, 0.1f, 0.1f);

			PinDescription[] inputPins =
			{
				CreatePinDescription("ADDRESS", 0, PinBitCount.Bit8),
				CreatePinDescription("RED", 1, PinBitCount.Bit4),
				CreatePinDescription("GREEN", 2, PinBitCount.Bit4),
				CreatePinDescription("BLUE", 3, PinBitCount.Bit4),
				CreatePinDescription("RESET", 4),
				CreatePinDescription("WRITE", 5),
				CreatePinDescription("REFRESH", 6),
				CreatePinDescription("CLOCK", 7)
			};

			PinDescription[] outputPins =
			{
				CreatePinDescription("R OUT", 8, PinBitCount.Bit4),
				CreatePinDescription("G OUT", 9, PinBitCount.Bit4),
				CreatePinDescription("B OUT", 10, PinBitCount.Bit4)
			};

			DisplayDescription[] displays =
			{
				new()
				{
					Position = Vector2.zero,
					Scale = displayWidth,
					SubChipID = -1
				}
			};

			Vector2 size = SizeWithPinNames(displayWidth, height, inputPins, outputPins);
			return CreateBuiltinChipDescription(ChipType.DisplayRGB, size, col, inputPins, outputPins, displays, NameDisplayLocation.Hidden, PinLabelMode.OnChip);
		}

		static ChipDescription CreateDisplayDot()
		{
			PinDescription[] inputPins =
			{
				CreatePinDescription("ADDRESS", 0, PinBitCount.Bit8),
				CreatePinDescription("PIXEL", 1),
				CreatePinDescription("RESET", 2),
				CreatePinDescription("WRITE", 3),
				CreatePinDescription("REFRESH", 4),
				CreatePinDescription("CLOCK", 5)
			};

			PinDescription[] outputPins =
			{
				CreatePinDescription("OUT", 6)
			};

			float height = SubChipInstance.MinChipHeightForPins(inputPins, null);
			float displayWidth = height - GridSize * 2;

			Color col = new(0.1f, 0.1f, 0.1f);
			Vector2 size = SizeWithPinNames(displayWidth, height, inputPins, outputPins);


			DisplayDescription[] displays =
			{
				new()
				{
					Position = Vector2.zero,
					Scale = displayWidth,
					SubChipID = -1
				}
			};

			return CreateBuiltinChipDescription(ChipType.DisplayDot, size, col, inputPins, outputPins, displays, NameDisplayLocation.Hidden, PinLabelMode.OnChip);
		}

		// Pins aren't chips, but it's convenient to treat them as such
		static ChipDescription CreatePin(VariablePart part)
		{
			bool isTwoWay = part.IsInput && part.IsOutput;
			PinDescription pin = CreatePinDescription(PinLayoutHelper.GetDefaultName(part.IsInput, isTwoWay), 0, (PinBitCount)part.BitCount);
			pin.IsTwoWay = isTwoWay;
			pin.IsTall = DevPinInstance.IsTallByDefault(pin.BitCount);
			return CreatePinPart(ChipType.Pin, part.Name, pin, part.IsInput);
		}

		static ChipDescription CreateButton()
		{
			PinDescription pin = CreatePinDescription(PinLayoutHelper.DefaultInputPinName, 0);
			pin.IsButton = true;
			return CreatePinPart(ChipType.Button, ChipTypeHelper.GetName(ChipType.Button), pin, true);
		}

		// A pin that takes its direction and number of bits from the first thing that it's connected to
		public static ChipDescription CreateAdjustablePin(string name)
		{
			PinDescription pin = CreatePinDescription(PinLayoutHelper.DefaultUnsetPinName, 0);
			pin.IsUnset = true;
			return CreatePinPart(ChipType.Pin, name, pin, true);
		}

		static ChipDescription CreatePinPart(ChipType type, string name, PinDescription pin, bool isInput)
		{
			PinDescription[] pins = { pin };
			return CreateBuiltinChipDescription(type, Vector2.zero, Color.clear, isInput ? pins : null, isInput ? null : pins, name: name);
		}

		static Vector2 BusChipSize(VariablePart part) => new(GridSize * 2, GridSize * PinLayoutHelper.PinCellCount((PinBitCount)part.BitCount));

		static readonly Color ChipCol_Bus = new(0.1f, 0.1f, 0.1f);

		static ChipDescription CreateBus(VariablePart part)
		{
			PinBitCount bitCount = (PinBitCount)part.BitCount;
			PinDescription[] inputs = { CreatePinDescription(part.Name + " (Hidden)", 0, bitCount) };
			PinDescription[] outputs = { CreatePinDescription(part.Name, 1, bitCount) };
			return CreateBuiltinChipDescription(part.Type, BusChipSize(part), ChipCol_Bus, inputs, outputs, null, NameDisplayLocation.Hidden, name: part.Name);
		}

		static ChipDescription CreateBusTerminus(VariablePart part)
		{
			PinDescription[] inputs = { CreatePinDescription(VariablePart.Bus(part.BitCount).Name, 0, (PinBitCount)part.BitCount) };
			return CreateBuiltinChipDescription(part.Type, BusChipSize(part), ChipCol_Bus, inputs, null, null, NameDisplayLocation.Hidden, name: part.Name);
		}

		static ChipDescription CreateDisplayLED()
		{
			PinDescription[] inputPins =
			{
				CreatePinDescription("IN", 0)
			};

			float height = SubChipInstance.MinChipHeightForPins(inputPins, null);
			float displayWidth = height - GridSize * 0.5f;

			Color col = new(0.1f, 0.1f, 0.1f);
			Vector2 size = SizeWithPinNames(height, height, inputPins, null);


			DisplayDescription[] displays =
			{
				new()
				{
					Position = Vector2.zero,
					Scale = displayWidth,
					SubChipID = -1
				}
			};

			return CreateBuiltinChipDescription(ChipType.DisplayLED, size, col, inputPins, null, displays, NameDisplayLocation.Hidden, PinLabelMode.OnChip, false);
		}

		// ---- Parts added in 1.9.0 (they draw themselves as a display, so that they can also be shown on a chip they're inside of) ----

		// SWITCHES, DIAL and NUMBER PAD: one 8-bit output, set with the mouse
		static ChipDescription CreatePanelPart(ChipType type)
		{
			PinDescription[] outputPins = { CreatePinDescription("OUT", 0, PinBitCount.Bit8) };
			Vector2 face = Graphics.PanelParts.FaceSize(type);
			float height = Mathf.Max(SubChipInstance.MinChipHeightForPins(null, outputPins), GridHelper.SnapToGrid(face.y + GridSize * 2));
			Vector2 size = SizeWithPinNames(face.x + GridSize, height, null, outputPins);
			DisplayDescription[] displays = { new() { Position = Vector2.zero, Scale = face.x, SubChipID = -1 } };
			return CreateBuiltinChipDescription(type, size, new Color(0.12f, 0.12f, 0.12f), null, outputPins, displays, NameDisplayLocation.Hidden, PinLabelMode.OnChip);
		}

		static ChipDescription CreateLedBar()
		{
			PinDescription[] inputPins = { CreatePinDescription("IN", 0, PinBitCount.Bit8) };
			const float width = GridSize * 16;
			float height = SubChipInstance.MinChipHeightForPins(inputPins, null);
			Vector2 size = SizeWithPinNames(width + GridSize, height, inputPins, null);
			DisplayDescription[] displays = { new() { Position = Vector2.zero, Scale = width, SubChipID = -1 } };
			return CreateBuiltinChipDescription(ChipType.LedBar, size, new Color(0.1f, 0.1f, 0.1f), inputPins, null, displays, NameDisplayLocation.Hidden, PinLabelMode.OnChip);
		}

		static ChipDescription CreateDice()
		{
			PinDescription[] inputPins = { CreatePinDescription("CLK", 0) };
			PinDescription[] outputPins = { CreatePinDescription("OUT", 1, PinBitCount.Bit8) };
			float height = Mathf.Max(SubChipInstance.MinChipHeightForPins(inputPins, outputPins), GridSize * 6);
			const float face = GridSize * 4;
			Vector2 size = SizeWithPinNames(face + GridSize, height, inputPins, outputPins);
			DisplayDescription[] displays = { new() { Position = Vector2.zero, Scale = face, SubChipID = -1 } };
			return CreateBuiltinChipDescription(ChipType.Dice, size, new Color(0.55f, 0.1f, 0.1f), inputPins, outputPins, displays, NameDisplayLocation.Hidden, PinLabelMode.OnChip);
		}

		static ChipDescription CreateTextScreen()
		{
			PinDescription[] inputPins =
			{
				CreatePinDescription("CHAR", 0, PinBitCount.Bit8),
				CreatePinDescription("WRITE", 1),
				CreatePinDescription("CLEAR", 2),
				CreatePinDescription("CLK", 3)
			};
			float width = Simulation.TextScreen.Columns * Graphics.PanelParts.ScreenCellWidth;
			float screenHeight = width * Graphics.PanelParts.ScreenAspect;
			float height = Mathf.Max(SubChipInstance.MinChipHeightForPins(inputPins, null), GridHelper.SnapToGrid(screenHeight + GridSize * 2));
			Vector2 size = SizeWithPinNames(width + GridSize, height, inputPins, null);
			DisplayDescription[] displays = { new() { Position = Vector2.zero, Scale = width, SubChipID = -1 } };
			return CreateBuiltinChipDescription(ChipType.TextScreen, size, new Color(0.1f, 0.1f, 0.1f), inputPins, null, displays, NameDisplayLocation.Hidden, PinLabelMode.OnChip);
		}

		static ChipDescription CreateBuiltinChipDescription(ChipType type, Vector2 size, Color col, PinDescription[] inputs, PinDescription[] outputs, DisplayDescription[] displays = null, NameDisplayLocation nameLoc = NameDisplayLocation.Centre, PinLabelMode pinLabels = PinLabelMode.Popup, bool canEnlarge = true, string name = null)
		{
			name ??= ChipTypeHelper.GetName(type);
			ValidatePinIDs(inputs, outputs, name);

			ChipDescription desc = new()
			{
				Name = name,
				NameLocation = nameLoc,
				PinLabels = pinLabels,
				Colour = col,
				Size = new Vector2(size.x, size.y),
				InputPins = inputs ?? Array.Empty<PinDescription>(),
				OutputPins = outputs ?? Array.Empty<PinDescription>(),
				SubChips = Array.Empty<SubChipDescription>(),
				Wires = Array.Empty<WireDescription>(),
				Displays = displays,
				ChipType = type
			};

			// Enlarge if needed to fit the names of the pins (otherwise, the name of the chip and its display will be shrunk when drawing them)
			if (pinLabels != PinLabelMode.Popup && canEnlarge) desc.Size = Vector2.Max(desc.Size, PinLayoutHelper.CalculateMinChipSize(desc));
			return desc;
		}

		// Get size that has enough space for the names of the pins on either side of the contents
		static Vector2 SizeWithPinNames(float contentWidth, float height, PinDescription[] inputs, PinDescription[] outputs)
		{
			PinLayoutHelper.LabelInsets insets = PinLayoutHelper.CalculateLabelInsets(new ChipDescription
			{
				ChipType = ChipType.Key, // (any type other than custom will do, since the names are always printed on those)
				PinLabels = PinLabelMode.OnChip,
				InputPins = inputs ?? Array.Empty<PinDescription>(),
				OutputPins = outputs ?? Array.Empty<PinDescription>()
			});

			float border = GridSize * 0.5f;
			float width = contentWidth + Mathf.Max(border, insets.Left) + Mathf.Max(border, insets.Right);
			return new Vector2(Mathf.CeilToInt(width / GridSize - 0.01f) * GridSize, height);
		}

		static PinDescription CreatePinDescription(string name, int id, PinBitCount bitCount = PinBitCount.Bit1) =>
			new(
				name,
				id,
				Vector2.zero,
				bitCount,
				PinColour.Red,
				PinValueDisplayMode.Off
			);

		static PinDescription Described(PinDescription pin, string notes)
		{
			pin.Notes = notes;
			return pin;
		}

		static float CalculateGridSnappedWidth(float desiredWidth) =>
			// Calculate width such that spacing between an input and output pin on chip will align with grid
			GridHelper.SnapToGridForceEven(desiredWidth) - (ChipOutlineWidth - 2 * SubChipPinInset);

		static void ValidatePinIDs(PinDescription[] inputs, PinDescription[] outputs, string chipName)
		{
			HashSet<int> pinIDs = new();

			AddPins(inputs);
			AddPins(outputs);
			return;

			void AddPins(PinDescription[] pins)
			{
				if (pins == null) return;
				foreach (PinDescription pin in pins)
				{
					if (!pinIDs.Add(pin.ID))
					{
						throw new Exception($"Pin has duplicate ID ({pin.ID}) in builtin chip: {chipName}");
					}
				}
			}
		}
	}
}