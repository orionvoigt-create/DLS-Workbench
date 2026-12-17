using System;
using System.Collections.Generic;
using System.Linq;
using DLS.Description;
using DLS.SaveSystem;
using DLS.Simulation;
using UnityEngine;

namespace DLS.Game
{
	public class UndoController
	{
		readonly List<UndoAction> undoHistory = new();
		int undoIndex = -1;
		readonly DevChipInstance devChip;

		// State of the chip when it was last checked for changes
		ChipPropertySnapshot knownProperties;
		long knownContentHash;
		UndoAction actionSinceLastCheck;

		public UndoController(DevChipInstance devChip)
		{
			this.devChip = devChip;
		}

		// Test if names, colours, wire shapes, etc. have been changed since last time, and if so, make that undoable.
		// This should be called whenever the player isn't in the middle of doing something.
		public void RecordPropertyChanges()
		{
			long contentHash = ChipContentHash.Calculate(devChip);
			if (contentHash == knownContentHash && knownProperties != null && actionSinceLastCheck == null) return;

			ChipPropertySnapshot properties = new(devChip);

			if (knownProperties != null)
			{
				// Changes that were made along with an action (such as a pin taking its name from what it has been connected to) become part of that action.
				ChipPropertySnapshot.ChangeList changes = ChipPropertySnapshot.Compare(knownProperties, properties, actionSinceLastCheck == null);
				if (changes != null && actionSinceLastCheck != null) actionSinceLastCheck.propertyChanges = changes;
				else if (changes != null) AddToHistory(new UndoAction { propertyChanges = changes });
			}

			knownProperties = properties;
			knownContentHash = contentHash;
			actionSinceLastCheck = null;
		}

		void IgnorePropertyChanges()
		{
			knownProperties = null;
			actionSinceLastCheck = null;
			RecordPropertyChanges();
		}

		// The parts of this chip have been updated (since the chips that they were made from have changed).
		// This isn't something that can be undone, but earlier actions still can (unless they refer to something that no longer exists).
		public void NotifyChangedFromOutside(Action change, bool canStillUndo)
		{
			RecordPropertyChanges();
			change();
			if (!canStillUndo) Clear();
			IgnorePropertyChanges();
		}

		public void Clear()
		{
			undoHistory.Clear();
			undoIndex = -1;
		}

		public void TryUndo()
		{
			Project.ActiveProject.controller.CancelEverything();
			RecordPropertyChanges();
			if (undoIndex == -1) return;

			UndoAction action = undoHistory[undoIndex];
			undoIndex--;

			UndoRedo(action, true);
		}

		public void TryRedo()
		{
			Project.ActiveProject.controller.CancelEverything();
			RecordPropertyChanges();
			if (undoIndex == undoHistory.Count - 1) return;

			UndoAction action = undoHistory[undoIndex + 1];
			undoIndex++;

			UndoRedo(action, false);
		}

		// Make any kind of change to the chip, and record it as a single step
		public void RecordChange(Action change) => RecordChange(change, null);

		// Change the chip to the given state. Parts that have moved into another chip (or out of it) can keep what's stored in them.
		public void ChangeState(ChipState state, PartLink[] links) => RecordChange(() => devChip.ApplyState(state, links), links);

		void RecordChange(Action change, PartLink[] links)
		{
			RecordPropertyChanges();
			ChipState before = new(devChip);
			long contentHashBefore = ChipContentHash.Calculate(devChip);

			change();

			if (ChipContentHash.Calculate(devChip) != contentHashBefore) AddToHistory(new ChipStateAction { before = before, after = new ChipState(devChip), links = links });
			IgnorePropertyChanges();
		}

		public void RecordAddWire(WireInstance wire) => RecordAddOrDeleteWire(wire, false);

		public void RecordDeleteWire(WireInstance wire) => RecordAddOrDeleteWire(wire, true);

		void RecordAddOrDeleteWire(WireInstance wire, bool delete)
		{
			DescriptionCreator.UpdateWireIndicesForDescriptionCreation(devChip);
			int wireIndex = wire.descriptionCreator_wireIndex;
			WireDescription wireDesc = DescriptionCreator.CreateWireDescription(wire);

			FullWireState stateBeforeDelete = null;
			if (delete) stateBeforeDelete = CreateFullWireState(devChip, devChip.GetWiresDeletedWith(wire));

			WireExistenceAction action = new()
			{
				wireDescription = wireDesc,
				wireIndex = wireIndex,
				fullWireStateBeforeDelete = stateBeforeDelete,
				isDeleteAction = delete
			};

			RecordUndoAction(action);
		}


