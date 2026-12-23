using System;
using System.Collections.Generic;
using System.Linq;
using DLS.Description;
using DLS.Graphics;
using DLS.Simulation;
using DLS.SaveSystem;
using Seb.Helpers;
using Seb.Types;
using UnityEngine;

namespace DLS.Game
{
	public class ChipInteractionController
	{
		public readonly Project project;

		// ---- Selection and placement state ----
		public readonly List<IMoveable> SelectedElements = new();
		public List<WireInstance> DuplicatedWires = new();
		public WireInstance WireToPlace;

		// Pins that can all be connected in one go (by dragging from any of them to another pin)
		public List<PinInstance> SelectedPins { get; private set; } = new();
		PinInstance pinSelectionStart;
		bool isSelectingPins;
		// Note (or area) that's being resized, and which of its edges are being moved
		NoteInstance noteToResize;
		Vector2Int resizedEdges;
		NoteDescription noteBeforeResizing;
		Vector2 resizeMouseStartPos;

		// Parts that are inside of an area are moved along with it
		readonly List<IMoveable> partsMovedWithArea = new();

		NoteInstance lastClickedNote;
		float lastNoteClickTime;
		Vector2 lastNoteClickPos;

		PinInstance grabbedPin; // which one of the selected pins is currently being connected to something?
		static ChipDescription clipboard; // what has been copied (this is kept when opening another project)
		bool isPlacingNewElements;
		float itemPlacementCurrVerticalSpacing;
		bool newElementsAreDuplicatedElements;
		Vector2 moveElementMouseStartPos;
		IMoveable[] Obstacles; // Obstacles are the non-selected items when a group of elements is being moved
		WireFollower movingWires; // takes care of the wires while things are being moved
		Orientation placementOrientation; // how much have the parts been turned since starting to place them?
		PartTurner turner;
		public Vector2 SelectionBoxStartPos;
		StraightLineMoveState straightLineMoveState;
		bool hasExittedMultiModeSincePlacementStart;

		// ---- Wire edit state ----
		public WireInstance wireToEdit;
		public int wireEditPointIndex = -1;
		public bool wireEditCanInsertPoint;
		Vector2 wireEditPointOld;
		public int wireEditPointSelectedIndex;
		public bool isMovingWireEditPoint;

		public DevChipInstance ActiveDevChip => project.ViewedChip;
		DevPinInstance pressedButton;
		bool isPressedButtonHeld;
		int pressedButtonStartFrame;

		public bool IsMovingSelection { get; private set; }
		public bool IsCreatingSelectionBox { get; private set; }
		public Vector2 SelectionBoxCentre => (SelectionBoxStartPos + InputHelper.MousePosWorld) / 2;
		public Vector2 SelectionBoxSize => Maths.Abs(SelectionBoxStartPos - InputHelper.MousePosWorld);

		public bool HasControl => !UIDrawer.InInputBlockingMenu() && project.CanEditViewedChip;
		bool CanSwitchInputs => !UIDrawer.InInputBlockingMenu() && (project.CanEditViewedChip || project.IsViewingPage); // (an opened chip in VIEW can't be changed, but its inputs can be switched)

		// Cannot interact with elements when other elements are being moved, in a menu, or drawing a selection box
		bool CanInteract => !IsMovingSelection && !UIDrawer.InInputBlockingMenu() && !IsCreatingSelectionBox && !InteractionState.MouseIsOverUI;
		public bool IsCreatingWire => WireToPlace != null;
		public bool IsPlacingElements => isPlacingNewElements;
		public bool IsCreatingMultipleWires => IsCreatingWire && grabbedPin != null;

		// When placing multiple elements at a time, scrolling adjusts the vertical spacing between them instead of zooming (unless ctrl is held).
		// This is disabled if elements were duplicated, since then we want to preserve relative positions.
		public bool ScrollAdjustsSpacing => HasControl && isPlacingNewElements && !newElementsAreDuplicatedElements && !InputHelper.CtrlIsHeld && (InputHelper.ShiftIsHeld || IsPlacingMultipleElements()) && !PartsPanel.IsMouseOver;
		public bool IsPlacingElementOrCreatingWire => isPlacingNewElements || IsCreatingWire;
		public bool IsPlacingOrMovingElementOrCreatingWire => isPlacingNewElements || IsMovingSelection || IsCreatingWire || isMovingWireEditPoint || IsResizingNote;
		public bool IsResizingNote => noteToResize != null;
		public bool IsMovingElementOrWire => IsMovingSelection || isMovingWireEditPoint;
		public bool CanInteractWithPin => CanInteract;
		public bool CanInteractWithPinHandle => CanInteract && !IsCreatingWire && Project.ActiveProject.CanEditViewedChip;
		public bool CanInteractWithPinStateDisplay => CanInteract && !IsCreatingWire && !project.IsLookingInside && (project.CanEditViewedChip || project.IsViewingPage); // (looking inside, the inputs come from the outer chip; an opened chip in VIEW can't be changed, but its inputs can be switched)

		// While looking inside of a chip (without editing it), its inputs can be held at a value of the player's own
		// Looking inside of a chip only looks (since 1.14.0): its inputs come from the outer chip. To switch them, OPEN the chip instead.
		public bool CanHoldInputs => false;

		// Click on an input while viewing: hold it on, then off, then give it back to the outer chip. With several bits, a click toggles one of them.
		public void CycleHeldInput(DevPinInstance devPin, int bitIndex)
		{
			if (!CanHoldInputs) return;
			SimChip chip = project.ViewedChip.SimChip;
			bool isHeld = Simulator.GetHeldInputs(chip).TryGetValue(devPin.ID, out ulong state);

			if (devPin.BitCount == PinBitCount.Bit1)
			{
				if (!isHeld) Simulator.SetHeldInput(chip, devPin.ID, PinState.LogicHigh);
				else if (PinState.FirstBitHigh(state)) Simulator.SetHeldInput(chip, devPin.ID, PinState.LogicLow);
				else Simulator.SetHeldInput(chip, devPin.ID, null);
				return;
			}

			// (starts with what's there now, with anything that isn't 0 or 1 counting as 0)
			if (!isHeld) state = PinState.GetBitStates(devPin.Pin.State) & ~PinState.GetTristateFlags(devPin.Pin.State) & PinState.GetBitMask((int)devPin.BitCount);
			state ^= 1ul << bitIndex;
			Simulator.SetHeldInput(chip, devPin.ID, state);
		}

		public bool IsHeld(DevPinInstance devPin) => project.IsLookingInside && Simulator.GetHeldInputs(project.ViewedChip.SimChip).ContainsKey(devPin.ID);


		public ChipInteractionController(Project project)
		{
			this.project = project;
		}

		public void Update()
		{
			HandleKeyboardInput();
			HandleMouseInput();
		}

		// Don't allow interaction with wire that's currently being placed (this would allow it to try to connect to itself for example...)
		public bool CanInteractWithWire(WireInstance wire) => CanInteract && wire != WireToPlace;

		public bool CanCompleteWireConnection(WireInstance wireToConnectTo, out PinInstance endPin)
		{
			// If we're joining this wire to an existing wire, choose the appropriate source/target pin from that wire to connect to
			WireInstance wireToConnectFrom = WireToPlace.FirstConnectionInfo.connectedWire;
			endPin = wireToConnectFrom != null ? wireToConnectTo.GetPinForConnectionFrom(wireToConnectFrom) : wireToConnectTo.GetPinForConnectionFrom(WireToPlace.FirstPin);
			return CanCompleteWireConnection(endPin, wireToConnectTo);
		}

		public bool CanCompleteWireConnection(PinInstance endPin, WireInstance wireToConnectTo = null)
		{
			if (!IsCreatingWire) return false;

			WireInstance wireToConnectFrom = WireToPlace.FirstConnectionInfo.connectedWire;
			bool isWireToWire = wireToConnectFrom != null && wireToConnectTo != null;

			PinInstance startPin = WireToPlace.FirstPin;
			if (isWireToWire) startPin = wireToConnectFrom.GetPinForConnectionFrom(wireToConnectTo);
			else if (wireToConnectFrom != null) startPin = wireToConnectFrom.GetPinForConnectionFrom(endPin);

			if (endPin.bitCount != startPin.bitCount && !IsUnset(startPin) && !IsUnset(endPin)) return false;

			// Any two pins can be connected, as long as they aren't connected already by the wire that we're connecting to (or are just the same pin)
			if (startPin == endPin) return false;
			if (isWireToWire) return true;
			WireInstance wireConnection = wireToConnectTo ?? wireToConnectFrom;
			if (wireConnection != null && wireConnection.IsJoiningWire)
			{
				PinInstance pinConnection = wireToConnectTo != null ? startPin : endPin;
				if (pinConnection == wireConnection.SourcePin || pinConnection == wireConnection.TargetPin) return false;
			}

			return true;
		}

