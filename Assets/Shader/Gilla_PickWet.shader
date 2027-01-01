// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

Shader "Gilla/PickWet" {
	Properties {
		_Tip ("Spike's End, How Far Up", Vector) = (0,0,0,0)
		_Edge ("Chisel's End, How Far Up", Vector) = (0,0,0,0)
		_Dry ("How Dry", Range(0, 1)) = 0
		_Glint ("Wet Glint", Range(0, 2)) = 0.8
		_Ambient ("Never Darker Than", Range(0, 1)) = 0.12
	}
	SubShader {
		Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }

		HLSLINCLUDE
		#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
		CBUFFER_START(UnityPerMaterial)
			float4 _Tip;
			float4 _Edge;
			half _Dry;
			half _Glint;
			half _Ambient;
		CBUFFER_END
		#include "GillaCore.hlsl"

		// _Tip / _Edge: object-space end point (xyz) and how far up it is wet (w), set by GillaPickaxe.
		float WetFrom(float4 endPt, float3 pos) {
			float d = distance(pos, endPt.xyz);
			float reach = max(endPt.w, 1e-4);
			return (endPt.w > 0) ? 1.0 - smoothstep(reach * 0.7, reach, d) : 0.0;
		}
		half PickWetness(float3 positionOS) {
			return (half)max(WetFrom(_Tip, positionOS), WetFrom(_Edge, positionOS)) * saturate(1.0h - _Dry);
		}
		half3 PickBase(half wet) {
			return lerp(half3(0.45, 0.45, 0.47), half3(0.22, 0.22, 0.24), wet);
		}

		// Lambert + Blinn-Phong with the wet gloss (specular is not ndl-weighted, as before).
		half3 PickLight(Light l, half3 n, half3 v, half3 baseCol, half gloss, half specAmt) {
			half3 radiance = l.color * (l.distanceAttenuation * l.shadowAttenuation);
			half3 h = SafeNormalize(float3(l.direction) + float3(v));
			return radiance * (baseCol * saturate(dot(n, l.direction)) + specAmt * pow(saturate(dot(n, h)), gloss));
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
				float2 lightmapUV : TEXCOORD1;
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};
			struct Varyings {
				float4 positionCS : SV_POSITION;
				float4 positionWS : TEXCOORD0;  // xyz = position, w = fog factor
				half3 normalWS : TEXCOORD1;
				float3 positionOS : TEXCOORD2;
				GILLA_GI_VARYINGS(3)
				UNITY_VERTEX_INPUT_INSTANCE_ID
				UNITY_VERTEX_OUTPUT_STEREO
			};

			Varyings vert (Attributes v) {
				Varyings o = (Varyings)0;
				UNITY_SETUP_INSTANCE_ID(v);
				UNITY_TRANSFER_INSTANCE_ID(v, o);
				UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
				VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
				o.positionCS = p.positionCS;
				o.positionWS = float4(p.positionWS, ComputeFogFactor(p.positionCS.z));
				o.positionOS = v.positionOS.xyz;
				o.normalWS = TransformObjectToWorldNormal(v.normalOS);
				GILLA_TRANSFER_GI(v.lightmapUV, o.normalWS, o)
				return o;
			}

			half4 frag (Varyings i) : SV_Target {
				UNITY_SETUP_INSTANCE_ID(i);
				UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
				float3 positionWS = i.positionWS.xyz;
				half3 n = normalize(i.normalWS);
				half3 v = GetWorldSpaceNormalizeViewDir(positionWS);

				half wet = PickWetness(i.positionOS);
				half3 baseCol = PickBase(wet);
				half gloss = lerp(16.0h, 128.0h, wet);
				half specAmt = lerp(0.08h, _Glint, wet);

				GillaGI gi = GillaSurfaceGI(GILLA_GI_UV(i), positionWS, n, i.positionCS);
				half3 col = PickLight(gi.mainLight, n, v, baseCol, gloss, specAmt) * gi.directOcclusion;
				GILLA_ADDITIONAL_LIGHTS_BEGIN(positionWS, i.positionCS, gi.shadowMask)
					col += PickLight(light, n, v, baseCol, gloss, specAmt);
				GILLA_ADDITIONAL_LIGHTS_END

				half3 amb = max(gi.bakedGI * gi.ambientOcclusion, _Ambient.xxx);
				col += baseCol * amb;
				col = max(col, baseCol * _Ambient);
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
			#include "GillaMeta.hlsl"
			half4 frag(GillaMetaVaryings i) : SV_Target {
				return GillaMetaOutput(i, PickBase(PickWetness(i.positionOS)), 0);
			}
			ENDHLSL
		}
	}
	FallBack Off
}
