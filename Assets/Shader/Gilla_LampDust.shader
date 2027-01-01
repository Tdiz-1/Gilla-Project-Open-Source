// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

Shader "Gilla/LampDust" {
	// Dust motes in your lamp's beam (GillaLampDust's particles). Additive soft dots, each lit by your
	// headlamp from the globals GillaLampDust sets (as the build's script sets them): _GillaLampPos (xyz
	// where), _GillaLampDir (xyz its way), _GillaLampCone (x cos of its outer half angle, y 1 / (cos inner
	// - cos outer), z its range, w 1 with the lamp on, 0 off) and _GillaLampColour (its colour times
	// min(intensity, 3) / 3). In the beam they shine, out
	// of it they're gone but for what the cave's own faint light (its probes) shows of them, capped.
	// Lit per vertex (a mote is tiny), so the fragment is one soft dot.
	Properties {
		_Strength ("How Bright In The Beam", Range(0, 4)) = 1.2
		_Glow ("How Much The Cave's Own Light Shows Them", Range(0, 100)) = 30
		_GlowMost ("At Most By It", Range(0, 0.5)) = 0.1
	}
	SubShader {
		Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "PreviewType"="Plane" }

		HLSLINCLUDE
		#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
		#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

		CBUFFER_START(UnityPerMaterial)
			half _Strength;
			half _Glow;
			half _GlowMost;
		CBUFFER_END
		float4 _GillaLampPos;
		float4 _GillaLampDir;
		float4 _GillaLampCone;
		float4 _GillaLampColour;
		ENDHLSL

		Pass {
			Name "LampDust"
			Tags { "LightMode"="UniversalForward" }
			Blend One One
			ZWrite Off
			Cull Off

			HLSLPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#pragma multi_compile_fog
			#pragma multi_compile_instancing

			struct Attributes {
				float4 positionOS : POSITION;
				half4 color : COLOR;
				float2 uv : TEXCOORD0;
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};

			struct Varyings {
				float4 positionCS : SV_POSITION;
				half3 light : TEXCOORD0;
				float3 uvFog : TEXCOORD1;   // xy the dot's uv, z fog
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

				// The lamp: inside its cone (soft from the inner to the outer angle), fading with
				// distance to its range, and not right in front of your eyes.
				float3 toMote = p.positionWS - _GillaLampPos.xyz;
				float d = length(toMote);
				float c = dot(toMote / max(d, 1e-4), _GillaLampDir.xyz);
				float cone = saturate((c - _GillaLampCone.x) * _GillaLampCone.y) * _GillaLampCone.w;
				cone *= cone;
				float fall = saturate(1.0 - d / max(_GillaLampCone.z, 1e-3));
				fall *= fall;
				float close = saturate((d - 0.12) / 0.3);
				half3 beam = (half3)_GillaLampColour.rgb * (half)(cone * fall * close) * _Strength;
				// The cave's own light, faint and capped
				half3 cave = min(SampleSH(half3(0.0h, 1.0h, 0.0h)) * _Glow, (half3)_GlowMost);
				o.light = (beam + cave) * v.color.rgb * v.color.a;
				o.uvFog = float3(v.uv, ComputeFogFactor(p.positionCS.z));
				return o;
			}

			half4 frag(Varyings i) : SV_Target {
				UNITY_SETUP_INSTANCE_ID(i);
				UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
				float2 c = i.uvFog.xy * 2.0 - 1.0;
				half dotShape = saturate(1.0h - (half)dot(c, c));
				dotShape *= dotShape;
				half3 col = i.light * dotShape;
				// additive: fog takes it away rather than tinting it
				col = MixFogColor(col, half3(0.0h, 0.0h, 0.0h), i.uvFog.z);
				return half4(col, 0.0h);
			}
			ENDHLSL
		}
	}
	FallBack Off
}