		static bool IsUnset(PinInstance pin) => pin.parent is DevPinInstance { IsUnset: true };

		public static bool IsSelected(IMoveable element) => element.IsSelected;
		
		public void Delete(IMoveable element)
		{
			DeleteElements(new List<IMoveable>(new[] { element }));
		}

		public void ReplaceSubChip(SubChipInstance subChip, ChipDescription newChip)
		{
			if (HasControl) ActiveDevChip.UndoController.ReplaceSubChip(subChip, newChip);
		}

		void DeleteElements(List<IMoveable> elements, bool clearSelection = true)
		{
			if (!HasControl) return;
			List<IMoveable> elementsToDelete = elements.Concat(GetNonIncludedLinkedBusElements(elements)).ToList();
			ActiveDevChip.UndoController.RecordDeleteElements(elementsToDelete);

			foreach (IMoveable element in elementsToDelete)
			{
				ActiveDevChip.DeleteElement(element);
			}

			if (clearSelection) SelectedElements.Clear();
			ClearSelectedPins();
			NotifyIfSavedChipWasEmptied();
		}

		// Emptying a chip that has been saved doesn't start a new one, which isn't obvious (the library still treats it as the chip being edited)
		static readonly HashSet<string> chipsToldAboutEmptying = new(StringComparer.OrdinalIgnoreCase);

		void NotifyIfSavedChipWasEmptied()
		{
			DevChipInstance chip = ActiveDevChip;
			if (chip.Elements.Count > 0 || chip.LastSavedDescription == null || string.IsNullOrEmpty(chip.ChipName)) return;
			if (!chipsToldAboutEmptying.Add(chip.ChipName)) return;

			Toast.Show($"Still editing {chip.ChipName}. {TabBar.NewChipButtonText} starts an empty one.");
		}

		public void DeleteSelectedElements() => DeleteElements(SelectedElements);

		void DeleteSelected()
		{
			// Delete selected subchips/pins
			if (SelectedElements.Count > 0)
			{
				DeleteElements(SelectedElements);
			}
			// Delete wire under mouse
			else if (InteractionState.ElementUnderMouse is WireInstance wire && wire != wireToEdit)
			{
				DeleteWire(wire);
			}
			// Delete wire point under mouse (in wire edit mode)
			else if (wireToEdit != null && wireEditPointIndex != -1)
			{
				bool isWireToWireConnectionPoint = wireEditPointIndex == 0 || wireEditPointIndex == wireToEdit.WirePointCount - 1;
				// Can't delete the point connecting a wire to another wire
				if (!isWireToWireConnectionPoint)
				{
					foreach (WireInstance other in ActiveDevChip.Wires)
					{
						other.NotifyParentWirePointWillBeDeleted(wireToEdit, wireEditPointIndex);
					}

					wireToEdit.DeleteWirePoint(wireEditPointIndex);
					wireEditPointIndex = -1;
					isMovingWireEditPoint = false;
				}
			}
		}

		public void DeleteWire(WireInstance wire)
		{
			if (HasControl)
			{
				ActiveDevChip.UndoController.RecordDeleteWire(wire);
				ActiveDevChip.DeleteWire(wire);
			}
		}

		public void ToggleDevPinState(DevPinInstance devPin, int bitIndex)
		{
			if (!CanSwitchInputs) return;

			if (devPin.IsButton) PressButton(devPin);
			else devPin.ToggleState(bitIndex);
		}

		void PressButton(DevPinInstance devPin)
		{
			PinState.Set(ref devPin.Pin.PlayerInputState, PinState.LogicHigh);
			pressedButton = devPin;
			isPressedButtonHeld = true;
			pressedButtonStartFrame = Simulator.simulationFrame;
		}

		// Push buttons stay on for as long as the mouse is held down on them
		public void UpdatePressedButton()
		{
			if (pressedButton == null) return;
			if (!InputHelper.IsMouseHeld(MouseButton.Left)) isPressedButtonHeld = false;
			if (isPressedButtonHeld) return;

			// Even if it was only clicked very briefly, make sure that this doesn't go unnoticed by the simulation
			const int minSteps = 50;
			int elapsedSteps = Simulator.simulationFrame - pressedButtonStartFrame;
			if (elapsedSteps >= 0 && elapsedSteps < (project.simPaused ? 1 : minSteps)) return;

			if (pressedButton.IsButton) PinState.Set(ref pressedButton.Pin.PlayerInputState, PinState.LogicLow);
			pressedButton = null;
		}

		public void ToggleDevPinDirection(DevPinInstance devPin)
		{
			if (CanSwitchInputs) devPin.ToggleDirection();
		}

		void HandleKeyboardInput()
		{
			// Parts can be copied even while just viewing a chip
			if (!UIDrawer.InInputBlockingMenu() && !IsPlacingOrMovingElementOrCreatingWire)
			{
				if (KeyboardShortcuts.SelectAllShortcutTriggered) SelectAll();
				if (KeyboardShortcuts.CopyShortcutTriggered) CopySelection();
				if (KeyboardShortcuts.FindInChipShortcutTriggered) FindPopup.Open();
			}

			// Ignore all other shortcuts if don't have control
			if (!HasControl) return;

			if (KeyboardShortcuts.UndoShortcutTriggered) ActiveDevChip.UndoController.TryUndo();
			else if (KeyboardShortcuts.RedoShortcutTriggered) ActiveDevChip.UndoController.TryRedo();


			if (!KeyboardShortcuts.StraightLineModeHeld) straightLineMoveState = StraightLineMoveState.None;

			if (KeyboardShortcuts.SearchShortcutTriggered)
			{
				UIDrawer.SetActiveMenu(UIDrawer.MenuType.Search);
			}


			if (KeyboardShortcuts.DuplicateShortcutTriggered)
			{
				if (SelectedElements.Count > 0 && !IsPlacingOrMovingElementOrCreatingWire)
				{
					DuplicateSelectedElements();
				}
			}

			if (!IsPlacingOrMovingElementOrCreatingWire)
			{
				if (KeyboardShortcuts.CutShortcutTriggered) CutSelection();
				if (KeyboardShortcuts.PasteShortcutTriggered) Paste();
			}

			if (KeyboardShortcuts.DeleteShortcutTriggered)
			{
				if (IsCreatingWire)
				{
					if (!WireToPlace.RemoveLastPoint())
					{
						CancelEverything();
					}
				}
				else
				{
					if (isPlacingNewElements) CancelPlacingItems();
					else DeleteSelected();
				}
			}

			if (KeyboardShortcuts.RotateShortcutTriggered) TurnWithKey(false, Command.Rotate);
			if (KeyboardShortcuts.MirrorShortcutTriggered) TurnWithKey(true, Command.Mirror);

			if (KeyboardShortcuts.ConfirmShortcutTriggered)
			{
				ExitWireEditMode();
			}

			if (KeyboardShortcuts.CancelShortcutTriggered)
			{
				CancelEverything();
			}
		}

		void HandleMouseInput()
		{
			if (HasControl) UpdatePositionsToMouse();

			// --- Mouse button input ---
			if (InputHelper.IsMouseDownThisFrame(MouseButton.Left)) HandleLeftMouseDown();
			if (InputHelper.IsMouseUpThisFrame(MouseButton.Left)) HandleLeftMouseUp();
			if (InputHelper.IsMouseDownThisFrame(MouseButton.Right)) HandleRightMouseDown();

			if (ScrollAdjustsSpacing)
			{
				const float scrollSensitivity = DrawSettings.GridSize * 0.5f;
				const float maxScrollPerFrame = 1; // quick swipes on a touchpad can give very large values
				float scrollDelta = Mathf.Clamp(InputHelper.MouseScrollDelta.y, -maxScrollPerFrame, maxScrollPerFrame);
				itemPlacementCurrVerticalSpacing = Mathf.Max(0, itemPlacementCurrVerticalSpacing + scrollDelta * scrollSensitivity);
			}
		}

