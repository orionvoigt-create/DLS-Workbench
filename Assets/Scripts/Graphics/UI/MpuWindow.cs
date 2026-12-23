using System;
using System.Collections.Generic;
using System.Linq;
using DLS.Description;
using DLS.Game;
using DLS.Simulation;
using Seb.Helpers;
using Seb.Types;
using Seb.Vis;
using Seb.Vis.Text.Rendering;
using Seb.Vis.UI;
using UnityEngine;
using static DLS.Graphics.DrawSettings;

namespace DLS.Graphics
{
	// PROGRAM: a window at the right of the editing area that shows the ROM of an MPU (its rows, the program in words, and the memory),
	// with buttons for RUN, STEP and RESET, and loads programs into the ROM
	public static class MpuWindow
	{
		public const float Width = 46;
		const float Pad = 0.3f;
		const float HeaderHeight = 2.2f;
		const float RowHeight = 1.9f;
		const float FontSize = 1.05f;
		const int StepHold = 200; // steps for which STEP (or CLK) is held on
		const float PlayerScrollPause = 2; // seconds for which the running row isn't followed after the player scrolls
		const int MaxLineLength = 120;
		const int RomRows = ProgramResult.RomRows;

		public enum Tab
		{
			Rows,
			Words,
			Memory
		}

		enum ListKind
		{
			None,
			Files,
			Examples
		}

		static readonly string[] tabNames = { "ROWS", "WORDS", "MEMORY" };
		static readonly Color ActiveTabTextCol = ColHelper.MakeCol("#3CD168");
		static readonly Color ActiveTabBackgroundCol = ColHelper.MakeCol("#1D1D1D");
		static readonly string[] languageNames = { ProgramTarget.LanguageInstructions, ProgramTarget.LanguageSimple };
		static readonly string[] mpuNames = { "MPU 1", "MPU 2" };

		static readonly Color backgroundCol = ColHelper.MakeCol(0.11f);
		static readonly Color rowColA = ColHelper.MakeCol(0.15f);
		static readonly Color rowColB = ColHelper.MakeCol(0.13f);
		static readonly Color runningRowCol = new(0.2f, 0.42f, 0.24f);
		static readonly Color errorRowCol = new(0.5f, 0.16f, 0.16f);
		static readonly Color faintCol = ColHelper.MakeCol(0.55f);
		static readonly Color wordsCol = new(0.75f, 0.85f, 1f);
		static readonly Color noteCol = new(1f, 0.9f, 0.6f);
		static readonly Color okCol = new(0.45f, 0.9f, 0.5f);
		static readonly Color errorCol = new(1f, 0.45f, 0.45f);
		static readonly Color boxCol = ColHelper.MakeCol(0.17f);

		static readonly UIHandle ID_Rows = new("Mpu_Rows");
		static readonly UIHandle ID_Lines = new("Mpu_Lines");
		static readonly UIHandle ID_List = new("Mpu_List");
		static readonly UIHandle ID_Memory = new("Mpu_Memory");
		static readonly UIHandle ID_Language = new("Mpu_Language");
		static readonly UIHandle ID_Mpu = new("Mpu_Mpu");
		static readonly UIHandle ID_FileName = new("Mpu_FileName");
		static readonly UIHandle[] hexIDs = Enumerable.Range(0, RomRows).Select(i => new UIHandle("Mpu_Hex", i)).ToArray();
		static readonly UIHandle[] noteIDs = Enumerable.Range(0, RomRows).Select(i => new UIHandle("Mpu_Note", i)).ToArray();
		static readonly List<UIHandle> lineIDs = new();

		static readonly Func<string, bool> hexValidator = t => t.Length <= 4 && t.All(Uri.IsHexDigit);
		static readonly Func<string, bool> noteValidator = t => t.Length <= 60;
		static readonly Func<string, bool> lineValidator = t => t.Length <= MaxLineLength && t.IndexOf('\n') < 0 && t.IndexOf('\r') < 0;
		static readonly Func<string, bool> fileNameValidator = t => t.Length <= 30;

		public static Tab ActiveTab = Tab.Rows;
		public static readonly List<string> Lines = new() { "" };
		public static ProgramResult Result { get; private set; }
		public static Bounds2D PanelBounds { get; private set; }
		public static bool IsTyping { get; private set; }
		public static string LastMessage { get; private set; }

		static ProgramTarget target;
		static Project project;
		static uint[] savedRows = new uint[RomRows];
		static string[] savedNotes = new string[RomRows];
		static string savedSource;
		static readonly string[] wordsCache = new string[RomRows];
		static readonly uint[] wordsCacheValue = new uint[RomRows];
		static readonly bool[] wordsCacheValid = new bool[RomRows];
		static Mpu wordsCacheMpu;
		static string checkedText;
		static int editingHexRow = -1, editingNoteRow = -1, focusedHexRow, focusedNoteRow;
		static float playerScrollTime = -100;
		static Bounds2D rowsViewBounds;
		static ListKind listKind;
		static List<(string name, string description)> listEntries = new();
		static readonly List<PinAction> pinActions = new();
		static SimChip frameRomSim, frameHolderSim;
		static uint[] frameRows;
		static bool frameCanEdit, frameIgnoreInputs;
		static int frameRunningRow = -1;
		static int pendingFocusLine = -1, pendingCursor;

		public static bool IsOn => target != null;
		public static ProgramTarget Target => target;
		public static float GetWidth() => IsOn ? Width : 0;

		public static string Words => string.Join("\n", Lines).TrimEnd('\n');

		public static string Language
		{
			get => languageNames[Mathf.Clamp(UI.GetWheelSelectorState(ID_Language).index, 0, 1)];
			set => UI.GetWheelSelectorState(ID_Language).index = value == ProgramTarget.LanguageSimple ? 1 : 0;
		}

