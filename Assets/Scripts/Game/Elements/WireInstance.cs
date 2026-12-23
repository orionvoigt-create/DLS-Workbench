using System;
using System.Collections.Generic;
using DLS.Description;
using DLS.Graphics;
using DLS.Simulation;
using UnityEngine;

namespace DLS.Game
{
	public class WireInstance : IInteractable
	{
		public readonly PinBitCount bitCount;

		// Wire points for multi-bit wires. Note: must be populated with points when drawing
		public readonly BitWire[] BitWires;

		// The first connected pin when player is creating the wire
		public readonly PinInstance FirstPin;

		public readonly int spawnOrder;

		// Points defining shape of wire (first and last points are sourcePin and targetPin)
		readonly List<Vector2> WirePoints = new();

		// If this wire connects to a wire, which connects to another wire, then its recursion depth is 2. (this is used for ordering when drawing)
		public int ConnectedWireRecursionDepth;
		public int descriptionCreator_wireIndex;
		public int drawOrder;

		// Label that the player has given to this wire (null if there isn't one)
		public string Name;

		public ConnectionInfo SourceConnectionInfo;
		public ConnectionInfo TargetConnectionInfo;

		// Create wire from saved info
		public WireInstance(ConnectionInfo sourceConnection, ConnectionInfo targetConnection, Vector2[] points, int spawnOrder)
		{
			bitCount = sourceConnection.pin.bitCount;
			SourceConnectionInfo = sourceConnection;
			TargetConnectionInfo = targetConnection;

			WirePoints = new List<Vector2>(points);
			SourceConnectionInfo.connectionPoint = points[0];
			TargetConnectionInfo.connectionPoint = points[^1];
			BitWires = new BitWire[(int)bitCount];
			ConnectedWireRecursionDepth = CalculateConnectedWireRecursionDepth();
			this.spawnOrder = spawnOrder;
			InitCommon();
		}

		// Create incomplete wire (used when starting to place the wire)
		public WireInstance(ConnectionInfo firstConnectionInfo, int spawnOrder)
		{
			PinInstance firstPin = firstConnectionInfo.pin;
			FirstPin = firstPin;

			if (firstPin.IsSourcePin) SourceConnectionInfo = firstConnectionInfo;
			else TargetConnectionInfo = firstConnectionInfo;

			bitCount = firstPin.bitCount;
			WirePoints.Add(GetWirePoint(0));
			WirePoints.Add(WirePoints[0]); // end point to be controlled by mouse during placement mode

			BitWires = new BitWire[(int)bitCount];
			this.spawnOrder = spawnOrder;
			InitCommon();
		}

		// Get a copy of this incomplete wire that starts from a different pin (in the same place)
		public WireInstance CreateCopyFrom(PinInstance firstPin)
		{
			WireInstance copy = new(new ConnectionInfo { pin = firstPin }, spawnOrder);
			copy.WirePoints.Clear();
			copy.WirePoints.AddRange(WirePoints);
			return copy;
		}

		// The pin from which this wire receives its signal
		public PinInstance SourcePin => SourceConnectionInfo.pin;

		// The pin to which this wire carries its signal
		public PinInstance TargetPin => TargetConnectionInfo.pin;
		public PinInstance TargetPin_BusCorrected => GetBusCorrectedTargetPin(this);

		public int WirePointCount => WirePoints.Count;
		public bool IsFullyConnected => SourcePin != null && TargetPin != null;

		// Is this the line between the two ends of a bus?
		public bool IsBusWire => IsFullyConnected && SourcePin.IsBusPin && TargetPin.IsBusPin && ((SubChipInstance)SourcePin.parent).LinkedBusPairID == TargetPin.parent.ID;

		// Does this wire join pins together, rather than just carrying a signal from a source to a target? This is the case for wires going from
		// input to input, or from output to output (the 'source' is then simply the pin at the start of the wire), and for extra wires on the end of a bus.
		// Wires on two-way pins can carry signals in either direction, so this applies to those as well.
		public bool IsJoiningWire => IsFullyConnected && (SourcePin.IsTwoWay || TargetPin.IsTwoWay || SourcePin.IsSourcePin == TargetPin.IsSourcePin || (TargetPin.IsBusPin && !TargetPin.IsSourcePin && !IsBusWire && ChipTypeHelper.IsBusTerminusType(((SubChipInstance)TargetPin.parent).ChipType)));

		// Signal shared by all pins that are joined together with this wire (only used if HasJoinedSignal is true, otherwise the signal comes from the source pin)
		public bool HasJoinedSignal;
		public ulong JoinedState;
		public PinColour JoinedColour;
		public ulong SignalState => HasJoinedSignal ? JoinedState : SourcePin.State;
		public PinColour SignalColour => HasJoinedSignal ? JoinedColour : SourcePin.Colour;

