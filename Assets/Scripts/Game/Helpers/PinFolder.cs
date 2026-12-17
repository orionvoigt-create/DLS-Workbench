using System;
using System.Collections.Generic;
using System.Linq;
using DLS.Description;
using DLS.Graphics;
using DLS.SaveSystem;
using Seb.Types;
using UnityEngine;

namespace DLS.Game
{
	// Folds pins of chips that have been placed into a single wide one, and unfolds them again (see PinFolding).
	// The circuit still works in the same way afterwards. If all wires of the folded pins go to the same places, then these become a single one as well (and any splitters
	// and mergers in between are no longer needed). Otherwise, they are connected through a splitter or merger. Only two-way pins can't be connected like that.
	public class PinFolder
	{
		readonly DevChipInstance chip; // (this must not be one that's being simulated)

		readonly List<string> foldedNames = new();
		readonly List<string> unfoldedNames = new();
		readonly List<SubChipInstance> removedConverters = new();
		readonly List<SubChipInstance> addedConverters = new();
		readonly HashSet<WireInstance> wiresToTidy = new();

		public int LostWireCount { get; private set; }
		public bool HasChanged => foldedNames.Count + unfoldedNames.Count > 0;

		public PinFolder(DevChipInstance chip)
		{
			this.chip = chip;
		}

		public ChipState CreateState()
		{
			TidyWires();
			return new ChipState(chip);
		}

		// Find better paths for the wires that have been affected (done for all changes together, since this can take a while in large chips)
		public void TidyWires()
		{
			if (wiresToTidy.Count == 0) return;
			new WireRouter(chip).Tidy(chip.Wires.Where(wiresToTidy.Contains));
			wiresToTidy.Clear();
		}

		public string GetSummary()
		{
			bool isFolding = foldedNames.Count > 0;
			List<string> names = isFolding ? foldedNames : unfoldedNames;
			string text = (isFolding ? "Folded " : "Unfolded ") + (names.Count == 1 ? names[0] : names.Count + " groups of pins");

			List<string> details = new();
			if (removedConverters.Count > 0) details.Add(Describe(removedConverters) + " removed");
			if (addedConverters.Count > 0) details.Add(Describe(addedConverters) + " added");
			if (LostWireCount > 0) details.Add(Count(LostWireCount, "wire") + " removed");
			return details.Count == 0 ? text : $"{text} ({string.Join(", ", details)})";

			static string Describe(List<SubChipInstance> converters)
			{
				int numMergers = converters.Count(c => c.ChipType == ChipType.Merge), numSplitters = converters.Count - numMergers;
				if (numMergers == 0) return Count(numSplitters, "splitter");
				if (numSplitters == 0) return Count(numMergers, "merger");
				return Count(numSplitters, "splitter") + " and " + Count(numMergers, "merger");
			}

			static string Count(int count, string name) => $"{count} {name}{(count == 1 ? "" : "s")}";
		}

		// ---- Fold ----

		// Fold everything where this doesn't require any extra parts
		public void FoldAll(int partID)
		{
			bool hasFoldedAny;

			do
			{
				// (folding the pins of one group may affect others as well)
				hasFoldedAny = false;
				foreach (int[] group in PinFolding.FindGroups(GetPart(partID))) hasFoldedAny |= !hasFoldedAny && TryFold(partID, group, false);
			} while (hasFoldedAny);
		}

