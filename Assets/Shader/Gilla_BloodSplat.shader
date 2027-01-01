// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the shipped build's compiled Gilla/BloodSplat.
// Blood on floors, walls and fur (GillaSplatter's 160-quad mesh, GillaBloodied's copies). It is unlit:
// GillaSplatter samples the light where a splat lands and bakes it into the vertex colour, and the alpha
// fades the splat out. Copies on bodies (_Probes on) light themselves from their own light probes instead.
// Cut out, not blended: the texture's alpha is clipped at 0.5, and the fade is a 4x4 ordered dither
// (in 2x2-pixel blocks), so it sorts like an opaque surface and never needs depth sorting.
Shader "Gilla/BloodSplat" {
	Properties {
		_BaseMap ("Splats", 2D) = "white" {}
		_Probes ("Lit By Its Own Light Probes", Range(0, 1)) = 0
		_Ambient ("Never Darker Than", Range(0, 1)) = 0.12
	}
	SubShader {
		Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="TransparentCutout" "Queue"="AlphaTest+50" "IgnoreProjector"="True" }

		HLSLINCLUDE
		#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
		CBUFFER_START(UnityPerMaterial)
			float4 _BaseMap_ST;   // in the build's buffer, but the splats use their uvs as they are
			float _Probes;
			float _Ambient;
		CBUFFER_END
		TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
		ENDHLSL

		// Decal-style: no depth write, pulled towards the camera so it wins over what it lies on.
		// Transparent world FX, so no shadow / depth / Meta passes (the build has none).
		Pass {
			Name "Splat"
			Tags { "LightMode"="UniversalForward" }
			Blend One Zero
			ZWrite Off
			ZTest LEqual
			Cull Back
			Offset -2, -2

			HLSLPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#pragma multi_compile_fog
			#pragma multi_compile_instancing
			#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"   // SampleSH

			struct Attributes {
				float4 positionOS : POSITION;
				float3 normalOS : NORMAL;
				float2 uv : TEXCOORD0;
				half4 color : COLOR;            // rgb = the light where it landed, a = how faded
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};

			struct Varyings {
				float4 positionCS : SV_POSITION;
				float2 uv : TEXCOORD0;
				float fogFactor : TEXCOORD1;
				half4 color : COLOR;            // rgb = light, a = fade
				UNITY_VERTEX_INPUT_INSTANCE_ID
				UNITY_VERTEX_OUTPUT_STEREO
			};

			Varyings vert(Attributes IN) {
				Varyings OUT = (Varyings)0;
				UNITY_SETUP_INSTANCE_ID(IN);
				UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
				UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
				VertexPositionInputs p = GetVertexPositionInputs(IN.positionOS.xyz);
				OUT.positionCS = p.positionCS;
				OUT.uv = IN.uv;
				OUT.fogFactor = ComputeFogFactor(p.positionCS.z);

				// A copy on someone's fur is lit by the probes along its own normal (per vertex:
				// probes are low frequency), never darker than _Ambient. _Probes is used as a switch.
				half3 probes = max(SampleSH(TransformObjectToWorldNormal(IN.normalOS)), (half)_Ambient);
				OUT.color.rgb = _Probes > 0.5 ? probes : IN.color.rgb;
				OUT.color.a = IN.color.a;
				return OUT;
			}

			// 4x4 Bayer threshold, (index + 0.5) / 16, built from the bits of x and y.
			half Bayer4(uint2 p) {
				uint xy = p.x ^ p.y;
				uint index = ((xy & 1u) << 3) | ((p.y & 1u) << 2) | (xy & 2u) | ((p.y >> 1) & 1u);
				return (index + 0.5h) * (1.0h / 16.0h);
			}

			half4 frag(Varyings IN) : SV_Target {
				UNITY_SETUP_INSTANCE_ID(IN);
				UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);
				half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);
				clip(tex.a - 0.5h);
				// fade out by dithering in 2x2-pixel blocks
				clip(IN.color.a - Bayer4((uint2)floor(IN.positionCS.xy * 0.5)) - 0.001h);
				half3 col = MixFog(tex.rgb * IN.color.rgb, IN.fogFactor);
				return half4(col, 1);
			}
			ENDHLSL
		}
	}
	FallBack Off
}
