using System.Collections.Generic;
using System.Linq;
using DLS.Game;
using Seb.Types;
using Seb.Vis;
using Seb.Vis.UI;
using UnityEngine;
using static DLS.Graphics.DrawSettings;

namespace DLS.Graphics
{
	// The help: the topics in groups on the left, with a search field, and the chosen topic on the right (the text is in HelpTopics).
	// F1, MENU: HELP and HELP in the main menu open it at Welcome. Other menus can open it at their own topic (OpenAt), and it goes back to them.
	public static class HelpMenu
	{
		const float MenuWidth = 94;
		const float ListWidth = 28;
		const float ColumnGap = 1.2f;
		const float PageWidth = MenuWidth - ListWidth - ColumnGap;
		const float KeyColumnWidth = 19;
		const float MaxMenuHeight = 64;
		const float TitleHeight = 4;
		const float TopicRowHeight = 2.2f;
		const float TopicRowGap = 0.25f;
		const float GroupHeadingHeight = 2.4f;
		const float SearchHeight = 3.2f;
		const float Pad = 0.9f; // (around the text of a page)
		public const string StartTopicId = "welcome";
		public const string KeysTopicId = "keys";

		static readonly Color headerCol = new(0.46f, 1, 0.54f);
		static readonly Color keyCol = new(1, 0.85f, 0.45f);
		static readonly Color dimCol = new(1, 1, 1, 0.5f);

		static readonly UIHandle ID_Search = new("Help_Search");
		static readonly UIHandle ID_List = new("Help_List");
		static readonly UIHandle ID_Page = new("Help_Page");

		public static HelpTopics.Topic ActiveTopic { get; private set; }
		public static List<HelpTopics.Topic> ListedTopics { get; private set; } = new();
		public static readonly Dictionary<string, Bounds2D> RowsDrawn = new(); // (the rows of the list that can be seen, by topic; for the tests)
		public static Bounds2D ListBounds { get; private set; }
		public static Bounds2D PageBounds { get; private set; }
		public static float PageScrollY => UI.GetScrollbarState(ID_Page).scrollY;
		public static bool GuidesHidden => Main.ActiveAppSettings.HelpGuidesOff; // (PREFERENCES, HELP)
		public static bool IsOpen => UIDrawer.ActiveMenu == UIDrawer.MenuType.Help || MainMenu.IsHelpShown;

		static string searchText = string.Empty;
		static int openedFrame;
		static string pendingTopicId;
		static UIDrawer.MenuType? pendingReturnMenu;
		static UIDrawer.MenuType returnMenu;
		static bool scrollListToActive;
		static readonly Dictionary<(string, int, FontType), List<string>> wrapped = new();

		// Must be called when the menu is opened
		public static void OnMenuOpened()
		{
			HelpTopics.Refresh();
			wrapped.Clear();
			returnMenu = pendingReturnMenu ?? UIDrawer.MenuType.None;
			searchText = string.Empty;
			UI.GetInputFieldState(ID_Search).SetText(string.Empty, false);
			UpdateList();
			UI.GetScrollbarState(ID_List).scrollY = 0;
			ShowTopic(HelpTopics.Find(pendingTopicId) ?? HelpTopics.Find(StartTopicId) ?? HelpTopics.All[0]);
			pendingTopicId = null;
			pendingReturnMenu = null;
			openedFrame = Time.frameCount;
		}

		// Opens the help at a topic (Welcome if there's no such topic). Closing it goes back to the menu that was open.
		public static void OpenAt(string topicId)
		{
			if (IsOpen)
			{
				ShowTopic(HelpTopics.Find(topicId) ?? ActiveTopic);
				return;
			}

			pendingTopicId = topicId;
			if (UIDrawer.ActiveMenu == UIDrawer.MenuType.MainMenu) MainMenu.OpenHelp();
			else
			{
				pendingReturnMenu = UIDrawer.ActiveMenu;
				UIDrawer.SetActiveMenu(UIDrawer.MenuType.Help); // (OnMenuOpened follows when it's drawn)
			}
		}

		public static void DrawMenu()
		{
			if (DrawContents()) UIDrawer.ReturnToMenu(returnMenu);
		}

		static void ShowTopic(HelpTopics.Topic topic)
		{
			if (topic == null) return;
			ActiveTopic = topic;
			UI.GetScrollbarState(ID_Page).scrollY = 0;
			scrollListToActive = true;
		}

		static bool IsSearching => HelpTopics.Search(searchText).Count != HelpTopics.All.Count || searchText.Any(char.IsLetterOrDigit);

		static void UpdateList()
		{
			ListedTopics = HelpTopics.Search(searchText).Where(t => !t.IsGuide || !GuidesHidden).ToList();
		}

