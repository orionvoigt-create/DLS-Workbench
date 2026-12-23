using System.Collections.Generic;
using System.Text.RegularExpressions;
using DLS.Description;
using Seb.Vis.Text.Rendering;

namespace DLS.Game
{
	public enum WireJob
	{
		Data,
		Address,
		Control,
		Clock
	}

	// What a wire does, worked out from the pins at its ends (for the setting Wire colours: By Job)
	public static class WireJobs
	{
		static readonly Regex addressName = new(@"^(A\d+(-\d+)?|ADDR.*)$");
		static readonly Regex dataName = new(@"^(D|Q)(\d+(-\d+)?)?$|^DATA|^CHAR$");
		static readonly Dictionary<string, (bool address, bool data)> nameKinds = new();

		public static readonly WireJob[] All = { WireJob.Data, WireJob.Address, WireJob.Control, WireJob.Clock };

		public static bool ByJob => Project.ActiveProject?.description.Prefs_WireColours == 1;

		public static PinColour Colour(WireJob job) => job switch
		{
			WireJob.Data => PinColour.Green,
			WireJob.Address => PinColour.Blue,
			WireJob.Clock => PinColour.Yellow,
			_ => PinColour.Red
		};

		public static string Name(WireJob job) => job.ToString().ToUpper();

		// (a wire that starts on another wire gets the same source pin, so it has the same job)
		public static WireJob Of(WireInstance wire)
		{
			PinInstance a = wire.SourcePin, b = wire.TargetPin;
			if (IsClock(a) || IsClock(b)) return WireJob.Clock;
			if (IsMemoryAddress(a) || IsMemoryAddress(b) || (Kind(a).address && Kind(b).address)) return WireJob.Address;
			if (wire.bitCount != PinBitCount.Bit1 || Kind(a).data || Kind(b).data) return WireJob.Data;
			return WireJob.Control;
		}

		static string NameOf(PinInstance pin) => StyledChar.RemoveStyles(pin.Name ?? string.Empty).Trim().ToUpperInvariant();

		static (bool address, bool data) Kind(PinInstance pin)
		{
			if (pin == null) return (false, false);
			string name = pin.Name ?? string.Empty;
			if (!nameKinds.TryGetValue(name, out (bool, bool) kind))
			{
				string plain = NameOf(pin);
				kind = (addressName.IsMatch(plain), dataName.IsMatch(plain));
				nameKinds[name] = kind;
			}

			return kind;
		}

		static bool IsClock(PinInstance pin)
		{
			if (pin == null) return false;
			if (pin.parent is SubChipInstance s && s.ChipType == ChipType.Clock) return true;
			string name = NameOf(pin);
			return name is "CLK" or "CLOCK";
		}

		static bool IsMemoryAddress(PinInstance pin) => Kind(pin).address && pin.parent is SubChipInstance s && (s.ChipType == ChipType.Ram || s.ChipType == ChipType.dev_Ram_8Bit || ChipTypeHelper.IsRomType(s.ChipType));
	}
}