		public static Mpu Mpu
		{
			get => UI.GetWheelSelectorState(ID_Mpu).index == 1 ? Mpu.Mpu2 : Mpu.Mpu1;
			set => UI.GetWheelSelectorState(ID_Mpu).index = value == Mpu.Mpu2 ? 1 : 0;
		}

		public static Board Board => ProgramTarget.BoardFor(Mpu);

		// ---- Opening and closing ----

		public static void Open(Project project, ProgramTarget target)
		{
			if (FaultsPanel.IsOn) FaultsPanel.Toggle(project);
			UnfocusAll();
			MpuWindow.project = project;
			MpuWindow.target = target;
			listKind = ListKind.None;
			pinActions.Clear();
			Array.Clear(wordsCacheValid, 0, RomRows);
			Mpu = target.GuessMpu(project);
			RefreshSaved();

			// The program in words that was loaded last time, or else the rows in words
			SubChipDescription rom = target.GetRom(project);
			if (!string.IsNullOrWhiteSpace(rom.ProgramSource))
			{
				Language = rom.ProgramLanguage ?? ProgramTarget.LanguageInstructions;
				SetWords(rom.ProgramSource);
			}
			else
			{
				Language = ProgramTarget.LanguageInstructions;
				int count = RomRows;
				while (count > 0 && savedRows[count - 1] == 0 && string.IsNullOrEmpty(savedNotes[count - 1])) count--;
				SetWords(Assembler.DisassembleProgram(savedRows, count, Mpu, Board, savedNotes));
			}

			UI.GetInputFieldState(ID_FileName).SetText(rom.ProgramName ?? string.Empty, false);
		}

		public static void Close()
		{
			UnfocusAll();
			ReleasePins();
			target = null;
			IsTyping = false;
		}

		public static void Reset()
		{
			Close();
			ActiveTab = Tab.Rows;
		}

		static void RefreshSaved()
		{
			SubChipDescription rom = target.GetRom(project);
			savedRows = new uint[RomRows];
			if (rom.InternalData != null) Array.Copy(rom.InternalData, savedRows, Mathf.Min(RomRows, rom.InternalData.Length));
			savedNotes = new string[RomRows];
			foreach (RowNote note in rom.RowNotes ?? Array.Empty<RowNote>())
			{
				if (note.Row >= 0 && note.Row < RomRows) savedNotes[note.Row] = note.Text;
			}

			savedSource = rom.ProgramSource;
		}

		static void UnfocusAll()
		{
			foreach (UIHandle id in hexIDs.Concat(noteIDs).Concat(lineIDs).Append(ID_FileName)) UI.GetInputFieldState(id).SetFocus(false);
			editingHexRow = editingNoteRow = -1;
		}

		// ---- The program in words ----

		public static void SetWords(string text)
		{
			UnfocusAll();
			Lines.Clear();
			Lines.AddRange((text ?? "").Replace("\r\n", "\n").Replace('\r', '\n').TrimEnd('\n').Split('\n').Select(l => l.Replace("\t", "  ")));
			if (Lines.Count == 0) Lines.Add(string.Empty);
			checkedText = null;
		}

		// Turn the words into rows (the result line shows how it went)
		public static ProgramResult Check()
		{
			string text = Words;
			Result = Language == ProgramTarget.LanguageSimple ? SimpleCompiler.Compile(text, Mpu, Board, out _) : Assembler.Assemble(text, Mpu, Board);
			checkedText = text + "\n" + Language + Mpu;
			return Result;
		}

		public static string ResultText => Result == null ? string.Empty : Result.Ok ? $"Fits in {Result.RowCount} row{(Result.RowCount == 1 ? "" : "s")}" : Result.Error;

		// Put the program into the ROM
		public static string Load()
		{
			if (!IsOn) return null;
			ProgramResult result = Check();
			if (!result.Ok) return Say(result.Error);
			if (!target.CanLoad(project)) return Say("This chip is only being looked at, so the program can't be loaded");

			List<RowNote> notes = new();
			for (int i = 0; i < RomRows; i++)
			{
				if (!string.IsNullOrWhiteSpace(result.RowNotes[i])) notes.Add(new RowNote(i, result.RowNotes[i].Trim()));
			}

			string message = target.Load(project, result.Rows, Words, Language, notes.ToArray());
			RefreshSaved();
			return Say(message);
		}

		static string Say(string message)
		{
			LastMessage = message;
			if (!string.IsNullOrEmpty(message)) Toast.Show(message);
			return message;
		}

		public static string SaveFile(string name)
		{
			name = ProgramFiles.CleanName(name);
			if (name.Length == 0) return Say("Type a name for the program first");
			ProgramFiles.Save(project.description.ProjectName, name, Words + "\n");
			UI.GetInputFieldState(ID_FileName).SetText(name, false);
			return Say($"Saved {name} in the Programs folder");
		}

		public static void OpenFile(string name)
		{
			string text = ProgramFiles.Read(project.description.ProjectName, name);
			SetWords(text);
			Language = ProgramFiles.GuessLanguage(text, Mpu, Language);
			UI.GetInputFieldState(ID_FileName).SetText(name, false);
			listKind = ListKind.None;
			Check();
		}

		public static void UseExample(int index)
		{
			ProgramExamples.Example example = ProgramExamples.All[index];
			Mpu = example.Mpu;
			Language = example.Language;
			SetWords(example.Source);
			UI.GetInputFieldState(ID_FileName).SetText(example.Name, false);
			listKind = ListKind.None;
			Check();
		}

		public static List<(string name, string description)> FileList() => ProgramFiles.List(project.description.ProjectName);

		// ---- Rows ----

		public static uint GetRow(int row) => (frameRomSim?.InternalState ?? savedRows)[row];
		public static string GetNote(int row) => savedNotes[row] ?? string.Empty;

