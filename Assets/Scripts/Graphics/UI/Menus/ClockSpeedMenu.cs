using System;
using System.Globalization;
using System.Linq;
using DLS.Game;
using DLS.Simulation;
using Seb.Vis;
using Seb.Vis.UI;
using UnityEngine;

namespace DLS.Graphics
{
	// Menu for giving a CLOCK a speed of its own
	public static class ClockSpeedMenu
	{
		const float Width = 48;
		const float Spacing = 0.8f;
		const int MaxInputLength = 9;

		public static readonly UIHandle ID_Speed = new("ClockSpeedMenu_Speed");

		static readonly string[] CommonSpeeds = { "0.5", "1", "2", "5", "10", "50", "100", "1000" };
		static readonly Func<string, bool> validator = text => text.Length <= MaxInputLength && text.All(c => c is >= '0' and <= '9' or '.') && text.Count(c => c == '.') <= 1;

		static SubChipInstance clock;

		public static void OnMenuOpened()
		{
			clock = (SubChipInstance)ContextMenu.interactionContext;
			uint speed = clock.InternalData[0];

			InputFieldState field = UI.GetInputFieldState(ID_Speed);
			field.SetText(speed == 0 ? string.Empty : ClockSpeed.ToHertz(speed).ToString(CultureInfo.InvariantCulture));
			field.SetFocus(true);
			field.SelectAll();
		}

		public static void DrawMenu()
		{
			MenuHelper.DrawBackgroundOverlay();
			Draw.ID panelID = UI.ReservePanel();

			using (UI.BeginBoundsScope(true))
			{
				Vector2 topLeft = new(UI.Centre.x - Width / 2, UI.Height * 0.68f);
				Vector2 rowSize = new(Width, DrawSettings.SelectorWheelHeight);

				UI.GetInputFieldState(ID_Speed).SetFocus(true);
				InputFieldState field = MenuHelper.LabeledInputField("Speed of this clock (in Hz)", Color.white, topLeft, rowSize, ID_Speed, validator, 13, true);
				topLeft = NextPos();

				int pressed = MenuHelper.DrawOptions(CommonSpeeds, Array.IndexOf(CommonSpeeds, field.text), topLeft, Width);
				if (pressed != -1) field.SetText(CommonSpeeds[pressed]);
				topLeft = NextPos();

				if (MenuHelper.DrawOptions(new[] { "SAME AS THE OTHER CLOCKS" }, field.text.Length == 0 ? 0 : -1, topLeft, Width) == 0) field.SetText(string.Empty);
				topLeft = NextPos();

				// Let player know what this will do
				bool isValid = TryGetSpeed(field.text, out uint speed);
				(string hint, bool isWarning) = GetHint(speed, isValid);
				MenuHelper.DrawLeftAlignTextWithBackground(hint, topLeft, new Vector2(Width, 1.5f), Anchor.TopLeft, isWarning ? DrawSettings.ActiveTheme.PinTagNumberCol : Color.gray, Color.clear);
				topLeft = NextPos();

				MenuHelper.CancelConfirmResult result = MenuHelper.DrawCancelConfirmButtons(topLeft, Width, false, canConfirm: isValid);
				MenuHelper.DrawReservedMenuPanel(panelID, UI.GetCurrentBoundsScope());

				if (result == MenuHelper.CancelConfirmResult.None) return;
				UIDrawer.SetActiveMenu(UIDrawer.MenuType.None);
				if (result == MenuHelper.CancelConfirmResult.Confirm) Project.ActiveProject.NotifyClockSpeedChanged(clock, speed);
			}

			static Vector2 NextPos() => UI.PrevBounds.BottomLeft + Vector2.down * Spacing;
		}

		// The speed is zero if this clock should run at the same speed as all the others
		static bool TryGetSpeed(string text, out uint speed)
		{
			speed = 0;
			if (text.Length == 0) return true;
			if (!double.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out double hertz)) return false;
			if (hertz is < ClockSpeed.MinHertz or > ClockSpeed.MaxHertz) return false;
			speed = ClockSpeed.FromHertz(hertz);
			return true;
		}

		static (string text, bool isWarning) GetHint(uint speed, bool isValid)
		{
			if (!isValid) return ($"This can be {ClockSpeed.MinHertz.ToString(CultureInfo.InvariantCulture)} to {ClockSpeed.MaxHertz.ToString("0", CultureInfo.InvariantCulture)} Hz", true);
			if (speed == 0) return ("Uses the speed that's shown at the top", false);

			// It takes at least two steps for a clock to go on and off again
			double maxHertz = Project.ActiveProject.targetTicksPerSecond / 2.0;
			if (ClockSpeed.ToHertz(speed) > maxHertz) return ($"Only reaches {Project.FormatFrequency(maxHertz)} unless you raise the steps/s", true);
			return ("Isn't affected by the speed at the top", false);
		}
	}
}
