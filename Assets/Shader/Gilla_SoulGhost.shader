// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

Shader "Gilla/SoulGhost" {
	// The soul pulled out by the Soul Scythe: dark middle, glowing rim, slow bands rising. Additive
	// with alpha (SoulGhost fades it through _Alpha in a MaterialPropertyBlock).
	// No Meta pass: a short-lived effect on a moving body, never static scene geometry.
	Properties {
		_Color ("Glow", Vector) = (0.6,0.35,1,1)
		_Core ("Middle", Vector) = (0.12,0.06,0.25,1)
		_RimPower ("Rim Tightness", Range(0.5, 8)) = 2
		_Bands ("Bands per Metre", Float) = 14
		_Alpha ("Fade", Range(0, 1)) = 1
	}
	SubShader {
		Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }

		HLSLINCLUDE
		#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
		CBUFFER_START(UnityPerMaterial)
			half4 _Color;
			half4 _Core;
			half _RimPower;
			float _Bands;
			half _Alpha;
		CBUFFER_END
		ENDHLSL

		Pass {
			Name "SoulGhost"
			Tags { "LightMode"="UniversalForward" }
			Blend SrcAlpha One
			ZWrite Off
			Cull Back

			HLSLPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#pragma multi_compile_instancing
			#pragma multi_compile_fog

			struct Attributes {
				float4 positionOS : POSITION;
				float3 normalOS : NORMAL;
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};

			struct Varyings {
				float4 positionCS : SV_POSITION;
				float3 viewWS : TEXCOORD0;     // towards this eye, unnormalised
				half3 normalWS : TEXCOORD1;
				float2 bandFog : TEXCOORD2;    // x = band phase, y = fog factor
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
				o.viewWS = GetCameraPositionWS() - p.positionWS;
				o.normalWS = TransformObjectToWorldNormal(v.normalOS);
				// Bands rise two a second; time is wrapped so sin() keeps its precision in long sessions.
				o.bandFog.x = p.positionWS.y * _Bands - frac(_Time.y * 2.0);
				o.bandFog.y = ComputeFogFactor(p.positionCS.z);
				return o;
			}

			half4 frag(Varyings i) : SV_Target {
				UNITY_SETUP_INSTANCE_ID(i);
				UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
				half3 n = normalize(i.normalWS);
				half3 vd = (half3)normalize(i.viewWS);
				half ndv = saturate(abs(dot(n, vd)));
				half rim = pow(1.0h - ndv, _RimPower);

				half band = (half)(0.5 + 0.5 * sin(i.bandFog.x * TWO_PI));
				band = lerp(0.65h, 1.0h, band);

				half3 col = lerp(_Core.rgb, _Color.rgb, rim) * band;
				half a = saturate(lerp(0.25h, 1.0h, rim) * band * _Color.a) * _Alpha;
				col = MixFogColor(col, half3(0, 0, 0), (half)i.bandFog.y);
				return half4(col, a);
			}
			ENDHLSL
		}
	}
	FallBack Off
}
