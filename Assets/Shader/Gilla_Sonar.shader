// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

Shader "Gilla/Sonar" {
	// A body seen through the walls (GillaSonar copies the skinned mesh and sets _Color / _Fade per
	// body through a MaterialPropertyBlock): rim glow plus scan bands rising. Additive with alpha,
	// drawn over everything (ZTest Always). No fog: it is meant to read at any distance.
	// No Meta pass: a runtime x-ray of moving players, never static scene geometry.
	Properties {
		_Color ("Colour", Vector) = (0.35,0.95,1,1)
		_Fade ("How Much of It Shows", Range(0, 1)) = 1
		_BandSpacing ("Scan Bands Apart (m)", Float) = 0.18
		_BandSpeed ("Scan Bands Rise (m/s)", Float) = 0.9
	}
	SubShader {
		Tags { "RenderType"="Transparent" "Queue"="Transparent+50" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }

		HLSLINCLUDE
		#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
		CBUFFER_START(UnityPerMaterial)
			half4 _Color;
			half _Fade;
			float _BandSpacing;
			float _BandSpeed;
		CBUFFER_END
		ENDHLSL

		Pass {
			Name "Sonar"
			Tags { "LightMode"="UniversalForward" }
			Blend SrcAlpha One
			ZWrite Off
			ZTest Always
			Cull Back

			HLSLPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#pragma multi_compile_instancing

			struct Attributes {
				float4 positionOS : POSITION;
				float3 normalOS : NORMAL;
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};

			struct Varyings {
				float4 positionCS : SV_POSITION;
				float4 viewPhase : TEXCOORD0;   // xyz = towards this eye (unnormalised), w = band phase
				half3 normalWS : TEXCOORD1;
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
				o.viewPhase.xyz = GetCameraPositionWS() - p.positionWS;
				// frac((y - t * speed) / spacing), with time wrapped so it keeps its precision.
				float invSpacing = 1.0 / max(_BandSpacing, 0.001);
				o.viewPhase.w = p.positionWS.y * invSpacing - frac(_Time.y * _BandSpeed * invSpacing);
				o.normalWS = TransformObjectToWorldNormal(v.normalOS);
				return o;
			}

			half4 frag(Varyings i) : SV_Target {
				UNITY_SETUP_INSTANCE_ID(i);
				UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
				half3 n = normalize(i.normalWS);
				half3 vd = (half3)normalize(i.viewPhase.xyz);
				half rim = 1.0h - saturate(abs(dot(n, vd)));
				rim *= rim;
				half ph = (half)frac(i.viewPhase.w);
				half band = smoothstep(0.75h, 1.0h, ph) + smoothstep(0.15h, 0.0h, ph) * 0.5h;
				half a = saturate(0.15h + rim * 0.85h + band * 0.5h) * (_Color.a * _Fade);
				return half4(_Color.rgb * (1.0h + band), a);
			}
			ENDHLSL
		}
	}
	FallBack Off
}
