// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

#if UNITY_EDITOR
// Editor-only test (never in a build): plays the monsters' kills on sandbox dummies through the game's own
// code, and logs what happened ("[KillTest] ..."). Started in Play mode by the agent bridge
// ("play <seconds> watch monsters"). The desktop rig is paused while it runs (it'd write the grips).
//   Crush: his fist lands on a dummy (CrushHammer.Strike) -> blown apart in one hit.
//   Robot: saw out, its right hand mustn't grab; the dummy's forearm put on the running bar -> off at
//          once (no sawing in); then its middle on the bar -> dead.
//   Rot:   a dummy picked up (the real grab, grip on) and its head held at Rot's mouth -> off in ~2 s.
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;

public class GillaMonsterKillTest : MonoBehaviour
{
    private static readonly FieldInfo HeldDummy = typeof(MonsterPlayer).GetField("heldDummy", BindingFlags.NonPublic | BindingFlags.Instance);
    private readonly List<Behaviour> paused = new List<Behaviour>();
    private Transform holdTarget;
    private Vector3 holdAt;
    private bool holding;

    // "monsters" (the kills) or "respawn" (dying in the sandbox).
    public static string Run = "monsters";

    private static void Log(string s) { Debug.Log("[KillTest] " + s); }

    private IEnumerator Start()
    {
        float until = Time.time + 25f;
        while ((MonsterPlayer.Local == null || KillCam.Local == null || KillCam.Local.head == null) && Time.time < until) yield return null;
        if (MonsterPlayer.Local == null) { Log("FAIL no local player"); yield break; }
        yield return new WaitForSeconds(6f);
        foreach (Behaviour b in FindObjectsByType<Behaviour>(FindObjectsSortMode.None))
            if (b != null && b.enabled && (b.GetType().Name == "GorillaSim" || b.GetType().Name == "DesktopTestRig")) { b.enabled = false; paused.Add(b); }
        MonsterPlayer.TestGrips = 0;
        if (Run == "respawn")
        {
            yield return RespawnInSandbox();
        }
        else if (Run == "props")
        {
            yield return PropsFall();
        }
        else if (Run == "names")
        {
            yield return Names();
            yield return NameDrawn();
        }
        else if (Run == "ore")
        {
            yield return OreDrops();
        }
        else if (Run == "sawlag")
        {
            yield return SawLag();
        }
        else
        {
            yield return Crush();
            yield return Saw();
            yield return Bite();
        }
        RobotSaw.TestTrigger = -1f;
        MonsterPlayer.TestGrips = -1;
        foreach (Behaviour b in paused) if (b != null) b.enabled = true;
        Log("DONE");
    }

    private static int IndexOf(string name)
    {
        MonsterCatalog c = MonsterCatalog.Get();
        for (int i = 1; c != null && i <= c.monsters.Length; i++)
        {
            MonsterCatalog.Entry e = MonsterCatalog.Of(i);
            if (e != null && e.name == name) return i;
        }
        return -1;
    }

    private IEnumerator Become(string name)
    {
        int i = IndexOf(name);
        if (i < 0) { Log("FAIL no monster " + name); yield break; }
        MonsterPlayer.Local.Become(i);
        yield return new WaitForSeconds(2f);
        Log("now " + name + " (MonsterPlayer.Current " + MonsterPlayer.Current + ")");
    }

    private GillaDummy spawned;

    private IEnumerator Spawn(Vector3 at)
    {
        var before = new HashSet<GillaDummy>(GillaDummy.All);
        var pad = new GameObject("KillTest pad");
        RaycastHit hit;
        if (Physics.Raycast(at + Vector3.up * 1.5f, Vector3.down, out hit, 4f, ~0, QueryTriggerInteraction.Ignore)) at = hit.point;
        pad.transform.position = at;
        Vector3 toMe = KillCam.Local.head.position - at; toMe.y = 0f;
        pad.transform.rotation = Quaternion.LookRotation(toMe.sqrMagnitude > 1e-4f ? -toMe.normalized : Vector3.forward);
        GillaSandbox.SpawnDummy(pad.transform, 0.2f);
        Destroy(pad);
        spawned = null;
        float until = Time.time + 4f;
        while (spawned == null && Time.time < until)
        {
            spawned = GillaDummy.All.FirstOrDefault(d => d != null && !before.Contains(d));
            yield return null;
        }
        yield return new WaitForSeconds(1.5f);
        Log(spawned != null ? "dummy spawned at " + spawned.Middle.ToString("F1") : "FAIL no dummy spawned");
    }

    private Vector3 InFront(float metres)
    {
        Transform h = KillCam.Local.head;
        Vector3 f = h.forward; f.y = 0f;
        return h.position + (f.sqrMagnitude > 1e-4f ? f.normalized : Vector3.forward) * metres;
    }

    // ---- Crush: one hit blows it apart
    private IEnumerator Crush()
    {
        yield return Become("Crush");
        CrushHammer fist = FindObjectsByType<CrushHammer>(FindObjectsSortMode.None).FirstOrDefault(h => h.Smashes && h.mine);
        Log(fist != null ? "Crush's fist found (smashes " + fist.Smashes + ")" : "FAIL Crush has no fist that smashes");
        yield return Spawn(InFront(1.6f));
        if (fist == null || spawned == null) yield break;
        GillaDummy d = spawned;
        bool hit = fist.Strike(d.Middle, 0.3f, new Vector3(0f, -7f, 0f));
        yield return new WaitForSeconds(2f);
        bool apart = d == null || !d.Alive;
        Log((apart ? "PASS" : "FAIL") + " Crush one hit: struck " + hit + ", dummy " + (d == null ? "gone" : (d.Alive ? "still alive" : "dead")) +
            (d != null ? ", arms torn " + d.IsTorn(ApePart.ArmL) + "/" + d.IsTorn(ApePart.ArmR) : "") + " (" + fist.LastCrushed + ")");
    }

