// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// RECOVERED: rebuilt from the decompiled build (IL2CPP / Cpp2IL ISIL). Logic follows the shipped code.
using UnityEngine;

// A gate deeper into the mines that only opens for players of Level or more (never for a monster). The
// door swings open while you (let in) are within Reach of it, or while another ape let in is. Someone not
// let in who gets past it (Past, this object's space, or Deeper, in Space's space) is sent back to Back,
// and told what level it takes when they come within Tell At of it.
public class GillaLevelGate : MonoBehaviour
{
	public int level = 100;

	public Transform door;

	public float open = -95f;

	public float swing;

	public Collider doorway;

	public Vector3 middle = Vector3.zero;

	public float reach;

	public float tellAt = 1.7f;

	public Bounds[] past = new Bounds[0];

	public Bounds[] deeper = new Bounds[0];

	public Transform space;

	public Vector3 back = new Vector3(0f, 0f, -1.4f);

	public Vector3 backFacing = Vector3.back;

	public AudioClip[] moveSounds;

	private float angle;

	private float target;

	private float sentAt = -95f;

	private float toldAt;

	private float letInNoted = -100f;

	private Quaternion shut = Quaternion.identity;

	private bool haveShut;

	public static float SentBackAt { get; private set; } = -100f;

	public bool OpenForYou { get; private set; }

	public float Turned => angle;

	private void Awake()
	{
		if (door != null)
		{
			shut = door.localRotation;
			haveShut = true;
		}
	}

	private void Update()
	{
		bool want = false;
		bool decided = false;
		GorillaLocomotion.Player gt = GorillaLocomotion.Player.Instance;
		if (gt != null && gt.headCollider != null)
		{
			Vector3 head = gt.headCollider.transform.position;
			bool monster = MonsterPlayer.IsMonster;
			int now = GillaLevel.Level;
			bool levelled = now >= level;
			if (!levelled && !monster && LetInAtTheDesk()) levelled = true;
			bool letIn = levelled && !monster;
			GillaHud hud = GillaHud.Instance;

			if (!letIn && Inside(head))
			{
				// Past it without being let in: back out in front of it.
				if (Time.time >= sentAt + 1f)
				{
					sentAt = Time.time;
					SentBackAt = Time.time;
					Vector3 to = transform.TransformPoint(back);
					GillaMineZones.Prepare(to);
					GillaTeleport.To(to, transform.TransformDirection(backFacing));
					if (hud != null) hud.Alert(Need(), monster ? NotMonster : "YOU'RE LEVEL " + now, 3f);
				}
			}
			else
			{
				OpenForYou = letIn;
				if (doorway != null && doorway.enabled == letIn) doorway.enabled = !letIn;
				Vector3 mid = transform.TransformPoint(middle);
				float d2 = (head - mid).sqrMagnitude;
				if (d2 <= 1600f)
				{
					decided = true;
					if (letIn && d2 < reach * reach)
					{
						want = true;
					}
					else
					{
						if (!letIn && d2 < tellAt * tellAt && Time.time >= toldAt + 6f)
						{
							toldAt = Time.time;
							if (hud != null) hud.Alert(Need(), monster ? NotMonster : "YOU'RE LEVEL " + now, 3f);
						}
						// Someone else let in, near it, keeps it open too.
						foreach (NetworkApe ape in NetworkApe.All)
						{
							if (ape == null || ape.head == null || !ape.isActiveAndEnabled) continue;
							if (ape.IsLocal || ape.IsMonster) continue;
							if (ape.PlayerLevel < level) continue;
							if ((ape.head.position - mid).sqrMagnitude < reach * reach)
							{
								want = true;
								break;
							}
						}
					}
				}
			}
		}

		if (decided)
		{
			float to = want ? open : 0f;
			if (!Mathf.Approximately(target, to))
			{
				target = to;
				if (door != null && moveSounds != null && moveSounds.Length != 0)
				{
					Sfx.Play(moveSounds, door.position, 0.55f, 0.9f, 1.05f);
				}
			}
		}

		if (door == null || Mathf.Approximately(angle, target)) return;
		if (!haveShut)
		{
			shut = door.localRotation;
			haveShut = true;
		}
		angle = Mathf.MoveTowards(angle, target, swing * Time.deltaTime);
		door.localRotation = shut * Quaternion.AngleAxis(angle, Vector3.up);
	}

	private const string NotMonster = "BE THE APE TO GO IN";

	private string Need()
	{
		return "LEVEL " + level + " REQUIRED";
	}

	public bool Inside(Vector3 p)
	{
		Vector3 local = transform.InverseTransformPoint(p);
		if (past != null)
		{
			for (int i = 0; i < past.Length; i++)
			{
				if (past[i].Contains(local)) return true;
			}
		}
		if (space != null && deeper != null)
		{
			Vector3 q = space.InverseTransformPoint(p);
			for (int i = 0; i < deeper.Length; i++)
			{
				if (deeper[i].Contains(q)) return true;
			}
		}
		return false;
	}

	private static bool LetInAtTheDesk()
	{
		return false;
	}
}
