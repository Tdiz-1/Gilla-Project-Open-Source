// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

Shader "Gilla/LivScreen" {
	// The LIV camera's own screen (GillaLivCamera / GillaLivCameraRemote put it on the body's
	// screen material slot and drive it with a MaterialPropertyBlock):
	//   _BaseMap    the page the script draws (menus, text). Its alpha is how solid the page is:
	//               where it is see-through you look at the picture, or at black off the picture.
	//   _Preview    what the lens sees (the LIV render texture),
	//   _PreviewBox where the picture sits in the screen's UVs (x0, y0, x1, y1),
	//   _PreviewOn  1 while the picture is live,
	//   _BaseColor  brightness of the whole screen.
	// Self-lit: a screen shows the same whatever light falls on it.
	Properties {
		_BaseMap ("Page (alpha: see-through to the picture)", 2D) = "black" {}
		_Preview ("What the lens sees (LIV's)", 2D) = "black" {}
		_PreviewBox ("The picture's box in the screen's UVs (x0, y0, x1, y1)", Vector) = (0,0,1,1)
		_PreviewOn ("Picture on", Float) = 0
		_BaseColor ("Brightness", Vector) = (1.25,1.25,1.25,1)
	}
	SubShader {
		Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }

		HLSLINCLUDE
		#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
		CBUFFER_START(UnityPerMaterial)
			float4 _BaseMap_ST;
			float4 _Preview_ST;
			float4 _PreviewBox;
			half _PreviewOn;
			half4 _BaseColor;
		CBUFFER_END
		TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
		TEXTURE2D(_Preview); SAMPLER(sampler_Preview);
		#include "GillaCore.hlsl"

		// Page over picture. uv is the raw mesh uv (the box is given in it).
		half3 LivScreenColour(float2 uv)
		{
			half4 page = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, TRANSFORM_TEX(uv, _BaseMap));

			// The picture fills the box: (uv - min) / (max - min). Sampled every pixel (no
			// divergent branch, mip selection stays smooth) and masked out off the box.
			float2 boxMin = _PreviewBox.xy;
			float2 boxSize = _PreviewBox.zw - _PreviewBox.xy;
			float2 boxSafe = float2(abs(boxSize.x) > 1e-5 ? boxSize.x : 1e-5, abs(boxSize.y) > 1e-5 ? boxSize.y : 1e-5);
			float2 puv = (uv - boxMin) / boxSafe;
			half3 picture = SAMPLE_TEXTURE2D(_Preview, sampler_Preview, TRANSFORM_TEX(saturate(puv), _Preview)).rgb;
			float2 inside2 = step(0.0, puv) * step(puv, 1.0);
			half inBox = half(inside2.x * inside2.y) * (_PreviewOn > 0.5h ? 1.0h : 0.0h);

			half3 col = lerp(picture * inBox, page.rgb, saturate(page.a));
			return col * _BaseColor.rgb;
		}
		ENDHLSL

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
				float3 uvFog : TEXCOORD0;   // xy = raw uv, z = fog
				UNITY_VERTEX_INPUT_INSTANCE_ID
				UNITY_VERTEX_OUTPUT_STEREO
			};

			Varyings vert(Attributes IN) {
				Varyings OUT = (Varyings)0;
				UNITY_SETUP_INSTANCE_ID(IN);
				UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
				UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
				OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
				OUT.uvFog = float3(IN.uv, ComputeFogFactor(OUT.positionCS.z));
				return OUT;
			}

			half4 frag(Varyings IN) : SV_Target {
				UNITY_SETUP_INSTANCE_ID(IN);
				UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);
				half3 col = LivScreenColour(IN.uvFog.xy);
				col = MixFog(col, IN.uvFog.z);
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

		// A screen lights its surroundings with the page it shows (the live picture is runtime only).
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
				half4 page = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, TRANSFORM_TEX(i.rawUV, _BaseMap));
				half3 emission = page.rgb * saturate(page.a) * _BaseColor.rgb;
				return GillaMetaOutput(i, half3(0.04h, 0.04h, 0.04h), emission);
			}
			ENDHLSL
		}
	}
	FallBack Off
}
