// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

Shader "Gilla/Void" {
	Properties {
		[MainColor] _FogColor ("Fog Colour (far away)", Color) = (0.92, 0.93, 0.95, 1)
		_NearColor ("Fog Colour (up close)", Color) = (0.62, 0.64, 0.68, 1)
		_FogStart ("Fog Starts Thickening (metres)", Float) = 0
		_FogEnd ("Fully White At (metres)", Float) = 14
		[Header(Drifting Mist)]
		_MistStrength ("Mist Strength", Range(0, 0.5)) = 0.1
		_MistScale ("Mist Size (repeats per metre)", Float) = 0.18
		_MistSpeed ("Mist Drift Speed", Float) = 0.25
		[Header(Baked Lighting)]
		_BakeBounce ("Light It Bounces Back In Bakes", Range(0, 1)) = 0.5
	}
	SubShader {
		Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }

		HLSLINCLUDE
		#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
		CBUFFER_START(UnityPerMaterial)
			half4 _FogColor;
			half4 _NearColor;
			float _FogStart;
			float _FogEnd;
			half _MistStrength;
			float _MistScale;
			float _MistSpeed;
			half _BakeBounce;
		CBUFFER_END
		#include "GillaCore.hlsl"
		ENDHLSL

		// The pit "void": a white fog you look down into instead of a black hole. It is unlit on
		// purpose (fog glows the same everywhere) and ignores scene fog, which is dark grey here.
		Pass {
			Name "Void"
			Tags { "LightMode"="UniversalForward" }
			ZWrite On
			Cull Back

			HLSLPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#pragma multi_compile_instancing

			struct Attributes {
				float4 positionOS : POSITION;
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};

			struct Varyings {
				float4 positionCS : SV_POSITION;
				float4 mistUV : TEXCOORD0;   // xy, zw = two mist layers drifting different ways
				half fog : TEXCOORD1;        // 0 = up close, 1 = fully white
				UNITY_VERTEX_INPUT_INSTANCE_ID
				UNITY_VERTEX_OUTPUT_STEREO
			};

			// Cheap smooth value noise (no texture needed).
			float Hash(float2 p) {
				p = frac(p * float2(0.1031, 0.1030));
				p += dot(p, p.yx + 33.33);
				return frac((p.x + p.y) * p.x);
			}
			half Noise(float2 p) {
				float2 i = floor(p);
				float2 f = frac(p);
				float2 u = f * f * (3.0 - 2.0 * f);
				return (half)lerp(lerp(Hash(i), Hash(i + float2(1, 0)), u.x),
				                  lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), u.x), u.y);
			}

			Varyings vert(Attributes v) {
				Varyings o = (Varyings)0;
				UNITY_SETUP_INSTANCE_ID(v);
				UNITY_TRANSFER_INSTANCE_ID(v, o);
				UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
				float3 positionWS = TransformObjectToWorld(v.positionOS.xyz);
				o.positionCS = TransformWorldToHClip(positionWS);

				// Distance fog from the eye, worked out per vertex (the void meshes are simple).
				float dist = length(GetCameraPositionWS() - positionWS);
				o.fog = (half)saturate((dist - _FogStart) / max(_FogEnd - _FogStart, 0.01));

				// Wrap time so the drift stays smooth in long sessions.
				float t = frac(_Time.y * _MistSpeed / 64.0) * 64.0;
				float2 p = positionWS.xz * _MistScale;
				o.mistUV.xy = p + float2(t, t * 0.6);
				o.mistUV.zw = p * 2.3 + float2(-t * 0.7, t * 0.9) + 17.0;
				return o;
			}

			half4 frag(Varyings i) : SV_Target {
				UNITY_SETUP_INSTANCE_ID(i);
				UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
				half mist = Noise(i.mistUV.xy) * 0.65h + Noise(i.mistUV.zw) * 0.35h;   // 0..1
				half3 col = lerp(_NearColor.rgb, _FogColor.rgb, i.fog);
				col *= 1.0h + (mist - 0.5h) * 2.0h * _MistStrength;
				return half4(col, 1);
			}
			ENDHLSL
		}

		// Still solid as far as light is concerned (the scene objects cast two-sided shadows and
		// are static), so realtime shadows match the baked ones.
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

		// Lightmapper: the fog is pale, so it bounces some light back up the pit walls
		// (set "Light It Bounces Back In Bakes" to 0 for the old fully-absorbing void).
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
				return GillaMetaOutput(i, _FogColor.rgb * _BakeBounce, 0);
			}
			ENDHLSL
		}
	}
	FallBack Off
}