		public ConnectionInfo FirstConnectionInfo => SourcePin == null ? TargetConnectionInfo : SourceConnectionInfo;

		// Does either end of this wire connect to the given wire?
		public bool IsConnectedToWire(WireInstance wire) => SourceConnectionInfo.connectedWire == wire || TargetConnectionInfo.connectedWire == wire;

		// For regular wires, the "bus corrected target" is just the normal target pin, but for bus wires it is overriden to point to the input pin of the bus origin.
		// This is because the bus wire connects from the bus origin to the bus terminus, but this is for graphical purposes only...
		// When a wire is connected to the bus, we actually want to connect it to either the input or output of the bus origin (and ignore the terminus entirely).
		static PinInstance GetBusCorrectedTargetPin(WireInstance wire) => wire.IsBusWire ? ((SubChipInstance)wire.SourcePin.parent).InputPins[0] : wire.TargetPin;

		// Get the pin that should be used when connecting something to this wire, given the pin at the other end of the new connection
		public PinInstance GetPinForConnectionFrom(PinInstance otherPin)
		{
			// Signals going to a bus must enter through its input (other buses are joined to the output instead, so that signals can be shared in both directions)
			if (IsBusWire) return otherPin.IsSourcePin && !otherPin.IsBusPin ? TargetPin_BusCorrected : SourcePin;

			// If wire only connects target pins, then a source can connect to either one of them
			if (!SourcePin.IsSourcePin && otherPin.IsSourcePin) return TargetPin;

			return SourcePin;
		}

		// Get the pin that should be used when connecting another wire to this wire. Everything attached to either of the wires should then share
		// the same signal, so the sources are joined together (if only one of the wires has a source, then that can simply connect to a target of the other).
		public PinInstance GetPinForConnectionFrom(WireInstance otherWire) => !SourcePin.IsSourcePin && otherWire.SourcePin.IsSourcePin ? TargetPin : SourcePin;

		// Make the wire go in the opposite direction (the segment index of any wires that are attached to it has to be updated afterwards)
		public void SwapEnds()
		{
			WirePoints.Reverse();
			(SourceConnectionInfo, TargetConnectionInfo) = (TargetConnectionInfo, SourceConnectionInfo);
		}

		void InitCommon()
		{
			InitBitWires();
		}

		int CalculateConnectedWireRecursionDepth()
		{
			int sourceDepth = SourceConnectionInfo.IsConnectedAtWire ? SourceConnectionInfo.connectedWire.ConnectedWireRecursionDepth + 1 : 0;
			int targetDepth = TargetConnectionInfo.IsConnectedAtWire ? TargetConnectionInfo.connectedWire.ConnectedWireRecursionDepth + 1 : 0;
			return Mathf.Max(sourceDepth, targetDepth);
		}

		void InitBitWires()
		{
			for (int i = 0; i < BitWires.Length; i++)
			{
				BitWires[i] = new BitWire();
			}
		}


		// Finish placing the wire
		public void FinishPlacingWire(ConnectionInfo connection)
		{
			PinInstance endPin = connection.pin;
			WirePoints[^1] = endPin.GetWorldPos();

			// If wire connection started out at another wire, it is not known (until now when we have the end pin) which pin of that wire
			// the initial connection should be to (so correct if needed)
			ConnectionInfo correctedFirstConnection = FirstConnectionInfo;
			if (correctedFirstConnection.IsConnectedAtWire)
			{
				WireInstance firstWire = correctedFirstConnection.connectedWire;
				correctedFirstConnection.pin = connection.IsConnectedAtWire ? firstWire.GetPinForConnectionFrom(connection.connectedWire) : firstWire.GetPinForConnectionFrom(endPin);
			}

			// When joining two pins of the same type the direction doesn't matter, except that if only one end connects to another wire, that should be the source end
			bool isSameType = correctedFirstConnection.pin.IsSourcePin == endPin.IsSourcePin;
			bool endIsSource = isSameType ? connection.IsConnectedAtWire && !correctedFirstConnection.IsConnectedAtWire : endPin.IsSourcePin;

			if (endIsSource)
			{
				// If started placing wire from the target pin, flip the wire points around so always flow from source to target
				WirePoints.Reverse();
				TargetConnectionInfo = correctedFirstConnection;
				SourceConnectionInfo = connection;
			}
			else
			{
				SourceConnectionInfo = correctedFirstConnection;
				TargetConnectionInfo = connection;
			}

			ConnectedWireRecursionDepth = CalculateConnectedWireRecursionDepth();
		}

