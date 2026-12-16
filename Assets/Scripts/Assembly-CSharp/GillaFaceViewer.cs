// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed for the restored project from the shipped build's metadata (no method bodies survived).
// GillaFaceViewer: the pivot under a turning menu stand (SpawnFit/MenuStands/MenuStand6..10Pivot). With
// nobody near it turns slowly round on its own (idleSpin); once your head comes within `near` metres it
// swings round, at most turnSpeed degrees a second and easing in at the end, till its board faces you
// (the boards face their transform's -Z: frontIsBack). It only turns about its parent's up, so the
// stand never tips; everything on it (the board, its screen and buy key, its signs) turns with it.
using UnityEngine;

public class GillaFaceViewer : MonoBehaviour
{
	[Tooltip("Within this many metres it turns to face you.")]
	public float near = 6f;

	[Tooltip("Idle spin (degrees a second) while nobody's near; 0 = stand still.")]
	public float idleSpin = 18f;

	[Tooltip("How fast it turns to face you (degrees a second at most).")]
	public float turnSpeed = 140f;

	[Tooltip("The side that should face the player: true = the transform's -Z (the menu stands' boards), false = +Z.")]
	public bool frontIsBack = true;

	private float yaw;
	// Its pose as placed, and its yaw then: it turns from there about its parent's up.
	private Quaternion placed;
	private float placedYaw;
	private bool known;
	// How fast it was turning (eases between the idle spin and facing you).
	private float rate;

	private void OnEnable()
	{
		if (!known)
		{
			placed = transform.localRotation;
			placedYaw = YawOf(placed * Vector3.forward);
			known = true;
		}
		yaw = YawOf(transform.localRotation * Vector3.forward);
		rate = 0f;
	}

	private void Update()
	{
		float dt = Time.deltaTime;
		if (dt <= 0f)
		{
			return;
		}
		Vector3 viewer;
		bool someone = Viewer(out viewer);
		Transform parent = transform.parent;
		Vector3 local = parent != null ? parent.InverseTransformPoint(viewer) : viewer;
		Vector3 here = transform.localPosition;
		Vector3 to = local - here;
		to.y = 0f;
		float range = near;
		if (parent != null)
		{
			// near is in metres: the parent's scale counts
			float s = parent.lossyScale.x;
			if (s > 0.0001f)
			{
				range /= s;
			}
		}
		if (someone && to.sqrMagnitude > 0.0001f && to.sqrMagnitude < range * range)
		{
			// its front (+Z, or -Z for a board on the back) round to you
			float want = YawOf(frontIsBack ? -to : to);
			float delta = Mathf.DeltaAngle(yaw, want);
			// full speed far off, slowing over the last 30 degrees so it settles instead of snapping
			float ease = Mathf.Clamp01(Mathf.Abs(delta) / 30f) * 0.85f + 0.15f;
			float speedNow = turnSpeed * ease;
			rate = Mathf.MoveTowards(rate, speedNow, turnSpeed * 4f * dt);
			float step = Mathf.Min(Mathf.Abs(delta), rate * dt);
			yaw += Mathf.Sign(delta) * step;
		}
		else
		{
			// nobody near: drift into the idle spin
			rate = Mathf.MoveTowards(rate, Mathf.Abs(idleSpin), turnSpeed * dt);
			yaw += Mathf.Sign(idleSpin) * Mathf.Min(rate, Mathf.Abs(idleSpin)) * dt;
		}
		yaw = Mathf.Repeat(yaw, 360f);
		transform.localRotation = Quaternion.AngleAxis(yaw - placedYaw, Vector3.up) * placed;
	}

	// The local player's eyes (the camera's, else the rig's head).
	private static bool Viewer(out Vector3 at)
	{
		Camera cam = Camera.main;
		if (cam != null)
		{
			at = cam.transform.position;
			return true;
		}
		GorillaLocomotion.Player player = GorillaLocomotion.Player.Instance;
		if (player != null && player.headCollider != null)
		{
			at = player.headCollider.transform.position;
			return true;
		}
		at = Vector3.zero;
		return false;
	}

	private static float YawOf(Vector3 v)
	{
		return Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg;
	}
}
