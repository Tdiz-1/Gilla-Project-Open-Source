// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

Shader "Gilla/Fade" {
	// The server panel's screen and body (Gilla_PanelFade): drawn unlit from its texture and colour, and burnt
	// away in blotches as _PanelFade goes 0 -> 1 (GillaServerPanel sets it per renderer while the panel shows or
	// hides), a glowing rim along the edge that's going. The blotches are in world space (_Grain metres), so a
	// panel and its stand burn as one piece.
	Properties {
		_BaseMap ("Texture", 2D) = "white" {}
		_BaseColor ("Colour", Vector) = (1,1,1,1)
		_PanelFade ("Gone (0 all there, 1 gone)", Range(0, 1)) = 0
		_EdgeColor ("Edge Glow", Vector) = (2.6,0.3,0.16,1)
		_EdgeWidth ("Edge Width", Range(0.01, 0.3)) = 0.09
		_Grain ("Blotch Size (m)", Float) = 0.07
	}
	SubShader {
		Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="TransparentCutout" "Queue"="AlphaTest" }

		HLSLINCLUDE
		#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
		TEXTURE2D(_BaseMap);
		SAMPLER(sampler_BaseMap);
		CBUFFER_START(UnityPerMaterial)
			float4 _BaseMap_ST;
			half4 _BaseColor;
			half _PanelFade;
			half4 _EdgeColor;
			half _EdgeWidth;
			float _Grain;
		CBUFFER_END

		// value noise in 3D, two octaves: soft blotches about _Grain across
		float Hash3(float3 p)
		{
			p = frac(p * 0.1031);
			p += dot(p, p.yzx + 33.33);
			return frac((p.x + p.y) * p.z);
		}

		float Noise3(float3 p)
		{
			float3 i = floor(p);
			float3 f = frac(p);
			f = f * f * (3.0 - 2.0 * f);
			float n000 = Hash3(i);
			float n100 = Hash3(i + float3(1, 0, 0));
			float n010 = Hash3(i + float3(0, 1, 0));
			float n110 = Hash3(i + float3(1, 1, 0));
			float n001 = Hash3(i + float3(0, 0, 1));
			float n101 = Hash3(i + float3(1, 0, 1));
			float n011 = Hash3(i + float3(0, 1, 1));
			float n111 = Hash3(i + float3(1, 1, 1));
			float x00 = lerp(n000, n100, f.x);
			float x10 = lerp(n010, n110, f.x);
			float x01 = lerp(n001, n101, f.x);
			float x11 = lerp(n011, n111, f.x);
			return lerp(lerp(x00, x10, f.y), lerp(x01, x11, f.y), f.z);
		}

		float Blotches(float3 positionWS)
		{
			float3 p = positionWS / max(_Grain, 0.005);
			return Noise3(p) * 0.65 + Noise3(p * 2.7 + 17.3) * 0.35;
		}
		ENDHLSL

		Pass {
			Name "Fade"
			Tags { "LightMode"="UniversalForward" }
			Cull Back
			ZWrite On

			HLSLPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#pragma multi_compile_instancing

			struct Attributes {
				float4 positionOS : POSITION;
				float2 uv : TEXCOORD0;
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};

			struct Varyings {
				float4 positionCS : SV_POSITION;
				float2 uv : TEXCOORD0;
				float3 positionWS : TEXCOORD1;
				UNITY_VERTEX_INPUT_INSTANCE_ID
				UNITY_VERTEX_OUTPUT_STEREO
			};

			Varyings vert (Attributes v) {
				Varyings o = (Varyings)0;
				UNITY_SETUP_INSTANCE_ID(v);
				UNITY_TRANSFER_INSTANCE_ID(v, o);
				UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
				o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
				o.positionCS = TransformWorldToHClip(o.positionWS);
				o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
				return o;
			}

			half4 frag (Varyings i) : SV_Target {
				UNITY_SETUP_INSTANCE_ID(i);
				UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
				half4 col = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv) * _BaseColor;
				if (_PanelFade <= 0.0h) return half4(col.rgb, 1.0h);
				// a blotch value under the fade line is gone; just above it glows
				float n = Blotches(i.positionWS);
				float cut = _PanelFade * (1.0 + _EdgeWidth) - _EdgeWidth * 0.5;
				clip(n - cut);
				half rim = (half)(1.0 - saturate((n - cut) / max(_EdgeWidth, 0.001)));
				col.rgb = lerp(col.rgb, _EdgeColor.rgb, rim * rim);
				return half4(col.rgb, 1.0h);
			}
			ENDHLSL
		}

		Pass {
			Name "DepthOnly"
			Tags { "LightMode"="DepthOnly" }
			ZWrite On
			ColorMask R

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
				float3 positionWS : TEXCOORD0;
				UNITY_VERTEX_INPUT_INSTANCE_ID
				UNITY_VERTEX_OUTPUT_STEREO
			};

			Varyings vert (Attributes v) {
				Varyings o = (Varyings)0;
				UNITY_SETUP_INSTANCE_ID(v);
				UNITY_TRANSFER_INSTANCE_ID(v, o);
				UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
				o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
				o.positionCS = TransformWorldToHClip(o.positionWS);
				return o;
			}

			half4 frag (Varyings i) : SV_Target {
				UNITY_SETUP_INSTANCE_ID(i);
				UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
				if (_PanelFade > 0.0h)
				{
					float cut = _PanelFade * (1.0 + _EdgeWidth) - _EdgeWidth * 0.5;
					clip(Blotches(i.positionWS) - cut);
				}
				return 0;
			}
			ENDHLSL
		}
	}
	FallBack Off
}
