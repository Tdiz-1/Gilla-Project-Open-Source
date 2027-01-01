// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

Shader "Gilla/DotWater" {
	// Retro dithered pool water: a flat colour with screen-space dots in density tiers. Dots gather
	// near edges and pillars (the foam map GillaSplashPool bakes), on GillaWaterSim's wave crests and in
	// drifting noise patches; wave troughs get darker dots instead. Unlit, alpha blended, both sides.
	Properties {
		_Deep ("Water", Color) = (0.05,0.47,0.93,1)
		_Dots ("Dots", Color) = (0.5,0.83,1,1)
		_Bright ("The Densest Tier's Dots", Color) = (0.86,0.96,1,1)
		_AlphaDown ("How Solid, Looking Straight Down", Range(0, 1)) = 0.66
		_AlphaFar ("How Solid, Looking Along It", Range(0, 1)) = 0.97
		_DotSize ("Dot Size (screen pixels)", Range(1, 4)) = 2
		_Cell ("The Foam Map's Cell (m)", Float) = 0.125
		_FoamRange ("What 1 In The Foam Map Means (m)", Float) = 2.4
		_NoiseTex ("Noise (R big, G small)", 2D) = "gray" {}
		_FoamTex ("Foam Map (GillaSplashPool: R how far, G which)", 2D) = "white" {}
		_FoamRect ("Foam Map's Corner (x, z), Then 1 / Its Size", Vector) = (0,0,1,1)
	}
	SubShader {
		Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }

		HLSLINCLUDE
		#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

		CBUFFER_START(UnityPerMaterial)
			half4 _Deep;
			half4 _Dots;
			half4 _Bright;
			half _AlphaDown;
			half _AlphaFar;
			float _DotSize;
			float _Cell;
			float _FoamRange;
			float4 _FoamRect;
		CBUFFER_END
		TEXTURE2D(_NoiseTex); SAMPLER(sampler_NoiseTex);
		TEXTURE2D(_FoamTex); SAMPLER(sampler_FoamTex);

		// Globals.
		// GillaWaterSim's splash waves: a height field (R) round the camera.
		// _GillaWaveRect = (corner x, corner z (m), 1 / its size (m), > 0.5 while one runs).
		TEXTURE2D(_GillaWaveTex); SAMPLER(sampler_GillaWaveTex);
		float4 _GillaWaveRect;
		// GillaSplashDirector: how far each standing thing (the foam map's G = its id, 1..128) has sunk.
		// A sunk thing's foam ring is pushed further out.
		float _GillaSunk[128];
		ENDHLSL

		Pass {
			Name "Water"
			Tags { "LightMode"="UniversalForward" }
			Blend SrcAlpha OneMinusSrcAlpha
			ZWrite Off
			ZTest LEqual
			Cull Off

			HLSLPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#pragma multi_compile_fog
			#pragma multi_compile_instancing

			struct Attributes {
				float4 positionOS : POSITION;
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};

			struct Varyings {
				float4 positionCS : SV_POSITION;
				float3 positionWS : TEXCOORD0;
				float fogFactor : TEXCOORD1;
				UNITY_VERTEX_INPUT_INSTANCE_ID
				UNITY_VERTEX_OUTPUT_STEREO
			};

			Varyings vert (Attributes v) {
				Varyings o = (Varyings)0;
				UNITY_SETUP_INSTANCE_ID(v);
				UNITY_TRANSFER_INSTANCE_ID(v, o);
				UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
				o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
				o.positionCS = TransformWorldToHClip(o.positionWS);
				o.fogFactor = ComputeFogFactor(o.positionCS.z);
				return o;
			}

			// 4x4 ordered-dither index (0..15): the bits of (x ^ y) and y, interleaved and reversed.
			uint Bayer4x4(uint2 p) {
				uint xy = p.x ^ p.y;
				return ((xy & 1u) << 3) | ((p.y & 1u) << 2) | (xy & 2u) | ((p.y >> 1) & 1u);
			}

			// How many of the dither cells a tier lights (tier 0 none .. 4 most).
			half TierCoverage(half tier) {
				return tier >= 4.0h ? 0.8125h : tier >= 3.0h ? 0.5h : tier >= 2.0h ? 0.25h : tier >= 1.0h ? 0.0625h : 0.0h;
			}

			half4 frag (Varyings i) : SV_Target {
				UNITY_SETUP_INSTANCE_ID(i);
				UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
				float3 positionWS = i.positionWS;
				float2 wxz = positionWS.xz;
				float t = _Time.y;

				// Screen-space dither: each block of _DotSize pixels is one dot.
				float bayer = (float)Bayer4x4((uint2)floor(i.positionCS.xy / _DotSize)) + 0.5;
				half threshold = (half)(bayer * 0.0625);

				// Slowly drifting noise at two scales.
				half nBig = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, wxz * float2(0.011, 0.028) + t * float2(0.002, 0.008)).r;
				half nSmall = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, wxz * 0.03 - t * float2(0.0038, 0.0052)).g;

				// Foam map: R = distance to the nearest edge / pillar (1 = _FoamRange metres).
				float2 foamLocal = wxz - _FoamRect.xy;
				float foamDist = SAMPLE_TEXTURE2D(_FoamTex, sampler_FoamTex, foamLocal * _FoamRect.zw).r * _FoamRange;
				// G = which thing that is. Read a dither-jittered neighbour cell (so borders between things
				// break up), then push the foam out by how far that thing has sunk.
				int2 cellMax = (int2)ceil(1.0 / (_Cell * _FoamRect.zw)) - 1;
				float2 jitter = float2(bayer * 0.125, frac(bayer * 0.3125) * 2.0);
				int2 cell = min(max((int2)floor(foamLocal / _Cell + jitter - 1.0), 0), cellMax);
				int id = (int)(LOAD_TEXTURE2D_LOD(_FoamTex, cell, 0).g * 255.0 + 0.5);
				if (id > 0 && id <= 128)
					foamDist += _GillaSunk[id - 1] * 9.0;

				// Wobble the foam's distance with the noise (less of it right at the edge), then band it.
				float wobble = (nSmall - 0.5) * 0.5 + sin(t * 0.9 + nSmall * 9.0) * 0.04;
				float foamD = foamDist + wobble * saturate(foamDist * 1.6 + 0.12);
				bool inFoamReach = foamD < 1.75;
				half foamTier = foamD < 0.13 ? 4.0h : foamD < 0.5 ? 3.0h : foamD < 1.05 ? 2.0h : inFoamReach ? 1.0h : 0.0h;

				// Splash waves: crests make dots, troughs make dark dots.
				float wave = 0.0;
				if (_GillaWaveRect.w > 0.5)
					wave = SAMPLE_TEXTURE2D(_GillaWaveTex, sampler_GillaWaveTex, (wxz - _GillaWaveRect.xy) * _GillaWaveRect.z).r;
				half crestTier = wave > 0.26 ? 4.0h : wave > 0.09 ? 3.0h : wave > 0.03 ? 2.0h : wave > 0.01 ? 1.0h : 0.0h;
				half troughTier = wave < -0.09 ? 3.0h : wave < -0.03 ? 2.0h : wave < -0.01 ? 1.0h : 0.0h;

				// Open-water sparkle from the noise.
				half n = nBig * 0.8h + nSmall * 0.2h;
				half noiseTier = n > 0.7h ? 2.0h : n > 0.6h ? 1.0h : 0.0h;

				half splashTier = max(foamTier, crestTier);
				half tier = max(noiseTier, splashTier);
				bool dotOn = TierCoverage(tier) >= threshold;
				bool darkDot = !dotOn && TierCoverage(troughTier) >= threshold;

				// The water a touch darker inside the foam's reach, dark dots darker still.
				half3 col = inFoamReach ? _Deep.rgb * 0.9h : _Deep.rgb;
				if (darkDot) col *= 0.62h;

				// More see-through looking straight down than along it.
				float3 toCam = GetCameraPositionWS() - positionWS;
				half down = (half)min(abs(toCam.y) / length(toCam) * 1.5, 1.0);
				half alpha = lerp(_AlphaFar, _AlphaDown, down);
				if (darkDot) alpha = max(alpha, 0.92h);

				if (dotOn) {
					// The bright colour only for the strongest splash tier (tier 3 will do on big crests).
					half brightFrom = crestTier <= 2.0h ? 4.0h : 3.0h;
					col = splashTier >= brightFrom ? _Bright.rgb : _Dots.rgb;
					alpha = 1.0h;
				}

				#if defined(FOG_LINEAR) || defined(FOG_EXP) || defined(FOG_EXP2)
				// Scene fog, weaker when the fog colour is bright (pale fog would wash the water out).
				half fogKeep = (half)ComputeFogIntensity(i.fogFactor);
				fogKeep = exp2(log2(max(fogKeep, 1e-4h)) * (1.0h - 0.55h * saturate(dot(unity_FogColor.rgb, 1.0h))));
				col = lerp(unity_FogColor.rgb, col, fogKeep);
				#endif
				return half4(col, alpha);
			}
			ENDHLSL
		}
	}
	FallBack Off
}
