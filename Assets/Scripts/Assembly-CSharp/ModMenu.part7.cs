// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (round 3): the mod menu's monster, give, join, door and ESP/tracer mods, and
// switching every mod off.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

public partial class ModMenu : MonoBehaviour
{
    private void BecomeMonster(int index, string name)
    {
        MonsterPlayer local = MonsterPlayer.Local;
        string msg;
        if (local == null)
        {
            msg = "CAN'T HERE";
        }
        else if (KillCam.Local != null && KillCam.Local.Busy)
        {
            msg = "NOT WHILE YOU'RE CAUGHT";
        }
        else if (index != 0)
        {
            hover = false;
            SetNoclip(false);
            SetLongArms(false);
            SetPlatforms(false);
            local.Become(index);
            msg = "YOU'RE " + name;
        }
        else
        {
            local.Become(0);
            msg = "YOU'RE THE APE AGAIN";
        }
        toast = msg;
        toastUntil = Time.unscaledTime + 2.2f;
    }

    // Coins, bolts and XP given to yourself: only the owner (the editor, or an account that owns the owner menu).
    private void Give(int coins, int bolts, int xp)
    {
        string msg;
        if (!ModMenuAccess.RowRing)
        {
            msg = "YOUR ID ISN'T IN ModMenuPlayers";
        }
        else
        {
            Coins.CacheFlareGauge(coins);
            Coins.SweepZone(bolts);
            GillaLevel.Add(xp);   // RECOVERY: the build's GillaLevel.Add takes a 2nd argument (0); the project's takes one
            GillaCloud.QueuePace(coins, bolts, xp);
            if (coins > 0)
            {
                msg = "+" + coins.ToString("N0") + " COINS";
            }
            else if (bolts > 0)
            {
                msg = "+" + bolts.ToString("N0") + " BOLTS";
            }
            else
            {
                msg = "+" + xp.ToString("N0") + " XP";
            }
        }
        toast = msg;
        toastUntil = Time.unscaledTime + 2.2f;
    }

    // The XP that takes you to a level (the XP boost counted), given a million at a time.
    private void GiveLevel(int level)
    {
        int need = GillaLevel.TotalFor(level) - GillaLevel.Xp;
        if (need <= 0)
        {
            toast = "YOU'RE LEVEL " + GillaLevel.Level.ToString() + " ALREADY";
        }
        else if (!ModMenuAccess.RowRing)
        {
            toast = "YOUR ID ISN'T IN ModMenuPlayers";
        }
        else
        {
            int give = need;
            if (GillaPurchases.LampCurve)
            {
                give = (int)((long)need * 2 / 3);
                while (GillaLevel.ForYou(give) < need)
                {
                    give++;
                }
            }
            while (give >= 1)
            {
                int chunk = give >= 1000000 ? 1000000 : give;
                Give(0, 0, chunk);
                give -= chunk;
            }
            toast = "LEVEL " + GillaLevel.Level.ToString();
        }
        toastUntil = Time.unscaledTime + 2.2f;
    }

    private void HealArms()
    {
        NetworkBootstrap net = NetworkBootstrap.Instance;
        string msg = "CAN'T HERE";
        if (net != null && net.tearing != null)
        {
            if (KillCam.Local != null && KillCam.Local.Busy)
            {
                msg = "NOT WHILE YOU'RE CAUGHT";
            }
            else
            {
                net.tearing.ResetAll();
                gt.InitializeValues();
                msg = "ARMS BACK";
            }
        }
        toast = msg;
        toastUntil = Time.unscaledTime + 2.2f;
    }

    private static NetworkBootstrap Net
    {
        get { return NetworkBootstrap.Instance; }
    }

    // The build calls NetworkBootstrap.RaiseRig(kind, code) / SplitBufferGrid(code): the project's JoinLobby / JoinRoom.
    private void Join(NetworkBootstrap.Lobby? kind, string code)
    {
        string msg;
        if (Net == null)
        {
            msg = "OFFLINE";
        }
        else
        {
            if (!kind.HasValue)
            {
                Net.JoinRoom(code);
            }
            else
            {
                Net.JoinLobby(kind.Value, code);
            }
            msg = "JOINING...";
        }
        toast = msg;
        toastUntil = Time.unscaledTime + 2.2f;
    }

    private void Rejoin()
    {
        if (Net == null)
        {
            toast = "OFFLINE";
            toastUntil = Time.unscaledTime + 2.2f;
            return;
        }
        // RECOVERY: unsure — the build passes "" when NetworkBootstrap.StepOrder (a public room) and else
        // NetworkBootstrap.LabelGloss (the room's code); the project's NetworkBootstrap has neither name yet.
        string room = Net.RoomCode;
        string code = Net.IsPublicCode(room) ? "" : room;
        Join(new NetworkBootstrap.Lobby?(Net.Kind), code);
    }

