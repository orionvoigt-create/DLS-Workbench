using System;
using System.Collections.Generic;
using System.Linq;
using DLS.Description;
using DLS.Graphics;
using DLS.SaveSystem;
using DLS.Simulation;
using Seb.Types;
using Seb.Vis.Text.Rendering;
using UnityEngine;

namespace DLS.Game
{
	// Turns some parts of a chip into a new chip. Every signal that goes from these parts to the rest of the chip gets a pin.
	public class ChipMaker
	{
		readonly DevChipInstance chip;
		readonly HashSet<IMoveable> parts;
		readonly ChipNets nets;
		readonly Bounds2D bounds;
		readonly List<Pin> connectedPins = new();
		readonly List<Pin> unconnectedPins = new(); // these parts have some more pins, which aren't connected to anything yet

		// Should there be a pin for these as well?
		public bool IncludeUnconnectedPins;

		public int PartCount => parts.Count(p => p is SubChipInstance);
		public int UnconnectedPinCount => unconnectedPins.Count;
		public IReadOnlyList<Pin> Pins { get; private set; }

		public class Pin
		{
			public string Name;
			public bool IsInput; // (also true for two-way pins)
			public bool IsTwoWay;
			public PinInstance[] InsidePins;
			public PinInstance[] OutsidePins;
			public PinColour Colour;
			public string[] BitLabels;
			public PinValueDisplayMode DisplayMode;

			public PinSide Side; // of the new chip
			public Vector2 Crossing; // where the wire enters the area that's taken up by the parts

			public PinBitCount BitCount => InsidePins[0].bitCount;
			public bool IsOnLeftWhenEditing => Side == PinSide.Left || (Side != PinSide.Right && IsInput);
		}

		public ChipMaker(DevChipInstance chip, IEnumerable<IMoveable> selection)
		{
			this.chip = chip;
			nets = new ChipNets(chip);

			// (input and output pins always stay outside)
			parts = selection.Where(e => e is not DevPinInstance).ToHashSet();
			bounds = GetBounds(parts);

			foreach (ChipNets.Net net in nets.All)
			{
				PinInstance[] inside = net.Pins.Where(IsInside).ToArray(), outside = net.Pins.Where(p => !IsInside(p)).ToArray();
				if (inside.Length == 0) continue;

				bool isSending = inside.Any(CanSend), isReceiving = inside.Any(CanReceive);

				if (outside.Length > 0)
				{
					bool isTwoWay = isSending && isReceiving && outside.Any(CanSend);
					connectedPins.Add(CreatePin(net, inside, outside, !isSending || isTwoWay, isTwoWay));
				}
				else if (isReceiving && !isSending) unconnectedPins.Add(CreatePin(net, inside, outside, true, false));
			}

			foreach (PinInstance pin in parts.OfType<SubChipInstance>().Where(s => !s.IsBus).SelectMany(s => s.AllPins))
			{
				if (nets.GetNet(pin) == null && !pin.IsMarkedUnused) unconnectedPins.Add(CreatePin(null, new[] { pin }, Array.Empty<PinInstance>(), !pin.IsSourcePin, pin.IsTwoWay));
			}

			IncludeUnconnectedPins = connectedPins.Count == 0;
			UpdatePins();

			bool IsInside(PinInstance pin) => parts.Contains(pin.parent);
		}

		static bool CanSend(PinInstance pin) => !pin.IsBusPin && (pin.IsSourcePin || pin.IsTwoWay);
		static bool CanReceive(PinInstance pin) => !pin.IsBusPin && (!pin.IsSourcePin || pin.IsTwoWay);

		static Bounds2D GetBounds(IEnumerable<IMoveable> elements)
		{
			Bounds2D bounds = Bounds2D.CreateEmpty();
			foreach (IMoveable element in elements) bounds = Bounds2D.Grow(bounds, element.BoundingBox);
			return bounds;
		}

		// ---- Pins ----

