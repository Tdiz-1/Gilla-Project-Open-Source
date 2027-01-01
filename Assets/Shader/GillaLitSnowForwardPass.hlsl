// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Christmas update: URP's LitForwardPass.hlsl (from the project's URP package) with GillaSnowSurface added.
// Newer build: the snow reads GillaSnowTexGlobal's _GillaSnowTex* globals and has four ways of laying it
// (world projected, on the UVs, triplanar for round things, or the material's own _SnowMask).
#ifndef GILLA_LIT_SNOW_FORWARD_PASS_INCLUDED
#define GILLA_LIT_SNOW_FORWARD_PASS_INCLUDED

// The snow needs where the surface is in the world, always.
#ifndef REQUIRES_WORLD_SPACE_POS_INTERPOLATOR
#define REQUIRES_WORLD_SPACE_POS_INTERPOLATOR
#endif

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

#if defined(LOD_FADE_CROSSFADE)
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/LODCrossFade.hlsl"
#endif

#if defined(_PARALLAXMAP)
#define REQUIRES_TANGENT_SPACE_VIEW_DIR_INTERPOLATOR
#endif

#if (defined(_NORMALMAP) || (defined(_PARALLAXMAP) && !defined(REQUIRES_TANGENT_SPACE_VIEW_DIR_INTERPOLATOR))) || defined(_DETAIL)
#define REQUIRES_WORLD_SPACE_TANGENT_INTERPOLATOR
#endif

// keep this file in sync with LitGBufferPass.hlsl

struct Attributes
{
    float4 positionOS   : POSITION;
    float3 normalOS     : NORMAL;
    float4 tangentOS    : TANGENT;
    float2 texcoord     : TEXCOORD0;
    float2 staticLightmapUV   : TEXCOORD1;
    float2 dynamicLightmapUV  : TEXCOORD2;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct Varyings
{
    float2 uv                       : TEXCOORD0;

#if defined(REQUIRES_WORLD_SPACE_POS_INTERPOLATOR)
    float3 positionWS               : TEXCOORD1;
#endif

    float3 normalWS                 : TEXCOORD2;
#if defined(REQUIRES_WORLD_SPACE_TANGENT_INTERPOLATOR)
    half4 tangentWS                : TEXCOORD3;    // xyz: tangent, w: sign
#endif

#ifdef _ADDITIONAL_LIGHTS_VERTEX
    half4 fogFactorAndVertexLight   : TEXCOORD5; // x: fogFactor, yzw: vertex light
#else
    half  fogFactor                 : TEXCOORD5;
#endif

#if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
    float4 shadowCoord              : TEXCOORD6;
#endif

#if defined(REQUIRES_TANGENT_SPACE_VIEW_DIR_INTERPOLATOR)
    half3 viewDirTS                : TEXCOORD7;
#endif

    DECLARE_LIGHTMAP_OR_SH(staticLightmapUV, vertexSH, 8);
#ifdef DYNAMICLIGHTMAP_ON
    float2  dynamicLightmapUV : TEXCOORD9; // Dynamic lightmap UVs
#endif

#ifdef USE_APV_PROBE_OCCLUSION
    float4 probeOcclusion : TEXCOORD10;
#endif

    float4 positionCS               : SV_POSITION;
    UNITY_VERTEX_INPUT_INSTANCE_ID
    UNITY_VERTEX_OUTPUT_STEREO
};

void InitializeInputData(Varyings input, half3 normalTS, out InputData inputData)
{
    inputData = (InputData)0;

#if defined(REQUIRES_WORLD_SPACE_POS_INTERPOLATOR)
    inputData.positionWS = input.positionWS;
#endif

#if defined(DEBUG_DISPLAY)
    inputData.positionCS = input.positionCS;
#endif

    half3 viewDirWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
#if defined(_NORMALMAP) || defined(_DETAIL)
    float sgn = input.tangentWS.w;      // should be either +1 or -1
    float3 bitangent = sgn * cross(input.normalWS.xyz, input.tangentWS.xyz);
    half3x3 tangentToWorld = half3x3(input.tangentWS.xyz, bitangent.xyz, input.normalWS.xyz);

    #if defined(_NORMALMAP)
    inputData.tangentToWorld = tangentToWorld;
    #endif
    inputData.normalWS = TransformTangentToWorld(normalTS, tangentToWorld);
#else
    inputData.normalWS = input.normalWS;
#endif

    inputData.normalWS = NormalizeNormalPerPixel(inputData.normalWS);
    inputData.viewDirectionWS = viewDirWS;

#if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
    inputData.shadowCoord = input.shadowCoord;
#elif defined(MAIN_LIGHT_CALCULATE_SHADOWS)
    inputData.shadowCoord = TransformWorldToShadowCoord(inputData.positionWS);
#else
    inputData.shadowCoord = float4(0, 0, 0, 0);
#endif
#ifdef _ADDITIONAL_LIGHTS_VERTEX
    inputData.fogCoord = InitializeInputDataFog(float4(input.positionWS, 1.0), input.fogFactorAndVertexLight.x);
    inputData.vertexLighting = input.fogFactorAndVertexLight.yzw;
#else
    inputData.fogCoord = InitializeInputDataFog(float4(input.positionWS, 1.0), input.fogFactor);
#endif

    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);

