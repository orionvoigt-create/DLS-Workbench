using System;
using System.Collections.Generic;
using System.Linq;
using DLS.Description;
using DLS.Game;
using UnityEngine;
using Random = System.Random;

namespace DLS.SaveSystem
{
	public static class DescriptionCreator
	{
		public static ChipDescription CreateChipDescription(DevChipInstance chip)
		{
			// Get previously saved customizations such as name and colour (if exist)
			ChipDescription descOld = chip.LastSavedDescription;
			bool hasSavedDesc = descOld != null;

			UpdateWireIndicesForDescriptionCreation(chip);

			// Create and return the chip description
			ChipDescription desc = CreatePinLayoutDescription(chip);
			desc.DLSVersion = Main.DLSVersion.ToString();
			desc.ModVersion = Main.ModVersion.ToString();
			desc.Colour = hasSavedDesc ? descOld.Colour : RandomInitialChipColour();
			desc.SubChips = chip.GetSubchips().Select(CreateSubChipDescription).ToArray();
			desc.Wires = chip.Wires.Select(CreateWireDescription).ToArray();
			desc.Displays = hasSavedDesc ? descOld.Displays : null;
			desc.CanvasNotes = chip.GetNotes().Any() ? chip.GetNotes().Select(n => n.CreateDescription()).ToArray() : null;
			desc.Notes = hasSavedDesc ? descOld.Notes : null;
			desc.SelfTest = hasSavedDesc ? descOld.SelfTest : null; // (answers stay until the player saves new ones: if the chip now does something else, its test says so)
			desc.VersionOf = hasSavedDesc ? descOld.VersionOf : null;
			desc.Version = hasSavedDesc ? descOld.Version : 0;
			desc.ChipType = ChipType.Custom;
			if (hasSavedDesc) KeepUnknownData(descOld, desc);
			return desc;
		}

		// Data written by a newer version of the game stays with the chip, and with each part, pin and wire that's still there
		static void KeepUnknownData(ChipDescription descOld, ChipDescription desc)
		{
			desc.Unknown = descOld.Unknown;

			if (descOld.SubChips != null)
			{
				for (int i = 0; i < desc.SubChips.Length; i++)
				{
					foreach (SubChipDescription old in descOld.SubChips)
					{
						if (old.ID == desc.SubChips[i].ID && old.Unknown != null) desc.SubChips[i].Unknown = old.Unknown;
					}
				}
			}

			if (descOld.Wires != null)
			{
				for (int i = 0; i < desc.Wires.Length; i++)
				{
					foreach (WireDescription old in descOld.Wires)
					{
						if (old.Unknown != null && PinAddress.Equals(old.SourcePinAddress, desc.Wires[i].SourcePinAddress) && PinAddress.Equals(old.TargetPinAddress, desc.Wires[i].TargetPinAddress)) desc.Wires[i].Unknown = old.Unknown;
					}
				}
			}
		}

		// Create a description with only the things that affect how the pins are arranged around the edge of the chip
		public static ChipDescription CreatePinLayoutDescription(DevChipInstance chip)
		{
			ChipDescription descOld = chip.LastSavedDescription;
			bool hasSavedDesc = descOld != null;

			ChipDescription desc = new()
			{
				Name = hasSavedDesc ? descOld.Name : string.Empty,
				NameLocation = hasSavedDesc ? descOld.NameLocation : NameDisplayLocation.Centre,
				PinLabels = hasSavedDesc ? descOld.PinLabels : PinLabelMode.OnChip,
				Shape = hasSavedDesc ? descOld.Shape : ChipShape.Box,
				InputPins = OrderPins(chip.GetInputPins()).Select(CreatePinDescription).ToArray(),
				OutputPins = OrderPins(chip.GetOutputPins()).Select(CreatePinDescription).ToArray()
			};

			if (hasSavedDesc)
			{
				CopyPinNotes(descOld.InputPins, desc.InputPins);
				CopyPinNotes(descOld.OutputPins, desc.OutputPins);
			}

			// Descriptions changed on the pins themselves (with the pin's menu) since the chip was loaded or saved
			foreach (DevPinInstance devPin in chip.GetInputPins().Concat(chip.GetOutputPins()))
			{
				if (!devPin.NotesEdited) continue;
				foreach (PinDescription[] pins in new[] { desc.InputPins, desc.OutputPins })
				{
					for (int i = 0; i < pins.Length; i++)
					{
						if (pins[i].ID == devPin.ID) pins[i].Notes = string.IsNullOrWhiteSpace(devPin.Notes) ? null : devPin.Notes.Trim();
					}
				}
			}

			desc.Size = Vector2.Max(PinLayoutHelper.CalculateMinChipSize(desc), hasSavedDesc ? descOld.Size : Vector2.zero);
			return desc;
		}