		bool IsPlacingMultipleElements()
		{
			int count = 0;
			foreach (IMoveable element in SelectedElements)
			{
				// The two ends of a bus are placed together, so only count one of them
				bool isBusTerminus = element is SubChipInstance s && ChipTypeHelper.IsBusTerminusType(s.ChipType);
				if (!isBusTerminus) count++;
			}

			return count > 1;
		}

		List<IMoveable> GetNonIncludedLinkedBusElements(List<IMoveable> elements)
		{
			List<IMoveable> nonIncludedBusPairs = new();
			HashSet<int> elementIDs = elements.Select(e => e.ID).ToHashSet();

			foreach (IMoveable element in elements)
			{
				if (element is SubChipInstance subChip && subChip.IsBus)
				{
					if (!elementIDs.Contains(subChip.LinkedBusPairID))
					{
						ActiveDevChip.TryGetSubChipByID(subChip.LinkedBusPairID, out SubChipInstance pairedBus);
						nonIncludedBusPairs.Add(pairedBus);
					}
				}
			}

			return nonIncludedBusPairs;
		}

		// Start placing copies of the given parts (and of the wires between them), in the same arrangement as the originals
		void StartPlacingCopies(ChipDescription fragment, bool originIsClosestToMouse)
		{
			ChipFragment.Contents copies = ChipFragment.Instantiate(fragment, ActiveDevChip);
			ShowMessageAboutMissingParts(copies);
			if (copies.Elements.Count == 0) return;

			foreach (IMoveable element in copies.Elements)
			{
				StartPlacing(element, element.Position, true);
				element.StraightLineReferencePoint = element.Position;
			}

			DuplicatedWires = copies.Wires;
			movingWires = new WireFollower(DuplicatedWires);

			// Choose which of the elements should end up directly under the mouse
			Vector2 mousePos = InputHelper.MousePosWorld;
			Vector2 desiredOrigin = mousePos;

			if (!originIsClosestToMouse)
			{
				Bounds2D bounds = Bounds2D.CreateEmpty();
				foreach (IMoveable element in copies.Elements) bounds = Bounds2D.Grow(bounds, element.BoundingBox);
				desiredOrigin = bounds.Centre;
			}

			Vector2 origin = copies.Elements.Select(GetCentre).OrderBy(pos => (pos - desiredOrigin).sqrMagnitude).First();
			moveElementMouseStartPos -= mousePos - origin;

			static Vector2 GetCentre(IMoveable element) => element is DevPinInstance devPin ? devPin.HandlePosition : element.Position;
		}

		static void ShowMessageAboutMissingParts(ChipFragment.Contents copies)
		{
			if (copies.RecursiveChips.Count > 0) Toast.Show($"{Join(copies.RecursiveChips)} can't be put inside of itself");
			else if (copies.UnknownChips.Count > 0) Toast.Show($"{Join(copies.UnknownChips)} doesn't exist in this project");

			static string Join(IEnumerable<string> names) => string.Join(", ", names);
		}

		void DuplicateElements(List<IMoveable> elements)
		{
			if (elements.Count == 0) return;
			StartPlacingCopies(ChipFragment.Create(ActiveDevChip, elements.Concat(GetNonIncludedLinkedBusElements(elements))), true);
		}

		void DuplicateSelectedElements()
		{
			DuplicateElements(SelectedElements);
		}

		public void CopySelection()
		{
			if (SelectedElements.Count == 0) return;
			clipboard = ChipFragment.Create(ActiveDevChip, SelectedElements.Concat(GetNonIncludedLinkedBusElements(SelectedElements)));
		}

		public void CutSelection()
		{
			if (SelectedElements.Count == 0 || !HasControl) return;
			CopySelection();
			DeleteSelected();
		}

		public void Paste()
		{
			if (clipboard != null && HasControl) StartPlacingCopies(clipboard, false);
		}

		public void SelectAll()
		{
			ClearSelection();
			foreach (IMoveable element in ActiveDevChip.Elements) Select(element);
		}

		public void Select(IMoveable element, bool addToCurrentSelection = true)
		{
			ExitWireEditMode();

			if (element.IsSelected)
			{
				// If in add mode, and element already selected, then remove it from the selection
				if (addToCurrentSelection)
				{
					element.IsSelected = false;
					SelectedElements.Remove(element);
				}
			}
			else
			{
				if (!addToCurrentSelection)
				{
					ClearSelection();
				}

				SelectedElements.Add(element);
				element.IsSelected = true;
				element.IsValidMovePos = true;
			}
		}

		void HandleRightMouseDown()
		{
			// Cancel placement by right-clicking
			if (IsPlacingOrMovingElementOrCreatingWire)
			{
				CancelEverything();
				InputHelper.ConsumeMouseButtonDownEvent(MouseButton.Right);
			}

			IsCreatingSelectionBox = false;

			// Right-clicking on one of the selected parts opens a menu for all of them
			IMoveable element = InteractionState.ElementUnderMouse is PinInstance pin ? pin.parent : InteractionState.ElementUnderMouse as IMoveable;
			if (element == null || !element.IsSelected) ClearSelection();
		}

		void HandleLeftMouseDown()
		{
			SelectionBoxStartPos = InputHelper.MousePosWorld;
			straightLineMoveState = StraightLineMoveState.None;

			if (InteractionState.ElementUnderMouse == null) ExitWireEditMode();

			if (InteractionState.MouseIsOverUI) return;
			if (!IsPlacingElementOrCreatingWire && HandleMouseDownWhileSelectingPins()) return;

			// Confirm placement of new item
			if (IsPlacingElementOrCreatingWire)
			{
				// Place wire
				if (IsCreatingWire) //
				{
					if (TryFinishPlacingWire())
					{
						CancelPlacingItems();
					}
					else if (CanAddWirePoint())
					{
						WireToPlace.AddWirePoint(InputHelper.MousePosWorld);
					}
				}
				// Place subchip / devpin
				else
				{
					FinishPlacingNewElements();
				}
			}
			else
			{
				// Mouse down on pin: start placing wire
				if (InteractionState.ElementUnderMouse is PinInstance pin && HasControl)
				{
					WireInstance.ConnectionInfo connectionInfo = new() { pin = pin };
					StartPlacingWire(connectionInfo);
				}
				// Mouse down on wire
				else if (InteractionState.ElementUnderMouse is WireInstance wire && HasControl)
				{
					// Insert a point on the currently edited wire
					if (wire == wireToEdit)
					{
						if (wireEditCanInsertPoint)
						{
							(Vector2 point, int segmentIndex) = WireLayoutHelper.GetClosestPointOnWire(wireToEdit, InputHelper.MousePosWorld);
							wireToEdit.InsertPoint(point, segmentIndex);
							wireEditPointIndex = segmentIndex + 1;
						}
					}
					// Start placing a new wire from this point on the selected wire
					else
					{
						WireInstance.ConnectionInfo connectionInfo = CreateWireToWireConnectionInfo(wire, wire.SourcePin);
						StartPlacingWire(connectionInfo);
					}
				}
				// Mouse down on selectable element: select it and prepare to start moving current selection
				else if (InteractionState.ElementUnderMouse is NoteInstance note && TryEditOrResizeNote(note))
				{
				}
				else if (InteractionState.ElementUnderMouse is IMoveable element)
				{
					bool addToSelection = KeyboardShortcuts.MultiModeHeld;
					Select(element, addToSelection);
					StartMovingSelectedItems();
				}
				// Mouse down over nothing: clear selection
				else if (InteractionState.ElementUnderMouse == null && !IsPlacingElementOrCreatingWire)
				{
					if (!KeyboardShortcuts.MultiModeHeld) ClearSelection(); // don't clear if in 'multi-mode' (to allow box selecting multiple times)
					IsCreatingSelectionBox = true;
				}

				if (wireToEdit != null && wireEditPointIndex != -1)
				{
					isMovingWireEditPoint = true;
					wireEditPointSelectedIndex = wireEditPointIndex;
					wireEditPointOld = wireToEdit.GetWirePoint(wireEditPointIndex);
				}
			}
		}