    #if defined(DEBUG_DISPLAY)
    #if defined(DYNAMICLIGHTMAP_ON)
    inputData.dynamicLightmapUV = input.dynamicLightmapUV;
    #endif
    #if defined(LIGHTMAP_ON)
    inputData.staticLightmapUV = input.staticLightmapUV;
    #else
    inputData.vertexSH = input.vertexSH;
    #endif
    #if defined(USE_APV_PROBE_OCCLUSION)
    inputData.probeOcclusion = input.probeOcclusion;
    #endif
    #endif
}

void InitializeBakedGIData(Varyings input, inout InputData inputData)
{
    #if defined(_SCREEN_SPACE_IRRADIANCE)
    inputData.bakedGI = SAMPLE_GI(_ScreenSpaceIrradiance, input.positionCS.xy);
    #elif defined(DYNAMICLIGHTMAP_ON)
    inputData.bakedGI = SAMPLE_GI(input.staticLightmapUV, input.dynamicLightmapUV, input.vertexSH, inputData.normalWS);
    inputData.shadowMask = SAMPLE_SHADOWMASK(input.staticLightmapUV);
    #elif !defined(LIGHTMAP_ON) && (defined(PROBE_VOLUMES_L1) || defined(PROBE_VOLUMES_L2))
    inputData.bakedGI = SAMPLE_GI(input.vertexSH,
        GetAbsolutePositionWS(inputData.positionWS),
        inputData.normalWS,
        inputData.viewDirectionWS,
        input.positionCS.xy,
        input.probeOcclusion,
        inputData.shadowMask);
    #else
    inputData.bakedGI = SAMPLE_GI(input.staticLightmapUV, input.vertexSH, inputData.normalWS);
    inputData.shadowMask = SAMPLE_SHADOWMASK(input.staticLightmapUV);
    #endif
}

///////////////////////////////////////////////////////////////////////////////
//                  Vertex and Fragment functions                            //
///////////////////////////////////////////////////////////////////////////////

// Used in Standard (Physically Based) shader
Varyings LitPassVertex(Attributes input)
{
    Varyings output = (Varyings)0;

    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_TRANSFER_INSTANCE_ID(input, output);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

    VertexPositionInputs vertexInput = GetVertexPositionInputs(input.positionOS.xyz);

    // normalWS and tangentWS already normalize.
    // this is required to avoid skewing the direction during interpolation
    // also required for per-vertex lighting and SH evaluation
    VertexNormalInputs normalInput = GetVertexNormalInputs(input.normalOS, input.tangentOS);

    half3 vertexLight = VertexLighting(vertexInput.positionWS, normalInput.normalWS);

    half fogFactor = 0;
    #if !defined(_FOG_FRAGMENT)
        fogFactor = ComputeFogFactor(vertexInput.positionCS.z);
    #endif

    output.uv = TRANSFORM_TEX(input.texcoord, _BaseMap);

    // already normalized from normal transform to WS.
    output.normalWS = normalInput.normalWS;
#if defined(REQUIRES_WORLD_SPACE_TANGENT_INTERPOLATOR) || defined(REQUIRES_TANGENT_SPACE_VIEW_DIR_INTERPOLATOR)
    real sign = input.tangentOS.w * GetOddNegativeScale();
    half4 tangentWS = half4(normalInput.tangentWS.xyz, sign);
#endif
#if defined(REQUIRES_WORLD_SPACE_TANGENT_INTERPOLATOR)
    output.tangentWS = tangentWS;
#endif

#if defined(REQUIRES_TANGENT_SPACE_VIEW_DIR_INTERPOLATOR)
    half3 viewDirWS = GetWorldSpaceNormalizeViewDir(vertexInput.positionWS);
    half3 viewDirTS = GetViewDirectionTangentSpace(tangentWS, output.normalWS, viewDirWS);
    output.viewDirTS = viewDirTS;
#endif

    OUTPUT_LIGHTMAP_UV(input.staticLightmapUV, unity_LightmapST, output.staticLightmapUV);
#ifdef DYNAMICLIGHTMAP_ON
    output.dynamicLightmapUV = input.dynamicLightmapUV.xy * unity_DynamicLightmapST.xy + unity_DynamicLightmapST.zw;
#endif
    OUTPUT_SH4(vertexInput.positionWS, output.normalWS.xyz, GetWorldSpaceNormalizeViewDir(vertexInput.positionWS), output.vertexSH, output.probeOcclusion);
#ifdef _ADDITIONAL_LIGHTS_VERTEX
    output.fogFactorAndVertexLight = half4(fogFactor, vertexLight);
#else
    output.fogFactor = fogFactor;
#endif

#if defined(REQUIRES_WORLD_SPACE_POS_INTERPOLATOR)
    output.positionWS = vertexInput.positionWS;
#endif

#if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
    output.shadowCoord = GetShadowCoord(vertexInput);
#endif

    output.positionCS = vertexInput.positionCS;

    return output;
}

