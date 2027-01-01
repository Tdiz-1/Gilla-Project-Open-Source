// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// RECOVERED: rebuilt from the decompiled build (D:\asdasasdsad) ISIL; logic follows the shipped build.
using UnityEngine;

// While this object is enabled (the PvP map room is in use), turns the "off" objects off,
// hides the "hidden" renderers and shows the "seen" renderers. Everything goes back to how it
// was when it is disabled again.
public class GillaPvpMapRoom : MonoBehaviour
{
	public GameObject[] off = new GameObject[0];

	public Renderer[] hidden = new Renderer[0];

	public Renderer[] seen = new Renderer[0];

	private bool[] offWas = new bool[0];

	private bool[] hiddenWas = new bool[0];

	private bool[] seenWas = new bool[0];

	private bool shown;

	private void OnEnable()
	{
		if (shown)
		{
			return;
		}
		shown = true;

		offWas = new bool[off.Length];
		for (int i = 0; i < off.Length; i++)
		{
			if (off[i] != null)
			{
				offWas[i] = off[i].activeSelf;
				off[i].SetActive(false);
			}
		}

		hiddenWas = new bool[hidden.Length];
		for (int i = 0; i < hidden.Length; i++)
		{
			if (hidden[i] != null)
			{
				hiddenWas[i] = hidden[i].enabled;
				hidden[i].enabled = false;
			}
		}

		seenWas = new bool[seen.Length];
		for (int i = 0; i < seen.Length; i++)
		{
			if (seen[i] != null)
			{
				seenWas[i] = seen[i].enabled;
				seen[i].enabled = true;
			}
		}
	}

	private void OnDisable()
	{
		if (!shown)
		{
			return;
		}
		shown = false;

		for (int i = 0; i < off.Length && i < offWas.Length; i++)
		{
			if (off[i] != null)
			{
				off[i].SetActive(offWas[i]);
			}
		}
		for (int i = 0; i < hidden.Length && i < hiddenWas.Length; i++)
		{
			if (hidden[i] != null)
			{
				hidden[i].enabled = hiddenWas[i];
			}
		}
		for (int i = 0; i < seen.Length && i < seenWas.Length; i++)
		{
			if (seen[i] != null)
			{
				seen[i].enabled = seenWas[i];
			}
		}
	}
}
