// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

#ifndef GILLA_META_INCLUDED
#define GILLA_META_INCLUDED

// Meta pass for the Gilla/* shaders: this is what Unity's lightmapper renders when it bakes.
// Albedo controls how much light the surface bounces, emission makes it light the scene.
// Usage inside a pass tagged "LightMode"="Meta" (after the shader's HLSLINCLUDE):
//     #pragma vertex GillaMetaVert
//     #pragma fragment frag
//     #pragma shader_feature EDITOR_VISUALIZATION
//     #define GILLA_META_ST _BaseMap_ST        // optional: tiling/offset applied to uv
//     #include "GillaMeta.hlsl"
//     half4 frag(GillaMetaVaryings i) : SV_Target { return GillaMetaOutput(i, albedo, emission); }

// ---------------------------------------------------------------------------------------------
// Meta pass: what the lightmapper sees. Albedo bounces light, emission lights the scene.
// ---------------------------------------------------------------------------------------------
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/MetaInput.hlsl"

#if !defined(GILLA_META_ST)
    #define GILLA_META_ST float4(1, 1, 0, 0)
#endif

struct GillaMetaAttributes
{
    float4 positionOS : POSITION;
    float3 normalOS   : NORMAL;
    float2 uv0        : TEXCOORD0;
    float2 uv1        : TEXCOORD1;
    float2 uv2        : TEXCOORD2;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct GillaMetaVaryings
{
    float4 positionCS : SV_POSITION;
    float2 uv         : TEXCOORD0;   // material uv (with the texture's tiling/offset)
    float2 rawUV      : TEXCOORD1;   // untransformed mesh uv
    float3 positionOS : TEXCOORD2;
    float3 normalOS   : TEXCOORD3;
#if defined(EDITOR_VISUALIZATION)
    float2 VizUV      : TEXCOORD4;
    float4 LightCoord : TEXCOORD5;
#endif
};

GillaMetaVaryings GillaMetaVert(GillaMetaAttributes i)
{
    GillaMetaVaryings o = (GillaMetaVaryings)0;
    o.positionCS = UnityMetaVertexPosition(i.positionOS.xyz, i.uv1, i.uv2);
    float4 st = GILLA_META_ST;
    o.uv = i.uv0 * st.xy + st.zw;
    o.rawUV = i.uv0;
    o.positionOS = i.positionOS.xyz;
    o.normalOS = i.normalOS;
#if defined(EDITOR_VISUALIZATION)
    UnityEditorVizData(i.positionOS.xyz, i.uv0, i.uv1, i.uv2, o.VizUV, o.LightCoord);
#endif
    return o;
}

half4 GillaMetaOutput(GillaMetaVaryings i, half3 albedo, half3 emission)
{
    UnityMetaInput m = (UnityMetaInput)0;
    m.Albedo = albedo;
    m.Emission = emission;
#if defined(EDITOR_VISUALIZATION)
    m.VizUV = i.VizUV;
    m.LightCoord = i.LightCoord;
#endif
    return UnityMetaFragment(m);
}
#endif // GILLA_META_INCLUDED