		// Returns true if the mouse press has been used for selecting (or connecting) multiple pins
		bool HandleMouseDownWhileSelectingPins()
		{
			PinInstance pin = HasControl ? InteractionState.PinUnderMouse : null;

			if (pin != null && InputHelper.ShiftIsHeld)
			{
				ClearSelection();
				ExitWireEditMode();

				// Select all pins between the first one and this one (or start a new selection if it's somewhere else)
				List<PinInstance> pins = SelectedPins.Count > 0 ? PinGroups.GetRange(ActiveDevChip, pinSelectionStart, pin) : new List<PinInstance>();
				if (pins.Count == 0)
				{
					pinSelectionStart = pin;
					pins.Add(pin);
				}

				SelectedPins = pins;
				isSelectingPins = true;
				return true;
			}

			if (pin != null && SelectedPins.Count > 1 && SelectedPins.Contains(pin))
			{
				StartPlacingWire(new WireInstance.ConnectionInfo { pin = pin });
				grabbedPin = pin;
				return true;
			}

			ClearSelectedPins();
			return false;
		}

		void ClearSelectedPins()
		{
			SelectedPins.Clear();
			isSelectingPins = false;
			grabbedPin = null;
		}

		// Get the pins that will be connected if the mouse is released now
		public List<(PinInstance from, PinInstance to)> GetMultipleWireConnections()
		{
			if (!IsCreatingMultipleWires || InteractionState.PinUnderMouse == null) return new();
			return PinGroups.Match(ActiveDevChip, SelectedPins, grabbedPin, InteractionState.PinUnderMouse);
		}

		bool TryFinishPlacingMultipleWires()
		{
			List<(PinInstance from, PinInstance to)> connections = GetMultipleWireConnections();
			if (connections.Count == 0) return false;

			if (connections.Count < SelectedPins.Count) Toast.Show($"Connected {connections.Count} of {SelectedPins.Count} pins");
			ActiveDevChip.UndoController.RecordChange(() => ConnectPins(connections));
			return true;
		}

		void ConnectPins(List<(PinInstance from, PinInstance to)> connections)
		{
			ChipNets nets = new(ActiveDevChip);
			List<WireInstance> newWires = new();

			foreach ((PinInstance fromOld, PinInstance toOld) in connections)
			{
				(PinInstance from, PinInstance to) = SetUpNewPins(fromOld, toOld);
				bool isConnectedAlready = nets.GetNet(from) != null && nets.GetNet(from) == nets.GetNet(to);
				if (isConnectedAlready) continue;

				WireInstance wire = new(new WireInstance.ConnectionInfo { pin = from }, GetNextWireSpawnOrder());
				wire.FinishPlacingWire(new WireInstance.ConnectionInfo { pin = to });
				ActiveDevChip.AddWire(wire, false);
				newWires.Add(wire);
				from.IsMarkedUnused = false;
				to.IsMarkedUnused = false;
			}

			new WireRouter(ActiveDevChip).Route(newWires);
			foreach (WireInstance wire in newWires) NameNewPins(wire);
		}

		int GetNextWireSpawnOrder() => ActiveDevChip.Wires.Count > 0 ? ActiveDevChip.Wires[^1].spawnOrder + 1 : 0;

		// ---- Notes ----

		public void CreateNote(Vector2 position, bool isArea)
		{
			Vector2 topLeft = GridHelper.SnapToGrid(position);
			Vector2 size = isArea ? new Vector2(4, 3) : Vector2.zero;
			OpenMenuForNewNote(new NoteDescription { IsArea = isArea, Position = topLeft + new Vector2(size.x, -size.y) / 2, Size = size, TextSize = NoteTextSize.Medium }, topLeft);
		}

		public void CreateAreaAroundSelection()
		{
			if (!HasControl || SelectedElements.Count == 0) return;

			const float padding = DrawSettings.GridSize * 3;
			float titleHeight = new NoteInstance(new NoteDescription { IsArea = true, TextSize = NoteTextSize.Medium }).TitleHeight;
			Bounds2D bounds = Bounds2D.CreateEmpty();
			foreach (IMoveable element in SelectedElements) bounds = Bounds2D.Grow(bounds, element.BoundingBox);

			Vector2 min = GridHelper.SnapToGrid(bounds.Min - Vector2.one * padding), max = GridHelper.SnapToGrid(bounds.Max + new Vector2(padding, padding + titleHeight));
			OpenMenuForNewNote(new NoteDescription { IsArea = true, Position = (min + max) / 2, Size = max - min, TextSize = NoteTextSize.Medium }, new Vector2(min.x, max.y));
		}

		void OpenMenuForNewNote(NoteDescription description, Vector2 topLeft)
		{
			NoteEditMenu.Open(description, newDescription =>
			{
				if (!newDescription.IsArea && string.IsNullOrWhiteSpace(newDescription.Text)) return;

				newDescription.ID = IDGenerator.GenerateNewElementID(ActiveDevChip);
				NoteInstance note = new(newDescription);
				note.Position += topLeft - note.SnapPoint; // (size of text wasn't known yet)
				ActiveDevChip.UndoController.RecordChange(() => ActiveDevChip.AddNote(note));
			});
		}

		public void EditNote(NoteInstance note)
		{
			if (!HasControl) return;

			Vector2 topLeft = note.SnapPoint;

			NoteEditMenu.Open(note.CreateDescription(), newDescription => ActiveDevChip.UndoController.RecordChange(() =>
			{
				note.Apply(newDescription);
				note.Position += topLeft - note.SnapPoint;
			}));
		}

		// A tag on a wire, which shows its value (saved with the chip, like notes)
		public void CreateProbe(PinInstance source, Vector2 position)
		{
			if (!HasControl) return;

			NoteDescription description = new()
			{
				ID = IDGenerator.GenerateNewElementID(ActiveDevChip),
				Position = position + Vector2.up * 0.4f,
				Text = string.Empty,
				TextSize = NoteTextSize.Small,
				Colour = NoteColour.Yellow,
				Probe = new ProbeDescription { Source = source.Address, Bits = (int)source.bitCount, Format = source.bitCount == PinBitCount.Bit1 ? ProbeFormat.Binary : ProbeFormat.Hex }
			};

			NoteInstance probe = new(description);
			ActiveDevChip.UndoController.RecordChange(() => ActiveDevChip.AddNote(probe));
		}

		public void SetProbeFormat(NoteInstance probe, ProbeFormat format)
		{
			if (!HasControl || !probe.IsProbe) return;
			ActiveDevChip.UndoController.RecordChange(() => probe.SetProbeFormat(format));
		}

		public void SelectInside(NoteInstance area)
		{
			ClearSelection();
			foreach (IMoveable element in ActiveDevChip.Elements.Where(area.Surrounds)) Select(element);
		}

		// Returns true if the note has been clicked twice, or is being held by one of its edges
		bool TryEditOrResizeNote(NoteInstance note)
		{
			const float maxDoubleClickDelay = 0.4f;
			const float maxDoubleClickDistance = 8; // (pixels)
			if (!HasControl || KeyboardShortcuts.MultiModeHeld) return false;

			bool isDoubleClick = note == lastClickedNote && Time.time - lastNoteClickTime < maxDoubleClickDelay && (InputHelper.MousePos - lastNoteClickPos).magnitude < maxDoubleClickDistance;
			lastClickedNote = note;
			lastNoteClickTime = Time.time;
			lastNoteClickPos = InputHelper.MousePos;

			if (isDoubleClick)
			{
				lastClickedNote = null;
				if (note.IsProbe) SetProbeFormat(note, (ProbeFormat)(((int)note.Probe.Format + 1) % 3)); // binary, hex, decimal, and around
				else EditNote(note);
				return true;
			}

			resizedEdges = note.GetEdgesAt(InputHelper.MousePosWorld, NoteDrawer.MaxEdgeDistance);
			if (resizedEdges == Vector2Int.zero) return false;

			Select(note, false);
			noteToResize = note;
			noteBeforeResizing = note.CreateDescription();
			resizeMouseStartPos = InputHelper.MousePosWorld;
			return true;
		}

