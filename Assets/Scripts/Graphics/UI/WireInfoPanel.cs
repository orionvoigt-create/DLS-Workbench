using System.Collections.Generic;
using DLS.Game;
using Seb.Helpers;
using Seb.Vis;
using Seb.Vis.UI;
using UnityEngine;

namespace DLS.Graphics
{
	// Shows info about a wire after pointing at it for a moment
	public static class WireInfoPanel
	{
		const float Delay = 0.25f;
		const int MaxLinesPerSection = 8;
		const float LineHeight = 1.9f;
		const float Padding = 1;

		static WireInstance hoveredWire;
		static float hoverStartTime;
		static int lastFrame;
		static WireInfo info;

		// All text of the panel (except for the value, since that can change at any time)
		static readonly List<(string text, Color col, float indent)> lines = new();
		static float width;

		static readonly Color HeaderCol = new(0.46f, 1, 0.54f);
		static readonly Color ValueCol = new(1, 0.8f, 0.2f);
		static readonly Color DimCol = new(0.7f, 0.7f, 0.7f);

		public static void DrawIfHovering(Project project)
		{
			WireInstance wire = GetWireUnderMouse(project);

			// (if not drawn in the previous frame, then a menu was open)
			if (wire != hoveredWire || Time.frameCount - lastFrame > 1)
			{
				hoveredWire = wire;
				hoverStartTime = Time.time;
				info = null;
			}

			lastFrame = Time.frameCount;
			if (wire == null || Time.time - hoverStartTime < Delay) return;

			if (info == null || !info.IsFor(wire, project.ViewedChip))
			{
				info = new WireInfo(project.ViewedChip, wire);
				CreateLines();
			}

			DrawPanel();
		}

		static WireInstance GetWireUnderMouse(Project project)
		{
			ChipInteractionController controller = project.controller;
			bool isBusy = ContextMenu.IsOpen || InteractionState.MouseIsOverUI || controller.IsPlacingOrMovingElementOrCreatingWire || controller.IsCreatingSelectionBox || controller.wireToEdit != null;
			if (isBusy || project.description.Prefs_HideWireInfo) return null;

			return InteractionState.ElementUnderMouse is WireInstance { IsFullyConnected: true } wire ? wire : null;
		}

		static void CreateLines()
		{
			lines.Clear();
			string textIfEmpty = info.Shared.Count == 0 ? "NOTHING" : null;
			AddSection("FROM", info.From, textIfEmpty);
			AddSection("TO", info.To, textIfEmpty);
			AddSection("BOTH WAYS", info.Shared, null);

			width = CalculateWidth(info.Title);
			foreach ((string text, Color _, float indent) in lines) width = Mathf.Max(width, CalculateWidth(text) + indent);
		}

		static void AddSection(string header, List<string> entries, string textIfEmpty)
		{
			if (entries.Count == 0 && textIfEmpty == null) return;

			lines.Add((header, HeaderCol, 0));
			if (entries.Count == 0) lines.Add((textIfEmpty, DimCol, 1));

			// (don't say '+ 1 more' if that takes just as much space as the entry itself)
			int count = entries.Count <= MaxLinesPerSection ? entries.Count : MaxLinesPerSection - 1;
			for (int i = 0; i < count; i++) lines.Add((entries[i], Color.white, 1));
			if (count < entries.Count) lines.Add(($"+ {entries.Count - count} more", DimCol, 1));
		}

		static float CalculateWidth(string text) => Draw.CalculateTextBoundsSize(text, DrawSettings.ActiveUITheme.FontSizeRegular, DrawSettings.ActiveUITheme.FontBold).x;

		static void DrawPanel()
		{
			DrawSettings.UIThemeDLS theme = DrawSettings.ActiveUITheme;
			Vector2 size = new(Mathf.Max(width, CalculateWidth(info.Value)) + Padding * 2, (lines.Count + 2) * LineHeight + Padding * 2 - 0.4f);

			// Place next to the mouse, on whichever side has enough space
			const float offset = 2;
			Vector2 mousePos = UI.ScreenToUISpace(InputHelper.MousePos);
			Vector2 topLeft = mousePos + new Vector2(offset, -offset);
			if (topLeft.x + size.x > UI.Width) topLeft.x = mousePos.x - offset - size.x;
			if (topLeft.y - size.y < DrawSettings.InfoBarHeight) topLeft.y = mousePos.y + offset + size.y;

			// If it fits neither below nor above the mouse, then it goes beside it. Never cover the speed bar, since that would make both of them unreadable.
			float maxTop = UI.Height - (SpeedBarUI.IsVisible(Project.ActiveProject) ? SpeedBarUI.Height : 0) - 0.5f;
			topLeft = new Vector2(Mathf.Max(0, topLeft.x), Mathf.Min(maxTop, topLeft.y));

			Draw.StartLayer(Vector2.zero, 1, true);
			UI.DrawPanel(topLeft + new Vector2(-0.15f, 0.15f), size + Vector2.one * 0.3f, Color.black, Anchor.TopLeft);
			UI.DrawPanel(topLeft, size, ColHelper.MakeCol(0.16f), Anchor.TopLeft);

			Vector2 pos = topLeft + new Vector2(Padding, -Padding - LineHeight / 2 + 0.2f);
			DrawLine(info.Title, Color.white, 0);
			DrawLine(info.Value, ValueCol, 0);
			foreach ((string text, Color col, float indent) in lines) DrawLine(text, col, indent);

			void DrawLine(string text, Color col, float indent)
			{
				UI.DrawText(text, theme.FontBold, theme.FontSizeRegular, pos + Vector2.right * indent, Anchor.TextCentreLeft, col);
				pos.y -= LineHeight;
			}
		}
	}
}
