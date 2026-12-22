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
	// Menu for choosing when the simulation should pause by itself: when a wire turns on, turns off, changes, or has a certain value
	public static class StopWhenMenu
	{
		const float Width = 40;
		const float Spacing = 0.8f;

		public static readonly UIHandle ID_Kind = new("StopWhen_Kind");
		public static readonly UIHandle ID_Value = new("StopWhen_Value");

		static readonly StopKind[] kindsOfBit = { StopKind.TurnsOn, StopKind.TurnsOff, StopKind.Changes };
		static readonly StopKind[] kindsOfWide = { StopKind.Changes, StopKind.Equals };

		static SimPinPath path;
		static string name;
		static int bits;

		static StopKind[] Kinds(int bitCount) => bitCount == 1 ? kindsOfBit : kindsOfWide;
		public static int KindIndex(StopKind kind, int bitCount) => Array.IndexOf(Kinds(bitCount), kind);

		static string KindName(StopKind kind) => kind switch
		{
			StopKind.TurnsOn => "it turns on",
			StopKind.TurnsOff => "it turns off",
			StopKind.Changes => "it changes",
			_ => "it equals"
		};

		public static void Open(Project project, PinInstance pin, string pinName)
		{
			path = SimPinPath.For(project, pin);
			name = string.IsNullOrWhiteSpace(pinName) ? "?" : pinName;
			bits = (int)pin.bitCount;
			UIDrawer.SetActiveMenu(UIDrawer.MenuType.StopWhen);
		}

		public static void OnMenuOpened()
		{
			UI.GetWheelSelectorState(ID_Kind).index = 0;
			UI.GetInputFieldState(ID_Value).ClearText();
		}

		public static void DrawMenu()
		{
			MenuHelper.DrawBackgroundOverlay();
			Draw.ID panelID = UI.ReservePanel();
			StopKind[] kinds = Kinds(bits);

			using (UI.BeginBoundsScope(true))
			{
				Vector2 topLeft = new(UI.Centre.x - Width / 2, UI.Height * 0.66f);
				MenuHelper.DrawCentredTextWithBackground("STOP WHEN", topLeft, new Vector2(Width, DrawSettings.ButtonHeight), Anchor.TopLeft, new Color(0.46f, 1, 0.54f), Color.clear);
				topLeft = NextPos();
				MenuHelper.DrawLeftAlignTextWithBackground(name, topLeft, new Vector2(Width, 1.5f), Anchor.TopLeft, Color.white, Color.clear);
				topLeft = NextPos();

				string[] options = kinds.Select(KindName).ToArray();
				int kindIndex = Mathf.Clamp(UI.WheelSelector(ID_Kind, options, topLeft, new Vector2(Width, DrawSettings.SelectorWheelHeight), MenuHelper.Theme.OptionsWheel, Anchor.TopLeft), 0, kinds.Length - 1);
				StopKind kind = kinds[kindIndex];
				topLeft = NextPos();

				bool isValid = true;
				ulong value = 0;
				if (kind == StopKind.Equals)
				{
					// (any other key typed while this is open goes into the field)
					UI.GetInputFieldState(ID_Value).SetFocus(true);
					InputFieldState field = MenuHelper.LabeledInputField("Value in hex, like 1C", Color.white, topLeft, new Vector2(Width, DrawSettings.SelectorWheelHeight), ID_Value, IsHexText, 12, true);
					isValid = TryParseHex(field.text, out value);
					topLeft = NextPos();
				}

				MenuHelper.CancelConfirmResult result = MenuHelper.DrawCancelConfirmButtons(topLeft, Width, false, canConfirm: isValid);
				MenuHelper.DrawReservedMenuPanel(panelID, UI.GetCurrentBoundsScope());

				if (result == MenuHelper.CancelConfirmResult.None) return;
				UIDrawer.SetActiveMenu(UIDrawer.MenuType.None);
				if (result == MenuHelper.CancelConfirmResult.Confirm) StopConditions.Add(Project.ActiveProject, new StopCondition(path, kind, value, name));
			}

			static Vector2 NextPos() => UI.PrevBounds.BottomLeft + Vector2.down * Spacing;
		}

		static bool IsHexText(string text) => text.Length <= 10 && text.All(c => Uri.IsHexDigit(c) || c is 'x' or 'X');

		static bool TryParseHex(string text, out ulong value)
		{
			text = text.Trim();
			if (text.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) text = text.Substring(2);
			return ulong.TryParse(text, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out value) && text.Length > 0;
		}
	}

	// The conditions for stopping belong to the tab that they were made in, since they refer to pins of its chip
	public static class StopConditions
	{
		public static void Add(Project project, StopCondition condition)
		{
			project.ActiveTab.StopConditions.Add(condition);
			Simulator.StopConditions.Add(condition);
		}

		public static void Remove(Project project, StopCondition condition)
		{
			project.ActiveTab.StopConditions.Remove(condition);
			Simulator.StopConditions.Remove(condition);
		}

		public static void Clear(Project project)
		{
			project.ActiveTab.StopConditions.Clear();
			Simulator.StopConditions.Clear();
		}

		// Called when another tab is shown
		public static void ShowConditionsOf(ChipTab tab)
		{
			Simulator.StopConditions.Clear();
			foreach (StopCondition c in tab.StopConditions) Simulator.StopConditions.Add(c);
			Simulator.ClearStop();
		}
	}
}
