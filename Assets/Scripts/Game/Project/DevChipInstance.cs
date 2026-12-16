using System;
using System.Collections.Generic;
using System.Linq;
using DLS.Description;
using DLS.SaveSystem;
using DLS.Simulation;
using Seb.Types;
using UnityEngine;

namespace DLS.Game
{
	public class DevChipInstance
	{
		public readonly List<IMoveable> Elements = new();
		public readonly List<WireInstance> Wires = new();

		public readonly UndoController UndoController;

		// Names of all the chips which contain this chip (either directly, or inside some other subchip)
		public readonly HashSet<string> AllParentChipNames = new(ChipDescription.NameComparer);

		public ChipDescription LastSavedDescription;
		DevPinInstance[] inputPins_cached = Array.Empty<DevPinInstance>();
		bool elementsModifiedSinceLastArrayUpdate;
		int pinNumbersHash;
		bool hasJoiningWires;
		bool isDisplayingJoinedSignals; // only used from the sim thread

		public SimChip SimChip;
		bool hasSimChip;

		public string ChipName => LastSavedDescription == null ? string.Empty : LastSavedDescription.Name;

		public DevChipInstance()
		{
			UndoController = new UndoController(this);
		}

		public void SetSimChip(SimChip simChip)
		{
			hasSimChip = true;
			SimChip = simChip;
		}

		public void RebuildSimulation()
		{
			ChipDescription desc = DescriptionCreator.CreateChipDescription(this);
			SimChip simChip = Simulator.BuildSimChip(desc, Project.ActiveProject.chipLibrary);
			SetSimChip(simChip);
		}


		public DevPinInstance[] GetInputPins()
		{
			if (elementsModifiedSinceLastArrayUpdate)
			{
				elementsModifiedSinceLastArrayUpdate = false;
				inputPins_cached = Elements.OfType<DevPinInstance>().Where(p => p.IsInputPin).ToArray();
			}

			return inputPins_cached;
		}

		public static (DevChipInstance devChip, bool anyElementFailedToLoad) LoadFromDescriptionTest(ChipDescription description, ChipLibrary library)
		{
			DevChipInstance instance = new();
			instance.LastSavedDescription = description;

			// Set any null arrays to empty so don't have to check
			description.SubChips ??= Array.Empty<SubChipDescription>();
			description.InputPins ??= Array.Empty<PinDescription>();
			description.OutputPins ??= Array.Empty<PinDescription>();
			description.Wires ??= Array.Empty<WireDescription>();

			bool anyElementFailedToLoad = false;

			// Load subchips
			foreach (SubChipDescription subChipDescription in description.SubChips)
			{
				if (library.TryGetChipDescription(subChipDescription.Name, out ChipDescription fullDescriptionOfSubchip))
				{
					SubChipInstance subChip = new(fullDescriptionOfSubchip, subChipDescription);
					instance.AddNewSubChip(subChip, true);
				}
				else anyElementFailedToLoad = true;
			}

			// Load dev pins
			for (int i = 0; i < description.InputPins.Length; i++)
			{
				PinDescription pinDescription = description.InputPins[i];
				instance.AddNewDevPin(new DevPinInstance(pinDescription, true), true);
			}

			for (int i = 0; i < description.OutputPins.Length; i++)
			{
				PinDescription pinDescription = description.OutputPins[i];
				instance.AddNewDevPin(new DevPinInstance(pinDescription, false), true);
			}

			// ---- Load wires ----
			// Wires can fail to load if associated pin was deleted from subchip. This means that wire indices stored in the save data might not line up with our loaded wires list.
			// So, keep track here of the wires with correct indices (with failed entries just being left as null)
			WireInstance[] loadedWiresWithOriginalIndices = new WireInstance[description.Wires.Length];

			for (int i = 0; i < description.Wires.Length; i++)
			{
				WireDescription wireDescription = description.Wires[i];
				(WireInstance loadedWire, bool failed) = TryLoadWireFromDescription(wireDescription, i, instance, loadedWiresWithOriginalIndices);

				if (!failed) instance.AddWire(loadedWire, true);

				loadedWiresWithOriginalIndices[i] = loadedWire;
				anyElementFailedToLoad |= failed;
			}

			instance.RegenerateParentChipNamesHash();

			return (instance, anyElementFailedToLoad);
		}

