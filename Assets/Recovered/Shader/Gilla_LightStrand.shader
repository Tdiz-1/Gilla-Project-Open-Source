// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Christmas light strands. One mesh holds both the wire and the bulbs; the vertex colour says which is which:
//   COLOR.a > 0.5  -> bulb. COLOR.r * 255 is the bulb's index along the strand (picks its colour and twinkle phase).
//   COLOR.a <= 0.5 -> wire. COLOR.rgb is the wire's (sRGB) colour, lit by the light probes only.
// Bulbs are unlit and glow: every _Step seconds the whole strand shifts one colour along a six colour palette,
// cross fading over the last _Fade of the step, and each bulb breathes a little on its own.
// All of the colour work happens per vertex; the fragment only adds the round bulb look (white core, deep edges).
Shader "Gilla/LightStrand" {
	Properties {
		_Core ("How White A Bulb's Middle", Range(0, 1)) = 0.3
		_Edge ("How Deep A Bulb's Edges", Range(0, 1)) = 0.7
		[ToggleUI] _Change ("Change Colours", Float) = 1
		_Step ("Seconds A Colour Holds", Float) = 2
		_Fade ("Share Of A Step Fading", Range(0.05, 1)) = 0.2
		_Breathe ("Breathe", Range(0, 0.5)) = 0.14
	}
	SubShader {
		Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

		HLSLINCLUDE
		#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
		#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"     // SampleSH
		#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"           // SRGBToLinear
		CBUFFER_START(UnityPerMaterial)
			half _Core;
			half _Edge;
			float _Change;
			float _Step;
			float _Fade;
			float _Breathe;
		CBUFFER_END
		ENDHLSL

		Pass {
			Name "LightStrand"
			Tags { "LightMode"="UniversalForward" }
			Cull Back ZWrite On ZTest LEqual

			HLSLPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#pragma multi_compile_fog
			#pragma multi_compile_instancing

			// The bulb palette (sRGB): orange, red, green, yellow, blue, purple.
			static const float3 kBulbColours[6] = {
				float3(1.0,  0.5,  0.0),
				float3(1.0,  0.02, 0.02),
				float3(0.02, 1.0,  0.12),
				float3(1.0,  0.92, 0.04),
				float3(0.05, 0.22, 1.0),
				float3(0.86, 0.1,  1.0)
			};

			struct Attributes {
				float4 positionOS : POSITION;
				float3 normalOS : NORMAL;
				float4 color : COLOR;           // rgb = wire colour / r = bulb index, a = bulb flag
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};
			struct Varyings {
				float4 positionCS : SV_POSITION;
				half4 color : TEXCOORD0;        // rgb = bulb glow or lit wire (linear), w = 1 on bulbs
				half3 normalWS : TEXCOORD1;
				float4 viewDirWS : TEXCOORD2;   // xyz = unnormalized view direction, w = fog factor
				UNITY_VERTEX_INPUT_INSTANCE_ID
				UNITY_VERTEX_OUTPUT_STEREO
			};

			// The bulb's glow colour (linear) for this moment.
			float3 BulbColour(uint bulb)
			{
				float t = _Time.y / _Step;
				float stepIndex = floor(t);
				float stepPhase = t - stepIndex;

				// The strand moves one palette slot per step, cross fading over the last _Fade of it.
				uint shift = (uint)(fmod(stepIndex, 6.0) * _Change);
				float fade = smoothstep(1.0 - _Fade, 1.0, stepPhase) * _Change;
				uint slot = shift + bulb;
				float3 colour = lerp(kBulbColours[slot % 6u], kBulbColours[(slot + 1u) % 6u], fade);

				// Breathing: two slow sines per bulb, out of step with its neighbours.
				float2 wave = sin(_Time.yy * float2(1.3, 0.47) + (float)bulb * float2(1.7, 3.91));
				float brightness = (1.0 - _Breathe) + _Breathe * (wave.x * 0.5 * wave.y + 0.5);
				return SRGBToLinear(colour * brightness);
			}

			Varyings vert (Attributes v) {
				Varyings o = (Varyings)0;
				UNITY_SETUP_INSTANCE_ID(v);
				UNITY_TRANSFER_INSTANCE_ID(v, o);
				UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
				VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
				o.positionCS = p.positionCS;
				float3 normalWS = TransformObjectToWorldNormal(v.normalOS);
				o.normalWS = normalWS;
				o.viewDirWS = float4(GetWorldSpaceViewDir(p.positionWS), ComputeFogFactor(p.positionCS.z));

				bool isBulb = v.color.a > 0.5;
				if (isBulb) {
					uint bulb = (uint)(v.color.r * 255.0 + 0.5);
					o.color = half4(BulbColour(bulb), 1.0h);
				} else {
					// Wire: probe light only. Squaring is a cheap sRGB -> linear for the vertex colour.
					o.color = half4(SampleSH(normalWS) * (v.color.rgb * v.color.rgb), 0.0h);
				}
				return o;
			}

			half4 frag (Varyings i) : SV_Target {
				UNITY_SETUP_INSTANCE_ID(i);
				UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
				half3 n = normalize(i.normalWS);
				half3 v = SafeNormalize(i.viewDirWS.xyz);
				half facing = min(abs(dot(n, v)), 1.0h);

				// Round bulb: the colour deepens towards the silhouette and goes white in the very middle.
				half edge = pow(facing, 1.2h) * (1.0h - _Edge) + _Edge;
				half core = pow(facing, 12.0h) * _Core;
				half3 bulb = lerp(i.color.rgb * edge, half3(1.0h, 1.0h, 1.0h), core);

				half3 col = lerp(i.color.rgb, bulb, i.color.w);
				col = MixFog(col, i.viewDirWS.w);
				return half4(col, 1.0h);
			}
			ENDHLSL
		}
	}
	FallBack Off
}