		public bool TryFold(int partID, int[] group, bool allowExtraParts)
		{
			SubChipInstance part = GetPart(partID);
			PinInstance[] pins = GetPins(part, group);
			ChipNets nets = new(chip);
			bool isConnected = pins.Any(p => nets.GetNet(p) != null);
			Bundle bundle = isConnected ? FindBundle(nets, pins) : null;

			if (isConnected && bundle == null && !allowExtraParts) return false;

			if (bundle != null) FoldBundle(bundle);
			else
			{
				SubChipInstance newPart = ChangeFolds(part, Append(part.FoldedPins, group));
				PinInstance widePin = GetPin(newPart, PinFolding.GetWidePinID(group));
				Dictionary<PinInstance, PinInstance> newPins = MatchPins(part, newPart);

				if (!isConnected) ChangePins(newPins);
				else if (!TryCreateConverter(!widePin.IsSourcePin, pins, new[] { widePin }, nets, pins, out SubChipInstance converter))
				{
					RemoveWires(pins);
					ChangePins(newPins);
				}
				else
				{
					PinInstance[] legs = SignalNames.GetLegs(converter);
					Dictionary<PinInstance, Vector2> oldPositions = new();

					for (int i = 0; i < pins.Length; i++)
					{
						newPins[pins[i]] = legs[i];
						oldPositions[legs[i]] = pins[i].GetWorldPos();
						if (legs[i].IsSourcePin) legs[i].Colour = pins[i].Colour;
					}

					PinInstance wholePin = GetWholePin(converter);
					PinInstance signalSource = nets.GetNet(pins[0])?.Pins.Find(p => p.IsSourcePin) ?? pins[0];
					if (wholePin.IsSourcePin) wholePin.Colour = signalSource.Colour;

					ChangePins(newPins);
					UpdateWires(oldPositions, new[] { Connect(wholePin, widePin) });
				}

				foldedNames.Add(widePin.Name);
			}

			return true;
		}

		// Pins of different chips which are connected in the same way, along with the splitters and mergers that these wires go to
		class Bundle
		{
			public ChipNets.Net[] Nets; // for each bit
			public readonly List<PinInstance[]> Groups = new();
			public readonly List<SubChipInstance> Converters = new();
		}

		static Bundle FindBundle(ChipNets nets, PinInstance[] pins)
		{
			Bundle bundle = new() { Nets = pins.Select(nets.GetNet).ToArray() };
			if (bundle.Nets.Any(n => n == null || n.Pins.Count != bundle.Nets[0].Pins.Count) || bundle.Nets.Distinct().Count() < pins.Length) return null;

			foreach (PinInstance firstPin in bundle.Nets[0].Pins)
			{
				if (firstPin.parent is not SubChipInstance part || part.IsBus) return null;

				bool isConverter = ChipTypeHelper.IsConversionType(part.ChipType);
				PinInstance[] group = isConverter ? SignalNames.GetLegs(part) : FindGroup(part, firstPin, pins.Length);
				if (group == null || group.Length != pins.Length || group[0] != firstPin) return null;

				for (int i = 0; i < group.Length; i++)
				{
					if (group[i].bitCount != pins[i].bitCount || !bundle.Nets[i].Pins.Contains(group[i])) return null;
				}

				if (isConverter) bundle.Converters.Add(part);
				else bundle.Groups.Add(group);
			}

			return IsSameCircuit(nets, bundle) ? bundle : null;
		}

		// Get the given number of pins that can be folded together, starting with the given one
		static PinInstance[] FindGroup(SubChipInstance part, PinInstance firstPin, int count)
		{
			foreach (int[] group in PinFolding.FindGroups(part))
			{
				int index = Array.IndexOf(group, firstPin.Address.PinID);
				if (index != -1 && index + count <= group.Length) return GetPins(part, group.Skip(index).Take(count).ToArray());
			}

			return null;
		}

		// Splitters and mergers only pass on signals in one direction. So without them, a signal might get to places where it isn't supposed to go.
		static bool IsSameCircuit(ChipNets nets, Bundle bundle)
		{
			List<(int order, bool hasSource, bool hasTarget)> areas = new();
			Add(1, bundle.Groups.Select(g => g[0]));
			HashSet<ChipNets.Net> otherNets = new();

			foreach (SubChipInstance converter in bundle.Converters)
			{
				PinInstance wholePin = GetWholePin(converter);
				ChipNets.Net net = nets.GetNet(wholePin);
				if (net == null) continue;
				if (!otherNets.Add(net)) return false;
				Add(wholePin.IsSourcePin ? 2 : 0, net.Pins.Where(p => p != wholePin));
			}

			return areas.All(from => areas.All(to => from == to || !from.hasSource || !to.hasTarget || from.order < to.order));

			void Add(int order, IEnumerable<PinInstance> pins)
			{
				PinInstance[] all = pins.ToArray();
				areas.Add((order, all.Any(p => p.IsSourcePin || p.IsTwoWay), all.Any(p => !p.IsSourcePin || p.IsTwoWay)));
			}
		}

