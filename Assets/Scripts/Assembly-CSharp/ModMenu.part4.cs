// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (round 3): ModMenu's showing and hiding (Update, LateUpdate), where the board sits
// (Place3D, beside another board RowOffset), its animation (Animate, Step) and the hands and buttons it reads.
// The PC-desk hooks (DeskOpen / DeskPlaced / PlaceDesk / DeskPointer, ModMenu.Desk.cs) are the project's, for GorillaSim.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR;
using UnityEngine.InputSystem;

public partial class ModMenu : MonoBehaviour
{
    private void ShowPage()
    {
        if (pages.Count == 0)
        {
            return;
        }
        page = page < 0 ? 0 : Mathf.Min(page, pages.Count - 1);
        Page p = pages[page];
        if (pageText != null)
        {
            pageText.text = p.title;
        }
        if (countText != null)
        {
            countText.text = (page + 1).ToString() + " / " + pages.Count.ToString();
        }
        List<Item> items = !Simple ? p.items : simpleItems;
        for (int i = 0; i < rows.Count; i++)
        {
            Row r = rows[i];
            r.item = i < items.Count ? items[i] : null;
            Item item = r.item;
            r.bg.gameObject.SetActive(item != null);
            r.glow.gameObject.SetActive(item != null);
            if (item != null)
            {
                r.label.text = r.item.label;
                r.knobT = (r.item.on != null && r.item.on()) ? 1f : 0f;
                r.track.gameObject.SetActive(r.item.on != null && !Simple);
                r.arrow.gameObject.SetActive(r.item.on == null && r.item.value == null && !Simple);
                r.value.gameObject.SetActive(r.item.value != null && !Simple);
                r.pressT = 0f;
            }
        }
        for (int i = 0; i < dots.Count; i++)
        {
            dots[i].color = i == page ? Accent : DotOff;
        }
    }

    private void Update()
    {
        if (root == null || leaving)
        {
            return;
        }
        if (extra && host == null)
        {
            Leave();
            return;
        }
        if (!extra)
        {
            // A change of game (lobby kind): everything the menu switched on goes off.
            NetworkBootstrap net = NetworkBootstrap.Instance;
            if (net != null)
            {
                // RECOVERY: the build reads NetworkBootstrap.FrameStage (not in the project); Going is the same
                // (the queued room's kind, else the current one).
                NetworkBootstrap.Lobby now = net.Going;
                if (game.HasValue && game.Value != now)
                {
                    AllOff();
                    if (!extra)
                    {
                        NormalSize();
                    }
                }
                game = now;
            }
        }
        if (OwnersSide)
        {
            if (wasOff)
            {
                wasOff = false;
            }
        }
        else
        {
            bool off = ModMenuAccess.PoolSpot(kind);
            if (wasOff == off)
            {
                if (off)
                {
                    return;
                }
            }
            else
            {
                wasOff = off;
                if (off)
                {
                    if (extra)
                    {
                        Hide();
                    }
                    else
                    {
                        AllOff();
                        if (!extra)
                        {
                            NormalSize();
                        }
                    }
                    return;
                }
            }
        }
        bool want = stand != null ? Near() : MenuButton();
        if (want)
        {
            if (!shown)
            {
                shown = true;
                closing = false;
                root.gameObject.SetActive(true);
                anim = 0f;
                if (kind == Kind.Moderator && !modSending)
                {
                    modFrom = 0;
                    ModGo((ModStep)0);
                }
                ShowPage();
                Place3D();
                lastTouched = Touching();
            }
            anim = Mathf.MoveTowards(anim, 1f, Time.unscaledDeltaTime / 0.18f);
            Presses();
            if (swapping)
            {
                SwapBoard();
            }
        }
        else if (shown)
        {
            if (!closing)
            {
                closing = true;
                closeAt = Time.unscaledTime;
            }
            anim = Mathf.MoveTowards(anim, 0f, Time.unscaledDeltaTime / 0.1f);
            if (anim <= 0.02f || Time.unscaledTime - closeAt > 0.3f)
            {
                shown = false;
                closing = false;
                root.gameObject.SetActive(false);
            }
        }
        // RECOVERY: unsure — the build's ModTick may only run while the board is held up.
        if (kind == Kind.Moderator)
        {
            ModTick();
        }
        if (extra)
        {
            return;
        }
        HideToy(shown && stand == null);
        Mods(Time.deltaTime);
    }

