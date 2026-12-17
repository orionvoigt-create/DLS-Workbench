using System;
using System.Collections.Generic;
using System.Linq;
using DLS.Description;
using DLS.SaveSystem;
using Seb.Vis.Text.Rendering;
using UnityEngine;

namespace DLS.Game
{
	// A chip that has been placed can be replaced with any other chip that has the same number (and size) of input and output pins
	public static class ChipReplaceHelper
	{
		public static bool CanReplace(SubChipInstance subChip, ChipDescription replacement, DevChipInstance devChip)
		{
			// Input/output pins are represented as chips for convenience, but aren't really chips. Buses consist of two parts, so can't be replaced with a single chip.
			if (ChipTypeHelper.IsPinType(replacement.ChipType) || subChip.IsBus || ChipTypeHelper.IsBusType(replacement.ChipType)) return false;

			return !subChip.Description.NameMatch(replacement.Name)
			       && HaveSameSizes(subChip.OriginalDescription.InputPins, replacement.InputPins)
			       && HaveSameSizes(subChip.OriginalDescription.OutputPins, replacement.OutputPins)
			       && devChip.CanAddSubchip(replacement.Name);
		}

		static bool HaveSameSizes(PinDescription[] a, PinDescription[] b) => a.Select(p => (p.IsTwoWay, p.BitCount)).OrderBy(n => n).SequenceEqual(b.Select(p => (p.IsTwoWay, p.BitCount)).OrderBy(n => n));

		// Decide which pin of the new chip should take the place of each pin of the old chip. Returns a lookup from old pin ID to new pin ID.
		public static Dictionary<int, int> MatchPins(SubChipInstance oldSubChip, ChipDescription newChip)
		{
			ChipDescription oldChip = oldSubChip.OriginalDescription;
			Dictionary<int, int> newPinIDs = new();
			MatchPins(oldChip.InputPins, newChip.InputPins, newPinIDs);
			MatchPins(oldChip.OutputPins, newChip.OutputPins, newPinIDs);

			// Pins that have been folded stay that way
			foreach (int[] fold in oldSubChip.FoldedPins ?? Array.Empty<int[]>())
			{
				newPinIDs.Add(PinFolding.GetWidePinID(fold), PinFolding.GetWidePinID(GetNewFold(fold, newPinIDs)));
			}

			return newPinIDs;
		}

		static void MatchPins(PinDescription[] oldPins, PinDescription[] newPins, Dictionary<int, int> newPinIDs)
		{
			List<PinDescription> remaining = newPins.ToList();

			// Pins with the same label belong together (ideally also with the same styling), and any others are simply matched up in order
			Match((a, b) => a.Name == b.Name);
			Match((a, b) => string.Equals(GetPlainName(a), GetPlainName(b), StringComparison.OrdinalIgnoreCase));
			Match((_, _) => true);
			return;

			void Match(Func<PinDescription, PinDescription, bool> belongTogether)
			{
				foreach (PinDescription oldPin in oldPins)
				{
					if (newPinIDs.ContainsKey(oldPin.ID)) continue;

					int index = remaining.FindIndex(newPin => newPin.BitCount == oldPin.BitCount && newPin.IsTwoWay == oldPin.IsTwoWay && belongTogether(oldPin, newPin));
					if (index == -1) continue;

					newPinIDs.Add(oldPin.ID, remaining[index].ID);
					remaining.RemoveAt(index);
				}
			}
		}

		static int[] GetNewFold(int[] fold, Dictionary<int, int> newPinIDs) => fold.Select(id => newPinIDs[id]).ToArray();

		static string GetPlainName(PinDescription pin) => StyledChar.RemoveStyles(pin.Name ?? string.Empty).Trim();

		public static SubChipDescription CreateReplacement(SubChipInstance oldSubChip, ChipDescription newChip, Dictionary<int, int> newPinIDs, DevChipInstance devChip)
		{
			// Keep the same ID, so that if this is a display being shown on the outside of the chip, then the new display is shown in its place.
			// (unless the new chip has no display, in which case it must not be mistaken for the old one)
			bool isLosingDisplay = oldSubChip.Description.HasDisplay() && !newChip.HasDisplay();
			int id = isLosingDisplay ? IDGenerator.GenerateNewElementID(devChip) : oldSubChip.ID;

			SubChipDescription desc = DescriptionCreator.CreateBuiltinSubChipDescriptionForPlacement(newChip.ChipType, newChip.Name, id, oldSubChip.Position);
			desc.Label = oldSubChip.Label;
			desc.Turns = oldSubChip.Orientation.Turns;
			desc.IsMirrored = oldSubChip.Orientation.IsMirrored;
			desc.FoldedPins = oldSubChip.FoldedPins?.Select(f => GetNewFold(f, newPinIDs)).ToArray();
			desc.OutputPinColourInfo = oldSubChip.GetSendingPins().Select(p => new OutputPinColourInfo(p.Colour, newPinIDs[p.Address.PinID])).ToArray();

			// The pins may be in different places on the new chip. So, shift it (by less than a grid cell) to keep them lined up with the grid in the same way
			Vector2 offset = new SubChipInstance(newChip, desc).SnapPoint - oldSubChip.SnapPoint;
			desc.Position += new Vector2(GridHelper.SnapToGrid(offset.x), GridHelper.SnapToGrid(offset.y)) - offset;

			return desc;
		}

		// Get description of a wire after the old subchip has been replaced
		public static WireDescription MoveToReplacement(WireDescription wire, int oldSubChipID, int newSubChipID, Dictionary<int, int> newPinIDs)
		{
			wire.SourcePinAddress = GetNewAddress(wire.SourcePinAddress);
			wire.TargetPinAddress = GetNewAddress(wire.TargetPinAddress);
			return wire;

			PinAddress GetNewAddress(PinAddress address) => address.PinOwnerID == oldSubChipID ? new PinAddress(newSubChipID, newPinIDs[address.PinID]) : address;
		}
	}
}