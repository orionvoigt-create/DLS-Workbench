using Newtonsoft.Json.Linq;
using System.Collections.Generic;
using Newtonsoft.Json;
using UnityEngine;

namespace DLS.Description
{
	public enum WireConnectionType
	{
		ToPins, // both ends of wire connect directly to a pin
		ToWireSource, // source end of wire connects to another wire (target connects to pin)
		ToWireTarget, // target end of wire connects to another wire (source connects to pin)
		ToWires // both ends of wire connect to another wire
	}

	public struct WireDescription
	{
		// Anything in the file that this version doesn't know about (written by a newer version), kept so that it's still there when that version opens it again
		[JsonExtensionData] public Dictionary<string, JToken> Unknown;

		public PinAddress SourcePinAddress;
		public PinAddress TargetPinAddress;
		public WireConnectionType ConnectionType;
		public int ConnectedWireIndex;
		public int ConnectedWireSegmentIndex;

		// Only used if both ends connect to another wire (in which case the values above are for the source end)
		[JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)]
		public int TargetConnectedWireIndex;
		[JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)]
		public int TargetConnectedWireSegmentIndex;

		public Vector2[] Points;

		// Label given to the wire by the player (null if there isn't one)
		[JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
		public string Name;
	}
}