// ---- Gilla snow (Christmas update) ------------------------------------------------------------
// Globals set by GillaSnowTexGlobal (the same ones Gilla/Rock and Gilla/RimLit read). With
// _GillaSnowTexAmount at 0 (no GillaSnowTexGlobal in the scene) the snow is skipped entirely.
TEXTURE2D(_GillaSnowTex);
SAMPLER(sampler_GillaSnowTex);
float4 _GillaSnowTex_TexelSize;
float _GillaSnowTexAmount;
float4 _GillaSnowTexColor;
float _GillaSnowTexWalls;
float _GillaSnowTexScale;    // metres per repeat of the world-projected mask
float _GillaSnowTexUVTiles;  // repeats per UV unit for _SNOWTEX_ON_UV (0: 3)

// Per material: where the snow lies (r) and how much it darkens there (g), in the base UVs.
TEXTURE2D(_SnowMask);
SAMPLER(sampler_SnowMask);

// The snow mask's second octave: the same texture rotated (0.8, 0.6) and ~2.4x larger, so it doesn't
// visibly tile. A 0.4142 scale is 1.27 mips lower.
float2 GillaSnowOctave2(float2 uv)
{
    return float2(uv.x * 0.8 - uv.y * 0.6, uv.x * 0.6 + uv.y * 0.8) * 0.4142 + float2(0.37, 0.71);
}

half GillaSnowNoise(float2 uv)
{
    return SAMPLE_TEXTURE2D(_GillaSnowTex, sampler_GillaSnowTex, uv).r * 0.62h
         + SAMPLE_TEXTURE2D(_GillaSnowTex, sampler_GillaSnowTex, GillaSnowOctave2(uv)).r * 0.38h;
}

half GillaSnowNoiseLod(float2 uv, float lod)
{
    return SAMPLE_TEXTURE2D_LOD(_GillaSnowTex, sampler_GillaSnowTex, uv, lod).r * 0.62h
         + SAMPLE_TEXTURE2D_LOD(_GillaSnowTex, sampler_GillaSnowTex, GillaSnowOctave2(uv), lod - 1.27).r * 0.38h;
}