		Vector2 GetAttachmentPoint(ConnectionInfo connection, ref (long queryID, Vector2 point) calculated, long queryID)
		{
			if (!connection.IsConnectedAtWire) return connection.pin.GetWorldPos();

			if (calculated.queryID != queryID)
			{
				Vector2 posA = connection.connectedWire.GetWirePoint(connection.wireConnectionSegmentIndex, queryID);
				Vector2 posB = connection.connectedWire.GetWirePoint(connection.wireConnectionSegmentIndex + 1, queryID);
				calculated = (queryID, ClosestPointOnLineSegment(connection.connectionPoint, posA, posB));
			}

			return calculated.point;
		}

		// The position of an attached wire depends on the wires at both of its ends, which can be attached to further wires in turn (possibly leading to the same wire
		// in many different ways). So, remember the points that were already calculated for the current query, to avoid calculating them over and over again.
		static long lastPointQueryID;
		(long queryID, Vector2 point) calculatedSourcePoint;
		(long queryID, Vector2 point) calculatedTargetPoint;

		public Vector2 GetWirePoint(int i) => GetWirePoint(i, ++lastPointQueryID);

		Vector2 GetWirePoint(int i, long queryID)
		{
			if (IsFullyConnected)
			{
				// Get start/end point specially, since these can change if another chip is moved for example
				if (i == 0) return GetAttachmentPoint(SourceConnectionInfo, ref calculatedSourcePoint, queryID);
				if (i == WirePointCount - 1) return GetAttachmentPoint(TargetConnectionInfo, ref calculatedTargetPoint, queryID);
			}
			else
			{
				// If not fully connected then end point is controlled by mouse, so we don't want to override
				if (i == 0) return GetAttachmentPoint(FirstConnectionInfo, ref calculatedSourcePoint, queryID);
			}

			// Other points
			return WirePoints[i];
		}

		public ShapeState GetShapeState() => new(this);

		public void ApplyShapeState(ShapeState state)
		{
			WirePoints.Clear();
			WirePoints.AddRange(state.Points);
			SourceConnectionInfo.connectionPoint = state.SourceConnectionPoint;
			SourceConnectionInfo.wireConnectionSegmentIndex = state.SourceSegmentIndex;
			TargetConnectionInfo.connectionPoint = state.TargetConnectionPoint;
			TargetConnectionInfo.wireConnectionSegmentIndex = state.TargetSegmentIndex;
			Name = state.Name;
		}

		public void AddToHash(ref ChipContentHash.Hasher hasher)
		{
			hasher.Add(SourcePin.Address);
			hasher.Add(TargetPin.Address);
			AddConnection(ref hasher, SourceConnectionInfo, 0);
			AddConnection(ref hasher, TargetConnectionInfo, WirePoints.Count - 1);
			hasher.Add(WirePoints.Count);
			hasher.Add(Name);

			// (first and last points are not included, since those depend on where the wire is connected)
			for (int i = 1; i < WirePoints.Count - 1; i++) hasher.Add(WirePoints[i]);

			void AddConnection(ref ChipContentHash.Hasher hasher, ConnectionInfo connection, int pointIndex)
			{
				if (!connection.IsConnectedAtWire) return;
				hasher.Add(connection.wireConnectionSegmentIndex);
				hasher.AddRounded(GetWirePoint(pointIndex)); // (where it really is on the other wire, since the stored point can be slightly off)
			}
		}

		public void SetWirePoint(Vector2 p, int i)
		{
			// If end of the wire is connected to another wire, then move the connection (note: while the wire is still being placed, its end just follows the mouse)
			if (IsFullyConnected)
			{
				if (i == 0) MoveConnection(ref SourceConnectionInfo);
				if (i == WirePointCount - 1) MoveConnection(ref TargetConnectionInfo);
			}

			WirePoints[i] = p;
			return;

			void MoveConnection(ref ConnectionInfo connection)
			{
				if (connection.IsConnectedAtWire) (connection.connectionPoint, connection.wireConnectionSegmentIndex) = WireLayoutHelper.GetClosestPointOnWire(connection.connectedWire, p);
			}
		}

		public void SetWirePointWithSnapping(Vector2 p, int i, Vector2 straightLineRefPoint)
		{
			if (Project.ActiveProject.ShouldSnapToGrid) p = GridHelper.SnapToGrid(p, true, true);
			if (Project.ActiveProject.ForceStraightWires) p = GridHelper.ForceStraightLine(straightLineRefPoint, p);
			
			SetWirePoint(p, i);
		}

