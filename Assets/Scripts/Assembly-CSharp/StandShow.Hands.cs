// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build: StandShow, part (Hands). See StandShow.cs for the overview.
// Baked clips (StandClips/<Act> TextAssets), the apes' fingers per act, and the toy held in the left hand.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

public partial class StandShow
{
	// ---- Baked clips (StandClips/<Act>): some acts play a clip baked from an animation instead of keys ----

	// Nerd, Boss, Vip, Snowman, Elf, EvilSanta, Bandage and Construction have a baked clip (bit mask 0x30B0B).
	private static bool HasClip(Act which)
	{
		return which < (Act)18 && ((199435 >> (int)which) & 1) != 0;
	}

	// Loads this act's clip from Resources, keeps where the figure stands (clip places are relative to it),
	// and how much the figure is scaled against what the clip was baked at.
	private bool PrepareClip()
	{
		clip = null;
		if (!HasClip(act))
		{
			return false;
		}
		TextAsset text = Resources.Load<TextAsset>("StandClips/" + act.ToString());
		if (text == null)
		{
			return false;
		}
		float bakedScale = 0f;
		clip = ReadClip(text.bytes, out bakedScale);
		Resources.UnloadAsset(text);
		if (clip == null)
		{
			return false;
		}
		loop = clip.frames / clip.fps;
		clipRestAt = transform.localPosition;
		clipRestTurn = transform.localRotation;
		float parentScale = 1f;
		if (transform.parent != null)
		{
			parentScale = transform.parent.lossyScale.x;
		}
		clipScale = transform.lossyScale.x / bakedScale / parentScale;
		if (Application.isPlaying)
		{
			// The clip moves bones a long way: don't let the skins cull on their (unmoved) bounds.
			SkinnedMeshRenderer[] skins = GetComponentsInChildren<SkinnedMeshRenderer>(true);
			for (int i = 0; i < skins.Length; i++)
			{
				skins[i].updateWhenOffscreen = false;
			}
			WidenBounds();
			// The clip moves the figure itself: the stand's hover would fight it.
			GillaHover hover = null;
			if (transform.parent != null)
			{
				hover = transform.parent.GetComponent<GillaHover>();
			}
			if (hover != null)
			{
				hover.enabled = false;
			}
		}
		return true;
	}

	// Clip file: int version (1), int frames, float fps, float baked scale, int track count; per track: byte
	// kind, byte name length + UTF8 name (bone path, or blend shape name), then per channel (Turn 4, Place and
	// Stretch 3, else 1) float low + float range; then int channels, int rows (frames + 3) and the rows of
	// shorts (channels each). A short s stands for low + range/2 + s * range/65535.
	private BakedClip ReadClip(byte[] bytes, out float bakedScale)
	{
		bakedScale = 1f;
		using (BinaryReader reader = new BinaryReader(new MemoryStream(bytes)))
		{
			if (reader.ReadInt32() != 1)
			{
				return null;
			}
			BakedClip c = new BakedClip();
			c.frames = reader.ReadInt32();
			c.fps = reader.ReadSingle();
			bakedScale = reader.ReadSingle();
			c.tracks = new ClipTrack[reader.ReadInt32()];
			List<float> low = new List<float>();
			List<float> step = new List<float>();
			for (int i = 0; i < c.tracks.Length; i++)
			{
				ClipTrack t = new ClipTrack();
				t.kind = (ClipKind)reader.ReadByte();
				t.at = low.Count;
				c.tracks[i] = t;
				string path = Encoding.UTF8.GetString(reader.ReadBytes(reader.ReadByte()));
				int channels = t.kind == ClipKind.Turn ? 4 : ((t.kind == ClipKind.Place || t.kind == ClipKind.Stretch) ? 3 : 1);
				do
				{
					float from = reader.ReadSingle();
					float range = reader.ReadSingle();
					low.Add(from + range * 32768f / 65535f);
					step.Add(range / 65535f);
					channels--;
				}
				while (channels != 0);
				Bind(t, path);
			}
			c.channels = reader.ReadInt32();
			int rows = reader.ReadInt32();
			c.low = low.ToArray();
			c.step = step.ToArray();
			c.now = new float[c.channels];
			c.data = new short[c.channels * rows];
			byte[] raw = reader.ReadBytes(c.data.Length * 2);
			if (raw.Length != c.data.Length * 2 || c.channels != low.Count || rows != c.frames + 3)
			{
				return null;
			}
			Buffer.BlockCopy(raw, 0, c.data, 0, raw.Length);
			return c;
		}
	}

