using System;
using System.Collections.Generic;
using System.Linq;
using DLS.Description;
using DLS.Game;
using Seb.Helpers;
using Seb.Types;
using Seb.Vis;
using Seb.Vis.UI;
using UnityEngine;
using static DLS.Graphics.DrawSettings;

namespace DLS.Graphics
{
	// The most recent parts appear around the mouse while a key is held. Letting go over one of them (or just moving in its direction) picks it up.
	public static class RecentPartsRing
	{
		const int SlotCount = 8;
		const float RadiusX = 17;
		const float RadiusY = 12;
		const float CentreRadius = 2.4f; // nothing is chosen as long as the mouse is this close to the centre
		const float SlotHeight = 3.2f;
		const float MinSlotWidth = 9;
		const float MaxSlotWidth = 15;

		public static bool IsOpen { get; private set; }
		public static bool HasUnsavedChanges { get; private set; } // (saved when closing the project, or along with other changes)

		static readonly string[] slots = new string[SlotCount]; // (null if empty)
		static Vector2 centre;
		static int hoveredSlot;
		static int openedFrame;
		static bool hasShownKeyWarning;

		public static void Reset()
		{
			IsOpen = false;
			hasShownKeyWarning = false;
			HasUnsavedChanges = false;
		}

		public static void Close() => IsOpen = false;

		// ---- List of recent parts ----

		// Parts keep their place in the ring, so that you get used to where they are. If there's no space left, then a new one replaces the one which hasn't been used for the longest time.
		public static void NotifyPartUsed(Project project, string name)
		{
			List<RecentPart> parts = project.description.RecentParts ??= new List<RecentPart>();
			parts.RemoveAll(p => !project.chipLibrary.HasChip(p.Name));

			RecentPart newPart = new(name, parts.Count == 0 ? 1 : parts.Max(p => p.LastUse) + 1);
			int index = parts.FindIndex(p => ChipDescription.NameMatch(p.Name, name));

			if (index == -1 && parts.Count >= SlotCount)
			{
				int oldestUse = parts.Min(p => p.LastUse);
				index = parts.FindIndex(p => p.LastUse == oldestUse);
			}

			if (index == -1) parts.Add(newPart);
			else parts[index] = newPart;
			HasUnsavedChanges = true;
		}

		public static void NotifyChipRenamed(Project project, string nameOld, string nameNew)
		{
			List<RecentPart> parts = project.description.RecentParts;
			if (parts == null) return;

			for (int i = 0; i < parts.Count; i++)
			{
				if (ChipDescription.NameMatch(parts[i].Name, nameOld)) parts[i] = new RecentPart(nameNew, parts[i].LastUse);
			}
		}

		static void UpdateSlots(Project project)
		{
			Array.Clear(slots, 0, SlotCount);
			List<string> names = new();
			if (project.description.RecentParts != null) names.AddRange(project.description.RecentParts.Select(p => p.Name));

			// As long as there aren't enough of them, use chips from the bottom bar for the rest
			names.AddRange(project.description.StarredList.Where(s => !s.IsCollection).Select(s => s.Name));
			names = names.Where(project.chipLibrary.HasChip).Distinct(ChipDescription.NameComparer).Take(SlotCount).ToList();
			for (int i = 0; i < names.Count; i++) slots[i] = names[i];
		}

		// ---- Display ----

		public static void Update(Project project)
		{
			if (!IsOpen)
			{
				if (KeyboardShortcuts.RecentPartsShortcutTriggered && project.controller.HasControl) TryOpen(project);
				if (!IsOpen) return;
			}

			if (!project.controller.HasControl || KeyboardShortcuts.CancelShortcutTriggered || InputHelper.IsMouseDownThisFrame(MouseButton.Right))
			{
				IsOpen = false;
				return;
			}

			UpdateHoveredSlot();
			Draw(project);

			bool hasLetGo = !KeyboardShortcuts.RecentPartsKeyHeld;
			bool hasClicked = InputHelper.IsMouseUpThisFrame(MouseButton.Left) && Time.frameCount > openedFrame;
			if (!hasLetGo && !(hasClicked && hoveredSlot != -1)) return;

			IsOpen = false;
			if (hoveredSlot != -1 && CanUse(project, slots[hoveredSlot])) project.controller.StartPlacing(slots[hoveredSlot]);
		}

		static void TryOpen(Project project)
		{
			if (project.IsKeyUsedByCircuit(CommandKeys.GetCharacter(Command.RecentParts)))
			{
				if (!hasShownKeyWarning) Toast.Show(CommandKeys.GetName(Command.RecentParts) + " is used by a KEY chip here");
				hasShownKeyWarning = true;
				return;
			}

			UpdateSlots(project);
			IsOpen = true;
			openedFrame = Time.frameCount;
			ContextMenu.CloseContextMenu();

			// Everything has to be on the screen
			float marginX = RadiusX + MaxSlotWidth / 2 + 0.5f, marginY = RadiusY + SlotHeight / 2 + 0.5f;
			Vector2 mousePos = UI.ScreenToUISpace(InputHelper.MousePos);
			centre = new Vector2(Mathf.Clamp(mousePos.x, marginX, UI.Width - marginX), Mathf.Clamp(mousePos.y, marginY, UI.Height - marginY));
			mouseStartPos = mousePos;
		}

