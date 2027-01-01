// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// RECOVERY: rebuilt from the decompiled build (Cpp2IL ISIL/ARM64 of the shipped IL2CPP binary). See RECOVERY notes for guesses.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

[DefaultExecutionOrder(500)]
public class GillaPiano : MonoBehaviour
{
	private struct Finger
	{
		public int key;

		public bool seen;

		public Vector3 last;

		public float speed;

		public float depth;
	}

	private class Voice
	{
		public AudioSource source;

		public int key = -1;

		public bool held;

		public float loud;

		public float level;

		public float started;

		public float fade;
	}

	private struct Due
	{
		public float at;

		public int key;

		public int loud;
	}

	public MeshFilter body;

	public AudioClip[] clips;

	public int[] clipNotes;

	[Range(0f, 1f)]
	public float volume = 0.85f;

	public float minDistance = 1.5f;

	public float maxDistance = 26f;

	public float travel = 0.0085f;

	public float reach = 0.023f;

	// Key 0 is A0 (88-key piano): the white keys of one octave starting at A.
	private static readonly int[] WhiteSteps = new int[7] { 0, 2, 3, 5, 7, 8, 10 };

	private static readonly List<GillaPiano> all = new List<GillaPiano>();

	private readonly Finger[] fingers = new Finger[3];

	private readonly float[] down = new float[88];

	private readonly float[] target = new float[88];

	private readonly float[] othersUntil = new float[88];

	private readonly List<Due> due = new List<Due>();

	private readonly int[] queued = new int[8];

	private int queuedCount;

	private float queuedAt;

	private float nextTips;

	private Transform[] tips;

	private Voice[] voices;

	private Mesh mesh;

	private Vector3[] rest;

	private Vector3[] moved;

	private int[][] keyVertices;

	private bool sounding;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void Forget()
	{
		all.Clear();
	}

	private void OnEnable()
	{
		if (!all.Contains(this))
		{
			all.Add(this);
		}
		for (int i = 0; i < fingers.Length; i++)
		{
			fingers[i] = new Finger { key = -1 };
		}
	}

	private void OnDisable()
	{
		all.Remove(this);
		for (int i = 0; i < fingers.Length; i++)
		{
			Let(i);
		}
		Send();
		due.Clear();
		Array.Clear(othersUntil, 0, 88);
		Array.Clear(down, 0, 88);
		if (mesh != null)
		{
			Array.Copy(rest, moved, rest.Length);
			mesh.vertices = moved;
		}
		if (voices != null)
		{
			for (int i = 0; i < voices.Length; i++)
			{
				Voice v = voices[i];
				if (v.source != null)
				{
					v.source.Stop();
				}
				v.key = -1;
			}
		}
		sounding = false;
	}

	private void OnDestroy()
	{
		if (mesh != null)
		{
			Destroy(mesh);
		}
	}

	private void LateUpdate()
	{
		Arrive();
		for (int hand = 0; hand < 2; hand++)
		{
			Vector3 at;
			if (Tip(hand, out at))
			{
				Touch(hand, body.transform.InverseTransformPoint(at));
			}
			else
			{
				Let(hand);
			}
		}
		Click();
		if (queuedCount >= 1 && Time.unscaledTime - queuedAt >= 0.05f)
		{
			Send();
		}
		Move(Time.unscaledDeltaTime);
		if (sounding)
		{
			Fade(Time.unscaledDeltaTime);
		}
	}

	private bool Tip(int hand, out Vector3 at)
	{
		at = default;
		if (GillaOneArm.Resting(hand))
		{
			return false;
		}
		if (MonsterPlayer.IsMonster)
		{
			if (!MonsterPlayer.Fingertip(hand == 1, out at))
			{
				return false;
			}
		}
		else
		{
			if (tips == null || tips.Length < 2 || tips[0] == null || tips[1] == null)
			{
				if (Time.unscaledTime < nextTips)
				{
					return false;
				}
				nextTips = Time.unscaledTime + 1f;
				tips = PressKey.Fingertips;
				if (tips == null || tips.Length < 2 || tips[0] == null || tips[1] == null)
				{
					return false;
				}
			}
			at = tips[hand].position;
		}
		return (at - body.transform.position).sqrMagnitude < 4.41f;
	}