	// Ties a track to what it drives: a blend shape on every skin that has it, or a bone (path from here,
	// "" for this transform itself) with its rest size and, for Shown, its renderer.
	private void Bind(ClipTrack t, string path)
	{
		if (t.kind == ClipKind.Shape)
		{
			List<SkinnedMeshRenderer> skins = new List<SkinnedMeshRenderer>();
			List<int> shapes = new List<int>();
			SkinnedMeshRenderer[] all = GetComponentsInChildren<SkinnedMeshRenderer>(true);
			for (int i = 0; i < all.Length; i++)
			{
				SkinnedMeshRenderer skin = all[i];
				if (skin.sharedMesh != null)
				{
					int index = skin.sharedMesh.GetBlendShapeIndex(path);
					if (index >= 0)
					{
						skins.Add(skin);
						shapes.Add(index);
					}
				}
			}
			t.skins = skins.ToArray();
			t.shapes = shapes.ToArray();
			return;
		}
		t.bone = path.Length == 0 ? transform : transform.Find(path);
		if (t.bone == null)
		{
			return;
		}
		t.size = t.bone.localScale;
		t.drawn = t.kind == ClipKind.Shown ? t.bone.GetComponent<Renderer>() : null;
	}

	// Plays the clip at `time` (looped): every channel by Catmull-Rom over four rows, then each track.
	private void ClipAt(float time)
	{
		BakedClip c = clip;
		float at = Mathf.Repeat(time, loop);
		short[] data = c.data;
		float[] now = c.now;
		int channels = c.channels;
		float frame = at * c.fps;
		int row = Mathf.Min((int)frame, c.frames - 1);
		int r0 = row * channels;
		int r1 = channels + r0;
		if (channels >= 1)
		{
			int r2 = r1 + channels;
			int r3 = r2 + channels;
			float u = frame - row;
			float u2 = u * u;
			float u3 = u * u2;
			float w0 = (u2 + u2 - u - u3) * 0.5f;
			float w1 = (u2 * -5f + 2f + u3 * 3f) * 0.5f;
			float w2 = (u + u2 * 4f - u3 * 3f) * 0.5f;
			float w3 = (u3 - u2) * 0.5f;
			for (int i = 0; i < channels; i++)
			{
				now[i] = (w0 * data[r0 + i] + w1 * data[r1 + i] + w2 * data[r2 + i] + w3 * data[r3 + i]) * c.step[i] + c.low[i];
			}
		}
		ClipTrack[] tracks = c.tracks;
		for (int i = 0; i < tracks.Length; i++)
		{
			ClipTrack t = tracks[i];
			int k = t.at;
			if (t.kind == ClipKind.Shape)
			{
				float w = Mathf.Clamp(now[k], 0f, 100f);
				if (Mathf.Abs(t.weight - w) < 0.05f)
				{
					continue;
				}
				t.weight = w;
				for (int s = 0; s < t.skins.Length; s++)
				{
					if (t.skins[s] != null)
					{
						t.skins[s].SetBlendShapeWeight(t.shapes[s], w);
					}
				}
				continue;
			}
			if (t.bone == null)
			{
				continue;
			}
			switch (t.kind)
			{
				case ClipKind.Turn:
				{
					Quaternion q = new Quaternion(now[k], now[k + 1], now[k + 2], now[k + 3]);
					float m = Mathf.Sqrt(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w);
					if (m < Mathf.Epsilon)
					{
						q = Quaternion.identity;
					}
					else
					{
						q = new Quaternion(q.x / m, q.y / m, q.z / m, q.w / m);
					}
					if (t.bone == transform)
					{
						q = clipRestTurn * q;
					}
					t.bone.localRotation = q;
					break;
				}
				case ClipKind.Place:
				{
					Vector3 p = new Vector3(now[k], now[k + 1], now[k + 2]);
					if (t.bone == transform)
					{
						p = clipRestAt + clipRestTurn * (p * clipScale);
					}
					t.bone.localPosition = p;
					break;
				}
				case ClipKind.Size:
					t.bone.localScale = t.size * now[k];
					break;
				case ClipKind.Stretch:
					t.bone.localScale = new Vector3(t.size.x * now[k], t.size.y * now[k + 1], t.size.z * now[k + 2]);
					break;
				default:
					// Shown: on/off isn't eased, it's read from the frame's own row.
					if (t.drawn != null)
					{
						bool on = data[k + r1] * c.step[k] + c.low[k] > 0.5f;
						if (on != t.drawn.enabled)
						{
							t.drawn.enabled = on;
						}
					}
					break;
			}
		}
	}