		static Vector2 mouseStartPos;

		static void UpdateHoveredSlot()
		{
			hoveredSlot = -1;
			Vector2 mousePos = UI.ScreenToUISpace(InputHelper.MousePos);

			// Measure from where the mouse was when the ring was opened (which isn't at its centre if that's close to the edge of the screen), unless it's right on top of a part
			for (int i = 0; i < SlotCount; i++)
			{
				if (slots[i] != null && GetSlotBounds(i).PointInBounds(mousePos)) hoveredSlot = i;
			}

			if (hoveredSlot != -1 && (mousePos - mouseStartPos).magnitude > 0.5f) return;
			hoveredSlot = -1;

			Vector2 offset = mousePos - mouseStartPos;
			if (offset.magnitude < CentreRadius || mouseStartPos != centre) return;

			float bestMatch = 0.85f; // (cosine of the angle between the direction of the mouse and that of the part)

			for (int i = 0; i < SlotCount; i++)
			{
				if (slots[i] == null) continue;
				float match = Vector2.Dot((GetSlotCentre(i) - centre).normalized, offset.normalized);
				if (match <= bestMatch) continue;
				bestMatch = match;
				hoveredSlot = i;
			}
		}

		// The first one is at the top, and then clockwise
		static Vector2 GetSlotCentre(int index)
		{
			float angle = index * Mathf.PI * 2 / SlotCount;
			return centre + new Vector2(Mathf.Sin(angle) * RadiusX, Mathf.Cos(angle) * RadiusY);
		}

		static float GetSlotWidth(int index) => Mathf.Clamp(GetTextWidth(slots[index], ActiveUITheme.FontSizeRegular) + 2, MinSlotWidth, MaxSlotWidth);
		static Bounds2D GetSlotBounds(int index) => Bounds2D.CreateFromCentreAndSize(GetSlotCentre(index), new Vector2(GetSlotWidth(index), SlotHeight));
		static float GetTextWidth(string text, float fontSize) => UI.CalculateTextSize(text, fontSize, ActiveUITheme.FontBold).x;
		static bool CanUse(Project project, string name) => project.ViewedChip.CanAddSubchip(name);

		static void Draw(Project project)
		{
			Seb.Vis.Draw.StartLayer(Vector2.zero, 1, true);

			// Dim everything else. (this also makes sure that nothing else reacts to the mouse)
			UI.DrawPanel(UI.Centre, new Vector2(UI.Width * 3, UI.Height * 3), new Color(0, 0, 0, 0.4f));

			UI.DrawCircle(centre, hoveredSlot == -1 ? 0.6f : 0.35f, new Color(1, 1, 1, 0.7f));
			if (hoveredSlot != -1) UI.DrawLine(centre, GetSlotCentre(hoveredSlot), 0.15f, new Color(1, 1, 1, 0.7f));
			if (slots.All(s => s == null)) UI.DrawText("Parts that you place show up here", ActiveUITheme.FontRegular, ActiveUITheme.FontSizeRegular, centre + Vector2.up * 3, Anchor.TextCentre, Color.white);

			for (int i = 0; i < SlotCount; i++)
			{
				if (slots[i] == null) continue;

				bool canUse = CanUse(project, slots[i]);
				Bounds2D bounds = GetSlotBounds(i);
				Color col = project.chipLibrary.GetChipDescription(slots[i]).Colour;
				if (col.a == 0 || ColHelper.Luminance(col) < 0.04f) col = new Color(0.2f, 0.2f, 0.2f);
				Color textCol = ColHelper.ShouldUseBlackText(col) ? Color.black : Color.white;

				if (!canUse)
				{
					col = new Color(0.15f, 0.15f, 0.15f);
					textCol = new Color(1, 1, 1, 0.3f);
				}

				UI.DrawPanel(bounds.Centre, bounds.Size + Vector2.one * (i == hoveredSlot ? 0.7f : 0.3f), i == hoveredSlot && canUse ? Color.white : Color.black);
				UI.DrawPanel(bounds.Centre, bounds.Size, new Color(col.r, col.g, col.b, 1));

				float fontSize = ActiveUITheme.FontSizeRegular * Mathf.Min(1, (bounds.Width - 1) / GetTextWidth(slots[i], ActiveUITheme.FontSizeRegular));
				UI.DrawText(slots[i], ActiveUITheme.FontBold, fontSize, bounds.Centre, Anchor.TextCentre, textCol);
			}
		}
	}
}