		// Returns true if the menu should be closed
		public static bool DrawContents()
		{
			UIThemeDLS theme = ActiveUITheme;
			bool close;

			MenuHelper.DrawBackgroundOverlay();
			Draw.ID panelID = UI.ReservePanel();

			using (UI.BeginBoundsScope(true))
			{
				float menuHeight = Mathf.Min(MaxMenuHeight, UI.Height - 6);
				Vector2 topLeft = UI.Centre + new Vector2(-MenuWidth / 2, menuHeight / 2);
				float bottom = topLeft.y - menuHeight;

				// ---- Search ----
				InputFieldTheme searchTheme = theme.ChipNameInputField;
				searchTheme.font = theme.FontRegular;
				searchTheme.fontSize = theme.FontSizeRegular;
				InputFieldState search = SearchField.Draw("help", ID_Search, searchTheme, topLeft, new Vector2(ListWidth, SearchHeight), "Search the help", 1);
				if (search.text != searchText)
				{
					searchText = search.text;
					UpdateList();
					UI.GetScrollbarState(ID_List).scrollY = 0;
				}

				if (search.focused && KeyboardShortcuts.ConfirmShortcutTriggered && ListedTopics.Count > 0) ShowTopic(ListedTopics[0]);

				// ---- The list of topics ----
				Vector2 listTopLeft = topLeft + Vector2.down * (SearchHeight + 0.6f);
				ListBounds = Bounds2D.CreateFromTopLeftAndSize(listTopLeft, new Vector2(ListWidth, listTopLeft.y - bottom));
				if (scrollListToActive)
				{
					scrollListToActive = false;
					ScrollListTo(ActiveTopic);
				}

				RowsDrawn.Clear();
				UI.DrawScrollView(ID_List, ListBounds.TopLeft, ListBounds.Size, Anchor.TopLeft, theme.ScrollTheme, DrawList);
				if (ListedTopics.Count == 0) UI.DrawText("Nothing found", theme.FontRegular, theme.FontSizeRegular, listTopLeft + new Vector2(1.2f, -1.8f), Anchor.TextCentreLeft, dimCol);

				// ---- The topic ----
				Vector2 pageTopLeft = topLeft + Vector2.right * (ListWidth + ColumnGap);
				UI.DrawPanel(pageTopLeft, new Vector2(PageWidth, TitleHeight), theme.ScrollTheme.backgroundCol, Anchor.TopLeft);
				string group = ActiveTopic.Group.ToUpperInvariant();
				float groupWidth = UI.CalculateTextSize(group, theme.FontSizeRegular, theme.FontRegular).x;
				UI.DrawText(group, theme.FontRegular, theme.FontSizeRegular, pageTopLeft + new Vector2(PageWidth - Pad, -TitleHeight / 2), Anchor.TextCentreRight, dimCol);
				float titleRoom = PageWidth - groupWidth - Pad * 3;
				float titleSize = theme.FontSizeRegular * 1.3f;
				titleSize *= Mathf.Min(1, titleRoom / Mathf.Max(0.01f, UI.CalculateTextSize(ActiveTopic.Title, titleSize, theme.FontBold).x));
				UI.DrawText(ActiveTopic.Title, theme.FontBold, titleSize, pageTopLeft + new Vector2(Pad, -TitleHeight / 2), Anchor.TextCentreLeft, Color.white);

				float buttonsTop = bottom + ButtonHeight;
				Vector2 pageScrollTopLeft = pageTopLeft + Vector2.down * (TitleHeight + 0.4f);
				PageBounds = Bounds2D.CreateFromTopLeftAndSize(pageScrollTopLeft, new Vector2(PageWidth, pageScrollTopLeft.y - buttonsTop - DefaultButtonSpacing));
				UI.DrawScrollView(ID_Page, PageBounds.TopLeft, PageBounds.Size, Anchor.TopLeft, theme.ScrollTheme, DrawPage);

				// ---- Buttons ----
				Vector2 buttonPos = new(pageTopLeft.x, buttonsTop);
				bool canChangeKeys = ActiveTopic.Id == KeysTopicId && UIDrawer.ActiveMenu == UIDrawer.MenuType.Help; // (not from the main menu)
				float buttonWidth = canChangeKeys ? (PageWidth - DefaultButtonSpacing) / 2 : PageWidth;
				if (canChangeKeys)
				{
					if (UI.Button("CHANGE KEYS", theme.ButtonTheme, buttonPos, new Vector2(buttonWidth, ButtonHeight), true, false, false, Anchor.TopLeft))
					{
						ShortcutsMenu.OpenedFromPreferences = false;
						UIDrawer.SetActiveMenu(UIDrawer.MenuType.Shortcuts);
					}

					buttonPos.x += buttonWidth + DefaultButtonSpacing;
				}

				close = UI.Button("CLOSE", theme.ButtonTheme, buttonPos, new Vector2(buttonWidth, ButtonHeight), true, false, false, Anchor.TopLeft);

				MenuHelper.DrawReservedMenuPanel(panelID, UI.GetCurrentBoundsScope());
			}

			bool closeShortcut = KeyboardShortcuts.CancelShortcutTriggered || KeyboardShortcuts.HelpShortcutTriggered;
			return close || (closeShortcut && Time.frameCount > openedFrame);
		}