	// ---- Ape fingers ----

	private static float Of(float[] by, int finger)
	{
		int i = finger < 0 ? 0 : (finger < by.Length - 1 ? finger : by.Length - 1);
		return by[i];
	}

	// A finger's curl: the relaxed hand toward `shape` by w, plus a little life (flex) three times a loop.
	private float Shape(float[] shape, float w, float x, int finger, float flex = 0.05f, float phase = 0)
	{
		float relaxed = Of(Relaxed, finger);
		float curl = relaxed + (Of(shape, finger) - relaxed) * Mathf.Clamp01(w);
		return curl + Mathf.Sin((x * 3f / loop + phase) * 6.283185f) * flex;
	}

	// The apes' fingers per act (finger 2 is the thumb). The left hand closes on its toy by CloseLeft.
	private void ApeFingers(float t, float[] e)
	{
		float late = t + -0.28f;
		switch (act)
		{
			case Act.Construction:
				WorkFingers(t);
				CloseLeft(1f);
				return;
			case Act.Bandage:
				WrapFingers(t);
				return;
			case Act.Nerd:
			{
				float grip = e[2];
				Curl(knucklesL, (x, f) => (f == 2 ? 0.8f : 1f) * grip + Wave(x, 3, 0.2f) * 0.03f, late, 0.04f);
				CloseLeft(1f - InTheAir(t, 0.05f, 0.08f));
				float s = Mathf.Sin((5f * t / loop + 0.1f) * 6.283185f);
				s = s < 0f ? 0f : s;
				float tap = s * s;
				Curl(knucklesR, (x, f) => (f == 2 ? 0.08f : 0.12f) - (f == 0 ? tap * 0.3f : 0f) + Wave(x, 2, 0.5f) * 0.02f, late, 0.05f);
				return;
			}
			case Act.Boss:
			{
				float bump = Bump(t, 5.2f, 5.45f, 6.35f, 6.6f);
				float at = Mathf.Repeat(t, loop);
				float rub = bump * (0.5f - Mathf.Cos((at + -5.2f) * 18.84956f / 1.4f) * 0.5f);
				Curl(knucklesR, (x, f) => (f == 2 ? e[3] * 0.85f : e[3]) + rub * (f == 2 ? 0.4f : 0.05f) + Wave(x, 4, 0.4f) * 0.03f, late, 0.05f);
				Curl(knucklesL, (x, f) => (f == 2 ? e[2] * 0.85f : e[2]) + (f == 2 ? 0.03f : 0.12f) * beat(x), late, 0.07f);
				return;
			}
			case Act.Snowman:
			case Act.EvilSanta:
				Curl(knucklesL, (x, f) => (f == 2 ? 0.85f : 1f) * e[2] + Wave(x, 4, 0.1f) * 0.04f, late, 0.06f);
				Curl(knucklesR, (x, f) => (f == 2 ? 0.85f : 1f) * e[3] + Wave(x, 4, 0.6f) * 0.04f, late, 0.06f);
				return;
			case Act.Elf:
			{
				Curl(knucklesL, (x, f) => (f == 2 ? 0.85f : 1f) * e[2] + Wave(x, 4, 0.1f) * 0.02f, t, 0.03f);
				float held = Mathf.Clamp01(Bump(t, 1.2f, 1.65f, 3.05f, 3.5f) * 1.8f);
				float air = InTheAir(t, 0.05f, 0.08f);
				CloseLeft(1f - (held > air ? held : air));
				Curl(knucklesR, (x, f) => (f == 2 ? 0.85f : 1f) * e[3] + Wave(x, 4, 0.5f) * 0.04f, late, 0.06f);
				return;
			}
			case Act.Vip:
			{
				// The thumb flicks the coin up and catches it, around each toss.
				float thumb = 0f;
				foreach (Toss toss in tosses)
				{
					float from = toss.from;
					thumb += Bump(t, from + -0.32f, from + -0.1f, from + -0.06f, from) * 0.35f
						+ Bump(t, from + -0.02f, from + 0.03f, from + 0.12f, from + 0.4f) * -0.4f;
				}
				Curl(knucklesL, (x, f) => (f == 2 ? 0.85f : 1f) * e[2] + Wave(x, 4, 0.1f) * 0.04f, late, 0.06f);
				Curl(knucklesR, (x, f) => (f == 2 ? e[3] * 0.85f + thumb : e[3]) + Wave(x, 4, 0.6f) * 0.03f, t, 0.03f);
				return;
			}
			case Act.Cowboy:
			{
				// The left hand opens to spin the revolver and while it's thrown.
				float spin = Bump(t, 1.8f, 2.1f, 4.5f, 4.9f);
				float empty = 0f;
				if (tosses.Count >= 1)
				{
					Toss first = tosses[0];
					empty = Bump(t, first.from + -0.04f, first.from + 0.05f, first.to + -0.08f, first.to + 0.02f);
				}
				float[] grip = { 0.45f, 0.7f, 0.45f };
				float[] spread = { 0.7f, -0.12f, -0.1f };
				float[] open = { 0.05f, 0f, -0.05f };
				Curl(knucklesL, (x, f) =>
				{
					float a = Of(grip, f);
					float v = a + (Of(spread, f) - a) * Mathf.Clamp01(spin);
					v += (Of(open, f) - v) * Mathf.Clamp01(empty);
					return v + Wave(x, 4, 0.3f) * 0.03f;
				}, late, 0.04f);
				CloseLeft(1f - (spin > empty ? spin : empty));
				Curl(knucklesR, (x, f) => (f == 2 ? 0.85f : 1f) * e[3] + Wave(x, 4, 0.7f) * 0.04f, late, 0.06f);
				return;
			}
			case Act.Pvp:
			{
				Curl(knucklesL, (x, f) => (f == 2 ? 0.05f : 0.08f) + Wave(x, 3, 0.2f) * 0.02f, late, 0.04f);
				float tap = Mathf.Clamp01(e[3]) * PvpTap(t);
				Curl(knucklesR, (x, f) => (f == 2 ? 0.04f : 0.06f) - (f == 0 ? tap * 0.3f : 0f) + Wave(x, 2, 0.5f) * 0.015f, late, 0.05f);
				return;
			}
		}

		// The Boss's left-hand beat: 95 a minute.
		static float beat(float x)
		{
			return 0.5f - Mathf.Cos((x + 0.28f) * 95f / 60f * 3.141593f * 2f) * 0.5f;
		}
	}

