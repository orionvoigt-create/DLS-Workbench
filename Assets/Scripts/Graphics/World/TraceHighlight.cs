using System.Collections.Generic;
using DLS.Game;
using Seb.Helpers;
using Seb.Vis;
using UnityEngine;

namespace DLS.Graphics
{
	// Lights up everything that a wire's signal reaches (or everything that reaches it, when tracing back), and draws the rest of the chip darker
	public static class TraceHighlight
	{
		const float DimAlpha = 0.75f;
		static readonly Color glowCol = new(1, 0.85f, 0.2f, 0.35f); // (how much of the background is drawn over the parts that aren't lit)

		static PinInstance startPin;
		static WireInstance startWire;
		static bool isBackwards;
		static DevChipInstance tracedChip;
		static int wireCountPrev = -1, elementCountPrev = -1;

		static readonly HashSet<object> lit = new();

		public static bool IsActive => startPin != null;
		public static bool IsBackwards => isBackwards;

		public static void Start(WireInstance wire, bool backwards)
		{
			if (wire?.SourcePin == null) return;
			Start(wire.SourcePin, backwards, wire);
		}

		public static void Start(PinInstance pin, bool backwards, WireInstance wire = null)
		{
			startPin = pin;
			startWire = wire;
			isBackwards = backwards;
			tracedChip = null;
			SignalReach.ClearCache(); // (chips may have been saved since the last time)
			Toast.Show(backwards ? "Showing everything that reaches this. Esc stops." : "Showing everything this reaches. Esc stops.");
		}

		public static void Stop()
		{
			startPin = null;
			startWire = null;
			lit.Clear();
		}

		public static bool IsLit(object element) => IsActive && lit.Contains(element);

		// Is the element drawn darker?
		public static bool IsDimmed(object element) => IsActive && !lit.Contains(element);

		public static Color Dim(object element, Color col) => IsDimmed(element) ? Color.Lerp(col, ActiveBackground, DimAlpha) : col;

		static Color ActiveBackground => DrawSettings.ActiveTheme.BackgroundCol;

		// Called every frame before the chip is drawn
		public static void Update(Project project)
		{
			if (!IsActive) return;

			DevChipInstance chip = project.ViewedChip;
			if (KeyboardShortcuts.CancelShortcutTriggered || (tracedChip != null && chip != tracedChip) || !chip.Elements.Contains(startPin.parent))
			{
				Stop();
				return;
			}

			// Work it out again when something has been connected or removed
			if (chip != tracedChip || chip.Wires.Count != wireCountPrev || chip.Elements.Count != elementCountPrev)
			{
				tracedChip = chip;
				wireCountPrev = chip.Wires.Count;
				elementCountPrev = chip.Elements.Count;
				Calculate(chip, project.chipLibrary);
			}
		}

		static void Calculate(DevChipInstance chip, ChipLibrary lib)
		{
			lit.Clear();

			// Pins that each pin leads to (backwards: comes from)
			Dictionary<PinInstance, List<(PinInstance pin, WireInstance wire)>> next = new();

			foreach (WireInstance wire in chip.Wires)
			{
				if (!wire.IsFullyConnected) continue;
				bool bothWays = wire.IsJoiningWire || wire.IsBusWire;
				if (bothWays || !isBackwards) Add(wire.SourcePin, wire.TargetPin, wire);
				if (bothWays || isBackwards) Add(wire.TargetPin, wire.SourcePin, wire);
			}

			foreach (IMoveable element in chip.Elements)
			{
				if (element is not SubChipInstance subChip) continue;
				bool isBus = subChip.IsBus;

				foreach (PinInstance input in subChip.InputPins)
				{
					foreach (int outputID in SignalReach.OutputsReachedFrom(subChip.OriginalDescription, lib, input.Address.PinID, subChip.FoldedPins))
					{
						PinInstance output = FindPin(subChip, outputID);
						if (output == null) continue;
						if (isBus || !isBackwards) Add(input, output, null);
						if (isBus || isBackwards) Add(output, input, null);
					}
				}
			}

			// Follow the signal
			HashSet<PinInstance> visited = new() { startPin };
			Queue<PinInstance> queue = new();
			queue.Enqueue(startPin);
			if (startWire != null) lit.Add(startWire);
			if (startWire?.TargetPin != null && isBackwards) lit.Add(startWire.TargetPin.parent); // (where the wire goes, when tracing back from it)

			while (queue.Count > 0)
			{
				PinInstance pin = queue.Dequeue();
				LightOwner(pin);
				if (!next.TryGetValue(pin, out List<(PinInstance pin, WireInstance wire)> following)) continue;

				foreach ((PinInstance nextPin, WireInstance wire) in following)
				{
					if (wire != null) lit.Add(wire);
					if (visited.Add(nextPin)) queue.Enqueue(nextPin);
				}
			}

			void Add(PinInstance from, PinInstance to, WireInstance wire)
			{
				if (!next.TryGetValue(from, out List<(PinInstance, WireInstance)> list)) next[from] = list = new List<(PinInstance, WireInstance)>();
				list.Add((to, wire));
			}

			// A chip is lit when the signal goes into it (backwards: comes out of it), and a pin when the signal gets to it
			void LightOwner(PinInstance pin)
			{
				if (pin.parent is DevPinInstance devPin) lit.Add(devPin);
				else if (pin.parent is SubChipInstance subChip && (pin.IsTwoWay || subChip.IsBus || pin.IsSourcePin == isBackwards)) lit.Add(subChip);
			}
		}

		static PinInstance FindPin(SubChipInstance subChip, int pinID)
		{
			foreach (PinInstance pin in subChip.AllPins)
			{
				if (pin.Address.PinID == pinID) return pin;
			}

			return null;
		}

		// Soft band under a lit wire, so that the path stands out
		public static void DrawGlowUnder(WireInstance wire)
		{
			if (!IsLit(wire)) return;

			float thickness = Mathf.Max(DrawSettings.WireHighlightedThickness * 2.5f, WireLayoutHelper.GetBitThickness(wire.bitCount) * (int)wire.bitCount * 0.5f + DrawSettings.WireHighlightedThickness * 2);
			for (int i = 0; i < wire.WirePointCount - 1; i++)
			{
				Draw.Line(wire.GetWirePoint(i), wire.GetWirePoint(i + 1), thickness, glowCol);
			}
		}

		// Darkens the parts that aren't lit (drawn over them)
		public static void DrawDimmedParts(DevChipInstance chip)
		{
			if (!IsActive) return;

			Color col = ActiveBackground;
			col.a = DimAlpha;

			foreach (IMoveable element in chip.Elements)
			{
				if (element is SubChipInstance or DevPinInstance && !lit.Contains(element))
				{
					Draw.Quad(element.SelectionBoundingBox.Centre, element.SelectionBoundingBox.Size, col);
				}
			}
		}
	}
}