		Pin CreatePin(ChipNets.Net net, PinInstance[] inside, PinInstance[] outside, bool isInput, bool isTwoWay)
		{
			DevPinInstance devPin = outside.Select(p => p.parent).OfType<DevPinInstance>().FirstOrDefault();
			PinInstance sender = (isInput ? outside : inside).FirstOrDefault(CanSend) ?? inside[0];

			Pin pin = new()
			{
				IsInput = isInput,
				IsTwoWay = isTwoWay,
				InsidePins = inside,
				OutsidePins = outside,
				Colour = sender.Colour,
				BitLabels = (string[])outside.Select(p => p.parent).OfType<DevPinInstance>().Select(d => d.BitLabels).FirstOrDefault(l => l != null)?.Clone(),
				DisplayMode = devPin?.pinValueDisplayMode ?? PinValueDisplayMode.Off,
				Side = isInput ? PinSide.Left : PinSide.Right,
				Name = GetName(net, inside, outside, isInput, isTwoWay)
			};

			FindCrossing(net, pin);
			return pin;
		}

		static string GetName(ChipNets.Net net, PinInstance[] inside, PinInstance[] outside, bool isInput, bool isTwoWay)
		{
			return net?.Wires.Select(w => w.Name).FirstOrDefault(n => !string.IsNullOrWhiteSpace(n))
			       ?? GetCommonName(outside.Where(p => p.parent is DevPinInstance))
			       ?? GetCommonName(inside.Where(IsOnCustomChip))
			       ?? GetCommonName(outside.Where(IsOnCustomChip))
			       ?? outside.Where(IsLeg).Select(p => Project.ActiveProject.ViewedChip.SignalNames?.GetLegName(p)).FirstOrDefault(n => n != null)
			       ?? GetCommonName(inside.Where(p => !p.IsBusPin && !IsOnConverter(p)))
			       ?? PinLayoutHelper.GetDefaultName(isInput, isTwoWay);

			static bool IsOnCustomChip(PinInstance pin) => pin.parent is SubChipInstance { ChipType: ChipType.Custom };
			static bool IsOnConverter(PinInstance pin) => pin.parent is SubChipInstance subChip && ChipTypeHelper.IsConversionType(subChip.ChipType);
			static bool IsLeg(PinInstance pin) => IsOnConverter(pin) && SignalNames.GetLegs((SubChipInstance)pin.parent).Contains(pin);

			// (null if they don't all have the same name)
			static string GetCommonName(IEnumerable<PinInstance> pins)
			{
				string[] names = pins.Select(p => p.Name).Where(n => !PinLayoutHelper.IsDefaultName(n)).Distinct().ToArray();
				return names.Length == 1 ? names[0] : null;
			}
		}

		// Find out where the wire of this pin goes into the area of the parts, so that the new pin can be put in a similar place
		void FindCrossing(ChipNets.Net net, Pin pin)
		{
			PinInstance insidePin = pin.InsidePins.OrderBy(p => pin.IsInput == p.IsSourcePin ? 1 : 0).ThenBy(p => p.GetWorldPos().x * (pin.IsInput ? 1 : -1)).First();
			pin.Crossing = insidePin.GetWorldPos();
			WireInstance wire = net?.Wires.FirstOrDefault(w => parts.Contains(w.SourcePin.parent) != parts.Contains(w.TargetPin.parent));
			if (wire == null) return;

			bool isSourceInside = parts.Contains(wire.SourcePin.parent);
			insidePin = isSourceInside ? wire.SourcePin : wire.TargetPin;
			PinInstance outsidePin = isSourceInside ? wire.TargetPin : wire.SourcePin;
			Vector2[] points = WireReconnector.GetPoints(wire);
			if (!isSourceInside) Array.Reverse(points);

			const float padding = 0.01f;
			Bounds2D area = Bounds2D.Grow(bounds, padding);
			int outsideIndex = Array.FindIndex(points, p => !area.PointInBounds(p));

			if (outsideIndex <= 0)
			{
				// (it's attached to a wire which goes through this area)
				pin.Crossing = points[^1];
				return;
			}

			Vector2 from = points[outsideIndex - 1], delta = points[outsideIndex] - from;
			PinSide side = PinSide.Auto;
			float bestT = float.MaxValue;
			Check(PinSide.Left, (area.Left - from.x) / delta.x, delta.x < 0);
			Check(PinSide.Right, (area.Right - from.x) / delta.x, delta.x > 0);
			Check(PinSide.Top, (area.Top - from.y) / delta.y, delta.y > 0);
			Check(PinSide.Bottom, (area.Bottom - from.y) / delta.y, delta.y < 0);
			pin.Crossing = from + delta * bestT;

			// Pins are usually on the left or right, unless the signal clearly belongs at the top or bottom (such as the carry between adders that are above each other)
			bool isPinAtSameSide = PinLayoutHelper.IsVerticalEdge(side) || insidePin.Side == side || (outsidePin.parent is SubChipInstance && PinLayoutHelper.GetOutwardDir(outsidePin.Side) == -PinLayoutHelper.GetOutwardDir(side));
			if (isPinAtSameSide) pin.Side = side;

			void Check(PinSide possibleSide, float t, bool isPossible)
			{
				if (!isPossible || t >= bestT) return;
				bestT = t;
				side = possibleSide;
			}
		}

