// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

#ifndef GILLA_CORE_INCLUDED
#define GILLA_CORE_INCLUDED

// Shared lighting + utility passes for every Gilla/* shader (URP 17 / Unity 6.3).
//
// How a shader uses this file:
//   1. In its HLSLINCLUDE block, include URP Core.hlsl, declare the UnityPerMaterial CBUFFER
//      and textures (one shared layout keeps every pass SRP Batcher compatible), then
//      #include "GillaCore.hlsl".
//   2. Lit forward passes add GILLA_LIT_FORWARD_KEYWORDS-style pragmas (see GillaLitPragmas
//      comment below), carry GILLA_GI_VARYINGS(n) in Varyings, call GILLA_TRANSFER_GI in the
//      vertex shader and GillaSurfaceGI(...) in the fragment shader.
//   3. Utility passes (ShadowCaster / DepthOnly / DepthNormals / Meta) use the Gilla*Vert /
//      Gilla*Frag functions here. A shader that moves vertices defines GILLA_DISPLACE before
//      including this file and provides:
//          float3 GillaDisplace(float3 positionOS, float3 normalOS, float2 uv)
//      A shader that cuts holes defines GILLA_CLIP and provides:
//          void GillaClip(float2 uv, float3 positionOS)   // calls clip()
//   4. The Meta pass (lightmap baking) defines GILLA_META_ST (the texture _ST used for the uv),
//      includes "GillaMeta.hlsl" and writes a tiny fragment that calls
//      GillaMetaOutput(i, albedo, emission).
//
// Pragmas a lit forward pass should declare (copy into the pass):
//   #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
//   #pragma multi_compile _ _ADDITIONAL_LIGHTS
//   #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
//   #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
//   #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
//   #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
//   #pragma multi_compile _ LIGHTMAP_ON
//   #pragma multi_compile _ DIRLIGHTMAP_COMBINED
//   #pragma multi_compile _ LIGHTMAP_SHADOW_MIXING
//   #pragma multi_compile _ SHADOWS_SHADOWMASK
//   #pragma multi_compile_fog
//   #pragma multi_compile_instancing
// URP strips every combination your pipeline assets / scenes never use at build time.

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

// ---------------------------------------------------------------------------------------------
// Baked GI: lightmaps for static objects, light probes (SH) for everything else.
// ---------------------------------------------------------------------------------------------
#if defined(LIGHTMAP_ON)
    #define GILLA_GI_VARYINGS(idx) float2 lightmapUV : TEXCOORD##idx;
    #define GILLA_TRANSFER_GI(lightmapUVIn, normalWSIn, o) o.lightmapUV = (lightmapUVIn) * unity_LightmapST.xy + unity_LightmapST.zw;
    #define GILLA_GI_UV(i) i.lightmapUV
#else
    // Probe lighting is low frequency, so it is evaluated once per vertex instead of per pixel.
    #define GILLA_GI_VARYINGS(idx) half3 vertexSH : TEXCOORD##idx;
    #define GILLA_TRANSFER_GI(lightmapUVIn, normalWSIn, o) o.vertexSH = SampleSH(normalWSIn);
    #define GILLA_GI_UV(i) i.vertexSH
#endif

// Everything a lit Gilla fragment needs from the environment, gathered once.
struct GillaGI
{
    half3 bakedGI;      // indirect diffuse (lightmap or probes), multiply by albedo
    half4 shadowMask;   // baked shadowmask / probe occlusion for mixed lights
    half  ambientOcclusion; // screen space AO for indirect light (1 when SSAO is off)
    half  directOcclusion;  // screen space AO for direct light (1 when SSAO is off)
    Light mainLight;    // main directional light with realtime + baked shadows applied
};

float4 GillaShadowCoord(float3 positionWS, float4 positionCS)
{
#if defined(_MAIN_LIGHT_SHADOWS_SCREEN) && !defined(_SURFACE_TYPE_TRANSPARENT)
    return float4(GetNormalizedScreenSpaceUV(positionCS), 0, 1);
#else
    return TransformWorldToShadowCoord(positionWS);
#endif
}

