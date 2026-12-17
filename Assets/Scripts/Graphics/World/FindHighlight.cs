using DLS.Game;
using Seb.Helpers;
using Seb.Types;
using Seb.Vis;
using UnityEngine;

namespace DLS.Graphics
{
	// Frame around something that has been found, which shrinks to it so that it catches the eye
	public static class FindHighlight
	{
		const float ShrinkDuration = 0.35f;
		const float FadeDuration = 1.5f;
		static readonly Color col = new(1, 0.85f, 0.2f);

		static Bounds2D? target;
		static float startTime;
		static float? fadeStartTime;

		public static void Show(Bounds2D bounds)
		{
			target = bounds;
			startTime = Time.time;
			fadeStartTime = null;
		}

		public static void FadeOut() => fadeStartTime = Time.time;
		public static void Clear() => target = null;

		public static void Draw()
		{
			if (target == null) return;

			float alpha = fadeStartTime == null ? 1 : 1 - (Time.time - fadeStartTime.Value) / FadeDuration;

			if (alpha <= 0)
			{
				Clear();
				return;
			}

			float pixel = InputHelper.WorldCam.orthographicSize * 2 / Screen.height;
			float shrinkT = Mathf.Clamp01((Time.time - startTime) / ShrinkDuration);
			float padding = pixel * (8 + 90 * (1 - shrinkT) * (1 - shrinkT));
			Seb.Vis.Draw.QuadOutline(target.Value.Centre, target.Value.Size + Vector2.one * padding * 2, pixel * 3, new Color(col.r, col.g, col.b, alpha * Mathf.Lerp(0.3f, 1, shrinkT)));
		}
	}
}
