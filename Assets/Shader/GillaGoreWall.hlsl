// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Shared by Gilla/GoreCrater (a wound's flesh walls) and Gilla/GoreInside (bones and the meat
// of a body seen through a hole): the photo projection, the blood pattern, the photo bump and
// the "down a hole" lighting. Rebuilt from the shipped build's compiled code.
//
// The including shader declares, before including this:
//   UnityPerMaterial with _DownThere, _Bounce, _Open, _CarveMin, _CarveSize
//   TEXTURE2D(_WoundNoise) + sampler_WoundNoise, TEXTURE3D(_CarveField) + sampler_CarveField
//
// The hole a wall belongs to comes in on the mesh (GillaWounds builds it):
//   mouth  xyz = the middle of the hole's mouth (world), w = its radius (world)
//   wayIn      = the way into the hole (world, unit)
//   depth      = 0 at the mouth, 1 at the bottom
// No shadows, no lightmaps: the build compiles none for these (probes only, full L2 per pixel).

#ifndef GILLA_GORE_WALL_INCLUDED
#define GILLA_GORE_WALL_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

// Light probe, L0..L2, unclamped (the build doesn't clamp it as SampleSH does).
half3 GoreProbe(half3 n)
{
    return SHEvalLinearL0L1(n, unity_SHAr, unity_SHAg, unity_SHAb)
         + SHEvalLinearL2(n, unity_SHBr, unity_SHBg, unity_SHBb, unity_SHC);
}

// Weights of the three axis projections: |n|^4, normalised.
float3 GoreProjWeights(float3 normalOS)
{
    float3 w = normalOS * rsqrt(dot(normalOS, normalOS));
    w *= w;
    w *= w;
    return w / (w.x + w.y + w.z);
}

// The wound noise projected along the object axes at a frequency (repeats per unit), each plane
// shifted so the three don't line up. bias is added to the global mip bias.
half GoreNoise(float3 positionOS, float3 w, float freq, float bias)
{
    float3 p = positionOS * freq;
    return SAMPLE_TEXTURE2D_BIAS(_WoundNoise, sampler_WoundNoise, p.yz, bias).r * w.x
         + SAMPLE_TEXTURE2D_BIAS(_WoundNoise, sampler_WoundNoise, p.xz + 0.37, bias).r * w.y
         + SAMPLE_TEXTURE2D_BIAS(_WoundNoise, sampler_WoundNoise, p.xy + 0.71, bias).r * w.z;
}

// Patches out of the noise: 0..1 over a soft edge 'soft' wide.
half GorePatches(half noise, half soft)
{
    return smoothstep(0.0h, soft, (noise - 0.5h) * 0.7h + 0.12h);
}

// How much blood there is, from how much is wanted ('cover') broken up by a coarse noise.
half GoreBloodAmount(half coarseNoise, half cover)
{
    return smoothstep(0.3h, 0.75h, (coarseNoise - 0.5h) * 0.49h + cover);
}

// The blood's colour (linear): a ramp from dark to bright red picked by a fine noise, going to
// dark clot where the blood lies thickest.
half3 GoreBloodColour(half fineNoise, half cover)
{
    const half3 c0 = half3(0.0232h, 0.0006h, 0.0012h);
    const half3 c1 = half3(0.0762h, 0.0015h, 0.0021h);
    const half3 c2 = half3(0.1878h, 0.0037h, 0.0040h);
    const half3 c3 = half3(0.3325h, 0.0091h, 0.0065h);
    half t = (fineNoise - 0.5h) * 0.7h + 0.5h;
    half3 col = t < 0.35h ? lerp(c0, c1, t / 0.35h)
              : t < 0.7h  ? lerp(c1, c2, (t - 0.35h) / 0.35h)
              :             lerp(c2, c3, (t - 0.7h) / 0.3h);
    half clot = smoothstep(0.7h, 1.0h, cover) * 0.45h;
    return lerp(col, half3(0.0296h, 0.0009h, 0.0015h), clot);
}

// Bump from a height (the photo's brightness times its strength) by screen-space derivatives
// (surface gradient), faded out edge-on where the derivatives alias.
float3 GoreBumpNormal(float3 positionWS, float3 n, float height, half3 V)
{
    float3 dpx = ddx(positionWS);
    float3 dpy = ddy(positionWS);
    float3 r1 = cross(dpy, n);
    float3 r2 = cross(n, dpx);
    float det = dot(dpx, r1);
    float3 grad = sign(det) * (ddx(height) * r1 + ddy(height) * r2);
    float3 bumped = normalize(abs(det) * n - grad);
    float fade = saturate(dot(n, float3(V)) * 2.5);
    return normalize(lerp(n, bumped, fade));
}