		void FoldBundle(Bundle bundle)
		{
			// The wires of one of the bits take the place of all others
			int keptIndex = bundle.Nets.Length / 2;
			ChipNets.Net keptNet = bundle.Nets[keptIndex];
			string[] names = bundle.Nets.Select(n => n.Wires.Select(w => w.Name).FirstOrDefault(name => !string.IsNullOrWhiteSpace(name))).ToArray();
			HashSet<WireInstance> removedWires = bundle.Nets.Where(n => n != keptNet).SelectMany(n => n.Wires).ToHashSet();
			chip.Wires.RemoveAll(removedWires.Contains);

			foreach (WireInstance wire in keptNet.Wires) wire.Name = null;
			if (names.All(n => n != null)) keptNet.Wires[0].Name = PinFolding.GetRangeName(names);

			Dictionary<PinInstance, PinInstance> newPins = new();
			Dictionary<PinInstance, Vector2> oldPositions = new(), junctions = new();

			foreach (IGrouping<IMoveable, PinInstance[]> groupsOfPart in bundle.Groups.GroupBy(g => g[0].parent).ToArray())
			{
				SubChipInstance part = (SubChipInstance)groupsOfPart.Key;
				int[][] folds = groupsOfPart.Select(g => g.Select(p => p.Address.PinID).ToArray()).ToArray();
				SubChipInstance newPart = ChangeFolds(part, Append(part.FoldedPins, folds));
				foreach ((PinInstance oldPin, PinInstance newPin) in MatchPins(part, newPart)) newPins[oldPin] = newPin;

				foreach (PinInstance[] group in groupsOfPart)
				{
					PinInstance widePin = GetPin(newPart, PinFolding.GetWidePinID(group.Select(p => p.Address.PinID).ToArray()));
					newPins[group[keptIndex]] = widePin;
					oldPositions[widePin] = group[keptIndex].GetWorldPos();
					foldedNames.Add(widePin.Name);
				}
			}

			foreach (SubChipInstance converter in bundle.Converters)
			{
				PinInstance leg = SignalNames.GetLegs(converter)[keptIndex];
				newPins[leg] = GetWholePin(converter);
				junctions[GetWholePin(converter)] = leg.GetWorldPos();
			}

			ChangePins(newPins, junctions);

			foreach (SubChipInstance converter in bundle.Converters)
			{
				PinInstance wholePin = GetWholePin(converter);
				chip.RemovePartOnly(converter);
				wiresToTidy.Add(WireReconnector.RemoveJunction(chip, wholePin, w => w.TargetPin == wholePin));
				removedConverters.Add(converter);
			}

			UpdateWires(oldPositions, Array.Empty<WireInstance>());

			// The wires need more space now
			PinInstance firstWidePin = newPins[bundle.Groups.Count > 0 ? bundle.Groups[0][keptIndex] : SignalNames.GetLegs(bundle.Converters[0])[keptIndex]];
			wiresToTidy.UnionWith(new ChipNets(chip).GetNet(firstWidePin)?.Wires ?? new List<WireInstance>());
		}

		// ---- Unfold ----

		public void UnfoldAll(int partID)
		{
			while (GetPart(partID).FoldedPins != null) Unfold(partID, PinFolding.GetWidePinID(GetPart(partID).FoldedPins[0]));
		}