		public static void SetRow(int row, uint value)
		{
			if (!IsOn || !target.CanLoad(project)) return;
			uint[] rows = (uint[])savedRows.Clone();
			if (rows[row] == value) return;
			rows[row] = value & 0xFFFF;
			// (the program in words no longer matches the rows, so it's forgotten)
			Say(target.Load(project, rows, null, null, CurrentNotes()));
			RefreshSaved();
		}

		public static void SetNote(int row, string text)
		{
			if (!IsOn || !target.CanLoad(project)) return;
			text = string.IsNullOrWhiteSpace(text) ? null : text.Trim();
			if (savedNotes[row] == text) return;
			savedNotes[row] = text;
			SubChipDescription rom = target.GetRom(project);
			Say(target.Load(project, savedRows, savedSource, rom.ProgramLanguage, CurrentNotes()));
			RefreshSaved();
		}

		static RowNote[] CurrentNotes()
		{
			List<RowNote> notes = new();
			for (int i = 0; i < RomRows; i++)
			{
				if (!string.IsNullOrWhiteSpace(savedNotes[i])) notes.Add(new RowNote(i, savedNotes[i]));
			}

			return notes.ToArray();
		}

		// The game only keeps what can be seen up to date, and the MPU's parts are usually inside a part (the MPU on the board)
		static void RefreshInside() => Simulator.UpdatePinStatesInside(target?.GetHolderSim(project.ViewedChip.SimChip));

		// The row that the MPU is at (from the address going into the ROM), or -1
		public static int RunningRow
		{
			get
			{
				SimChip rom = target?.GetRomSim(project.ViewedChip.SimChip);
				if (rom == null || rom.InputPins.Length == 0) return -1;
				RefreshInside();
				return (int)(PinState.GetBitStates(rom.InputPins[0].State) & (RomRows - 1));
			}
		}

		// ---- RUN, STEP and RESET ----

		struct PinAction
		{
			public DevPinInstance Pin;
			public ulong Value;
			public int AtStep;
			public float AtTime;
		}

		// (only in the chip that's open, not while looking inside of one of its parts, since then the pins belong to the chip outside)
		static DevPinInstance FindPin(string name) => project.IsLookingInside ? null : project.ViewedChip.GetInputPins().FirstOrDefault(p => PinName(p).Equals(name, StringComparison.OrdinalIgnoreCase));
		static string PinName(DevPinInstance pin) => StyledChar.RemoveStyles(pin.Pin.Name ?? "").Trim().TrimStart('~', '/');

		// RESET with a bar over it is on when low
		static bool IsActiveLow(DevPinInstance pin)
		{
			string name = (pin.Pin.Name ?? "").Trim();
			return name.Length > 0 && ((StyledChar.GetStyle(name[0]) & CharStyle.Bar) != 0 || name[0] is '~' or '/');
		}

		public static DevPinInstance RunPin => FindPin("RUN");
		public static DevPinInstance StepPin => FindPin("STEP") ?? FindPin("CLK");
		public static DevPinInstance ResetPin => FindPin("RESET");

		public static void PressRun()
		{
			DevPinInstance run = RunPin;
			if (run != null) run.Pin.PlayerInputState = run.Pin.PlayerInputState == 0 ? 1ul : 0ul;
		}

		public static void PressStep()
		{
			DevPinInstance step = StepPin;
			if (step == null) return;
			pinActions.RemoveAll(a => a.Pin == step);
			step.Pin.PlayerInputState = 1;
			Schedule(step, 0, StepHold, 0.25f);
		}

		// RESET is on for one clock (STEP or CLK goes on and off while it's on)
		public static void PressReset()
		{
			DevPinInstance reset = ResetPin;
			if (reset == null) return;
			DevPinInstance step = StepPin;
			bool low = IsActiveLow(reset);
			pinActions.RemoveAll(a => a.Pin == reset || a.Pin == step);
			reset.Pin.PlayerInputState = low ? 0ul : 1ul;
			if (step != null)
			{
				step.Pin.PlayerInputState = 1;
				Schedule(step, 0, StepHold, 0.25f);
			}

			Schedule(reset, low ? 1ul : 0ul, StepHold * 2, 0.5f);
		}

		static void Schedule(DevPinInstance pin, ulong value, int steps, float seconds) => pinActions.Add(new PinAction { Pin = pin, Value = value, AtStep = Simulator.simulationFrame + steps, AtTime = Time.time + seconds });

		static void UpdatePinActions()
		{
			for (int i = pinActions.Count - 1; i >= 0; i--)
			{
				PinAction action = pinActions[i];
				bool due = Simulator.simulationFrame >= action.AtStep || (project.simPaused && Time.time >= action.AtTime);
				if (!due) continue;
				action.Pin.Pin.PlayerInputState = action.Value;
				pinActions.RemoveAt(i);
			}
		}

		// Pins that are being held are let go of straight away
		static void ReleasePins()
		{
			foreach (PinAction action in pinActions) action.Pin.Pin.PlayerInputState = action.Value;
			pinActions.Clear();
		}

		// ---- What the MPU shows ----

		// Labelled displays in the chip that has the ROM in it (like R1 and R2), and their values
		public static List<(string label, string value)> Displays()
		{
			List<(string, string)> list = new();
			SimChip holderSim = target.GetHolderSim(project.ViewedChip.SimChip);
			if (holderSim == null) return list;
			RefreshInside();

			IEnumerable<(int id, string label, string name)> parts = target.IsDirect
				? target.Chip.GetSubchips().Select(s => (s.ID, s.Label, s.Description.Name))
				: project.chipLibrary.GetChipDescription(target.HolderName).SubChips.Select(s => (s.ID, s.Label, s.Name));

			foreach ((int id, string label, string name) in parts)
			{
				if (string.IsNullOrWhiteSpace(label) || !project.chipLibrary.TryGetChipDescription(name, out ChipDescription desc)) continue;
				if (desc.OutputPins.Length != 0 || desc.InputPins.Length == 0) continue; // (displays have inputs only)
				(bool found, SimChip sim) = holderSim.TryGetSubChipFromID(id);
				if (!found || sim.InputPins.Length == 0) continue;
				int bits = Mathf.Min(16, (int)desc.InputPins[0].BitCount);
				uint value = (uint)(PinState.GetBitStates(sim.InputPins[0].State) & ((1ul << bits) - 1));
				list.Add((StyledChar.RemoveStyles(label).Trim(), value.ToString("X").PadLeft((bits + 3) / 4, '0')));
			}

			return list;
		}

