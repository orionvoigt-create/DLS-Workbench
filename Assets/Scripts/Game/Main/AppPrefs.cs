using System;
using DLS.Description;
using DLS.Graphics;
using DLS.SaveSystem;
using UnityEngine;

namespace DLS.Game
{
	// Settings for how the board looks and how editing behaves are the same in every project, so they're kept in the app settings.
	// Each project's description still has a copy of them (set from these when it's opened, and read back whenever it's saved),
	// so every part of the game that reads them there, and older versions of the game, see the same values.
	// Settings that change how chips behave (unwired inputs, same result every run, steps per clock tick, speed) stay with each project.
	public static class AppPrefs
	{
		// The first time this version starts, the shared settings are taken from the project that was open last
		public static void OnStartup()
		{
			if (Main.ActiveAppSettings.SharedPrefsSet) return;

			try
			{
				string last = Main.ActiveAppSettings.LastProject;
				if (!string.IsNullOrEmpty(last) && Loader.ProjectExists(last)) CaptureFrom(Loader.LoadProjectDescription(last));
			}
			catch (Exception e)
			{
				Debug.Log("Couldn't read the settings of the last project: " + e.Message);
			}
		}

		// (before the settings are shown without a project: the ones a new project starts with)
		public static void EnsureSet()
		{
			if (Main.ActiveAppSettings.SharedPrefsSet) return;
			CaptureFrom(new ProjectDescription
			{
				Prefs_ChipPinNamesDisplayMode = PreferencesMenu.DisplayMode_OnHover,
				Prefs_MainPinLabelsDisplayMode = PreferencesMenu.DisplayMode_Always
			});
		}

		// When a project is opened: give it the shared settings (or, the first time, take them from it). Returns true if the project's copy changed.
		public static bool OnProjectOpened(ref ProjectDescription d)
		{
			if (!Main.ActiveAppSettings.SharedPrefsSet)
			{
				CaptureFrom(d);
				return false;
			}

			return ApplyTo(ref d);
		}

		public static bool ApplyTo(ref ProjectDescription d)
		{
			AppSettings s = Main.ActiveAppSettings;
			bool changed = false;
			Set(ref d.Prefs_MainPinLabelsDisplayMode, s.MainPinLabels);
			Set(ref d.Prefs_ChipPinNamesDisplayMode, s.ChipPinNames);
			Set(ref d.Prefs_GridDisplayMode, s.Grid);
			Set(ref d.Prefs_Snapping, s.Snapping);
			Set(ref d.Prefs_StraightWires, s.StraightWires);
			Set(ref d.Prefs_WireColours, s.WireColours);
			Set(ref d.Prefs_HideWireValues, s.HideWireValues);
			Set(ref d.Prefs_HideWireInfo, s.HideWireInfo);
			Set(ref d.Prefs_PlainWireCrossings, s.PlainWireCrossings);
			Set(ref d.Prefs_HideMinimap, s.HideMinimap);
			Set(ref d.Prefs_HideSpeedBar, s.HideSpeedBar);
			Set(ref d.Prefs_NoAutoGateShapes, s.NoAutoGateShapes);
			Set(ref d.Prefs_PartsPanelHidden, s.PartsPanelHidden);
			Set(ref d.Prefs_PartsPanelWidth, s.PartsPanelWidth);
			return changed;

			void Set<T>(ref T field, T value)
			{
				if (Equals(field, value)) return;
				field = value;
				changed = true;
			}
		}

		// Whenever a project's description is saved: its copy of the shared settings becomes the one for every project. Returns true if anything changed.
		public static bool CaptureFrom(in ProjectDescription d)
		{
			bool changed = !Main.ActiveAppSettings.SharedPrefsSet;
			ref AppSettings s = ref Main.ActiveAppSettings;
			s.SharedPrefsSet = true;
			Set(ref s.MainPinLabels, d.Prefs_MainPinLabelsDisplayMode);
			Set(ref s.ChipPinNames, d.Prefs_ChipPinNamesDisplayMode);
			Set(ref s.Grid, d.Prefs_GridDisplayMode);
			Set(ref s.Snapping, d.Prefs_Snapping);
			Set(ref s.StraightWires, d.Prefs_StraightWires);
			Set(ref s.WireColours, d.Prefs_WireColours);
			Set(ref s.HideWireValues, d.Prefs_HideWireValues);
			Set(ref s.HideWireInfo, d.Prefs_HideWireInfo);
			Set(ref s.PlainWireCrossings, d.Prefs_PlainWireCrossings);
			Set(ref s.HideMinimap, d.Prefs_HideMinimap);
			Set(ref s.HideSpeedBar, d.Prefs_HideSpeedBar);
			Set(ref s.NoAutoGateShapes, d.Prefs_NoAutoGateShapes);
			Set(ref s.PartsPanelHidden, d.Prefs_PartsPanelHidden);
			Set(ref s.PartsPanelWidth, d.Prefs_PartsPanelWidth);

			if (changed) Saver.SaveAppSettings(s);
			return changed;

			void Set<T>(ref T field, T value)
			{
				if (Equals(field, value)) return;
				field = value;
				changed = true;
			}
		}

		// A speed setting in percent as a factor (0 means 100%: settings files from before version 1.12.0 don't have them)
		public static float Sens(int percent) => percent <= 0 ? 1 : percent / 100f;
	}
}
