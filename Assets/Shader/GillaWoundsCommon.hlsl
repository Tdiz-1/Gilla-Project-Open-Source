// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

#ifndef GILLA_WOUNDS_COMMON_INCLUDED
#define GILLA_WOUNDS_COMMON_INCLUDED

// The realtime wounds GillaWounds / MonsterWounds put on a body, shared by Gilla/ApeWounded and
// Gilla/MonsterWounded (rebuilt from the shipped build's compiled programs).
//
// The including shader declares, before this file:
//   UnityPerMaterial with _FleshScale, _Wound0..5, _Axis0..5, _Side0..5, _Spot00.._Spot52
//   TEXTURE2D(_FleshMap) + sampler, TEXTURE2D(_WoundNoise) + sampler
//
// Everything is placed in the mesh's rest pose, which the wounded meshes carry in UV3 (position)
// and UV2 (normal), so the wounds stay put while the body bends. A mesh without a rest pose
// (UV3 all zero) gets no wounds at all.
//
// One wound slot k:
//   _Wound k  xyz = where it went in,            w = its radius (0 = slot unused)
//   _Axis k   xyz = the way in (unit),           w = how long it is along that way, in radii
//   _Side k   xyz = the side its outline is measured round from,
//             w   = its shape seed: >= 0 a round hole, < 0 a torn star (and the seed of its ragged edge)
//   _Spot k0..k2   xyz = blotches of bruising round it, w = their size (0 = none)
//
// The fragment gives back, per pixel:
//   hole   = how far out of the nearest hole, in that hole's radii (< 1 inside it, 10000 = nowhere near)
//   blotch = how much bruise / blood ring is here (0..1)

#define GILLA_NO_WOUND 10000.0

// Rest pose present? (UV3 is all zero on meshes that don't carry one)
bool GillaHasRestPose(float3 restPos)
{
    return dot(restPos, restPos) > 1e-7;
}

// ---------------------------------------------------------------------------------------------
// Vertex: a cheap squared ellipsoid distance to every wound, scaled so 1 is the outermost reach of
// anything a wound draws (3.2 radii). The fragment only does the full work below about 1.1.
// ---------------------------------------------------------------------------------------------
float GillaWoundReach(float3 p, float4 W, float4 A)
{
    float3 d = p - W.xyz;
    float along = dot(d, A.xyz);
    float across2 = dot(d, d) - along * along;
    float q = across2 * 0.5244 + along * along / (A.w * A.w);
    return W.w > 0.0 ? q / (W.w * W.w * 10.24) : GILLA_NO_WOUND;
}

float GillaWoundNearness(float3 restPos)
{
    float n = min(min(min(GillaWoundReach(restPos, _Wound0, _Axis0), GillaWoundReach(restPos, _Wound1, _Axis1)),
                      min(GillaWoundReach(restPos, _Wound2, _Axis2), GillaWoundReach(restPos, _Wound3, _Axis3))),
                  min(GillaWoundReach(restPos, _Wound4, _Axis4), GillaWoundReach(restPos, _Wound5, _Axis5)));
    return GillaHasRestPose(restPos) ? n : GILLA_NO_WOUND;
}

// ---------------------------------------------------------------------------------------------
// Fragment: one wound.
// ---------------------------------------------------------------------------------------------

// One bruise blotch round a wound; strength is the wound's own random 0.55..1.
half GillaWoundSpot(float3 p, float4 spot, half strength)
{
    float3 d = p - spot.xyz;
    float d2 = dot(d, d);
    float r = 1.2 * spot.w;
    half v = (1.0h - smoothstep(0.0, 1.0, saturate((sqrt(d2) - 0.2 * spot.w) / spot.w))) * strength;
    return d2 < r * r ? v : 0.0h;   // unused spots (w = 0) never pass
}