	private void Touch(int f, Vector3 p)
	{
		float dt = Time.unscaledDeltaTime;
		Vector2 vel = Vector2.zero;
		if (fingers[f].seen)
		{
			vel = new Vector2(p.x - fingers[f].last.x, p.y - fingers[f].last.y) / Mathf.Max(dt, 0.0001f);
		}
		fingers[f].speed = Mathf.Max(Mathf.Max(-vel.y, Mathf.Abs(vel.x) * 0.6f), fingers[f].speed * 0.6f);
		fingers[f].last = p;
		fingers[f].seen = true;
		float thick = reach * Mathf.Clamp(MonsterPlayer.ApeSize, 0.5f, 2f);
		int key = KeyAt(p, fingers[f].key, thick);
		if (key != fingers[f].key)
		{
			Lift(f);
			if (key < 0)
			{
				return;
			}
			float h = (fingers[f].speed - 0.05f) / 0.85f;
			float hard = h < 0f ? 0.45f : (h > 1f ? 1f : 0.45f + h * 0.55f);
			Press(f, key, hard);
		}
		else if (key < 0)
		{
			return;
		}
		fingers[f].depth = Mathf.Clamp((thick + Top(key) + 0.002f - p.y) / 0.012f, 0.5f, 1f);
	}

	private void Click()
	{
		Mouse m = Mouse.current;
		Camera cam = null;
		if (!XRSettings.isDeviceActive && m != null && m.leftButton.isPressed)
		{
			cam = Camera.main;
		}
		int key;
		if (cam == null)
		{
			fingers[2].seen = false;
			key = -1;
		}
		else
		{
			Ray ray = cam.ScreenPointToRay(m.position.ReadValue());
			if (!m.leftButton.wasPressedThisFrame && !fingers[2].seen)
			{
				key = -1;
			}
			else if ((ray.origin - body.transform.position).sqrMagnitude >= 36f)
			{
				key = -1;
			}
			else
			{
				key = KeyAlong(ray);
			}
			fingers[2].seen = fingers[2].seen || key >= 0;
		}
		if (key != fingers[2].key)
		{
			Lift(2);
			if (key >= 0)
			{
				Press(2, key, 0.75f);
			}
		}
		fingers[2].depth = 1f;
	}

	private void Let(int f)
	{
		Lift(f);
		fingers[f].seen = false;
		fingers[f].speed = 0f;
	}

	private void Press(int f, int key, float hard)
	{
		fingers[f].key = key;
		int loud = Mathf.Clamp(Mathf.RoundToInt(hard * 15f), 1, 15);
		Strike(key, loud);
		Tell(key, loud);
		if (f <= 1)
		{
			InputDevices.GetDeviceAtXRNode(f == 0 ? XRNode.LeftHand : XRNode.RightHand).SendHapticImpulse(0u, hard * 0.3f + 0.12f, 0.02f);
		}
	}

	private void Lift(int f)
	{
		int key = fingers[f].key;
		if (key < 0)
		{
			return;
		}
		fingers[f].key = -1;
		for (int i = 0; i < fingers.Length; i++)
		{
			if (fingers[i].key == key)
			{
				return;
			}
		}
		if (!(othersUntil[key] > Time.unscaledTime))
		{
			Release(key);
		}
		Tell(key, 0);
	}

	public static bool IsBlack(int key)
	{
		int n = key % 12;
		return n == 1 || n == 4 || n == 6 || n == 9 || n == 11;
	}

	private static float Top(int key)
	{
		return IsBlack(key) ? 0.765f : 0.752f;
	}

	private static int WhiteKey(int white)
	{
		return WhiteSteps[white % 7] + white / 7 * 12;
	}

	private static bool HasBlack(int white)
	{
		if ((uint)white > 50u)
		{
			return false;
		}
		int n = white % 7;
		return n != 1 && n != 4;
	}

	private static int WhiteUnder(float x)
	{
		return Mathf.Clamp(Mathf.FloorToInt((0.678f - x) / 0.02607692f), 0, 51);
	}

	private static int BlackUnder(float x, float slack)
	{
		int w = (int)Math.Round((0.678f - x) / 0.02607692f);
		int b = w - 1;
		if (!HasBlack(b))
		{
			return -1;
		}
		if (Mathf.Abs(0.678f - w * 0.02607692f - x) > slack + 0.006910384f)
		{
			return -1;
		}
		return WhiteKey(b) + 1;
	}

	private static float Middle(int key)
	{
		int oct = key / 12;
		int n = key % 12;
		int i = 0;
		while (i != 6 && WhiteSteps[i + 1] <= n)
		{
			i++;
		}
		int white = oct * 7 + i;
		return 0.678f - (IsBlack(n) ? white + 1f : white + 0.5f) * 0.02607692f;
	}

