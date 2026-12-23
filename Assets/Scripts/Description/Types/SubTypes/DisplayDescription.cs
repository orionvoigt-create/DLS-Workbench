using Newtonsoft.Json.Linq;
using Newtonsoft.Json;
using System.Collections.Generic;
using UnityEngine;

namespace DLS.Description
{
	public struct DisplayDescription
	{
		// Anything in the file that this version doesn't know about (written by a newer version), kept so that it's still there when that version opens it again
		[JsonExtensionData] public Dictionary<string, JToken> Unknown;

		// ID of the subchip that is to be displayed on the case of this chip
		// (note: if -1, then this is a builtin chip display)
		public int SubChipID;
		public Vector2 Position;
		public float Scale;

		public DisplayDescription(int subChipID, Vector2 position, float scale)
		{
			Unknown = null;
			SubChipID = subChipID;
			Position = position;
			Scale = scale;
		}
	}
}