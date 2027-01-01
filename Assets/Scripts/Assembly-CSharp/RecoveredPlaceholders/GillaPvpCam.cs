// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// RECOVERED: rebuilt from the decompiled build (D:\asdasasdsad) ISIL; logic follows the shipped build.
using System.Collections.Generic;
using Fusion;
using UnityEngine;
using UnityEngine.Rendering.Universal;

// The spectator screen in the PvP lobby. While a fight is on it renders the arena from its own camera
// (at a low frame rate, only when someone nearby is looking at the screen), switching between a slow
// wide orbit round the map and following one of the players still standing. The strip under it says
// what it is showing; with no fight it shows a NO SIGNAL card.
[ExecuteAlways]
public class GillaPvpCam : MonoBehaviour
{
	public Renderer screen;

	public Renderer label;

	public TextAsset titleFont;

	public TextAsset textFont;

	public int width = 384;

	public int height = 216;

	public float fps = 15f;

	public float range = 26f;

	public float fov = 70f;

	public float wideSeconds = 9f;

	public float followSeconds = 7f;

	private static readonly int BaseMap = Shader.PropertyToID("_BaseMap");

	private static readonly Color32 Black = new Color32(6, 6, 6, 255);

	private static readonly Color32 Scan = new Color32(13, 13, 13, 255);

	private static readonly Color32 Lit = GillaBoardLook.Dots;

	private static readonly Color32[] HeadText = GillaBoardLook.White;

	private static readonly Color32[] DimText = GillaBoardLook.Dim;

	private Camera cam;

	private RenderTexture rt;

	private Texture2D standby;

	private GillaMapVote.Canvas strip;

	private ScreenFont title;

	private ScreenFont text;

	private MaterialPropertyBlock block;

	private float next;

	private float shotStarted;

	private float orbit;

	// -1 unknown, 0 standby, 1 live.
	private int shown = -1;

	private int followTurn;

	private bool following;

	private PlayerRef watching;

	private string stripSays;

	private void OnEnable()
	{
		if (titleFont != null)
		{
			title = new ScreenFont(titleFont.text);
		}
		if (textFont != null)
		{
			text = new ScreenFont(textFont.text);
		}
		if (label != null)
		{
			strip = new GillaMapVote.Canvas(label, 256, 24);
		}
		shown = -1;
		stripSays = null;
		Show(false, null);
	}

	private void OnDestroy()
	{
		if (rt != null)
		{
			rt.Release();
			Gone(rt);
		}
		if (standby != null)
		{
			Gone(standby);
		}
		if (cam != null)
		{
			Gone(cam.gameObject);
		}
	}

	private static void Gone(Object o)
	{
		if (Application.isPlaying)
		{
			Destroy(o);
		}
		else
		{
			DestroyImmediate(o);
		}
	}

	private void Update()
	{
		if (!Application.isPlaying)
		{
			return;
		}
		GillaPvpRound round = GillaPvpRound.Current;
		GillaPvpVote vote = GillaPvpVote.Instance;
		if (round == null || !round.Live || round.Phase != 1 || !GillaPvpVote.InPvpRoom || vote == null)
		{
			Show(false, null);
			return;
		}
		GillaPvpVote.MapEntry map = vote.MapOf(round.Map);
		if (map == null || map.middle == null)
		{
			Show(false, null);
			return;
		}

		Camera main = Camera.main;
		if (main == null || screen == null)
		{
			return;
		}
		Vector3 toScreen = screen.transform.position - main.transform.position;
		if (toScreen.magnitude > range)
		{
			return;
		}

		Pose shot = Shot(round, map);
		// Players near the shot get sent at a higher network priority.
		GillaSendPriority.SeenFrom(this, shot.position);
		Show(true, following ? NameOf(watching) : null);

		if (Time.unscaledTime < next)
		{
			return;
		}
		// Only render while the screen is in front of the viewer.
		if (Vector3.Dot(toScreen, main.transform.forward) < 0f)
		{
			return;
		}
		next = Time.unscaledTime + 1f / Mathf.Max(fps, 1f);
		Render(shot);
	}

