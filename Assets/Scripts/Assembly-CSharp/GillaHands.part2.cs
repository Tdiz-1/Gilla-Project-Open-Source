// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP ISIL + ARM64), not the original source.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.InputSystem;
using GorillaLocomotion;

public partial class GillaHands : MonoBehaviour
{
    public GillaHands()
    {
        reach = 0.1f;
        throwBoost = 1.25f;
        holding = new GillaItem[3];
        heldAt = new Vector3[3];
        settling = new Vector3[3];
        heldTurn = new Quaternion[3];
        shapes = new HeldShape[2];
        knocking = new bool[2];
        was = new bool[2];
        testHeld = new bool[2];
        snowFingers = new bool[2];
        cocoaFingers = new bool[2];
        trailAt = new Vector3[3, 5];
        trailTurn = new Quaternion[3, 5];
        trailTime = new float[5];
        rig = new Collider[0];
        posers = new HandPoser[0];
    }

    private GillaItem Nearest(Vector3 at)
    {
        float best = reach;
        if (MonsterPlayer.IsMonster)
        {
            // a monster's reach grows with it
            best *= Mathf.Max(transform.lossyScale.x, 1f);
        }
        GillaItem found = null;
        foreach (GillaItem item in GillaItem.All)
        {
            if (item == null || item.Swallowed || item.Gone || item.InAStash || item.HeldByOther || !Allowed(item))
            {
                continue;
            }
            Collider[] colliders = item.Colliders;
            if (colliders == null)
            {
                continue;
            }
            float d = float.MaxValue;
            for (int i = 0; i < colliders.Length; i++)
            {
                Collider c = colliders[i];
                if (c == null)
                {
                    continue;
                }
                bool enabled = c.enabled;
                c.enabled = true;
                Vector3 p = c.ClosestPoint(at);
                float dist = (p - at).magnitude;
                if (dist <= d)
                {
                    d = dist;
                }
                c.enabled = enabled;
            }
            if (d <= best)
            {
                best = d;
                found = item;
            }
        }
        return found;
    }

    private static Vector3 NearestOn(GillaItem item, Vector3 at)
    {
        Vector3 result = item.transform.position;
        Collider[] colliders = item.Colliders;
        float best = float.MaxValue;
        for (int i = 0; i < colliders.Length; i++)
        {
            Collider c = colliders[i];
            if (c == null)
            {
                continue;
            }
            bool enabled = c.enabled;
            c.enabled = true;
            Vector3 p = c.ClosestPoint(at);
            c.enabled = enabled;
            float sq = (p - at).sqrMagnitude;
            if (sq < best)
            {
                result = p;
                best = sq;
            }
        }
        return result;
    }

    private void Take(int h, GillaItem item)
    {
        for (int i = 0; i < 3; i++)
        {
            if (holding[i] == item)
            {
                LetGo(i, false);
            }
        }
        Vector3 point = Point(h);
        Vector3 from = item.transform.position;
        Vector3 grabAt = point;
        if (h != 2)
        {
            grabAt = point + from - NearestOn(item, point);
        }
        holding[h] = item;
        item.Take(h);
        Quaternion turn = Turn(h);
        heldAt[h] = Quaternion.Inverse(turn) * (grabAt - point);
        heldTurn[h] = Quaternion.Inverse(turn) * item.transform.rotation;
        ToyHold hold = null;
        if (h <= 1)
        {
            // a thing with a hold of its own sits to it, and the fingers wrap it so
            hold = Grasp(item, h == 0, null, ref heldAt[h], ref heldTurn[h]);
            if (hold != null)
            {
                grabAt = point + turn * heldAt[h];
            }
        }
        settling[h] = from - grabAt;
        if (h <= 1)
        {
            HeldShape shape = null;
            GillaBasketball ball;
            if (!item.TryGetComponent<GillaBasketball>(out ball))
            {
                // a basketball has no shape in the hand (it's dribbled, not swung)
                shape = ShapeOf(item, Quaternion.Inverse(turn), heldAt[h], from);
            }
            shapes[h] = shape;
            if (shape != null)
            {
                GillaMinePick minePick;
                GillaPickaxe pickaxe;
                shape.goesIn = item.TryGetComponent<GillaMinePick>(out minePick) || item.TryGetComponent<GillaPickaxe>(out pickaxe);
            }
            knocking[h] = true;
        }
        Fingers(h, 1f, hold);
        Sfx.Play(pickUps, item.transform.position, 0.55f, 0.94f, 1.08f);
        if (h <= 1)
        {
            UnityEngine.XR.InputDevice device = InputDevices.GetDeviceAtXRNode(h != 0 ? XRNode.RightHand : XRNode.LeftHand);
            device.SendHapticImpulse(0, 0.45f, 0.05f);
        }
    }