		// ---- The list ----

		static void DrawList(Vector2 topLeft, float width, bool isLayoutPass)
		{
			UIThemeDLS theme = ActiveUITheme;
			ButtonTheme rowTheme = theme.ButtonTheme;
			rowTheme.font = theme.FontRegular;
			rowTheme.fontSize = theme.FontSizeRegular;
			ButtonTheme activeTheme = theme.ChipLibraryChipToggleOn;
			activeTheme.fontSize = theme.FontSizeRegular;

			bool grouped = !IsSearching;
			string group = null;
			float y = topLeft.y;

			foreach (HelpTopics.Topic topic in ListedTopics)
			{
				if (grouped && topic.Group != group)
				{
					if (group != null) y -= 0.5f;
					group = topic.Group;
					UI.DrawText(group.ToUpperInvariant(), theme.FontBold, theme.FontSizeRegular, new Vector2(topLeft.x + 0.4f, y - GroupHeadingHeight / 2), Anchor.TextCentreLeft, headerCol);
					y -= GroupHeadingHeight;
				}

				bool active = topic == ActiveTopic;
				ButtonTheme buttonTheme = active ? activeTheme : rowTheme;
				string label = Fit(grouped ? ListTitle(topic) : topic.Title, width - 2, buttonTheme.fontSize, buttonTheme.font);
				// (the first pass only measures, before the list is moved by its scroll bar: it mustn't take the clicks)
				if (UI.Button(label, buttonTheme, new Vector2(topLeft.x, y), new Vector2(width, TopicRowHeight), true, false, false, Anchor.TopLeft, true, 0.8f, isLayoutPass) && !isLayoutPass) ShowTopic(topic);

				if (!isLayoutPass)
				{
					Bounds2D row = UI.PrevBounds;
					if (row.Top <= ListBounds.Top && row.Bottom >= ListBounds.Bottom) RowsDrawn[topic.Id] = row;
				}

				y -= TopicRowHeight + TopicRowGap;
			}
		}

		// Under its group's heading, "Preferences: LOOK" is just LOOK
		static string ListTitle(HelpTopics.Topic topic) => topic.Title.StartsWith(topic.Group + ": ") ? topic.Title.Substring(topic.Group.Length + 2) : topic.Title;

		// Moves the list so that the topic's row can be seen
		static void ScrollListTo(HelpTopics.Topic target)
		{
			bool grouped = !IsSearching;
			string group = null;
			float offset = 0;
			foreach (HelpTopics.Topic topic in ListedTopics)
			{
				if (grouped && topic.Group != group)
				{
					if (group != null) offset += 0.5f;
					group = topic.Group;
					offset += GroupHeadingHeight;
				}

				if (topic == target)
				{
					ScrollBarState state = UI.GetScrollbarState(ID_List);
					float view = ListBounds.Height - 2;
					if (offset < state.scrollY + GroupHeadingHeight) state.scrollY = Mathf.Max(0, offset - GroupHeadingHeight);
					else if (offset + TopicRowHeight > state.scrollY + view) state.scrollY = offset + TopicRowHeight - view;
					return;
				}

				offset += TopicRowHeight + TopicRowGap;
			}
		}

		// The text, ending in … if it's too long for the width
		static string Fit(string text, float width, float fontSize, FontType font)
		{
			if (UI.CalculateTextSize(text, fontSize, font).x <= width) return text;
			int length = text.Length;
			while (length > 1 && UI.CalculateTextSize(text.Substring(0, length).TrimEnd() + "\u2026", fontSize, font).x > width) length--;
			return text.Substring(0, length).TrimEnd() + "\u2026";
		}

		// ---- The page ----

