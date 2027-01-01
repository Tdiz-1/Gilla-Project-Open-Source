// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP ISIL + ARM64), not the original source.
using UnityEngine;
using GorillaLocomotion;

[DefaultExecutionOrder(-200)]
[RequireComponent(typeof(Player))]
public class MovementFeel : MonoBehaviour
{
	[Tooltip("Earth is 9.81. Lower = floatier.")]
	[Range(4, 12)]
	public float gravity = 7.6f;
	[Tooltip("How much of your arm swing becomes launch speed.")]
	[Range(0.8f, 2)]
	public float launchMultiplier = 1.25f;
	[Tooltip("Cap on launch speed, m/s.")]
	[Range(4, 12)]
	public float maxLaunchSpeed = 7.5f;
	[Tooltip("How fast (m/s) the physics may push your body back out of a wall or ledge it was pushed into. Unity's default, 10, threw you; low eases you out.")]
	[Range(0.5f, 10)]
	public float wallPushOut = 1.5f;

	private void Awake()
	{
		Apply();
	}

	private void OnValidate()
	{
		if (Application.isPlaying)
		{
			Apply();
		}
	}

	private void Apply()
	{
		Physics.gravity = new Vector3(0f, -gravity, 0f);
		Physics.simulationMode = SimulationMode.Update;
		Player player = GetComponent<Player>();
		// the build stores both as one 8-byte pair (lanes swapped by an instruction Cpp2IL can't read)
		player.maxJumpSpeed = maxLaunchSpeed;
		player.jumpMultiplier = launchMultiplier;
		Rigidbody body = GetComponent<Rigidbody>();
		if (body != null)
		{
			body.interpolation = RigidbodyInterpolation.None;
			body.maxDepenetrationVelocity = wallPushOut;
		}
	}
}