	private Pose Shot(GillaPvpRound round, GillaPvpVote.MapEntry map)
	{
		float now = Time.unscaledTime;
		float age = now - shotStarted;
		bool cut;
		if (following)
		{
			cut = age > followSeconds || Followed(round) == null;
		}
		else
		{
			cut = age > wideSeconds;
		}
		if (cut)
		{
			shotStarted = now;
			following = !following;
			if (following)
			{
				// Follow the next player still standing, in turn.
				List<PlayerRef> standing = round.Standing();
				watching = standing[followTurn++ % standing.Count];
			}
		}

		Vector3 look = map.middle.position + Vector3.up * 1.5f;
		Transform target = following ? Followed(round) : null;
		Vector3 at;
		Vector3 aim;
		if (target != null)
		{
			// Behind and above the player, looking back past them towards the middle.
			Vector3 p = target.position;
			Vector3 away = Vector3.ProjectOnPlane(p - look, Vector3.up);
			if (away.sqrMagnitude < 0.25f)
			{
				away = Vector3.ProjectOnPlane(-target.forward, Vector3.up);
			}
			away = away.normalized;
			at = p + away * 4.2f + Vector3.up * 2.4f;
			aim = p + (look - p) * 0.35f;
		}
		else
		{
			// A slow orbit round the whole map.
			orbit += Time.deltaTime * 7f;
			Vector3 dir = Quaternion.Euler(0f, orbit, 0f) * Vector3.forward;
			at = look + dir * (map.radius + 8f) + Vector3.up * (map.radius * 0.45f + 4f);
			aim = look - Vector3.up * 2f;
		}
		return new Pose(at, Quaternion.LookRotation(aim - at, Vector3.up));
	}

	private Transform Followed(GillaPvpRound round)
	{
		if (!following || watching == PlayerRef.None || !round.IsIn(watching))
		{
			return null;
		}
		return GillaPvpDummies.HeadOf(watching);
	}


	private static string NameOf(PlayerRef p)
	{
		if (GillaPvpRound.IsDummy(p))
		{
			return "DUMMY " + GillaPvpRound.DummyNumber(p).ToString();
		}
		NetworkApe ape = NetworkApe.Find(p);
		string name = ape != null ? ape.PlayerName : string.Empty;
		if (string.IsNullOrEmpty(name))
		{
			return "PLAYER " + p.PlayerId.ToString();
		}
		name = name.ToUpperInvariant();
		if (name.Length > 12)
		{
			name = name.Substring(0, 12);
		}
		return name;
	}

	private void Render(Pose shot)
	{
		if (cam == null)
		{
			rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
			rt.name = "GillaPvpCam";
			rt.antiAliasing = MirrorSurface.UsualSamples;
			GameObject go = new GameObject("PvpSpectatorCam");
			go.hideFlags = HideFlags.DontSave;
			cam = go.AddComponent<Camera>();
			cam.enabled = false;
			cam.targetTexture = rt;
			cam.fieldOfView = fov;
			cam.nearClipPlane = 0.25f;
			cam.farClipPlane = 140f;
			cam.clearFlags = CameraClearFlags.SolidColor;
			cam.backgroundColor = Color.black;
			// Everything but layers 8..10 (the local player's own rig).
			cam.cullingMask = unchecked((int)0xFFFFF8FF);
			UniversalAdditionalCameraData data = cam.GetUniversalAdditionalCameraData();
			if (data != null)
			{
				data.renderPostProcessing = false;
				data.renderShadows = false;
			}
			shown = -1;
		}
		cam.transform.SetPositionAndRotation(shot.position, shot.rotation);
		// Name tags square up to this camera for its frame.
		NameTag.FaceViewer(cam.transform.position);
		// RECOVERY: unsure — the build wraps this render in a try block whose handler does nothing
		// readable; left as a plain call.
		cam.Render();
		if (shown != 1)
		{
			Show(true, following ? NameOf(watching) : null, true);
		}
	}

	private void Show(bool live, string who, bool force = false)
	{
		int want = live ? 1 : 0;
		if (shown != want || force)
		{
			shown = want;
			if (screen != null)
			{
				if (!live && standby == null)
				{
					standby = NoSignal();
				}
				if (block == null)
				{
					block = new MaterialPropertyBlock();
				}
				screen.GetPropertyBlock(block);
				block.SetTexture(BaseMap, live && rt != null ? (Texture)rt : standby);
				screen.SetPropertyBlock(block);
				if (live && rt == null)
				{
					// Nothing rendered yet: try again once there is.
					shown = -1;
				}
			}
		}

		string says = live ? "L" + who : "O";
		if (says == stripSays || strip == null)
		{
			return;
		}
		stripSays = says;
		strip.Clear(Black, Scan);
		strip.Text(title, 8, 6, "SPECTATOR CAM", HeadText, 1);
		if (live)
		{
			if (!string.IsNullOrEmpty(who) && text != null)
			{
				int w = text.Measure(who, 1);
				strip.Text(text, 192 - w, 7, who, HeadText, 1);
			}
			strip.Fill(new RectInt(198, 9, 6, 6), Lit);
			strip.Text(text, 208, 7, "LIVE", HeadText, 1);
		}
		else
		{
			strip.Text(text, 186, 7, "OFF AIR", DimText, 1);
		}
		strip.Show();
	}

	private Texture2D NoSignal()
	{
		GillaMapVote.Canvas c = new GillaMapVote.Canvas(null, width / 2, height / 2);
		c.Clear(Black, Scan);
		c.Text(text, width / 4, height / 4 - 10, "NO SIGNAL", DimText, 2, true);
		c.Text(text, width / 4, height / 4 + 12, "WAITING FOR A ROUND", DimText, 1, true);
		return c.Bake();
	}
}