// How much of the light coming from direction L gets down the hole to this point: follow L back
// from the point to the plane of the mouth, and see whether it comes through inside the mouth.
// Out in the open (_Open) everything gets through.
half GoreThroughMouth(float3 positionWS, float3 L, float3 wayIn, float4 mouth, float mouthDepth)
{
    float facing = dot(L, wayIn);
    float3 hit = positionWS + L * (mouthDepth / facing);
    float r = length(hit - mouth.xyz) / mouth.w;
    half through = facing >= 0.001 ? 1.0h - smoothstep(0.7h, 1.7h, half(r)) : 0.0h;
    return lerp(through, 1.0h, _Open);
}

// The drill carve's field (GillaWounds.Carve): distance from where the drill's been, in drill radii.
float GoreCarveRaw(float3 uvw)
{
    return SAMPLE_TEXTURE3D_LOD(_CarveField, sampler_CarveField, uvw, 0).r;
}

float GoreCarveDistance(float raw)
{
    // stored as a signed byte in 1/16ths of a cube
    return (raw * 255.0 - 128.0) * (_CarveMin.w * 0.0625) / _CarveSize.w;
}

// Inside the carve box: uvw in the box, true when strictly inside.
bool GoreInCarveBox(float3 p, out float3 uvw)
{
    uvw = (p - _CarveMin.xyz) * _CarveSize.xyz;
    return all(uvw > 0.0) && all(uvw < 1.0);
}

struct GoreWall
{
    float3 positionWS;
    float3 normalWS;     // bumped
    float3 geoNormalWS;  // unbumped (faces the viewer)
    half3  viewDirWS;
    half3  albedo;
    half   spec;         // wet highlight strength
    float3 wayIn;
    float4 mouth;
    half   depth;
};

// Lighting down a hole: probes seen through the mouth, a flesh-tinted bounce off the walls
// round it, direct light only where it comes in through the mouth, and a wet highlight.
half3 GoreWallLighting(GoreWall s)
{
    float3 P = s.positionWS;
    float3 N = s.normalWS;
    half3 V = s.viewDirWS;
    half notOpen = 1.0h - _Open;
    float mouthDepth = dot(s.mouth.xyz - P, s.wayIn);

    // ambient: the probe seen along the normal bent toward the way out, as much as comes in
    float3 Na = normalize(N + s.wayIn * notOpen);
    half ambient = GoreThroughMouth(P, Na, s.wayIn, s.mouth, mouthDepth)
                 * lerp(1.0h, _DownThere, smoothstep(0.05h, 0.8h, s.depth));
    // bounce: light off the walls opposite, coloured by them (albedo squared), less deep down
    half bounce = _Bounce * 0.5h * (1.0h - s.depth * 0.6h) * notOpen;
    half3 albedo2 = s.albedo * s.albedo;

    half3 col = s.albedo * GoreProbe(half3(Na)) * ambient
              + albedo2 * GoreProbe(half3(s.wayIn)) * bounce;

    // main light (no shadows compiled): diffuse through the mouth, plus its bounce; no highlight
    Light mainLight = GetMainLight();
    half3 mainColor = mainLight.color * mainLight.distanceAttenuation;
    float3 Lm = mainLight.direction;
    col += s.albedo * mainColor * saturate(dot(N, Lm)) * GoreThroughMouth(P, Lm, s.wayIn, s.mouth, mouthDepth);
    col += albedo2 * mainColor * saturate(dot(Lm, s.wayIn)) * bounce;

#if defined(_ADDITIONAL_LIGHTS) || defined(_ADDITIONAL_LIGHTS_VERTEX)
    // per pixel, unshadowed
    uint lightCount = GetAdditionalLightsCount();
    for (uint li = 0u; li < lightCount; li++)
    {
        Light light = GetAdditionalLight(li, P);
        float3 L = light.direction;
        half atten = light.distanceAttenuation;
        half lit = atten * GoreThroughMouth(P, L, s.wayIn, s.mouth, mouthDepth);
        col += s.albedo * light.color * lit * saturate(dot(N, L));
        col += albedo2 * light.color * atten * saturate(dot(L, s.wayIn)) * bounce;
        float3 H = normalize(L + float3(V));
        col += light.color * lit * s.spec * pow(saturate(dot(N, H)), 48.0);
    }
#endif

    // wet reflection of the probe, as much as comes through the mouth, with a little Fresnel
    float3 R = reflect(-float3(V), N);
    half f = 1.0h - saturate(dot(s.geoNormalWS, float3(V)));
    col += GoreProbe(half3(R)) * ambient * s.spec * (f * f * f * 0.3h + 0.05h);
    return col;
}

#endif
