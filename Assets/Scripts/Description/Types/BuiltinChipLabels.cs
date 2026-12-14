using Newtonsoft.Json;

namespace DLS.Description
{
	// Labels and notes that the player has given to a built-in chip.
	// Built-in chips don't have their own save file, so these are stored in the project description.
	public class BuiltinChipLabels
	{
		public string ChipName;

		[JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
		public string Notes;

		public PinLabel[] Pins; // only contains the pins which the player has changed

		public struct PinLabel
		{
			public int PinID;
			public string Name;

			[JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
			public string Notes;
		}
	}
}