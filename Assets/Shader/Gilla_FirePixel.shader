// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Christmas update: the cosy fireplace's pixel-art flames. An 8 x 8 flipbook (frames left to right, top row
// first) played at _Fps, cut out by alpha; self-lit, both sides, no shadows.
Shader "Gilla/FirePixel" {
	Properties {
		_MainTex ("Flipbook (8 x 8 frames, alpha cut)", 2D) = "black" {}
		_Fps ("Frames a second", Float) = 12
		_Cutoff ("Cut-off", Range(0, 1)) = 0.5
	}
	SubShader {
		Tags { "RenderType"="TransparentCutout" "Queue"="AlphaTest" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
		Pass {
			Name "Unlit"
			Tags { "LightMode"="UniversalForward" }
			Cull Off ZWrite On Blend Off
			HLSLPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#pragma multi_compile_instancing
			#pragma multi_compile_fog
			#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
			TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
			CBUFFER_START(UnityPerMaterial)
				float4 _MainTex_ST;
				float _Fps;
				half _Cutoff;
			CBUFFER_END
			struct Attributes {
				float4 positionOS : POSITION;
				float2 uv : TEXCOORD0;
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};
			struct Varyings {
				float4 positionCS : SV_POSITION;
				float3 uvFog : TEXCOORD0;
				float frame : TEXCOORD1;
				UNITY_VERTEX_INPUT_INSTANCE_ID
				UNITY_VERTEX_OUTPUT_STEREO
			};
			Varyings vert(Attributes IN) {
				Varyings OUT = (Varyings)0;
				UNITY_SETUP_INSTANCE_ID(IN);
				UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
				UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
				OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
				OUT.uvFog.xy = TRANSFORM_TEX(IN.uv, _MainTex);
				OUT.uvFog.z = ComputeFogFactor(OUT.positionCS.z);
				// each fire a little out of step with the next (from where it stands)
				float3 at = TransformObjectToWorld(float3(0, 0, 0));
				float phase = frac(sin(dot(at, float3(12.9898, 78.233, 37.719))) * 43758.5453) * 64.0;
				OUT.frame = floor(fmod(_Time.y * _Fps + phase, 64.0));
				return OUT;
			}
			half4 frag(Varyings IN) : SV_Target {
				UNITY_SETUP_INSTANCE_ID(IN);
				UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);
				float f = IN.frame;
				float col = fmod(f, 8.0);
				float row = 7.0 - floor(f / 8.0);
				float2 uv = (frac(IN.uvFog.xy) + float2(col, row)) / 8.0;
				half4 c = SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, uv, 0);
				clip(c.a - _Cutoff);
				half3 rgb = MixFog(c.rgb, IN.uvFog.z);
				return half4(rgb, 1.0h);
			}
			ENDHLSL
		}
	}
	FallBack Off
}