    // ---- Robot: saw out -> no grab with it; forearm on the bar -> off at once; middle -> dead
    private IEnumerator Saw()
    {
        yield return Become("Robot");
        yield return new WaitForSeconds(0.5f);
        if (RobotSaw.Mine == null) { Log("FAIL the robot you play has no saw"); yield break; }
        RobotSaw.TestTrigger = 1f;
        float until = Time.time + 5f;
        while (Time.time < until && !(RobotSaw.MineOut && RobotSaw.Mine.Now == RobotSaw.Phase.Spin)) yield return null;
        Log("saw out " + RobotSaw.MineOut + ", phase " + RobotSaw.Mine.Now);
        GillaSawHits hits = RobotSaw.Mine.GetComponent<GillaSawHits>();
        if (hits == null) { Log("FAIL no GillaSawHits on your saw"); yield break; }

        // its saw hand can't grab while it's out
        yield return Spawn(InFront(1.6f));
        if (spawned == null) yield break;
        GillaDummy d = spawned;
        Transform rightHand = MonsterPlayer.Local.rightTarget;
        d.transform.position += rightHand.position - d.Middle;
        MonsterPlayer.TestGrips = 0; yield return null; yield return null;
        MonsterPlayer.TestGrips = 2;
        yield return new WaitForSeconds(0.4f);
        object held = HeldDummy != null ? HeldDummy.GetValue(MonsterPlayer.Local) : null;
        Log(((held as GillaDummy) == null ? "PASS" : "FAIL") + " robot saw hand doesn't grab while the saw's out (held: " + ((held as GillaDummy) != null) + ")");
        MonsterPlayer.TestGrips = 0;
        yield return new WaitForSeconds(0.3f);

        // a fresh dummy, away from the bar, then only its forearm put on the bar (a few tries, turned
        // differently: the arm hangs by the body, and a blade that meets the body first kills instead)
        d.transform.position += Vector3.right * 6f;
        ClearBodies();
        Transform upper = null, fore = null;
        Vector3 stumpLocal = Vector3.zero;
        int before = hits.Throughs;
        bool armDone = false;
        for (int attempt = 0; attempt < 3 && !armDone; attempt++)
        {
            yield return Spawn(InFront(2.5f) + Vector3.Cross(Vector3.up, KillCam.Local.head.forward).normalized * (1.5f + attempt));
            if (spawned == null) yield break;
            d = spawned;
            d.transform.rotation = Quaternion.Euler(0f, 90f * attempt + 45f, 0f) * d.transform.rotation;
            yield return null;
            fore = d.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "lowerarm_R");
            upper = d.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "upperarm_R");
            if (fore == null) { Log("FAIL dummy has no lowerarm_R"); yield break; }
            stumpLocal = upper != null ? upper.InverseTransformPoint(Vector3.Lerp(upper.position, fore.position, 0.55f)) : Vector3.zero;
            ClearBodies();
            before = hits.Throughs;
            float touched = -1f, through = -1f;
            int touchedFrame = -1, frames = -1;
            until = Time.time + 4f;
            while (Time.time < until && !d.IsTorn(ApePart.ArmR) && d.Alive)
            {
                Vector3 back, tip, normal; float half;
                if (hits.Bar(out back, out tip, out normal, out half))
                {
                    Vector3 mid = Vector3.Lerp(back, tip, 0.85f);
                    Vector3 along = fore.childCount > 0 ? Vector3.Lerp(fore.position, fore.GetChild(0).position, 0.6f) : fore.position;
                    d.transform.position += mid - along;
                    if (touched < 0f) { touched = Time.time; touchedFrame = Time.frameCount; }
                }
                yield return null;
            }
            if (d.IsTorn(ApePart.ArmR) || !d.Alive) { through = Time.time; frames = Time.frameCount - touchedFrame; }
            bool arm = d.IsTorn(ApePart.ArmR) && d.Alive;
            yield return new WaitForSeconds(1f);
            Log("  try " + (attempt + 1) + ": through " + (through > 0f) + (through > 0f ? " " + frames + " frames (" + ((through - touched) * 1000f).ToString("F0") +
                " ms at " + (1f / Mathf.Max(Time.smoothDeltaTime, 1e-4f)).ToString("F0") + " fps)" : "") + ", section " + hits.LastThroughSection +
                ", arm off " + d.IsTorn(ApePart.ArmR) + ", dummy " + (d.Alive ? "alive" : "dead") + (!arm && through > 0f ? (d.Alive ? " (BODY CUT DIDN'T KILL)" : " (body cut killed it)") : ""));
            if (arm && frames <= 6) armDone = true;
        }
        Log((armDone ? "PASS" : "FAIL") + " saw cuts an arm off at once (the dummy lives)");
        // and again, what's left of the arm: its stump, halfway down the upper arm
        before = hits.Throughs;
        until = Time.time + 3f;
        while (upper != null && Time.time < until && hits.Throughs == before && d.Alive)
        {
            Vector3 back, tip, normal; float half;
            if (hits.Bar(out back, out tip, out normal, out half))
            {
                d.transform.position += Vector3.Lerp(back, tip, 0.6f) - upper.TransformPoint(stumpLocal * 0.75f);
            }
            yield return null;
        }
        Log((hits.Throughs > before && hits.LastThroughSection == GoreSection.ArmR ? "PASS" : "FAIL") + " saw cuts what's left of the arm again: section " + hits.LastThroughSection + ", dummy " + (d.Alive ? "alive" : "dead"));
        yield return new WaitForSeconds(1f);

        // its middle on the bar
        before = hits.Throughs;
        until = Time.time + 4f;
        while (Time.time < until && d != null && d.Alive)
        {
            Vector3 back, tip, normal; float half;
            if (hits.Bar(out back, out tip, out normal, out half))
                d.transform.position += Vector3.Lerp(back, tip, 0.6f) - d.Middle;
            yield return null;
        }
        Log((d == null || !d.Alive ? "PASS" : "FAIL") + " saw through the body kills: dummy " + (d == null ? "gone" : (d.Alive ? "still alive" : "dead")) +
            ", last section " + hits.LastThroughSection);
        RobotSaw.TestTrigger = 0f;
        yield return new WaitForSeconds(2.5f);
    }

    // ---- Rot: head held at the mouth -> off in ~2 s
    private IEnumerator Bite()
    {
        yield return Become("Rot");
        yield return Spawn(InFront(1.4f));
        if (spawned == null) yield break;
        GillaDummy d = spawned;
        MonsterPlayer mp = MonsterPlayer.Local;
        // pick it up: its middle at your right hand, the grip closed
        d.transform.position += mp.rightTarget.position - d.Middle;
        MonsterPlayer.TestGrips = 0; yield return null; yield return null;
        MonsterPlayer.TestGrips = 2;
        yield return new WaitForSeconds(0.5f);
        GillaDummy heldNow = HeldDummy != null ? HeldDummy.GetValue(mp) as GillaDummy : null;
        Log(heldNow == d ? "Rot picked the dummy up" : "FAIL Rot didn't pick the dummy up (held " + (heldNow != null) + ")");
        if (heldNow != d) { MonsterPlayer.TestGrips = 0; yield break; }
        // bring its head to the mouth (move the hand)
        holdTarget = mp.rightTarget;
        holding = true;
        int bitten = MonsterPlayer.HeadsBitten;
        float atMouth = -1f, off = -1f;
        float until = Time.time + 6f;
        while (Time.time < until && MonsterPlayer.HeadsBitten == bitten)
        {
            Vector3 mouth = mp.MouthNow;
            if (d != null && d.head != null)
            {
                holdAt = holdTarget.position + (mouth - d.head.position) * 0.5f;
                if (atMouth < 0f && Vector3.Distance(d.head.position, mouth) <= mp.mouthReach * Mathf.Max(mp.transform.localScale.x, 0.4f)) atMouth = Time.time;
            }
            yield return null;
        }
        holding = false;
        if (MonsterPlayer.HeadsBitten > bitten) off = Time.time;
        float took = atMouth > 0f && off > 0f ? off - atMouth : -1f;
        Log((took > 1.6f && took < 2.6f ? "PASS" : "FAIL") + " Rot's bite: head at the mouth " + (atMouth > 0f) + ", off " + (off > 0f) +
            (took > 0f ? " " + took.ToString("F2") + " s after it got there" : "") + ", head torn " + (d != null && d.IsTorn(ApePart.Head)) + ", dummy " + (d != null && d.Alive ? "alive" : "dead"));
        MonsterPlayer.TestGrips = 0;
        yield return new WaitForSeconds(0.5f);
    }

    // ---- dying in the sandbox: back in the sandbox
    private IEnumerator RespawnInSandbox()
    {
        Transform at;
        if (!GillaModeButton.Arrival(NetworkBootstrap.Lobby.Sandbox, out at) || at == null) { Log("FAIL no sandbox arrival point"); yield break; }
        GillaPlaces.Prepare(at.position);
        GillaTeleport.To(at.position, at.forward);
        yield return new WaitForSeconds(3f);
        Log("in " + GillaPlaces.CurrentName + " at " + KillCam.Local.head.position.ToString("F1"));
        KillCam.Local.Blasted(Vector3.up * 3f, 6, true);
        float until = Time.time + 20f;
        yield return new WaitForSeconds(1f);
        while (Time.time < until && KillCam.Local.Busy) yield return null;
        yield return new WaitForSeconds(2f);
        string place = GillaPlaces.CurrentName ?? "";
        Log((place.StartsWith("SANDBOX") ? "PASS" : "FAIL") + " died in the sandbox, came back in " + place + " at " + KillCam.Local.head.position.ToString("F1") +
            " (arrival " + at.position.ToString("F1") + ")");
    }

    // ---- sandbox props dropped from 4 m: do they fall at gravity's pace, and does the red drum go off?
    private IEnumerator PropsFall()
    {
        Transform at;
        if (!GillaModeButton.Arrival(NetworkBootstrap.Lobby.Sandbox, out at) || at == null) { Log("FAIL no sandbox arrival point"); yield break; }
        GillaPlaces.Prepare(at.position);
        GillaTeleport.To(at.position, at.forward);
        yield return new WaitForSeconds(3f);
        foreach (string kind in new[] { "Crate", "Drum", "DrumRed" })
        {
            var drop = new GameObject("KillTest drop").transform;
            drop.position = KillCam.Local.head.position + at.forward * 2.5f + Vector3.up * 3f;
            var before = new HashSet<GillaSandboxProp>(GillaSandboxProp.All);
            GillaSandbox.SpawnProp(kind, drop);
            Destroy(drop.gameObject);
            GillaSandboxProp p = null;
            float until = Time.time + 3f;
            while (p == null && Time.time < until) { p = GillaSandboxProp.All.FirstOrDefault(x => x != null && !before.Contains(x)); yield return null; }
            if (p == null) { Log("FAIL no " + kind + " dropped"); continue; }
            Rigidbody rb = p.GetComponent<Rigidbody>();
            float y0 = p.transform.position.y, t0 = Time.time;
            float fastest = 0f;
            var samples = new List<string>();
            until = Time.time + 3f;
            while (Time.time < until && p != null && !p.Broken)
            {
                float v = rb != null ? -rb.linearVelocity.y : 0f;
                fastest = Mathf.Max(fastest, v);
                if (samples.Count < 8 && Time.time - t0 >= samples.Count * 0.15f)
                    samples.Add((Time.time - t0).ToString("F2") + "s y" + (p.transform.position.y - y0).ToString("F2") + " v" + v.ToString("F1") + (rb != null && rb.isKinematic ? " KIN" : ""));
                yield return null;
            }
            float h = 3.3f;
            float expect = Mathf.Sqrt(2f * 9.81f * h);
            Log(kind + ": fastest fall " + fastest.ToString("F1") + " m/s (free fall from ~" + h + " m: " + expect.ToString("F1") + "), " +
                (p == null || p.Broken ? "BROKE/WENT OFF" : "intact") + " | " + string.Join(", ", samples));
            yield return new WaitForSeconds(0.5f);
        }
    }

    // ---- an ore broken the way a pick breaks it (GillaOre.Struck): does its item come out, and stay?
    private static List<GameObject> OreItems()
    {
        var l = new List<GameObject>();
        foreach (Rigidbody rb in FindObjectsByType<Rigidbody>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (rb != null && (rb.name.StartsWith("Gilla_Item_Ore") || rb.name.StartsWith("Gilla_Item_Crystal"))) l.Add(rb.gameObject);
        return l;
    }

    private IEnumerator OreDrops()
    {
        var heard = new List<string>();
        Application.LogCallback grab = (msg, st, type) =>
        {
            if (type != LogType.Log && heard.Count < 12 && !msg.StartsWith("[KillTest]")) heard.Add(type + ": " + msg.Split('\n')[0]);
        };
        Application.logMessageReceived += grab;
        GillaOreVeins veins = null;
        float until = Time.time + 15f;
        while ((veins = GillaOreVeins.Instance) == null && Time.time < until) yield return null;
        if (veins == null) { Log("FAIL no ore veins in the scene"); Application.logMessageReceived -= grab; yield break; }
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        bool online = boot != null && boot.Runner != null && boot.Runner.IsRunning;
        Log("veins: " + veins.nodes.Length + " places, " + veins.ores.Count(o => o != null) + " ore objects, " +
            veins.ores.Count(o => o != null && o.Shown != GillaOre.Kind.None) + " showing ore | online " + online +
            " | room ore field " + (GillaOreField.Current != null ? (GillaOreField.Current.Live ? "live" : "not live") : "NONE") +
            " | item director " + (GillaItemDirector.Instance != null ? GillaItemDirector.Instance.kinds.Length + " kinds" : "NONE"));
        {
            var rf = GillaOreField.Current;
            var rn = boot != null ? boot.Runner : null;
            Log("room: " + (rn != null ? rn.SessionInfo.Name + ", players " + rn.ActivePlayers.Count() + ", me " + rn.LocalPlayer + ", master " + rn.IsSharedModeMasterClient : "no runner") +
                " | ore field owner " + (rf != null ? rf.Object.StateAuthority + " (mine " + rf.Mine + ")" : "none"));
        }
        var showing = veins.ores.Where(o => o != null && o.Shown != GillaOre.Kind.None).ToList();
        Log("ores by kind: " + string.Join(", ", showing.GroupBy(o => o.Shown).Select(g => g.Key + " " + g.Count() + " (y " +
            g.Min(o => o.transform.position.y).ToString("F0") + ".." + g.Max(o => o.transform.position.y).ToString("F0") + ")")) +
            " | all ore places y " + veins.ores.Where(o => o != null).Min(o => o.transform.position.y).ToString("F0") + ".." +
            veins.ores.Where(o => o != null).Max(o => o.transform.position.y).ToString("F0"));
        // one of each kind there is, the deepest of it (the deep mines' first)
        var picks = showing.GroupBy(o => o.Shown).Select(g => g.OrderBy(o => o.transform.position.y).First()).OrderBy(o => o.transform.position.y).ToList();
        for (int round = 0; round < picks.Count; round++)
        {
            GillaOre ore = picks[round].Shown != GillaOre.Kind.None && !picks[round].BrokeHere ? picks[round] : null;
            if (ore == null)
            {
                int node = System.Array.FindIndex(veins.ores, o => o != null);
                if (node < 0) { Log("FAIL no ore objects at all"); break; }
                veins.SetForTest(node, GillaOre.Kind.Copper);
                yield return new WaitForSeconds(1f);
                ore = veins.ores[node];
                Log("no ore was showing: set copper on place " + node + " -> shows " + ore.Shown);
                if (ore.Shown == GillaOre.Kind.None) break;
            }
            Vector3 n = veins.nodes[ore.node].normal;
            n = veins.transform.TransformDirection(n);
            if (n.sqrMagnitude < 1e-6f) n = Vector3.up;
            n.Normalize();
            Vector3 stand = ore.transform.position + n * 1.2f;
            GillaPlaces.Prepare(stand);
            GillaMineZones.Prepare(stand);
            GillaTeleport.To(stand, -n);
            yield return new WaitForSeconds(2.5f);
            var before = new HashSet<GameObject>(OreItems());
            GillaOre.Kind kind = ore.Shown;
            int strikes = 0;
            bool broke = false;
            var f = GillaOreField.Current;
            var seq = new List<string>();
            while (!broke && strikes < 40)
            {
                int had = f != null ? f.DamageAt(ore.node) : -1;
                broke = ore.Struck(ore.Middle, n, 8);
                strikes++;
                seq.Add(had + ">" + (f != null ? f.DamageAt(ore.node) : -1) + (f != null && f.KindAt(ore.node) == 0 ? "X" : ""));
                if (!broke)
                {
                    yield return new WaitForSeconds(0.2f);
                    seq.Add("~" + (f != null ? f.DamageAt(ore.node) : -1));
                }
            }
            float t0 = Time.time;
            var later = new List<string>();
            int lastD = -2, lastK = -2;
            while (Time.time - t0 < 2.5f)
            {
                int d = f != null ? f.DamageAt(ore.node) : -1, k = f != null ? f.KindAt(ore.node) : -1;
                if (d != lastD || k != lastK) { later.Add((Time.time - t0).ToString("F2") + "s " + (GillaOre.Kind)k + " " + d); lastD = d; lastK = k; }
                yield return null;
            }
            Log("   field damage per strike: " + string.Join(" ", seq) + " | after the last: " + string.Join(", ", later));
            Log("   " + strikes + " strikes of 8 (health " + ore.HealthOf(kind) + "); field now says " + (f != null && f.Live ? ((GillaOre.Kind)f.KindAt(ore.node)) + " damage " + f.DamageAt(ore.node) : "no field"));
            yield return new WaitForSeconds(0.6f);
            var fresh = OreItems().Where(g => !before.Contains(g)).ToList();
            var at0 = fresh.ToDictionary(g => g, g => g.transform.position);
            Log("round " + (round + 1) + ": " + kind + " at " + ore.transform.position.ToString("F1") + " (place " + ore.node + ", worth " + veins.Worth(ore.node) +
                ") struck -> broke " + broke + ", items out after 3.1 s: " + fresh.Count +
                (fresh.Count > 0 ? " [" + string.Join(", ", fresh.Select(g => g.name + (g.activeInHierarchy ? "" : " INACTIVE") + " at " + g.transform.position.ToString("F1"))) + "]" : ""));
            yield return new WaitForSeconds(3f);
            foreach (GameObject g in fresh)
            {
                if (g == null) { Log("   an item was GONE within 3.6 s"); continue; }
                Rigidbody rb = g.GetComponent<Rigidbody>();
                Log("   " + g.name + " fell " + (at0[g].y - g.transform.position.y).ToString("F2") + " m, now " + g.transform.position.ToString("F1") +
                    (rb != null ? (rb.isKinematic ? " KINEMATIC" : "") + " v " + rb.linearVelocity.magnitude.ToString("F1") : " no body") +
                    (g.activeInHierarchy ? "" : " INACTIVE"));
            }
            yield return new WaitForSeconds(0.5f);
        }
        Application.logMessageReceived -= grab;
        Log("warnings/errors meanwhile: " + (heard.Count == 0 ? "none" : string.Join(" || ", heard)));
    }

    // ---- name tags over heads: what's there, shown or not, and why
    private IEnumerator Names()
    {
        yield return new WaitForSeconds(2f);
        Log("GillaName.Current '" + GillaName.Current + "' (from Meta " + GillaName.FromMeta + ")");
        FieldInfo tagField = typeof(NetworkApe).GetField("nameTag", BindingFlags.NonPublic | BindingFlags.Instance);
        foreach (NetworkApe a in NetworkApe.All)
        {
            if (a == null) continue;
            NameTag t = tagField != null ? tagField.GetValue(a) as NameTag : null;
            Log("ape " + (a.IsLocal ? "(you)" : a.PlayerName) + ": nick '" + a.PlayerName + "', tag " + (t != null ? Describe(t) : "NONE (tagMaterial " + (a.tagMaterial != null) + ")"));
        }
        NameTag yours = NameTag.Yours;
        Log("NameTag.Yours: " + (yours != null ? Describe(yours) : "NONE"));
        foreach (NameTag t in FindObjectsByType<NameTag>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            Log("tag object '" + t.name + "' " + Describe(t));
    }

    // Your own name tag rendered by a camera of its own (its layer only) into a texture: how many pixels
    // it actually draws (0: the shader shows nothing).
    private IEnumerator NameDrawn()
    {
        NameTag t = NameTag.Yours;
        if (t == null) { Log("FAIL no tag of yours to draw"); yield break; }
        var go = new GameObject("KillTest name camera");
        Camera cam = go.AddComponent<Camera>();
        var rt = new RenderTexture(256, 128, 24, RenderTextureFormat.ARGB32);
        cam.targetTexture = rt;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
        cam.cullingMask = 1 << t.gameObject.layer;
        cam.nearClipPlane = 0.05f;
        cam.fieldOfView = 30f;
        cam.enabled = false;
        Vector3 front = t.transform.position - t.transform.forward * 1.6f;   // in front of its face
        go.transform.position = front;
        go.transform.rotation = Quaternion.LookRotation(t.transform.position - front, Vector3.up);
        yield return null;
        cam.Render();
        var prev = RenderTexture.active;
        RenderTexture.active = rt;
        var tex = new Texture2D(256, 128, TextureFormat.RGBA32, false);
        tex.ReadPixels(new Rect(0, 0, 256, 128), 0, 0);
        tex.Apply();
        RenderTexture.active = prev;
        int lit = 0;
        foreach (Color32 c in tex.GetPixels32()) if (c.a > 20 || c.r > 20 || c.g > 20 || c.b > 20) lit++;
        Log((lit > 0 ? "PASS" : "FAIL") + " your name tag draws " + lit + " pixels (text '" + t.Text + "')");
        cam.targetTexture = null;
        Destroy(go); Destroy(rt); Destroy(tex);
        yield return SeenInWorld(t);
    }

    // As another player sees it: a whole-scene camera (the main camera's layers) behind and above you,
    // your tag put on the other players' layer for the test; drawn with it on and off, pixels that differ.
    private IEnumerator SeenInWorld(NameTag t)
    {
        Camera main = Camera.main;
        int oldLayer = t.gameObject.layer;
        t.gameObject.layer = 12;   // Apes: what a remote player's tag is on
        var go = new GameObject("KillTest world camera");
        Camera cam = go.AddComponent<Camera>();
        if (main != null) cam.CopyFrom(main);
        cam.enabled = false;
        cam.cullingMask = main != null ? main.cullingMask | (1 << 12) : ~0;
        var rt = new RenderTexture(320, 240, 24, RenderTextureFormat.ARGB32);
        cam.targetTexture = rt;
        Vector3 at = t.transform.position;
        Vector3 spot = at + Vector3.forward * 2f;
        string clear = "none clear";
        for (int k = 0; k < 16; k++)
        {
            float a = k * Mathf.PI / 8f;
            Vector3 c = at + new Vector3(Mathf.Sin(a), 0.1f, Mathf.Cos(a)) * 1.8f;
            if (Physics.Linecast(at, c, ~0, QueryTriggerInteraction.Ignore) || Physics.Linecast(c, at, ~0, QueryTriggerInteraction.Ignore)) continue;
            spot = c; clear = "clear line from " + (k * 22.5f).ToString("F0") + " deg";
            break;
        }
        Log("world camera: " + clear);
        go.transform.position = spot;
        go.transform.rotation = Quaternion.LookRotation(at - go.transform.position, Vector3.up);
        yield return null;
        Renderer r = t.GetComponent<Renderer>();
        Color32[] on = Grab(cam, rt);
        bool was = r.enabled;
        r.enabled = false;
        Color32[] off = Grab(cam, rt);
        r.enabled = was;
        int diff = 0;
        for (int i = 0; i < on.Length; i++)
            if (Mathf.Abs(on[i].r - off[i].r) + Mathf.Abs(on[i].g - off[i].g) + Mathf.Abs(on[i].b - off[i].b) > 30) diff++;
        Vector3 sp = cam.WorldToViewportPoint(at);
        Log((diff > 0 ? "PASS" : "FAIL") + " seen by a whole-scene camera: " + diff + " pixels change with the tag (tag on screen at " + sp.ToString("F2") + ", facing it: " +
            Vector3.Dot(t.transform.forward, (at - go.transform.position).normalized).ToString("F2") + ")");
        // which layer, drawn with it, hides it
        int full = cam.cullingMask;
        var hides = new List<string>();
        int alone = -1;
        for (int L = -1; L < 32; L++)
        {
            if (L >= 0 && ((full >> L) & 1) == 0) continue;
            if (L == 12) continue;
            cam.cullingMask = (1 << 12) | (L >= 0 ? (1 << L) : 0);
            Color32[] a1 = Grab(cam, rt);
            r.enabled = false;
            Color32[] a0 = Grab(cam, rt);
            r.enabled = was;
            int d = 0;
            for (int i = 0; i < a1.Length; i++)
                if (Mathf.Abs(a1[i].r - a0[i].r) + Mathf.Abs(a1[i].g - a0[i].g) + Mathf.Abs(a1[i].b - a0[i].b) > 30) d++;
            if (L < 0) alone = d;
            else if (d == 0) hides.Add(L + " " + LayerMask.LayerToName(L));
        }
        Log("tag layer alone: " + alone + " pixels; layers that hide it when drawn with it: " + (hides.Count > 0 ? string.Join(", ", hides) : "none"));
        // split: the main camera's settings with the tag on its own layer (10), and a fresh camera with it on 12
        t.gameObject.layer = oldLayer;
        cam.cullingMask = 1 << oldLayer;
        Log("main-camera copy, tag on its own layer " + oldLayer + ": " + Changed(cam, rt, r) + " pixels");
        var go2 = new GameObject("KillTest fresh camera");
        Camera fresh = go2.AddComponent<Camera>();
        fresh.enabled = false;
        fresh.transform.SetPositionAndRotation(go.transform.position, go.transform.rotation);
        fresh.targetTexture = rt;
        t.gameObject.layer = 12;
        fresh.cullingMask = 1 << 12;
        Log("fresh camera, tag on layer 12: " + Changed(fresh, rt, r) + " pixels");
        fresh.clearFlags = CameraClearFlags.SolidColor; fresh.backgroundColor = Color.black;
        Log("fresh camera solid clear, layer 12: " + Changed(fresh, rt, r) + " pixels");
        if (main != null)
        {
            float[] lcd = main.layerCullDistances;
            Log("main camera: far " + main.farClipPlane + " near " + main.nearClipPlane + " cull dist[10]=" + lcd[10] + " [12]=" + lcd[12] + " spherical " + main.layerCullSpherical +
                " hdr " + main.allowHDR + " msaa " + main.allowMSAA + " clear " + main.clearFlags + " occlusion " + main.useOcclusionCulling);
        }
        // from the camera that worked (NameDrawn's), one thing changed at a time
        t.gameObject.layer = oldLayer;
        fresh.cullingMask = 1 << oldLayer;
        fresh.clearFlags = CameraClearFlags.SolidColor; fresh.backgroundColor = new Color(0f, 0f, 0f, 0f);
        Vector3 front = t.transform.position - t.transform.forward * 1.6f;
        void Put(Vector3 p) { fresh.transform.SetPositionAndRotation(p, Quaternion.LookRotation(t.transform.position - p, Vector3.up)); }
        var rtSmall = new RenderTexture(256, 128, 24, RenderTextureFormat.ARGB32);
        fresh.targetTexture = rtSmall;
        fresh.nearClipPlane = 0.05f; fresh.fieldOfView = 30f; Put(front);
        Log("A as NameDrawn: " + Changed(fresh, rtSmall, r) + " | scale " + t.transform.lossyScale.ToString("F2") + " fwd " + t.transform.forward.ToString("F2"));
        fresh.fieldOfView = 60f;
        Log("B fov 60: " + Changed(fresh, rtSmall, r));
        fresh.fieldOfView = 30f; fresh.targetTexture = rt;
        Log("C rt 320x240: " + Changed(fresh, rt, r));
        fresh.targetTexture = rtSmall; fresh.nearClipPlane = 0.3f;
        Log("D near 0.3: " + Changed(fresh, rtSmall, r));
        fresh.nearClipPlane = 0.05f; Put(go.transform.position);
        Log("E at the clear spot: " + Changed(fresh, rtSmall, r) + " | fwd after " + t.transform.forward.ToString("F2"));
        Put(t.transform.position + t.transform.forward * 1.6f);
        Log("F behind it: " + Changed(fresh, rtSmall, r));
        // what draws: a stock URP unlit material on the same quad; our shader without the letters block; with it
        Put(front);
        Material ours = r.sharedMaterial;
        var block = new MaterialPropertyBlock();
        r.GetPropertyBlock(block);
        Texture letters = block.GetTexture("_BaseMap");
        Log("G letters texture in the block: " + (letters != null ? letters.name + " " + letters.width + "x" + letters.height : "NONE") +
            ", _TagColour " + block.GetVector("_TagColour") + ", material _BaseColor " + ours.GetColor("_BaseColor"));
        var unlit = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        unlit.color = Color.magenta;
        r.sharedMaterial = unlit;
        r.SetPropertyBlock(null);
        Log("H stock URP unlit on the quad: " + Changed(fresh, rtSmall, r));
        r.sharedMaterial = ours;
        Log("I our shader, no block (white letters texture): " + Changed(fresh, rtSmall, r));
        r.SetPropertyBlock(block);
        Log("J our shader with its block: " + Changed(fresh, rtSmall, r));
        Destroy(unlit);
        fresh.targetTexture = null;
        Destroy(rtSmall);
        Destroy(go2);
        t.gameObject.layer = oldLayer;
        cam.targetTexture = null;
        Destroy(go); Destroy(rt);
    }

    private static int Changed(Camera cam, RenderTexture rt, Renderer r)
    {
        Color32[] a1 = Grab(cam, rt);
        bool was = r.enabled;
        r.enabled = false;
        Color32[] a0 = Grab(cam, rt);
        r.enabled = was;
        int d = 0;
        for (int i = 0; i < a1.Length; i++)
            if (Mathf.Abs(a1[i].r - a0[i].r) + Mathf.Abs(a1[i].g - a0[i].g) + Mathf.Abs(a1[i].b - a0[i].b) > 30) d++;
        return d;
    }

    private static Color32[] Grab(Camera cam, RenderTexture rt)
    {
        cam.Render();
        var prev = RenderTexture.active;
        RenderTexture.active = rt;
        var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
        tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
        tex.Apply();
        RenderTexture.active = prev;
        Color32[] px = tex.GetPixels32();
        Destroy(tex);
        return px;
    }

    private static string Describe(NameTag t)
    {
        Renderer r = t.GetComponent<Renderer>();
        Camera cam = Camera.main;
        bool inMask = cam != null && (cam.cullingMask & (1 << t.gameObject.layer)) != 0;
        Material m = r != null ? r.sharedMaterial : null;
        return "text '" + t.Text + "' showing " + t.Showing + " active " + t.gameObject.activeInHierarchy + " layer " + t.gameObject.layer + " (" + LayerMask.LayerToName(t.gameObject.layer) +
               ", camera sees it " + inMask + ") at " + t.transform.position.ToString("F1") + " scale " + t.transform.lossyScale.ToString("F2") +
               " shader " + (m != null && m.shader != null ? m.shader.name + " supported " + m.shader.isSupported : "none") +
               " forward " + t.transform.forward.ToString("F2") + " up " + t.transform.up.ToString("F2");
    }

    // Bodies left lying (cut, blown apart) near the saw: out of the way of the next test.
    // ---- the saw's lag: an arm put on the running bar (the forearm, the fingers, the upper arm: the dummy turned
    // so its arm sticks out toward you and the bar meets it first), then its middle. Logs the worst frame from
    // touching it to a second and a half after (and the usual frame before), what took the time in any slow
    // frame (the game's profiler markers), and whether one touch cuts once: held in the bar after (its
    // shoulder there), nothing more's cut; out and back in, it is.
    private IEnumerator SawLag()
    {
        yield return Become("Robot");
        yield return new WaitForSeconds(0.5f);
        if (RobotSaw.Mine == null) { Log("FAIL the robot you play has no saw"); yield break; }
        RobotSaw.TestTrigger = 1f;
        float until = Time.time + 5f;
        while (Time.time < until && !(RobotSaw.MineOut && RobotSaw.Mine.Now == RobotSaw.Phase.Spin)) yield return null;
        GillaSawHits hits = RobotSaw.Mine.GetComponent<GillaSawHits>();
        if (hits == null) { Log("FAIL no GillaSawHits on your saw"); yield break; }
        StartMarkers();
        Vector3 side = Vector3.Cross(Vector3.up, KillCam.Local.head.forward).normalized;
        string[] where = { "lowerarm_R", "index3_R", "upperarm_R", "middle" };
        for (int k = 0; k < where.Length; k++)
        {
            ClearBodies();
            yield return Spawn(InFront(2.5f) + side * (1.5f + k));
            if (spawned == null) break;
            GillaDummy d = spawned;
            bool middle = where[k] == "middle";
            Transform bone = middle ? null : d.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == where[k]);
            Transform shoulder = d.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "upperarm_R");
            if ((!middle && bone == null) || shoulder == null) { Log("FAIL dummy has no " + where[k]); continue; }
            Vector3 back0, tip0, n0; float h0;
            if (!middle && hits.Bar(out back0, out tip0, out n0, out h0))
            {
                // its right arm out toward the bar's back, so the bar's nose meets the arm before the body
                Vector3 armOut = shoulder.position - d.Middle; armOut.y = 0f;
                Vector3 want = back0 - tip0; want.y = 0f;
                if (armOut.sqrMagnitude > 1e-6f && want.sqrMagnitude > 1e-6f)
                    d.transform.rotation = Quaternion.FromToRotation(armOut.normalized, want.normalized) * d.transform.rotation;
                yield return null;
            }
            var usual = new List<float>();
            for (int i = 0; i < 30; i++) { yield return null; usual.Add(Time.unscaledDeltaTime * 1000f); }
            usual.Sort();
            float worst = 0f, worstAt = -1f, touched = -1f, off = -1f;
            int firstThroughs = hits.Throughs;
            float waitedBefore = GillaWounds.LastSawWaitMs;
            var slow = new List<string>();
            until = Time.time + 3f;
            while (Time.time < until && (off < 0f || Time.time < off + 1.5f) && d != null)
            {
                Vector3 back, tip, normal; float half;
                if (hits.Bar(out back, out tip, out normal, out half) && (d.Alive || off < 0f))
                {
                    Vector3 point = middle ? d.Middle : (off < 0f ? PointOn(bone) : shoulder.position);   // after: its shoulder stays in the bar
                    d.transform.position += Vector3.Lerp(back, tip, middle ? 0.6f : 0.96f) - point;
                    if (touched < 0f) touched = Time.time;
                }
                yield return null;
                float ms = Time.unscaledDeltaTime * 1000f;
                if (touched > 0f && ms > worst) { worst = ms; worstAt = Time.time - touched; }
                if (touched > 0f && ms > 30f && slow.Count < 6) slow.Add(ms.ToString("F0") + " ms at " + ((Time.time - touched) * 1000f).ToString("F0") + ": " + Markers());
                if (off < 0f && d != null && (middle ? !d.Alive : d.IsTorn(ApePart.ArmR))) off = Time.time;
            }
            int cuts = hits.Throughs - firstThroughs;
            Log((off > 0f ? "PASS" : "FAIL") + " " + where[k] + " on the bar: " + (middle ? "dead " : "arm off ") + (off > 0f) + (off > 0f ? " " + ((off - touched) * 1000f).ToString("F0") + " ms after touching" : "") +
                ", worst frame " + worst.ToString("F1") + " ms (" + (worstAt * 1000f).ToString("F0") + " ms in; usual " + usual[usual.Count / 2].ToString("F1") + " ms), cut held the main thread " +
                (GillaWounds.LastSawWaitMs != waitedBefore ? GillaWounds.LastSawWaitMs.ToString("F1") : "0") + " ms, dummy " + (d != null && d.Alive ? "alive" : "dead") + ", " + cuts + " cut(s)");
            foreach (string s in slow) Log("    slow frame " + s);
            if (!middle) Log((cuts == 1 ? "PASS" : "FAIL") + " one touch, one cut: " + cuts + " cut(s) while it stayed in the bar");
            if (k == 0 && d != null && d.Alive)
            {
                // out of the bar a moment, then its middle back in: a fresh touch cuts again
                d.transform.position += side * 1.2f;
                yield return new WaitForSeconds(0.4f);
                int was = hits.Throughs;
                until = Time.time + 2f;
                while (Time.time < until && d != null && d.Alive)
                {
                    Vector3 back, tip, normal; float half;
                    if (hits.Bar(out back, out tip, out normal, out half)) d.transform.position += Vector3.Lerp(back, tip, 0.6f) - d.Middle;
                    yield return null;
                }
                Log((d == null || !d.Alive ? "PASS" : "FAIL") + " out and back in cuts again: " + (hits.Throughs - was) + " cut(s), dummy " + (d != null && d.Alive ? "alive" : "dead"));
                yield return new WaitForSeconds(1.5f);
            }
            yield return new WaitForSeconds(0.5f);
        }
        Log("cut times on the worker (ms, newest last): " + string.Join(", ", GillaRip.OwnCutTimes.Skip(Mathf.Max(0, GillaRip.OwnCutTimes.Count - 6)).Select(t => t.ToString("F0"))) +
            "; worst main-thread wait " + GillaWounds.WorstSawWaitMs.ToString("F1") + " ms; halves " + GillaDoorCut.LastFirstHalfMs.ToString("F0") + "/" + GillaDoorCut.LastSecondHalfMs.ToString("F0") + " ms");
        StopMarkers();
        RobotSaw.TestTrigger = 0f;
        yield return new WaitForSeconds(1f);
        PinkCheck();
    }

    private static bool DrawsInUrp(Shader s)
    {
        var lightMode = new UnityEngine.Rendering.ShaderTagId("LightMode");
        for (int p = 0; p < s.passCount; p++)
        {
            string mode = s.FindPassTagValue(p, lightMode).name;
            if (string.IsNullOrEmpty(mode) || mode == "UniversalForward" || mode == "UniversalForwardOnly" || mode == "SRPDefaultUnlit" || mode == "Universal2D") return true;
        }
        return false;
    }

    // Anything drawn magenta: a renderer with no material, or one whose shader can't draw here.
    private static void PinkCheck()
    {
        var seen = new Dictionary<string, int>();
        foreach (Renderer r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            if (r == null || !r.enabled || !r.gameObject.activeInHierarchy || r is ParticleSystemRenderer || r is LineRenderer || r is TrailRenderer) continue;
            Material[] mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                Material m = mats[i];
                string why = m == null ? "no material" : (m.shader == null ? "no shader" : (!m.shader.isSupported || m.shader.name == "Hidden/InternalErrorShader" ? "shader " + m.shader.name + " can't draw" :
                    (!DrawsInUrp(m.shader) ? "shader " + m.shader.name + " has no URP pass" : null)));
                if (why == null && m != null && r is MeshRenderer && r.GetComponent<MeshFilter>() != null && r.GetComponent<MeshFilter>().sharedMesh != null && i >= r.GetComponent<MeshFilter>().sharedMesh.subMeshCount) continue;
                if (why == null) continue;
                Transform t = r.transform;
                string path = t.name;
                for (int up = 0; up < 3 && t.parent != null; up++) { t = t.parent; path = t.name + "/" + path; }
                string key = path + " [" + i + "] " + why + (m != null ? " (" + m.name + ")" : "");
                int c; seen.TryGetValue(key, out c); seen[key] = c + 1;
            }
        }
        Log((seen.Count == 0 ? "PASS" : "FAIL") + " nothing drawn magenta: " + seen.Count + " kind(s)");
        foreach (var kv in seen.Take(15)) Log("    magenta: " + kv.Key + (kv.Value > 1 ? " x" + kv.Value : ""));
    }

    // The game's own profiler markers (Gilla.*) and the engine's usual hitches, read each frame.
    private readonly List<(string name, Unity.Profiling.ProfilerRecorder rec)> markers = new List<(string, Unity.Profiling.ProfilerRecorder)>();

    private void StartMarkers()
    {
        var all = new List<Unity.Profiling.LowLevel.Unsafe.ProfilerRecorderHandle>();
        Unity.Profiling.LowLevel.Unsafe.ProfilerRecorderHandle.GetAvailable(all);
        string[] engine = { "Shader.CreateGPUProgram", "GC.Collect", "Mesh.Bake", "BakeMesh", "Instantiate", "UploadMeshData", "Physics.Simulate", "Physics.ProcessReports",
            "SkinnedMeshRenderer", "CreateGPUProgram", "Loading.", "Destroy", "PlayerLoop", "FixedUpdate.PhysicsFixedUpdate", "Update.ScriptRunBehaviourUpdate",
            "PreLateUpdate.ScriptRunBehaviourLateUpdate", "Update.ScriptRunDelayedDynamicFrameRate", "Fusion" };
        foreach (var h in all)
        {
            var desc = Unity.Profiling.LowLevel.Unsafe.ProfilerRecorderHandle.GetDescription(h);
            string name = desc.Name;
            if (name == null) continue;
            bool want = name.StartsWith("Gilla.");
            for (int i = 0; i < engine.Length && !want; i++) want = name.Contains(engine[i]);
            if (!want || markers.Count > 200) continue;
            markers.Add((name, new Unity.Profiling.ProfilerRecorder(h, 2, Unity.Profiling.ProfilerRecorderOptions.Default)));
        }
        foreach (var m in markers) m.rec.Start();
        Log("watching " + markers.Count + " profiler markers");
    }

    private string Markers()
    {
        return string.Join(", ", markers.Select(m => (m.name, ms: m.rec.LastValue / 1e6)).Where(x => x.ms >= 2.0).OrderByDescending(x => x.ms).Take(10)
            .Select(x => x.name + " " + x.ms.ToString("F0")));
    }

    private void StopMarkers()
    {
        foreach (var m in markers) m.rec.Dispose();
        markers.Clear();
    }

    // A point along a bone toward its child (its far end, past the last finger joint).
    private static Vector3 PointOn(Transform bone)
    {
        if (bone.childCount > 0) return Vector3.Lerp(bone.position, bone.GetChild(0).position, 0.6f);
        return bone.parent != null ? bone.position + (bone.position - bone.parent.position) * 0.5f : bone.position;
    }

    private static void ClearBodies()
    {
        for (int i = GillaCorpse.All.Count - 1; i >= 0; i--)
        {
            GillaCorpse c = i < GillaCorpse.All.Count ? GillaCorpse.All[i] : null;
            if (c != null) c.gameObject.SetActive(false);
        }
    }

    private void Update() { if (holding && holdTarget != null) holdTarget.position = holdAt; }
    private void LateUpdate() { if (holding && holdTarget != null) holdTarget.position = holdAt; }
}
#endif
