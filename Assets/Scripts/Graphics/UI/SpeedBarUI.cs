using System;
using System.Collections.Generic;
using System.Globalization;
using DLS.Game;
using DLS.Simulation;
using Seb.Helpers;
using Seb.Types;
using Seb.Vis;
using Seb.Vis.UI;
using UnityEngine;
using static DLS.Graphics.DrawSettings;

namespace DLS.Graphics
{
	// Bar at the top of the screen for pausing the simulation, advancing it bit by bit, and choosing its speed
	public static class SpeedBarUI
	{
		public const float Height = 3;
		const float FaultsButtonWidth = 9.5f;
		const float RewindButtonWidth = 7;
		const float BackButtonWidth = 2.5f;
		public const string RewindText = "REWIND";
		public const string BackText = "<";
		const float pad = 0.3f;
		const float buttonSpacing = 0.25f;
		const float sliderWidth = 11;
		const float statusWidth = 14; // (room at the right for PAUSED and the step count)
		const string shortcutTextCol = "<color=#777777ff>";

		// Speeds that can be chosen with the slider (steps per second)
		static readonly int[] speeds = CreateSpeeds();
		static readonly float maxSpeedLog = Mathf.Log10(speeds[^1]);

		// ---- State ----
		static Bounds2D sliderBounds;
		static Vector2 handlePos;
		static bool isDraggingSlider;
		static int displayedSpeed = -1;
		static string displayedSpeedText;
		static int displayedStepCount = -1;
		static string displayedStepCountText;
		static float slowTextTime;
		static string slowText;
		static int keysVersion = -1;
		static string stepText, tickText;
		static float stepButtonWidth, tickButtonWidth;

		public static bool IsVisible(Project project) => !project.description.Prefs_HideSpeedBar;

		public static void DrawBar(Project project)
		{
			bool ignoreInputs = ContextMenu.HasFocus() || InputHelper.IsMouseHeld(MouseButton.Middle);
			UIThemeDLS theme = ActiveUITheme;

			UI.DrawPanel(UI.TopLeft, new Vector2(UI.Width, Height), theme.StarredBarCol, Anchor.TopLeft);
			float centreY = UI.PrevBounds.Centre.y;
			float x = pad;

			// ---- Buttons ----
			if (DrawButton(project.simPaused ? "RUN" : "PAUSE", 6.5f, theme.MenuButtonTheme)) project.TogglePaused();
			UpdateButtonTexts();
			if (DrawButton(stepText, stepButtonWidth, theme.ChipButton)) project.AdvanceStep();
			if (DrawButton(tickText, tickButtonWidth, theme.ChipButton)) project.AdvanceClockTick();

			// ---- Speed ----
			DrawSlider(project, new Vector2(x + 2, centreY), ignoreInputs);
			if (displayedSpeed != project.targetTicksPerSecond)
			{
				displayedSpeed = project.targetTicksPerSecond;
				displayedSpeedText = displayedSpeed.ToString("N0", CultureInfo.InvariantCulture) + " steps/s";
			}

			Vector2 speedTextPos = new(sliderBounds.Max.x + 1.5f, centreY);
			DrawText(displayedSpeedText, speedTextPos, Anchor.TextCentreLeft, Color.white);

			// (the tools at the right come first, and the clock's speed has to fit before them: without "CLOCK" in front of it if needed)
			float toolsLeft = UI.Width - statusWidth - FaultsButtonWidth - RewindButtonWidth - buttonSpacing - (SimHistory.Enabled ? BackButtonWidth + buttonSpacing : 0);
			Vector2 clockTextPos = speedTextPos + Vector2.right * 14f;
			string clockText = project.ClockSpeedText;
			float clockTextWidth = UI.CalculateTextSize("CLOCK " + clockText, theme.FontSizeRegular, theme.FontRegular).x;
			DrawText(clockText, clockTextPos, Anchor.TextCentreLeft, new Color(1, 1, 1, 0.45f), clockTextPos.x + clockTextWidth < toolsLeft - 0.5f ? "CLOCK " : null);

			// ---- Tools at the right ----
			x = toolsLeft;
			if (SimHistory.Enabled)
			{
				bool canGoBack = SimHistory.StepsKept > 0;
				if (UI.Button(BackText, theme.ChipButton, new Vector2(x, centreY), new Vector2(BackButtonWidth, Height - pad * 2), canGoBack, false, false, Anchor.CentreLeft, ignoreInputs: ignoreInputs)) StepBack(project, 1);
				x += BackButtonWidth + buttonSpacing;
			}

			if (DrawButton(RewindText, RewindButtonWidth, SimHistory.Enabled ? theme.MenuButtonTheme : theme.ChipButton)) SimHistory.SetEnabled(!SimHistory.Enabled);
			int faultCount = FaultsPanel.IsOn ? FaultsPanel.CurrentFaults.Count : 0;
			string faultsText = faultCount > 0 ? $"{FaultsPanel.ButtonText} {faultCount}" : FaultsPanel.ButtonText;
			if (DrawButton(faultsText, FaultsButtonWidth, FaultsPanel.IsOn ? theme.MenuButtonTheme : theme.ChipButton)) FaultsPanel.Toggle(project);

			// ---- Status ----
			Vector2 statusPos = new(UI.Width - 0.8f, centreY);
			if (project.simPaused)
			{
				if (displayedStepCount != project.simPausedSingleStepCounter)
				{
					displayedStepCount = project.simPausedSingleStepCounter;
					displayedStepCountText = displayedStepCount.ToString();
				}

				UI.DrawPanel(new Vector2(0, UI.Height - Height), new Vector2(UI.Width, 0.15f), Color.yellow, Anchor.TopLeft);
				DrawText(Simulator.StopReason != null ? "STOPPED" : "PAUSED", statusPos + Vector2.left * 6, Anchor.TextCentreRight, Color.yellow);
				DrawText(displayedStepCountText, statusPos, Anchor.TextCentreRight, Color.white * 0.8f);
			}
			else if (project.IsTooSlowForTargetSpeed)
			{
				const float refreshDelay = 0.5f; // (annoying if it flickers too much)
				if (slowText == null || Mathf.Abs(Time.time - slowTextTime) > refreshDelay)
				{
					slowText = $"only {project.simAvgTicksPerSec.ToString("N0", CultureInfo.InvariantCulture)}/s";
					slowTextTime = Time.time;
				}

				DrawText(slowText, statusPos, Anchor.TextCentreRight, new Color(1, 0.6f, 0.27f));
			}

			return;

			bool DrawButton(string text, float width, ButtonTheme buttonTheme)
			{
				bool pressed = UI.Button(text, buttonTheme, new Vector2(x, centreY), new Vector2(width, Height - pad * 2), true, false, false, Anchor.CentreLeft, ignoreInputs: ignoreInputs);
				x += width + buttonSpacing;
				return pressed;
			}
		}