		// Every RAM inside the MPU and in the open chip, with its values
		public static List<(string name, uint[] values, int bits)> Memories()
		{
			List<(string, uint[], int)> list = new();
			SimChip viewedSim = project.ViewedChip.SimChip;
			SimChip holderSim = target.GetHolderSim(viewedSim);
			AddRams(holderSim, target.IsDirect ? "" : target.HolderName + ": ");
			if (!target.IsDirect) AddRams(viewedSim, "");
			return list;

			void AddRams(SimChip chip, string prefix)
			{
				if (chip == null) return;
				foreach (SimChip sub in chip.SubChips)
				{
					if (sub.ChipType == ChipType.Ram) list.Add((prefix + (sub.Description?.Name ?? $"RAM {sub.RamSize.NumRows}×{sub.RamSize.BitCount}"), sub.InternalState, sub.RamSize.BitCount));
					else if (sub.ChipType == ChipType.dev_Ram_8Bit) list.Add((prefix + "RAM 256×8", sub.InternalState.Take(256).ToArray(), 8));
				}
			}
		}

		// ---- Drawing ----

		public static void Draw(Project project, Bounds2D editArea, bool inOtherMenu)
		{
			IsTyping = false;
			if (!IsOn) return;
			if (project != MpuWindow.project || project.ViewedChip != target.Chip || !target.Exists(project))
			{
				Close();
				return;
			}

			UpdatePinActions();
			UIThemeDLS theme = ActiveUITheme;
			PanelBounds = new Bounds2D(new Vector2(UI.Width - Width, EditArea.GetPanelsBottom(project)), new Vector2(UI.Width, editArea.Top));
			UI.DrawPanel(PanelBounds, backgroundCol);
			frameIgnoreInputs = inOtherMenu || ContextMenu.HasFocus();
			if (frameIgnoreInputs) UnfocusAll();
			frameCanEdit = target.CanLoad(project);
			frameRomSim = target.GetRomSim(project.ViewedChip.SimChip);
			frameHolderSim = target.GetHolderSim(project.ViewedChip.SimChip);
			frameRows = frameRomSim != null && frameRomSim.InternalState.Length >= RomRows ? frameRomSim.InternalState : savedRows;
			frameRunningRow = RunningRow;
			float left = PanelBounds.Left + Pad;
			float innerWidth = Width - Pad * 2;

			// Title
			float top = PanelBounds.Top;
			UI.DrawText("PROGRAM: " + target.PartName.ToUpper(), theme.FontBold, theme.FontSizeRegular, new Vector2(left + 0.5f, top - HeaderHeight / 2), Anchor.TextCentreLeft, ColHelper.MakeCol(0.7f));
			HelpButton.Draw(new Vector2(PanelBounds.Right - Pad - 4.5f - Pad, top - Pad), "program-window", HeaderHeight - Pad * 2, theme.ChipButton, frameIgnoreInputs);
			if (UI.Button("CLOSE", theme.ChipButton, new Vector2(PanelBounds.Right - Pad, top - Pad), new Vector2(4.5f, HeaderHeight - Pad * 2), true, false, false, Anchor.TopRight, ignoreInputs: frameIgnoreInputs))
			{
				Close();
				return;
			}

			top -= HeaderHeight;
			top = DrawControls(theme, left, top, innerWidth);
			top = DrawDisplays(theme, left, top, innerWidth);

			// Tabs
			// (the open tab is a lit label, the others are buttons)
			Vector2 tabSize = new((innerWidth - Pad * (tabNames.Length - 1)) / tabNames.Length, HeaderHeight - Pad);
			for (int i = 0; i < tabNames.Length; i++)
			{
				Vector2 tabTopLeft = new(left + (tabSize.x + Pad) * i, top - Pad);
				if (i == (int)ActiveTab) MenuHelper.DrawCentredTextWithBackground(tabNames[i], tabTopLeft, tabSize, Anchor.TopLeft, ActiveTabTextCol, ActiveTabBackgroundCol, true);
				else if (UI.Button(tabNames[i], theme.ChipButton, tabTopLeft, tabSize, true, false, false, Anchor.TopLeft, ignoreInputs: frameIgnoreInputs))
				{
					UnfocusAll();
					ActiveTab = (Tab)i;
					listKind = ListKind.None;
				}
			}

			top -= HeaderHeight + Pad;
			Bounds2D content = new(new Vector2(left, PanelBounds.Bottom + Pad), new Vector2(left + innerWidth, top));
			if (ActiveTab == Tab.Rows) DrawRowsTab(theme, content);
			else if (ActiveTab == Tab.Words) DrawWordsTab(theme, content);
			else DrawMemoryTab(theme, content);
		}

		static float DrawControls(UIThemeDLS theme, float left, float top, float width)
		{
			DevPinInstance run = RunPin, step = StepPin, reset = ResetPin;
			float x = left;
			Vector2 size = new(7, HeaderHeight - Pad);
			if (run != null && Button(run.Pin.PlayerInputState != 0 ? "RUNNING" : "RUN", run.Pin.PlayerInputState != 0)) PressRun();
			if (step != null && Button(PinName(step) == "CLK" ? "CLOCK" : "STEP", pinActions.Any(a => a.Pin == step))) PressStep();
			if (reset != null && Button("RESET", pinActions.Any(a => a.Pin == reset))) PressReset();

			string rowText = frameRunningRow >= 0 ? $"ROW {frameRunningRow:X2}" : "ROW --";
			UI.TextWithBackground(new Vector2(left + width, top - Pad), new Vector2(8, size.y), Anchor.TopRight, rowText, theme.FontBold, FontSize, Color.white, boxCol);
			return top - HeaderHeight;

			bool Button(string text, bool on)
			{
				bool pressed = UI.Button(text, on ? theme.MenuButtonTheme : theme.ChipButton, new Vector2(x, top - Pad), size, true, false, false, Anchor.TopLeft, ignoreInputs: frameIgnoreInputs);
				x += size.x + Pad;
				return pressed;
			}
		}