		public void Unfold(int partID, int widePinID)
		{
			SubChipInstance part = GetPart(partID);
			int[] fold = PinFolding.GetFold(part.FoldedPins, widePinID);
			PinInstance widePin = GetPin(part, widePinID);

			SubChipInstance newPart = ChangeFolds(part, part.FoldedPins.Where(f => f != fold).ToArray());
			PinInstance[] pins = GetPins(newPart, fold);
			Dictionary<PinInstance, PinInstance> newPins = MatchPins(part, newPart);
			Dictionary<PinInstance, Vector2> oldPositions = new();
			unfoldedNames.Add(widePin.Name);

			ChipNets nets = new(chip);
			ChipNets.Net net = nets.GetNet(widePin);

			if (net == null) ChangePins(newPins);
			else if (TryFindOnlyConverter(net, widePin, pins, out SubChipInstance oldConverter))
			{
				// The pins can be connected to whatever is on the other side of the splitter or merger
				PinInstance[] legs = SignalNames.GetLegs(oldConverter);
				chip.Wires.RemoveAll(net.Wires.Contains);
				chip.RemovePartOnly(oldConverter);
				removedConverters.Add(oldConverter);

				for (int i = 0; i < pins.Length; i++)
				{
					newPins[legs[i]] = pins[i];
					oldPositions[pins[i]] = legs[i].GetWorldPos();
				}

				ChangePins(newPins);
				UpdateWires(oldPositions, Array.Empty<WireInstance>());
			}
			else if (TryCreateConverter(widePin.IsSourcePin, pins, pins, nets, new[] { widePin }, out SubChipInstance converter))
			{
				PinInstance[] legs = SignalNames.GetLegs(converter);
				PinInstance wholePin = GetWholePin(converter);
				PinInstance signalSource = net.Pins.Find(p => p.IsSourcePin) ?? widePin;
				foreach (PinInstance pin in converter.OutputPins) pin.Colour = signalSource.Colour;

				newPins[widePin] = wholePin;
				oldPositions[wholePin] = widePin.GetWorldPos();
				ChangePins(newPins);
				UpdateWires(oldPositions, pins.Select((pin, i) => Connect(legs[i], pin)).ToArray());
			}
			else
			{
				RemoveWires(new[] { widePin });
				ChangePins(newPins);
			}
		}

		// If the pin is only connected to a single splitter or merger, then that isn't needed anymore once the pin has been unfolded
		static bool TryFindOnlyConverter(ChipNets.Net net, PinInstance widePin, PinInstance[] pins, out SubChipInstance converter)
		{
			PinInstance[] others = net.Pins.Where(p => p != widePin).ToArray();
			converter = others.Length == 1 ? others[0].parent as SubChipInstance : null;
			if (widePin.IsTwoWay || converter == null || !ChipTypeHelper.IsConversionType(converter.ChipType) || GetWholePin(converter) != others[0] || others[0].IsSourcePin == widePin.IsSourcePin) return false;
			return SignalNames.GetLegs(converter).Select(p => p.bitCount).SequenceEqual(pins.Select(p => p.bitCount));
		}

		// ---- Parts ----

		SubChipInstance GetPart(int id) => chip.TryGetSubChipByID(id, out SubChipInstance part) ? part : throw new Exception("Part not found");

		static PinInstance GetPin(SubChipInstance part, int pinID) => Array.Find(part.AllPins, p => p.Address.PinID == pinID);
		static PinInstance[] GetPins(SubChipInstance part, int[] pinIDs) => pinIDs.Select(id => GetPin(part, id)).ToArray();

		// Pin on the side of a splitter or merger that only has one
		static PinInstance GetWholePin(SubChipInstance converter) => converter.InputPins.Length > 1 ? converter.OutputPins[0] : converter.InputPins[0];

		static int[][] Append(int[][] folds, params int[][] newFolds) => (folds ?? Array.Empty<int[]>()).Concat(newFolds).ToArray();