// How the snow is laid (one per material):
//   default          the map's snow mask projected from world space along the axis the surface faces most
//                    (_GillaSnowTexScale metres per repeat), settling on what faces up and up the walls by
//                    _GillaSnowTexWalls
//   _SNOWTEX_ON_UV   the same, but the mask follows the mesh UVs (_GillaSnowTexUVTiles repeats)
//   _SNOWTEX_ROUND   for round things: the mask blended triplanar (1.12 m per repeat), so it has no seams
//                    where the facing axis changes
//   _SNOWTEX_MASK    the material's own painted _SnowMask says where the snow lies
// Snow is matte and non-metal, and fills the surface's cracks (half its occlusion lifted).
// positionWS / vertexNormalWS: the interpolated surface; normalWS: the shading (normal-mapped) normal.
void GillaSnowSurface(float2 uv, float3 positionWS, float3 vertexNormalWS, half3 normalWS, inout SurfaceData s)
{
#if defined(_SNOWTEX_ROUND)
    // The mask's mip from the position's own derivatives, taken before the branches.
    float3 sp = positionWS * (1.0 / 1.12);
    float3 spdx = ddx(sp);
    float3 spdy = ddy(sp);
#endif
    UNITY_BRANCH if (_GillaSnowTexAmount <= 0.001)
        return;

    half snow;
    half shade = 1.0h;
#if defined(_SNOWTEX_MASK)
    half2 mask = SAMPLE_TEXTURE2D(_SnowMask, sampler_SnowMask, uv).rg;
    snow = saturate((half)_GillaSnowTexAmount * 4.0h) * mask.r;
    shade = lerp(1.0h, mask.g, snow);
#else
    half up = normalWS.y;
    half cover = lerp((half)_GillaSnowTexWalls, 1.0h, saturate(up)) * (half)_GillaSnowTexAmount;
    half facing = saturate(up * 4.0h + 1.0h);   // none under overhangs
    #if defined(_SNOWTEX_ROUND)
        cover *= facing;
        UNITY_BRANCH if (cover <= 0.001h)
            return;
        float lod = 0.5 * log2(max(max(dot(spdx, spdx), dot(spdy, spdy)), 1e-12)) + log2(max(_GillaSnowTex_TexelSize.z, 1.0));
        // Sharp triplanar weights: a plane only counts where it's near the dominant one.
        half3 a = abs((half3)vertexNormalWS);
        half3 tw = a / max(max(a.y, a.x), max(a.z, 0.001h));
        tw = smoothstep(0.0h, 1.0h, saturate(tw * 2.0h - 1.0h));
        half3 m = 0.5h;
        UNITY_BRANCH if (tw.x > 0.0h) m.x = GillaSnowNoiseLod(sp.zy + float2(0.37, 0.11), lod);
        UNITY_BRANCH if (tw.y > 0.0h) m.y = GillaSnowNoiseLod(sp.xz, lod);
        UNITY_BRANCH if (tw.z > 0.0h) m.z = GillaSnowNoiseLod(sp.xy + float2(0.19, 0.83), lod);
        half noise = dot(m - 0.5h, tw) * rsqrt(dot(tw, tw));
        snow = saturate((noise - 0.375h + cover * 0.625h) * 14.0h) * saturate(cover * 64.0h);
    #else
        #if defined(_SNOWTEX_ON_UV)
            float2 suv = uv * (_GillaSnowTexUVTiles > 0.0 ? _GillaSnowTexUVTiles : 3.0);
        #else
            float3 an = abs(vertexNormalWS);
            float2 suv = an.y >= max(an.z, an.x) ? positionWS.xz : (an.x >= an.z ? positionWS.zy : positionWS.xy);
            suv /= max(_GillaSnowTexScale, 0.01);
        #endif
        half noise = saturate((GillaSnowNoise(suv) - 0.5h) * 1.6h + 0.5h);   // contrast up a little
        snow = saturate((noise - (1.0h - cover * facing)) * 5.0h);
    #endif
#endif
    s.albedo = lerp(s.albedo, (half3)_GillaSnowTexColor.rgb, snow) * shade;
    s.metallic = lerp(s.metallic, 0.0h, snow);
    s.smoothness = lerp(s.smoothness, 0.15h, snow);
    s.occlusion = lerp(s.occlusion, 1.0h, snow * 0.5h);
}
// ------------------------------------------------------------------------------------------------

// Used in Standard (Physically Based) shader
void LitPassFragment(
    Varyings input
    , out half4 outColor : SV_Target0
#ifdef _WRITE_RENDERING_LAYERS
    , out uint outRenderingLayers : SV_Target1
#endif
)
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

#if defined(_PARALLAXMAP)
#if defined(REQUIRES_TANGENT_SPACE_VIEW_DIR_INTERPOLATOR)
    half3 viewDirTS = input.viewDirTS;
#else
    half3 viewDirWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
    half3 viewDirTS = GetViewDirectionTangentSpace(input.tangentWS, input.normalWS, viewDirWS);
#endif
    ApplyPerPixelDisplacement(viewDirTS, input.uv);
#endif

    SurfaceData surfaceData;
    InitializeStandardLitSurfaceData(input.uv, surfaceData);

#ifdef LOD_FADE_CROSSFADE
    LODFadeCrossFade(input.positionCS);
#endif

    InputData inputData;
    InitializeInputData(input, surfaceData.normalTS, inputData);
    GillaSnowSurface(input.uv, inputData.positionWS, input.normalWS, inputData.normalWS, surfaceData);
    SETUP_DEBUG_TEXTURE_DATA(inputData, UNDO_TRANSFORM_TEX(input.uv, _BaseMap));

#if defined(_DBUFFER)
    ApplyDecalToSurfaceData(input.positionCS, surfaceData, inputData);
#endif

    InitializeBakedGIData(input, inputData);

    half4 color = UniversalFragmentPBR(inputData, surfaceData);
    color.rgb = MixFog(color.rgb, inputData.fogCoord);
    color.a = OutputAlpha(color.a, IsSurfaceTypeTransparent(_Surface));

    outColor = color;

#ifdef _WRITE_RENDERING_LAYERS
    outRenderingLayers = EncodeMeshRenderingLayer();
#endif
}

#endif