		void ResizeNote(Vector2 mousePos)
		{
			noteToResize.Apply(noteBeforeResizing);
			Vector2 min = noteToResize.BoundingBox.Min, max = noteToResize.BoundingBox.Max;
			Vector2 offset = mousePos - resizeMouseStartPos;
			if (offset.magnitude < 0.02f) return;

			if (resizedEdges.x > 0) max.x = Snap(max.x + offset.x);
			else if (resizedEdges.x < 0) min.x = Snap(min.x + offset.x);
			if (resizedEdges.y > 0) max.y = Snap(max.y + offset.y);
			else if (resizedEdges.y < 0) min.y = Snap(min.y + offset.y);

			noteToResize.MoveEdges(resizedEdges, min, max);

			float Snap(float value) => project.ShouldSnapToGrid ? GridHelper.SnapToGrid(value) : value;
		}

		void FinishResizingNote()
		{
			NoteInstance note = noteToResize;
			NoteDescription newDescription = note.CreateDescription();
			note.Apply(noteBeforeResizing);
			noteToResize = null;
			ActiveDevChip.UndoController.RecordChange(() => note.Apply(newDescription));
		}

		void CancelResizingNote()
		{
			noteToResize?.Apply(noteBeforeResizing);
			noteToResize = null;
		}

		void SelectPartsInsideAreas()
		{
			partsMovedWithArea.Clear();
			if (!HasControl) return;

			foreach (NoteInstance area in SelectedElements.OfType<NoteInstance>().ToArray())
			{
				foreach (IMoveable element in ActiveDevChip.Elements.Where(e => !e.IsSelected && area.Surrounds(e)).ToArray())
				{
					Select(element);
					partsMovedWithArea.Add(element);
				}
			}
		}

		void DeselectPartsInsideAreas()
		{
			foreach (IMoveable element in partsMovedWithArea)
			{
				element.IsSelected = false;
				element.IsValidMovePos = true;
				SelectedElements.Remove(element);
			}

			partsMovedWithArea.Clear();
		}

		WireInstance.ConnectionInfo CreateWireToWireConnectionInfo(WireInstance wireToConnectTo, PinInstance pin)
		{
			Vector2 mousePos = InputHelper.MousePosWorld;
			if (project.ShouldSnapToGrid) mousePos = GridHelper.SnapToGrid(mousePos, true, true);

			// If connecting a new wire to an existing wire, the target connection point is end pos of new wire (this is mouse pos but with snapping options applied)
			// Otherwise if creating a new wire from an existing wire, connection point is at mouse pos.
			Vector2 targetPoint = WireToPlace?.GetWirePoint(WireToPlace.WirePointCount - 1) ?? mousePos;
			// Find where target connection point is closest to the target wire.
			(Vector2 bestPoint, int bestSegmentIndex) = WireLayoutHelper.GetClosestPointOnWire(wireToConnectTo, targetPoint);

			return new WireInstance.ConnectionInfo
			{
				pin = pin,
				connectedWire = wireToConnectTo,
				wireConnectionSegmentIndex = bestSegmentIndex,
				connectionPoint = bestPoint
			};
		}

		void StartPlacingWire(WireInstance.ConnectionInfo connectionInfo)
		{
			ExitWireEditMode();
			ClearSelection();
			WireToPlace = new WireInstance(connectionInfo, GetNextWireSpawnOrder());
		}

		void FinishMovingElements()
		{
			// -- If any elements are in invalid position, cancel the movement --
			bool hasMoved = false;

			foreach (IMoveable element in SelectedElements)
			{
				if (!element.IsValidMovePos)
				{
					CancelMovingSelectedItems();
					return;
				}

				hasMoved |= (element.MoveStartPosition != element.Position);
			}

			if (hasMoved) ActiveDevChip.UndoController.RecordMoveElements(SelectedElements, movingWires.GetChanges());

			// -- Apply movement --
			IsMovingSelection = false;
			movingWires = null;
			DeselectPartsInsideAreas();
		}

		// A chip that has been dragged out of the parts panel is placed where it was dropped
		public void FinishPlacingFromDrag()
		{
			if (!isPlacingNewElements || IsCreatingWire || !HasControl) return;
			UpdatePositionsToMouse();
			FinishPlacingNewElements();
		}

		void FinishPlacingNewElements()
		{
			// ---- If any elements are in invalid position, don't allow the placement ----
			foreach (IMoveable element in SelectedElements)
			{
				if (!element.IsValidMovePos)
				{
					return;
				}
			}

			List<IMoveable> newlyPlacedElements = new(SelectedElements);

			// ---- Add newly placed elements to the chip ----
			foreach (IMoveable elementToPlace in SelectedElements)
			{
				if (elementToPlace is SubChipInstance subchip)
				{
					ActiveDevChip.AddNewSubChip(subchip, false);
				}
				else if (elementToPlace is DevPinInstance devPin) ActiveDevChip.AddNewDevPin(devPin, false);
				else if (elementToPlace is NoteInstance note) ActiveDevChip.AddNote(note);
			}

			foreach (WireInstance wire in DuplicatedWires)
			{
				ActiveDevChip.AddWire(wire, false);
			}

			ActiveDevChip.UndoController.RecordAddElements(SelectedElements, DuplicatedWires.Count > 0);
			DuplicatedWires.Clear();
			OnFinishedPlacingItems();


			if (KeyboardShortcuts.MultiModeHeld)
			{
				DuplicateElements(newlyPlacedElements);
			}
		}

		public void EnterWireEditMode(WireInstance wire)
		{
			if (wireToEdit == wire) ExitWireEditMode();
			else wireToEdit = wire;
		}

		void ExitWireEditMode()
		{
			if (wireToEdit != null && isMovingWireEditPoint)
			{
				wireToEdit.SetWirePoint(wireEditPointOld, wireEditPointSelectedIndex);
			}

			wireToEdit = null;
			isMovingWireEditPoint = false;
			wireEditPointIndex = -1;
			wireEditPointSelectedIndex = -1;
		}

		void HandleLeftMouseUp()
		{
			isSelectingPins = false;

			if (IsResizingNote) FinishResizingNote();

			// Place items that are being moved
			if (!IsPlacingElementOrCreatingWire)
			{
				if (IsMovingSelection)
				{
					FinishMovingElements();
				}
			}

			// Select all selectable elements inside selection box
			if (IsCreatingSelectionBox)
			{
				if (!KeyboardShortcuts.MultiModeHeld) ClearSelection();
				IsCreatingSelectionBox = false;

				float selectionBoxArea = Mathf.Abs(SelectionBoxSize.x * SelectionBoxSize.y);
				if (selectionBoxArea > 0.000001f)
				{
					foreach (IMoveable element in ActiveDevChip.Elements)
					{
						if (element.ShouldBeIncludedInSelectionBox(SelectionBoxCentre, SelectionBoxSize))
						{
							Select(element);
						}
					}
				}
			}


			if (IsCreatingWire)
			{
				if (TryFinishPlacingWire())
				{
					CancelPlacingItems();
				}
			}

			if (wireToEdit != null)
			{
				wireEditPointSelectedIndex = -1;
				isMovingWireEditPoint = false;
			}
		}


