// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

Shader "Gilla/SkinScales" {
	Properties {
		[MainTexture] _BaseMap ("Scales (RGB) and Where They Take the Fur Colour (A)", 2D) = "white" {}
		_FurColor ("Fur Colour (each player's own)", Vector) = (0.3,0.585,0.155,1)
		_Sheen ("Sheen", Range(0, 1)) = 0.5
		_GlintColor ("Edge Glint (times the fur colour)", Vector) = (1.6,1.4,0.9,1)
		_GlintPower ("Edge Glint Tightness", Range(0.5, 8)) = 3
		_GlintStrength ("Edge Glint Brightness", Range(0, 2)) = 0.6
		[MainColor] _BaseColor ("Tint", Color) = (1,1,1,1)
		_Smoothness ("Smoothness", Range(0, 1)) = 0.08
		[Header(Outline)] _OutlineColor ("Outline Colour", Vector) = (1,1,1,1)
		_EdgeWidth ("Outline Width", Range(0.02, 0.7)) = 0.25
		_RimSide ("Outline Side, as you see it (x right, y up)", Vector) = (1,0.3,0,0)
		_RimReach ("How Far Round It Reaches (higher = less of the outline)", Range(-0.9, 0.9)) = 0.15
		[HideInInspector] _StainMap ("What's Landed On It (GillaStains)", 2D) = "black" {}
	}
	SubShader {
		Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }

		HLSLINCLUDE
		#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
		CBUFFER_START(UnityPerMaterial)
			float4 _BaseMap_ST;
			float4 _StainMap_ST;
			half4 _FurColor;
			half _Sheen;
			half4 _GlintColor;
			half _GlintPower;
			half _GlintStrength;
			half4 _BaseColor;
			half _Smoothness;
			half4 _OutlineColor;
			half _EdgeWidth;
			float4 _RimSide;
			half _RimReach;
		CBUFFER_END
		TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
		TEXTURE2D(_StainMap); SAMPLER(sampler_StainMap);
		#include "GillaCore.hlsl"

		// The scale texture is a UV-unwrapped ape skin, so it follows the mesh UVs.
		// Its alpha says where the scales take the wearer's fur colour.
		half3 ScalesAlbedo(float2 uv) {
			half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv);
			return lerp(tex.rgb, tex.rgb * _FurColor.rgb * 2.0h, tex.a) * _BaseColor.rgb;
		}
		ENDHLSL

		Pass {
			Name "UniversalForward"
			Tags { "LightMode"="UniversalForward" }
			Cull Back ZWrite On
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

			struct Attributes {
				float4 positionOS : POSITION;
				float3 normalOS : NORMAL;
				float2 uv : TEXCOORD0;
				float2 lightmapUV : TEXCOORD1;
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};
			struct Varyings {
				float4 positionCS : SV_POSITION;
				float4 uv : TEXCOORD0;          // xy = scales, zw = stains
				float4 positionWS : TEXCOORD1;  // xyz = position, w = fog factor
				half3 normalWS : TEXCOORD2;
				GILLA_GI_VARYINGS(3)
				UNITY_VERTEX_INPUT_INSTANCE_ID
				UNITY_VERTEX_OUTPUT_STEREO
			};

			Varyings vert(Attributes v) {
				Varyings o = (Varyings)0;
				UNITY_SETUP_INSTANCE_ID(v);
				UNITY_TRANSFER_INSTANCE_ID(v, o);
				UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
				VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
				o.positionCS = p.positionCS;
				o.positionWS = float4(p.positionWS, ComputeFogFactor(p.positionCS.z));
				o.normalWS = TransformObjectToWorldNormal(v.normalOS);
				o.uv.xy = TRANSFORM_TEX(v.uv, _BaseMap);
				o.uv.zw = TRANSFORM_TEX(v.uv, _StainMap);
				GILLA_TRANSFER_GI(v.lightmapUV, o.normalWS, o)
				return o;
			}

			half4 frag(Varyings i) : SV_Target {
				UNITY_SETUP_INSTANCE_ID(i);
				UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
				half3 albedo = ScalesAlbedo(i.uv.xy);
				half smooth = _Smoothness;
				GillaStainOver(SAMPLE_TEXTURE2D(_StainMap, sampler_StainMap, i.uv.zw).rgb, albedo, smooth);

				float3 positionWS = i.positionWS.xyz;
				half3 n = normalize(i.normalWS);
				half3 vDir = GetWorldSpaceNormalizeViewDir(positionWS);

				GillaGI gi = GillaSurfaceGI(GILLA_GI_UV(i), positionWS, n, i.positionCS);
				half3 col = albedo * gi.bakedGI * gi.ambientOcclusion;
				col += GillaShadeLight(gi.mainLight, n, vDir, albedo, smooth) * gi.directOcclusion;
				GILLA_ADDITIONAL_LIGHTS_BEGIN(positionWS, i.positionCS, gi.shadowMask)
					col += GillaShadeLight(light, n, vDir, albedo, smooth);
				GILLA_ADDITIONAL_LIGHTS_END

				half fres = 1.0h - saturate(dot(n, vDir));
				// sheen: soft broad fresnel
				col += albedo * (_Sheen * fres * fres * 0.5h);
				// edge glint tinted by fur colour
				col += _GlintColor.rgb * _FurColor.rgb * (pow(fres, _GlintPower) * _GlintStrength);

				// one-sided outline rim in view space
				half2 nV = mul((float3x3)UNITY_MATRIX_V, float3(n)).xy;
				half2 side = _RimSide.xy;
				side = dot(side, side) > 1e-5h ? normalize(side) : half2(0, 0);
				half sideMask = saturate((dot(nV, side) - _RimReach) / max(1.0h - _RimReach, 1e-3h));
				half edge = smoothstep(1.0h - _EdgeWidth, 1.0h - _EdgeWidth * 0.5h, fres);
				col = lerp(col, _OutlineColor.rgb, edge * sideMask * _OutlineColor.a);

				col = MixFog(col, i.positionWS.w);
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
				return GillaMetaOutput(i, ScalesAlbedo(i.uv), 0);
			}
			ENDHLSL
		}
	}
	FallBack Off
}
