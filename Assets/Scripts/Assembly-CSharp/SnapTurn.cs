// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP ISIL + ARM64), not the original source.
using System;
using UnityEngine;
using UnityEngine.XR;

public class SnapTurn : MonoBehaviour
{
	public float deadzone = 0.7f;
	[Tooltip("A smooth turn starts past this much stick, and is at full speed with it right over.")]
	public float smoothDeadzone = 0.2f;
	public static Nullable<Vector2> TestStick;
	private bool latched;

	private void Update()
	{
		GorillaLocomotion.Player player = GorillaLocomotion.Player.Instance;
		if (player == null)
		{
			return;
		}
		if (GillaForklift.Driving)
		{
			return;   // the forklift takes the right stick while you drive it
		}
		float x = TestStick.HasValue ? TestStick.Value.x : GillaSticks.Read(XRNode.RightHand, 0f, false).x;
		// the STICK DEADZONE setting (computer) only counts once it's been moved off its normal value
		float stickDeadzone = GillaSticks.DeadzoneIsNormal ? 0f : GillaSticks.Deadzone;
		int mode = GillaTurn.Mode;
		if (mode == 1)
		{
			latched = false;
			float dz = smoothDeadzone > stickDeadzone ? smoothDeadzone : stickDeadzone;
			float over = Mathf.Abs(x) - dz;
			if (over <= 0f)
			{
				return;
			}
			float degPerSec = GillaTurn.DegreesPerSecond;
			float dt = Time.deltaTime;
			player.Turn((x < 0f ? -over : over) / (1f - dz) * degPerSec * dt);
			return;
		}
		if (mode != 0)
		{
			latched = false;
			return;
		}
		float ax = Mathf.Abs(x);
		if (!latched && ax > deadzone)
		{
			float angle = GillaTurn.SnapAngle;
			player.Turn(x < 0f ? -angle : angle);
			latched = true;
			return;
		}
		// let go: back under 0.3, or under the bigger stick deadzone (but never above deadzone - 0.1)
		float release = 0.3f;
		if (!(stickDeadzone < 0.3f))
		{
			release = Mathf.Min(stickDeadzone, deadzone - 0.1f);
		}
		if (ax < release)
		{
			latched = false;
		}
	}
}
