// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled IL2CPP build (not the original source).
using System;
using UnityEngine;

[RequireComponent(typeof(PixelLabel))]
public class ShopCountdown : MonoBehaviour
{
	private PixelLabel label;
	private float next;

	private void OnEnable()
	{

		label = GetComponent<PixelLabel>();
		next = 0f;
	}

	private void Update()
	{
		if (Time.unscaledTime < next)
		{
			return;
		}
		next = Time.unscaledTime + 1f;
		string text = Text();
		if (text == label.text)
		{
			return;
		}
		label.text = text;
		label.Redraw();
	}

	public static string Text()
	{
		TimeSpan left = ShopStand.NextStock - DateTime.UtcNow;
		if (left < TimeSpan.Zero)
		{
			left = TimeSpan.Zero;
		}
		string[] values = new string[6];
		string days = "";
		if (left.Days > 0)
		{
			days = left.Days.ToString() + "D ";
		}
		values[0] = days;
		values[1] = left.Hours.ToString("00");
		values[2] = ":";
		values[3] = left.Minutes.ToString("00");
		values[4] = ":";
		values[5] = left.Seconds.ToString("00");
		return "NEW STOCK IN\n*" + string.Concat(values);
	}
}
