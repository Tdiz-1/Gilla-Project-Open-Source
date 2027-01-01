// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Gilla/MenuRainbow: a self-lit menu board (the TELEPORT MENU stand's picture) whose light parts run
// with a rainbow that scrolls across it, the way the stand's TELEPORT / GO ANYWHERE signs do
// (GillaRainbowText). The picture's brightness keeps its letters and boxes; its hue is the rainbow's.
// Its dark parts get a faint wash of the same rainbow so they aren't pure black.
Shader "Gilla/MenuRainbow" {
	Properties {
		[MainTexture] _BaseMap ("Picture", 2D) = "white" {}
		_Speed ("Cycles a Second", Range(0, 2)) = 0.25
		_Spread ("Rainbows Across", Range(0, 3)) = 1.2
		_Saturation ("Saturation", Range(0, 1)) = 0.85
		_Bright ("Brightness", Range(0.5, 2)) = 1.15
		_Wash ("The Wash Over Its Dark", Range(0, 0.5)) = 0.1
	}
	SubShader {
		Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }

		HLSLINCLUDE
		#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
		CBUFFER_START(UnityPerMaterial)
			float4 _BaseMap_ST;
			float _Speed;
			float _Spread;
			half _Saturation;
			half _Bright;
			half _Wash;
		CBUFFER_END
		TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
		#include "GillaCore.hlsl"

		// A fully saturated hue (0-1 round the wheel), eased toward white by the saturation.
		half3 RainbowAt(float hue)
		{
			float3 k = saturate(abs(frac(hue + float3(0.0, 2.0 / 3.0, 1.0 / 3.0)) * 6.0 - 3.0) - 1.0);
			return lerp(half3(1.0h, 1.0h, 1.0h), (half3)k, _Saturation);
		}

		// The picture's brightness in the rainbow's colour, its dark washed with a little of it.
		half3 MenuColour(half3 tex, half3 rainbow)
		{
			half lum = dot(tex, half3(0.299h, 0.587h, 0.114h));
			return rainbow * (lum * _Bright + _Wash * (1.0h - lum));
		}
		ENDHLSL

		// Self-lit sign: the same colour whatever light falls on it, so no lightmap / probe sampling.
		Pass {
			Name "Unlit"
			Tags { "LightMode"="UniversalForward" }
			Cull Back
			ZWrite On
			Blend Off

			HLSLPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#pragma multi_compile_instancing
			#pragma multi_compile_fog

			struct Attributes {
				float4 positionOS : POSITION;
				float2 uv : TEXCOORD0;
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};

			struct Varyings {
				float4 positionCS : SV_POSITION;
				float3 uvPhase : TEXCOORD0;   // xy = picture uv, z = where the rainbow is along it this moment
				half fog : TEXCOORD1;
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
				o.uvPhase.xy = TRANSFORM_TEX(v.uv, _BaseMap);
				// frac() keeps the phase small, so the scroll stays smooth however long the game runs
				o.uvPhase.z = frac(_Time.y * _Speed);
				o.fog = ComputeFogFactor(p.positionCS.z);
				return o;
			}

			half4 frag (Varyings i) : SV_Target {
				UNITY_SETUP_INSTANCE_ID(i);
				UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
				half3 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uvPhase.xy).rgb;
				// across the picture (its uv), bent a little with the height so the bands lean
				float along = i.uvPhase.x * _Spread + i.uvPhase.y * 0.15 * _Spread;
				half3 col = MenuColour(tex, RainbowAt(along - i.uvPhase.z));
				col = MixFog(col, i.fog);
				return half4(col, 1.0h);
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

		// Lightmapper: glows its picture's brightness in white (the rainbow averages out to grey-white).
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
				half3 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb;
				half3 grey = lerp(half3(1.0h, 1.0h, 1.0h), half3(0.5h, 0.5h, 0.5h), _Saturation);
				return GillaMetaOutput(i, tex * grey, MenuColour(tex, grey));
			}
			ENDHLSL
		}
	}
	FallBack Off
}
