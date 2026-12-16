// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Shipped-build addition to GillaMenuStand: the moderators' menu stand.
// The map's moderators' room (behind the staff door) has a bare pedestal, "ModMenuStand". For an
// account the server made a moderator, that pedestal gets the rest of a menu stand built onto it at
// runtime: the screen on its arm and the invisible key over the screen's button, in the shop
// stands' own materials, fonts and sounds. Its screen says MODERATOR MENU and its key puts the
// moderators' menu on (HOLD Y) or takes it off; nothing is bought.
// Nobody else ever gets it: it is only built when ModMenuAccess.IsModerator (server data), and
// without the moderators' room or a shop stand to copy in the scene nothing is built at all.
using UnityEngine;
using UnityEngine.SceneManagement;

public partial class GillaMenuStand
{
    private const string ModeratorSpot = "ModMenuStand";

    // The moderators' stand (its item is the moderator item, it sells nothing).
    private bool ForModerators
    {
        get { return item == ModMenuAccess.ModeratorItem; }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void HookModerators()
    {
        SceneManager.sceneLoaded -= ModeratorsLoaded;
        SceneManager.sceneLoaded += ModeratorsLoaded;
        ModeratorsLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    private static void ModeratorsLoaded(Scene scene, LoadSceneMode mode)
    {
        if (!ModMenuAccess.IsModerator)
        {
            return;
        }
        MakeModerators();
    }

    // Builds the moderators' stand once (or finds the one there is). Null when it can't be built here.
    public static GillaMenuStand MakeModerators()
    {
        if (!Application.isPlaying)
        {
            return null;
        }
        GillaMenuStand[] stands = Object.FindObjectsByType<GillaMenuStand>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        GillaMenuStand model = null;
        for (int i = 0; i < stands.Length; i++)
        {
            GillaMenuStand s = stands[i];
            if (s == null) continue;
            if (s.ForModerators) return s;
            // A shop stand with a key and a screen to copy from (one that sells something, if there is).
            if (s.buyKey == null || s.screen == null) continue;
            if (model == null || (string.IsNullOrEmpty(model.sku) && !string.IsNullOrEmpty(s.sku))) model = s;
        }
        GameObject spot = GameObject.Find(ModeratorSpot);
        if (model == null || spot == null)
        {
            return null;
        }
        Transform theirs = model.transform;

        // The material the shop stand's part of this name has.
        Material MatOf(string part)
        {
            Renderer[] renderers = theirs.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r != null && r.name == part) return r.sharedMaterial;
            }
            return null;
        }

        // Where the pedestal stands, a stand is laid out as the shop ones are: its root 0.45 m behind
        // the pedestal's middle, turned to face the other way (the pedestal's front is the stand's -Z).
        Transform pedestal = spot.transform.Find("Gilla_CosmeticPedestal");
        if (pedestal == null) pedestal = spot.transform;
        Quaternion turn = pedestal.rotation * Quaternion.Euler(0f, 180f, 0f);
        Vector3 at = pedestal.position - pedestal.forward * 0.45f;

        GameObject go = new GameObject("ModeratorMenuStand");
        go.SetActive(false);
        go.layer = model.gameObject.layer;
        Transform root = go.transform;
        root.SetParent(spot.transform, true);
        root.SetPositionAndRotation(at, turn);
        root.localScale = Vector3.one;

        Quaternion tilt = new Quaternion(0.10452847f, 0f, 0f, 0.9945219f);      // the shop screens' 12 degrees
        GameObject screenGroup = new GameObject("BuyScreen");
        screenGroup.layer = go.layer;
        Transform group = screenGroup.transform;
        group.SetParent(root, false);
        group.localPosition = new Vector3(0f, 0.505f, -0.8600006f);
        Part(group, "ScreenBack", new Vector3(0f, -0.0033265876f, 0.015650362f), new Vector3(0.33f, 0.18f, 0.03f), MatOf("ScreenBack"), tilt);
        Part(group, "Arm", new Vector3(0f, 0f, 0.07549999f), new Vector3(0.1f, 0.03f, 0.131f), MatOf("Arm"), Quaternion.identity);
        Material screenMat = MatOf("Screen");
        if (screenMat == null) screenMat = model.screen.sharedMaterial;
        Part(group, "Screen", Vector3.zero, new Vector3(0.3f, 0.15f, 0f), screenMat, tilt);
        Transform screenPart = group.Find("Screen");

        GameObject tiltGo = new GameObject("Tilt");
        tiltGo.layer = go.layer;
        tiltGo.transform.SetParent(group, false);
        tiltGo.transform.localRotation = tilt;
        GameObject keyGo = new GameObject("Buy");
        keyGo.layer = model.buyKey.gameObject.layer;
        keyGo.transform.SetParent(tiltGo.transform, false);
        keyGo.transform.localPosition = new Vector3(0f, -0.025781251f, -0.004f);
        keyGo.transform.localRotation = new Quaternion(-0.7071068f, 0f, 0f, 0.7071068f);
        BoxCollider box = keyGo.AddComponent<BoxCollider>();
        box.size = new Vector3(0.17812501f, 0.03f, 0.046875f);
        box.center = new Vector3(0f, -0.015f, 0f);
        PressKey key = keyGo.AddComponent<PressKey>();
        key.id = "MODERATOR MENU";
        key.fingertips = model.buyKey.fingertips;
        key.fingerRadius = model.buyKey.fingerRadius;
        key.hover = model.buyKey.hover;
        key.travel = 0f;
        key.caps = new Renderer[0];

        GillaMenuStand stand = go.AddComponent<GillaMenuStand>();
        stand.sku = "";
        stand.item = ModMenuAccess.ModeratorItem;
        stand.menuName = "MODERATOR MENU";
        stand.buyKey = key;
        stand.screen = screenPart != null ? screenPart.GetComponent<Renderer>() : null;
        stand.titleFont = model.titleFont;
        stand.textFont = model.textFont;
        stand.buySound = model.buySound;
        stand.denySound = model.denySound;
        stand.equipSound = model.equipSound;
        stand.checkingFor = model.checkingFor;
        go.SetActive(true);
        Debug.Log("[GillaMenuStand] the moderators' menu stand is up in the moderators' room");
        return stand;
    }

    // One piece of a built stand: a box (or, with no depth, a quad facing -Z like the shop screens),
    // with no collider (the pedestal it stands on is the solid part).
    private static void Part(Transform parent, string name, Vector3 at, Vector3 size, Material mat, Quaternion rot)
    {
        bool flat = size.z <= 0f;
        GameObject go = GameObject.CreatePrimitive(flat ? PrimitiveType.Quad : PrimitiveType.Cube);
        go.name = name;
        go.layer = parent.gameObject.layer;
        Collider c = go.GetComponent<Collider>();
        if (c != null)
        {
            c.enabled = false;
            Object.Destroy(c);
        }
        Transform t = go.transform;
        t.SetParent(parent, false);
        t.localPosition = at;
        t.localRotation = rot;
        t.localScale = new Vector3(size.x, size.y, flat ? 1f : size.z);
        Renderer r = go.GetComponent<Renderer>();
        if (r != null)
        {
            if (mat != null)
            {
                r.sharedMaterial = mat;
            }
            else
            {
                r.enabled = false;      // no look to copy: better unseen than the default pink
            }
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }
}