		public void RecordMoveElements(List<IMoveable> movedElements, Dictionary<int, (WireInstance.ShapeState before, WireInstance.ShapeState after)> wireChanges)
		{
			int count = movedElements.Count;
			MoveUndoAction moveUndoAction = new()
			{
				subChipIDs = new int[count],
				originalPositions = new Vector2[count],
				newPositions = new Vector2[count],
				wireChanges = wireChanges
			};

			// Selected elements
			for (int i = 0; i < count; i++)
			{
				IMoveable element = movedElements[i];
				moveUndoAction.subChipIDs[i] = element.ID;
				moveUndoAction.originalPositions[i] = element.MoveStartPosition;
				moveUndoAction.newPositions[i] = element.Position;
			}


			// (wires have already been changed at this point, so don't look for any other changes to them)
			AddToHistory(moveUndoAction);
			IgnorePropertyChanges();
		}

		public void RecordDeleteElements(List<IMoveable> deletedElements)
		{
			bool hasConnectedWires = true; // Todo: test if true so don't backup wire state unnecessarily
			RecordAddOrDeleteElements(deletedElements, true, hasConnectedWires);
		}

		public void RecordAddElements(List<IMoveable> addedElements, bool hasWires)
		{
			RecordAddOrDeleteElements(addedElements, false, hasWires);
		}

		void RecordAddOrDeleteElements(List<IMoveable> elements, bool delete, bool hasWires)
		{
			List<SubChipInstance> subchips = elements.OfType<SubChipInstance>().ToList();
			DevPinInstance[] devPins = elements.OfType<DevPinInstance>().ToArray();
			NoteInstance[] notes = elements.OfType<NoteInstance>().ToArray();

			// When deleting elements, store full state of ALL wires, not just those affected by the deletion.
			// This is because other wires may be connected to the deleted wires (in which case their points are modified),
			// and we want their original state to be restored as well. It's a bit of a pain to specially handle those, so just do a full state backup.
			// Note: also store wire state when duplicating elements, as any connected wires are duplicated and placed along with them.
			FullWireState wireState = null;
			if (hasWires)
			{
				HashSet<WireInstance> wiresThatWillBeDeletedAutomatically = new();
				foreach (IMoveable element in elements)
				{
					devChip.GetWiresAttachedToElement(element.ID, wiresThatWillBeDeletedAutomatically);
				}

				wireState = CreateFullWireState(devChip, wiresThatWillBeDeletedAutomatically);
			}

			ElementExistenceAction deleteAction = new()
			{
				chipNames = subchips.Select(s => s.Description.Name).ToArray(),
				subchipDescriptions = subchips.Select(DescriptionCreator.CreateSubChipDescription).ToArray(),
				pinDescriptions = devPins.Select(DescriptionCreator.CreatePinDescription).ToArray(),
				pinInInputFlags = devPins.Select(p => p.IsInputPin).ToArray(),
				noteDescriptions = notes.Select(n => n.CreateDescription()).ToArray(),
				wireStateBeforeDelete = wireState,
				elementOrderBeforeDelete = delete ? devChip.GetElementOrder() : null,
				isDeleteAction = delete
			};

			RecordUndoAction(deleteAction);
		}

		// Replace subchip with a different chip, and connect its wires to the pins of the new one (returns the ID of the new subchip)
		public int ReplaceSubChip(SubChipInstance subChip, ChipDescription newChip)
		{
			Dictionary<int, int> newPinIDs = ChipReplaceHelper.MatchPins(subChip.Description, newChip);
			SubChipDescription newSubChip = ChipReplaceHelper.CreateReplacement(subChip, newChip, newPinIDs, devChip);

			HashSet<WireInstance> attachedWires = new();
			devChip.GetWiresAttachedToElement(subChip.ID, attachedWires);
			FullWireState oldWires = CreateFullWireState(devChip, attachedWires);

			ReplaceSubChipAction action = new()
			{
				oldSubChip = DescriptionCreator.CreateSubChipDescription(subChip),
				newSubChip = newSubChip,
				oldElementOrder = devChip.GetElementOrder(),
				oldWires = oldWires,
				newWires = new FullWireState
				{
					wireDescriptions = oldWires.wireDescriptions.Select(w => ChipReplaceHelper.MoveToReplacement(w, subChip.ID, newSubChip.ID, newPinIDs)).ToArray(),
					createFlags = oldWires.createFlags
				}
			};

			RecordUndoAction(action);
			UndoRedo(action, false);
			return newSubChip.ID;
		}

