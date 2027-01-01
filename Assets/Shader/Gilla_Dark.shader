// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

Shader "Gilla/Dark" {
	// The dark rounds: GillaDarkness puts a small sphere round the camera with this shader and sets
	// _Dark / _Beam. Everything goes dark except a flashlight cone straight ahead.
	// Stereo: the cone is measured per eye from that eye's own view direction, so its edge sits at
	// infinity in both eyes (like a vignette) and never swims with the eye offset.
	Properties {
		_Dark ("How much light's left", Range(0, 1)) = 0.2
		_Beam ("The flashlight's cone: 0 off, 1 on", Range(0, 1)) = 1
		_Inner ("Fully lit within this (cosine of its angle)", Range(0, 1)) = 0.96
		_Outer ("No light past this (cosine of its angle)", Range(0, 1)) = 0.84
	}
	SubShader {
		Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Overlay" "IgnoreProjector"="True" }

		HLSLINCLUDE
		#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
		CBUFFER_START(UnityPerMaterial)
			float _Dark;
			float _Beam;
			float _Inner;
			float _Outer;
		CBUFFER_END
		ENDHLSL

		Pass {
			Name "Darkness"
			Tags { "LightMode"="UniversalForward" }
			Blend SrcAlpha OneMinusSrcAlpha
			ZWrite Off
			ZTest Always
			Cull Off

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
				float3 dirVS : TEXCOORD0;   // this eye's view ray in its own view space (unnormalised)
				UNITY_VERTEX_INPUT_INSTANCE_ID
				UNITY_VERTEX_OUTPUT_STEREO
			};

			Varyings vert (Attributes v) {
				Varyings o = (Varyings)0;
				UNITY_SETUP_INSTANCE_ID(v);
				UNITY_TRANSFER_INSTANCE_ID(v, o);
				UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
				float3 positionWS = TransformObjectToWorld(v.positionOS.xyz);
				o.positionCS = TransformWorldToHClip(positionWS);
				o.dirVS = mul((float3x3)UNITY_MATRIX_V, positionWS - GetCameraPositionWS());
				return o;
			}

			half4 frag (Varyings i) : SV_Target {
				UNITY_SETUP_INSTANCE_ID(i);
				UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
				// cosine of the angle between the pixel's ray and straight ahead (view -Z)
				float c = -i.dirVS.z * rsqrt(max(dot(i.dirVS, i.dirVS), 1e-12));
				float lo = min(_Outer, _Inner - 0.0001);
				float cone = smoothstep(lo, _Inner, c) * _Beam;
				half alpha = (half)saturate((1.0 - _Dark) * (1.0 - cone));
				return half4(0.0h, 0.0h, 0.0h, alpha);
			}
			ENDHLSL
		}
	}
	FallBack Off
}