    private void OpenAllDoors()
    {
        int opened = 0;
        foreach (GillaDoor door in new List<GillaDoor>(GillaDoor.All))
        {
            if (door != null && !door.IsOpen && !door.Busy)
            {
                door.Press();
                opened++;
            }
        }
        string msg = "NO SHUT DOORS";
        if (opened > 0)
        {
            msg = string.Format("OPENED {0} DOORS", opened);
        }
        toast = msg;
        toastUntil = Time.unscaledTime + 2.2f;
    }

    private Material EspMat()
    {
        if (espMat == null)
        {
            Material m = new Material(font.material);
            m.name = "ModMenu ESP";
            m.mainTexture = Texture2D.whiteTexture;
            m.renderQueue = 4000;
            espMat = m;
        }
        return espMat;
    }

    private void UpdateEsp()
    {
        seen.Clear();
        Transform head = Head();
        if (monsterEsp)
        {
            foreach (MonsterBrain brain in MonsterBrain.All)
            {
                if (brain == null || !brain.isActiveAndEnabled)
                {
                    continue;
                }
                Marker marker;
                if (!markers.TryGetValue(brain, out marker))
                {
                    marker = MakeMarker(brain.name, monsterColour, brain.GetComponent<CharacterController>());
                    markers[brain] = marker;
                }
                Bounds b;
                if (marker.cc != null && marker.cc.enabled)
                {
                    b = marker.cc.bounds;
                }
                else
                {
                    b = new Bounds(brain.transform.position + Vector3.up, new Vector3(0.8f, 2f, 0.8f));
                }
                string label = brain.name.Replace("(Clone)", "").Trim();
                DrawMarker(marker, b, head, label);
                seen.Add(brain);
            }
        }
        if (playerEsp)
        {
            foreach (NetworkApe ape in NetworkApe.All)
            {
                if (ape == null || ape.IsLocal || ape.head == null)
                {
                    continue;
                }
                Marker marker;
                if (!markers.TryGetValue(ape, out marker))
                {
                    marker = MakeMarker("player", playerColour, null);
                    markers[ape] = marker;
                }
                Vector3 pos = ape.head.position;
                string label = string.IsNullOrEmpty(ape.PlayerName) ? "PLAYER" : ape.PlayerName;
                Bounds b = new Bounds(pos + Vector3.up * -0.55f, new Vector3(0.7f, 1.4f, 0.7f));
                DrawMarker(marker, b, head, label);
                seen.Add(ape);
            }
        }
        gone.Clear();
        foreach (KeyValuePair<Object, Marker> pair in markers)
        {
            if (pair.Key == null || !seen.Contains(pair.Key))
            {
                gone.Add(pair.Key);
            }
        }
        foreach (Object key in gone)
        {
            DestroyMarker(markers[key]);
            markers.Remove(key);
        }
    }

    private void DrawMarker(Marker m, Bounds box, Transform head, string name)
    {
        Vector3 headPos = head.position;
        Vector3 c = box.center;
        Vector3 e = box.extents;
        float x0 = c.x - e.x, x1 = c.x + e.x;
        float y0 = c.y - e.y, y1 = c.y + e.y;
        float z0 = c.z - e.z, z1 = c.z + e.z;
        corners[0] = new Vector3(x0, y0, z0);
        corners[1] = new Vector3(x1, y0, z0);
        corners[2] = new Vector3(x1, y0, z1);
        corners[3] = new Vector3(x0, y0, z1);
        corners[4] = new Vector3(x0, y0, z0);
        corners[5] = new Vector3(x0, y1, z0);
        corners[6] = new Vector3(x1, y1, z0);
        corners[7] = new Vector3(x1, y0, z0);
        corners[8] = new Vector3(x1, y1, z0);
        corners[9] = new Vector3(x1, y1, z1);
        corners[10] = new Vector3(x1, y0, z1);
        corners[11] = new Vector3(x1, y1, z1);
        corners[12] = new Vector3(x0, y1, z1);
        corners[13] = new Vector3(x0, y0, z1);
        corners[14] = new Vector3(x0, y1, z1);
        corners[15] = new Vector3(x0, y1, z0);
        float dist = Vector3.Distance(headPos, box.center);
        m.box.SetPositions(corners);
        m.box.widthMultiplier = Mathf.Clamp(dist * 0.004f, 0.008f, 0.08f);
        Vector3 labelPos = new Vector3(box.center.x, dist * 0.01f + y1 + 0.15f, box.center.z);
        Transform lt = m.label.transform;
        Quaternion rot = Quaternion.LookRotation(labelPos - head.position, Vector3.up);
        lt.SetPositionAndRotation(labelPos, rot);
        TextMesh label = m.label;
        float size = Mathf.Clamp(dist * 0.012f, 0.03f, 0.5f);
        label.characterSize = size * 10f / label.fontSize;
        label.text = name + "  " + Mathf.RoundToInt(dist).ToString() + "m";
    }