		void UpdatePositionsToMouse()
		{
			Vector2 mousePos = InputHelper.MousePosWorld;
			bool snapToGrid = project.ShouldSnapToGrid;

			if (isSelectingPins && InteractionState.PinUnderMouse != null)
			{
				List<PinInstance> pins = PinGroups.GetRange(ActiveDevChip, pinSelectionStart, InteractionState.PinUnderMouse);
				if (pins.Count > 0) SelectedPins = pins;
			}

			if (IsCreatingWire)
			{
				WireToPlace.SetLastWirePoint(mousePos);
			}
			else if (IsMovingSelection || isPlacingNewElements)
			{
				if (isPlacingNewElements && !newElementsAreDuplicatedElements) TurnNewPinsTowardsCircuit(mousePos);
				Vector2 moveOffset = mousePos - moveElementMouseStartPos;

				for (int i = 0; i < SelectedElements.Count; i++)
				{
					IMoveable element = SelectedElements[i];
					bool isBusTerminus = element is SubChipInstance s && ChipTypeHelper.IsBusTerminusType(s.ChipType);
					Vector2 spacingOffset = placementOrientation.Apply(Vector2.down * itemPlacementCurrVerticalSpacing);
					Vector2 multiElementOffset = isBusTerminus ? Vector2.zero : spacingOffset * i;

					Vector2 totalOffset = moveOffset + multiElementOffset;
					Vector2 targetPos = element.MoveStartPosition + totalOffset;

					if (snapToGrid)
					{
						if (i == 0)
						{
							targetPos = GridHelper.SnapMovingElementToGrid(element, totalOffset, false, true);
						}
						// Snap additional selected elements relative to the first one. (Snapping each element independently results in a 'jiggling' effect)
						else
						{
							// Get snap points prior to movement
							IMoveable prevElement = SelectedElements[i - 1];
							Vector2 snapPointStartA = prevElement.MoveStartPosition + (prevElement.SnapPoint - prevElement.Position);
							Vector2 snapPointStartB = element.MoveStartPosition + (element.SnapPoint - element.Position);
							// Base curr element's snap pos on prev element, adding the (snapped) difference between their initial snap points
							Vector2 placementManualOffset = isBusTerminus ? Vector2.zero : spacingOffset;

							// (pins at the top and bottom of a chip may be in between two grid lines, just like those on its sides)
							bool allowCentreSnapX = HasHorizontalEdgePins(prevElement) || HasHorizontalEdgePins(element);
							Vector2 snappedOffset = GridHelper.SnapToGrid(snapPointStartB - snapPointStartA + placementManualOffset, allowCentreSnapX, true);
							Vector2 elementSnapPointOffset = element.SnapPoint - element.Position;
							targetPos = prevElement.SnapPoint + snappedOffset - elementSnapPointOffset;
						}
					}

					// When using shift to duplicate new element, don't use straight line mode unless pressed again
					if (isPlacingNewElements && !KeyboardShortcuts.MultiModeHeld) hasExittedMultiModeSincePlacementStart = true;

					if (KeyboardShortcuts.StraightLineModeHeld && element.HasReferencePointForStraightLineMovement && (!isPlacingNewElements || hasExittedMultiModeSincePlacementStart))
					{
						Vector2 offset = targetPos - element.StraightLineReferencePoint;
						float ox = Mathf.Abs(offset.x);
						float oy = Mathf.Abs(offset.y);
						bool canChangeState = straightLineMoveState == StraightLineMoveState.None || isPlacingNewElements;
						if (Mathf.Max(ox, oy) > 0.035f && canChangeState)
						{
							straightLineMoveState = ox > oy ? StraightLineMoveState.Horizontal : StraightLineMoveState.Vertical;
						}

						if (straightLineMoveState == StraightLineMoveState.Horizontal) offset.y = 0;
						else if (straightLineMoveState == StraightLineMoveState.Vertical) offset.x = 0;
						targetPos = element.StraightLineReferencePoint + offset;
					}

					element.Position = targetPos;

					// Test if is legal position
					bool legal = true;
					foreach (IMoveable obstacle in Obstacles)
					{
						if (element.IsObstacle && element.BoundingBox.Overlaps(obstacle.BoundingBox))
						{
							legal = false;
							break;
						}
					}

					element.IsValidMovePos = legal;
				}


				// Update wires when their parents are moved
				movingWires?.Update(GetWireMovement);

				// If both ends of the wire are being moved, then move the entire wire
				System.Func<Vector2, Vector2> GetWireMovement(WireInstance wire)
				{
					if (!IsSelected(wire.SourcePin.parent) || !IsSelected(wire.TargetPin.parent)) return null;
					Vector2 offset = wire.SourcePin.parent.Position - wire.SourcePin.parent.MoveStartPosition;
					if (!isPlacingNewElements) return point => point + offset;

					// (parts that are being placed may also have been turned around the mouse)
					return point => moveElementMouseStartPos + placementOrientation.Apply(point - moveElementMouseStartPos) + offset;
				}
			}
			else if (IsResizingNote)
			{
				ResizeNote(mousePos);
			}
			else if (isMovingWireEditPoint)
			{
				wireToEdit.SetWirePointWithSnapping(mousePos, wireEditPointSelectedIndex, wireEditPointOld);
			}
		}


		// New pins that don't have a direction yet face the rest of the circuit, so that they can be placed on either side of it
		void TurnNewPinsTowardsCircuit(Vector2 position)
		{
			DevPinInstance[] newPins = SelectedElements.OfType<DevPinInstance>().Where(p => p.IsUnset).ToArray();
			if (newPins.Length == 0) return;

			SubChipInstance[] chips = ActiveDevChip.GetSubchips().ToArray();
			float centre = chips.Length == 0 ? 0 : (chips.Min(c => c.Position.x) + chips.Max(c => c.Position.x)) / 2;
			bool isLeftOfCircuit = position.x <= centre;
			foreach (DevPinInstance pin in newPins) pin.SetFacingRight(isLeftOfCircuit != placementOrientation.IsMirrored);
		}

		void StartMovingSelectedItems()
		{
			ActiveDevChip.UndoController.RecordPropertyChanges();
			SelectPartsInsideAreas();
			IsMovingSelection = true;
			moveElementMouseStartPos = InputHelper.MousePosWorld;

			foreach (IMoveable moveableElement in SelectedElements)
			{
				moveableElement.MoveStartPosition = moveableElement.Position;
				moveableElement.StraightLineReferencePoint = moveableElement.Position;
				moveableElement.HasReferencePointForStraightLineMovement = true;
			}

			Obstacles = ActiveDevChip.Elements.Where(e => !e.IsSelected && e.IsObstacle).ToArray();
			movingWires = new WireFollower(ActiveDevChip);
		}

		bool TryFinishPlacingWire()
		{
			if (IsCreatingMultipleWires) return TryFinishPlacingMultipleWires();

			if (InteractionState.ElementUnderMouse is PinInstance pin)
			{
				if (CanCompleteWireConnection(pin))
				{
					WireInstance.ConnectionInfo info = new() { pin = pin };
					CompleteConnection(info);
					return true;
				}

				if (pin.bitCount != WireToPlace.bitCount) ShowBitCountMessage(pin.bitCount);
			}
			else if (InteractionState.ElementUnderMouse is WireInstance connectionWire)
			{
				if (CanCompleteWireConnection(connectionWire, out PinInstance endPin))
				{
					WireInstance.ConnectionInfo info = CreateWireToWireConnectionInfo(connectionWire, endPin);
					CompleteConnection(info);
					return true;
				}

				if (connectionWire.bitCount != WireToPlace.bitCount) ShowBitCountMessage(connectionWire.bitCount);
			}

			return false;

			void ShowBitCountMessage(PinBitCount otherBitCount)
			{
				Toast.Show($"These don't fit together: {GetBitCountText((int)WireToPlace.bitCount)} and {GetBitCountText((int)otherBitCount)}");
			}

			void CompleteConnection(WireInstance.ConnectionInfo info)
			{
				if (IsUnset(WireToPlace.FirstPin) || IsUnset(info.pin))
				{
					ActiveDevChip.UndoController.RecordChange(() => ConnectNewPins(info));
					return;
				}

				WireToPlace.FinishPlacingWire(info);
				ActiveDevChip.AddWire(WireToPlace, false);
				ActiveDevChip.UndoController.RecordAddWire(WireToPlace);
				WireToPlace.SourcePin.IsMarkedUnused = false;
				WireToPlace.TargetPin.IsMarkedUnused = false;
				NameNewPins(WireToPlace);
			}

			void ConnectNewPins(WireInstance.ConnectionInfo info)
			{
				(PinInstance start, PinInstance end) = SetUpNewPins(WireToPlace.FirstPin, info.pin);
				WireInstance wire = start == WireToPlace.FirstPin ? WireToPlace : WireToPlace.CreateCopyFrom(start);

				// (which of its pins a wire has to be connected at can depend on the direction of the new pin)
				info.pin = info.IsConnectedAtWire ? info.connectedWire.GetPinForConnectionFrom(start) : end;
				wire.FinishPlacingWire(info);
				ActiveDevChip.AddWire(wire, false);
				wire.SourcePin.IsMarkedUnused = false;
				wire.TargetPin.IsMarkedUnused = false;
				NameNewPins(wire);
			}
		}