#if defined(LIGHTMAP_ON)
GillaGI GillaSurfaceGI(float2 lightmapUV, float3 positionWS, half3 normalWS, float4 positionCS)
#else
GillaGI GillaSurfaceGI(half3 vertexSH, float3 positionWS, half3 normalWS, float4 positionCS)
#endif
{
    GillaGI gi = (GillaGI)0;
#if defined(LIGHTMAP_ON)
    gi.bakedGI = SampleLightmap(lightmapUV, normalWS);
    half4 mask = SAMPLE_SHADOWMASK(lightmapUV);
    gi.shadowMask = mask;
#else
    gi.bakedGI = vertexSH;
    gi.shadowMask = unity_ProbesOcclusion;
#endif

    gi.mainLight = GetMainLight(GillaShadowCoord(positionWS, positionCS), positionWS, gi.shadowMask);
    // Subtractive mixed lighting: take the main light's baked contribution back out of the lightmap.
    MixRealtimeAndBakedGI(gi.mainLight, normalWS, gi.bakedGI);

#if defined(_SCREEN_SPACE_OCCLUSION)
    AmbientOcclusionFactor ao = GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(positionCS));
    gi.ambientOcclusion = ao.indirectAmbientOcclusion;
    gi.directOcclusion = ao.directAmbientOcclusion;
#else
    gi.ambientOcclusion = 1;
    gi.directOcclusion = 1;
#endif
    return gi;
}

// Lambert + Blinn-Phong used by the stylised Gilla surfaces. gloss is 0..1.
half3 GillaShadeLight(Light l, half3 n, half3 v, half3 albedo, half gloss)
{
    half3 radiance = l.color * (l.distanceAttenuation * l.shadowAttenuation);
    half ndl = saturate(dot(n, l.direction));
    half3 h = SafeNormalize(float3(l.direction) + float3(v));
    half spec = gloss > 0.001h ? pow(saturate(dot(n, h)), exp2(gloss * 10.0h + 1.0h)) * gloss : 0.0h;
    return radiance * (albedo * ndl + spec * ndl);
}

// ---------------------------------------------------------------------------------------------
// Additional (point / spot) lights. Works with Forward and Forward+ (cluster light loop).
// Usage:
//     GILLA_ADDITIONAL_LIGHTS_BEGIN(positionWS, positionCS, gi.shadowMask)
//         col += GillaShadeLight(light, n, v, albedo, gloss);
//     GILLA_ADDITIONAL_LIGHTS_END
// Inside the block `light` is the current Light and `lightIndex` its index.
// ---------------------------------------------------------------------------------------------
#if defined(_ADDITIONAL_LIGHTS) && USE_CLUSTER_LIGHT_LOOP
    #define GILLA_ADDITIONAL_LIGHTS_BEGIN(posWS, posCS, mask) { \
        float3 gillaLightPos = (posWS); half4 gillaLightMask = (mask); \
        ClusterIterator gillaClusterIt = ClusterInit(GetNormalizedScreenSpaceUV(posCS), gillaLightPos, 0); \
        uint gillaDirIndex = 0u; \
        uint gillaDirCount = min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, (uint)MAX_VISIBLE_LIGHTS); \
        uint lightIndex = 0u; \
        [loop] while (true) { \
            if (gillaDirIndex < gillaDirCount) { lightIndex = gillaDirIndex; gillaDirIndex++; } \
            else if (ClusterNext(gillaClusterIt, lightIndex)) { lightIndex += URP_FP_DIRECTIONAL_LIGHTS_COUNT; } \
            else break; \
            CLUSTER_LIGHT_LOOP_SUBTRACTIVE_LIGHT_CHECK \
            Light light = GetAdditionalLight(lightIndex, gillaLightPos, gillaLightMask);
    #define GILLA_ADDITIONAL_LIGHTS_END } }
#elif defined(_ADDITIONAL_LIGHTS)
    #define GILLA_ADDITIONAL_LIGHTS_BEGIN(posWS, posCS, mask) { \
        float3 gillaLightPos = (posWS); half4 gillaLightMask = (mask); \
        uint gillaLightCount = GetAdditionalLightsCount(); \
        [loop] for (uint lightIndex = 0u; lightIndex < gillaLightCount; ++lightIndex) { \
            Light light = GetAdditionalLight(lightIndex, gillaLightPos, gillaLightMask);
    #define GILLA_ADDITIONAL_LIGHTS_END } }
#else
    // No additional lights in this variant: the body still compiles but is removed.
    #define GILLA_ADDITIONAL_LIGHTS_BEGIN(posWS, posCS, mask) if (false) { uint lightIndex = 0u; Light light = (Light)0;
    #define GILLA_ADDITIONAL_LIGHTS_END }
#endif

// ---------------------------------------------------------------------------------------------
// Utility passes
// ---------------------------------------------------------------------------------------------
float3 _LightDirection;
float3 _LightPosition;

struct GillaUtilAttributes
{
    float4 positionOS : POSITION;
    float3 normalOS   : NORMAL;
    float2 uv         : TEXCOORD0;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct GillaUtilVaryings
{
    float4 positionCS : SV_POSITION;
#if defined(GILLA_CLIP)
    float2 uv         : TEXCOORD0;
    float3 positionOS : TEXCOORD1;
#endif
    UNITY_VERTEX_INPUT_INSTANCE_ID
    UNITY_VERTEX_OUTPUT_STEREO
};

struct GillaDepthNormalsVaryings
{
    float4 positionCS : SV_POSITION;
    half3  normalWS   : TEXCOORD0;
#if defined(GILLA_CLIP)
    float2 uv         : TEXCOORD1;
    float3 positionOS : TEXCOORD2;
#endif
    UNITY_VERTEX_INPUT_INSTANCE_ID
    UNITY_VERTEX_OUTPUT_STEREO
};

float3 GillaUtilPositionOS(GillaUtilAttributes i)
{
#if defined(GILLA_DISPLACE)
    return GillaDisplace(i.positionOS.xyz, i.normalOS, i.uv);
#else
    return i.positionOS.xyz;
#endif
}

GillaUtilVaryings GillaShadowVert(GillaUtilAttributes i)
{
    GillaUtilVaryings o = (GillaUtilVaryings)0;
    UNITY_SETUP_INSTANCE_ID(i);
    UNITY_TRANSFER_INSTANCE_ID(i, o);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    float3 positionOS = GillaUtilPositionOS(i);
    float3 positionWS = TransformObjectToWorld(positionOS);
    float3 normalWS = TransformObjectToWorldNormal(i.normalOS);
#if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
    float3 lightDirectionWS = normalize(_LightPosition - positionWS);
#else
    float3 lightDirectionWS = _LightDirection;
#endif
    o.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS)));
#if defined(GILLA_CLIP)
    o.uv = i.uv;
    o.positionOS = positionOS;
#endif
    return o;
}