		// Get all pins that are in both versions of a chip
		static Dictionary<PinInstance, PinInstance> MatchPins(SubChipInstance oldPart, SubChipInstance newPart)
		{
			Dictionary<PinInstance, PinInstance> newPins = new();

			foreach (PinInstance oldPin in oldPart.AllPins)
			{
				PinInstance newPin = GetPin(newPart, oldPin.Address.PinID);
				if (newPin != null) newPins.Add(oldPin, newPin);
			}

			return newPins;
		}

		// Exchange a part for another version of itself (the wires have to be moved separately)
		SubChipInstance ChangeFolds(SubChipInstance part, int[][] newFolds)
		{
			// Properties of all the individual pins
			Dictionary<int, PinColour> colours = new();
			HashSet<int> unusedPins = new();

			foreach (PinInstance pin in part.AllPins)
			{
				foreach (int id in PinFolding.GetFold(part.FoldedPins, pin.Address.PinID) ?? new[] { pin.Address.PinID })
				{
					if (pin.IsSourcePin || pin.IsTwoWay) colours[id] = pin.Colour;
					if (pin.IsMarkedUnused) unusedPins.Add(id);
				}
			}

			foreach (int[] fold in newFolds)
			{
				int widePinID = PinFolding.GetWidePinID(fold);
				if (colours.TryGetValue(fold[0], out PinColour colour)) colours[widePinID] = colour;
				if (fold.All(unusedPins.Contains)) unusedPins.Add(widePinID);
				foreach (int id in fold) colours.Remove(id);
				unusedPins.ExceptWith(fold);
			}

			SubChipDescription desc = DescriptionCreator.CreateSubChipDescription(part);
			desc.FoldedPins = newFolds;
			desc.OutputPinColourInfo = colours.Select(c => new OutputPinColourInfo(c.Value, c.Key)).ToArray();
			desc.UnusedPins = unusedPins.Count == 0 ? null : unusedPins.ToArray();

			SubChipInstance newPart = new(part.OriginalDescription, desc);
			int[] elementOrder = chip.GetElementOrder();
			chip.RemovePartOnly(part);
			chip.AddNewSubChip(newPart, true);
			chip.SetElementOrder(elementOrder);
			return newPart;
		}

