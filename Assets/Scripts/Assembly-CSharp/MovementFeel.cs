// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed from the IL2CPP build (decompiled, not the original source).
using UnityEngine;
using GorillaLocomotion; /* ? Player type assumed to live in GorillaLocomotion namespace */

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
	[Tooltip("Not used any more (Christmas fix): it gave your head and body colliders a material with no friction (Resources/GillaZeroFriction) against everything, floors too, so once your hands left the ground you slid on like ice till you hit a wall. They keep Unity's default friction now, as the shipped game's do.")]
	public bool slideOffWalls = true;

	private const string ZeroFrictionName = "GillaZeroFriction";
	private static PhysicsMaterial zeroFriction;

	private void Awake()
	{

		Apply();
		// (no SlideOffWalls: a frictionless body slid on every floor like ice; measured in the editor: 5.5 m/s held
		// for 2 s and on till a wall, with your hands off the ground. The shipped game's body has default friction.)
	}

	// The head and body colliders get the no-friction material (only if they have none of their own). It
	// changes nothing else: not gravity, speeds, the step or what you can climb.
	private void SlideOffWalls()
	{
		if (!slideOffWalls)
		{
			return;
		}
		Player player = GetComponent<Player>();
		if (player == null)
		{
			return;
		}
		PhysicsMaterial m = ZeroFriction();
		if (player.headCollider != null && player.headCollider.sharedMaterial == null)
		{
			player.headCollider.sharedMaterial = m;
		}
		if (player.bodyCollider != null && player.bodyCollider.sharedMaterial == null)
		{
			player.bodyCollider.sharedMaterial = m;
		}
	}

	// The asset in Resources; made here the same way if it's missing. Bounce is left as the default
	// material's (none, averaged).
	private static PhysicsMaterial ZeroFriction()
	{
		if (zeroFriction != null)
		{
			return zeroFriction;
		}
		zeroFriction = Resources.Load<PhysicsMaterial>(ZeroFrictionName);
		if (zeroFriction == null)
		{
			zeroFriction = new PhysicsMaterial(ZeroFrictionName);
			zeroFriction.dynamicFriction = 0f;
			zeroFriction.staticFriction = 0f;
			zeroFriction.bounciness = 0f;
			zeroFriction.frictionCombine = PhysicsMaterialCombine.Minimum;
			zeroFriction.bounceCombine = PhysicsMaterialCombine.Average;
		}
		return zeroFriction;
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
		player.maxJumpSpeed = maxLaunchSpeed; /* ? field at 0x90; GorillaLocomotion.Player.maxJumpSpeed assumed */
		player.jumpMultiplier = launchMultiplier; /* ? field at 0x94; GorillaLocomotion.Player.jumpMultiplier assumed */
		Rigidbody body = GetComponent<Rigidbody>();
		if (body != null)
		{
			body.interpolation = RigidbodyInterpolation.None;
			body.maxDepenetrationVelocity = wallPushOut;
		}
	}
}
