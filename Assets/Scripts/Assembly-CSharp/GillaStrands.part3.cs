// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled IL2CPP build (ISIL), not the original source.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public partial class GillaStrands : MonoBehaviour
{
    private void LateUpdate()
    {
        Step(Time.deltaTime);
    }

    private void Fetch()
    {
        for (int i = 0; i < anchorNow.Length; i++)
        {
            if (anchors[i] != null)
            {
                anchorNow[i] = anchors[i].localToWorldMatrix;
            }
        }
    }

    private Vector3 Where(in End e)
    {
        Vector3 p = anchorNow[e.b0].MultiplyPoint3x4(e.p0);
        if (e.b1 < 0)
        {
            if (e.b2 < 0)
            {
                return p;
            }
            p = p * e.w0;
        }
        else
        {
            p = p * e.w0 + anchorNow[e.b1].MultiplyPoint3x4(e.p1) * e.w1;
        }
        if (e.b2 >= 0)
        {
            p = p + anchorNow[e.b2].MultiplyPoint3x4(e.p2) * e.w2;
        }
        return p;
    }

    public void Step(float dt)
    {
        dt = Mathf.Clamp(dt, 0.0001f, 0.033333335f);
        age += dt;
        bool holding;
        float heldNow;
        if (pulled == null || pulled.isKinematic)
        {
            holding = true;
            held += dt;
            heldNow = held;
        }
        else
        {
            heldNow = held;
            holding = false;
        }
        float over = heldNow <= 14f ? 0f : 1f;
        Fetch();
        Vector3 sumA = Vector3.zero;
        Vector3 sumB = Vector3.zero;
        left = 0;
        bool alive = dropsOut > 0;
        float fade = dt / 0.6f;
        float t = (age - heldNow) + heldNow * over;
        for (int i = 0; i < strands.Length; i++)
        {
            Strand s = strands[i];
            if (s.gone < 1f)
            {
                Vector3 pa = a != null ? Where(in s.onA) : s.at[0];
                Vector3 pb = b != null ? Where(in s.onB) : s.at[8];
                float dist = Vector3.Distance(pa, pb);
                if (!s.snapped)
                {
                    sumA += pa;
                    sumB += pb;
                    left++;
                    if (!(dist <= s.goesAt && t <= s.goesAfter && a != null && b != null))
                    {
                        Snap(s, dt);
                    }
                }
                Hang(s, pa, pb, dist, dt);
                if (s.snapped)
                {
                    s.hangsFor -= dt;
                    if (s.hangsFor <= 0f)
                    {
                        s.gone = Mathf.Min(s.gone + fade, 1f);
                    }
                }
                alive = true;
            }
        }
        if (left < 1)
        {
            holding = true;
        }
        if (!holding && a != null && b != null)
        {
            float n = left;
            HoldBack((sumA - sumB) / n, n / strands.Length, dt);
        }
        Falling(dt);
        if (!alive)
        {
            if (Application.isPlaying)
            {
                Destroy(gameObject);
            }
            return;
        }
        Draw();
    }

    private void HoldBack(Vector3 toA, float share, float dt)
    {
        float m = toA.magnitude;
        if (m < size * 0.05f)
        {
            return;
        }
        float f = Mathf.Min(m / size * 34f, 26f);
        pulled.AddForce(toA / m * f * share, ForceMode.Acceleration);
        // Damp the pulled piece a little more the more strands still hold it.
        pulled.linearVelocity = pulled.linearVelocity * (1f - Mathf.Min(share * 1.6f * dt, 1f));
    }
}