		public static (WireInstance loadedWire, bool failed) TryLoadWireFromDescription(WireDescription wireDescription, int wireIndex, DevChipInstance instance, IList<WireInstance> allWires)
		{
			bool failedToLoad = false;
			WireInstance loadedWire = null;

			instance.TryFindPin(wireDescription.SourcePinAddress, out PinInstance sourcePin);
			instance.TryFindPin(wireDescription.TargetPinAddress, out PinInstance targetPin);

			if (sourcePin != null && targetPin != null)
			{
				WireInstance.ConnectionInfo sourceConnection = new() { pin = sourcePin };
				WireInstance.ConnectionInfo targetConnection = new() { pin = targetPin };

				switch (wireDescription.ConnectionType)
				{
					case WireConnectionType.ToWireSource:
						ConnectToWire(ref sourceConnection, wireDescription.ConnectedWireIndex, wireDescription.ConnectedWireSegmentIndex);
						break;
					case WireConnectionType.ToWireTarget:
						ConnectToWire(ref targetConnection, wireDescription.ConnectedWireIndex, wireDescription.ConnectedWireSegmentIndex);
						break;
					case WireConnectionType.ToWires:
						ConnectToWire(ref sourceConnection, wireDescription.ConnectedWireIndex, wireDescription.ConnectedWireSegmentIndex);
						ConnectToWire(ref targetConnection, wireDescription.TargetConnectedWireIndex, wireDescription.TargetConnectedWireSegmentIndex);
						break;
				}

				loadedWire = new WireInstance(sourceConnection, targetConnection, wireDescription.Points, wireIndex) { Name = wireDescription.Name };
			}
			else
			{
				failedToLoad = true;
			}

			return (loadedWire, failedToLoad);

			void ConnectToWire(ref WireInstance.ConnectionInfo connection, int connectedWireIndex, int segmentIndex)
			{
				WireInstance connectedWire = connectedWireIndex >= 0 ? allWires[connectedWireIndex] : null;

				// If the other wire did load, double check that it connects to the same pin that this wire is expecting
				// (this should always be the case, but a bug in a previous version could cause save files to contain bad connection data)
				bool isValid = connectedWire != null && (PinAddress.Equals(connectedWire.SourcePin.Address, connection.pin.Address) || PinAddress.Equals(connectedWire.TargetPin_BusCorrected.Address, connection.pin.Address));

				// If the other wire failed to load, then fallback to connecting directly to the pin
				// (Load failure could be due to a pin could being deleted from a subchip, or the whole subchip being deleted from the library for example)
				if (!isValid)
				{
					failedToLoad = true;
					return;
				}

				connection.connectedWire = connectedWire;
				connection.wireConnectionSegmentIndex = segmentIndex;
			}
		}

		// Check if subchip can be added
		// The chip may not contain a copy of itself (either directly, or inside some other chip)
		public bool CanAddSubchip(string subchipName)
		{
			// Check if the chip we want to add is the chip itself
			if (ChipDescription.NameMatch(ChipName, subchipName)) return false;
			// Check if the chip we want to add contains this chip
			return !AllParentChipNames.Contains(subchipName);
		}

		public void DeleteSubchipsByName(string removeName)
		{
			List<SubChipInstance> subchipsToDelete = new();

			foreach (IMoveable element in Elements)
			{
				if (element is SubChipInstance subchip)
				{
					if (subchip.Description.NameMatch(removeName))
					{
						subchipsToDelete.Add(subchip);
					}
				}
			}

			foreach (SubChipInstance subchip in subchipsToDelete)
			{
				DeleteSubChip(subchip);
			}
		}

		public void NotifySaved(ChipDescription savedDescription)
		{
			LastSavedDescription = savedDescription;

			// Pins can be renamed and moved from the customization menu, so make sure they match what was saved
			ApplyPinNamesAndLayout(savedDescription);

			RegenerateParentChipNamesHash();
		}