		public void SetLastWirePoint(Vector2 p)
		{
			SetWirePointWithSnapping(p, WirePoints.Count - 1, GetWirePoint(WirePoints.Count - 2));
		}

		public void AddWirePoint(Vector2 p) => WirePoints.Add(p);

		public void DeleteWirePoint(int i)
		{
			WirePoints.RemoveAt(i);
		}

		public void InsertPoint(Vector2 p, int segmentIndex)
		{
			float insertionT = PointOnSegmentT(GetWirePoint(segmentIndex), GetWirePoint(segmentIndex + 1), p);
			Project.ActiveProject.ViewedChip.NotifyConnectedWiresPointsInserted(this, segmentIndex, insertionT, 1);
			WirePoints.Insert(segmentIndex + 1, p);
		}

		public bool RemoveLastPoint()
		{
			if (WirePoints.Count > 2)
			{
				WirePoints.RemoveAt(WirePoints.Count - 1);
				return true;
			}

			return false;
		}

		public void NotifyParentWirePointsInserted(WireInstance parentWire, int insertIndex, float insertPointT, int num)
		{
			if (SourceConnectionInfo.connectedWire == parentWire) UpdateConnection(ref SourceConnectionInfo, 0);
			if (TargetConnectionInfo.connectedWire == parentWire) UpdateConnection(ref TargetConnectionInfo, WirePointCount - 1);
			return;

			void UpdateConnection(ref ConnectionInfo connectionInfo, int pointIndex)
			{
				if (connectionInfo.wireConnectionSegmentIndex < insertIndex) return; // connected point is before insertion point, so is unaffected

				if (connectionInfo.wireConnectionSegmentIndex == insertIndex)
				{
					Vector2 connectionSegA = parentWire.GetWirePoint(connectionInfo.wireConnectionSegmentIndex);
					Vector2 connectionSegB = parentWire.GetWirePoint(connectionInfo.wireConnectionSegmentIndex + 1);
					float selfT = PointOnSegmentT(connectionSegA, connectionSegB, GetWirePoint(pointIndex));
					if (selfT < insertPointT) return; // connected point is on same segment as inserted point, but is before it, and so is unaffected
				}

				connectionInfo.wireConnectionSegmentIndex += num;
			}
		}

		static float PointOnSegmentT(Vector2 a, Vector2 b, Vector2 p)
		{
			return (p - a).magnitude / (b - a).magnitude;
		}

		public void NotifyParentWirePointWillBeDeleted(WireInstance parentWire, int deletedPointIndex)
		{
			UpdateConnection(ref SourceConnectionInfo);
			UpdateConnection(ref TargetConnectionInfo);
			return;

			void UpdateConnection(ref ConnectionInfo connectionInfo)
			{
				if (connectionInfo.connectedWire == parentWire && connectionInfo.wireConnectionSegmentIndex >= deletedPointIndex) connectionInfo.wireConnectionSegmentIndex -= 1;
			}
		}

		// If this wire connects to another wire that is about to be deleted, we want to remove that dependency by 
		// copying over the deleted wire's points and connection info to this wire so it can continue to exist without the deleted wire.
		public void RemoveConnectionDependency(WireInstance dependency, DevChipInstance chip)
		{
			// If a bus wire is being deleted, we don't need to bother removing the dependency because all connected wires will be deleted along with it.
			if (dependency.IsBusWire) return;

			if (SourceConnectionInfo.connectedWire == dependency)
			{
				(List<Vector2> pointsToCopy, ConnectionInfo newConnection) = GetPathToPin(SourceConnectionInfo);
				pointsToCopy.Reverse();

				WirePoints[0] = GetWirePoint(0);
				WirePoints.InsertRange(0, pointsToCopy);

				// if some other wire connects to this wire, it needs to know how many points have been inserted here so that it can still connect in the correct place
				chip.NotifyConnectedWiresPointsInserted(this, -1, 0, pointsToCopy.Count);
				SourceConnectionInfo = newConnection;
			}

			if (TargetConnectionInfo.connectedWire == dependency)
			{
				(List<Vector2> pointsToCopy, ConnectionInfo newConnection) = GetPathToPin(TargetConnectionInfo);

				WirePoints[^1] = GetWirePoint(WirePointCount - 1);
				WirePoints.AddRange(pointsToCopy);
				TargetConnectionInfo = newConnection;
			}

			return;

			// Follow the other wire from where this wire is attached, to whichever end of it has the pin that this wire is connected to
			(List<Vector2> points, ConnectionInfo newConnection) GetPathToPin(ConnectionInfo connection)
			{
				List<Vector2> points = new();

				if (PinAddress.Equals(connection.pin.Address, dependency.SourcePin.Address))
				{
					for (int i = connection.wireConnectionSegmentIndex; i >= 0; i--) points.Add(dependency.GetWirePoint(i));
					return (points, dependency.SourceConnectionInfo);
				}

				for (int i = connection.wireConnectionSegmentIndex + 1; i < dependency.WirePointCount; i++) points.Add(dependency.GetWirePoint(i));
				return (points, dependency.TargetConnectionInfo);
			}
		}