    private void HideToy(bool hide)
    {
        CosmeticToy toy = null;
        if (hide && (int)GillaToys.Held == 0)
        {
            toy = GillaToys.Toy;
        }
        if (hiddenToy != null)
        {
            bool keep = toy != null && hiddenToy.Length != 0 && hiddenToy[0] != null
                && hiddenToy[0].transform.IsChildOf(toy.transform);
            if (!keep)
            {
                for (int i = 0; i < hiddenToy.Length; i++)
                {
                    Renderer r = hiddenToy[i];
                    if (r != null)
                    {
                        r.forceRenderingOff = false;
                    }
                }
                hiddenToy = null;
            }
        }
        if (toy == null || hiddenToy != null)
        {
            return;
        }
        hiddenToy = toy.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < hiddenToy.Length; i++)
        {
            hiddenToy[i].forceRenderingOff = true;
        }
    }

    private void LateUpdate()
    {
        if (shown)
        {
            Place3D();
            Animate();
        }
        if (cursor != null)
        {
            bool on = shown && !closing;
            if (on != cursor.gameObject.activeSelf)
            {
                cursor.gameObject.SetActive(on);
            }
            if (on)
            {
                Vector3 tip = Fingertip();
                if (DeskPlaced && !DeskPointer(out tip))
                {
                    on = false;   // the mouse isn't over the menu
                    cursor.gameObject.SetActive(false);
                }
                cursor.position = tip;
                float s = stand != null ? 1f : RigScale;
                cursor.localScale = Vector3.one * 0.012f * s;
            }
        }
        if (monsterEsp || playerEsp)
        {
            UpdateEsp();
        }
        if (tracers)
        {
            UpdateTracers();
        }
        Platforms();
    }

    private bool Near()
    {
        if (!stand.gameObject.activeInHierarchy)
        {
            return false;
        }
        return (Head().position - stand.position).sqrMagnitude < standReach * standReach;
    }

    private static bool MenuButton()
    {
        bool pressed = false;
        if (GillaDynamite.InHand(0))
        {
            return false;
        }
        UnityEngine.XR.InputDevice device = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
        if (device.isValid && device.TryGetFeatureValue(UnityEngine.XR.CommonUsages.secondaryButton, out pressed) && pressed)
        {
            return true;
        }
        if (GorillaSim.DesktopOn)
        {
            return DeskOpen();
        }
        if (Application.isEditor)
        {
            Keyboard kb = Keyboard.current;
            return kb != null && kb.mKey.isPressed;
        }
        return false;
    }

    private static bool FlyButton()
    {
        float trigger = 0f;
        UnityEngine.XR.InputDevice device = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
        if (device.isValid && device.TryGetFeatureValue(UnityEngine.XR.CommonUsages.trigger, out trigger) && trigger > 0.5f)
        {
            return true;
        }
        if (Application.isEditor)
        {
            Keyboard kb = Keyboard.current;
            return kb != null && kb.fKey.isPressed;
        }
        return false;
    }

    private static float Grip(XRNode node)
    {
        float grip = 0f;
        UnityEngine.XR.InputDevice device = InputDevices.GetDeviceAtXRNode(node);
        if (device.isValid)
        {
            if (!device.TryGetFeatureValue(UnityEngine.XR.CommonUsages.grip, out grip))
            {
                grip = 0f;
            }
            return grip;
        }
        return 0f;
    }

    private Transform Head()
    {
        if (KillCam.Local != null && KillCam.Local.head != null)
        {
            return KillCam.Local.head;
        }
        return gt.headCollider.transform;
    }

    private Vector3 LeftHand()
    {
        Transform t;
        if (!gt.leftHandDisabled && gt.leftHandFollower != null)
        {
            t = gt.leftHandFollower;
        }
        else
        {
            t = gt.leftHandTransform;
        }
        return t.position;
    }

    private Transform PalmHand()
    {
        if (NetworkBootstrap.Instance != null && NetworkBootstrap.Instance.leftHand != null)
        {
            return NetworkBootstrap.Instance.leftHand;
        }
        return gt.leftHandTransform;
    }

    private Vector3 RightHand()
    {
        Transform t;
        if (!gt.rightHandDisabled && gt.rightHandFollower != null)
        {
            t = gt.rightHandFollower;
        }
        else
        {
            t = gt.rightHandTransform;
        }
        return t.position;
    }

    private float RigScale
    {
        get
        {
            if (gt != null)
            {
                return Mathf.Clamp(gt.transform.lossyScale.x, 0.05f, 20f);
            }
            return 1f;
        }
    }

    private void Place3D()
    {
        if (stand != null)
        {
            root.SetPositionAndRotation(stand.position, stand.rotation);
            float e0 = closing ? anim * anim : EaseOutBack(anim);
            root.localScale = Vector3.one * (standWidth / W) * Mathf.Max(e0, 0.0001f);
            return;
        }
        if (extra && host != null)
        {
            place = host.place;
            outM = host.outM;
            turnDeg = host.turnDeg;
            sizeM = host.sizeM;
            upM = host.upM;
        }
        if (DeskPlaced)
        {
            PlaceDesk();
            return;
        }
        Quaternion handRot = gt.leftHandTransform.rotation;
        Vector3 pos = LeftHand();
        Quaternion turn = Quaternion.Euler(0f, 0f, turnDeg);
        float rig = RigScale;
        float scale = rig * sizeM * (opLook ? 1.15f : 1f) / Mathf.Max(W, H);
        Quaternion rot;
        switch (place)
        {
            case Place.Held:
            {
                Transform palm = PalmHand();
                Vector3 right = palm.right;
                Vector3 up = palm.rotation * CosmeticToy.HeadInHand;
                Vector3 fingers = palm.rotation * CosmeticToy.FingersInHand;
                Vector3 palmPos = palm.position;
                Quaternion look = Quaternion.LookRotation(-right, up);
                pos = palmPos + right * (rig * (outM + 0.055f - 0.05f))
                    + up * (rig * (upM - 0.03f) + scale * H * 0.25f)
                    + fingers * (rig * 0.055f);
                rot = look * turn;
                break;
            }
            case Place.Palm:
                pos += rig * (handRot * new Vector3(outM, 0f, upM));
                rot = handRot * Quaternion.LookRotation(Vector3.left, Vector3.forward) * turn;
                break;
            case Place.PalmFlipped:
                pos += rig * (handRot * new Vector3(outM, 0f, upM));
                rot = handRot * Quaternion.LookRotation(Vector3.left, Vector3.forward) * Quaternion.Euler(0f, 0f, 180f) * turn;
                break;
            case Place.BackOfHand:
                pos += rig * (handRot * new Vector3(-outM, 0f, upM));
                rot = handRot * Quaternion.LookRotation(Vector3.right, Vector3.forward) * turn;
                break;
            default:
            {
                Transform head = Head();
                Vector3 d = pos - head.position;
                if (d.sqrMagnitude < 0.0001f)
                {
                    d = head.forward;
                }
                Quaternion look = Quaternion.LookRotation(d, Vector3.up);
                pos += rig * (look * new Vector3(0.14f, upM + 0.08f, 0f));
                Vector3 d2 = pos - head.position;
                if (d2.sqrMagnitude <= 0.0001f)
                {
                    d2 = head.forward;
                }
                rot = Quaternion.LookRotation(d2, Vector3.up) * turn;
                break;
            }
        }
        root.SetPositionAndRotation(pos, rot);
        float e = closing ? anim * anim : EaseOutBack(anim);
        root.localScale = Vector3.one * scale * Mathf.Max(e, 0.0001f);
        if (extra && host != null)
        {
            root.position = root.position + (root.rotation * Vector3.right) * RowOffset(rig);
        }
    }

    private float RowOffset(float rig)
    {
        int mine = RowSpot(kind);
        int hostSpot = RowSpot(host.kind);
        float off = rig * 0.015f + (host.WidthM() + WidthM()) * 0.5f;
        host.GetComponents(rowBoards);
        foreach (ModMenu b in rowBoards)
        {
            if (b == this)
            {
                continue;
            }
            if (!b.extra || b.host != host || b.leaving)
            {
                continue;
            }
            int s = RowSpot(b.kind);
            if (hostSpot < mine)
            {
                if (s <= hostSpot || mine <= s)
                {
                    continue;
                }
            }
            else if (hostSpot <= s || s <= mine)
            {
                continue;
            }
            off += rig * 0.015f + b.WidthM();
        }
        rowBoards.Clear();
        if (mine <= hostSpot)
        {
            off = -off;
        }
        return off;
    }

    // Where a kind of board sits in the row beside the hand (left to right).
    private static int RowSpot(Kind k)
    {
        switch (k)
        {
            case Kind.Owner: return 1;
            case Kind.Size: return 0;
            case Kind.OP: return 2;
            case Kind.SizeAndOP: return 2;
            case Kind.Punch: return 3;
            case Kind.Moderator: return 4;
            case Kind.Teleport: return 5;
            default: return 2;
        }
    }

    private float WidthM()
    {
        return RigScale * W * sizeM * (opLook ? 1.15f : 1f) / Mathf.Max(W, H);
    }

    private static float EaseOutBack(float x)
    {
        float t = x - 1f;
        return t * t * 1.70158f + Mathf.Pow(t, 3f) * 2.70158f + 1f;
    }

    private void Animate()
    {
        float dt = Time.unscaledDeltaTime;
        if (extra && host != null && host.toastUntil > toastUntil)
        {
            toast = host.toast;
            toastUntil = host.toastUntil;
        }
        int dir = slideDir;
        slide = Mathf.MoveTowards(slide, 0f, dt / 0.16f);
        Color op = OpColourNow();
        float t = Time.timeSinceLevelLoad;
        float pulse = Mathf.Sin((t + t) * Mathf.PI / 1.6f);
        if (titleRim != null)
        {
            titleRim.effectColor = op;
        }
        if (frameDots != null)
        {
            frameDots.color = teleLook ? TeleGreen : op;
        }
        if (wash != null)
        {
            wash.color = new Color(op.r, op.g, op.b, (pulse * 0.5f + 0.5f) * 0.07f + 0.03f);
        }
        float slideX = slide * (slide * dir) * 120f;
        float knobStep = dt / 0.12f;
        foreach (Row r in rows)
        {
            if (r == null || r.item == null)
            {
                continue;
            }
            float target = (r.item.on != null && r.item.on()) ? 1f : 0f;
            r.knobT = Mathf.MoveTowards(r.knobT, target, knobStep);
            float k = r.knobT * r.knobT * (3f - (r.knobT + r.knobT));
            float c = Mathf.Clamp01(k);
            r.knob.rectTransform.anchoredPosition = new Vector2(c * 42f - 21f, 0f);
            r.track.color = Color.Lerp(SimpleOff, SimpleOn, c);
            r.knob.color = Color.Lerp(KnobOff, Color.white, c);
            // A locked row (a teleport place above your level): its lock and note shown, its colours dimmed.
            bool locked = r.item.locked != null && r.item.locked();
            if (r.lockIcon != null)
            {
                for (int i = 0; i < r.lockIcon.Length; i++)
                {
                    if (r.lockIcon[i] != null)
                    {
                        r.lockIcon[i].enabled = locked;
                    }
                }
            }
            if (r.lockNote != null)
            {
                r.lockNote.enabled = locked;
            }
            // RECOVERY: unsure — an unlocked row's words are taken as white (the colour they're made with).
            r.label.color = locked ? TeleLockedWords : Color.white;
            Color rowCol = locked ? TeleLockedRow : Color.Lerp(r.offCol, r.onCol, c);
            if (r.box != null)
            {
                for (int i = 0; i < r.box.Length; i++)
                {
                    Color line;
                    if (locked)
                    {
                        line = TeleLockedBox;
                    }
                    else if (teleLook)
                    {
                        line = TeleBox;
                    }
                    else if (opLook)
                    {
                        line = Color.Lerp(Color.Lerp(SimpleBox, op, 0.85f), Color.white, c);
                    }
                    else
                    {
                        line = Color.Lerp(SimpleBox, SimpleBoxOn, c);
                    }
                    r.box[i].color = line;
                }
            }
            Step(r, rowCol, dt);
            r.rt.anchoredPosition = new Vector2(r.basePos.x + slideX, r.basePos.y);
            r.glow.rectTransform.anchoredPosition = r.rt.anchoredPosition;
            r.glow.color = new Color(Accent.r, Accent.g, Accent.b, r.pressT * 0.35f);
            if (r.item.value != null)
            {
                r.value.text = r.item.value();
            }
        }
        if (prev != null)
        {
            Step(prev, SimpleOff, dt);
        }
        if (next != null)
        {
            Step(next, SimpleOff, dt);
        }
        if (swapKey != null)
        {
            Step(swapKey, SimpleOff, dt);
        }
        float left = toastUntil - Time.unscaledTime;
        if (left > 0f)
        {
            footText.text = toast;
            footText.color = new Color(AccentHot.r, AccentHot.g, AccentHot.b, Mathf.Clamp01(left / 0.4f));
            return;
        }
        if (stand != null)
        {
            footText.text = "POKE A ROW - TRY IT HERE";
            footText.color = TextDim;
            return;
        }
        string foot = "";
        switch (kind)
        {
            case Kind.Owner:
            {
                float sdt = Mathf.Max(0.001f, Time.smoothDeltaTime);
                foot = "HOLD Y - POKE A ROW - " + Mathf.RoundToInt(1f / sdt).ToString() + " FPS";
                break;
            }
            case Kind.Punch:
                if (MonsterPlayer.FistsOffInSpawn)
                {
                    foot = "NO PUNCHING IN SPAWN - GO PAST THE GLASS";
                }
                else if (MonsterPlayer.FistsOffInShop)
                {
                    foot = "NO PUNCHING IN THE SHOP - STEP OUT OF IT";
                }
                else
                {
                    foot = "MAKE A FIST WITH THE GRIP AND SWING";
                }
                break;
            case Kind.Moderator:
                foot = ModFoot();
                break;
            case Kind.Teleport:
                foot = "POKE A PLACE TO GO THERE";
                break;
            default:
                foot = opLook ? "RIGHT TRIGGER TO FLY - GRIP FOR A PLATFORM" : "HOLD Y - POKE A SIZE";
                break;
        }
        footText.text = foot;
        footText.color = TextDim;
    }

    private static void Step(Hit h, Color baseCol, float dt)
    {
        h.pressT = Mathf.MoveTowards(h.pressT, 0f, dt / 0.2f);
        h.hoverT = Mathf.MoveTowards(h.hoverT, h.hovered ? 1f : 0f, dt / 0.08f);
        float hv = Mathf.Clamp01(h.hoverT);
        float pr = Mathf.Clamp01(h.pressT * 0.55f);
        Color hot = new Color(baseCol.r * 1.7f + 0.05f, baseCol.g * 1.7f + 0.05f, baseCol.b * 1.7f + 0.05f, baseCol.a * 1.7f + 0f);
        Color c = Color.Lerp(baseCol, hot, hv);
        h.bg.color = Color.Lerp(c, Color.white, pr);
        float s = h.hoverT * 0.035f + 1f + h.pressT * 0.07f;
        h.rt.localScale = new Vector3(s, s, 1f);
    }

    private Vector3 Fingertip()
    {
        if (apeTip != null && apeTip.gameObject.activeInHierarchy && !gt.rightHandDisabled)
        {
            return apeTip.position;
        }
        Transform hand = gt.rightHandTransform;
        Vector3 pos = RightHand();
        Quaternion aim = hand.rotation * AimFromGrip;
        Vector3 dir = aim * Vector3.forward;
        return pos + dir * fingerLength * RigScale;
    }

    // What a fingertip can press: prev, next, the swap key, then every row that has an item (<Pressable>d__281).
    private IEnumerable<Hit> Pressable()
    {
        if (prev != null) yield return prev;
        if (next != null) yield return next;
        if (swapKey != null) yield return swapKey;
        foreach (Row r in rows)
        {
            if (r.item != null) yield return r;
        }
    }
}
