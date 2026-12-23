using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Threading;
using DLS.Description;
using DLS.Graphics;
using DLS.SaveSystem;
using DLS.Simulation;
using Seb.Helpers;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace DLS.Game
{
	public class Project
	{
		public enum SaveMode
		{
			Normal,
			Rename,
			SaveAs
		}

		public static Project ActiveProject;
		public readonly ChipLibrary chipLibrary;

		public ChipInteractionController controller => activeTab?.Controller;
		public ProjectDescription description;

		// ---- Display state ----
		public bool ShowGrid => description.Prefs_GridDisplayMode == 1;
		public bool PinNameDisplayIsTabToggledOn;

		// ---- Chip view / edit state ----
		readonly List<ChipTab> tabs = new(); // all chips that are open
		ChipTab activeTab;
		public IReadOnlyList<ChipTab> Tabs => tabs;

		// ---- Opened chips (OPEN): pages on top of the tab they were opened from; the top one is the active tab ----
		readonly List<ChipTab> pages = new();
		public IReadOnlyList<ChipTab> Pages => pages; // (the first one was opened from a tab)
		public bool IsOnPage => pages.Count > 0;
		public bool IsViewingPage => IsOnPage && !activeTab.RootChip.CanEdit; // (VIEW: it runs, its inputs can be switched, but it can't be changed)
		public ChipTab BoardTab => IsOnPage ? pages[0].OpenedFrom : activeTab; // (the tab that the pages were opened from)
		public IEnumerable<ChipTab> AllTabs => tabs.Concat(pages);
		public ChipTab ActiveTab => activeTab;
		public Stack<DevChipInstance> chipViewStack => activeTab.ViewStack;

		SimChip ViewedSimChip => ViewedChip.SimChip;

		// The chip currently in view. This chip may be in view-only mode.
		public DevChipInstance ViewedChip => chipViewStack.Peek();
		public bool CanEditViewedChip => ViewedChip.CanEdit;
		public string ActiveDevChipName => ViewedChip.ChipName;

		// Is the player currently looking inside of a chip that has been placed in the open chip?
		public bool IsLookingInside => activeTab.IsLookingInside;

		// The chip that has been opened, and which is running at the moment (this is the same as the viewed chip, unless the player is looking inside of another chip)
		public DevChipInstance RootChip => activeTab.RootChip;

		public bool ChipHasBeenSavedBefore => ViewedChip.LastSavedDescription != null;

		// String representation of the viewed chips stack for display purposes
		public string viewedChipsString = string.Empty;

		public AudioState audioState;

		// Chips which would contain a certain chip if all open chips were saved now (see WillContainChip)
		HashSet<string> futureParents;
		DevChipInstance futureParentsTarget;
		int futureParentsFrame;

		const float UpdateUnsavedMarksInterval = 0.25f;
		float nextUnsavedMarksUpdateTime;

		// ---- Simulation settings and state ----
		static readonly bool debug_logSimTime = false;
		static readonly bool debug_runSimMainThread = false;
		public const float SimulationPerformanceTimeWindowSec = 1.5f;

		// ---- Recovery of unsaved changes if game closes unexpectedly ----
		const float WriteUnsavedWorkInterval = 10;
		float nextUnsavedWorkCheckTime;
		long unsavedWorkContentHash; // contents of all unsaved chips when the unsaved work file was last written
		bool hasWrittenUnsavedWork;

		bool hasExited;
		bool simThreadActive;
		volatile bool simThreadShouldWait;
		volatile bool simThreadIsWaiting;
		int pendingSteps; // steps and clock ticks that the player has asked for while paused
		int pendingClockTicks;
		public int simPausedSingleStepCounter;
		int mainThreadFrameCount;
		Thread simThread;
		DevPinInstance[] inputPins = Array.Empty<DevPinInstance>();
		public int targetTicksPerSecond => Mathf.Max(1, description.Prefs_SimTargetStepsPerSecond);
		public int stepsPerClockTransition => description.Prefs_SimStepsPerClockTick;
		public bool simPaused => description.Prefs_SimPaused;
		public double simAvgTicksPerSec { get; private set; }

		// Is the simulation unable to keep up with the speed that has been chosen?
		public bool IsTooSlowForTargetSpeed { get; private set; }
		float lastTimeNotTooSlow;
		int targetTicksPerSecondOld;

		string clockSpeedText;
		float clockSpeedTextTime = float.MinValue;

		// How fast the CLOCK chip is running
		public string ClockSpeedText
		{
			get
			{
				const float updateInterval = 0.5f;

				if (clockSpeedText == null || Mathf.Abs(Time.time - clockSpeedTextTime) > updateInterval)
				{
					// Show the speed that has been chosen, unless the simulation is too slow to keep up with it
					double stepsPerSecond = IsTooSlowForTargetSpeed ? simAvgTicksPerSec : targetTicksPerSecond;
					clockSpeedText = FormatFrequency(stepsPerSecond / (stepsPerClockTransition * 2));
					clockSpeedTextTime = Time.time;
				}

				return clockSpeedText;
			}
		}

		// Format with about 2 significant digits, for example: 0.25 Hz, 1.5 Hz, 12 Hz, 120 Hz, 1.2 kHz
		public static string FormatFrequency(double hertz)
		{
			string unit = "Hz";
			if (hertz >= 999.5)
			{
				hertz /= 1000;
				unit = "kHz";
			}

			double digit = Math.Pow(10, Math.Floor(Math.Log10(Math.Max(hertz, 0.01))) - 1);
			return (Math.Round(hertz / digit) * digit).ToString("0.###", CultureInfo.InvariantCulture) + " " + unit;
		}
		public SimChip rootSimChip => RootChip.SimChip;

		public Project(ProjectDescription description, ChipLibrary chipLibrary)
		{
			ActiveProject = this;
			this.description = description;
			this.chipLibrary = chipLibrary;
			SearchPopup.ClearRecentChips();
		}

		public void Update()
		{
			HandleProjectInput();
			controller.UpdatePressedButton();

			if (UIDrawer.ActiveMenu is UIDrawer.MenuType.None or UIDrawer.MenuType.BottomBarMenuPopup)
			{
				controller.Update();

				bool isBusy = controller.IsPlacingOrMovingElementOrCreatingWire || InputHelper.IsMouseHeld(MouseButton.Left) || UIDrawer.ActiveMenu != UIDrawer.MenuType.None;
				if (CanEditViewedChip && !isBusy) ViewedChip.UndoController.RecordPropertyChanges();
			}

			if (UIDrawer.ActiveMenu == UIDrawer.MenuType.None)
			{
				Simulator.UpdateKeyboardInputFromMainThread();
			}

			inputPins = RootChip.GetInputPins();
			mainThreadFrameCount++;
			UpdateIsTooSlow();

			if (Time.unscaledTime > nextUnsavedWorkCheckTime && !controller.IsMovingElementOrWire)
			{
				nextUnsavedWorkCheckTime = Time.unscaledTime + WriteUnsavedWorkInterval;
				UpdateUnsavedWork(false);
			}

			if (Time.unscaledTime > nextUnsavedMarksUpdateTime)
			{
				nextUnsavedMarksUpdateTime = Time.unscaledTime + UpdateUnsavedMarksInterval;
				foreach (ChipTab tab in AllTabs) tab.HasUnsavedMark = tab.EditedChips.Any(c => c.HasUnsavedContent);
			}

			if (debug_runSimMainThread)
			{
				Debug_RunMainThreadSimStep();
			}
		}

		public void StartSimulation()
		{
			if (debug_runSimMainThread)
			{
				Debug.Log("Simulation will run on main thread");
				return;
			}

			simThreadActive = true;
			simThread = new Thread(SimThread)
			{
				Priority = System.Threading.ThreadPriority.Highest,
				Name = "DLS_SimThread",
				IsBackground = true
			};
			simThread.Start();
		}

		public void EnterViewMode(SubChipInstance subchip)
		{
			if (chipLibrary.TryGetChipDescription(subchip.Description.Name, out ChipDescription description))
			{
				SimChip simChipToView = ViewedChip.SimChip.GetSubChipFromID(subchip.ID);

				DevChipInstance viewChip = DevChipInstance.LoadFromDescriptionTest(description, chipLibrary).devChip;
				viewChip.SetSimChip(simChipToView);
				viewChip.PartID = subchip.ID;
				viewChip.CanEdit = false;
				viewChip.NotifyNothingUnsaved();

				controller.CancelEverything();
				chipViewStack.Push(viewChip);
				UpdateViewedChipsString();
			}
		}

		// Allow the chip that the player is looking inside of to be changed, while it keeps running with its inputs coming from the outer chip.
		// Until it's saved, this only affects this particular one.
		public void StartEditingViewedChip()
		{
			if (CanEditViewedChip) return;

			controller.CancelEverything();
			Simulator.ReleaseHeldInputs(ViewedChip.SimChip);
			ViewedChip.CanEdit = true;
			ViewedChip.UndoController.RecordPropertyChanges();
			UpdateViewedChipsString();
		}

		// Save the viewed chip without changing its name or appearance
		public void SaveViewedChip() => SaveFromDescription(DescriptionCreator.CreateChipDescription(ViewedChip));

		// Note: if the viewed chip has any unsaved changes, these are thrown away
		public void ReturnToPreviousViewedChip()
		{
			if (!IsLookingInside) return;

			Toast.Reset(); // (any message was about the chip that's being left)
			controller.CancelEverything();
			bool hasChanged = CanEditViewedChip && ViewedChip.HasUnsavedContent;
			Simulator.ReleaseHeldInputs(ViewedChip.SimChip); // (inputs that were held while looking inside of it go back to the outer chip)
			chipViewStack.Pop();
			if (hasChanged) WhileSimulationWaits(activeTab.RebuildSimulation);
			UpdateViewedChipsString();
		}

		// Do something that the simulation thread mustn't interfere with
		void WhileSimulationWaits(Action action)
		{
			const int maxWaitMs = 60000; // (just in case that something has gone wrong)
			Stopwatch timer = Stopwatch.StartNew();
			simThreadShouldWait = true;
			while (simThreadActive && simThread.IsAlive && !simThreadIsWaiting && timer.ElapsedMilliseconds < maxWaitMs) Thread.Yield();

			try
			{
				Simulator.ApplyModifications();
				Simulator.UpdatePinStates();
				action();
			}
			finally
			{
				inputPins = RootChip.GetInputPins();
				simThreadShouldWait = false;
				timer.Restart();
				while (simThreadActive && simThread.IsAlive && simThreadIsWaiting && timer.ElapsedMilliseconds < maxWaitMs) Thread.Yield();
			}
		}

		public bool AlwaysDrawDevPinLabels => AlwaysDrawPinNames(description.Prefs_MainPinLabelsDisplayMode);
		public bool AlwaysDrawSubChipPinNames => AlwaysDrawPinNames(description.Prefs_ChipPinNamesDisplayMode);

		bool AlwaysDrawPinNames(int prefIndex) => prefIndex == PreferencesMenu.DisplayMode_Always || (prefIndex == PreferencesMenu.DisplayMode_TabToggle && PinNameDisplayIsTabToggledOn);

		void UpdateIsTooSlow()
		{
			bool isSlow = !simPaused && simAvgTicksPerSec > 0 && simAvgTicksPerSec < targetTicksPerSecond * 0.9;
			bool speedChanged = targetTicksPerSecond != targetTicksPerSecondOld;
			targetTicksPerSecondOld = targetTicksPerSecond;
			if (!isSlow || speedChanged || Time.time < lastTimeNotTooSlow) lastTimeNotTooSlow = Time.time;

			// The measured speed is an average, so it needs some time to catch up after starting or changing the speed
			IsTooSlowForTargetSpeed = Time.time - lastTimeNotTooSlow > SimulationPerformanceTimeWindowSec;
		}

		public void TogglePaused()
		{
			description.Prefs_SimPaused = !description.Prefs_SimPaused;
			SaveCurrentProjectDescription();
		}

		// Run a single step of the simulation, and stay paused after that
		public void AdvanceStep()
		{
			if (!simPaused) TogglePaused();
			Interlocked.Increment(ref pendingSteps);
		}

		// Run until right before the next tick of the clock, and stay paused after that
		public void AdvanceClockTick()
		{
			if (!simPaused) TogglePaused();
			Interlocked.Increment(ref pendingClockTicks);
		}

		void HandleProjectInput()
		{
			if (UIDrawer.ActiveMenu is UIDrawer.MenuType.None)
			{
				if (KeyboardShortcuts.SimNextStepShortcutTriggered) AdvanceStep();
				if (KeyboardShortcuts.SimNextClockTickShortcutTriggered) AdvanceClockTick();
				if (KeyboardShortcuts.HelpShortcutTriggered) UIDrawer.SetActiveMenu(UIDrawer.MenuType.Help);

				if (KeyboardShortcuts.NextTabShortcutTriggered) SwitchToNeighbouringTab(1);
				if (KeyboardShortcuts.PreviousTabShortcutTriggered) SwitchToNeighbouringTab(-1);
				if (KeyboardShortcuts.CloseTabShortcutTriggered && !IsOnPage) TabBar.CloseTab(this, activeTab); // (an opened chip is left with BACK)

				if (KeyboardShortcuts.TogglePinNamesShortcutTriggered)
				{
					PinNameDisplayIsTabToggledOn = !PinNameDisplayIsTabToggledOn;
				}
			}


			PreferencesMenu.HandleKeyboardShortcuts();
		}

		void UpdateViewedChipsString()
		{
			string action = CanEditViewedChip ? "Editing: " : "Looking inside: ";
			viewedChipsString = IsLookingInside ? action + string.Join(" \u203a ", activeTab.Chips.Skip(1).Select(c => c.ChipName)) : string.Empty;
		}


		// Optionally, a folder can be specified for the chip to be put in (not supported when renaming)
		public void SaveFromDescription(ChipDescription saveChipDescription, SaveMode saveMode = SaveMode.Normal, ChipCollection folder = null)
		{
			string nameBefore = saveMode == SaveMode.SaveAs ? null : ViewedChip.LastSavedDescription?.Name;
			DrawAsGateIfItIsOne(saveChipDescription, saveMode == SaveMode.SaveAs ? null : ViewedChip.LastSavedDescription);

			// If this chip hasn't been saved before, it can't have been used anyway so no need to update anything
			// (same thing if saving a new version of it)
			if (ViewedChip.LastSavedDescription != null && saveMode != SaveMode.SaveAs)
			{
				UpdateAndSaveAffectedChips(GetSavedVersion(ViewedChip), saveChipDescription, false);
			}

			if (saveMode is SaveMode.Rename)
			{
				string nameOld = ViewedChip.LastSavedDescription.Name;
				Saver.KeepOlderSavesOfRenamedChip(nameOld, saveChipDescription.Name, description.ProjectName);
				Saver.DeleteChip(nameOld, description.ProjectName, false);
				Saver.SaveChip(saveChipDescription, description.ProjectName);
				chipLibrary.NotifyChipRenamed(saveChipDescription, nameOld);
				RenameStarred(saveChipDescription.Name, nameOld, false, false);
				RecentPartsRing.NotifyChipRenamed(this, nameOld, saveChipDescription.Name);
				EnsureChipRenamedInCollections(nameOld, saveChipDescription.Name);
				UpdateAndSaveProjectDescription();
			}
			else
			{
				Saver.SaveChip(saveChipDescription, description.ProjectName);

				chipLibrary.NotifyChipSaved(saveChipDescription);
				bool isNewChip = !ChipHasBeenSavedBefore || saveMode is SaveMode.SaveAs;

				if (folder != null)
				{
					if (CollectionHelper.FindCollectionWithChip(description.ChipCollections, saveChipDescription.Name) != folder)
					{
						EnsureChipRemovedFromCollections(saveChipDescription.Name);
						folder.Chips.Add(saveChipDescription.Name);
					}

					UpdateAndSaveProjectDescription();
				}
				// New chips are automatically starred (unless they've been put in a specific folder, since they can be found there)
				else if (isNewChip)
				{
					SetStarred(saveChipDescription.Name, true, false, false);
					UpdateAndSaveProjectDescription();
				}
			}

			// Notify the chip itself that it has been saved
			ViewedChip.NotifySaved(saveChipDescription);
			ViewedChip.NotifyNothingUnsaved();
			SearchPopup.AddRecentChip(saveChipDescription.Name);
			CameraController.NotifyChipNameChanged(saveChipDescription.Name);

			if (saveMode == SaveMode.SaveAs && IsLookingInside) ReplacePartWithViewedChip();
			UpdateOpenChips(nameBefore, saveChipDescription.Name);
			UpdateViewedChipsString();
			UpdateUnsavedWork(false);
			SelfTest.RetestAll(chipLibrary); // (chips with answers may be affected by this one)
		}

		// A chip has been saved as a new one while the player was looking inside of it, so use the new one at that place
		void ReplacePartWithViewedChip()
		{
			DevChipInstance chip = ViewedChip;
			DevChipInstance outerChip = activeTab.GetParent(chip);
			if (!outerChip.TryGetSubChipByID(chip.PartID, out SubChipInstance part)) return;

			outerChip.CanEdit = true;
			chip.PartID = outerChip.UndoController.ReplaceSubChip(part, chip.LastSavedDescription);
			controller.CancelEverything();
			activeTab.NeedsNewSimulation = true;
		}

		// Bring all open chips up to date after a chip has been saved (nameBefore is null if it's new)
		void UpdateOpenChips(string nameBefore, string name)
		{
			DevChipInstance savedChip = ViewedChip;

			foreach (ChipTab tab in AllTabs)
			{
				foreach (DevChipInstance chip in tab.Chips.ToArray())
				{
					// Show the new version if the same chip is open somewhere else (unless there are unsaved changes, in which case these are kept)
					if (chip != savedChip && nameBefore != null && chip.LastSavedDescription?.NameMatch(nameBefore) == true)
					{
						if (chip.CanEdit && chip.HasUnsavedContent)
						{
							chip.LastSavedDescription = savedChip.LastSavedDescription;
							Toast.Show($"{name} still has other unsaved changes in a different tab");
						}
						else chip.UpdateTo(savedChip.LastSavedDescription);

						tab.NeedsNewSimulation = true;
					}

					chip.UpdateParts(nameBefore, name);

					// The outer chip may have been saved again, since a pin that was connected no longer exists
					if (chip != savedChip && chip.LastSavedDescription != null && chipLibrary.TryGetChipDescription(chip.ChipName, out ChipDescription latest)) chip.LastSavedDescription = latest;
				}

				RemoveMissingChips(tab);
				tab.NeedsNewSimulation |= tab.IsLookingInside || ChipContainsSubChipDirectly(tab.RootChip, name) || ChipContainsSubchipIndirectly(tab.RootChip, name);
			}

			if (activeTab.NeedsNewSimulation) WhileSimulationWaits(activeTab.RebuildSimulation);
		}

		// Chips that were changed and saved by something other than editing them (SWITCH ALL): show the new versions wherever they're open
		public void NotifyChipsSavedElsewhere(ICollection<ChipDescription> saved)
		{
			foreach (ChipTab tab in AllTabs)
			{
				foreach (DevChipInstance chip in tab.Chips.ToArray())
				{
					ChipDescription latest = saved.FirstOrDefault(d => chip.LastSavedDescription?.NameMatch(d.Name) == true);
					if (latest == null) continue;

					if (chip.CanEdit && chip.HasUnsavedContent) chip.LastSavedDescription = latest;
					else chip.UpdateTo(latest);
					tab.NeedsNewSimulation = true;
				}

				RemoveMissingChips(tab);
				tab.NeedsNewSimulation |= saved.Any(d => ChipContainsSubChipDirectly(tab.RootChip, d.Name) || ChipContainsSubchipIndirectly(tab.RootChip, d.Name));
			}

			if (activeTab.NeedsNewSimulation) WhileSimulationWaits(activeTab.RebuildSimulation);
		}

		// Stop looking inside of chips that aren't there anymore
		static void RemoveMissingChips(ChipTab tab)
		{
			foreach (DevChipInstance chip in tab.Chips.Skip(1).ToArray())
			{
				if (tab.GetParent(chip)?.TryGetSubChipByID(chip.PartID, out _) == false) tab.Leave(chip);
			}
		}

		// Save a chip that was created in some other way than by editing it
		public void AddNewChipToLibrary(ChipDescription chip)
		{
			Saver.SaveChip(chip, description.ProjectName);
			chipLibrary.NotifyChipSaved(chip);
			SetStarred(chip.Name, true, false, false);
			UpdateAndSaveProjectDescription();
			SearchPopup.AddRecentChip(chip.Name);
			SelfTest.RetestAll(chipLibrary);
		}

		// Change the name of a pin on a chip that has already been saved, and update everything that is currently displaying it.
		// The chip is enlarged if the name doesn't fit (but will never be smaller than the given size). Note: the chip still needs to be written to its save file afterwards.
		public void RenamePinOfSavedChip(ChipDescription chip, int pinID, string newName, Vector2 minSize)
		{
			Rename(chip);

			foreach (DevChipInstance devChip in AllTabs.SelectMany(t => t.Chips))
			{
				// Chip is open for editing (or viewing)
				if (devChip.LastSavedDescription != null && devChip.LastSavedDescription.NameMatch(chip.Name))
				{
					if (devChip.LastSavedDescription != chip) Rename(devChip.LastSavedDescription);

					foreach (DevPinInstance devPin in devChip.Elements.OfType<DevPinInstance>())
					{
						if (devPin.ID == pinID) devPin.Pin.Name = newName;
					}
				}

				// Chip has been placed inside of the open chip
				foreach (SubChipInstance subChip in devChip.GetSubchips())
				{
					if (!subChip.Description.NameMatch(chip.Name)) continue;
					if (subChip.OriginalDescription != chip) Rename(subChip.OriginalDescription);
					subChip.UpdatePinLayout();
				}
			}

			void Rename(ChipDescription desc)
			{
				RenamePin(desc.InputPins);
				RenamePin(desc.OutputPins);

				if (chipLibrary.IsBuiltinChip(desc.Name)) BuiltinLabelHelper.UpdateAppearance(desc);
				else desc.Size = Vector2.Max(minSize, PinLayoutHelper.CalculateMinChipSize(desc));
			}

			void RenamePin(PinDescription[] pins)
			{
				for (int i = 0; i < pins.Length; i++)
				{
					if (pins[i].ID == pinID) pins[i].Name = newName;
				}
			}
		}

		public bool ActiveChipHasUnsavedChanges() => HasUnsavedChanges(ViewedChip);

		// All open chips with changes that would be lost if the project was closed now
		public DevChipInstance[] GetUnsavedChips() => AllTabs.SelectMany(GetUnsavedChips).ToArray();

		public DevChipInstance[] GetUnsavedChips(ChipTab tab) => tab.EditedChips.Where(HasUnsavedChanges).ToArray();

		public bool HasUnsavedChanges(DevChipInstance chip)
		{
			// If chip has no last saved description, then has unsaved changes if any elements have been placed inside it
			if (chip.LastSavedDescription == null)
			{
				return chip.Elements.Count > 0;
			}

			ChipDescription saved = GetSavedVersion(chip);
			ChipDescription current = DescriptionCreator.CreateChipDescription(chip);
			if (!Saver.HasUnsavedChanges(saved, current)) return false;

			// If a chip that's used inside this one has changed size (since its pins were labelled for example), then the points where wires are joined
			// together may have shifted slightly. That isn't something the player did to this chip, so compare with how the saved version looks now.
			(DevChipInstance lastSaved, bool anyElementFailedToLoad) = DevChipInstance.LoadFromDescriptionTest(Saver.CloneChipDescription(saved), chipLibrary);
			return anyElementFailedToLoad || Saver.HasUnsavedChanges(DescriptionCreator.CreateChipDescription(lastSaved), current);
		}

		// If an older save (or recovered work) has been opened, then the last saved description of the chip isn't the same as what is actually saved at the moment
		ChipDescription GetSavedVersion(DevChipInstance chip)
		{
			ChipDescription lastSaved = chip.LastSavedDescription;
			return chipLibrary.TryGetChipDescription(lastSaved.Name, out ChipDescription saved) ? saved : lastSaved;
		}

		// Open the given version of a chip for editing, without replacing what is currently saved.
		// If the chip is already open then this version is shown there instead (and unsaved changes are thrown away).
		public void OpenAsUnsaved(ChipDescription chip, bool isNewChip)
		{
			UpgradeHelper.ApplyVersionChanges(new[] { chip }, chipLibrary.allChips.ToArray());
			(DevChipInstance devChip, _) = DevChipInstance.LoadFromDescriptionTest(chip, chipLibrary);

			// Chips may have been changed since this version was made, in such a way that the chip would now end up inside of itself
			if (chip.SubChips.Any(s => !devChip.CanAddSubchip(s.Name)))
			{
				chip.SubChips = chip.SubChips.Where(s => devChip.CanAddSubchip(s.Name)).ToArray();
				(devChip, _) = DevChipInstance.LoadFromDescriptionTest(chip, chipLibrary);
			}

			if (isNewChip)
			{
				devChip.LastSavedDescription = null;
				devChip.AllParentChipNames.Clear();
			}

			devChip.SetSimChip(Simulator.BuildSimChip(DescriptionCreator.CreateChipDescription(devChip), chipLibrary));
			ChipTab openTab = isNewChip ? null : FindTab(chip.Name);
			if (openTab != null) ActivateTab(openTab);
			SetNewActiveDevChip(devChip, openTab == null);

			devChip.SavedContentHash = 0; // everything counts as unsaved
			UpdateUnsavedWork(false);
		}

		// If the game was closed before the player had saved their changes, offer to bring those back
		public void OfferUnsavedWork()
		{
			UnsavedWorkDescription unsavedWork = UnsavedWork.Load(description.ProjectName);
			if (unsavedWork == null) return;

			// Chips which have been saved in the meantime don't matter anymore
			UnsavedWorkDescription[] unsavedChips = (unsavedWork.Others ?? Array.Empty<UnsavedWorkDescription>()).Prepend(unsavedWork).Where(IsUnsaved).ToArray();

			if (unsavedChips.Length == 0) UnsavedWork.Delete(description.ProjectName);
			else RecoveryMenu.Open(unsavedChips);

			bool IsUnsaved(UnsavedWorkDescription chip) => !chipLibrary.TryGetChipDescription(chip.ChipName ?? string.Empty, out ChipDescription saved) || Saver.HasUnsavedChanges(saved, chip.Chip);
		}

		// Write unsaved changes to file (if there are any), so that they can be recovered if the game closes unexpectedly
		void UpdateUnsavedWork(bool waitUntilDone)
		{
			if (UIDrawer.ActiveMenu == UIDrawer.MenuType.Recovery) return; // player hasn't decided yet what to do with what's in the file

			// The chip that the player is looking at comes first
			DevChipInstance[] unsavedChips = AllTabs.OrderBy(t => t != activeTab).SelectMany(t => t.EditedChips.Reverse()).Where(c => c.HasUnsavedContent).ToArray();

			long contentHash = 17;
			foreach (DevChipInstance chip in unsavedChips) contentHash = contentHash * 31 + ChipContentHash.Calculate(chip);

			if (unsavedChips.Length == 0) DeleteUnsavedWork();
			else if (contentHash != unsavedWorkContentHash || !hasWrittenUnsavedWork)
			{
				UnsavedWork.Write(unsavedChips.Select(c => (DescriptionCreator.CreateChipDescription(c), c.ChipName)).ToArray(), description.ProjectName, waitUntilDone);
				unsavedWorkContentHash = contentHash;
				hasWrittenUnsavedWork = true;
			}
		}

		// Would the given chip end up inside of itself if it was placed in the target chip? This only looks at chips that are open and haven't been saved yet.
		public bool WillContainChip(string chipName, DevChipInstance target)
		{
			if (tabs.Count + pages.Count < 2 && activeTab?.IsLookingInside != true) return false;

			if (futureParentsFrame != Time.frameCount || futureParentsTarget != target)
			{
				futureParentsFrame = Time.frameCount;
				futureParentsTarget = target;
				futureParents = FindFutureParents(target);
			}

			return futureParents.Contains(chipName);
		}

		HashSet<string> FindFutureParents(DevChipInstance target)
		{
			HashSet<string> parents = new(target.AllParentChipNames, ChipDescription.NameComparer);
			if (target.LastSavedDescription == null) return parents; // can't have been placed anywhere yet
			bool hasFoundMore;

			do
			{
				hasFoundMore = false;

				foreach (DevChipInstance chip in AllTabs.SelectMany(t => t.EditedChips))
				{
					if (chip == target || chip.LastSavedDescription == null || parents.Contains(chip.ChipName)) continue;
					if (!chip.GetSubchips().Any(s => s.Description.NameMatch(target.ChipName) || parents.Contains(s.Description.Name))) continue;

					parents.Add(chip.ChipName);
					parents.UnionWith(chip.AllParentChipNames);
					hasFoundMore = true;
				}
			} while (hasFoundMore);

			return parents;
		}

		void DeleteUnsavedWork()
		{
			if (hasWrittenUnsavedWork) UnsavedWork.Delete(description.ProjectName);
			hasWrittenUnsavedWork = false;
		}

		// Open the chips that were open when the project was closed
		public void OpenChipsFromLastTime()
		{
			string activeChipName = null;

			foreach (OpenChip chip in description.OpenChips?.ToArray() ?? Array.Empty<OpenChip>())
			{
				if (string.IsNullOrEmpty(chip.Name) || !chipLibrary.HasChip(chip.Name) || chipLibrary.IsBuiltinChip(chip.Name) || FindTab(chip.Name) != null) continue;

				LoadDevChipOrCreateNewIfDoesntExist(chip.Name, true);
				if (chip.ViewSize > 0) CameraController.SetLastView(chip.Name, new Vector2(chip.ViewX, chip.ViewY), chip.ViewSize);
				if (chip.IsActive) activeChipName = chip.Name;
			}

			if (tabs.Count == 0) CreateBlankDevChip();
			else if (activeChipName != null) ActivateTab(FindTab(activeChipName));
		}

		List<OpenChip> GetOpenChips()
		{
			List<OpenChip> openChips = new();

			foreach (ChipTab tab in tabs)
			{
				if (tab.RootChip.LastSavedDescription == null) continue;

				CameraController.ViewState view = CameraController.GetLastView(tab.RootChip.ChipName);
				openChips.Add(new OpenChip
				{
					Name = tab.RootChip.ChipName,
					IsActive = tab == activeTab,
					ViewX = view?.Pos.x ?? 0,
					ViewY = view?.Pos.y ?? 0,
					ViewSize = view?.OrthoSize ?? 0
				});
			}

			return openChips.Count == 0 ? null : openChips;
		}

		// Get the tab where the given chip is open (null if there isn't one)
		public ChipTab FindTab(string chipName) => tabs.Find(t => ChipDescription.NameMatch(t.RootChip.ChipName, chipName));

		// Go to the tab where the given chip is open, or open it in a new one
		public void OpenInTab(string chipName)
		{
			if (IsOnPage) return;
			ChipTab tab = FindTab(chipName);

			if (tab != null)
			{
				ActivateTab(tab);
				if (!tab.EditedChips.Skip(1).Any(HasUnsavedChanges)) ReturnToOpenedChip();
				return;
			}

			// The chip might be getting edited inside of another one
			tab = tabs.Find(t => t.EditedChips.Any(c => ChipDescription.NameMatch(c.ChipName, chipName)));

			if (tab != null) ActivateTab(tab);
			else LoadDevChipOrCreateNewIfDoesntExist(chipName, true);
		}

		void ReturnToOpenedChip()
		{
			while (IsLookingInside) ReturnToPreviousViewedChip();
		}

		public void OpenBlankChipInTab()
		{
			if (IsOnPage) return;
			ChipTab emptyTab = tabs.Find(t => t.IsEmpty);
			if (emptyTab != null) ActivateTab(emptyTab);
			else CreateBlankDevChip(true);
		}

		public void ActivateTab(ChipTab tab)
		{
			if (tab == activeTab || IsOnPage) return; // (on an opened chip's page, there are no tabs to go to: BACK first)
			SwitchTo(tab);
		}

		void SwitchTo(ChipTab tab, Action whileSimulationWaits = null)
		{
			controller?.CancelEverything();
			WhileSimulationWaits(() =>
			{
				whileSimulationWaits?.Invoke();
				activeTab = tab;
				if (tab.NeedsNewSimulation) tab.RebuildSimulation();
			});
			UpdateViewedChipsString();

			// What's recorded and when to stop refer to the pins of one chip
			DLS.Graphics.StopConditions.ShowConditionsOf(tab);
			SimWatch.Clear();
		}

		// ---- Opened chips ----

		// OPEN: the chip on a page of its own, in VIEW. It starts as a copy of the part at this moment (its inputs and what it remembers), then runs by itself; the board waits.
		public void OpenPage(SubChipInstance part)
		{
			if (part == null || !chipLibrary.TryGetChipDescription(part.Description.Name, out ChipDescription description) || chipLibrary.IsBuiltinChip(description.Name)) return;

			Toast.Reset();
			(DevChipInstance chip, _) = DevChipInstance.LoadFromDescriptionTest(description, chipLibrary);
			chip.SetSimChip(Simulator.BuildSimChip(chip.LastSavedDescription ?? description, chipLibrary));
			chip.CanEdit = false;
			chip.NotifyNothingUnsaved();
			chip.UndoController.RecordPropertyChanges();

			ChipTab page = new(this, chip) { OpenedFrom = activeTab };
			SimChip source = ViewedChip.SimChip.GetSubChipFromID(part.ID);
			pages.Add(page);

			SwitchTo(page, () =>
			{
				if (source == null) return;
				chip.SimChip.CopyStateFrom(source);
				Simulator.ReleaseHeldInputs(chip.SimChip); // (held inputs belong to the board)

				foreach (DevPinInstance input in chip.GetInputPins())
				{
					SimPin from = source.InputPins.FirstOrDefault(p => p.ID == input.ID);
					if (from != null) input.Pin.PlayerInputState = from.State;
				}
			});
		}

		// Go back to what the page was opened from. Note: unsaved changes on the page are thrown away
		public void LeavePage()
		{
			if (!IsOnPage) return;

			Toast.Reset();
			ChipTab page = pages[pages.Count - 1];
			pages.RemoveAt(pages.Count - 1);
			SwitchTo(page.OpenedFrom);
			UpdateUnsavedWork(false);
		}

		// BACK on a page (asks about unsaved changes first)
		public void GoBackFromPage()
		{
			if (!IsOnPage) return;
			while (IsLookingInside) ReturnToPreviousViewedChip();

			DevChipInstance chip = activeTab.RootChip;
			if (chip.CanEdit && HasUnsavedChanges(chip)) UnsavedChangesPopup.OpenPopup(UnsavedChangesPopup.DescribeUnsavedChips(new[] { chip }), () => SaveOpenedChip(LeavePage), LeavePage);
			else LeavePage();
		}

		// VIEW or EDIT on a page. Going back to VIEW with unsaved changes asks first (DON'T SAVE puts the chip back as it was saved)
		public void SetPageEditing(bool edit)
		{
			if (!IsOnPage) return;
			DevChipInstance chip = activeTab.RootChip;
			if (edit == chip.CanEdit) return;
			while (IsLookingInside) ReturnToPreviousViewedChip();
			controller.CancelEverything();

			if (edit)
			{
				chip.CanEdit = true;
				chip.UndoController.RecordPropertyChanges();
				UpdateViewedChipsString();

				string name = chip.ChipName;
				int uses = chipLibrary.GetDirectParentChips(name).Length;
				bool changedElsewhere = AllTabs.Where(t => t != activeTab).SelectMany(t => t.EditedChips).Any(c => ChipDescription.NameMatch(c.ChipName, name) && c.HasUnsavedContent);
				Toast.Show(changedElsewhere ? $"{name} already has other unsaved changes in a different tab" : $"Saving will change every {name} (it's used in {uses} chip{(uses == 1 ? "" : "s")})");
				return;
			}

			if (HasUnsavedChanges(chip))
			{
				UnsavedChangesPopup.OpenPopup(UnsavedChangesPopup.DescribeUnsavedChips(new[] { chip }), () => SaveOpenedChip(() => SetPageEditing(false)), () =>
				{
					WhileSimulationWaits(() =>
					{
						chip.UpdateTo(chip.LastSavedDescription);
						activeTab.RebuildSimulation();
					});
					chip.NotifyNothingUnsaved();
					SetPageEditing(false);
				});
				return;
			}

			Toast.Reset();
			chip.CanEdit = false;
			UpdateViewedChipsString();
		}

		// SAVE on a page: when the change reaches the chips it's used in, a notice says what and where first (CONTINUE or CANCEL). Either way, the page stays in EDIT.
		public void SaveOpenedChip(Action afterSaving = null)
		{
			if (!IsOnPage || !activeTab.RootChip.CanEdit) return;
			while (IsLookingInside) ReturnToPreviousViewedChip();

			DevChipInstance chip = activeTab.RootChip;
			ChipDescription after = DescriptionCreator.CreateChipDescription(chip);
			List<string> effects = SaveEffects.Describe(this, chip.LastSavedDescription, after);

			if (effects.Count == 0) SaveNow();
			else SaveNoticeMenu.Open(effects, SaveNow);

			void SaveNow()
			{
				SaveFromDescription(DescriptionCreator.CreateChipDescription(chip));
				afterSaving?.Invoke();
			}
		}

		void SwitchToNeighbouringTab(int offset)
		{
			if (IsOnPage) return;
			ActivateTab(tabs[(tabs.IndexOf(activeTab) + offset + tabs.Count) % tabs.Count]);
		}

		// Note: unsaved changes are thrown away
		public void CloseTab(ChipTab tab)
		{
			if (IsOnPage) return;
			if (tabs.Count == 1)
			{
				CreateBlankDevChip();
				return;
			}

			int index = tabs.IndexOf(tab);
			if (tab == activeTab) ActivateTab(tabs[index + 1 < tabs.Count ? index + 1 : index - 1]);
			tabs.Remove(tab);
			UpdateUnsavedWork(false);
		}

		// Note: unless a new tab is used, the chip that's currently open is closed (and its unsaved changes are thrown away)
		public void CreateBlankDevChip(bool inNewTab = false)
		{
			if (IsOnPage) return;
			DevChipInstance devChip = new();
			devChip.SetSimChip(new SimChip());
			SetNewActiveDevChip(devChip, inNewTab);
		}

		public void LoadDevChipOrCreateNewIfDoesntExist(string chipName, bool inNewTab = false)
		{
			if (IsOnPage) return;
			if (chipLibrary.TryGetChipDescription(chipName, out ChipDescription description))
			{
				(DevChipInstance devChip, bool anyElementFailedToLoad) = DevChipInstance.LoadFromDescriptionTest(description, chipLibrary);

				// If any element (subchip, wire) failed to load, then save the updated description right away so that we have the correct version
				if (anyElementFailedToLoad)
				{
					ChipDescription descNew = DescriptionCreator.CreateChipDescription(devChip);
					devChip.SetSimChip(Simulator.BuildSimChip(descNew, chipLibrary));
					SetNewActiveDevChip(devChip, inNewTab); // needs to be set before saving
					SaveFromDescription(descNew);
					return;
				}

				SimChip simChip = Simulator.BuildSimChip(devChip.LastSavedDescription, chipLibrary);
				devChip.SetSimChip(simChip);
				SetNewActiveDevChip(devChip, inNewTab);
			}
			else
			{
				CreateBlankDevChip(inNewTab);
			}
		}

		void SetNewActiveDevChip(DevChipInstance devChip, bool inNewTab)
		{
			controller?.CancelEverything();
			ChipTab tab = new(this, devChip);
			devChip.NotifyNothingUnsaved();
			devChip.UndoController.RecordPropertyChanges();

			int index = tabs.IndexOf(activeTab);
			if (index == -1) tabs.Add(tab);
			else if (inNewTab && !activeTab.IsEmpty) tabs.Insert(index + 1, tab);
			else tabs[index] = tab;

			ActivateTab(tab);
			UpdateUnsavedWork(false);

			if (devChip.LastSavedDescription != null)
			{
				SearchPopup.AddRecentChip(devChip.LastSavedDescription.Name);
			}
		}

		// Key chip has been bound to a different key, so simulation must be updated
		public void NotifyKeyChipBindingChanged(SubChipInstance keyChip, char newKey)
		{
			SimChip simChip = ViewedSimChip.GetSubChipFromID(keyChip.ID);
			simChip.InternalState[0] = newKey;
			keyChip.SetKeyChipActivationChar(newKey);
		}

		// Does pressing this key have an effect on the circuit that's currently running? (including any KEY chips that are inside of other chips)
		public bool IsKeyUsedByCircuit(char key)
		{
			return rootSimChip != null && IsUsedBy(rootSimChip);

			bool IsUsedBy(SimChip chip)
			{
				if (chip.ChipType == ChipType.Key) return char.ToUpperInvariant((char)chip.InternalState[0]) == key;
				foreach (SimChip subChip in chip.SubChips)
				{
					if (IsUsedBy(subChip)) return true;
				}

				return false;
			}
		}

		// Chip's pulse width has been changed, so simulation must be updated
		public void NotifyPulseWidthChanged(SubChipInstance chip, uint widthNew)
		{
			SimChip simChip = ViewedSimChip.GetSubChipFromID(chip.ID);
			simChip.InternalState[0] = widthNew;
			Simulator.NotifyDataChanged();
			chip.InternalData[0] = widthNew;
		}

		// Clock has been given a speed of its own (or none if it's zero, see ClockSpeed)
		public void NotifyClockSpeedChanged(SubChipInstance chip, uint speedNew)
		{
			SimChip simChip = ViewedSimChip.GetSubChipFromID(chip.ID);
			simChip.InternalState[0] = speedNew;
			chip.InternalData[0] = speedNew;
		}

		// Rom has been edited, so simulation must be updated
		public void NotifyRomContentsEdited(SubChipInstance romChip)
		{
			SimChip simChip = ViewedSimChip.GetSubChipFromID(romChip.ID);
			simChip.UpdateInternalState(romChip.InternalData);
			Simulator.NotifyDataChanged();
		}

		// A program has been loaded into a ROM inside of a saved chip (like the MPU on a board): save that chip, and give the program to everything
		// that shows it. The simulation that's running takes the new rows straight away, without starting again.
		public void SaveRomInSavedChip(string holderName, int romID, uint[] rows, string source, string language, RowNote[] notes)
		{
			ChipDescription holder = chipLibrary.GetChipDescription(holderName);
			int index = Array.FindIndex(holder.SubChips, s => s.ID == romID);
			if (index < 0) return;
			SetProgram(ref holder.SubChips[index]);
			Saver.SaveChip(holder, description.ProjectName);
			chipLibrary.NotifyChipSaved(holder);

			foreach (ChipTab tab in AllTabs)
			{
				foreach (DevChipInstance chip in tab.Chips)
				{
					// The chip is open somewhere: the ROM in it gets the program too (without counting as a change)
					if (chip.LastSavedDescription?.NameMatch(holderName) != true) continue;
					if (chip.LastSavedDescription != holder)
					{
						int savedIndex = Array.FindIndex(chip.LastSavedDescription.SubChips, s => s.ID == romID);
						if (savedIndex >= 0) SetProgram(ref chip.LastSavedDescription.SubChips[savedIndex]);
					}

					if (chip.TryGetSubChipByID(romID, out SubChipInstance rom))
					{
						bool hadChanges = chip.HasUnsavedContent;
						Array.Copy(rows, rom.InternalData, Math.Min(rows.Length, rom.InternalData.Length));
						rom.ProgramSource = source;
						rom.ProgramLanguage = language;
						rom.RowNotes = notes;
						if (!hadChanges) chip.NotifyNothingUnsaved();
					}
				}

				if (tab != activeTab && (ChipContainsSubChipDirectly(tab.RootChip, holderName) || ChipContainsSubchipIndirectly(tab.RootChip, holderName) || tab.RootChip.ChipName == holderName)) tab.NeedsNewSimulation = true;
			}

			if (rootSimChip != null) WhileSimulationWaits(() => GiveRomsTheProgram(rootSimChip));
			UpdateUnsavedWork(false);
			SelfTest.RetestAll(chipLibrary);

			void SetProgram(ref SubChipDescription romDesc)
			{
				romDesc.InternalData = (uint[])rows.Clone();
				romDesc.ProgramSource = source;
				romDesc.ProgramLanguage = source == null ? null : language;
				romDesc.RowNotes = notes == null || notes.Length == 0 ? null : notes;
			}

			void GiveRomsTheProgram(SimChip simChip)
			{
				if (simChip.Description != null && simChip.Description.NameMatch(holderName))
				{
					(bool found, SimChip rom) = simChip.TryGetSubChipFromID(romID);
					if (found) rom.UpdateInternalState(rows);
				}

				foreach (SimChip sub in simChip.SubChips)
				{
					if (!sub.IsBuiltin) GiveRomsTheProgram(sub);
				}
			}
		}

		public void NotifyLEDColourChanged(SubChipInstance ledChip, uint colIndex)
		{
			SimChip simChip = ViewedSimChip.GetSubChipFromID(ledChip.ID);
			simChip.InternalState[0] = colIndex;
			ledChip.InternalData[0] = colIndex;
		}

		public void DeleteChip(string chipToDeleteName)
		{
			foreach (DevChipInstance chip in AllTabs.SelectMany(t => t.Chips))
			{
				// if the deleted chip has been placed in an open chip, clear its undo history as it may now be invalid
				// (Todo: maybe handle more gracefully...)
				if (ChipContainsSubChipDirectly(chip, chipToDeleteName)) chip.UndoController.Clear();
			}

			UpdateAndSaveAffectedChips(chipLibrary.GetChipDescription(chipToDeleteName), null, true);

			// Delete chip save file, remove from library, and update project description
			Saver.DeleteChip(chipToDeleteName, description.ProjectName);
			chipLibrary.RemoveChip(chipToDeleteName);
			RemoveStars(chipToDeleteName, false);
			EnsureChipRemovedFromCollections(chipToDeleteName);
			UpdateAndSaveProjectDescription();

			foreach (ChipTab tab in tabs.ToArray())
			{
				if (ChipDescription.NameMatch(tab.RootChip.ChipName, chipToDeleteName))
				{
					CloseTab(tab);
					continue;
				}

				// Remove any instances of the deleted chip from the open chips
				foreach (DevChipInstance chip in tab.Chips.ToArray())
				{
					if (ChipDescription.NameMatch(chip.ChipName, chipToDeleteName)) tab.Leave(chip);
					bool hadUnsavedChanges = chip.HasUnsavedContent;
					chip.DeleteSubchipsByName(chipToDeleteName);
					if (!hadUnsavedChanges) chip.NotifyNothingUnsaved();
				}

				// All other chips which contained the deleted chip have been saved without it
				foreach (DevChipInstance chip in tab.Chips)
				{
					chip.UpdateParts();
					if (chip.LastSavedDescription != null && chipLibrary.TryGetChipDescription(chip.ChipName, out ChipDescription latest)) chip.LastSavedDescription = latest;
				}

				tab.NeedsNewSimulation = true;
			}

			if (activeTab.NeedsNewSimulation) WhileSimulationWaits(activeTab.RebuildSimulation);
			UpdateViewedChipsString();
		}

		// Test if chip's subchips (or any of their subchips, etc...) contain the target subchip
		bool ChipContainsSubchipIndirectly(DevChipInstance devChip, string targetSubchip)
		{
			HashSet<string> visited = new(ChipDescription.NameComparer);

			foreach (IMoveable element in devChip.Elements)
			{
				if (element is SubChipInstance subchip && visited.Add(subchip.Description.Name))
				{
					if (ChipContainsSubchipDirectlyOrIndirectly(chipLibrary.GetChipDescription(subchip.Description.Name), targetSubchip))
					{
						return true;
					}
				}
			}

			return false;
		}

		// Test if chip (or any of its subchips, or the subchips' subchips, etc...) contain the target subchip
		bool ChipContainsSubchipDirectlyOrIndirectly(ChipDescription descRoot, string targetSubchip)
		{
			HashSet<string> visited = new(ChipDescription.NameComparer);
			bool found = false;
			SearchRecursive(descRoot);
			return found;

			void SearchRecursive(ChipDescription desc)
			{
				foreach (SubChipDescription sub in desc.SubChips)
				{
					if (found || ChipDescription.NameMatch(sub.Name, targetSubchip))
					{
						found = true;
						return;
					}

					ChipDescription subDescFull = chipLibrary.GetChipDescription(sub.Name);
					if (visited.Add(subDescFull.Name)) // Hasn't visited before
					{
						SearchRecursive(subDescFull);
					}
				}
			}
		}

		bool ChipContainsSubChipDirectly(DevChipInstance chip, string targetName)
		{
			foreach (IMoveable element in chip.Elements)
			{
				if (element is SubChipInstance s && ChipDescription.NameMatch(s.Description.Name, targetName))
				{
					return true;
				}
			}

			return false;
		}

		// Must be called prior to library being updated with the change
		// If deleting, new description can be left null
		void UpdateAndSaveAffectedChips(ChipDescription root_desc, ChipDescription root_descNew, bool willDelete)
		{
			// There a few ways in which chips other than the one currently being edited can be affected, and require resaving:
			// -- A chip is deleted from the library -> all chips that contain the deleted chip must be resaved with that chip and its connections removed
			// -- A chip is renamed -> all chips containing the renamed chip must be resaved with the new name applied
			// -- A chip is saved after removing an input/output pin -> all chips contained the edited chip must be resaved with affected connections removed


			ChipDescription[] affectedChips = chipLibrary.GetDirectParentChips(root_desc.Name);
			bool willRename = !willDelete && !ChipDescription.NameMatch(root_desc.Name, root_descNew.Name);

			HashSet<int> newDesc_AllDevPinIDs = new();
			if (!willDelete)
			{
				foreach (PinDescription p in root_descNew.InputPins) newDesc_AllDevPinIDs.Add(p.ID);
				foreach (PinDescription p in root_descNew.OutputPins) newDesc_AllDevPinIDs.Add(p.ID);
			}

			foreach (ChipDescription desc in affectedChips)
			{
				bool anyChanges = willDelete | willRename;


				(DevChipInstance devChip, bool anyElementFailedToLoad) = DevChipInstance.LoadFromDescriptionTest(desc, chipLibrary);

				anyChanges |= anyElementFailedToLoad;

				if (willDelete)
				{
					devChip.DeleteSubchipsByName(root_desc.Name);
				}
				else
				{
					// Detect deleted dev pins, and remove any connections to the corresponding subchip pins in the affected chip
					foreach (PinDescription p in root_desc.InputPins)
					{
						if (!newDesc_AllDevPinIDs.Contains(p.ID)) anyChanges |= devChip.DeleteWiresAttachedToPinOfSubChip(p.ID);
					}

					foreach (PinDescription p in root_desc.OutputPins)
					{
						if (!newDesc_AllDevPinIDs.Contains(p.ID)) anyChanges |= devChip.DeleteWiresAttachedToPinOfSubChip(p.ID);
					}
				}

				if (anyChanges)
				{
					ChipDescription updatedDesc = DescriptionCreator.CreateChipDescription(devChip);

					if (willRename)
					{
						for (int i = 0; i < updatedDesc.SubChips.Length; i++)
						{
							if (ChipDescription.NameMatch(updatedDesc.SubChips[i].Name, root_desc.Name))
							{
								updatedDesc.SubChips[i].Name = root_descNew.Name;
							}
						}
					}

					Saver.SaveChip(updatedDesc, this.description.ProjectName);
					chipLibrary.NotifyChipSaved(updatedDesc);
				}
			}
		}


		public void ToggleGridDisplay()
		{
			description.Prefs_GridDisplayMode = 1 - description.Prefs_GridDisplayMode;
		}

		public bool ShouldSnapToGrid => KeyboardShortcuts.SnapModeHeld || (description.Prefs_Snapping == 1 && ShowGrid) || description.Prefs_Snapping == 2;
		public bool ForceStraightWires => KeyboardShortcuts.StraightLineModeHeld || (description.Prefs_StraightWires == 1 && ShowGrid) || description.Prefs_StraightWires == 2;

		// Note: if the player hasn't been asked about unsaved changes (because the game window is being closed), then these will be offered the next time the project is opened
		public void NotifyExit(bool discardUnsavedChanges = false)
		{
			if (hasExited) return;
			hasExited = true;
			simThreadActive = false;
			SaveCurrentProjectDescription();

			if (discardUnsavedChanges) DeleteUnsavedWork();
			else
			{
				controller.CancelEverything();
				UpdateUnsavedWork(true);
			}
		}

		void SimThread()
		{
			const int performanceTimeWindowMs = (int)(SimulationPerformanceTimeWindowSec * 1000);
			Queue<long> tickCounterOverTimeWindow = new();
			int simLastMainThreadSyncFrame = -1;
			bool wasPaused = simPaused;

			Stopwatch stopwatch = new();
			Stopwatch stopwatchTotal = Stopwatch.StartNew();

			while (simThreadActive)
			{
				Simulator.ApplyModifications();

				if (simThreadShouldWait)
				{
					simThreadIsWaiting = true;
					while (simThreadShouldWait && simThreadActive) Thread.Sleep(1);
					simThreadIsWaiting = false;
					continue;
				}

				// ---- A new frame has been reached on main thread  ----
				if (mainThreadFrameCount > simLastMainThreadSyncFrame)
				{
					simLastMainThreadSyncFrame = mainThreadFrameCount;
					// Update graphical state from sim
					// Note: update graphical state even when paused so that subchips are automatically if viewed
					ViewedChip.UpdateStateFromSim(ViewedSimChip, IsLookingInside);

					// Log sim time
					if (debug_logSimTime)
					{
						double elapsedMs = stopwatchTotal.ElapsedTicks * (1000.0 / Stopwatch.Frequency);
						int frame = Simulator.simulationFrame;
						if (frame > 0) UnityEngine.Debug.Log($"Avg sim step time: {elapsedMs / frame} ms NumSteps: {frame} secs: {elapsedMs / 1000.0:0.00}");
					}
				}

				// Forget about steps that were still left to do when the player starts the simulation again
				bool isPaused = simPaused;
				if (wasPaused && !isPaused)
				{
					Interlocked.Exchange(ref pendingSteps, 0);
					Interlocked.Exchange(ref pendingClockTicks, 0);
				}

				wasPaused = isPaused;

				// REWIND: going back to an earlier step (which pauses)
				if (SimHistory.HasPending || SimHistory.PauseRequested)
				{
					Simulator.ApplyPendingRewind();
					isPaused = wasPaused = simPaused;
				}

				// If sim is paused, sleep a bit and then check again
				// Also handle advancing a single step or clock tick
				if (isPaused && pendingSteps <= 0 && pendingClockTicks <= 0)
				{
					Simulator.UpdateInPausedState();
					stopwatchTotal.Stop();
					Thread.Sleep(10);
					continue;
				}

				simPausedSingleStepCounter = isPaused ? simPausedSingleStepCounter + 1 : 0;

				double targetTickDurationMs = 1000.0 / targetTicksPerSecond;
				stopwatch.Restart();
				if (!stopwatchTotal.IsRunning) stopwatchTotal.Start();

				// ---- Run sim ----
				ApplySimulationSettings();
				SimChip simChip = rootSimChip;
				if (simChip == null) continue; // Could potentially be null for a frame when switching between chips
				Simulator.RunSimulationStep(simChip, inputPins, audioState.simAudio);

				// A condition for stopping has been met: pause right here (the reason stays, for the banner)
				if (Simulator.StopRequested)
				{
					Simulator.StopRequested = false;
					description.Prefs_SimPaused = true;
					Interlocked.Exchange(ref pendingSteps, 0);
					Interlocked.Exchange(ref pendingClockTicks, 0);
					continue;
				}

				if (isPaused)
				{
					if (pendingSteps > 0) Interlocked.Decrement(ref pendingSteps);
					else if (Simulator.IsLastStepOfClockTick()) Interlocked.Decrement(ref pendingClockTicks);
					continue; // (no need to wait, since the player wants to see the result)
				}

				// ---- Wait some amount of time (if needed) to try to hit the target ticks per second ----
				while (true)
				{
					double elapsedMs = stopwatch.ElapsedTicks * (1000.0 / Stopwatch.Frequency);
					double waitMs = targetTickDurationMs - elapsedMs;

					if (waitMs <= 0 || simPaused || simThreadShouldWait) break;

					// Wait some cycles before checking timer again (todo: better approach?)
					Thread.SpinWait(10);
				}

				// ---- Update perf counter (measures average num ticks over last n seconds) ----
				long elapsedMsTotal = stopwatchTotal.ElapsedMilliseconds;
				tickCounterOverTimeWindow.Enqueue(elapsedMsTotal);
				while (tickCounterOverTimeWindow.Count > 0)
				{
					if (elapsedMsTotal - tickCounterOverTimeWindow.Peek() > performanceTimeWindowMs)
					{
						tickCounterOverTimeWindow.Dequeue();
					}
					else break;
				}

				if (tickCounterOverTimeWindow.Count > 0)
				{
					double activeWindowMs = elapsedMsTotal - tickCounterOverTimeWindow.Peek();
					if (activeWindowMs > 0)
					{
						simAvgTicksPerSec = tickCounterOverTimeWindow.Count / activeWindowMs * 1000;
					}
				}
			}
		}

		void ApplySimulationSettings()
		{
			Simulator.stepsPerClockTransition = stepsPerClockTransition;
			Simulator.Settings = new SimSettings(!description.Prefs_SimUnwiredIsZero, description.Prefs_SimSameEveryRun);

			// Clocks with their own speed are supposed to be right even if the simulation can't keep up.
			// (But the measured speed is never quite the same, so it can't be used if every run should be)
			bool useMeasuredSpeed = IsTooSlowForTargetSpeed && !Simulator.Settings.SameEveryRun;
			Simulator.StepsPerSecond = useMeasuredSpeed ? simAvgTicksPerSec : targetTicksPerSecond;
		}

		void Debug_RunMainThreadSimStep()
		{
			ApplySimulationSettings();
			Simulator.ApplyModifications();
			Simulator.RunSimulationStep(rootSimChip, inputPins, audioState.simAudio);
			ViewedChip.UpdateStateFromSim(ViewedSimChip, IsLookingInside);
		}

		public void UpdateAndSaveProjectDescription()
		{
			ProjectDescription newDesc = description;
			newDesc.AllCustomChipNames = chipLibrary.GetAllCustomChipNames();
			UpdateAndSaveProjectDescription(newDesc);
		}

		public void UpdateAndSaveProjectDescription(ProjectDescription editedProjectDesc)
		{
			description = editedProjectDesc;
			SaveCurrentProjectDescription();
		}

		public void SaveCurrentProjectDescription()
		{
			description.OpenChips = GetOpenChips();
			AppPrefs.CaptureFrom(description); // (settings such as the grid are the same in every project)
			Saver.SaveProjectDescription(description);
		}

		public void RenameCollection(int collectionIndex, string nameNew, bool autoSave = true)
		{
			ChipCollection collection = description.ChipCollections[collectionIndex];
			RenameStarred(nameNew, collection.Name, true, false);

			foreach (ChipCollection other in description.ChipCollections)
			{
				if (other.Parent != null && ChipDescription.NameMatch(other.Parent, collection.Name)) other.Parent = nameNew;
			}

			collection.Name = nameNew;
			collection.UpdateDisplayStrings();

			if (autoSave) SaveCurrentProjectDescription();
		}

		// Rename starred chip/collection (if is starred)
		public void RenameStarred(string nameNew, string nameOld, bool isCollection, bool autoSave = true)
		{
			bool modified = false;
			foreach (List<StarredItem> starred in StarredBars.GetAllLists(description))
			{
				for (int i = 0; i < starred.Count; i++)
				{
					if (starred[i].IsCollection == isCollection && ChipDescription.NameMatch(starred[i].Name, nameOld))
					{
						starred[i] = new StarredItem(nameNew, isCollection);
						modified = true;
						break;
					}
				}
			}

			if (autoSave && modified) SaveCurrentProjectDescription();
		}

		// A chip that does the same as a logic gate is drawn as that gate's symbol, unless the player has chosen otherwise:
		// that's the case if an earlier version of it already was a gate (or a symbol), and it's a box now.
		void DrawAsGateIfItIsOne(ChipDescription chip, ChipDescription earlierVersion)
		{
			if (chip.Shape != ChipShape.Box || description.Prefs_NoAutoGateShapes) return;
			if (earlierVersion != null && (earlierVersion.Shape != ChipShape.Box || GateRecognizer.Recognize(earlierVersion, chipLibrary) != ChipShape.Box)) return;

			ChipShape shape = GateRecognizer.Recognize(chip, chipLibrary);
			if (shape == ChipShape.Box) return;

			chip.Shape = shape;
			chip.Size = PinLayoutHelper.CalculateMinChipSize(chip);
			string name = GateRecognizer.GetName(shape);
			Toast.Show($"Drawn as {(name.StartsWith("A") || name.StartsWith("O") || name.StartsWith("X") ? "an" : "a")} {name} symbol. CUSTOMIZE: Shape changes it.");
		}

		// Take a chip/collection that won't exist any more off all bars
		public void RemoveStars(string name, bool isCollection)
		{
			foreach (List<StarredItem> starred in StarredBars.GetAllLists(description))
			{
				starred.RemoveAll(s => s.IsCollection == isCollection && ChipDescription.NameMatch(name, s.Name));
			}
		}

		// Put a chip/collection on the bar that's currently being shown, or take it off
		public void SetStarred(string chipName, bool star, bool isCollection, bool autoSave = true)
		{
			List<StarredItem> starred = description.StarredList;
			bool alreadyStarred = false;
			bool modified = false;

			for (int i = 0; i < starred.Count; i++)
			{
				if (starred[i].IsCollection == isCollection && ChipDescription.NameMatch(chipName, starred[i].Name))
				{
					if (!star)
					{
						modified = true;
						starred.RemoveAt(i);
					}

					alreadyStarred = true;
					break;
				}
			}

			if (star && !alreadyStarred)
			{
				modified = true;
				starred.Add(new StarredItem(chipName, isCollection));
			}

			if (autoSave && modified) SaveCurrentProjectDescription();
		}

		void EnsureChipRenamedInCollections(string chipNameOld, string chipNameNew)
		{
			foreach (ChipCollection collection in description.ChipCollections)
			{
				for (int i = 0; i < collection.Chips.Count; i++)
				{
					if (ChipDescription.NameMatch(collection.Chips[i], chipNameOld))
					{
						collection.Chips[i] = chipNameNew;
						return;
					}
				}
			}
		}

		void EnsureChipRemovedFromCollections(string chipNameToRemove)
		{
			foreach (ChipCollection collection in description.ChipCollections)
			{
				for (int i = 0; i < collection.Chips.Count; i++)
				{
					if (ChipDescription.NameMatch(collection.Chips[i], chipNameToRemove))
					{
						collection.Chips.RemoveAt(i);
						return;
					}
				}
			}
		}
	}
}