		public Color GetColour(int bitIndex)
		{
			Color col = IsFullyConnected ? GetSignalColour(bitIndex) : DrawSettings.ActiveTheme.StateDisconnectedCol;

			if (bitCount != PinBitCount.Bit1 && bitIndex % 2 == 0)
			{
				Color alternatingWireHighlightDisconnected = Color.white * 0.075f;
				Color alternatingWireHighlightConnected = Color.white * 0.01f;
				col += IsFullyConnected ? alternatingWireHighlightConnected : alternatingWireHighlightDisconnected;
			}

			return col;
		}

		Color GetSignalColour(int bitIndex)
		{
			uint value = HasJoinedSignal ? PinState.GetBitTristatedValue(JoinedState, bitIndex) : SourcePin.GetTristatedState(bitIndex, false);
			if (WireJobs.ByJob) return DrawSettings.GetSignalColour(value, (uint)WireJobs.Colour(WireJobs.Of(this)));
			if (DrawSettings.ActiveTheme.OneWireColour) return DrawSettings.GetOneWireColour(value);
			return DrawSettings.GetSignalColour(value, (uint)(HasJoinedSignal ? JoinedColour : SourcePin.ReceivedColour ?? SourcePin.Colour));
		}

		public static Vector2 ClosestPointOnLineSegment(Vector2 p, Vector2 a1, Vector2 a2)
		{
			Vector2 lineDelta = a2 - a1;
			Vector2 pointDelta = p - a1;
			float sqrLineLength = lineDelta.sqrMagnitude;

			if (sqrLineLength == 0) return a1;

			float t = Mathf.Clamp01(Vector3.Dot(pointDelta, lineDelta) / sqrLineLength);
			return a1 + lineDelta * t;
		}

		// Everything that can be changed about a wire while editing it
		public readonly struct ShapeState
		{
			public readonly Vector2[] Points;
			public readonly Vector2 SourceConnectionPoint;
			public readonly Vector2 TargetConnectionPoint;
			public readonly int SourceSegmentIndex;
			public readonly int TargetSegmentIndex;
			public readonly string Name;

			public ShapeState(Vector2[] points, Vector2 sourceConnectionPoint, Vector2 targetConnectionPoint, int sourceSegmentIndex, int targetSegmentIndex, string name)
			{
				Points = points;
				SourceConnectionPoint = sourceConnectionPoint;
				TargetConnectionPoint = targetConnectionPoint;
				SourceSegmentIndex = sourceSegmentIndex;
				TargetSegmentIndex = targetSegmentIndex;
				Name = name;
			}

			public ShapeState(WireInstance wire)
			{
				Points = wire.WirePoints.ToArray();
				SourceConnectionPoint = wire.SourceConnectionInfo.connectionPoint;
				TargetConnectionPoint = wire.TargetConnectionInfo.connectionPoint;
				SourceSegmentIndex = wire.SourceConnectionInfo.wireConnectionSegmentIndex;
				TargetSegmentIndex = wire.TargetConnectionInfo.wireConnectionSegmentIndex;
				Name = wire.Name;
			}

			public bool Equals(ShapeState other)
			{
				if (Name != other.Name || Points.Length != other.Points.Length || SourceSegmentIndex != other.SourceSegmentIndex || TargetSegmentIndex != other.TargetSegmentIndex) return false;
				if (SourceConnectionPoint != other.SourceConnectionPoint || TargetConnectionPoint != other.TargetConnectionPoint) return false;

				for (int i = 0; i < Points.Length; i++)
				{
					if (Points[i] != other.Points[i]) return false;
				}

				return true;
			}
		}

		public struct ConnectionInfo
		{
			public PinInstance pin;

			// ---- Properties for a connection to another wire, rather than directly to a pin ----
			public WireInstance connectedWire;
			public int wireConnectionSegmentIndex; // Index of first point on segment where this connection is made

			// The original connection point. This allows the wire to keep its connection as close to this point as possible when things are moved around.
			public Vector2 connectionPoint;

			public bool IsConnectedAtWire => connectedWire != null;
		}


		public class BitWire
		{
			public Vector2[] Points = Array.Empty<Vector2>();
		}
	}
}