		static float DrawDisplays(UIThemeDLS theme, float left, float top, float width)
		{
			List<(string label, string value)> displays = Displays();
			if (displays.Count == 0) return top;
			const float boxWidth = 7, boxHeight = 2.6f;
			float x = left;
			top -= Pad;
			foreach ((string label, string value) in displays)
			{
				if (x + boxWidth > left + width + 0.01f)
				{
					x = left;
					top -= boxHeight + Pad;
				}

				UI.DrawPanel(new Vector2(x, top), new Vector2(boxWidth, boxHeight), boxCol, Anchor.TopLeft);
				UI.DrawText(label, theme.FontRegular, FontSize * 0.75f, new Vector2(x + 0.4f, top - 0.7f), Anchor.TextCentreLeft, faintCol);
				UI.DrawText(value, theme.FontBold, FontSize * 1.1f, new Vector2(x + 0.4f, top - 1.8f), Anchor.TextCentreLeft, Color.white);
				x += boxWidth + Pad;
			}

			return top - boxHeight;
		}

		// ---- ROWS ----

		static void DrawRowsTab(UIThemeDLS theme, Bounds2D area)
		{
			rowsViewBounds = area;
			ScrollBarState scroll = UI.GetScrollbarState(ID_Rows);
			bool playerScrolled = scroll.isDragging || (UI.MouseInsideBounds(area) && InputHelper.MouseScrollDelta.y != 0);
			if (playerScrolled) playerScrollTime = Time.time;

			// Keep the running row in view while the simulation runs
			if (frameRunningRow >= 0 && !project.simPaused && Time.time - playerScrollTime > PlayerScrollPause && editingHexRow < 0 && editingNoteRow < 0)
			{
				float rowTop = frameRunningRow * RowHeight;
				float viewHeight = area.Height - theme.ScrollTheme.padding * 2;
				if (rowTop < scroll.scrollY || rowTop + RowHeight > scroll.scrollY + viewHeight) scroll.scrollY = Mathf.Max(0, rowTop - viewHeight / 2);
			}

			focusedHexRow = focusedNoteRow = -1;
			UI.DrawScrollView(ID_Rows, area.TopLeft, area.Size, 0, Anchor.TopLeft, theme.ScrollTheme, DrawRow, RomRows);

			// A value or note is changed when Enter is pressed or when the player clicks somewhere else
			bool enter = KeyboardShortcuts.ConfirmShortcutTriggered;
			if (editingHexRow >= 0 && (focusedHexRow != editingHexRow || enter))
			{
				InputFieldState state = UI.GetInputFieldState(hexIDs[editingHexRow]);
				if (uint.TryParse(state.text, System.Globalization.NumberStyles.HexNumber, null, out uint value)) SetRow(editingHexRow, value);
				state.SetFocus(false);
				focusedHexRow = -1;
			}

			if (editingNoteRow >= 0 && (focusedNoteRow != editingNoteRow || enter))
			{
				InputFieldState state = UI.GetInputFieldState(noteIDs[editingNoteRow]);
				SetNote(editingNoteRow, state.text);
				state.SetFocus(false);
				focusedNoteRow = -1;
			}

			editingHexRow = focusedHexRow;
			editingNoteRow = focusedNoteRow;
			IsTyping |= editingHexRow >= 0 || editingNoteRow >= 0;
		}

		static void DrawRow(Vector2 topLeft, float width, int index, bool isLayoutPass)
		{
			Bounds2D bounds = new(topLeft + Vector2.down * RowHeight, topLeft + Vector2.right * width);

			if (!isLayoutPass && bounds.Overlaps(rowsViewBounds))
			{
				UIThemeDLS theme = ActiveUITheme;
				uint value = frameRows[index];
				Color col = index == frameRunningRow ? runningRowCol : index % 2 == 0 ? rowColA : rowColB;
				UI.DrawPanel(bounds, col);
				float y = bounds.Centre.y;
				float x = bounds.Left + 0.4f;

				UI.DrawText(index.ToString("X2"), theme.FontBold, FontSize, new Vector2(x, y), Anchor.TextCentreLeft, index == frameRunningRow ? Color.white : faintCol);
				x += 2.4f;

				// Value
				string hex = value.ToString("X4");
				const float hexWidth = 4.6f;
				if (frameCanEdit && !frameIgnoreInputs)
				{
					InputFieldState state = UI.GetInputFieldState(hexIDs[index]);
					if (!state.focused && state.text != hex) state.SetText(hex, false);
					UI.InputField(hexIDs[index], FieldTheme(), new Vector2(x, y), new Vector2(hexWidth, RowHeight - 0.3f), "0000", Anchor.CentreLeft, 0.4f, hexValidator);
					if (state.focused) focusedHexRow = index;
				}
				else UI.DrawText(hex, theme.FontRegular, FontSize, new Vector2(x + 0.4f, y), Anchor.TextCentreLeft, Color.white);

				x += hexWidth + 0.6f;

				// In words
				if (!wordsCacheValid[index] || wordsCacheValue[index] != value || wordsCacheMpu != Mpu)
				{
					if (wordsCacheMpu != Mpu) Array.Clear(wordsCacheValid, 0, RomRows);
					wordsCacheMpu = Mpu;
					wordsCache[index] = Shorten(Assembler.Disassemble(value, Mpu, Board), 24);
					wordsCacheValue[index] = value;
					wordsCacheValid[index] = true;
				}

				UI.DrawText(wordsCache[index], theme.FontRegular, FontSize, new Vector2(x, y), Anchor.TextCentreLeft, wordsCol);
				x += 15.6f;

				// Note
				float noteWidth = bounds.Right - x - 0.2f;
				string note = savedNotes[index] ?? string.Empty;
				if (frameCanEdit && !frameIgnoreInputs)
				{
					InputFieldState state = UI.GetInputFieldState(noteIDs[index]);
					if (!state.focused && state.text != note) state.SetText(note, false);
					UI.InputField(noteIDs[index], FieldTheme(), new Vector2(x, y), new Vector2(noteWidth, RowHeight - 0.3f), "", Anchor.CentreLeft, 0.4f, noteValidator);
					if (state.focused) focusedNoteRow = index;
				}
				else UI.DrawText(Shorten(note, 22), theme.FontRegular, FontSize, new Vector2(x + 0.4f, y), Anchor.TextCentreLeft, noteCol);
			}

			UI.OverridePreviousBounds(bounds);
		}