		static FullWireState CreateFullWireState(DevChipInstance devChip, HashSet<WireInstance> wiresThatWillBeDeleted)
		{
			DescriptionCreator.UpdateWireIndicesForDescriptionCreation(devChip);
			WireDescription[] wireDescriptions = new WireDescription[devChip.Wires.Count];
			bool[] willDeleteWireFlags = new bool[devChip.Wires.Count];

			for (int i = 0; i < wireDescriptions.Length; i++)
			{
				wireDescriptions[i] = DescriptionCreator.CreateWireDescription(devChip.Wires[i]);
				willDeleteWireFlags[i] = wiresThatWillBeDeleted.Contains(devChip.Wires[i]);
				//Debug.Log($"Full wire state: {i}  Will delete: {willDeleteWireFlags[i]}");
			}

			FullWireState wireStateBeforeDelete = new()
			{
				wireDescriptions = wireDescriptions,
				createFlags = willDeleteWireFlags,
			};

			return wireStateBeforeDelete;
		}

		void RecordUndoAction(UndoAction action)
		{
			RecordPropertyChanges();
			AddToHistory(action);
			actionSinceLastCheck = action;
		}

		void AddToHistory(UndoAction action)
		{
			if (undoIndex != undoHistory.Count)
			{
				undoHistory.RemoveRange(undoIndex + 1, undoHistory.Count - (undoIndex + 1));
			}

			undoHistory.Add(action);
			undoIndex = undoHistory.Count - 1;
		}

		void UndoRedo(UndoAction action, bool undo)
		{
			Project.ActiveProject.controller.CancelEverything();

			try
			{
				bool hasOnlyPropertyChanges = action.GetType() == typeof(UndoAction);
				if (undo) action.propertyChanges?.Apply(devChip, true, hasOnlyPropertyChanges);

				if (action is MoveUndoAction move)
				{
					move.Trigger(undo, devChip);
				}
				else if (action is ElementExistenceAction elementExistence)
				{
					elementExistence.Trigger(undo, devChip);
				}
				else if (action is WireExistenceAction wireExistence)
				{
					wireExistence.Trigger(undo, devChip);
				}
				else if (action is ReplaceSubChipAction replaceSubChip)
				{
					replaceSubChip.Trigger(undo, devChip);
				}
				else if (action is ChipStateAction chipState)
				{
					chipState.Trigger(undo, devChip);
				}

				if (!undo) action.propertyChanges?.Apply(devChip, false, hasOnlyPropertyChanges);
			}
			catch (Exception e)
			{
				if (Application.isEditor) Debug.Log($"Undo/redo action failed. Reason: {e.Message} Stack trace: {e.StackTrace}");
			}

			IgnorePropertyChanges();
		}


		class MoveUndoAction : UndoAction
		{
			public int[] subChipIDs;
			public Vector2[] originalPositions;
			public Vector2[] newPositions;
			public Dictionary<int, (WireInstance.ShapeState before, WireInstance.ShapeState after)> wireChanges;


			public void Trigger(bool undo, DevChipInstance devChip)
			{
				Dictionary<int, IMoveable> elementLookupByID = devChip.Elements.ToDictionary(element => element.ID, element => element);
				for (int i = 0; i < subChipIDs.Length; i++)
				{
					IMoveable element = elementLookupByID[subChipIDs[i]];
					element.Position = undo ? originalPositions[i] : newPositions[i];
					Project.ActiveProject.controller.Select(element, true);
				}

				foreach ((int wireIndex, (WireInstance.ShapeState before, WireInstance.ShapeState after)) in wireChanges)
				{
					devChip.Wires[wireIndex].ApplyShapeState(undo ? before : after);
				}
			}
		}

		class WireExistenceAction : UndoAction
		{
			public WireDescription wireDescription;
			public int wireIndex;
			public bool isDeleteAction;
			public FullWireState fullWireStateBeforeDelete;


			public void Trigger(bool undo, DevChipInstance devChip)
			{
				if (!isDeleteAction) undo = !undo;
				bool addWire = undo;

				if (addWire)
				{
					if (fullWireStateBeforeDelete != null)
					{
						fullWireStateBeforeDelete.Restore(devChip);
					}
					else
					{
						(WireInstance loadedWire, bool failed) = DevChipInstance.TryLoadWireFromDescription(wireDescription, wireIndex, devChip, devChip.Wires);
						if (failed) throw new Exception("Failed to load wire in undo/redo action");
						else devChip.AddWire(loadedWire, false, wireIndex);
					}
				}
				else
				{
					devChip.DeleteWire(devChip.Wires[wireIndex]);
				}
			}
		}

		class FullWireState
		{
			public WireDescription[] wireDescriptions;
			public bool[] createFlags;