		public void ApplyPinNamesAndLayout(ChipDescription description)
		{
			foreach (DevPinInstance devPin in Elements.OfType<DevPinInstance>())
			{
				foreach (PinDescription pin in devPin.IsInputPin ? description.InputPins : description.OutputPins)
				{
					if (pin.ID != devPin.ID) continue;
					devPin.Pin.Name = pin.Name;
					devPin.LayoutSide = pin.Side;
					devPin.LayoutSlot = pin.SideSlot;
				}
			}

			pinNumbersHash = 0; // force update
		}

		// Give the input and output pins the numbers they will have on the finished chip (these are only recalculated if something has changed)
		public void UpdatePinNumbers()
		{
			int hash = 1;

			foreach (IMoveable element in Elements)
			{
				if (element is not DevPinInstance devPin) continue;
				hash = HashCode.Combine(hash, devPin.ID, devPin.Position, (int)devPin.LayoutSide, devPin.LayoutSlot, devPin.Pin.Name, devPin.IsFlipped);
			}

			if (hash == pinNumbersHash) return;
			pinNumbersHash = hash;

			ChipDescription desc = DescriptionCreator.CreatePinLayoutDescription(this);
			int[] numbers = PinLayoutHelper.CalculatePinNumbers(PinLayoutHelper.CalculateLayout(desc));

			foreach (DevPinInstance devPin in Elements.OfType<DevPinInstance>())
			{
				devPin.Pin.NumberLabel = numbers[PinLayoutHelper.IndexOfPin(desc, devPin.ID)].ToString();
			}
		}

		public void AddNewSubChip(SubChipInstance subChip, bool isLoading)
		{
			AddElement(subChip);
			if (!isLoading)
			{
				Simulator.AddSubChip(SimChip, subChip.Description, Project.ActiveProject.chipLibrary, subChip.ID, subChip.InternalData);
			}
		}

		public void AddNewDevPin(DevPinInstance pin, bool isLoadingFromFile)
		{
			AddElement(pin);
			if (!isLoadingFromFile)
			{
				Simulator.AddPin(SimChip, pin.ID, pin.IsInputPin, pin.IsTwoWay, pin.BitCount);
			}
		}

		public void AddWire(WireInstance wire, bool isLoading, int insertIndex = -1)
		{
			bool insert = insertIndex != -1;
			if (insert) Wires.Insert(insertIndex, wire);
			else Wires.Add(wire);

			hasJoiningWires |= wire.IsJoiningWire;

			if (!isLoading)
			{
				if (hasJoiningWires) UpdateAllConnectionsInSim();
				else Simulator.AddConnection(SimChip, wire.SourcePin.Address, wire.TargetPin.Address);
			}
		}

		void UpdateAllConnectionsInSim()
		{
			Simulator.SetConnections(SimChip, Wires.Select(w => (w.SourcePin.Address, w.TargetPin.Address)).ToArray());
		}

		void AddElement(IMoveable element)
		{
			Elements.Add(element);
			elementsModifiedSinceLastArrayUpdate = true;
		}

		void RemoveElement(IMoveable element)
		{
			elementsModifiedSinceLastArrayUpdate = true;
			bool success = Elements.Remove(element);
			Debug.Assert(success, "Trying to delete element that was already deleted?");
		}


		ChipNets nets;
		SignalNames signalNames;
		long netsHash;
		int netsFrame = -1;

		// Which pins are connected to each other (updated automatically when something has been changed)
		public ChipNets Nets
		{
			get
			{
				if (nets != null && netsFrame == Time.frameCount) return nets;
				netsFrame = Time.frameCount;

				long hash = ChipContentHash.CalculateConnections(this);
				if (nets != null && hash == netsHash) return nets;

				netsHash = hash;
				nets = new ChipNets(this);
				signalNames = new SignalNames(nets);
				return nets;
			}
		}

		public SignalNames SignalNames => Nets != null ? signalNames : null;

		// Is there enough space around this pin to display each of its bits on its own row?
		public bool HasSpaceToBeTall(DevPinInstance devPin)
		{
			if (devPin.IsTall) return true;

			Vector2 position = devPin.Position;
			devPin.SetTall(true);
			Bounds2D bounds = devPin.BoundingBox;
			devPin.SetTall(false);
			devPin.Position = position;
			return !Elements.Any(e => e != devPin && e.BoundingBox.Overlaps(bounds));
		}