		// If a pin hasn't been set to a direction and number of bits yet, then take these from whatever it's about to be connected to. Returns the resulting pins
		(PinInstance, PinInstance) SetUpNewPins(PinInstance a, PinInstance b)
		{
			if (IsUnset(a)) a = SetUp((DevPinInstance)a.parent, b);
			if (IsUnset(b)) b = SetUp((DevPinInstance)b.parent, a);
			return (a, b);

			PinInstance SetUp(DevPinInstance newPin, PinInstance other)
			{
				bool isTwoWay = other.IsTwoWay;

				// If there's a signal already then this is an output, and otherwise it has to provide one
				bool hasSignal = !IsUnset(other) && ActiveDevChip.Nets.GetConnectedPins(other).Append(other).Any(p => p.IsSourcePin && !p.IsBusPin);
				ActiveDevChip.ChangePinType(newPin, isTwoWay || !hasSignal, isTwoWay, other.bitCount);
				return newPin.Pin;
			}
		}

		// If an input/output pin still has its default name, then call it the same as whatever it has just been connected to
		void NameNewPins(WireInstance wire)
		{
			SignalNames names = new(new ChipNets(ActiveDevChip));

			foreach (PinInstance pin in new[] { wire.SourcePin, wire.TargetPin })
			{
				if (pin.parent is not DevPinInstance devPin || !PinLayoutHelper.IsDefaultName(pin.Name)) continue;

				string name = names.GetNameForPin(devPin);
				bool isTaken = ActiveDevChip.Elements.Any(e => e is DevPinInstance other && other.Pin.Name == name);
				if (!string.IsNullOrWhiteSpace(name) && !isTaken && PinEditMenu.ValidatePinNameInput(name)) pin.Name = name;
			}
		}

		bool CanAddWirePoint()
		{
			if (IsCreatingMultipleWires) return false;

			// Can add wire point if mouse is not over anything else
			if (InteractionState.ElementUnderMouse is null) return true;

			// Can add wire point if mouse is over an existing wire, but that wire comes from same pin as current wire (might want to trace over existing wire for example)
			if (InteractionState.ElementUnderMouse is WireInstance wire)
			{
				if (wire.SourcePin == WireToPlace.FirstPin || wire.TargetPin == WireToPlace.FirstPin) return true;
			}

			return false;
		}

		public void StartPlacing(string name)
		{
			StartPlacing(project.chipLibrary.GetChipDescription(name));
		}

		public static string GetBitCountText(int bitCount) => bitCount == 1 ? "1 bit" : bitCount + " bits";

		// Change the number of bits of a splitter, merger or bus
		public void ChangeBits(SubChipInstance part, VariablePart newVersion)
		{
			if (!HasControl || !newVersion.IsValid || part.Description.NameMatch(newVersion.Name)) return;

			PartChange change = PartChange.ForBits(ActiveDevChip, part, newVersion);
			if (change == null) Toast.Show($"You already have a chip that's called {newVersion.Name}");
			else ChangeStateAndSelect(change.CreateState(), null, new[] { part.ID });
		}

		// Change the direction or number of bits of an input/output pin
		public void ChangePin(DevPinInstance pin, bool isInput, bool isTwoWay, int bitCount)
		{
			if (!HasControl) return;
			ChangeStateAndSelect(PartChange.ForPin(ActiveDevChip, pin, isInput, isTwoWay, (PinBitCount)bitCount).CreateState(), null, new[] { pin.ID });
		}

		// Fold a group of pins into a single wide one (see PinFolder)
		public void FoldPins(SubChipInstance part, int[] group) => ChangeFolds(new[] { part }, folder => folder.TryFold(part.ID, group, true));
		public void UnfoldPin(SubChipInstance part, PinInstance widePin) => ChangeFolds(new[] { part }, folder => folder.Unfold(part.ID, widePin.Address.PinID));

		public void FoldAllPins(SubChipInstance[] parts)
		{
			ChangeFolds(parts, folder =>
			{
				foreach (SubChipInstance part in parts) folder.FoldAll(part.ID);
			});
		}

		public void UnfoldAllPins(SubChipInstance[] parts)
		{
			ChangeFolds(parts, folder =>
			{
				foreach (SubChipInstance part in parts) folder.UnfoldAll(part.ID);
			});
		}

		void ChangeFolds(SubChipInstance[] parts, Action<PinFolder> change)
		{
			if (!HasControl) return;

			PinFolder folder = new(ActiveDevChip.CreateCopy());
			change(folder);

			if (folder.HasChanged)
			{
				ChangeStateAndSelect(folder.CreateState(), null, parts.Select(p => p.ID).ToArray());
				Toast.Show(folder.GetSummary());
			}
			else Toast.Show("These pins go to different places. Right-click one of them to fold them anyway");
		}

		public void StartPlacing(ChipDescription chipDescription)
		{
			StartPlacing(chipDescription, InputHelper.MousePosWorld, false);
			RecentPartsRing.NotifyPartUsed(project, chipDescription.Name);
		}

		public IMoveable StartPlacing(ChipDescription chipDescription, Vector2 position, bool isDuplicating)
		{
			IMoveable elementToPlace = CreateElementFromChipDescription(chipDescription);
			StartPlacing(elementToPlace, position, isDuplicating);
			return elementToPlace;
		}

		void StartPlacing(IMoveable elementToPlace, Vector2 position, bool isDuplicating)
		{
			const float busPairSpacing = DrawSettings.GridSize * 8;
			newElementsAreDuplicatedElements = isDuplicating;

			if (!isPlacingNewElements)
			{
				CancelEverything();
				isPlacingNewElements = true;
				hasExittedMultiModeSincePlacementStart = false;
				StartMovingSelectedItems();
				movingWires = null;
				placementOrientation = default;
			}

			ChipType chipType = elementToPlace is SubChipInstance subChip ? subChip.ChipType : ChipType.Custom;

			// Place bus terminus to right of bus origin
			if (ChipTypeHelper.IsBusTerminusType(chipType) && !isDuplicating)
			{
				elementToPlace.MoveStartPosition = SelectedElements[^1].MoveStartPosition + Vector2.right * busPairSpacing;
				elementToPlace.HasReferencePointForStraightLineMovement = false;
			}
			// If placing multiple elements simultaneously, place the new element below the previous one
			// (unless duplicating elements, in which case their relative positions should be preserved)
			else if (SelectedElements.Count > 0 && !isDuplicating)
			{
				float spacing = (elementToPlace.SelectionBoundingBox.Size.y + SelectedElements[^1].SelectionBoundingBox.Size.y) / 2;

				Vector2 prevElementPos = SelectedElements[^1].MoveStartPosition;
				// If prev element was bus terminus, we want the midpoint between the bus origin and terminus pair
				if (SelectedElements[^1] is SubChipInstance s && ChipTypeHelper.IsBusTerminusType(s.ChipType))
				{
					prevElementPos = (prevElementPos + SelectedElements[^2].MoveStartPosition) / 2;
				}

				elementToPlace.MoveStartPosition = prevElementPos + Vector2.down * spacing;
				elementToPlace.HasReferencePointForStraightLineMovement = false;
			}
			else
			{
				moveElementMouseStartPos = InputHelper.MousePosWorld;
				elementToPlace.MoveStartPosition = position;
				elementToPlace.StraightLineReferencePoint = position;
				elementToPlace.HasReferencePointForStraightLineMovement = isDuplicating;
			}

			Select(elementToPlace);

			// When placing bus, auto-place the corresponding bus terminus (unless duplicating an existing bus)
			if (ChipTypeHelper.IsBusOriginType(chipType) && !isDuplicating)
			{
				elementToPlace.MoveStartPosition -= Vector2.right * busPairSpacing / 2;

				SubChipInstance busOrigin = (SubChipInstance)elementToPlace;
				ChipDescription terminusDescription = project.chipLibrary.GetChipDescription(VariablePart.BusTerminus((int)busOrigin.OutputPins[0].bitCount).Name);
				SubChipInstance terminus = (SubChipInstance)StartPlacing(terminusDescription, position, false);

				busOrigin.SetLinkedBusPair(terminus);
				terminus.SetLinkedBusPair(busOrigin);
			}
		}