	// ---- The toy in the left hand ----

	// Measures how the left hand holds `toy` (by its grip) for CloseLeft.
	private void SeatInLeft(Transform toy, ToyKind kind, HoldShape shape = HoldShape.ByKind)
	{
		Transform grip = ToyHold.GripOf(toy);
		if (grip == null || armL == null)
		{
			return;
		}
		leftHold = ToyHold.InBones(toy, grip, kind, shape, armL.hand, armL.index, armL.pinkie, true);
	}

	// The left thumb's own axes (from its first and last joint) for the hold's bends.
	private void ThumbForHold()
	{
		if (leftHold == null || knucklesL == null)
		{
			leftHold = null;
			return;
		}
		Transform root = null;
		Transform end = null;
		foreach (Knuckle k in knucklesL)
		{
			if (k.finger != 2)
			{
				continue;
			}
			if (k.joint == 0)
			{
				root = k.bone;
			}
			if (k.joint == 2)
			{
				end = k.bone;
			}
		}
		if (root == null || end == null)
		{
			leftHold = null;
			return;
		}
		Vector3 finger;
		Vector3 palm;
		HandFrame(armL, out finger, out palm);
		ToyHold.ThumbAxes(root, end, palm, true, out leftThumbOut, out leftThumbRoll);
	}

