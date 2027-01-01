// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

Shader "Gilla/Gold" {
	Properties {
		[MainTexture] _BaseMap ("Texture", 2D) = "white" {}
		[MainColor] _BaseColor ("Colour", Color) = (1,0.78,0.34,1)
		_Metallic ("Metallic (the gold)", Range(0, 1)) = 0.95
		_Smoothness ("Smoothness (the gold)", Range(0, 1)) = 0.82
		_ClothSmoothness ("Smoothness (not metal)", Range(0, 1)) = 0.45
		[Toggle] _MetalFromAlpha ("Metal Where The Texture's Alpha Says", Float) = 0
		_Lift ("Lift (keeps it from going dark where it reflects little)", Range(0, 1)) = 0.06
		_Key ("Overhead Hot Spot", Range(0, 4)) = 1.6
		_Shade ("Darker Underneath", Range(0, 1)) = 0.5
		_Sparkle ("Glitter (the grain's tilt)", Range(0, 1)) = 0.38
		_SparkleTiling ("Glitter Grain (specks across its texture)", Float) = 260
		_SparkleTint ("Glitter Light And Dark", Range(0, 1)) = 0.55
		_GlintScale ("Glint Facets a Metre", Float) = 50
		_GlintShare ("Facets That Glint", Range(0, 1)) = 0.6
		_GlintSharp ("Glint Sharpness", Range(20, 2000)) = 380
		_GlintStrength ("Glint Brightness", Range(0, 20)) = 8
	}
	SubShader {
		Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }

		HLSLINCLUDE
		#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
		CBUFFER_START(UnityPerMaterial)
			float4 _BaseMap_ST;
			half4 _BaseColor;
			half _Metallic;
			half _Smoothness;
			half _ClothSmoothness;
			half _MetalFromAlpha;
			half _Lift;
			half _Key;
			half _Shade;
			half _Sparkle;
			float _SparkleTiling;
			half _SparkleTint;
			float _GlintScale;
			half _GlintShare;
			float _GlintSharp;
			half _GlintStrength;
		CBUFFER_END
		TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
		#include "GillaCore.hlsl"

		float3 GoldHash3(float3 p)
		{
			p = frac(p * float3(0.1031, 0.1030, 0.0973));
			p += dot(p, p.yxz + 33.33);
			return frac((p.xxy + p.yxx) * p.zyx);
		}

		// Base material, shared by the forward and Meta passes.
		// metalMask: 1 = gold, 0 = the non-metal parts (only when _MetalFromAlpha is on).
		void GoldMaterial(float2 uv, out half3 albedo, out half metalMask, out half metallic, out half smooth)
		{
			half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv);
			albedo = tex.rgb * _BaseColor.rgb;
			metalMask = _MetalFromAlpha > 0.5h ? tex.a : 1.0h;
			metallic = _Metallic * metalMask;
			smooth = lerp(_ClothSmoothness, _Smoothness, metalMask);
		}
		ENDHLSL

		Pass {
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
			// Reflection probes: blending / box projection / the Forward+ probe atlas / rotated probes.
			#pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
			#pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
			#pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
			#pragma multi_compile_fragment _ REFLECTION_PROBE_ROTATION
			#pragma multi_compile_fog
			#pragma multi_compile_instancing

			struct Attributes {
				float4 positionOS : POSITION;
				float3 normalOS : NORMAL;
				float2 uv : TEXCOORD0;
				float2 lightmapUV : TEXCOORD1;
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};
			struct Varyings {
				float4 positionCS : SV_POSITION;
				float3 uvFog : TEXCOORD0;      // xy = _BaseMap uv, z = fog
				float3 positionWS : TEXCOORD1;
				half3 normalWS : TEXCOORD2;
				GILLA_GI_VARYINGS(3)
				UNITY_VERTEX_INPUT_INSTANCE_ID
				UNITY_VERTEX_OUTPUT_STEREO
			};

			Varyings vert(Attributes i)
			{
				Varyings o = (Varyings)0;
				UNITY_SETUP_INSTANCE_ID(i);
				UNITY_TRANSFER_INSTANCE_ID(i, o);
				UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
				VertexPositionInputs p = GetVertexPositionInputs(i.positionOS.xyz);
				o.positionCS = p.positionCS;
				o.positionWS = p.positionWS;
				o.normalWS = TransformObjectToWorldNormal(i.normalOS);
				o.uvFog.xy = TRANSFORM_TEX(i.uv, _BaseMap);
				o.uvFog.z = ComputeFogFactor(p.positionCS.z);
				GILLA_TRANSFER_GI(i.lightmapUV, o.normalWS, o)
				return o;
			}

			// GGX-ish highlight + world-space glints. r2 = roughness^2 (constant per pixel).
			float3 ShadeGold(Light l, float3 N, float3 V, half3 diffCol, half3 specCol, float r2, float3 glintN, half glintMask)
			{
				float3 H = SafeNormalize(float3(l.direction) + V);
				float NdotL = saturate(dot(N, l.direction));
				float NdotH = saturate(dot(N, H));
				float d = NdotH * NdotH * (r2 - 1.0) + 1.0;
				float spec = r2 / (4.0 * PI * d * d + 1e-4) * (0.25 * PI);
				float glint = pow(saturate(dot(glintN, H)), _GlintSharp) * (glintMask * _GlintStrength);
				float3 rad = l.color * (l.distanceAttenuation * l.shadowAttenuation);
				return rad * (NdotL * (diffCol + specCol * (spec + glint)));
			}

			half4 frag(Varyings i) : SV_Target
			{
				UNITY_SETUP_INSTANCE_ID(i);
				UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
				float2 uv = i.uvFog.xy;
				half3 albedo; half metalMask, metallic, smooth;
				GoldMaterial(uv, albedo, metalMask, metallic, smooth);

				float3 V = GetWorldSpaceNormalizeViewDir(i.positionWS);

				// Glitter grain: per-speck normal tilt in UV space
				float2 sg = uv * _SparkleTiling;
				float3 sh = GoldHash3(float3(floor(sg), 7.0));
				half sparkle = _Sparkle * metalMask;
				float3 N = normalize(float3(i.normalWS) + (sh - 0.5) * (2.0 * sparkle));
				half speckTone = 1.0h + _SparkleTint * (half(sh.z) - 0.5h);
				speckTone = lerp(1.0h, speckTone, saturate(_Sparkle * 3.0h) * metalMask);

				// Glints: world-space facet cells
				float3 cell = floor(i.positionWS * _GlintScale);
				float3 glintN = normalize(N + (GoldHash3(cell + 17.0) - 0.5) * 0.6);
				half glintMask = step(1.0 - _GlintShare, GoldHash3(cell + 3.1).x) * metalMask;

				half3 diffCol = albedo * (1.0h - metallic);
				half3 specCol = lerp(half3(0.04h, 0.04h, 0.04h), albedo, metallic) * speckTone;
				half rough = 1.0h - smooth;
				rough *= rough;
				float r2 = max(float(rough) * rough, 0.002);

				GillaGI gi = GillaSurfaceGI(GILLA_GI_UV(i), i.positionWS, half3(N), i.positionCS);
				float3 col = ShadeGold(gi.mainLight, N, V, diffCol, specCol, r2, glintN, glintMask) * gi.directOcclusion;
				GILLA_ADDITIONAL_LIGHTS_BEGIN(i.positionWS, i.positionCS, gi.shadowMask)
					col += ShadeGold(light, N, V, diffCol, specCol, r2, glintN, glintMask);
				GILLA_ADDITIONAL_LIGHTS_END

				// Ambient: baked GI (lightmap or probes) diffuse + reflection probes.
				// Note: the probe blur is driven by roughness (not perceptual roughness) on purpose:
				// that is the polished look the gold was tuned with.
				half3 R = reflect(-V, N);
				half3 env = GlossyEnvironmentReflection(R, i.positionWS, rough, gi.ambientOcclusion, GetNormalizedScreenSpaceUV(i.positionCS));
				half NdotV = saturate(dot(N, V));
				half fresT = 1.0h - NdotV;
				half fresT2 = fresT * fresT;
				half3 fres = specCol + (max(half3(smooth, smooth, smooth), specCol) - specCol) * (fresT2 * fresT2 * fresT);
				col += diffCol * gi.bakedGI * gi.ambientOcclusion + env * fres;

				// Overhead hot spot and darker underneath
				half up = half(N.y);
				half rUp = saturate(R.y);
				rUp *= rUp; rUp *= rUp; rUp *= rUp;   // ^8
				col += specCol * (_Key * rUp * saturate(smooth + 0.2h));
				col *= lerp(1.0h, 1.0h - _Shade, saturate(-up * 0.5h + 0.5h) * saturate(0.5h - up));

				// Lift keeps metal from going black
				col = max(col, albedo * _Lift);

				col = MixFog(col, i.uvFog.z);
				return half4(col, 1);
			}
			ENDHLSL
		}

		Pass {
			Name "ShadowCaster"
			Tags { "LightMode"="ShadowCaster" }
			ZWrite On ZTest LEqual ColorMask 0 Cull Back
			HLSLPROGRAM
			#pragma vertex GillaShadowVert
			#pragma fragment GillaShadowFrag
			#pragma multi_compile_instancing
			#pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
			ENDHLSL
		}

		Pass {
			Name "DepthOnly"
			Tags { "LightMode"="DepthOnly" }
			ZWrite On ColorMask R Cull Back
			HLSLPROGRAM
			#pragma vertex GillaDepthVert
			#pragma fragment GillaDepthFrag
			#pragma multi_compile_instancing
			ENDHLSL
		}

		Pass {
			Name "DepthNormals"
			Tags { "LightMode"="DepthNormals" }
			ZWrite On Cull Back
			HLSLPROGRAM
			#pragma vertex GillaDepthNormalsVert
			#pragma fragment GillaDepthNormalsFrag
			#pragma multi_compile_instancing
			#pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
			ENDHLSL
		}

		Pass {
			Name "Meta"
			Tags { "LightMode"="Meta" }
			Cull Off
			HLSLPROGRAM
			#pragma vertex GillaMetaVert
			#pragma fragment frag
			#pragma shader_feature EDITOR_VISUALIZATION
			#define GILLA_META_ST _BaseMap_ST
			#include "GillaMeta.hlsl"
			half4 frag(GillaMetaVaryings i) : SV_Target {
				half3 albedo; half metalMask, metallic, smooth;
				GoldMaterial(i.uv, albedo, metalMask, metallic, smooth);
				// Same bounce colour URP Lit gives a metal: diffuse + specular * roughness / 2.
				half3 diffCol = albedo * (1.0h - metallic);
				half3 specCol = lerp(half3(0.04h, 0.04h, 0.04h), albedo, metallic);
				half rough = (1.0h - smooth) * (1.0h - smooth);
				return GillaMetaOutput(i, diffCol + specCol * rough * 0.5h, 0);
			}
			ENDHLSL
		}
	}
	FallBack Off
}