// outside: the pixel is on the skin seen from outside (not the body's inside, seen through a hole)
void GillaWound(float3 p, float4 W, float4 A, float4 S, float4 sp0, float4 sp1, float4 sp2, bool outside,
                inout float hole, inout half blotch)
{
    UNITY_BRANCH if (W.w <= 0.0)
        return;
    float3 d = p - W.xyz;
    float along = dot(d, A.xyz);
    float3 across = d - A.xyz * along;
    float across2 = dot(across, across);
    float along2 = (along / A.w) * (along / A.w);
    float q = across2 * 0.5244 + along2;
    float r2 = W.w * W.w;
    UNITY_BRANCH if (q >= r2 * 10.24)
        return;

    // A little way down the wound; how far below it (rest pose -z) sets how far the ring runs.
    float3 dd = d + A.xyz * (W.w * A.w * 0.12);
    float below = saturate(-dd.z / (W.w * 2.5));
    float reach = outside ? (2.3 + 0.9 * below) * (2.3 + 0.9 * below) : 1.0;

    UNITY_BRANCH if (q < r2 * reach)
    {
        // Outline round the way in: a wobbly circle, or a stretched star (torn) when S.w < 0.
        bool star = S.w < 0.0;
        float sx = dot(across, S.xyz);
        float sy = dot(across, cross(A.xyz, S.xyz)) * (star ? 3.0 : 1.0);
        float wobbleAmp = star ? 0.35 : 1.0;
        float ang = atan2(sy, sx);
        float wobble = sin(ang * 2.0 + S.w) * 0.16
                     + sin(ang * 3.0 + S.w * 2.1) * 0.1
                     + sin(ang * 5.0 + S.w * 3.7) * 0.05
                     + sin(ang * 7.0 + S.w * 5.3) * 0.035
                     + sin(ang * 11.0 + S.w * 7.9) * 0.022
                     + sin(ang * 17.0 + S.w * 11.1) * 0.014;
        float rr = wobbleAmp * wobble + 1.0;
        float invR2 = 1.0 / (rr * rr);
        float holeDist = sqrt((star ? sx * sx + sy * sy : across2) * invR2 + along2) / W.w;
        float ringDist = star ? sqrt(across2 * invR2 + along2) / W.w : holeDist;

        // Ring of bruise round it, wider below the wound.
        half ring = 1.0h - smoothstep(0.0, 1.0, saturate((ringDist - 1.0) / (1.3 + 0.9 * below)));
        blotch = max(blotch, max(ring, 0.0h));

        // A star's arms fade out slowly instead of ending in a sharp edge.
        float o = holeDist - 1.0;
        holeDist = (star && holeDist > 1.0) ? o * (o * 0.5 + 0.1) + 1.0 : holeDist;
        hole = min(hole, min(holeDist, GILLA_NO_WOUND));
    }

    UNITY_BRANCH if (outside)
    {
        half3 strength = frac(S.w * float3(2.31, 3.08, 3.85)) * 0.45 + 0.55;
        blotch = max(blotch, max(GillaWoundSpot(dd, sp0, strength.x),
                           max(GillaWoundSpot(dd, sp1, strength.y), GillaWoundSpot(dd, sp2, strength.z))));
    }
}

// All six wounds. nearness is GillaWoundNearness() from the vertex.
void GillaWounds(float3 p, bool hasRest, float nearness, bool outside, out float hole, out half blotch)
{
    hole = GILLA_NO_WOUND;
    blotch = 0.0h;
    UNITY_BRANCH if (nearness < 1.1 && hasRest)
    {
        GillaWound(p, _Wound0, _Axis0, _Side0, _Spot00, _Spot01, _Spot02, outside, hole, blotch);
        GillaWound(p, _Wound1, _Axis1, _Side1, _Spot10, _Spot11, _Spot12, outside, hole, blotch);
        GillaWound(p, _Wound2, _Axis2, _Side2, _Spot20, _Spot21, _Spot22, outside, hole, blotch);
        GillaWound(p, _Wound3, _Axis3, _Side3, _Spot30, _Spot31, _Spot32, outside, hole, blotch);
        GillaWound(p, _Wound4, _Axis4, _Side4, _Spot40, _Spot41, _Spot42, outside, hole, blotch);
        GillaWound(p, _Wound5, _Axis5, _Side5, _Spot50, _Spot51, _Spot52, outside, hole, blotch);
    }
}

// ---------------------------------------------------------------------------------------------
// Textures over the rest pose. They are read inside branches, so the rest position's screen
// derivatives are taken once up front (GillaRestDerivs) and passed in.
// ---------------------------------------------------------------------------------------------
struct GillaRestDerivs
{
    float3 dx;
    float3 dy;
};

GillaRestDerivs GillaGetRestDerivs(float3 restPos)
{
    GillaRestDerivs r;
    r.dx = ddx(restPos);
    r.dy = ddy(restPos);
    return r;
}