	// Cowboy: where the trigger guard sits along the left index when it's bent in (guardAt, hand space).
	// Bends the index to 0.7 of its most, walks its three bones (and a bit past the tip) for where they
	// cross the revolver's plane across the palm, then puts the index back.
	private void FingerInGuard()
	{
		guardKnown = false;
		if (act != Act.Cowboy || revolverSpin == null || armL == null || knucklesL == null)
		{
			return;
		}
		Transform[] index = new Transform[3];
		foreach (Knuckle k in knucklesL)
		{
			if (k.finger == 0 && k.joint <= 2)
			{
				index[k.joint] = k.bone;
			}
		}
		if (index[0] == null || index[1] == null || index[2] == null)
		{
			return;
		}
		foreach (Knuckle k in knucklesL)
		{
			if (k.finger == 0)
			{
				k.bone.localRotation = k.rest * Quaternion.AngleAxis(k.most * 0.7f, k.axis);
			}
		}
		Vector3 palm = armL.hand.rotation * armL.palmOwn;
		Vector3 gun = revolverSpin.position;
		Vector3[] along = new Vector3[4];
		along[0] = index[0].position;
		along[1] = index[1].position;
		along[2] = index[2].position;
		along[3] = index[2].position + (index[2].position - index[1].position) * 0.8f;
		for (int i = 0; i < 3 && !guardKnown; i++)
		{
			float a = Vector3.Dot(palm, along[i] - gun);
			float b = Vector3.Dot(palm, along[i + 1] - gun);
			if (a * b > 0f || Mathf.Approximately(a, b))
			{
				continue;
			}
			float f = Mathf.Clamp01(a / (a - b));
			guardAt = armL.hand.InverseTransformPoint(along[i] + (along[i + 1] - along[i]) * f);
			guardKnown = true;
		}
		foreach (Knuckle k in knucklesL)
		{
			if (k.finger == 0)
			{
				k.bone.localRotation = k.rest;
			}
		}
	}

	private float Spinning(float t)
	{
		return Bump(t, 1.8f, 2.1f, 4.5f, 4.9f);
	}

	// Closes the left hand on its toy by w (0 open as posed, 1 the hold's own bends).
	private void CloseLeft(float w)
	{
		if (w < 0f || leftHold == null)
		{
			leftClosed = 0f;
			return;
		}
		if (w > 1f)
		{
			leftClosed = 1f;
		}
		else
		{
			leftClosed = w;
			if (w <= 0f)
			{
				return;
			}
		}
		foreach (Knuckle k in knucklesL)
		{
			if (!(k.bone != null && k.joint < 3))
			{
				continue;
			}
			Quaternion posed = k.bone.localRotation;
			Quaternion bend = leftHold.Bend(k.finger, k.joint, k.axis, leftThumbOut, leftThumbRoll, 1f);
			k.bone.localRotation = Quaternion.Slerp(posed, k.rest * bend, leftClosed);
		}
	}

	// How much something is in the air at t: the most of each toss's bump (before it leaves, after it lands).
	private float InTheAir(float t, float before, float after)
	{
		float most = 0f;
		foreach (Toss toss in tosses)
		{
			float b = Bump(t, toss.from - before, toss.from + 0.03f, toss.to - after, toss.to + 0.03f);
			most = most > b ? most : b;
		}
		return most;
	}
}