		// Turn (clockwise) or mirror what's currently being placed, or else the selected parts
		public void Turn(bool mirror)
		{
			if (!HasControl || IsCreatingWire || SelectedElements.Count == 0) return;

			if (isPlacingNewElements) TurnPlacedElements(mirror);
			else if (!IsMovingElementOrWire) Turn(SelectedElements, mirror);
		}

		void TurnWithKey(bool mirror, Command command)
		{
			if (SelectedElements.Count > 0 || IsPlacingOrMovingElementOrCreatingWire) Turn(mirror);
			else
			{
				// If nothing is selected, use whatever is under the mouse (but don't do this by accident while pressing keys to control the circuit)
				IMoveable element = InteractionState.ElementUnderMouse is PinInstance pin ? pin.parent : InteractionState.ElementUnderMouse as IMoveable;
				if (element != null && !project.IsKeyUsedByCircuit(CommandKeys.GetCharacter(command))) Turn(new[] { element }, mirror);
			}
		}

		void Turn(IEnumerable<IMoveable> elements, bool mirror)
		{
			List<IMoveable> elementsToTurn = elements.Where(e => mirror || PartTurner.CanTurn(e)).ToList();

			if (elementsToTurn.Count == 0)
			{
				ShowCannotTurnMessage();
				return;
			}

			ActiveDevChip.UndoController.RecordChange(() =>
			{
				if (turner == null || !turner.CanContinue(ActiveDevChip, elementsToTurn)) turner = new PartTurner(ActiveDevChip, elementsToTurn);
				if (!turner.TryTurn(mirror)) Toast.Show(mirror ? "There's not enough space to mirror this here" : "There's not enough space to turn this here");
			});
		}

		void TurnPlacedElements(bool mirror)
		{
			if (!mirror && !SelectedElements.All(PartTurner.CanTurn))
			{
				ShowCannotTurnMessage();
				return;
			}

			Orientation change = mirror ? default(Orientation).Mirror() : default(Orientation).Turn();
			placementOrientation = placementOrientation.Then(change);

			foreach (IMoveable element in SelectedElements)
			{
				Vector2 offset = element.MoveStartPosition - moveElementMouseStartPos;
				PartTurner.Turn(element, mirror);
				element.MoveStartPosition = moveElementMouseStartPos + change.Apply(offset);
			}
		}

		public void AlignSelection(PartArranger.Edge edge)
		{
			if (HasControl && SelectedElements.Count > 1) PartArranger.Align(ActiveDevChip, SelectedElements, edge);
		}

		public void SpaceSelection(int axis)
		{
			if (HasControl && SelectedElements.Count > 1) PartArranger.Space(ActiveDevChip, SelectedElements, axis);
		}

		// Find better paths for all wires that are connected to the selected parts
		public void TidySelection() => TidyWires(ActiveDevChip.Wires.Where(w => IsSelected(w.SourcePin.parent) || IsSelected(w.TargetPin.parent)));

		public void TidyWires(IEnumerable<WireInstance> wires)
		{
			if (!HasControl) return;
			List<WireInstance> wiresToTidy = wires.Where(w => !w.IsBusWire).ToList();
			if (wiresToTidy.Count > 0) ActiveDevChip.UndoController.RecordChange(() => new WireRouter(ActiveDevChip).Tidy(wiresToTidy));
		}

		// ---- Make and unpack chips ----

		public void MakeChipFromSelection()
		{
			if (!HasControl) return;

			ChipMaker maker = new(ActiveDevChip, SelectedElements.Concat(GetNonIncludedLinkedBusElements(SelectedElements)));
			if (maker.PartCount == 0) Toast.Show("Select the parts that should go into the new chip");
			else MakeChipMenu.Open(maker, name => MakeChip(maker, name));
		}

		void MakeChip(ChipMaker maker, string name)
		{
			ChipDescription newChip = maker.CreateChip(name);
			project.AddNewChipToLibrary(newChip);

			ChipMaker.Replacement replacement = maker.ReplaceParts(newChip);
			ChangeStateAndSelect(replacement.State, replacement.Links, new[] { replacement.NewChipID });
			Toast.Show(name + " has been added to your chips");
		}

		// Replace a chip with the parts inside of it
		public void Unpack(SubChipInstance subChip)
		{
			if (!HasControl || subChip.ChipType != ChipType.Custom) return;

			ChipUnpacker unpacker = new(ActiveDevChip, subChip);
			ChangeStateAndSelect(unpacker.State, unpacker.Links, unpacker.PartIDs);
			if (unpacker.MissingChips.Length > 0) Toast.Show("Not in your library anymore: " + string.Join(", ", unpacker.MissingChips));
		}

		void ChangeStateAndSelect(ChipState state, PartLink[] links, int[] elementIDs)
		{
			CancelEverything();
			ActiveDevChip.UndoController.ChangeState(state, links);

			ClearSelection();
			foreach (IMoveable element in ActiveDevChip.Elements.Where(e => elementIDs.Contains(e.ID))) Select(element, true);
		}

		static void ShowCannotTurnMessage() => Toast.Show("Inputs, outputs and buses can't be turned (but F flips them)");

		static bool HasHorizontalEdgePins(IMoveable element) => element is SubChipInstance subChip && subChip.AllPins.Any(p => !p.IsOnVerticalEdge);

		IMoveable CreateElementFromChipDescription(ChipDescription chipDescription)
		{
			IMoveable elementToPlace;
			int instanceID = IDGenerator.GenerateNewElementID(ActiveDevChip);

			// Input/output dev pins are represented as chips for convenience
			if (ChipTypeHelper.IsPinType(chipDescription.ChipType)) // Dev pin
			{
				bool isInput = chipDescription.InputPins.Length > 0;
				PinDescription pinDesc = isInput ? chipDescription.InputPins[0] : chipDescription.OutputPins[0];
				pinDesc.ID = instanceID;
				elementToPlace = new DevPinInstance(pinDesc, isInput);
			}

			else // SubChip
			{
				SubChipDescription subChipDesc = DescriptionCreator.CreateSubChipDescriptionForPlacement(chipDescription, instanceID, Vector2.zero);
				elementToPlace = new SubChipInstance(chipDescription, subChipDesc);
			}

			return elementToPlace;
		}

		public void CancelEverything()
		{
			CancelMovingSelectedItems();
			CancelResizingNote();
			CancelPlacingItems();
			ClearSelection();
			IsCreatingSelectionBox = false;
			isPlacingNewElements = false;
			ExitWireEditMode();
		}

		void ClearSelection()
		{
			foreach (IMoveable element in SelectedElements)
			{
				element.IsSelected = false;
				element.IsValidMovePos = true;
			}

			SelectedElements.Clear();
		}

		void CancelMovingSelectedItems()
		{
			if (IsMovingSelection && SelectedElements.Count > 0)
			{
				foreach (IMoveable moveableElement in SelectedElements)
				{
					moveableElement.Position = moveableElement.MoveStartPosition;
				}

				movingWires?.Restore();
			}

			IsMovingSelection = false;
			movingWires = null;
			DeselectPartsInsideAreas();
		}

		public bool CanPaste => clipboard != null && HasControl;

		void OnFinishedPlacingItems() => OnFinishedOrCancelledPlacingItems();

		void CancelPlacingItems()
		{
			// If canceling placement of bus terminus, destroy the linked bus origin 
			if (isPlacingNewElements)
			{
				DuplicatedWires.Clear();

				foreach (IMoveable element in SelectedElements)
				{
					if (element is SubChipInstance subChipInstance && subChipInstance.IsBus)
					{
						ActiveDevChip.TryDeleteSubChipByID(subChipInstance.LinkedBusPairID);
					}
				}
			}

			OnFinishedOrCancelledPlacingItems();
		}


		void OnFinishedOrCancelledPlacingItems()
		{
			ClearSelection();
			IsMovingSelection = false;
			movingWires = null;

			isPlacingNewElements = false;
			newElementsAreDuplicatedElements = false;
			WireToPlace = null;
			itemPlacementCurrVerticalSpacing = 0;
			ClearSelectedPins();
		}

		enum StraightLineMoveState
		{
			None,
			Horizontal,
			Vertical
		}
	}
}