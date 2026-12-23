using Newtonsoft.Json.Linq;
using Newtonsoft.Json;
using System.Collections.Generic;
namespace DLS.Description
{
	// A chip that was open when the project was saved, and which part of it could be seen
	public class OpenChip
	{
		// Anything in the file that this version doesn't know about (written by a newer version), kept so that it's still there when that version opens it again
		[JsonExtensionData] public Dictionary<string, JToken> Unknown;

		public string Name;
		public bool IsActive;
		public float ViewX;
		public float ViewY;
		public float ViewSize;
	}
}