	public static int KeyAt(Vector3 p, int holding, float thick)
	{
		if (Mathf.Abs(p.x) > 0.681f || p.z > 0.344f || p.z < 0.156f || p.y < 0.717f || p.y > thick + 0.765f + 0.006f)
		{
			return -1;
		}
		if (holding >= 0)
		{
			if (IsBlack(holding))
			{
				if (p.z <= 0.282f && Mathf.Abs(p.x - Middle(holding)) <= 0.01291038f)
				{
					return holding;
				}
			}
			else if (p.y <= thick + 0.752f + 0.006f && Mathf.Abs(p.x - Middle(holding)) <= 0.01603846f)
			{
				if (p.z > 0.273f)
				{
					return holding;
				}
				if (BlackUnder(p.x, -0.003f) < 0)
				{
					return holding;
				}
			}
		}
		if (p.z <= 0.279f && p.y <= thick + 0.765f)
		{
			int b = BlackUnder(p.x, 0.0015f);
			if (b >= 0)
			{
				return b;
			}
		}
		if (p.y > thick + 0.752f)
		{
			return -1;
		}
		return WhiteKey(WhiteUnder(p.x));
	}

	private int KeyAlong(Ray ray)
	{
		Transform t0 = body.transform;
		Vector3 o = t0.InverseTransformPoint(ray.origin);
		Vector3 d = t0.InverseTransformDirection(ray.direction);
		if (d.y > -0.001f || o.y < 0.765f)
		{
			return -1;
		}
		float t = (0.765f - o.y) / d.y;
		float z = o.z + d.z * t;
		if (z >= 0.176f && z <= 0.276f)
		{
			float bx = o.x + d.x * t;
			int b = BlackUnder(bx, 0f);
			if (b >= 0)
			{
				return Open(o, new Vector3(bx, o.y + d.y * t, z)) ? b : -1;
			}
		}
		t = (0.752f - o.y) / d.y;
		float x = o.x + d.x * t;
		if (Mathf.Abs(x) > 0.678f)
		{
			return -1;
		}
		z = o.z + d.z * t;
		if (z > 0.336f || z < 0.176f)
		{
			return -1;
		}
		return Open(o, new Vector3(x, o.y + d.y * t, z)) ? WhiteKey(WhiteUnder(x)) : -1;
	}

	private bool Open(Vector3 from, Vector3 to)
	{
		Transform t0 = body.transform;
		Vector3 a = t0.TransformPoint(from);
		Vector3 b = t0.TransformPoint(to);
		Vector3 v = a - b;
		Vector3 end = a;
		if (v.sqrMagnitude > 0.0001f)
		{
			end = b + v.normalized * 0.01f;
		}
		RaycastHit hit;
		if (Physics.Linecast(a, end, out hit, 1, QueryTriggerInteraction.Ignore))
		{
			if (hit.transform.IsChildOf(transform))
			{
				return hit.point.y < b.y + 0.01f;
			}
			return false;
		}
		return true;
	}

	private void Learn()
	{
		if (keyVertices != null || body == null || body.sharedMesh == null || !body.sharedMesh.isReadable)
		{
			return;
		}
		Mesh source = body.sharedMesh;
		mesh = Instantiate(source);
		mesh.name = source.name + " (keys)";
		mesh.MarkDynamic();
		rest = mesh.vertices;
		List<int>[] lists = new List<int>[88];
		for (int k = 0; k < 88; k++)
		{
			lists[k] = new List<int>();
		}
		HashSet<int> seen = new HashSet<int>();
		int[] whites = mesh.GetIndices(1);
		for (int j = 0; j < whites.Length; j++)
		{
			int i = whites[j];
			if (seen.Add(i))
			{
				lists[WhiteKey(WhiteUnder(rest[i].x))].Add(i);
			}
		}
		int[] blacks = mesh.GetIndices(2);
		for (int j = 0; j < blacks.Length; j++)
		{
			int i = blacks[j];
			if (!seen.Add(i))
			{
				continue;
			}
			int b = BlackUnder(rest[i].x, 0.003f);
			if (b < 0)
			{
				continue;
			}
			lists[b].Add(i);
			if (rest[i].y < 0.751f)
			{
				rest[i].y = 0.738f;
			}
		}
		keyVertices = new int[88][];
		for (int k = 0; k < 88; k++)
		{
			keyVertices[k] = lists[k].ToArray();
		}
		moved = (Vector3[])rest.Clone();
		mesh.vertices = moved;
		body.sharedMesh = mesh;
	}