		// Go back by some steps, with REWIND (which pauses the simulation first, so that it stays there)
		public static void StepBack(Project project, int steps)
		{
			if (!project.simPaused) project.TogglePaused();
			SimHistory.StepBack(steps);
		}

		static void UpdateButtonTexts()
		{
			if (keysVersion == CommandKeys.Version) return;
			keysVersion = CommandKeys.Version;

			(stepText, stepButtonWidth) = Create("STEP", Command.Step);
			(tickText, tickButtonWidth) = Create("TICK", Command.ClockTick);

			static (string text, float width) Create(string name, Command command)
			{
				string key = CommandKeys.GetName(command);
				float textWidth = UI.CalculateTextSize(name + " " + key, ActiveUITheme.ChipButton.fontSize, ActiveUITheme.ChipButton.font).x;
				return ($"{name} {shortcutTextCol}{key}", textWidth + 1.5f);
			}
		}

		static void DrawText(string text, Vector2 pos, Anchor anchor, Color col, string prefix = null)
		{
			if (prefix != null)
			{
				UI.DrawText(prefix, ActiveUITheme.FontRegular, ActiveUITheme.FontSizeRegular, pos, anchor, col);
				pos.x += UI.CalculateTextSize(prefix + ".", ActiveUITheme.FontSizeRegular, ActiveUITheme.FontRegular).x;
			}

			UI.DrawText(text, ActiveUITheme.FontRegular, ActiveUITheme.FontSizeRegular, pos, anchor, col);
		}

		static void DrawSlider(Project project, Vector2 centreLeft, bool ignoreInputs)
		{
			const float trackHeight = 0.35f;
			const float handleWidth = 0.7f;
			const float handleHeight = 1.7f;
			sliderBounds = new Bounds2D(centreLeft + Vector2.down * Height / 2, centreLeft + new Vector2(sliderWidth, Height / 2));

			// ---- Input ----
			Bounds2D inputBounds = new(sliderBounds.Min + Vector2.left * handleWidth, sliderBounds.Max + Vector2.right * handleWidth);
			bool mouseOver = !ignoreInputs && UI.MouseInsideBounds(inputBounds);
			if (mouseOver && InputHelper.IsMouseDownThisFrame(MouseButton.Left)) isDraggingSlider = true;

			if (isDraggingSlider)
			{
				float mouseT = Mathf.InverseLerp(sliderBounds.Min.x, sliderBounds.Max.x, UI.ScreenToUISpace(InputHelper.MousePos).x);
				project.description.Prefs_SimTargetStepsPerSecond = GetClosestSpeed(mouseT);

				if (!InputHelper.IsMouseHeld(MouseButton.Left))
				{
					isDraggingSlider = false;
					project.SaveCurrentProjectDescription();
				}
			}

			// ---- Draw ----
			float t = Mathf.Clamp01(Mathf.Log10(project.targetTicksPerSecond) / maxSpeedLog);
			handlePos = centreLeft + Vector2.right * (t * sliderWidth);
			Color handleCol = isDraggingSlider || mouseOver ? Color.white : ColHelper.MakeCol(0.8f);

			UI.DrawPanel(centreLeft, new Vector2(sliderWidth, trackHeight), ColHelper.MakeCol(0.3f), Anchor.CentreLeft);
			UI.DrawPanel(centreLeft, new Vector2(t * sliderWidth, trackHeight), ActiveUITheme.MenuButtonTheme.buttonCols.normal, Anchor.CentreLeft);
			UI.DrawPanel(handlePos, new Vector2(handleWidth, handleHeight), handleCol);
		}

		public static void Reset() => isDraggingSlider = false;

		static int GetClosestSpeed(float sliderT)
		{
			float speedLog = sliderT * maxSpeedLog;
			int closest = speeds[0];

			foreach (int speed in speeds)
			{
				if (Mathf.Abs(Mathf.Log10(speed) - speedLog) < Mathf.Abs(Mathf.Log10(closest) - speedLog)) closest = speed;
			}

			return closest;
		}

		// Round numbers from one to a million
		static int[] CreateSpeeds()
		{
			const int max = 1000000;
			double[] steps = { 1, 1.2, 1.5, 2, 2.5, 3, 4, 5, 6, 8 };
			List<int> result = new();

			for (int magnitude = 1; magnitude < max; magnitude *= 10)
			{
				foreach (double step in steps)
				{
					double speed = step * magnitude;
					if (Math.Abs(speed - Math.Round(speed)) < 0.001) result.Add((int)Math.Round(speed));
				}
			}

			result.Add(max);
			return result.ToArray();
		}
	}
}
