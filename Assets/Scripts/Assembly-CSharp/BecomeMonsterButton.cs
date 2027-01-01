// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled IL2CPP build (cpp2il ISIL), checked method by method.
using UnityEngine;

public class BecomeMonsterButton : MonoBehaviour
{
	[Tooltip("The monster (MonsterCatalog, 1-based); 0 = back to the ape.")]
	public int monster;
	public Transform[] hands;
	public float radius = 0.13f;
	private float cooldown;
	private Vector3 baseScale;

	private void Start()
	{
		baseScale = transform.localScale;
	}

	private void Update()
	{
		cooldown -= Time.deltaTime;
		transform.localScale = Vector3.Lerp(transform.localScale, baseScale, 1f - Mathf.Exp(Time.deltaTime * -10f));
		if (cooldown <= 0f && hands != null)
		{
			if (MonsterPlayer.Local == null)
			{
				return;
			}
			for (int i = 0; i < hands.Length; i++)
			{
				Transform hand = hands[i];
				if (hand == null)
				{
					continue;
				}
				if ((hand.position - transform.position).sqrMagnitude <= radius * radius)
				{
					Press();
					return;
				}
			}
		}
	}

	public void Click()
	{
		if (cooldown <= 0f)
		{
			if (MonsterPlayer.Local != null)
			{
				Press();
				return;
			}
		}
	}

	private void Press()
	{
		cooldown = 1f;
		transform.localScale = baseScale * 0.8f;
		MonsterPlayer.Local.Become(monster);
	}
}