	private void Move(float dt)
	{
		float now = Time.unscaledTime;
		for (int k = 0; k < 88; k++)
		{
			target[k] = othersUntil[k] > now ? 1f : 0f;
		}
		for (int i = 0; i < fingers.Length; i++)
		{
			int key = fingers[i].key;
			if (key >= 0)
			{
				target[key] = Mathf.Max(target[key], fingers[i].depth);
			}
		}
		bool changed = false;
		for (int k = 0; k < 88; k++)
		{
			float d = down[k];
			float t = target[k];
			if (d == t)
			{
				continue;
			}
			// 0.03 s to go down, 0.07 s to rise back.
			float step = dt / (t > d ? 0.03f : 0.07f);
			float gap = t - d;
			down[k] = Mathf.Abs(gap) > step ? d + (gap < 0f ? -step : step) : t;
			changed |= Pose(k);
		}
		if (changed)
		{
			mesh.vertices = moved;
		}
	}

	private bool Pose(int key)
	{
		Learn();
		if (keyVertices == null)
		{
			return false;
		}
		float len = IsBlack(key) ? 0.166f : 0.226f;
		int[] list = keyVertices[key];
		for (int j = 0; j < list.Length; j++)
		{
			int i = list[j];
			Vector3 r = rest[i];
			moved[i] = new Vector3(r.x, r.y - travel * down[key] * (r.z - 0.11f) / len, r.z);
		}
		return true;
	}

	public bool NoteFor(int key, out AudioClip clip, out float pitch)
	{
		clip = null;
		pitch = 1f;
		if (clips == null || clipNotes == null)
		{
			return false;
		}
		int midi = key + 21;
		int best = int.MaxValue;
		for (int i = 0; i < clips.Length && i < clipNotes.Length; i++)
		{
			int dist = Mathf.Abs(clipNotes[i] - midi);
			if (clips[i] == null || dist >= best)
			{
				continue;
			}
			clip = clips[i];
			pitch = Mathf.Pow(2f, (midi - clipNotes[i]) / 12f);
			best = dist;
		}
		return clip != null;
	}

	private void Strike(int key, int loud)
	{
		AudioClip clip;
		float pitch;
		if (!NoteFor(key, out clip, out pitch))
		{
			return;
		}
		if (voices == null)
		{
			MakeVoices();
		}
		for (int i = 0; i < voices.Length; i++)
		{
			Voice old = voices[i];
			if (old.key == key)
			{
				old.held = false;
				old.started = -10f;
				old.fade = 0.04f;
			}
		}
		Voice v = FreeVoice();
		v.held = true;
		v.key = key;
		v.loud = Mathf.Pow(loud / 15f, 1.4f);
		v.level = 1f;
		v.started = Time.unscaledTime;
		v.fade = Mathf.Clamp01(key / 88f) * -0.18f + 0.32f;
		AudioSource src = v.source;
		src.Stop();
		src.transform.position = body.transform.TransformPoint(new Vector3(Middle(key), 0.95f, 0.1f));
		src.clip = clip;
		src.pitch = pitch;
		src.volume = volume * v.loud;
		src.Play();
		sounding = true;
	}

	private void Release(int key)
	{
		if (voices == null)
		{
			return;
		}
		for (int i = 0; i < voices.Length; i++)
		{
			if (voices[i].key == key)
			{
				voices[i].held = false;
			}
		}
	}

	private Voice FreeVoice()
	{
		Voice pick = null;
		float best = float.MaxValue;
		for (int i = 0; i < voices.Length; i++)
		{
			Voice v = voices[i];
			if (v.key < 0)
			{
				return v;
			}
			// RECOVERY: unsure — the held flag doubling the score is read through a disassembler gap.
			float score = v.loud * v.level * (v.held ? 2f : 1f) / (Time.unscaledTime + 1f - v.started);
			if (score < best)
			{
				best = score;
				pick = v;
			}
		}
		return pick;
	}

	private void Fade(float dt)
	{
		sounding = false;
		if (voices == null)
		{
			return;
		}
		for (int i = 0; i < voices.Length; i++)
		{
			Voice v = voices[i];
			if (v.key < 0)
			{
				continue;
			}
			// Released keys are damped after 0.35 s; the top keys (no dampers) keep ringing unless struck again.
			if (!v.held && (v.key < 68 || v.started < 0f) && Time.unscaledTime - v.started > 0.35f)
			{
				v.level *= Mathf.Exp(-dt / v.fade);
				v.source.volume = v.level * (v.loud * volume);
			}
			if (v.level >= 0.004f && v.source.isPlaying)
			{
				sounding = true;
				continue;
			}
			v.source.Stop();
			v.key = -1;
		}
	}