		// The order of elements doesn't affect how the chip works, but it's saved in the file. So, after undoing something it should be the same as
		// before (otherwise the player would be warned about unsaved changes, even though there aren't any)
		public int[] GetElementOrder() => Elements.Select(e => e.ID).ToArray();

		public void SetElementOrder(int[] elementIDs)
		{
			Dictionary<int, int> indices = new();
			for (int i = 0; i < elementIDs.Length; i++) indices[elementIDs[i]] = i;

			IMoveable[] ordered = Elements.OrderBy(e => indices.TryGetValue(e.ID, out int index) ? index : int.MaxValue).ToArray();
			for (int i = 0; i < ordered.Length; i++) Elements[i] = ordered[i];
			elementsModifiedSinceLastArrayUpdate = true;
		}

		public void DeleteDevPin(DevPinInstance devPin)
		{
			DeleteWiresAttachedToPin(devPin.Pin);
			RemoveElement(devPin);
			Simulator.RemovePin(SimChip, devPin.ID);
		}

		public void DeleteWire(WireInstance wireToDelete)
		{
			bool success = Wires.Remove(wireToDelete);
			if (!success) return; // Wire already deleted

			bool hadJoiningWires = hasJoiningWires;
			hasJoiningWires = Wires.Any(w => w.IsJoiningWire);

			// Remove from simulation
			if (hasSimChip)
			{
				if (hadJoiningWires) UpdateAllConnectionsInSim();
				else Simulator.RemoveConnection(SimChip, wireToDelete.SourcePin.Address, wireToDelete.TargetPin.Address);
			}

			// If deleting bus line, automatically delete all other connecting wires
			if (wireToDelete.IsBusWire)
			{
				SubChipInstance busSource = (SubChipInstance)wireToDelete.SourcePin.parent;
				DeleteWiresAttachedToPin(busSource.InputPins[0]);
				DeleteWiresAttachedToPin(busSource.OutputPins[0]);
			}
			// Otherwise connecting wires should connect directly to the pin where the deleted wire used to connect
			else
			{
				foreach (WireInstance other in Wires)
				{
					if (other.IsConnectedToWire(wireToDelete))
					{
						other.RemoveConnectionDependency(wireToDelete);
					}
				}
			}
		}

		// Get all the wires that disappear when the given wire is deleted (for a bus line this includes everything connected to the bus, see DeleteWire)
		public HashSet<WireInstance> GetWiresDeletedWith(WireInstance wireToDelete)
		{
			HashSet<WireInstance> deletedWires = new() { wireToDelete };

			if (wireToDelete.IsBusWire)
			{
				SubChipInstance busSource = (SubChipInstance)wireToDelete.SourcePin.parent;
				deletedWires.UnionWith(Wires.Where(w => IsAttachedToPin(w, busSource.InputPins[0]) || IsAttachedToPin(w, busSource.OutputPins[0])));
			}

			return deletedWires;
		}

		static bool IsAttachedToPin(WireInstance wire, PinInstance pin) => PinAddress.Equals(wire.SourcePin.Address, pin.Address) || PinAddress.Equals(wire.TargetPin.Address, pin.Address);


		void DeleteWiresAttachedToPin(PinInstance pin)
		{
			for (int i = Wires.Count - 1; i >= 0; i--)
			{
				WireInstance wire = Wires[i];
				// Check if wire is connected to the deleted pin
				if (IsAttachedToPin(wire, pin))
				{
					DeleteWire(wire);
				}
			}
		}


		public bool DeleteWiresAttachedToPinOfSubChip(int pinID)
		{
			bool anyDeleted = false;

			for (int i = Wires.Count - 1; i >= 0; i--)
			{
				WireInstance wire = Wires[i];
				bool sourceMatch = wire.SourcePin.parent is SubChipInstance && wire.SourcePin.Address.PinID == pinID;
				bool targetMatch = wire.TargetPin.parent is SubChipInstance && wire.TargetPin.Address.PinID == pinID;

				if (sourceMatch || targetMatch)
				{
					DeleteWire(wire);
					anyDeleted = true;
				}
			}

			return anyDeleted;
		}