		// Add a splitter or merger in front of the given pins of a chip. This isn't possible for two-way pins.
		bool TryCreateConverter(bool isMerger, PinInstance[] legPins, PinInstance[] adjacentPins, ChipNets nets, PinInstance[] affectedPins, out SubChipInstance converter)
		{
			converter = null;
			int bitsPerLeg = (int)legPins[0].bitCount, bitCount = legPins.Sum(p => (int)p.bitCount);
			if (legPins.Any(p => p.IsTwoWay || (int)p.bitCount != bitsPerLeg)) return false;

			VariablePart type = isMerger ? VariablePart.Merge(bitsPerLeg, bitCount) : VariablePart.Split(bitCount, bitsPerLeg);
			ChipDescription description = Project.ActiveProject.chipLibrary.GetChipDescription(type.Name);
			if (description.ChipType != type.Type) return false; // (the player has a chip with the same name)

			// Find out which way around it has to be
			PinInstance[] mainSide = adjacentPins.GroupBy(p => p.Side).OrderByDescending(g => g.Count()).First().ToArray();
			Vector2 direction = mainSide[0].ForwardDir;
			int id = IDGenerator.GenerateNewElementID(chip);
			float bestCost = float.MaxValue;

			for (int i = 0; i < 8; i++)
			{
				SubChipDescription desc = DescriptionCreator.CreateBuiltinSubChipDescriptionForPlacement(description.ChipType, description.Name, id, Vector2.zero);
				desc.Turns = i & 3;
				desc.IsMirrored = i >= 4;
				SubChipInstance option = new(description, desc);
				PinInstance[] facingPins = adjacentPins.Length > 1 ? SignalNames.GetLegs(option) : new[] { GetWholePin(option) };
				if (facingPins[0].ForwardDir != -direction) continue;

				int middle = Array.IndexOf(adjacentPins, mainSide[mainSide.Length / 2]);
				option.Position += adjacentPins[middle].GetWorldPos() - facingPins[middle].GetWorldPos();
				float cost = adjacentPins.Select((pin, pinIndex) => (pin.GetWorldPos() - facingPins[pinIndex].GetWorldPos()).magnitude).Sum();
				if (cost >= bestCost - 0.001f) continue;

				// Leave enough space for the wires in between
				int gapCellCount = cost < 0.01f ? 4 : 4 + adjacentPins.Length;
				option.Position += direction * (gapCellCount * DrawSettings.GridSize);
				bestCost = cost;
				converter = option;
			}

			HashSet<WireInstance> affectedWires = affectedPins.Select(nets.GetNet).Where(n => n != null).SelectMany(n => n.Wires).ToHashSet();
			Bounds2D[] parts = chip.Elements.Where(e => e.IsObstacle).Select(e => e.BoundingBox).ToArray();
			Bounds2D[] wires = chip.Wires.Where(w => !affectedWires.Contains(w)).SelectMany(GetSegments).ToArray();
			ChipMaker.MoveToFreeSpace(converter, box => parts.Any(Bounds2D.Grow(box, DrawSettings.GridSize).Overlaps) || wires.Any(box.Overlaps));

			chip.AddNewSubChip(converter, true);
			addedConverters.Add(converter);
			return true;

			static IEnumerable<Bounds2D> GetSegments(WireInstance wire)
			{
				Vector2[] points = WireReconnector.GetPoints(wire);
				for (int i = 0; i + 1 < points.Length; i++) yield return new Bounds2D(Vector2.Min(points[i], points[i + 1]), Vector2.Max(points[i], points[i + 1]));
			}
		}

		// ---- Wires ----

		void RemoveWires(PinInstance[] pins)
		{
			WireInstance[] attached = chip.Wires.Where(w => pins.Contains(w.SourcePin) || pins.Contains(w.TargetPin)).ToArray();
			foreach (WireInstance wire in attached) WireReconnector.RemoveWire(chip, wire);
			LostWireCount += attached.Length;
		}

		WireInstance Connect(PinInstance a, PinInstance b)
		{
			(PinInstance source, PinInstance target) = a.IsSourcePin ? (a, b) : (b, a);
			int spawnOrder = chip.Wires.Count == 0 ? 0 : chip.Wires.Max(w => w.spawnOrder) + 1;
			WireInstance wire = new(new WireInstance.ConnectionInfo { pin = source }, new WireInstance.ConnectionInfo { pin = target }, new[] { source.GetWorldPos(), target.GetWorldPos() }, spawnOrder);
			chip.Wires.Add(wire);
			return wire;
		}

