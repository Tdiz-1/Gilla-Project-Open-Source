// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP ISIL and its ARM64). MonsterDisplay: a monster to look at
// (GILLA-LAB's try-on tube, MONSTERS tab): its catalog prefab's Model alone, under a "Monster_<name>"
// object, with no colliders and no brain; its Animator always animates and fires no events. Shown off
// (only a monster with a tool: the Robot's saw, the Skewer's blades, the Auger's drill, which then play
// their demo), it holds its right arm up in front of it, the palm turned up toward the viewer. Posed()
// is the bounds it takes up (its bones, else its renderers), a little grown, to fit it in a space.
using UnityEngine;

public class MonsterDisplay : MonoBehaviour
{
	public MonsterCatalog.Entry entry;

	public bool showOff;

	private Transform up;

	private Transform lo;

	private Transform end;

	private Transform i1;

	private Transform p1;

	private bool hinge;

	private Vector3 alongUp;

	private Vector3 hingeUp;

	private Vector3 alongLo;

	private Quaternion restRel;

	public static MonsterDisplay Make(MonsterCatalog.Entry e, bool showOff)
	{
		Transform src = e != null && e.prefab != null ? e.prefab.transform.Find("Model") : null;
		if (src == null)
		{
			return null;
		}
		GameObject go = new GameObject("Monster_" + e.name);
		GameObject m = Instantiate(src.gameObject, go.transform, false);
		m.name = "Model";
		foreach (Collider c in m.GetComponentsInChildren<Collider>(true))
		{
			Destroy(c);
		}
		MonsterAnimEvents ev = m.GetComponent<MonsterAnimEvents>();
		if (ev != null)
		{
			ev.brain = null;
			ev.enabled = false;
		}
		MonsterDisplay d = go.AddComponent<MonsterDisplay>();
		d.entry = e;
		RobotSaw saw = m.GetComponent<RobotSaw>();
		SkewerBlades blades = m.GetComponent<SkewerBlades>();
		AugerDrill drill = m.GetComponent<AugerDrill>();
		// Only a monster with a tool to show is shown off.
		d.showOff = showOff && (saw != null || blades != null || drill != null);
		if (saw != null)
		{
			saw.demo = d.showOff;
		}
		if (blades != null)
		{
			blades.demo = d.showOff;
		}
		if (drill != null)
		{
			drill.demo = d.showOff;
		}
		Animator anim = m.GetComponent<Animator>();
		if (anim != null)
		{
			anim.fireEvents = false;
			anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
			anim.Rebind();
			anim.Update(0f);
			anim.Update(0f);
		}

		Transform B(string n)
		{
			foreach (Transform t in m.GetComponentsInChildren<Transform>(true))
			{
				if (t.name == n)
				{
					return t;
				}
			}
			return null;
		}

		d.up = B("upperarm_R");
		d.lo = B("lowerarm_R");
		d.end = B("hand_R");
		d.i1 = B("index1_R");
		d.p1 = B("pinkie1_R");
		// A hinge elbow (MonsterAvatar's), read at rest as a played monster's is.
		d.hinge = e.hingeArms && MonsterAvatar.HingeRestOf(m.transform, go.transform, d.up, d.lo, d.end, out d.alongUp, out d.hingeUp, out d.alongLo, out d.restRel, out float straight, out Quaternion handRest);
		if (d.showOff)
		{
			d.HoldUp();
		}
		return d;
	}

	// Where it is (world): its bones, or its renderers where it has no bones, grown by 8% of its size.
	public static Bounds Posed(GameObject go)
	{
		Bounds b = default(Bounds);
		bool any = false;
		foreach (SkinnedMeshRenderer skin in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
		{
			foreach (Transform bone in skin.bones)
			{
				if (bone == null)
				{
					continue;
				}
				if (any)
				{
					b.Encapsulate(bone.position);
				}
				else
				{
					b = new Bounds(bone.position, Vector3.zero);
				}
				any = true;
			}
		}
		if (!any)
		{
			bool first = true;
			foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
			{
				if (first)
				{
					b = r.bounds;
				}
				else
				{
					b.Encapsulate(r.bounds);
				}
				first = false;
			}
		}
		b.Expand(b.size.magnitude * 0.08f);
		return b;
	}

	private void LateUpdate()
	{
		if (showOff)
		{
			HoldUp();
		}
	}

	// The right arm reaching up and out in front (0.4 of its reach ahead, 0.1 to the right, 0.05 up), then
	// the hand turned so its palm faces up and toward the front.
	private void HoldUp()
	{
		if (up == null || lo == null || end == null)
		{
			return;
		}
		Vector3 fwd = transform.forward;
		Vector3 right = transform.right;
		float reach = (lo.position - up.position).magnitude + (end.position - lo.position).magnitude;
		Vector3 target = up.position + fwd * (reach * 0.4f) + right * (reach * 0.1f) + Vector3.up * (reach * 0.05f);
		if (hinge)
		{
			Vector3 pole = (right * 0.5f + fwd * -0.6f + Vector3.down * 0.6f).normalized;
			// RECOVERY: unsure — the build passes all-zero quaternions for handTo and handRest; identity here,
			// so the project's HingeReach (which turns the hand to lo * handRest) doesn't break the hand.
			MonsterAvatar.HingeReach(up, lo, end, target, alongUp, hingeUp, alongLo, restRel, pole, 1f, Quaternion.identity, Quaternion.identity, false, null);
		}
		else
		{
			MonsterAvatar.Reach(up, lo, end, target, right, -fwd, 1f);
		}
		if (i1 == null || p1 == null || entry == null || entry.palmR.sqrMagnitude < 1e-6f)
		{
			return;
		}
		Vector3 index = i1.position;
		Vector3 pinkie = p1.position;
		Vector3 wrist = end.position;
		Vector3 aim = (fwd + Vector3.up * 1.2f).normalized;
		Vector3 across = Vector3.Cross(-right, aim);
		Vector3 toFingers = (index + pinkie) * 0.5f - wrist;
		Vector3 palm = end.TransformDirection(entry.palmR);
		Vector3 handAcross = Vector3.Cross(palm, toFingers);
		if (toFingers.sqrMagnitude < 1e-8f || across.sqrMagnitude < 1e-6f || handAcross.sqrMagnitude < 1e-6f)
		{
			return;
		}
		Quaternion want = Quaternion.LookRotation(across, aim);
		Quaternion have = Quaternion.LookRotation(handAcross, toFingers);
		end.rotation = want * Quaternion.Inverse(have) * end.rotation;
	}
}