		static InputFieldTheme FieldTheme()
		{
			InputFieldTheme fieldTheme = ActiveUITheme.ChipNameInputField;
			fieldTheme.fontSize = FontSize;
			fieldTheme.bgCol = new Color(0, 0, 0, 0.22f);
			return fieldTheme;
		}

		static string Shorten(string text, int maxLength) => text.Length <= maxLength ? text : text.Substring(0, maxLength - 1) + "…";

		// ---- WORDS ----

		static void DrawWordsTab(UIThemeDLS theme, Bounds2D area)
		{
			float left = area.Left;
			float top = area.Top;
			float half = (area.Width - Pad) / 2;
			WheelSelectorTheme wheelTheme = theme.OptionsWheel;
			UI.WheelSelector(ID_Language, languageNames, new Vector2(left, top), new Vector2(half, SelectorWheelHeight), wheelTheme, Anchor.TopLeft, true, !frameIgnoreInputs);
			UI.WheelSelector(ID_Mpu, mpuNames, new Vector2(left + half + Pad, top), new Vector2(half, SelectorWheelHeight), wheelTheme, Anchor.TopLeft, true, !frameIgnoreInputs);
			top -= SelectorWheelHeight + Pad;

			// Name of the program (for SAVE)
			InputFieldTheme nameTheme = theme.ChipNameInputField;
			nameTheme.fontSize = FontSize;
			if (frameIgnoreInputs) UI.TextWithBackground(new Vector2(left, top), new Vector2(area.Width, ButtonHeight * 0.85f), Anchor.TopLeft, UI.GetInputFieldState(ID_FileName).text, theme.FontRegular, FontSize, Color.white, nameTheme.bgCol);
			else
			{
				InputFieldState nameField = UI.InputField(ID_FileName, nameTheme, new Vector2(left, top), new Vector2(area.Width, ButtonHeight * 0.85f), "Name of the program (for SAVE)", Anchor.TopLeft, 0.6f, fileNameValidator);
				IsTyping |= nameField.focused;
			}

			top -= ButtonHeight * 0.85f + Pad;

			// Buttons
			int first = MenuHelper.DrawButtonTriplet("CHECK", "LOAD", "OPEN", new Vector2(left, top), area.Width, false, true, frameCanEdit, true, frameIgnoreInputs);
			top = UI.PrevBounds.Bottom - Pad;
			int second = MenuHelper.DrawButtonTriplet("SAVE", "EXAMPLES", "SHOW FOLDER", new Vector2(left, top), area.Width, false, true, true, true, frameIgnoreInputs);
			top = UI.PrevBounds.Bottom - Pad;

			if (first == 0) Check();
			else if (first == 1) Load();
			else if (first == 2) ShowList(ListKind.Files);
			if (second == 0) SaveFile(UI.GetInputFieldState(ID_FileName).text);
			else if (second == 1) ShowList(ListKind.Examples);
			else if (second == 2) ProgramFiles.ShowFolder(project.description.ProjectName);

			// The words are checked as they're typed
			if (checkedText != Words + "\n" + Language + Mpu) Check();
			UI.DrawText(Shorten(ResultText, 70), theme.FontRegular, FontSize, new Vector2(left + 0.3f, top - 0.8f), Anchor.TextCentreLeft, Result == null || Result.Ok ? okCol : errorCol);
			top -= 1.6f + Pad;

			Bounds2D editorArea = new(area.BottomLeft, new Vector2(area.Right, top));
			if (listKind == ListKind.None) DrawEditor(theme, editorArea);
			else DrawList(theme, editorArea);
		}

		static void ShowList(ListKind kind)
		{
			UnfocusAll();
			listKind = kind;
			listEntries = kind == ListKind.Files ? FileList() : ProgramExamples.All.Select(e => (e.Name, e.Description + (e.Mpu == Mpu.Mpu2 ? " (MPU 2)" : ""))).ToList();
			UI.GetScrollbarState(ID_List).scrollY = 0;
		}

		static Bounds2D editorBounds;
		static int frameFocusedLine;