// The flesh photo: one skewed planar projection of the rest pose (no seams to hide).
float2 GillaFleshUV(float3 p)
{
    return float2(p.x + p.y * 0.7, p.z - p.y * 0.5) * _FleshScale;
}

half3 GillaFlesh(float3 p, GillaRestDerivs rd)
{
    return SAMPLE_TEXTURE2D_GRAD(_FleshMap, sampler_FleshMap, GillaFleshUV(p), GillaFleshUV(rd.dx), GillaFleshUV(rd.dy)).rgb;
}

// Triplanar weights from the rest normal: |n|^2 (soft) or |n|^4 (sharper), normalised.
half3 GillaTriWeights2(half3 n)
{
    half3 w = n * n;
    return w / max(w.x + w.y + w.z, 1e-5h);
}

half3 GillaTriWeights4(half3 n)
{
    half3 w = n * n;
    w *= w;
    return w / max(w.x + w.y + w.z, 1e-5h);
}

// The edge noise at one scale, triplanar over the rest pose (each plane offset so they don't line up).
half GillaWoundNoise(float3 p, GillaRestDerivs rd, half3 w, float scale)
{
    float3 s = p * scale, sx = rd.dx * scale, sy = rd.dy * scale;
    half x = SAMPLE_TEXTURE2D_GRAD(_WoundNoise, sampler_WoundNoise, s.yz, sx.yz, sy.yz).r;
    half y = SAMPLE_TEXTURE2D_GRAD(_WoundNoise, sampler_WoundNoise, s.xz + 0.37, sx.xz, sy.xz).r;
    half z = SAMPLE_TEXTURE2D_GRAD(_WoundNoise, sampler_WoundNoise, s.xy + 0.71, sx.xy, sy.xy).r;
    return x * w.x + y * w.y + z * w.z;
}

// ---------------------------------------------------------------------------------------------
// Colouring the skin round the wounds (outside faces only).
// ---------------------------------------------------------------------------------------------

// Bruise / blood colours, dark to light (linear): t 0, 0.35, 0.7, 1.
half3 GillaBruiseRamp(half t)
{
    const half3 k0 = half3(0.0232h, 0.0006h, 0.0012h);
    const half3 k1 = half3(0.0762h, 0.0015h, 0.0021h);
    const half3 k2 = half3(0.1878h, 0.0037h, 0.0040h);
    const half3 k3 = half3(0.3325h, 0.0091h, 0.0065h);
    // not clamped: the noise keeps t inside 0.15..0.85 anyway
    return t < 0.35h ? k0 + (k1 - k0) * (t / 0.35h)
         : t < 0.7h  ? k1 + (k2 - k1) * ((t - 0.35h) / 0.35h)
         :             k2 + (k3 - k2) * ((t - 0.7h) / 0.3h);
}

// Lays the bruise ring / blotches over the albedo. keep (smoothness, or what still shows the
// outline) is lowered where it covers.
void GillaWoundBruise(float3 p, half3 restNormal, GillaRestDerivs rd, half blotch, inout half3 albedo, inout half keep)
{
    UNITY_BRANCH if (blotch > 0.055h)
    {
        half3 w = GillaTriWeights4(restNormal);
        half coarse = GillaWoundNoise(p, rd, w, 5.1) - 0.5h;
        half fine = GillaWoundNoise(p, rd, w, 20.0) - 0.5h;
        half cover = smoothstep(0.3h, 0.75h, coarse * 0.49h + blotch) * 0.95h;
        half3 col = GillaBruiseRamp(fine * 0.7h + 0.5h);
        // the middle of a heavy blotch goes almost black
        half core = max((blotch - 0.7h) * 3.333333h, 0.0h);
        col = lerp(col, half3(0.0296h, 0.0009h, 0.0015h), core * core * (3.0h - 2.0h * core) * 0.45h);
        albedo = lerp(albedo, col, cover);
        keep *= 1.0h - cover;
    }
}

// Raw flesh on the hole's lip (about 1.015..1.04 radii).
half GillaWoundLip(float hole)
{
    return 1.0h - smoothstep(1.015, 1.015 + 0.025, hole);
}

// The skin darkens a little out to 1.6 radii.
half GillaWoundShade(float hole)
{
    half g = saturate((1.6 - hole) / 0.6);
    return 1.0h - 0.28h * g * g * g;
}

#endif // GILLA_WOUNDS_COMMON_INCLUDED
