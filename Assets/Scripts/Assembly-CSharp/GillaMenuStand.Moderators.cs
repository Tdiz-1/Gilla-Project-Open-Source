// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP ISIL and its ARM64): GillaMenuStand's moderators' stand.
// The moderators' room ("ModeratorRoom") has a bare pedestal, "ModMenuStand". Each time a scene loads, that
// pedestal gets the rest of a menu stand built onto it (once): the screen on its arm and the invisible key
// over the screen's button, in a shop stand's own materials, fonts and sounds. Its screen says MODERATOR
// MENU and, for an account the server made a moderator, its key puts the moderators' menu on (HOLD Y) or
// takes it off; for anyone else it says MODS ONLY. Nothing is bought.
using UnityEngine;
using UnityEngine.SceneManagement;

public partial class GillaMenuStand
{
    // The moderators' stand (its item is the moderator item, it sells nothing).
    private bool ForModerators
    {
        get { return item == "Moderator"; }
    }

    // RECOVERY: unsure — the dump doesn't show attributes; a run-on-load hook is assumed (nothing else calls this).
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void HookModerators()
    {
        SceneManager.sceneLoaded -= ModeratorsLoaded;
        SceneManager.sceneLoaded += ModeratorsLoaded;
        MakeModerators();
    }

    private static void ModeratorsLoaded(Scene scene, LoadSceneMode mode)
    {
        MakeModerators();
    }

    // Builds the moderators' stand on its pedestal once (or gives the one there is). Null when it can't be
    // built here (no moderators' room, or no shop stand to copy).
    public static GillaMenuStand MakeModerators()
    {
        if (!Application.isPlaying)
        {
            return null;
        }
        Transform spot = null;
        foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
        {
            if (t.name == "ModMenuStand" && t.parent != null && t.parent.name == "ModeratorRoom")
            {
                spot = t;
                break;
            }
        }
        if (spot == null)
        {
            return null;
        }
        GillaMenuStand made = spot.GetComponent<GillaMenuStand>();
        if (made != null)
        {
            return made;
        }
        // A shop stand with a screen on an arm and a key, to copy.
        GillaMenuStand model = null;
        foreach (GillaMenuStand s in Object.FindObjectsByType<GillaMenuStand>(FindObjectsSortMode.InstanceID))
        {
            if (s.screen != null && s.buyKey != null && s.screen.transform.parent != null)
            {
                model = s;
                break;
            }
        }
        if (model == null)
        {
            Debug.LogWarning("[GillaMenuStand] no menu stand to copy the moderators' from");
            return null;
        }
        Transform theirs = model.screen.transform.parent;

        // The material of the shop stand's screen part of this name.
        Material MatOf(string part)
        {
            Transform t = theirs.Find(part);
            Renderer r = t != null ? t.GetComponent<Renderer>() : null;
            return r != null ? r.sharedMaterial : null;
        }

        // The screen group, facing the pedestal's back, the screen tipped back 12 degrees.
        GameObject screenGroup = new GameObject("BuyScreen");
        Transform group = screenGroup.transform;
        group.SetParent(spot, false);
        group.localPosition = new Vector3(0f, 0.505f, 0.41f);
        group.localRotation = Quaternion.LookRotation(Vector3.back, Vector3.up);
        Quaternion tilt = Quaternion.AngleAxis(12f, Vector3.right);
        Part(group, "ScreenBack", tilt * new Vector3(0f, 0f, 0.016f), new Vector3(0.33f, 0.18f, 0.03f), MatOf("ScreenBack"), tilt);
        Part(group, "Arm", new Vector3(0f, 0f, 0.0755f), new Vector3(0.1f, 0.03f, 0.131f), MatOf("Arm"), Quaternion.identity);

        GameObject screenGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
        screenGo.name = "Screen";
        Object.Destroy(screenGo.GetComponent<Collider>());
        screenGo.transform.SetParent(group, false);
        screenGo.transform.localRotation = tilt;
        screenGo.transform.localPosition = tilt * new Vector3(0f, 0f, -0.003f);
        screenGo.transform.localScale = new Vector3(0.3f, 0.15f, 1f);
        Renderer screenR = screenGo.GetComponent<Renderer>();
        screenR.sharedMaterial = model.screen.sharedMaterial;
        screenR.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        GameObject tiltGo = new GameObject("Tilt");
        tiltGo.transform.SetParent(group, false);
        tiltGo.transform.localRotation = tilt;
        // The key over the screen's button (the screen is 0.3 x 0.15 m for its 256 x 128 pixels).
        GameObject keyGo = new GameObject("Buy");
        keyGo.layer = model.buyKey.gameObject.layer;
        keyGo.SetActive(false);
        keyGo.transform.SetParent(tiltGo.transform, false);
        Vector2 middle = new Vector2(Button.x + Button.width * 0.5f, Button.y + Button.height * 0.5f);
        Vector2 uv = new Vector2(middle.x * 0.00390625f, middle.y * 0.0078125f);
        keyGo.transform.localPosition = new Vector3((uv.x - 0.5f) * 0.3f, (0.5f - uv.y) * 0.15f, -0.004f);
        keyGo.transform.localRotation = Quaternion.LookRotation(Vector3.up, Vector3.back);
        BoxCollider box = keyGo.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.size = new Vector3(0.3f * Button.width * 0.00390625f, 0.03f, 0.15f * Button.height * 0.0078125f);
        box.center = new Vector3(0f, -0.015f, 0f);
        PressKey key = keyGo.AddComponent<PressKey>();
        key.id = "BUY MODERATOR MENU";
        key.fingertips = model.buyKey.fingertips;
        key.fingerRadius = 0.012f;
        key.travel = 0f;
        key.caps = new Renderer[0];

        GillaMenuStand stand = spot.gameObject.AddComponent<GillaMenuStand>();
        stand.item = "Moderator";
        stand.menuName = "MODERATOR MENU";
        stand.screen = screenR;
        stand.buyKey = key;
        stand.titleFont = model.titleFont;
        stand.textFont = model.textFont;
        stand.buySound = model.buySound;
        stand.denySound = model.denySound;
        stand.equipSound = model.equipSound;
        // off and on again, so it's hooked up to the key it now has
        stand.enabled = false;
        stand.enabled = true;
        stand.Redraw();
        Debug.Log("[GillaMenuStand] the moderators' stand made in their room");
        return stand;
    }

    // One box of a built stand, with no collider (the pedestal it stands on is the solid part).
    private static void Part(Transform parent, string name, Vector3 at, Vector3 size, Material mat, Quaternion rot)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        Object.Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = at;
        go.transform.localRotation = rot;
        go.transform.localScale = size;
        if (mat != null)
        {
            go.GetComponent<Renderer>().sharedMaterial = mat;
        }
    }
}
