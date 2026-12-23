using Newtonsoft.Json.Linq;
using Newtonsoft.Json;
using System.Collections.Generic;
namespace DLS.Description
{
	// What a chip is supposed to do, saved by the player with SAVE ANSWERS, so that it can be checked again after other chips have changed.
	// For a chip without memory, the answers are what comes out for a list of input combinations ("table"); for a chip with memory, they're what
	// comes out at each step while the inputs are played back from a recording ("recording").
	public class SelfTestDescription
	{
		// Anything in the file that this version doesn't know about (written by a newer version), kept so that it's still there when that version opens it again
		[JsonExtensionData] public Dictionary<string, JToken> Unknown;

		public string Kind; // "table" or "recording"
		public int[] InputIDs;
		public int[] OutputIDs;
		public string[] Inputs; // names of the pins when the answers were saved
		public string[] Outputs;

		// One line per combination (or step): the input values, a bar, then the output values. Values are in hex, separated by commas;
		// an output that's unknown or not driven is written as a question mark.
		public string Data;
	}
}
