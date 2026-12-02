Shader "Hidden/Gilla/FurTint" {
	// An ape's fur texture tinted on the GPU (the newer build's ApeColor: its `tinter` material and `fast`
	// render texture, TintFast), in place of rebuilding the 1024 x 1024 texture's pixels on the CPU
	// (ApeColor.Tinted). Drawn with Graphics.Blit(tintTexture, renderTexture, material): _MainTex is the
	// tint texture (fur shading in RGB, where it takes the colour in A), _Fur the fur colour as its sRGB
	// values (set with SetVector, not SetColor). Each texel is the CPU bake's: rgb * lerp(1, fur, a) worked
	// out on the sRGB values, alpha 1. In a linear-colour project, with an sRGB tint texture (as
	// BludApe_Tint_1024 is) and an sRGB render texture (RenderTextureReadWrite.sRGB / Default), what's
	// stored is byte for byte what ApeColor.Tinted makes. Loaded from Resources/shaders/gillafurtint (or
	// Shader.Find("Hidden/Gilla/FurTint")).
	Properties {
		_MainTex ("Tint", 2D) = "white" {}
		_Fur ("Fur (sRGB)", Vector) = (1,1,1,1)
	}
	SubShader {
		Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }

		Pass {
			Name "FurTint"
			ZTest Always ZWrite Off Cull Off Blend Off

			HLSLPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#pragma multi_compile_instancing
			#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
			#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

			CBUFFER_START(UnityPerMaterial)
				float4 _MainTex_ST;
				float4 _Fur;
			CBUFFER_END
			TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);

			struct Attributes {
				float4 positionOS : POSITION;
				float2 uv : TEXCOORD0;
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};
			struct Varyings {
				float4 positionCS : SV_POSITION;
				float2 uv : TEXCOORD0;
				UNITY_VERTEX_OUTPUT_STEREO
			};

			Varyings vert(Attributes v) {
				Varyings o = (Varyings)0;
				UNITY_SETUP_INSTANCE_ID(v);
				UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
				o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
				o.uv = TRANSFORM_TEX(v.uv, _MainTex);
				return o;
			}

			float4 frag(Varyings i) : SV_Target {
				UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
				float4 s = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
				#if defined(UNITY_COLORSPACE_GAMMA)
					float3 c = s.rgb;
				#else
					float3 c = LinearToSRGB(saturate(s.rgb));
				#endif
				// the fur's colour where the mask says, the texture's shading kept (ApeColor.Tinted)
				c *= lerp(float3(1.0, 1.0, 1.0), saturate(_Fur.rgb), saturate(s.a));
				#if !defined(UNITY_COLORSPACE_GAMMA)
					c = SRGBToLinear(c);
				#endif
				return float4(c, 1.0);
			}
			ENDHLSL
		}
	}
	FallBack Off
}