		public void GetWiresAttachedToElement(int elementID, HashSet<WireInstance> set)
		{
			foreach (WireInstance wire in Wires)
			{
				bool sourceMatch = wire.SourcePin.Address.PinOwnerID == elementID;
				bool targetMatch = wire.TargetPin.Address.PinOwnerID == elementID;

				if (sourceMatch || targetMatch)
				{
					set.Add(wire);
				}
			}
		}

		public void DeleteWiresAttachedToElement(int elementID)
		{
			for (int i = Wires.Count - 1; i >= 0; i--)
			{
				WireInstance wire = Wires[i];
				bool sourceMatch = wire.SourcePin.Address.PinOwnerID == elementID;
				bool targetMatch = wire.TargetPin.Address.PinOwnerID == elementID;

				if (sourceMatch || targetMatch)
				{
					DeleteWire(wire);
				}
			}
		}


		public void DeleteSubChip(SubChipInstance subChip)
		{
			DeleteWiresAttachedToElement(subChip.ID);
			RemoveElement(subChip);

			if (hasSimChip) Simulator.RemoveSubChip(SimChip, subChip.ID);
		}

		// Delete subchip with given id (if it exists)
		public bool TryDeleteSubChipByID(int id)
		{
			for (int i = 0; i < Elements.Count; i++)
			{
				if (Elements[i] is SubChipInstance subchip && subchip.ID == id)
				{
					DeleteSubChip(subchip);
					return true;
				}
			}

			return false;
		}

		// Delete devpin with given id (if it exists)
		public bool TryDeleteDevPinByID(int id)
		{
			for (int i = 0; i < Elements.Count; i++)
			{
				if (Elements[i] is DevPinInstance devPin && devPin.ID == id)
				{
					DeleteDevPin(devPin);
					return true;
				}
			}

			return false;
		}

		public bool TryGetSubChipByID(int id, out SubChipInstance subchip)
		{
			foreach (IMoveable element in Elements)
			{
				if (element.ID == id)
				{
					subchip = (SubChipInstance)element;
					return true;
				}
			}

			subchip = null;
			return false;
		}

		// Update the currently viewed chip from the state of the corresponding simChip.
		// Optionally don't set input pins since player controls these (at least when editing a chip, rather than viewing it)
		public void UpdateStateFromSim(SimChip simChip, bool updateInputPins)
		{
			try
			{
				foreach (IMoveable element in Elements)
				{
					if (element is DevPinInstance devPin)
					{
						if (devPin.IsInputPin && !devPin.IsTwoWay && !updateInputPins) continue;

						SimPin simPin = simChip.GetSimPinFromAddress(devPin.Pin.Address);

						if (devPin.IsTwoWay)
						{
							// Display whatever is on the wire, no matter which side it's coming from
							SimPin joinPin = simPin.GetJoinPin(simChip);
							devPin.Pin.State = (joinPin ?? simPin).State;
							devPin.Pin.ReceivedColour = joinPin == null || joinPin.latestSourceID == -1 ? null : TryFindPinFromSimPinSource(simChip, joinPin).Colour;
							continue;
						}

						devPin.Pin.State = simPin.State;

						if (devPin.IsInputPin || simPin.latestSourceID == -1) continue;

						// Output pins get colour from whichever pin they last received a signal
						PinInstance colSource = TryFindPinFromSimPinSource(simChip, simPin);
						devPin.Pin.Colour = colSource.Colour;
					}
					// -- Subchip --
					else if (element is SubChipInstance subChip)
					{
						// Update the state of each output pin on the subchip to match the state of corresponding pin in the simulation
						foreach (PinInstance subChipOutputPin in subChip.OutputPins)
						{
							SimPin simPin = simChip.GetSimPinFromAddress(subChipOutputPin.Address);
							subChipOutputPin.State = simPin.State;

							// If is bus, copy colour from the input source
							if (ChipTypeHelper.IsBusOriginType(subChip.ChipType))
							{
								SimPin simInputPin = simChip.GetSimPinFromAddress(subChip.InputPins[0].Address);
								if (simInputPin.latestSourceID == -1) continue;
								PinInstance colSource = TryFindPinFromSimPinSource(simChip, simInputPin);
								subChipOutputPin.Colour = colSource.Colour;
							}
						}
					}
				}

				if (hasJoiningWires || isDisplayingJoinedSignals) UpdateJoinedWiresFromSim(simChip);
			}
			catch (Exception e)
			{
				// Updating from sim thread so it's possible for some stuff to be out of sync if player is actively editing -- just ignore
				if (Application.isEditor)
				{
					Debug.Log("Ignoring exception when updating display from sim state: " + e.Message + "\nStack Trace: " + e.StackTrace);
				}
			}
		}