		// Pin notes are set from the library menu, so (like size, colour, etc.) they only exist in the saved description (and so does anything a newer version has added to the pin)
		static void CopyPinNotes(PinDescription[] source, PinDescription[] target)
		{
			if (source == null) return;

			for (int i = 0; i < target.Length; i++)
			{
				foreach (PinDescription sourcePin in source)
				{
					if (sourcePin.ID == target[i].ID)
					{
						target[i].Notes = sourcePin.Notes;
						target[i].Unknown = sourcePin.Unknown;
					}
				}
			}
		}

		static IOrderedEnumerable<DevPinInstance> OrderPins(IEnumerable<DevPinInstance> pins)
		{
			return pins.OrderByDescending(p => p.Position.y).ThenBy(p => p.Position.x);
		}


		public static SubChipDescription CreateSubChipDescription(SubChipInstance subChip)
		{
			SubChipDescription description = new
			(
				subChip.Description.Name,
				subChip.ID,
				subChip.Label,
				subChip.Position,
				// Don't save colour info for bus since it changes based on received input, so would just trigger unnecessary 'unsaved changes' warnings
				subChip.IsBus ? null : subChip.GetSendingPins().Select(p => new OutputPinColourInfo(p.Colour, p.Address.PinID)).ToArray(),
				(uint[])subChip.InternalData?.Clone()
			);

			description.ProgramName = string.IsNullOrWhiteSpace(subChip.ProgramName) ? null : subChip.ProgramName;
			description.ProgramSource = string.IsNullOrWhiteSpace(subChip.ProgramSource) ? null : subChip.ProgramSource;
			description.ProgramLanguage = description.ProgramSource == null ? null : subChip.ProgramLanguage;
			description.RowNotes = subChip.RowNotes == null || subChip.RowNotes.Length == 0 ? null : (RowNote[])subChip.RowNotes.Clone();
			description.Turns = subChip.Orientation.Turns;
			description.IsMirrored = subChip.Orientation.IsMirrored;
			description.FoldedPins = subChip.FoldedPins;
			if (subChip.AllPins.Any(p => p.IsMarkedUnused)) description.UnusedPins = subChip.AllPins.Where(p => p.IsMarkedUnused).Select(p => p.Address.PinID).ToArray();
			return description;
		}

		public static SubChipDescription CreateBuiltinSubChipDescriptionForPlacement(ChipType type, string name, int id, Vector2 position)
		{
			return new SubChipDescription
			(
				name,
				id,
				string.Empty,
				position,
				Array.Empty<OutputPinColourInfo>(),
				CreateDefaultInstanceData(type)
			);
		}

		public static SubChipDescription CreateSubChipDescriptionForPlacement(ChipDescription chip, int id, Vector2 position)
		{
			SubChipDescription description = CreateBuiltinSubChipDescriptionForPlacement(chip.ChipType, chip.Name, id, position);
			description.FoldedPins = PinFolding.GetDefaultFolds(chip);
			return description;
		}

		public static uint[] CreateDefaultInstanceData(ChipType type)
		{
			return type switch
			{
				ChipType.Rom_256x16 => new uint[256], // ROM contents
				ChipType.Key => new uint[] { 'K' }, // Key binding
				ChipType.Pulse => new uint[] { 50, 0, 0 }, // Pulse width, ticks remaining, input state old
				ChipType.DisplayLED or ChipType.LedBar => new uint[] { 0 }, // LED colour
				ChipType.Clock => new uint[] { 0 }, // Speed (see ClockSpeed)
				ChipType.Switches or ChipType.Dial or ChipType.NumberPad => new uint[] { 0 }, // The number set with the mouse
				_ => ChipTypeHelper.IsBusType(type) ? new uint[2] : null
			};
		}

