using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using DLS.Game;
using Seb.Vis.Text.Rendering;

namespace DLS.Graphics
{
	// Everything the help says, as topics in groups (the text is in HelpText.cs). The help menu draws them, and the pages
	// Features A to Z and Guides on GitHub are written from them, so that the game and GitHub say the same thing.
	public static partial class HelpTopics
	{
		public enum BlockKind { Heading, Text, Item, Keys, See }

		public readonly struct Block
		{
			public readonly BlockKind Kind;
			public readonly string Key; // (an item's name, on the left)
			public readonly string Text;
			public readonly Command[] Commands; // (Keys: shown with the player's keys for them)
			public readonly string[] TopicIds; // (See)

			public Block(BlockKind kind, string key, string text, Command[] commands = null, string[] topicIds = null)
			{
				Kind = kind;
				Key = key;
				Text = text;
				Commands = commands;
				TopicIds = topicIds;
			}

			// What's on the left of an item or a line of keys
			public string KeyText => Kind == BlockKind.Keys ? string.Join(", ", Commands.Select(KeyNames)) : Key;
		}

		public sealed class Topic
		{
			public readonly string Id;
			public readonly string Group;
			public readonly string Title;
			public readonly string[] Keywords;
			public readonly Block[] Blocks;
			public bool IsGuide => Group == GuidesGroup;

			// (for searching: lower case, without styles)
			internal readonly string[] titleWords;
			internal readonly string title;
			internal readonly string keywords;
			internal readonly string text;

			public Topic(string id, string group, string title, string[] keywords, Block[] blocks)
			{
				Id = id;
				Group = group;
				Title = title;
				Keywords = keywords;
				Blocks = blocks;
				this.title = Plain(title);
				titleWords = Words(title);
				this.keywords = " " + string.Join(" ", keywords.Select(Plain)) + " ";
				this.text = Plain(string.Join(" ", blocks.Select(b => (b.KeyText ?? "") + " " + (b.Text ?? ""))));
			}
		}

		public const string GuidesGroup = "Guides";
		public static readonly string[] Groups = { "Getting started", "The editor", "Parts", "Wires", "Testing", "Programs and the MPU", "Sharing", "Extras", "Preferences", GuidesGroup, "About" };

		static List<Topic> all;

		// Mistakes in the text, such as a link to a topic that isn't there (the tests check there are none)
		public static readonly List<string> Problems = new();
		static int builtForKeys = -1;

		// (made again when the keys change: they're part of the text)
		public static IReadOnlyList<Topic> All
		{
			get
			{
				if (all == null || builtForKeys != CommandKeys.Version)
				{
					builtForKeys = CommandKeys.Version;
					all = Build();
				}

				return all;
			}
		}

		// Made again each time the help opens
		public static void Refresh()
		{
			builtForKeys = CommandKeys.Version;
			all = Build();
		}

		// The paragraphs of the Tips topic, for the main menu (after the first, which says what they are)
		public const string TipsTopicId = "tips";
		public static IReadOnlyList<string> Tips => Find(TipsTopicId)?.Blocks.Where(b => b.Kind == BlockKind.Text).Skip(1).Select(b => b.Text).ToList() ?? new List<string>();

		public static Topic Find(string id) => id == null ? null : All.FirstOrDefault(t => t.Id == id);

		public static string KeyNames(Command command)
		{
			string names = CommandKeys.GetAllNames(command);
			return names.Length == 0 ? "-" : names; // (the player might have removed the key)
		}

		// Topics that have every word of the query in them, best first: in the title, then in the words that also find a topic, then anywhere.
		// A word ending in s finds the word without it too (datasheets, datasheet). An empty query (or only punctuation) finds everything.
		public static List<Topic> Search(string query)
		{
			string[] words = Words(query);
			if (words.Length == 0) return All.ToList();

			List<(Topic topic, int score, int index)> found = new();
			for (int i = 0; i < All.Count; i++)
			{
				Topic topic = All[i];
				int total = 0;
				foreach (string word in words)
				{
					int score = Score(topic, word);
					if (score == 0 && word.Length > 3 && word.EndsWith("s")) score = Score(topic, word.Substring(0, word.Length - 1));
					if (score == 0)
					{
						total = 0;
						break;
					}

					total += score;
				}

				if (total > 0) found.Add((topic, total, i));
			}

			return found.OrderByDescending(f => f.score).ThenBy(f => f.index).Select(f => f.topic).ToList();
		}

		static int Score(Topic topic, string word)
		{
			if (topic.titleWords.Contains(word)) return 8;
			if (topic.title.Contains(word)) return 5;
			if (topic.keywords.Contains(" " + word)) return 3;
			return topic.text.Contains(word) ? 1 : 0;
		}

		static string Plain(string s) => string.IsNullOrEmpty(s) ? string.Empty : StyledChar.RemoveStyles(s).ToLowerInvariant();
		static string[] Words(string s) => Regex.Split(Plain(s), "[^a-z0-9]+").Where(w => w.Length > 0).ToArray();

		// ---- Reading the text ----

		static readonly Regex InlineKey = new(@"\{(\w+)\}");

