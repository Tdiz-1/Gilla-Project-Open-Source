// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Falling snow with no particle system: a static mesh of camera facing flakes, animated entirely in the
// vertex shader. Every vertex carries its flake's whole life, so nothing on the CPU updates:
//   POSITION.xyz   where the flake starts (object space)
//   TEXCOORD0      xyz = start velocity, w = flake size
//   TEXCOORD1      xyz = acceleration, w = spin angle at birth (each corner of a quad is 90 degrees apart)
//   TEXCOORD2      xyz = change of acceleration (drift), w = spin speed
//   TEXCOORD3      x = lives per second, y = phase offset, z = life length scale
//   COLOR          xy = flake uv, z = fade in time, w = fade out time (as shares of a life)
// Unlit, alpha tested, no shadows. DisableBatching keeps the object space path intact.
Shader "Gilla/Snowfall" {
	Properties {
		_BaseMap ("Flake", 2D) = "white" {}
		_BaseColor ("Colour", Color) = (0.95,0.97,1,1)
		_Cutoff ("Cutoff", Range(0, 1)) = 0.5
	}
	SubShader {
		Tags { "RenderType"="TransparentCutout" "RenderPipeline"="UniversalPipeline" "Queue"="AlphaTest" "IgnoreProjector"="True" "DisableBatching"="True" }

		HLSLINCLUDE
		#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
		CBUFFER_START(UnityPerMaterial)
			half4 _BaseColor;
			half _Cutoff;
		CBUFFER_END
		TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
		ENDHLSL

		Pass {
			Name "Snowfall"
			Tags { "LightMode"="UniversalForward" }
			Cull Off ZWrite On ZTest LEqual

			HLSLPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#pragma multi_compile_fog
			#pragma multi_compile_instancing

			struct Attributes {
				float4 positionOS : POSITION;
				float4 velocity : TEXCOORD0;    // xyz = start velocity, w = size
				float4 accel : TEXCOORD1;       // xyz = acceleration, w = start angle
				float4 jerk : TEXCOORD2;        // xyz = drift, w = spin speed
				float4 life : TEXCOORD3;        // x = rate, y = phase, z = life scale
				float4 color : COLOR;           // xy = uv, z = fade in, w = fade out
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};
			struct Varyings {
				float4 positionCS : SV_POSITION;
				half2 uv : TEXCOORD0;
				float fogFactor : TEXCOORD1;
				UNITY_VERTEX_INPUT_INSTANCE_ID
				UNITY_VERTEX_OUTPUT_STEREO
			};

			Varyings vert (Attributes v) {
				Varyings o = (Varyings)0;
				UNITY_SETUP_INSTANCE_ID(v);
				UNITY_TRANSFER_INSTANCE_ID(v, o);
				UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

				// Age along this life, 0 at birth and 1 at death (above 1 = waiting to be reborn).
				float age = frac(_Time.y * v.life.x - v.life.y) * v.life.z;
				float fade = saturate(age / v.color.z) * saturate((1.0 - age) / v.color.w);
				float size = (age <= 1.0 ? fade : 0.0) * v.velocity.w;

				// Path and spin are polynomials of age: p + a*(v + a*(acc + a*drift)).
				float4 accel = v.accel + age * v.jerk;
				float3 velocity = v.velocity.xyz + age * accel.xyz;
				float angle = accel.w;
				float3 positionWS = TransformObjectToWorld(v.positionOS.xyz + age * velocity);

				// Billboard: push the corner out in the camera's plane.
				float s, c;
				sincos(angle, s, c);
				float3 cornerWS = c * UNITY_MATRIX_V[0].xyz + s * UNITY_MATRIX_V[1].xyz;
				positionWS += cornerWS * size;

				o.positionCS = TransformWorldToHClip(positionWS);
				o.uv = v.color.xy;
				o.fogFactor = ComputeFogFactor(o.positionCS.z);
				return o;
			}

			half4 frag (Varyings i) : SV_Target {
				UNITY_SETUP_INSTANCE_ID(i);
				UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
				half4 flake = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
				clip(flake.a * _BaseColor.a - _Cutoff);
				half3 col = flake.rgb * _BaseColor.rgb;
				col = MixFog(col, i.fogFactor);
				return half4(col, 1.0h);
			}
			ENDHLSL
		}
	}
	FallBack Off
}