		// Connect all wires to the new version of each pin (which may have a different number of bits).
		// A junction is a pin on the other side of the splitter or merger that the wire used to go to. In that case, the given old position becomes part of the wire.
		void ChangePins(Dictionary<PinInstance, PinInstance> newPins, Dictionary<PinInstance, Vector2> junctions = null)
		{
			Dictionary<WireInstance, Vector2[]> oldPoints = chip.Wires.ToDictionary(w => w, WireReconnector.GetPoints);
			Dictionary<WireInstance, (WireInstance wire, int segmentOffset)> newWires = new();

			foreach (WireInstance wire in WireReconnector.GetInOrderOfAttachment(chip.Wires))
			{
				List<Vector2> points = oldPoints[wire].ToList();
				WireInstance.ConnectionInfo source = Update(wire.SourceConnectionInfo, out Vector2[] pointsAtSource), target = Update(wire.TargetConnectionInfo, out Vector2[] pointsAtTarget);

				if (source.pin.bitCount == wire.bitCount)
				{
					wire.SourceConnectionInfo = source;
					wire.TargetConnectionInfo = target;
					continue;
				}

				points.InsertRange(0, pointsAtSource.Reverse());
				points.AddRange(pointsAtTarget);
				WireInstance newWire = new(source, target, points.ToArray(), wire.spawnOrder) { Name = wire.Name };
				newWires.Add(wire, (newWire, pointsAtSource.Length));
				chip.Wires[chip.Wires.IndexOf(wire)] = newWire;
			}

			WireInstance.ConnectionInfo Update(WireInstance.ConnectionInfo connection, out Vector2[] extraPoints)
			{
				extraPoints = Array.Empty<Vector2>();

				if (newPins.TryGetValue(connection.pin, out PinInstance newPin))
				{
					if (junctions != null && junctions.TryGetValue(newPin, out Vector2 oldPosition) && !connection.IsConnectedAtWire)
					{
						Vector2 position = newPin.GetWorldPos(), middle = (position + oldPosition) / 2;
						extraPoints = newPin.IsOnVerticalEdge
							? new[] { new Vector2(middle.x, oldPosition.y), new Vector2(middle.x, position.y), position }
							: new[] { new Vector2(oldPosition.x, middle.y), new Vector2(position.x, middle.y), position };
					}

					connection.pin = newPin;
				}

				if (connection.IsConnectedAtWire && newWires.TryGetValue(connection.connectedWire, out (WireInstance wire, int segmentOffset) parent))
				{
					connection.connectedWire = parent.wire;
					connection.wireConnectionSegmentIndex += parent.segmentOffset;
				}

				return connection;
			}
		}

		// Find paths for new wires, and for those that go to pins which used to be somewhere else
		void UpdateWires(Dictionary<PinInstance, Vector2> oldPositions, IEnumerable<WireInstance> newWires)
		{
			List<(WireInstance wire, Vector2[] oldPoints, bool hasSourceChanged)> movedWires = new();
			List<WireInstance> toRoute = new(newWires);

			foreach (WireInstance wire in chip.Wires)
			{
				if (toRoute.Contains(wire)) continue;

				bool hasSourceMoved = HasMoved(wire.SourceConnectionInfo, out Vector2 sourceOffset), hasTargetMoved = HasMoved(wire.TargetConnectionInfo, out Vector2 targetOffset);
				if (!hasSourceMoved && !hasTargetMoved) continue;

				if (!hasSourceMoved || !hasTargetMoved)
				{
					Vector2[] points = WireReconnector.GetPoints(wire);
					points[hasSourceMoved ? 0 : ^1] -= hasSourceMoved ? sourceOffset : targetOffset;
					movedWires.Add((wire, points, hasSourceMoved));
				}
				else if ((sourceOffset - targetOffset).magnitude < 0.001f && !chip.Wires.Any(w => w.IsConnectedToWire(wire)))
				{
					// Move the wire as a whole
					WireInstance.ShapeState shape = wire.GetShapeState();
					wire.ApplyShapeState(new WireInstance.ShapeState(shape.Points.Select(p => p + sourceOffset).ToArray(), shape.SourceConnectionPoint + sourceOffset, shape.TargetConnectionPoint + sourceOffset, shape.SourceSegmentIndex, shape.TargetSegmentIndex, shape.Name));
				}
				else toRoute.Add(wire);
			}

			wiresToTidy.UnionWith(movedWires.Select(m => m.wire).Concat(toRoute));
			new WireRouter(chip).ReconnectEnds(movedWires, toRoute, 1); // (tidied later)
			WireReconnector.CleanUp(chip);

			bool HasMoved(WireInstance.ConnectionInfo connection, out Vector2 offset)
			{
				offset = Vector2.zero;
				if (connection.IsConnectedAtWire || !oldPositions.TryGetValue(connection.pin, out Vector2 oldPosition)) return false;
				offset = connection.pin.GetWorldPos() - oldPosition;
				return offset.magnitude > 0.001f;
			}
		}
	}
}