		public void UpdatePins()
		{
			List<Pin> pins = IncludeUnconnectedPins ? connectedPins.Concat(unconnectedPins).ToList() : connectedPins.ToList();
			pins = pins.OrderBy(p => p.IsOnLeftWhenEditing ? 0 : 1).ThenBy(p => p.Side == PinSide.Top ? 0 : p.Side == PinSide.Bottom ? 2 : 1).ThenByDescending(p => PinLayoutHelper.IsVerticalEdge(p.Side) ? p.Crossing.y : -p.Crossing.x).ToList();
			foreach (Pin pin in pins) pin.Name = RemoveNumber(pin);

			// Several pins with the same name have to be told apart
			HashSet<string> usedNames = pins.Select(p => p.Name).ToHashSet();

			foreach (IGrouping<string, Pin> group in pins.GroupBy(p => StyledChar.RemoveStyles(p.Name).ToUpperInvariant()).Where(g => g.Count() > 1).ToArray())
			{
				int number = 1;

				foreach (Pin pin in group)
				{
					string name;
					string separator = char.IsDigit(group.Key[^1]) ? "." : string.Empty;
					do name = pin.Name + StyledChar.Create(separator + number++, CharStyle.Subscript);
					while (usedNames.Contains(name));

					usedNames.Add(name);
					numberedNames[pin] = pin.Name;
					pin.Name = name;
				}
			}

			Pins = pins;
		}

		readonly Dictionary<Pin, string> numberedNames = new();

		string RemoveNumber(Pin pin) => numberedNames.Remove(pin, out string original) ? original : pin.Name;

		// ---- New chip ----