		// When pins are joined together, the wires between them should all display the signal they share
		void UpdateJoinedWiresFromSim(SimChip simChip)
		{
			bool anyJoined = false;

			foreach (WireInstance wire in Wires)
			{
				SimPin joinPin = simChip.GetSimPinFromAddress(wire.SourcePin.Address).GetJoinPin(simChip);

				if (joinPin != null)
				{
					anyJoined = true;
					wire.JoinedState = joinPin.State;
					if (joinPin.latestSourceID != -1) wire.JoinedColour = TryFindPinFromSimPinSource(simChip, joinPin).Colour;
				}

				wire.HasJoinedSignal = joinPin != null;
			}

			// Keep updating until all wires are back to displaying the signal of their source pin
			isDisplayingJoinedSignals = anyJoined;
		}

		PinInstance TryFindPinFromSimPinSource(SimChip simChip, SimPin simPin)
		{
			PinAddress srcAddress;
			// Is dev pin, so here the SimPin's ID refers to the devpin
			if (simPin.latestSourceParentChipID == simChip.ID) srcAddress = new PinAddress(simPin.latestSourceID, 0);
			else srcAddress = new PinAddress(simPin.latestSourceParentChipID, simPin.latestSourceID); // subchip pin

			if (TryFindPin(srcAddress, out PinInstance colSource)) return colSource;
			throw new Exception($"Failed to find colour source: pinID: {srcAddress.PinID}  pinOwnerID: {srcAddress.PinOwnerID}");
		}

		public bool TryFindPin(PinAddress address, out PinInstance pinInstance) => TryFindPin(Elements, address, out pinInstance);

		public static bool TryFindPin(List<IMoveable> elements, PinAddress address, out PinInstance pinInstance)
		{
			foreach (IMoveable element in elements)
			{
				if (element.ID == address.PinOwnerID)
				{
					if (element is SubChipInstance subchip)
					{
						foreach (PinInstance pin in subchip.AllPins)
						{
							if (PinAddress.Equals(pin.Address, address))
							{
								pinInstance = pin;
								return true;
							}
						}
					}
					else if (element is DevPinInstance devPin)
					{
						if (PinAddress.Equals(devPin.Pin.Address, address))
						{
							pinInstance = devPin.Pin;
							return true;
						}
					}

					break;
				}
			}

			pinInstance = null;
			return false;
		}

		public void NotifyConnectedWiresPointsInserted(WireInstance wire, int insertIndex, float insertPointT, int numPoints)
		{
			foreach (WireInstance other in Wires)
			{
				other.NotifyParentWirePointsInserted(wire, insertIndex, insertPointT, numPoints);
			}
		}

		public IEnumerable<SubChipInstance> GetSubchips() => Elements.OfType<SubChipInstance>();

		public IEnumerable<DevPinInstance> GetOutputPins()
		{
			return Elements.OfType<DevPinInstance>().Where(p => !p.IsInputPin);
		}

		void RegenerateParentChipNamesHash()
		{
			AllParentChipNames.Clear();
			GetAllParentChipNames(LastSavedDescription.Name, Project.ActiveProject.chipLibrary, AllParentChipNames);
		}

		// Recursively get the names of all the chips which contain this chip (either directly, or inside of some other subchip)
		// (and add to the hashset)
		void GetAllParentChipNames(string name, ChipLibrary library, HashSet<string> hashset)
		{
			RecursivelyAddParents(name);

			void RecursivelyAddParents(string name)
			{
				ChipDescription[] directParents = library.GetDirectParentChips(name);
				foreach (ChipDescription parent in directParents)
				{
					if (hashset.Add(parent.Name))
					{
						RecursivelyAddParents(parent.Name);
					}
				}
			}
		}
	}
}