half4 GillaShadowFrag(GillaUtilVaryings i) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(i);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
#if defined(GILLA_CLIP)
    GillaClip(i.uv, i.positionOS);
#endif
    return 0;
}

GillaUtilVaryings GillaDepthVert(GillaUtilAttributes i)
{
    GillaUtilVaryings o = (GillaUtilVaryings)0;
    UNITY_SETUP_INSTANCE_ID(i);
    UNITY_TRANSFER_INSTANCE_ID(i, o);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    float3 positionOS = GillaUtilPositionOS(i);
    o.positionCS = TransformObjectToHClip(positionOS);
#if defined(GILLA_CLIP)
    o.uv = i.uv;
    o.positionOS = positionOS;
#endif
    return o;
}

half GillaDepthFrag(GillaUtilVaryings i) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(i);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
#if defined(GILLA_CLIP)
    GillaClip(i.uv, i.positionOS);
#endif
    return i.positionCS.z;
}

GillaDepthNormalsVaryings GillaDepthNormalsVert(GillaUtilAttributes i)
{
    GillaDepthNormalsVaryings o = (GillaDepthNormalsVaryings)0;
    UNITY_SETUP_INSTANCE_ID(i);
    UNITY_TRANSFER_INSTANCE_ID(i, o);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    float3 positionOS = GillaUtilPositionOS(i);
    o.positionCS = TransformObjectToHClip(positionOS);
    o.normalWS = TransformObjectToWorldNormal(i.normalOS);
#if defined(GILLA_CLIP)
    o.uv = i.uv;
    o.positionOS = positionOS;
#endif
    return o;
}

half4 GillaDepthNormalsFrag(GillaDepthNormalsVaryings i) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(i);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
#if defined(GILLA_CLIP)
    GillaClip(i.uv, i.positionOS);
#endif
    float3 n = NormalizeNormalPerPixel(i.normalWS);
#if defined(_GBUFFER_NORMALS_OCT)
    float2 oct = PackNormalOctQuadEncode(n);
    return half4(PackFloat2To888(saturate(oct * 0.5 + 0.5)), 0.0);
#else
    return half4(n, 0.0);
#endif
}


// ---------------------------------------------------------------------------------------------
// Small helpers
// ---------------------------------------------------------------------------------------------

// Triplanar sample with forced repeat wrapping (positions are not 0..1 so clamped textures would smear).
SAMPLER(sampler_gilla_trilinear_repeat);
half3 GillaTriplanarWeights(half3 n, half sharpness)
{
    half3 w = pow(abs(n), sharpness);
    return w / max(w.x + w.y + w.z, 1e-4h);
}