			public void Restore(DevChipInstance devChip)
			{
				for (int i = 0; i < wireDescriptions.Length; i++)
				{
					//Debug.Log($"Restoring wire {i} | Create new = {createFlags[i]}");
					(WireInstance loadedWire, bool failed) res = DevChipInstance.TryLoadWireFromDescription(wireDescriptions[i], i, devChip, devChip.Wires);
					if (res.failed) throw new Exception("Failed to load wire in undo/redo action");

					if (createFlags[i]) devChip.AddWire(res.loadedWire, false, i);
					else devChip.Wires[i] = res.loadedWire;
				}
			}
		}

		class ElementExistenceAction : UndoAction
		{
			public string[] chipNames;
			public SubChipDescription[] subchipDescriptions;

			public PinDescription[] pinDescriptions;
			public bool[] pinInInputFlags;
			public NoteDescription[] noteDescriptions;
			public FullWireState wireStateBeforeDelete;
			public int[] elementOrderBeforeDelete;

			public bool isDeleteAction;

			public void Trigger(bool undo, DevChipInstance devChip)
			{
				if (!isDeleteAction) undo = !undo;
				bool addElement = undo;


				// ---- Handle subchips ----
				for (int i = 0; i < chipNames.Length; i++)
				{
					ChipDescription description = Project.ActiveProject.chipLibrary.GetChipDescription(chipNames[i]);

					if (addElement)
					{
						SubChipInstance subchip = new(description, subchipDescriptions[i]);
						devChip.AddNewSubChip(subchip, false);
						Project.ActiveProject.controller.Select(subchip, true);
					}
					else if (!devChip.TryDeleteSubChipByID(subchipDescriptions[i].ID))
					{
						// (bus pairs deleted automatically, so the other part is expected to fail)
						if (!ChipTypeHelper.IsBusType(description.ChipType)) throw new Exception("Failed to delete subchip");
					}
				}

				// ---- Handle dev pins ----
				for (int i = 0; i < pinDescriptions.Length; i++)
				{
					PinDescription pinDescription = pinDescriptions[i];

					if (addElement)
					{
						DevPinInstance devPin = new(pinDescription, pinInInputFlags[i]);
						devChip.AddNewDevPin(devPin, false);
						Project.ActiveProject.controller.Select(devPin, true);
					}
					else
					{
						if (!devChip.TryDeleteDevPinByID(pinDescription.ID)) throw new Exception("Failed to delete dev pin");
					}
				}

				// ---- Handle notes ----
				foreach (NoteDescription noteDescription in noteDescriptions)
				{
					if (addElement)
					{
						NoteInstance note = new(noteDescription);
						devChip.AddNote(note);
						Project.ActiveProject.controller.Select(note, true);
					}
					else devChip.DeleteElement(devChip.GetNotes().First(n => n.ID == noteDescription.ID));
				}

				if (addElement && elementOrderBeforeDelete != null) devChip.SetElementOrder(elementOrderBeforeDelete);

				if (addElement && wireStateBeforeDelete != null)
				{
					wireStateBeforeDelete.Restore(devChip);
				}
			}
		}

		class ReplaceSubChipAction : UndoAction
		{
			public SubChipDescription oldSubChip;
			public SubChipDescription newSubChip;
			public int[] oldElementOrder;
			public FullWireState oldWires;
			public FullWireState newWires;

			public void Trigger(bool undo, DevChipInstance devChip)
			{
				SubChipDescription remove = undo ? newSubChip : oldSubChip;
				SubChipDescription add = undo ? oldSubChip : newSubChip;

				if (!devChip.TryDeleteSubChipByID(remove.ID)) throw new Exception("Failed to delete subchip"); // (attached wires are deleted as well)

				SubChipInstance subChip = new(Project.ActiveProject.chipLibrary.GetChipDescription(add.Name), add);
				devChip.AddNewSubChip(subChip, false);
				Project.ActiveProject.controller.Select(subChip, true);
				if (undo) devChip.SetElementOrder(oldElementOrder);

				(undo ? oldWires : newWires).Restore(devChip);
			}
		}

		class ChipStateAction : UndoAction
		{
			public ChipState before;
			public ChipState after;
			public PartLink[] links; // (may be null)

			public void Trigger(bool undo, DevChipInstance devChip)
			{
				foreach (IMoveable element in devChip.ApplyState(undo ? before : after, links)) Project.ActiveProject.controller.Select(element, true);
			}
		}

		class UndoAction
		{
			public ChipPropertySnapshot.ChangeList propertyChanges; // (may be null)
		}
	}
}