		static void DrawEditor(UIThemeDLS theme, Bounds2D area)
		{
			editorBounds = area;
			while (lineIDs.Count < Lines.Count) lineIDs.Add(new UIHandle("Mpu_Line", lineIDs.Count));

			// Keys that work across lines are looked at before the lines are drawn (since the lines use some of the same keys)
			int focused = FocusedLine();
			LineKey key = LineKey.None;
			int cursor = 0;
			if (focused >= 0 && !frameIgnoreInputs)
			{
				InputFieldState state = UI.GetInputFieldState(lineIDs[focused]);
				cursor = state.cursorBeforeCharIndex;
				bool noSelection = state.SelectionMinIndex == state.SelectionMaxIndex;
				if (InputHelper.IsKeyDownThisFrame(KeyCode.Return) || InputHelper.IsKeyDownThisFrame(KeyCode.KeypadEnter)) key = LineKey.Split;
				else if (InputHelper.IsKeyDownThisFrame(KeyCode.Backspace) && cursor == 0 && noSelection && focused > 0 && !InputHelper.CtrlIsHeld) key = LineKey.JoinUp;
				else if (InputHelper.IsKeyDownThisFrame(KeyCode.Delete) && cursor == state.text.Length && noSelection && focused < Lines.Count - 1) key = LineKey.JoinDown;
				else if (InputHelper.IsKeyDownThisFrame(KeyCode.UpArrow) && focused > 0) key = LineKey.Up;
				else if (InputHelper.IsKeyDownThisFrame(KeyCode.DownArrow) && focused < Lines.Count - 1) key = LineKey.Down;
				else if (InputHelper.CtrlIsHeld && InputHelper.IsKeyDownThisFrame(KeyCode.V) && InputHelper.GetClipboardContents().IndexOfAny(new[] { '\n', '\r' }) >= 0) key = LineKey.Paste;
			}

			frameFocusedLine = -1;
			UI.DrawScrollView(ID_Lines, area.TopLeft, area.Size, 0, Anchor.TopLeft, theme.ScrollTheme, DrawLine, Lines.Count);

			if (frameFocusedLine >= 0) IsTyping = true;
			if (key != LineKey.None && frameFocusedLine == focused) DoLineKey(key, focused, cursor);

			if (pendingFocusLine >= 0)
			{
				FocusLine(pendingFocusLine, pendingCursor);
				pendingFocusLine = -1;
			}
		}

		enum LineKey
		{
			None,
			Split,
			JoinUp,
			JoinDown,
			Up,
			Down,
			Paste
		}

		static void DoLineKey(LineKey key, int line, int cursor)
		{
			string text = UI.GetInputFieldState(lineIDs[line]).text;
			cursor = Mathf.Clamp(cursor, 0, text.Length);

			switch (key)
			{
				case LineKey.Split:
					Lines[line] = text.Substring(0, cursor);
					Lines.Insert(line + 1, text.Substring(cursor));
					SetLineTexts(line);
					FocusLater(line + 1, 0);
					break;
				case LineKey.JoinUp:
					int joinAt = Lines[line - 1].Length;
					Lines[line - 1] += text;
					Lines.RemoveAt(line);
					SetLineTexts(line - 1);
					FocusLater(line - 1, joinAt);
					break;
				case LineKey.JoinDown:
					Lines[line] = text + Lines[line + 1];
					Lines.RemoveAt(line + 1);
					SetLineTexts(line);
					FocusLater(line, text.Length);
					break;
				case LineKey.Up:
				case LineKey.Down:
					int other = line + (key == LineKey.Up ? -1 : 1);
					FocusLater(other, Mathf.Min(cursor, Lines[other].Length));
					break;
				case LineKey.Paste:
					string[] pasted = InputHelper.GetClipboardContents().Replace("\r\n", "\n").Replace('\r', '\n').Replace("\t", "  ").Split('\n');
					string after = text.Substring(cursor);
					Lines[line] = text.Substring(0, cursor) + pasted[0];
					for (int i = 1; i < pasted.Length; i++) Lines.Insert(line + i, pasted[i]);
					int last = line + pasted.Length - 1;
					int lastCursor = Lines[last].Length;
					Lines[last] += after;
					SetLineTexts(line);
					FocusLater(last, lastCursor);
					break;
			}
		}

		// The fields of the lines from the given one down are given their new text
		static void SetLineTexts(int from)
		{
			while (lineIDs.Count < Lines.Count + 1) lineIDs.Add(new UIHandle("Mpu_Line", lineIDs.Count));
			for (int i = from; i < lineIDs.Count; i++)
			{
				InputFieldState state = UI.GetInputFieldState(lineIDs[i]);
				state.SetText(i < Lines.Count ? Lines[i] : string.Empty, false);
			}
		}

		static void FocusLater(int line, int cursor)
		{
			pendingFocusLine = line;
			pendingCursor = cursor;
		}

		static void FocusLine(int line, int cursor)
		{
			foreach (UIHandle id in lineIDs) UI.GetInputFieldState(id).SetFocus(false);
			InputFieldState state = UI.GetInputFieldState(lineIDs[line]);
			state.SetFocus(true);
			state.SetCursorIndex(Mathf.Clamp(cursor, 0, state.text.Length));

			// Keep the line in view
			ScrollBarState scroll = UI.GetScrollbarState(ID_Lines);
			float lineTop = line * RowHeight;
			float viewHeight = editorBounds.Height - ActiveUITheme.ScrollTheme.padding * 2;
			if (lineTop < scroll.scrollY) scroll.scrollY = lineTop;
			else if (lineTop + RowHeight > scroll.scrollY + viewHeight) scroll.scrollY = lineTop + RowHeight - viewHeight;
		}

		static int FocusedLine()
		{
			for (int i = 0; i < Mathf.Min(Lines.Count, lineIDs.Count); i++)
			{
				if (UI.GetInputFieldState(lineIDs[i]).focused) return i;
			}

			return -1;
		}

