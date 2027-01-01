// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// RECOVERED: rebuilt from the decompiled build (IL2CPP / Cpp2IL ISIL). Logic follows the shipped code.
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// The Christmas stockings' name tags: once a second, each tag shows one player's name (in join order,
// upper case, cut to `longest` letters). Offline the first tag says "YOU"; tags past the last player are blank.
public class GillaStockings : MonoBehaviour
{
	public TextMesh[] names;

	public int longest = 9;

	private float nextAt;

	private void Update()
	{
		if (Time.time < nextAt || names == null)
		{
			return;
		}
		nextAt = Time.time + 1f;
		List<string> who = NetworkApe.All
			.Where(a => a != null && !string.IsNullOrEmpty(a.PlayerName))
			.OrderBy(a => a.owner)
			.Select(a => a.PlayerName)
			.ToList();
		if (who.Count == 0)
		{
			who.Add("YOU");
		}
		for (int i = 0; i < names.Length; i++)
		{
			if (names[i] == null)
			{
				continue;
			}
			string text = i < who.Count ? who[i].ToUpperInvariant() : "";
			if (text.Length > longest)
			{
				text = text.Substring(0, longest);
			}
			if (names[i].text != text)
			{
				names[i].text = text;
			}
		}
	}
}