    private void LetGo(int h, bool thrown)
    {
        GillaItem item = holding[h];
        holding[h] = null;
        if (h <= 1)
        {
            shapes[h] = null;
            if (gt != null)
            {
                if (h == 0)
                {
                    gt.leftHeld = null;
                }
                else
                {
                    gt.rightHeld = null;
                }
            }
        }
        Fingers(h, 0f, null);
        if (item == null)
        {
            return;
        }
        Vector3 velocity = Vector3.zero;
        Vector3 spin = Vector3.zero;
        if (thrown)
        {
            Throw(h, out velocity, out spin);
        }
        GillaSandboxProp prop;
        bool isProp = item.TryGetComponent<GillaSandboxProp>(out prop);
        Vector3 middle = isProp ? prop.Middle : item.transform.position;
        if (h <= 1 && gt != null)
        {
            // never let go of it through a wall: it's put back on the hand's side
            RaycastHit hit;
            if (Physics.Linecast(Point(h), middle, out hit, gt.locomotionEnabledLayers, QueryTriggerInteraction.Ignore))
            {
                Transform t = item.transform;
                float off = isProp ? prop.Reach : 0.05f;
                t.position = t.position + (hit.point + hit.normal * off - middle);
            }
        }
        if (!GillaStash.LetGoOver(item, Point(h), velocity))
        {
            if (LettingGo != null && LettingGo(item, Point(h), velocity))
            {
                return;   // something of yours took it as you let go (a backpack over your shoulder)
            }
        }
        Sfx.Play(putDowns, item.transform.position, 0.5f, 0.94f, 1.08f);
        if (spin.sqrMagnitude > 625f)
        {
            spin = spin / spin.magnitude * 25f;
        }
        item.Release(velocity, spin);
    }

    private void Throw(int h, out Vector3 velocity, out Vector3 spin)
    {
        spin = Vector3.zero;
        velocity = Vector3.zero;
        if (frames < 6)
        {
            return;
        }
        int next = (head + 1) % 5;
        float dt = Mathf.Max(trailTime[head] - trailTime[next], 0.001f);
        velocity = (trailAt[h, head] - trailAt[h, next]) / dt * throwBoost;
        Quaternion delta = trailTurn[h, head] * Quaternion.Inverse(trailTurn[h, next]);
        Vector3 axis;
        float angle;
        delta.ToAngleAxis(out angle, out axis);
        if (angle > 180f)
        {
            angle -= 360f;
        }
        if (!float.IsNaN(axis.x))
        {
            spin = axis * (angle * Mathf.Deg2Rad / dt);
        }
        if (h != 2)
        {
            return;
        }
        Vector3 boost;
        if (Camera.main != null)
        {
            boost = Camera.main.transform.forward * 5f + Vector3.up * 1.2f;
        }
        else
        {
            boost = Vector3.zero;
        }
        velocity += boost;
    }

    // Closes a hand's fingers (k: 0 open, 1 closed), round a hold's shape when there's one (a gun's grip). A
    // closing hand with no hold keeps the shape it had.
    private void Fingers(int h, float k, ToyHold hold = null)
    {
        if (h == 2)
        {
            return;
        }
        XRNode node = h != 0 ? XRNode.RightHand : XRNode.LeftHand;
        bool keepShape = hold == null && k > 0f;
        for (int i = 0; i < posers.Length; i++)
        {
            HandPoser poser = posers[i];
            if (poser != null && poser.node == node)
            {
                poser.gripOverride = k;
                if (!keepShape)
                {
                    poser.heldHold = hold;
                }
            }
        }
        if (MonsterPlayer.Local != null)
        {
            MonsterPlayer.Local.CloseFingers(h == 1, k);
        }
    }

    private void MouseHands(bool free)
    {
        if (!XRSettings.isDeviceActive && UnityEngine.InputSystem.Mouse.current != null && Camera.main != null && !GillaFreecam.On)
        {
            UnityEngine.InputSystem.Mouse mouse = UnityEngine.InputSystem.Mouse.current;
            bool ok = free ? Allowed(holding[2]) : false;
            if (ok && holding[2] == null && mouse.leftButton.wasPressedThisFrame)
            {
                Camera cam = Camera.main;
                Vector2 pos = mouse.position.ReadValue();
                Ray ray = cam.ScreenPointToRay(new Vector3(pos.x, pos.y, 0f));
                GillaItem best = null;
                float dist = 4f;
                foreach (GillaItem item in GillaItem.All)
                {
                    if (item == null || item.Gone || item.Swallowed || item.InAStash || item.Hand >= 0 || item.HeldByOther || !Allowed(item))
                    {
                        continue;
                    }
                    Collider[] colliders = item.Colliders;
                    for (int i = 0; i < colliders.Length; i++)
                    {
                        Collider c = colliders[i];
                        if (c != null && c.enabled)
                        {
                            RaycastHit hit;
                            if (c.Raycast(ray, out hit, dist))
                            {
                                best = item;
                                dist = hit.distance;
                            }
                        }
                    }
                }
                if (best != null)
                {
                    Take(2, best);
                }
                return;
            }
            if (holding[2] == null)
            {
                return;
            }
            if (mouse.leftButton.isPressed && ok)
            {
                return;
            }
            LetGo(2, ok);
            return;
        }
        if (holding[2] != null)
        {
            LetGo(2, false);
        }
    }

    // A hand's grip is closed: past 0.7 to take, still past 0.4 to keep holding.
    private static bool Grip(XRNode node, bool holding)
    {
        // RECOVERY: kept for project callers (not in build) — GillaMonsterKillTest drives the grips through
        // MonsterPlayer.TestGrips (the build reads GillaSticks.Grip only).
        if (MonsterPlayer.TestGrips >= 0)
        {
            return (MonsterPlayer.TestGrips & (node == XRNode.LeftHand ? 1 : 2)) != 0;
        }
        return GillaSticks.Grip(node) > (holding ? GripLetGo : GripTake);
    }
}
