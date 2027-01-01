// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

Shader "Gilla/GoreSpray" {
	Properties {
	}
	SubShader {
		Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }

		// A punch's blood droplets: soft round blobs, coloured by the vertex colour. Short-lived
		// transparent FX, so no depth, shadow or Meta passes.
		Pass {
			Name "GoreSpray"
			Tags { "LightMode"="UniversalForward" }
			Blend SrcAlpha OneMinusSrcAlpha
			ZWrite Off
			Cull Off

			HLSLPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#pragma multi_compile_instancing
			#pragma multi_compile_fog
			#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

			CBUFFER_START(UnityPerMaterial)
			CBUFFER_END

			struct Attributes {
				float4 positionOS : POSITION;
				float2 uv : TEXCOORD0;
				half4 color : COLOR;
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};

			struct Varyings {
				float4 positionCS : SV_POSITION;
				float3 discFog : TEXCOORD0;   // xy = position on the disc (-1..1), z = fog
				half4 color : TEXCOORD1;
				UNITY_VERTEX_INPUT_INSTANCE_ID
				UNITY_VERTEX_OUTPUT_STEREO
			};

			Varyings vert(Attributes v) {
				Varyings o = (Varyings)0;
				UNITY_SETUP_INSTANCE_ID(v);
				UNITY_TRANSFER_INSTANCE_ID(v, o);
				UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
				o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
				o.discFog.xy = v.uv * 2.0 - 1.0;
				o.discFog.z = ComputeFogFactor(o.positionCS.z);
				o.color = v.color;
				return o;
			}

			half4 frag(Varyings i) : SV_Target {
				UNITY_SETUP_INSTANCE_ID(i);
				UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
				half d = half(length(i.discFog.xy));
				half mask = 1.0h - smoothstep(0.4h, 1.0h, d);
				// darker towards the rim: 0.6 + 0.4 * (1 - d)
				half3 col = half3(0.34h, 0.015h, 0.015h) * (1.0h - 0.4h * d) * i.color.rgb;   // a little darker (Christmas update)
				col = MixFog(col, i.discFog.z);
				return half4(col, mask * i.color.a);
			}
			ENDHLSL
		}
	}
	FallBack Off
}