		static List<Topic> Build()
		{
			Problems.Clear();
			List<Topic> topics = new();
			string id = null, group = null, title = null;
			string[] keywords = null;
			List<Block> blocks = new();
			StringBuilder paragraph = new();

			foreach (string rawLine in Source.Split('\n'))
			{
				string line = rawLine.TrimEnd('\r', ' ', '\t');

				if (line.StartsWith("@ "))
				{
					EndTopic();
					string[] parts = line.Substring(2).Split('|').Select(p => p.Trim()).ToArray();
					id = parts[0];
					group = parts.Length > 1 ? parts[1] : "";
					title = parts.Length > 2 ? parts[2] : id;
					keywords = parts.Length > 3 ? parts[3].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries) : Array.Empty<string>();
					if (!Groups.Contains(group)) Problems.Add($"{id} is in a group that isn't listed: {group}");
					if (topics.Any(t => t.Id == id)) Problems.Add($"{id} is there twice");
					continue;
				}

				if (id == null) continue;

				if (line.Length == 0)
				{
					EndParagraph();
					continue;
				}

				if (line.StartsWith("# "))
				{
					EndParagraph();
					blocks.Add(new Block(BlockKind.Heading, null, line.Substring(2).Trim()));
				}
				else if (line.StartsWith("- ") && line.Contains(" :: "))
				{
					EndParagraph();
					int split = line.IndexOf(" :: ", StringComparison.Ordinal);
					blocks.Add(new Block(BlockKind.Item, WithKeys(line.Substring(2, split - 2).Trim()), WithKeys(line.Substring(split + 4).Trim())));
				}
				else if (line.StartsWith("! ") && line.Contains(" :: "))
				{
					EndParagraph();
					int split = line.IndexOf(" :: ", StringComparison.Ordinal);
					List<Command> commands = new();
					foreach (string name in line.Substring(2, split - 2).Split(',').Select(n => n.Trim()))
					{
						if (Enum.TryParse(name, out Command command)) commands.Add(command);
						else Problems.Add($"{id} names a command that doesn't exist: {name}");
					}

					blocks.Add(new Block(BlockKind.Keys, null, WithKeys(line.Substring(split + 4).Trim()), commands.ToArray()));
				}
				else if (line.StartsWith("> "))
				{
					EndParagraph();
					string[] ids = line.Substring(2).Split(',').Select(n => n.Trim()).Where(n => n.Length > 0).ToArray();
					blocks.Add(new Block(BlockKind.See, null, null, null, ids));
				}
				else if (line.StartsWith("%prefs "))
				{
					EndParagraph();
					AddPreferences(line.Substring(7).Trim());
				}
				else
				{
					if (paragraph.Length > 0) paragraph.Append(' ');
					paragraph.Append(line.Trim());
				}
			}

			EndTopic();

			// Links to topics that aren't there are left out (rather than showing a button that does nothing)
			HashSet<string> known = new(topics.Select(t => t.Id));
			for (int t = 0; t < topics.Count; t++)
			{
				Topic topic = topics[t];
				if (!topic.Blocks.Any(b => b.Kind == BlockKind.See && b.TopicIds.Any(i => !known.Contains(i)))) continue;
				foreach (string missing in topic.Blocks.Where(b => b.Kind == BlockKind.See).SelectMany(b => b.TopicIds).Where(i => !known.Contains(i))) Problems.Add($"{topic.Id} links to {missing}, which isn't there");
				Block[] fixedBlocks = topic.Blocks.Select(b => b.Kind == BlockKind.See ? new Block(BlockKind.See, null, null, null, b.TopicIds.Where(known.Contains).ToArray()) : b).Where(b => b.Kind != BlockKind.See || b.TopicIds.Length > 0).ToArray();
				topics[t] = new Topic(topic.Id, topic.Group, topic.Title, topic.Keywords, fixedBlocks);
			}

			// In the order of the groups, and within a group in the order of the text
			return topics.Select((topic, index) => (topic, index)).OrderBy(x => Array.IndexOf(Groups, x.topic.Group)).ThenBy(x => x.index).Select(x => x.topic).ToList();

			void EndParagraph()
			{
				if (paragraph.Length == 0) return;
				blocks.Add(new Block(BlockKind.Text, null, WithKeys(paragraph.ToString())));
				paragraph.Clear();
			}

			void EndTopic()
			{
				EndParagraph();
				if (id != null) topics.Add(new Topic(id, group, title, keywords, blocks.ToArray()));
				blocks.Clear();
				id = null;
			}

			void AddPreferences(string pageName)
			{
				if (!Enum.TryParse(pageName, out PreferencesMenu.Page page))
				{
					Problems.Add($"{id} names a page of the preferences that doesn't exist: {pageName}");
					return;
				}

				blocks.Add(new Block(BlockKind.Text, null, PreferencesMenu.PageIntro(page)));
				foreach ((string label, string explanation, string[] options) in PreferencesMenu.DescribePage(page))
				{
					string choices = options != null && options.Length > 1 && options.Length <= 6 ? " (" + string.Join(", ", options) + ")" : "";
					blocks.Add(new Block(BlockKind.Item, label, explanation + choices));
				}
			}
		}

		// ({Version} is the version of the mod, and {Command} the player's keys for it)
		static string WithKeys(string text) => InlineKey.Replace(text, m =>
		{
			if (m.Groups[1].Value == "Version") return Main.ModVersion.ToString();
			if (Enum.TryParse(m.Groups[1].Value, out Command command)) return KeyNames(command);
			Problems.Add("{" + m.Groups[1].Value + "} isn't a command");
			return m.Value;
		});
	}
}
