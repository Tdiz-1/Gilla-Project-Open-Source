// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// RECOVERED: rebuilt from the decompiled build (D:\asdasasdsad) ISIL; logic follows the shipped build.
using System;
using System.Collections.Generic;
using UnityEngine;

// The roller shutter in the PvP lobby. Swap(action) rolls it down, runs the action once it is fully
// shut (e.g. to swap the map behind it), holds a moment, then rolls it back up. The curtain mesh is
// built procedurally every time it moves: a bottom bar plus grooved slats (submesh 0 slats, 1 grooves,
// 2 bar).
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class GillaPvpShutter : MonoBehaviour
{
	public float width = 12f;

	public float height = 4.5f;

	public float slat = 0.118f;

	public float groove = 0.012f;

	public float bar = 0.14f;

	public float peek = 0.07f;

	public float downSeconds = 1.6f;

	public float upSeconds = 1.9f;

	public float holdSeconds = 0.45f;

	public float tile = 1.6f;

	public float barTile = 0.4f;

	public AudioSource sound;

	public AudioClip moveSound;

	public AudioClip shutSound;

	private Action pending;

	// 0 = rolled up (only "peek" showing), 1 = fully down.
	private float down;

	private float heldTill;

	private float drawn = -1f;

	private int moving;

	private Mesh mesh;

	private readonly List<Vector3> verts = new List<Vector3>();

	private readonly List<Vector3> norms = new List<Vector3>();

	private readonly List<Vector2> uvs = new List<Vector2>();

	private readonly List<int>[] tris = new List<int>[3]
	{
		new List<int>(),
		new List<int>(),
		new List<int>()
	};

	public static GillaPvpShutter Instance { get; private set; }

	public bool Busy => pending != null || down > 0f;

	private void OnEnable()
	{
		Instance = this;
		drawn = -1f;
		Draw();
	}

	private void OnDisable()
	{
		if (Instance == this)
		{
			Instance = null;
		}
	}

	private void OnDestroy()
	{
		if (mesh != null)
		{
			Destroy(mesh);
		}
	}

	public void Swap(Action swap)
	{
		pending = swap;
	}

	public void SwapNow()
	{
		Action swap = pending;
		pending = null;
		swap?.Invoke();
	}

	public void Cancel()
	{
		pending = null;
	}

	private void Update()
	{
		float was = down;
		float target;
		float seconds;
		bool goDown = pending != null;
		if (goDown && down >= 1f)
		{
			// Fully shut: do the swap, then hold shut for a moment.
			SwapNow();
			heldTill = Time.time + holdSeconds;
			goDown = pending != null;
		}
		if (goDown)
		{
			target = 1f;
			seconds = downSeconds;
		}
		else if (Time.time >= heldTill)
		{
			target = 0f;
			seconds = upSeconds;
		}
		else
		{
			// Still holding shut after a swap.
			target = 1f;
			seconds = downSeconds;
		}
		down = Mathf.MoveTowards(down, target, Time.deltaTime / Mathf.Max(seconds, 0.05f));

		int dir = down > was ? 1 : (down < was ? -1 : 0);
		if (dir != 0 && dir != moving)
		{
			Play(moveSound, 0.8f);
		}
		if (was < 1f && down >= 1f)
		{
			Play(shutSound, 0.45f);
		}
		moving = dir;
		Draw();
	}

	private void Play(AudioClip clip, float volume)
	{
		if (sound != null && clip != null)
		{
			sound.PlayOneShot(clip, volume);
		}
	}

	private void Draw()
	{
		if (Mathf.Approximately(drawn, down))
		{
			return;
		}
		drawn = down;

		if (mesh == null)
		{
			mesh = new Mesh();
			mesh.name = "PvpShutterCurtain";
			mesh.hideFlags = HideFlags.DontSave;
			mesh.MarkDynamic();
			GetComponent<MeshFilter>().sharedMesh = mesh;
		}
		verts.Clear();
		norms.Clear();
		uvs.Clear();
		for (int i = 0; i < tris.Length; i++)
		{
			tris[i].Clear();
		}

		// How far below the top the curtain's bottom edge hangs.
		float drop = peek + down * (height - peek);
		float foot = -drop;

		// The bottom bar: front, back and underside.
		Side(2, -drop, bar - drop, -0.035f, Vector3.back, foot, barTile);
		Side(2, -drop, bar - drop, 0.035f, Vector3.forward, foot, barTile);
		Lip(2, -drop, -0.035f, 0.035f, Vector3.down, foot, barTile);

		// Slats above the bar up to the top (y = 0), each with a groove.
		float y = bar - drop;
		bool first = true;
		while (y < 0f)
		{
			float grooveAt = y + slat - groove;
			Side(0, y, Mathf.Min(grooveAt, 0f), -0.025f, Vector3.back, foot, tile);
			if (!first)
			{
				Lip(0, y, -0.025f, -0.015f, Vector3.down, foot, tile);
			}
			if (grooveAt < 0f)
			{
				Side(1, grooveAt, Mathf.Min(y + slat, 0f), -0.015f, Vector3.back, foot, tile);
				Lip(0, grooveAt, -0.025f, -0.015f, Vector3.up, foot, tile);
			}
			first = false;
			y += slat;
		}

		// The plain back of the curtain.
		y = bar - drop;
		if (y < 0f)
		{
			Side(0, y, 0f, 0.025f, Vector3.forward, foot, tile);
		}

		mesh.Clear();
		mesh.SetVertices(verts);
		mesh.SetNormals(norms);
		mesh.SetUVs(0, uvs);
		mesh.subMeshCount = tris.Length;
		for (int i = 0; i < tris.Length; i++)
		{
			mesh.SetTriangles(tris[i], i, false);
		}
		mesh.bounds = new Bounds(new Vector3(0f, height * -0.5f, 0f), new Vector3(width, height + bar * 2f, 0.2f));
	}

	// A flat quad across the width, from y0 to y1 at depth z, facing n.
	private void Side(int sub, float y0, float y1, float z, Vector3 n, float foot, float scale)
	{
		int start = verts.Count;
		float half = width * 0.5f;
		verts.Add(new Vector3(-half, y0, z));
		verts.Add(new Vector3(half, y0, z));
		verts.Add(new Vector3(half, y1, z));
		verts.Add(new Vector3(-half, y1, z));
		for (int i = 0; i < 4; i++)
		{
			norms.Add(n);
			Vector3 v = verts[start + i];
			uvs.Add(new Vector2(v.x / scale, (v.y - foot) / scale));
		}
		Wind(sub, start, n);
	}

	// A horizontal strip across the width at height y, from depth z0 to z1, facing n.
	private void Lip(int sub, float y, float z0, float z1, Vector3 n, float foot, float scale)
	{
		int start = verts.Count;
		float half = width * 0.5f;
		verts.Add(new Vector3(-half, y, z0));
		verts.Add(new Vector3(half, y, z0));
		verts.Add(new Vector3(half, y, z1));
		verts.Add(new Vector3(-half, y, z1));
		for (int i = 0; i < 4; i++)
		{
			norms.Add(n);
			Vector3 v = verts[start + i];
			uvs.Add(new Vector2(v.x / scale, (y - foot + (v.z - z0)) / scale));
		}
		Wind(sub, start, n);
	}

	// Two triangles for the quad at i, wound so they face n.
	private void Wind(int sub, int i, Vector3 n)
	{
		List<int> t = tris[sub];
		Vector3 a = verts[i + 1] - verts[i];
		Vector3 b = verts[i + 2] - verts[i];
		if (Vector3.Dot(Vector3.Cross(a, b), n) < 0f)
		{
			t.Add(i);
			t.Add(i + 2);
			t.Add(i + 1);
			t.Add(i);
			t.Add(i + 3);
			t.Add(i + 2);
		}
		else
		{
			t.Add(i);
			t.Add(i + 1);
			t.Add(i + 2);
			t.Add(i);
			t.Add(i + 2);
			t.Add(i + 3);
		}
	}
}