half4 GillaTriplanar(TEXTURE2D_PARAM(tex, unusedSampler), float3 p, half3 n, half sharpness)
{
    half3 w = GillaTriplanarWeights(n, sharpness);
    return SAMPLE_TEXTURE2D(tex, sampler_gilla_trilinear_repeat, p.zy) * w.x
         + SAMPLE_TEXTURE2D(tex, sampler_gilla_trilinear_repeat, p.xz) * w.y
         + SAMPLE_TEXTURE2D(tex, sampler_gilla_trilinear_repeat, p.xy) * w.z;
}

// ---------------------------------------------------------------------------------------------
// GillaStains sheet (_StainMap): what has landed on a body. It is a mask, not a colour:
// GillaStains.Paint writes byte y*1024 + x*4 + channel of a 256x256 RGBA32 linear texture, so
//   R = blood (channel 0, stays)   G = egg yolk (channel 1)   B = egg white (channel 2)
// Fade() steps i = 1, 5, 9... lowering bytes i and i+1 (G and B): egg dries away, blood stays.
// A is never written. A blot ramps from 0 at its rim to 1 a third of the way in.
// One sample of the sheet (.rgb) feeds all of this.
// ---------------------------------------------------------------------------------------------
#define GILLA_STAIN_SMOOTHNESS 0.2h   // GillaStainOverlay.mat's _Smoothness, for shaders without one

struct GillaStain
{
    half3 premul;       // stain colour premultiplied by its coverage
    half  alpha;        // coverage, 0..1
    half  smoothness;   // how glossy the stain is
};

GillaStain GillaStainDecode(half3 mask, half smoothness)
{
    // Firm the ramp up into a crisp but anti-aliased edge (the sheet is only 256 px).
    half3 cover = smoothstep(half3(0.06h, 0.06h, 0.06h), half3(0.4h, 0.4h, 0.4h), mask);
    // Layers, bottom to top: egg white (thin, glassy), yolk, blood. Premultiplied "over".
    half aWhite = cover.b * 0.45h;
    half aYolk = cover.g;
    half aBlood = cover.r * 0.95h;
    GillaStain s;
    s.premul = half3(0.82h, 0.8h, 0.72h) * aWhite;
    s.alpha = aWhite;
    s.premul = half3(0.85h, 0.42h, 0.02h) * aYolk + s.premul * (1.0h - aYolk);
    s.alpha = aYolk + s.alpha * (1.0h - aYolk);
    // Thick blood darkens towards the middle of a blot.
    half3 bloodCol = lerp(half3(0.27h, 0.018h, 0.015h), half3(0.135h, 0.0075h, 0.0075h), saturate(mask.r * 1.5h - 0.5h));   // a little darker (Christmas update)
    s.premul = bloodCol * aBlood + s.premul * (1.0h - aBlood);
    s.alpha = aBlood + s.alpha * (1.0h - aBlood);
    // Fresh egg is wetter than blood that has soaked in.
    s.smoothness = saturate(smoothness + 0.35h * max(cover.g, cover.b));
    return s;
}

// The wound photo (Gilla_WoundFlesh: pale raw muscle, about sRGB 212,134,133 on average) as dark red meat, the way
// the shipped wounds look (its shaders' code didn't survive the rip; drawn raw the photo came out salmon pink). Its
// brightness is kept as the mottling, its colour goes to blood red (sRGB about 107,23,23 on average, before light);
// only its very brightest streaks stay a little paler (fat). Linear colours, as the shaders work in.
half3 GillaRawMeat(half3 photo)
{
    half lc = dot(photo, half3(0.299h, 0.587h, 0.114h));
    half3 meat = half3(0.20h, 0.012h, 0.012h) * (0.3h + 1.2h * lc);
    half3 fat = photo * half3(0.45h, 0.12h, 0.10h);
    return lerp(meat, fat, smoothstep(0.7h, 0.9h, lc));
}

// Lit surfaces: lay the stain over the albedo and smoothness before lighting them.
void GillaStainOver(half3 mask, inout half3 albedo, inout half smoothness)
{
    GillaStain s = GillaStainDecode(mask, GILLA_STAIN_SMOOTHNESS);
    albedo = s.premul + albedo * (1.0h - s.alpha);
    smoothness = lerp(smoothness, s.smoothness, s.alpha);
}

// The wet highlight on a stain, for shaders that light it their own way (no highlight of their own).
half3 GillaStainSheen(Light l, half3 n, half3 v, GillaStain s)
{
    return GillaShadeLight(l, n, v, half3(0.0h, 0.0h, 0.0h), s.smoothness) * s.alpha;
}

#endif // GILLA_CORE_INCLUDED