		static void DrawPage(Vector2 topLeft, float width, bool isLayoutPass)
		{
			UIThemeDLS theme = ActiveUITheme;
			float lineHeight = LineHeight;
			float x = topLeft.x + Pad;
			float textWidth = width - Pad * 2;
			float y = topLeft.y - Pad * 0.5f;
			HelpTopics.Topic topic = ActiveTopic;

			for (int i = 0; i < topic.Blocks.Length; i++)
			{
				HelpTopics.Block block = topic.Blocks[i];
				switch (block.Kind)
				{
					case HelpTopics.BlockKind.Heading:
						if (i > 0) y -= lineHeight * 0.5f;
						y = DrawLines(Wrap(block.Text, textWidth, theme.FontBold), theme.FontBold, x, y, headerCol) - 0.15f;
						break;
					case HelpTopics.BlockKind.Text:
						if (i > 0 && topic.Blocks[i - 1].Kind is HelpTopics.BlockKind.Item or HelpTopics.BlockKind.Keys) y -= lineHeight * 0.4f;
						y = DrawLines(Wrap(block.Text, textWidth, theme.FontRegular), theme.FontRegular, x, y, Color.white) - lineHeight * 0.4f;
						break;
					case HelpTopics.BlockKind.Item:
					case HelpTopics.BlockKind.Keys:
					{
						float keyBottom = DrawLines(Wrap(block.KeyText, KeyColumnWidth - 1, theme.FontRegular), theme.FontRegular, x, y, keyCol);
						float textBottom = DrawLines(Wrap(block.Text, textWidth - KeyColumnWidth, theme.FontRegular), theme.FontRegular, x + KeyColumnWidth, y, Color.white);
						y = Mathf.Min(keyBottom, textBottom) - 0.25f;
						break;
					}
					case HelpTopics.BlockKind.See:
						y = DrawSeeAlso(block, x, y - lineHeight * 0.4f, textWidth, isLayoutPass);
						break;
				}
			}

			// (a little room under the last line)
			UI.DrawPanel(new Vector2(x, y), new Vector2(0.01f, Pad), Color.clear, Anchor.TopLeft);
		}

		// "See also" with a button for each topic, in as many rows as they need
		static float DrawSeeAlso(HelpTopics.Block block, float x, float y, float textWidth, bool isLayoutPass)
		{
			UIThemeDLS theme = ActiveUITheme;
			float lineHeight = LineHeight;
			ButtonTheme linkTheme = theme.ButtonTheme;
			linkTheme.font = theme.FontRegular;
			linkTheme.fontSize = theme.FontSizeRegular * 0.9f;

			// (no links to guides while they're turned off, except from another guide)
			List<HelpTopics.Topic> targets = block.TopicIds.Select(HelpTopics.Find).Where(t => t != null && !(t.IsGuide && GuidesHidden && ActiveTopic is { IsGuide: false })).ToList();
			if (targets.Count == 0) return y + lineHeight * 0.4f;

			UI.DrawText("See also", theme.FontRegular, theme.FontSizeRegular, new Vector2(x, y - lineHeight / 2), Anchor.TextCentreLeft, dimCol);
			float left = x + KeyColumnWidth;
			float right = x + textWidth;
			float bx = left;
			foreach (HelpTopics.Topic target in targets)
			{
				float w = Mathf.Min(right - left, UI.CalculateTextSize(target.Title, linkTheme.fontSize, linkTheme.font).x + 2);
				if (bx > left && bx + w > right)
				{
					bx = left;
					y -= lineHeight + 0.4f;
				}

				string label = Fit(target.Title, w - 1.6f, linkTheme.fontSize, linkTheme.font);
				if (UI.Button(label, linkTheme, new Vector2(bx, y), new Vector2(w, lineHeight), true, false, false, Anchor.TopLeft, false, 0, isLayoutPass) && !isLayoutPass) ShowTopic(target);
				bx += w + 0.5f;
			}

			return y - lineHeight - 0.4f;
		}

		static float LineHeight => ActiveUITheme.FontSizeRegular * 1.45f;

		static float DrawLines(List<string> lines, FontType font, float x, float y, Color col)
		{
			float fontSize = ActiveUITheme.FontSizeRegular;
			float lineHeight = LineHeight;
			foreach (string line in lines)
			{
				UI.DrawText(line, font, fontSize, new Vector2(x, y - lineHeight / 2), Anchor.TextCentreLeft, col);
				y -= lineHeight;
			}

			return y;
		}

		// (wrapping is kept, since every line is measured word by word)
		static List<string> Wrap(string text, float width, FontType font)
		{
			text ??= string.Empty;
			(string, int, FontType) key = (text, Mathf.RoundToInt(width * 100), font);
			if (!wrapped.TryGetValue(key, out List<string> lines))
			{
				lines = PreferencesMenu.WrapText(text, width, ActiveUITheme.FontSizeRegular, font);
				wrapped[key] = lines;
			}

			return lines;
		}
	}
}
