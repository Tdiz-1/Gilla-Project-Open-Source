// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled IL2CPP build (not the original source; build-only class, no project file before).
// One hand's finger bones (index, pinkie and thumb, three joints each) on an ape's skinned body, found by name
// ("index1_L" ... "thumb3_R", hand "hand_L"/"hand_R"), with their open pose and the axis each joint bends round
// to close toward the palm. Close(hold) bends them round a held toy (ToyHold.Bend), or opens them (null).
using UnityEngine;

public sealed class HoldFingers
{
	private static readonly string[] Chains = new string[] { "index", "pinkie", "thumb" };
	private readonly Transform[] bones = new Transform[9];
	private readonly Quaternion[] open = new Quaternion[9];
	private readonly Vector3[] axes = new Vector3[9];
	private Vector3 outAxis;
	private Vector3 rollAxis;

	public Transform[] Bones => bones;

	public Quaternion[] Open => open;

	// The hand's finger bones under ape (null when the hand or any of the nine bones is missing).
	public static HoldFingers Of(Transform ape, bool left)
	{
		string suffix = left ? "_L" : "_R";
		HoldFingers fingers = new HoldFingers();
		Transform hand = null;
		Transform[] all = ape.GetComponentsInChildren<Transform>(true);
		for (int n = 0; n < all.Length; n++)
		{
			Transform t = all[n];
			if (hand == null && t.name == "hand" + suffix)
			{
				hand = t;
			}
			for (int f = 0; f < 3; f++)
			{
				for (int j = 0; j < 3; j++)
				{
					int i = f * 3 + j;
					if (fingers.bones[i] == null && t.name == Chains[f] + (j + 1).ToString() + suffix)
					{
						fingers.bones[i] = t;
					}
				}
			}
		}
		if (hand == null)
		{
			return null;
		}
		for (int i = 0; i < fingers.bones.Length; i++)
		{
			if (fingers.bones[i] == null)
			{
				return null;
			}
		}
		fingers.Measure(hand, left);
		return fingers;
	}

	// The open pose, and for each joint the (local) axis that bends it in toward the palm.
	private void Measure(Transform hand, bool left)
	{
		Vector3 finger;
		Vector3 palm;
		Vector3 knuckles;
		ApeAvatarDriver.HandFrame(hand, bones[0], bones[3], left, out finger, out palm, out knuckles);
		Vector3 index1 = bones[0].position;
		Vector3 pinkie1 = bones[3].position;
		Vector3 wrist = hand.position;
		Vector3 mid = wrist + (knuckles - wrist) * 0.55f;
		// The palm's middle, a little off the palm (where a thumb closes to).
		Vector3 centre = mid + palm * ((hand.position - knuckles).magnitude * 0.6f);
		Vector3 across = index1 - pinkie1;
		for (int i = 0; i < 9; i++)
		{
			Transform b = bones[i];
			open[i] = b.localRotation;
			Vector3 along;
			if (i % 3 < 2)
			{
				along = bones[i + 1].position - b.position;
			}
			else
			{
				along = b.position - bones[i - 1].position;
			}
			along = along.normalized;
			Vector3 side = across;
			if (i >= 6)
			{
				side = Vector3.Cross(along, centre - b.position);
			}
			Vector3 axis = Vector3.ProjectOnPlane(side, along).normalized;
			// Bend the way that takes the bone toward the palm (the thumb: toward the palm's middle).
			Vector3 bent = Quaternion.AngleAxis(30f, axis) * along;
			Vector3 toward = i > 5 ? centre - b.position : palm;
			if (Vector3.Dot(bent - along, toward) < 0f)
			{
				axis = -axis;
			}
			axes[i] = b.InverseTransformDirection(axis);
		}
		ToyHold.ThumbAxes(bones[6], bones[8], palm, left, out outAxis, out rollAxis);
	}

	// Closes the fingers round hold, or opens them (hold null).
	public void Close(ToyHold hold)
	{
		for (int i = 0; i < 9; i++)
		{
			if (bones[i] != null)
			{
				Transform b = bones[i];
				b.localRotation = hold != null ? open[i] * hold.Bend(i / 3, i % 3, axes[i], outAxis, rollAxis, 1f) : open[i];
			}
		}
	}
}