	private void MakeVoices()
	{
		Keyframe[] keys = new Keyframe[5];
		keys[0] = new Keyframe(0f, 1f, 0f, 0f);
		keys[1] = new Keyframe(minDistance / maxDistance, 1f, 0f, -7f);
		keys[2] = new Keyframe(0.16f, 0.46f, -2.2f, -2.2f);
		keys[3] = new Keyframe(0.4f, 0.16f, -0.5f, -0.5f);
		keys[4] = new Keyframe(1f, 0f, -0.1f, 0f);
		AnimationCurve curve = new AnimationCurve(keys);
		voices = new Voice[16];
		for (int i = 0; i < 16; i++)
		{
			GameObject go = new GameObject("Note");
			go.transform.SetParent(transform, false);
			AudioSource src = go.AddComponent<AudioSource>();
			GillaAudioVolume.Route(src, GillaAudioVolume.Kind.Sfx);
			src.playOnAwake = false;
			src.spatialBlend = 1f;
			src.dopplerLevel = 0f;
			src.priority = 60;
			src.minDistance = minDistance;
			src.maxDistance = maxDistance;
			src.rolloffMode = AudioRolloffMode.Custom;
			src.SetCustomCurve(AudioSourceCurveType.CustomRolloff, curve);
			voices[i] = new Voice { source = src };
		}
	}

	public static int Pack(int key, int loud, int step)
	{
		key = Mathf.Max(Mathf.Min(key, 87), 0);
		loud = Mathf.Max(Mathf.Min(loud, 15), 0);
		step = Mathf.Max(Mathf.Min(step, 15), 0);
		return key | (loud << 7) | (step << 11) | 0x8000;
	}

	public static bool Unpack(int word, out int key, out int loud, out int step)
	{
		key = word & 127;
		loud = (word >> 7) & 15;
		step = (word >> 11) & 15;
		if ((word & 0x8000) == 0)
		{
			return false;
		}
		return key < 88;
	}

	private void Tell(int key, int loud)
	{
		if (queuedCount == 0)
		{
			queuedAt = Time.unscaledTime;
		}
		int at = queuedCount;
		queuedCount++;
		int step = (int)Math.Round((Time.unscaledTime - queuedAt) / 0.004f);
		queued[at] = Pack(key, loud, step);
		if (queuedCount == 8)
		{
			Send();
		}
	}

	private void Send()
	{
		if (queuedCount == 0)
		{
			return;
		}
		for (int i = queuedCount; i < 8; i++)
		{
			queued[i] = 0;
		}
		queuedCount = 0;
		NetworkApe ape = NetworkApe.Local;
		if (ape == null || ape.Object == null)
		{
			return;
		}
		int a = queued[0] | (queued[1] << 16);
		int b = queued[2] | (queued[3] << 16);
		int c = queued[4] | (queued[5] << 16);
		int d = queued[6] | (queued[7] << 16);
		// NetworkApe.RPC_Piano relays them to GillaPiano.Hear on the other players.
		ape.RPC_Piano(a, b, c, d);
	}

	public static void Hear(Vector3 player, float size, int a, int b, int c, int d)
	{
		float r = Mathf.Max(size, 1f) * 3f;
		float best = r * r;
		GillaPiano pick = null;
		foreach (GillaPiano p in all)
		{
			if (p == null || p.body == null)
			{
				continue;
			}
			float dist = (p.body.transform.position + Vector3.up * 0.75f - player).sqrMagnitude;
			if (dist < best)
			{
				best = dist;
				pick = p;
			}
		}
		if (pick == null)
		{
			return;
		}
		pick.Take(a);
		pick.Take(b);
		pick.Take(c);
		pick.Take(d);
	}

	private void Take(int pair)
	{
		for (int shift = 0; shift < 32; shift += 16)
		{
			if (due.Count > 63)
			{
				continue;
			}
			int w = pair >> shift;
			if ((w & 0x8000) == 0)
			{
				continue;
			}
			int key = w & 127;
			if (key > 87)
			{
				continue;
			}
			due.Add(new Due
			{
				at = Time.unscaledTime + ((w >> 11) & 15) * 0.004f,
				key = key,
				loud = (w >> 7) & 15
			});
		}
	}

	private void Arrive()
	{
		float now = Time.unscaledTime;
		for (int i = 0; i < due.Count; i++)
		{
			Due d = due[i];
			if (now < d.at)
			{
				continue;
			}
			due.RemoveAt(i);
			i--;
			if (d.loud >= 1)
			{
				othersUntil[d.key] = now + 8f;
				Strike(d.key, d.loud);
			}
			else
			{
				othersUntil[d.key] = 0f;
				if (!Mine(d.key))
				{
					Release(d.key);
				}
			}
		}
	}

	private bool Mine(int key)
	{
		for (int i = 0; i < fingers.Length; i++)
		{
			if (fingers[i].key == key)
			{
				return true;
			}
		}
		return false;
	}
}
