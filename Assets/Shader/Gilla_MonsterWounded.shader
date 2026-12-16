// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

Shader "Gilla/MonsterWounded"
{
    Properties
    {
        [MainTexture] _BaseMap ("Albedo", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1,1,1,1)
        _Smoothness ("Smoothness", Range(0, 1)) = 0.5
        _SmoothFromAlpha ("Smoothness From the Albedo's Alpha", Float) = 0
        _Metallic ("Metallic", Range(0, 1)) = 0
        [NoScaleOffset] _BumpMap ("Normal Map", 2D) = "bump" {}
        _BumpScale ("Normal Scale", Float) = 1
        _UseBump ("Has a Normal Map", Float) = 0
        [NoScaleOffset] _EmissionMap ("Glow", 2D) = "white" {}
        [HDR] _EmissionColor ("Glow Colour", Vector) = (0,0,0,1)
        [Header(Wounds)] [NoScaleOffset] _FleshMap ("Raw Flesh Photo", 2D) = "red" {}
        _FleshScale ("Flesh Repeats (per unit of the body)", Float) = 5
        [NoScaleOffset] _WoundNoise ("What Roughens the Edges", 2D) = "gray" {}
        _Wound0 ("Wound", Vector) = (0,0,0,0)
        _Wound1 ("Wound", Vector) = (0,0,0,0)
        _Wound2 ("Wound", Vector) = (0,0,0,0)
        _Wound3 ("Wound", Vector) = (0,0,0,0)
        _Wound4 ("Wound", Vector) = (0,0,0,0)
        _Wound5 ("Wound", Vector) = (0,0,0,0)
        _Axis0 ("Way In, Length", Vector) = (0,0,1,1)
        _Axis1 ("Way In, Length", Vector) = (0,0,1,1)
        _Axis2 ("Way In, Length", Vector) = (0,0,1,1)
        _Axis3 ("Way In, Length", Vector) = (0,0,1,1)
        _Axis4 ("Way In, Length", Vector) = (0,0,1,1)
        _Axis5 ("Way In, Length", Vector) = (0,0,1,1)
        _Side0 ("Round From, Shape", Vector) = (1,0,0,0)
        _Side1 ("Round From, Shape", Vector) = (1,0,0,0)
        _Side2 ("Round From, Shape", Vector) = (1,0,0,0)
        _Side3 ("Round From, Shape", Vector) = (1,0,0,0)
        _Side4 ("Round From, Shape", Vector) = (1,0,0,0)
        _Side5 ("Round From, Shape", Vector) = (1,0,0,0)
        _Spot00 ("Blotch: Where, How Big", Vector) = (0,0,0,0)
        _Spot01 ("Blotch: Where, How Big", Vector) = (0,0,0,0)
        _Spot02 ("Blotch: Where, How Big", Vector) = (0,0,0,0)
        _Spot10 ("Blotch: Where, How Big", Vector) = (0,0,0,0)
        _Spot11 ("Blotch: Where, How Big", Vector) = (0,0,0,0)
        _Spot12 ("Blotch: Where, How Big", Vector) = (0,0,0,0)
        _Spot20 ("Blotch: Where, How Big", Vector) = (0,0,0,0)
        _Spot21 ("Blotch: Where, How Big", Vector) = (0,0,0,0)
        _Spot22 ("Blotch: Where, How Big", Vector) = (0,0,0,0)
        _Spot30 ("Blotch: Where, How Big", Vector) = (0,0,0,0)
        _Spot31 ("Blotch: Where, How Big", Vector) = (0,0,0,0)
        _Spot32 ("Blotch: Where, How Big", Vector) = (0,0,0,0)
        _Spot40 ("Blotch: Where, How Big", Vector) = (0,0,0,0)
        _Spot41 ("Blotch: Where, How Big", Vector) = (0,0,0,0)
        _Spot42 ("Blotch: Where, How Big", Vector) = (0,0,0,0)
        _Spot50 ("Blotch: Where, How Big", Vector) = (0,0,0,0)
        _Spot51 ("Blotch: Where, How Big", Vector) = (0,0,0,0)
        _Spot52 ("Blotch: Where, How Big", Vector) = (0,0,0,0)
        _OffL ("Left Arm Off (hides what's past its cut, from the mesh's UV1.x)", Float) = 0
        _OffR ("Right Arm Off (hides what's past its cut, from the mesh's UV1.y)", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half _Smoothness;
            half _SmoothFromAlpha;
            half _Metallic;
            half _BumpScale;
            half _UseBump;
            half4 _EmissionColor;
            float _FleshScale;
            float4 _Wound0, _Wound1, _Wound2, _Wound3, _Wound4, _Wound5;
            float4 _Axis0, _Axis1, _Axis2, _Axis3, _Axis4, _Axis5;
            float4 _Side0, _Side1, _Side2, _Side3, _Side4, _Side5;
            float4 _Spot00, _Spot01, _Spot02;
            float4 _Spot10, _Spot11, _Spot12;
            float4 _Spot20, _Spot21, _Spot22;
            float4 _Spot30, _Spot31, _Spot32;
            float4 _Spot40, _Spot41, _Spot42;
            float4 _Spot50, _Spot51, _Spot52;
            float _OffL;
            float _OffR;
        CBUFFER_END

        TEXTURE2D(_BaseMap);     SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap);     SAMPLER(sampler_BumpMap);
        TEXTURE2D(_EmissionMap); SAMPLER(sampler_EmissionMap);
        TEXTURE2D(_FleshMap);
        TEXTURE2D(_WoundNoise);

        #include "GillaCore.hlsl"

        // Monster meshes (MonsterGore's "Carrying" meshes, or GillaWounds.Carrying) hold:
        //   UV1.xy = how far each point is past the left / right arm's cut (<= 0, or -1, elsewhere)
        //   UV2    = rest-pose normal
        //   UV3    = rest-pose position, in the body's gore units: the space the wounds are given in.
        // When an arm comes off (GillaWounds sets _OffL / _OffR) everything past its cut is hidden;
        // the thrown arm is a separate mesh. Every pass clips the same way so shadows and depth match.
        void ArmClip(float2 armCut)
        {
            float past = max(_OffL > 0.5 ? armCut.x : -1.0, _OffR > 0.5 ? armCut.y : -1.0);
            clip(-past);
        }

        half3 TriWeights(half3 n)
        {
            half3 n2 = n * n;
            half3 w = n2 * n2;
            return w / max(w.x + w.y + w.z, 1e-4h);
        }

        // Tiling flesh photo / noise projected from the rest pose; repeat is forced.
        half3 FleshTri(float3 pos, half3 w)
        {
            float3 p = pos * _FleshScale;
            return SAMPLE_TEXTURE2D(_FleshMap, sampler_gilla_trilinear_repeat, p.yz).rgb * w.x
                 + SAMPLE_TEXTURE2D(_FleshMap, sampler_gilla_trilinear_repeat, p.xz).rgb * w.y
                 + SAMPLE_TEXTURE2D(_FleshMap, sampler_gilla_trilinear_repeat, p.xy).rgb * w.z;
        }

        half NoiseTri(float3 pos, half3 w)
        {
            float3 p = pos * (_FleshScale * 0.5);
            return SAMPLE_TEXTURE2D(_WoundNoise, sampler_gilla_trilinear_repeat, p.yz).r * w.x
                 + SAMPLE_TEXTURE2D(_WoundNoise, sampler_gilla_trilinear_repeat, p.xz).r * w.y
                 + SAMPLE_TEXTURE2D(_WoundNoise, sampler_gilla_trilinear_repeat, p.xy).r * w.z;
        }

        float WoundMask(float3 p, float4 W, float4 A, float4 S, float noise)
        {
            float3 v = p - W.xyz;
            float3 ax = normalize(A.xyz + float3(0, 0, 1e-5));
            float depth = dot(v, ax);
            float3 radial = v - ax * depth;
            float3 sd = S.xyz - ax * dot(S.xyz, ax);
            sd = (dot(sd, sd) > 1e-6) ? normalize(sd) : float3(1, 0, 0);
            float3 od = cross(ax, sd);
            float stretch = 1.0 + max(S.w, 0.0);
            float2 q = float2(dot(radial, sd) / stretch, dot(radial, od));
            float d = length(q);
            float len = max(A.w, 1e-3);
            float depthFade = saturate(1.0 - abs(depth) / (len + W.w));
            float r = W.w * (1.0 + (noise - 0.5) * 0.6);
            return saturate((r - d) / (0.15 * W.w + 1e-4)) * depthFade;
        }

        float SpotMask(float3 p, float4 s, float noiseTerm)
        {
            float d = length(p - s.xyz) / max(s.w, 1e-6);
            return s.w > 0.0 ? saturate((1.0 - d + noiseTerm) * 4.0) : 0.0;
        }

        // returns x = wound, y = blood spot. Empty slots are skipped with uniform branches.
        float2 Wounds(float3 p, float noise)
        {
            float w = 0;
            #define GILLA_WOUND(k) UNITY_BRANCH if (_Wound##k.w > 0.0) w = max(w, WoundMask(p, _Wound##k, _Axis##k, _Side##k, noise));
            GILLA_WOUND(0) GILLA_WOUND(1) GILLA_WOUND(2) GILLA_WOUND(3) GILLA_WOUND(4) GILLA_WOUND(5)
            #undef GILLA_WOUND
            float spotNoise = (noise - 0.5) * 0.4;
            float s = 0;
            #define GILLA_SPOTS(k) UNITY_BRANCH if (max(_Spot##k##0.w, max(_Spot##k##1.w, _Spot##k##2.w)) > 0.0) { \
                s = max(s, SpotMask(p, _Spot##k##0, spotNoise)); \
                s = max(s, SpotMask(p, _Spot##k##1, spotNoise)); \
                s = max(s, SpotMask(p, _Spot##k##2, spotNoise)); }
            GILLA_SPOTS(0) GILLA_SPOTS(1) GILLA_SPOTS(2) GILLA_SPOTS(3) GILLA_SPOTS(4) GILLA_SPOTS(5)
            #undef GILLA_SPOTS
            return float2(w, s);
        }

        // ---- Utility passes (local: the arm cut lives in UV1, which the shared ones don't carry) ----
        struct MonsterUtilAttributes
        {
            float4 positionOS : POSITION;
            float3 normalOS   : NORMAL;
            float2 armCut     : TEXCOORD1;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct MonsterUtilVaryings
        {
            float4 positionCS : SV_POSITION;
            float2 armCut     : TEXCOORD0;
            UNITY_VERTEX_INPUT_INSTANCE_ID
            UNITY_VERTEX_OUTPUT_STEREO
        };

        struct MonsterDepthNormalsVaryings
        {
            float4 positionCS : SV_POSITION;
            float2 armCut     : TEXCOORD0;
            half3  normalWS   : TEXCOORD1;
            UNITY_VERTEX_INPUT_INSTANCE_ID
            UNITY_VERTEX_OUTPUT_STEREO
        };

        MonsterUtilVaryings MonsterShadowVert(MonsterUtilAttributes i)
        {
            MonsterUtilVaryings o = (MonsterUtilVaryings)0;
            UNITY_SETUP_INSTANCE_ID(i);
            UNITY_TRANSFER_INSTANCE_ID(i, o);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
            float3 positionWS = TransformObjectToWorld(i.positionOS.xyz);
            float3 normalWS = TransformObjectToWorldNormal(i.normalOS);
        #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
            float3 lightDirectionWS = normalize(_LightPosition - positionWS);
        #else
            float3 lightDirectionWS = _LightDirection;
        #endif
            o.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS)));
            o.armCut = i.armCut;
            return o;
        }

        half4 MonsterShadowFrag(MonsterUtilVaryings i) : SV_Target
        {
            UNITY_SETUP_INSTANCE_ID(i);
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
            ArmClip(i.armCut);
            return 0;
        }

        MonsterUtilVaryings MonsterDepthVert(MonsterUtilAttributes i)
        {
            MonsterUtilVaryings o = (MonsterUtilVaryings)0;
            UNITY_SETUP_INSTANCE_ID(i);
            UNITY_TRANSFER_INSTANCE_ID(i, o);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
            o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
            o.armCut = i.armCut;
            return o;
        }

        half MonsterDepthFrag(MonsterUtilVaryings i) : SV_Target
        {
            UNITY_SETUP_INSTANCE_ID(i);
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
            ArmClip(i.armCut);
            return i.positionCS.z;
        }

        MonsterDepthNormalsVaryings MonsterDepthNormalsVert(MonsterUtilAttributes i)
        {
            MonsterDepthNormalsVaryings o = (MonsterDepthNormalsVaryings)0;
            UNITY_SETUP_INSTANCE_ID(i);
            UNITY_TRANSFER_INSTANCE_ID(i, o);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
            o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
            o.armCut = i.armCut;
            o.normalWS = TransformObjectToWorldNormal(i.normalOS);
            return o;
        }

        half4 MonsterDepthNormalsFrag(MonsterDepthNormalsVaryings i) : SV_Target
        {
            UNITY_SETUP_INSTANCE_ID(i);
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
            ArmClip(i.armCut);
            float3 n = NormalizeNormalPerPixel(i.normalWS);
        #if defined(_GBUFFER_NORMALS_OCT)
            float2 oct = PackNormalOctQuadEncode(n);
            return half4(PackFloat2To888(saturate(oct * 0.5 + 0.5)), 0.0);
        #else
            return half4(n, 0.0);
        #endif
        }
        ENDHLSL

        Pass
        {
            Name "UniversalForward"
            Tags { "LightMode"="UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile _ DIRLIGHTMAP_COMBINED
            #pragma multi_compile _ LIGHTMAP_SHADOW_MIXING
            #pragma multi_compile _ SHADOWS_SHADOWMASK
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float2 uv         : TEXCOORD0;
                float2 uv1        : TEXCOORD1;   // arm cuts (or the lightmap UV when baked)
                float3 restNormal : TEXCOORD2;
                float3 restPos    : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS    : SV_POSITION;
                float4 uv            : TEXCOORD0;   // xy = albedo uv, zw = arm cuts
                float4 positionWSFog : TEXCOORD1;   // xyz = world position, w = fog
                half3  normalWS      : TEXCOORD2;
                half4  tangentWS     : TEXCOORD3;
                float3 restPos       : TEXCOORD4;
                half3  restNormal    : TEXCOORD5;
                GILLA_GI_VARYINGS(6)
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                VertexPositionInputs pi = GetVertexPositionInputs(v.positionOS.xyz);
                VertexNormalInputs ni = GetVertexNormalInputs(v.normalOS, v.tangentOS);
                o.positionCS = pi.positionCS;
                o.positionWSFog = float4(pi.positionWS, ComputeFogFactor(pi.positionCS.z));
                o.normalWS = ni.normalWS;
                o.tangentWS = half4(ni.tangentWS, v.tangentOS.w * GetOddNegativeScale());
                o.uv = float4(TRANSFORM_TEX(v.uv, _BaseMap), v.uv1);
                // Wounds are given in the rest pose (UV3/UV2); fall back to object space without them.
                bool carried = dot(v.restNormal, v.restNormal) > 0.01;
                o.restPos = carried ? v.restPos : v.positionOS.xyz;
                o.restNormal = carried ? v.restNormal : v.normalOS;
                GILLA_TRANSFER_GI(v.uv1, ni.normalWS, o)
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                ArmClip(i.uv.zw);
                float3 positionWS = i.positionWSFog.xyz;

                half4 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv.xy) * _BaseColor;
                half smooth = _SmoothFromAlpha > 0.5h ? albedo.a * _Smoothness : _Smoothness;

                // The normal map (and glow) textures are 1x1 defaults when unused, so they're always
                // sampled and the flag just selects; no texture reads inside branches.
                half3 nGeo = normalize(i.normalWS);
                half3 nTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv.xy), _BumpScale);
                half3 t = normalize(i.tangentWS.xyz);
                half3 b = cross(nGeo, t) * i.tangentWS.w;
                half3 nWS = _UseBump > 0.5h ? normalize(mul(nTS, half3x3(t, b, nGeo))) : nGeo;

                half3 emission = SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, i.uv.xy).rgb * _EmissionColor.rgb;

                half3 w = TriWeights(i.restNormal);   // weights are ratios: no normalize needed
                half noise = NoiseTri(i.restPos, w);
                half2 wm = half2(Wounds(i.restPos, noise));
                half3 flesh = FleshTri(i.restPos, w);
                const half3 blood = half3(0.19h, 0.0075h, 0.0075h);   // a little darker (Christmas update)

                half3 col = albedo.rgb;
                col = lerp(col, col * blood * 3.0h, wm.y * 0.85h);
                col = lerp(col, flesh, wm.x);
                half metallic = lerp(_Metallic, 0.0h, max(wm.x, wm.y));
                smooth = lerp(smooth, 0.8h, max(wm.x, wm.y * 0.7h));
                emission *= 1.0h - wm.x;

                InputData inputData = (InputData)0;
                inputData.positionWS = positionWS;
                inputData.positionCS = i.positionCS;
                inputData.normalWS = nWS;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(positionWS);
                inputData.shadowCoord = GillaShadowCoord(positionWS, i.positionCS);
                inputData.fogCoord = i.positionWSFog.w;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
            #if defined(LIGHTMAP_ON)
                inputData.bakedGI = SampleLightmap(i.lightmapUV, nWS);
                inputData.shadowMask = SAMPLE_SHADOWMASK(i.lightmapUV);
            #else
                // Probe SH: L2 per vertex, the linear band re-evaluated for the normal-mapped normal.
                float3 dn = float3(nWS) - float3(nGeo);
                inputData.bakedGI = max(half3(0, 0, 0), i.vertexSH + half3(dot(unity_SHAr.xyz, dn), dot(unity_SHAg.xyz, dn), dot(unity_SHAb.xyz, dn)));
                inputData.shadowMask = unity_ProbesOcclusion;
            #endif

                SurfaceData s = (SurfaceData)0;
                s.albedo = col;
                s.metallic = metallic;
                s.smoothness = smooth;
                s.normalTS = half3(0, 0, 1);
                s.emission = emission;
                s.occlusion = 1;
                s.alpha = 1;
                s.specular = 0;

                // URP's own PBR (main + additional lights incl. Forward+, shadowmask, SSAO, reflections),
                // so it matches the URP/Lit material it replaced.
                half4 c = UniversalFragmentPBR(inputData, s);
                c.rgb = MixFog(c.rgb, inputData.fogCoord);
                c.a = 1;
                return c;
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma vertex MonsterShadowVert
            #pragma fragment MonsterShadowFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma vertex MonsterDepthVert
            #pragma fragment MonsterDepthFrag
            #pragma multi_compile_instancing
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma vertex MonsterDepthNormalsVert
            #pragma fragment MonsterDepthNormalsFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            ENDHLSL
        }

        Pass
        {
            Name "Meta"
            Tags { "LightMode"="Meta" }
            Cull Off

            HLSLPROGRAM
            #pragma vertex GillaMetaVert
            #pragma fragment frag
            #pragma shader_feature EDITOR_VISUALIZATION
            #define GILLA_META_ST _BaseMap_ST
            #include "GillaMeta.hlsl"
            half4 frag(GillaMetaVaryings i) : SV_Target
            {
                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _BaseColor.rgb;
                half3 emission = SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, i.uv).rgb * _EmissionColor.rgb;
                return GillaMetaOutput(i, albedo, emission);
            }
            ENDHLSL
        }
    }
    // Only used if this SubShader can't run (shows the magenta error shader); its pass is what
    // shader inspectors list as the extra "<Unnamed Pass>".
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