		static void DrawLine(Vector2 topLeft, float width, int index, bool isLayoutPass)
		{
			Bounds2D bounds = new(topLeft + Vector2.down * RowHeight, topLeft + Vector2.right * width);

			if (!isLayoutPass && bounds.Overlaps(editorBounds))
			{
				UIThemeDLS theme = ActiveUITheme;
				bool isError = Result != null && !Result.Ok && Result.ErrorLine == index + 1;
				UI.DrawPanel(bounds, isError ? errorRowCol : index % 2 == 0 ? rowColA : rowColB);
				UI.DrawText((index + 1).ToString(), theme.FontRegular, FontSize * 0.85f, new Vector2(bounds.Left + 2.4f, bounds.Centre.y), Anchor.TextCentreRight, faintCol);

				InputFieldState state = UI.GetInputFieldState(lineIDs[index]);
				if (!state.focused && state.text != Lines[index]) state.SetText(Lines[index], false);
				if (frameIgnoreInputs) UI.DrawText(Lines[index], theme.FontRegular, FontSize, new Vector2(bounds.Left + 3.2f, bounds.Centre.y), Anchor.TextCentreLeft, Color.white);
				else
				{
					UI.InputField(lineIDs[index], FieldTheme(), new Vector2(bounds.Left + 2.8f, bounds.Centre.y), new Vector2(width - 2.9f, RowHeight - 0.2f), "", Anchor.CentreLeft, 0.4f, lineValidator);
					if (state.focused)
					{
						Lines[index] = state.text;
						frameFocusedLine = index;
					}
				}
			}

			UI.OverridePreviousBounds(bounds);
		}

		static Bounds2D listBounds;

		static void DrawList(UIThemeDLS theme, Bounds2D area)
		{
			float top = area.Top;
			string title = listKind == ListKind.Files ? "PROGRAMS IN THE PROGRAMS FOLDER" : "EXAMPLES";
			UI.DrawText(title, theme.FontBold, FontSize, new Vector2(area.Left + 0.3f, top - 1), Anchor.TextCentreLeft, faintCol);
			if (UI.Button("BACK", theme.ChipButton, new Vector2(area.Right, top), new Vector2(5, 2), true, false, false, Anchor.TopRight, ignoreInputs: frameIgnoreInputs)) listKind = ListKind.None;
			top -= 2 + Pad;

			if (listEntries.Count == 0)
			{
				UI.DrawText("There aren't any yet: SAVE puts the program there.", theme.FontRegular, FontSize, new Vector2(area.Left + 0.3f, top - 1), Anchor.TextCentreLeft, faintCol);
				return;
			}

			listBounds = new Bounds2D(area.BottomLeft, new Vector2(area.Right, top));
			UI.DrawScrollView(ID_List, listBounds.TopLeft, listBounds.Size, 0.2f, Anchor.TopLeft, theme.ScrollTheme, DrawListEntry, listEntries.Count);
		}

		static void DrawListEntry(Vector2 topLeft, float width, int index, bool isLayoutPass)
		{
			const float height = 3.2f;
			Bounds2D bounds = new(topLeft + Vector2.down * height, topLeft + Vector2.right * width);

			if (!isLayoutPass && bounds.Overlaps(listBounds))
			{
				UIThemeDLS theme = ActiveUITheme;
				bool hover = !frameIgnoreInputs && UI.MouseInsideBounds(bounds) && UI.MouseInsideBounds(listBounds);
				UI.DrawPanel(bounds, hover ? ColHelper.MakeCol(0.24f) : rowColA);
				(string name, string description) = listEntries[index];
				UI.DrawText(name, theme.FontBold, FontSize, bounds.TopLeft + new Vector2(0.6f, -1), Anchor.TextCentreLeft, Color.white);
				UI.DrawText(Shorten(description, 64), theme.FontRegular, FontSize * 0.85f, bounds.TopLeft + new Vector2(0.6f, -2.3f), Anchor.TextCentreLeft, faintCol);

				if (hover && InputHelper.IsMouseDownThisFrame(MouseButton.Left))
				{
					if (listKind == ListKind.Files) OpenFile(name);
					else UseExample(index);
				}
			}

			UI.OverridePreviousBounds(bounds);
		}

		// ---- MEMORY ----

		static List<(string name, uint[] values, int bits)> frameMemories;

		static void DrawMemoryTab(UIThemeDLS theme, Bounds2D area)
		{
			frameMemories = Memories();
			if (frameMemories.Count == 0)
			{
				UI.DrawText("There's no RAM in this chip.", theme.FontRegular, FontSize, new Vector2(area.Left + 0.3f, area.Top - 1), Anchor.TextCentreLeft, faintCol);
				return;
			}

			UI.DrawScrollView(ID_Memory, area.TopLeft, area.Size, Anchor.TopLeft, theme.ScrollTheme, DrawMemory);
		}

		static void DrawMemory(Vector2 topLeft, float width, bool isLayoutPass)
		{
			UIThemeDLS theme = ActiveUITheme;
			const float lineHeight = 1.7f;
			float y = topLeft.y;

			foreach ((string name, uint[] values, int bits) in frameMemories)
			{
				UI.DrawText(name, theme.FontBold, FontSize, new Vector2(topLeft.x + 0.3f, y - lineHeight / 2), Anchor.TextCentreLeft, faintCol);
				y -= lineHeight;
				int digits = (bits + 3) / 4;
				float cellWidth = 0.75f * digits + 0.9f;

				for (int start = 0; start < values.Length; start += 8)
				{
					float x = topLeft.x + 0.3f;
					UI.DrawText(start.ToString("X2"), theme.FontBold, FontSize, new Vector2(x, y - lineHeight / 2), Anchor.TextCentreLeft, faintCol);
					x += 2.6f;
					for (int i = start; i < Mathf.Min(start + 8, values.Length); i++)
					{
						uint value = values[i] & (uint)((1ul << bits) - 1);
						UI.DrawText(value.ToString("X").PadLeft(digits, '0'), theme.FontRegular, FontSize, new Vector2(x, y - lineHeight / 2), Anchor.TextCentreLeft, value == 0 ? faintCol : Color.white);
						x += cellWidth;
					}

					y -= lineHeight;
				}

				y -= lineHeight / 2;
			}

			UI.OverridePreviousBounds(new Bounds2D(new Vector2(topLeft.x, y), topLeft + Vector2.right * width));
		}
	}
}