		public static void UpdateWireIndicesForDescriptionCreation(DevChipInstance chip)
		{
			// Store wire's current index in wire for convenient access
			for (int i = 0; i < chip.Wires.Count; i++)
			{
				chip.Wires[i].descriptionCreator_wireIndex = i;
			}
		}

		// Note: assumed that all wire indices have been set prior to calling this function
		public static WireDescription CreateWireDescription(WireInstance wire)
		{
			// Get wire points
			Vector2[] wirePoints = new Vector2[wire.WirePointCount];
			for (int i = 0; i < wirePoints.Length; i++)
			{
				// Don't need to save start/end points (just leave as zero) since they get their positions from the pins they're connected to (unless starting/ending at another wire).
				// Benefit of leaving zero is that if a subchip is opened and modified (for example a pin is added, so pin spacing changes), then when opening this chip again, it won't
				// immediately think it has unsaved changes (and unnecessarily notify the player), just because the start/end points of wires going to those modified pins has changed.
				if (i == 0 && !wire.SourceConnectionInfo.IsConnectedAtWire) continue;
				if (i == wirePoints.Length - 1 && !wire.TargetConnectionInfo.IsConnectedAtWire) continue;

				wirePoints[i] = wire.GetWirePoint(i);
			}

			WireDescription description = new()
			{
				SourcePinAddress = wire.SourcePin.Address,
				TargetPinAddress = wire.TargetPin.Address,
				ConnectionType = WireConnectionType.ToPins,
				ConnectedWireIndex = -1,
				ConnectedWireSegmentIndex = -1,
				Points = wirePoints,
				Name = wire.Name
			};

			WireInstance.ConnectionInfo source = wire.SourceConnectionInfo;
			WireInstance.ConnectionInfo target = wire.TargetConnectionInfo;

			if (source.IsConnectedAtWire)
			{
				description.ConnectionType = WireConnectionType.ToWireSource;
				description.ConnectedWireIndex = source.connectedWire.descriptionCreator_wireIndex;
				description.ConnectedWireSegmentIndex = source.wireConnectionSegmentIndex;

				if (target.IsConnectedAtWire)
				{
					description.ConnectionType = WireConnectionType.ToWires;
					description.TargetConnectedWireIndex = target.connectedWire.descriptionCreator_wireIndex;
					description.TargetConnectedWireSegmentIndex = target.wireConnectionSegmentIndex;
				}
			}
			else if (target.IsConnectedAtWire)
			{
				description.ConnectionType = WireConnectionType.ToWireTarget;
				description.ConnectedWireIndex = target.connectedWire.descriptionCreator_wireIndex;
				description.ConnectedWireSegmentIndex = target.wireConnectionSegmentIndex;
			}

			return description;
		}

		public static PinDescription CreatePinDescription(DevPinInstance devPin) =>
			new(
				devPin.Pin.Name,
				devPin.ID,
				devPin.Position,
				devPin.Pin.bitCount,
				// Don't save colour info for output pin since it changes based on received input, so would just trigger unecessary 'unsaved changes' warnings
				devPin.IsInputPin ? devPin.Pin.Colour : default,
				devPin.pinValueDisplayMode
			)
			{
				Side = devPin.LayoutSide,
				SideSlot = devPin.LayoutSlot,
				IsTwoWay = devPin.IsTwoWay,
				IsFlipped = devPin.IsFlipped,
				IsTall = devPin.IsTall,
				IsButton = devPin.IsButton,
				IsUnset = devPin.IsUnset,
				BitLabels = (string[])devPin.BitLabels?.Clone()
			};

		static Color RandomInitialChipColour()
		{
			Random rng = new();
			float h = (float)rng.NextDouble();
			float s = Mathf.Lerp(0.2f, 1, (float)rng.NextDouble());
			float v = Mathf.Lerp(0.2f, 1, (float)rng.NextDouble());
			return Color.HSVToRGB(h, s, v);
		}
	}
}