    private Marker MakeMarker(string name, Color colour, CharacterController cc)
    {
        Marker marker = new Marker();
        marker.cc = cc;
        GameObject go = new GameObject("ModMenu ESP " + name);
        marker.box = go.AddComponent<LineRenderer>();
        marker.box.sharedMaterial = EspMat();
        marker.box.useWorldSpace = true;
        marker.box.positionCount = corners.Length;
        marker.box.endColor = colour;
        marker.box.startColor = colour;
        marker.box.numCornerVertices = 0;
        marker.box.shadowCastingMode = ShadowCastingMode.Off;
        marker.box.receiveShadows = false;
        GameObject labelGo = new GameObject("Label");
        marker.label = labelGo.AddComponent<TextMesh>();
        marker.label.transform.SetParent(go.transform, false);
        marker.label.font = font;
        MeshRenderer mr = marker.label.GetComponent<MeshRenderer>();
        mr.sharedMaterial = font.material;
        marker.label.fontSize = 64;
        marker.label.anchor = TextAnchor.LowerCenter;
        marker.label.alignment = TextAlignment.Center;
        marker.label.color = colour;
        return marker;
    }

    private static void DestroyMarker(Marker m)
    {
        if (m != null && m.box != null)
        {
            Object.Destroy(m.box.gameObject);
        }
    }

    private void ClearMarkers(bool monsters)
    {
        gone.Clear();
        foreach (KeyValuePair<Object, Marker> pair in markers)
        {
            Object key = pair.Key;
            if (key == null || (key is MonsterBrain) == monsters)
            {
                gone.Add(key);
            }
        }
        foreach (Object key in gone)
        {
            DestroyMarker(markers[key]);
            markers.Remove(key);
        }
    }

    private void UpdateTracers()
    {
        seen.Clear();
        Vector3 from = RightHand();
        foreach (MonsterBrain brain in MonsterBrain.All)
        {
            if (brain != null && brain.isActiveAndEnabled)
            {
                Vector3 to = brain.transform.position + Vector3.up;
                Line(brain, from, to, monsterColour);
            }
        }
        foreach (NetworkApe ape in NetworkApe.All)
        {
            if (ape != null && !ape.IsLocal && ape.head != null)
            {
                Line(ape, from, ape.head.position, playerColour);
            }
        }
        gone.Clear();
        foreach (KeyValuePair<Object, LineRenderer> pair in lines)
        {
            if (pair.Key == null || !seen.Contains(pair.Key))
            {
                gone.Add(pair.Key);
            }
        }
        foreach (Object key in gone)
        {
            if (lines[key] != null)
            {
                Object.Destroy(lines[key].gameObject);
            }
            lines.Remove(key);
        }
    }

    private void Line(Object key, Vector3 from, Vector3 to, Color colour)
    {
        seen.Add(key);
        LineRenderer line;
        if (!lines.TryGetValue(key, out line) || line == null)
        {
            GameObject go = new GameObject("ModMenu Tracer");
            line = go.AddComponent<LineRenderer>();
            line.sharedMaterial = EspMat();
            line.useWorldSpace = true;
            line.positionCount = 2;
            line.endColor = colour;
            line.startColor = colour;
            line.widthMultiplier = 0.006f;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            lines[key] = line;
        }
        line.SetPosition(0, from);
        line.SetPosition(1, to);
    }

    private void ClearTracers()
    {
        foreach (LineRenderer line in lines.Values)
        {
            if (line != null)
            {
                Object.Destroy(line.gameObject);
            }
        }
        lines.Clear();
    }

    // The OP menu's mods off (it was taken off or doesn't work here).
    private void OpModsOff()
    {
        fly = false;
        fastFly = false;
        hover = false;
        if (gt != null)
        {
            speed = false;
            superJumpOn = false;
            ApplyJump();
            SetLongArms(false);
        }
        SetFloating(false);
        if (gravityMode != 0)
        {
            gravityMode = 0;
            ApplyGravity();
        }
    }

    private void AllMods(bool on)
    {
        if (on)
        {
            return;
        }
        hover = false;
        fly = false;
        fastFly = false;
        if (gt != null)
        {
            speed = false;
            superJumpOn = false;
            ApplyJump();
            SetNoclip(false);
            SetLongArms(false);
        }
        SetFloating(false);
        if (gravityMode != 0)
        {
            gravityMode = 0;
            ApplyGravity();
        }
        SetPlatforms(false);
        monsterEsp = false;
        playerEsp = false;
        foreach (Marker m in markers.Values)
        {
            DestroyMarker(m);
        }
        markers.Clear();
        tracers = false;
        ClearTracers();
        if (MonsterBrain.Frozen)
        {
            SetFreeze(false);
        }
        if (NetworkApe.InvisibleHere)
        {
            NetworkApe.SetInvisible(false);
        }
        MonsterBrain.IgnoreLocal = false;
        MonsterPlayer.OwnerPunches = false;
        MonsterPlayer.MenuPunches = false;
    }

    private void AllOff()
    {
        AllMods(false);
        foreach (GameObject go in dropped)
        {
            if (go != null)
            {
                Object.Destroy(go);
            }
        }
        dropped.Clear();
        if (root != null)
        {
            shown = false;
            root.gameObject.SetActive(false);
        }
        if (cursor != null)
        {
            cursor.gameObject.SetActive(false);
        }
        HideToy(false);
    }
}