		// Create the chip. This doesn't have an effect on anything else yet.
		public ChipDescription CreateChip(string name)
		{
			DevChipInstance newChip = chip.CreateCopy();
			HashSet<int> partIDs = parts.Select(p => p.ID).ToHashSet();
			HashSet<IMoveable> otherElements = newChip.Elements.Where(e => !partIDs.Contains(e.ID)).ToHashSet();

			// Input pins go on the left, and output pins on the right
			pinIDs.Clear();
			Dictionary<Pin, DevPinInstance> devPins = new();
			Dictionary<PinAddress, DevPinInstance> devPinLookup = new();
			AddDevPins(true);
			AddDevPins(false);

			WireReconnector.Changes changes = WireReconnector.MoveEnds(newChip, otherElements, p => devPinLookup.TryGetValue(p.Address, out DevPinInstance devPin) ? devPin.Pin : null);
			foreach (IMoveable element in otherElements) newChip.DeleteElement(element);

			// Pins that weren't connected to anything so far
			foreach (Pin pin in Pins.Where(p => p.OutsidePins.Length == 0))
			{
				newChip.TryFindPin(pin.InsidePins[0].Address, out PinInstance insidePin);
				PinInstance devPin = devPins[pin].Pin;
				(PinInstance source, PinInstance target) = pin.IsInput ? (devPin, insidePin) : (insidePin, devPin);
				WireInstance wire = new(new WireInstance.ConnectionInfo { pin = source }, new WireInstance.ConnectionInfo { pin = target }, new[] { source.GetWorldPos(), target.GetWorldPos() }, newChip.Wires.Count);
				newChip.AddWire(wire, true);
				changes.NewWires.Add(wire);
			}

			new WireRouter(newChip).ReconnectEnds(changes.MovedWires, changes.NewWires);
			WireReconnector.CleanUp(newChip);

			newChip.LastSavedDescription = null; // (this isn't a version of the chip that the parts came from)
			ChipDescription desc = DescriptionCreator.CreateChipDescription(newChip);
			MoveToCentre(desc, GetBounds(newChip.Elements).Centre);
			desc.Name = name;
			desc.Size = PinLayoutHelper.CalculateMinChipSize(desc);

			if (Pins.Any(p => !PinLayoutHelper.IsVerticalEdge(p.Side)))
			{
				PinLayoutHelper.ArrangePins(desc, p =>
				{
					Pin pin = pinIDs.First(x => x.Value == p.ID).Key;
					return (pin.Side, PinLayoutHelper.IsVerticalEdge(pin.Side) ? -pin.Crossing.y : pin.Crossing.x);
				});
			}

			return desc;

			void AddDevPins(bool isLeft)
			{
				const float gap = 0.25f;
				Pin[] pins = Pins.Where(p => p.IsOnLeftWhenEditing == isLeft).ToArray();
				if (pins.Length == 0) return;

				foreach (Pin pin in pins)
				{
					PinDescription desc = new(pin.Name, IDGenerator.GenerateNewElementID(newChip), Vector2.zero, pin.BitCount, pin.Colour, pin.DisplayMode)
					{
						IsTwoWay = pin.IsTwoWay,
						IsFlipped = pin.IsInput != isLeft, // (the pin is then on that side of the finished chip as well)
						BitLabels = pin.BitLabels
					};

					DevPinInstance devPin = new(desc, pin.IsInput);
					newChip.AddNewDevPin(devPin, true);
					devPins.Add(pin, devPin);
					pinIDs.Add(pin, desc.ID);
					foreach (PinInstance outside in pin.OutsidePins) devPinLookup.Add(outside.Address, devPin);
				}

				// Try to keep each pin at the same height as its wire
				float[] heights = pins.Select(p => devPins[p].BoundingBox.Height + gap).ToArray();
				float[] positions = SpreadOut(pins.Select(p => p.Side == PinSide.Top ? bounds.Top + 1 : p.Side == PinSide.Bottom ? bounds.Bottom - 1 : p.Crossing.y).ToArray(), heights);
				float distance = 1 + Mathf.Min(pins.Length, 16) * DrawSettings.GridSize;
				float x = isLeft ? bounds.Left - distance : bounds.Right + distance;

				for (int i = 0; i < pins.Length; i++)
				{
					DevPinInstance devPin = devPins[pins[i]];
					devPin.Position += GridHelper.SnapToGrid(new Vector2(x, positions[i])) - devPin.PinPosition;
				}
			}
		}

		readonly Dictionary<Pin, int> pinIDs = new(); // of the new chip

		// Move things (given from top to bottom) apart so that each has got enough space, while staying as close as possible to where they should be
		static float[] SpreadOut(float[] desiredPositions, float[] sizes)
		{
			// Neighbours that would get too close are combined into a block, which goes to the average of the places that its members want to have
			List<(int first, int count, float size, float top)> blocks = new();

			for (int i = 0; i < sizes.Length; i++)
			{
				(int first, int count, float size, float top) block = (i, 1, sizes[i], desiredPositions[i] + sizes[i] / 2);

				while (blocks.Count > 0 && blocks[^1].top - blocks[^1].size < block.top)
				{
					(int first, int count, float size, float top) previous = blocks[^1];
					blocks.RemoveAt(blocks.Count - 1);
					float top = (previous.top * previous.count + (block.top + previous.size) * block.count) / (previous.count + block.count);
					block = (previous.first, previous.count + block.count, previous.size + block.size, top);
				}

				blocks.Add(block);
			}

			float[] positions = new float[sizes.Length];

			foreach ((int first, int count, _, float top) in blocks)
			{
				float y = top;

				for (int i = first; i < first + count; i++)
				{
					positions[i] = y - sizes[i] / 2;
					y -= sizes[i];
				}
			}

			return positions;
		}

