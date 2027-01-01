// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// RECOVERED: rebuilt from the decompiled build (IL2CPP / Cpp2IL ISIL). Logic follows the shipped code.
using UnityEngine;

// A snowman whose head turns to watch the nearest player (you or another ape) within `sees` metres,
// as long as they're no more than `most` degrees either side of where it faces. Turns at `turnSpeed`
// degrees a second, and back to the front when nobody's there.
public class GillaSnowmanWatch : MonoBehaviour
{
	public Transform head;

	// Where it faces when at rest (its own forward if empty).
	public Transform front;

	public float sees = 9f;

	public float turnSpeed = 35f;

	public float most = 150f;

	private Quaternion rest;

	private Vector3 ahead;

	private float yaw;

	private struct Look
	{
		public Vector3 at;

		public float nearest;

		public float want;
	}

	private void Start()
	{
		if (head == null)
		{
			return;
		}
		rest = head.rotation;
		Vector3 facing = front != null ? front.position - transform.position : transform.forward;
		ahead = Vector3.ProjectOnPlane(facing, Vector3.up).normalized;
	}

	private void LateUpdate()
	{
		if (head == null)
		{
			return;
		}
		Look look = default(Look);
		look.at = head.position;
		look.nearest = sees;
		Camera cam = Camera.main;
		if (cam != null)
		{
			Consider(cam.transform.position, ref look);
		}
		foreach (NetworkApe ape in NetworkApe.All)
		{
			if (ape != null && ape != NetworkApe.Local && ape.head != null)
			{
				Consider(ape.head.position, ref look);
			}
		}
		yaw = Mathf.MoveTowards(yaw, look.want, turnSpeed * Time.deltaTime);
		head.rotation = Quaternion.AngleAxis(yaw, Vector3.up) * rest;
	}

	// Someone at p: the nearest one in sight (0.3 m to `sees`, within `most` degrees) is watched.
	private void Consider(Vector3 p, ref Look look)
	{
		Vector3 flat = Vector3.ProjectOnPlane(p - look.at, Vector3.up);
		float dist = flat.magnitude;
		if (dist < 0.3f || dist >= look.nearest)
		{
			return;
		}
		float angle = Vector3.SignedAngle(ahead, flat, Vector3.up);
		if (Mathf.Abs(angle) > most)
		{
			return;
		}
		look.nearest = dist;
		look.want = angle;
	}
}