		static void MoveToCentre(ChipDescription desc, Vector2 centre)
		{
			Vector2 offset = -GridHelper.SnapToGrid(centre);
			for (int i = 0; i < desc.SubChips.Length; i++) desc.SubChips[i].Position += offset;
			for (int i = 0; i < desc.InputPins.Length; i++) desc.InputPins[i].Position += offset;
			for (int i = 0; i < desc.OutputPins.Length; i++) desc.OutputPins[i].Position += offset;
			for (int i = 0; i < (desc.CanvasNotes?.Length ?? 0); i++) desc.CanvasNotes[i].Position += offset;

			foreach (WireDescription wire in desc.Wires)
			{
				bool isSourceAtWire = wire.ConnectionType is WireConnectionType.ToWireSource or WireConnectionType.ToWires, isTargetAtWire = wire.ConnectionType is WireConnectionType.ToWireTarget or WireConnectionType.ToWires;

				for (int i = 0; i < wire.Points.Length; i++)
				{
					// (ends that are connected to a pin don't have a position, see DescriptionCreator)
					if ((i > 0 || isSourceAtWire) && (i < wire.Points.Length - 1 || isTargetAtWire)) wire.Points[i] += offset;
				}
			}
		}

		// ---- Outside ----

		// Get the state of the original chip with the new chip in place of the parts (the new chip must be in the library already)
		public Replacement ReplaceParts(ChipDescription newChip)
		{
			DevChipInstance copy = chip.CreateCopy();
			HashSet<int> partIDs = parts.Select(p => p.ID).ToHashSet();
			HashSet<IMoveable> oldParts = copy.Elements.Where(e => partIDs.Contains(e.ID)).ToHashSet();

			OutputPinColourInfo[] colours = Pins.Where(p => !p.IsInput || p.IsTwoWay).Select(p => new OutputPinColourInfo(p.Colour, pinIDs[p])).ToArray();
			SubChipDescription desc = new(newChip.Name, IDGenerator.GenerateNewElementID(copy), string.Empty, bounds.Centre, colours);
			SubChipInstance subChip = new(newChip, desc);
			subChip.Position += GridHelper.SnapToGrid(subChip.SnapPoint) - subChip.SnapPoint;
			MoveToFreeSpace(subChip, copy.Elements.Where(e => e.IsObstacle && !oldParts.Contains(e)).Select(e => e.BoundingBox).ToArray());

			Dictionary<PinAddress, PinInstance> newPins = new();

			foreach (Pin pin in Pins)
			{
				PinInstance newPin = subChip.AllPins.First(p => p.Address.PinID == pinIDs[pin]);
				foreach (PinInstance inside in pin.InsidePins) newPins.Add(inside.Address, newPin);
			}

			WireReconnector.Changes changes = WireReconnector.MoveEnds(copy, oldParts, p => newPins.GetValueOrDefault(p.Address));
			foreach (IMoveable part in oldParts) copy.DeleteElement(part);
			copy.AddNewSubChip(subChip, true);

			new WireRouter(copy).ReconnectEnds(changes.MovedWires, changes.NewWires);
			WireReconnector.CleanUp(copy);

			return new Replacement
			{
				State = new ChipState(copy),
				NewChipID = subChip.ID,
				Links = parts.OfType<SubChipInstance>().Select(p => new PartLink(p.ID, subChip.ID, p.ID)).ToArray()
			};
		}

		public static void MoveToFreeSpace(IMoveable part, Bounds2D[] obstacles)
		{
			MoveToFreeSpace(part, box => obstacles.Any(Bounds2D.Grow(box, DrawSettings.GridSize).Overlaps));
		}

		// Move the part to the closest place where the given function says that it isn't blocked
		public static void MoveToFreeSpace(IMoveable part, Func<Bounds2D, bool> isBlocked)
		{
			const int maxSteps = 200;
			Vector2 centre = part.Position;
			Vector2 best = centre;
			float bestDistance = float.MaxValue;

			for (int ring = 0; ring <= maxSteps; ring++)
			{
				if (ring * DrawSettings.GridSize > bestDistance) break;

				for (int y = -ring; y <= ring; y++)
				{
					for (int x = -ring; x <= ring; x += Mathf.Abs(y) == ring ? 1 : Mathf.Max(1, ring * 2))
					{
						Vector2 offset = new Vector2(x, y) * DrawSettings.GridSize;
						if (offset.magnitude >= bestDistance) continue;

						part.Position = centre + offset;
						if (isBlocked(part.BoundingBox)) continue;

						bestDistance = offset.magnitude;
						best = part.Position;
					}
				}
			}

			part.Position = best;
		}

		public class Replacement
		{
			public ChipState State;
			public int NewChipID;
			public PartLink[] Links;
		}
	}
}
