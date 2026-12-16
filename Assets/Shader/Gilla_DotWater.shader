// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

Shader "Gilla/DotWater" {
	Properties {
		_Deep ("Water", Vector) = (0.05,0.47,0.93,1)
		_Dots ("Dots", Vector) = (0.5,0.83,1,1)
		_Bright ("The Densest Tier's Dots", Vector) = (0.86,0.96,1,1)
		_AlphaDown ("How Solid, Looking Straight Down", Range(0, 1)) = 0.66
		_AlphaFar ("How Solid, Looking Along It", Range(0, 1)) = 0.97
		_DotSize ("Dot Size (1/250 m)", Range(1, 4)) = 2
		_Ripples ("Splash Ripples (GillaWaterSim waves as dots)", Range(0, 2)) = 1
		_Cell ("Foam Map Cell (m, unused: fixed by GillaSplashPool)", Float) = 0.125
		_FoamRange ("Foam Reach (m, unused: baked into the foam map)", Float) = 2.4
		[NoScaleOffset] _NoiseTex ("Noise (R big, G small)", 2D) = "gray" {}
		[NoScaleOffset] _FoamTex ("Foam Map (GillaSplashPool: R how far, G which)", 2D) = "white" {}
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
			half _Ripples;
			float _Cell;
			float _FoamRange;
			float4 _FoamRect;
		CBUFFER_END
		TEXTURE2D(_NoiseTex);
		TEXTURE2D(_FoamTex); SAMPLER(sampler_FoamTex);

		// Splash waves, simulated by GillaWaterSim (Hidden/Gilla/WaterSim) around the camera:
		// a 256 x 256 height field (R) of 1/8 m cells. _GillaWaveRect.xy is its corner in cells;
		// the script sets it to zero when no simulation is running.
		TEXTURE2D(_GillaWaveTex); SAMPLER(sampler_GillaWaveTex);
		float4 _GillaWaveRect;
		#define GILLA_WAVE_CELLS 256.0
		#define GILLA_WAVE_CELLS_PER_M 8.0
		ENDHLSL

		Pass {
			Name "DotWater"
			Tags { "LightMode"="UniversalForward" }
			Blend SrcAlpha OneMinusSrcAlpha
			ZWrite Off
			Cull Back

			HLSLPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#pragma multi_compile_fog
			#pragma multi_compile_instancing

			struct Attributes {
				float4 positionOS : POSITION;
				float3 normalOS : NORMAL;
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};

			struct Varyings {
				float4 positionCS : SV_POSITION;
				float4 positionWSFog : TEXCOORD0;   // xyz = world position, w = fog
				half3 normalWS : TEXCOORD1;
				float4 noiseUV : TEXCOORD2;         // xy = big noise, zw = small noise (both drifting)
				float4 foamWaveUV : TEXCOORD3;      // xy = foam map, zw = wave simulation
				UNITY_VERTEX_INPUT_INSTANCE_ID
				UNITY_VERTEX_OUTPUT_STEREO
			};

			Varyings vert (Attributes v) {
				Varyings o = (Varyings)0;
				UNITY_SETUP_INSTANCE_ID(v);
				UNITY_TRANSFER_INSTANCE_ID(v, o);
				UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
				VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
				o.positionCS = p.positionCS;
				o.positionWSFog = float4(p.positionWS, ComputeFogFactor(p.positionCS.z));
				o.normalWS = TransformObjectToWorldNormal(v.normalOS);

				// All of these are linear in the world position, so they are done per vertex.
				float2 wxz = p.positionWS.xz;
				float t = _Time.y;
				o.noiseUV.xy = wxz * 0.05 + t * float2(0.004, 0.003);
				o.noiseUV.zw = wxz * 0.3 - t * float2(0.01, 0.015);
				// Foam map: its texel centres are at the cell centres GillaSplashPool measured, so
				// world -> uv is just (p - corner) / size (no extra half-cell offset).
				o.foamWaveUV.xy = (wxz - _FoamRect.xy) * _FoamRect.zw;
				o.foamWaveUV.zw = (wxz * GILLA_WAVE_CELLS_PER_M - _GillaWaveRect.xy) * (1.0 / GILLA_WAVE_CELLS);
				return o;
			}

			float Hash21(float2 p) {
				p = frac(p * float2(123.34, 456.21));
				p += dot(p, p + 45.32);
				return frac(p.x * p.y);
			}

			half4 frag (Varyings i) : SV_Target {
				UNITY_SETUP_INSTANCE_ID(i);
				UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
				float3 positionWS = i.positionWSFog.xyz;

				half3 n = normalize(i.normalWS);
				half3 v = GetWorldSpaceNormalizeViewDir(positionWS);
				half facing = saturate(abs(dot(n, v)));
				half alpha = lerp(_AlphaFar, _AlphaDown, facing);

				// Foam map (R = distance to an edge / pillar over the foam reach): denser near things
				half foamDist = SAMPLE_TEXTURE2D(_FoamTex, sampler_FoamTex, i.foamWaveUV.xy).r;
				half nearFoam = saturate(1.0h - foamDist);
				nearFoam *= nearFoam;

				// Noise drifting slowly (world-space uvs: always repeat)
				half nBig = SAMPLE_TEXTURE2D(_NoiseTex, sampler_LinearRepeat, i.noiseUV.xy).r;
				half nSmall = SAMPLE_TEXTURE2D(_NoiseTex, sampler_LinearRepeat, i.noiseUV.zw).g;

				// Splash waves: crests add dots, troughs clear them. Faded out at the edge of the
				// simulated square, and off while no simulation runs (_GillaWaveRect = 0).
				float2 waveUV = i.foamWaveUV.zw;
				half wave = SAMPLE_TEXTURE2D(_GillaWaveTex, sampler_GillaWaveTex, waveUV).r;
				float2 edge = saturate((0.5 - abs(waveUV - 0.5)) * 40.0);
				half waveOn = any(_GillaWaveRect.xy != 0.0) ? half(edge.x * edge.y) : 0.0h;

				half density = saturate((nBig - 0.45h) * 0.8h + (nSmall - 0.5h) * 0.3h + nearFoam + wave * (_Ripples * waveOn));

				// World-space dot grid (skewed), so both eyes see the same dots
				float2 pix = floor(float2(dot(positionWS, float3(1, 0, 0.7071)), dot(positionWS, float3(0, 1, 0.7071))) * (250.0 / max(_DotSize, 1.0)));
				// every other dot in x and y (frac, not fmod, so negative coordinates work too)
				float2 odd = frac(pix * 0.5);
				half sparse = (odd.x < 0.25 && odd.y < 0.25) ? 1.0h : 0.0h;
				half dotOn = (Hash21(pix) < density) ? 1.0h : 0.0h;
				dotOn *= lerp(sparse, 1.0h, step(0.75h, density));

				half3 dotCol = lerp(_Dots.rgb, _Bright.rgb, step(0.7h, density));
				half3 col = lerp(_Deep.rgb, dotCol, dotOn);
				alpha = lerp(alpha, 1.0h, dotOn * 0.5h);

				col = MixFog(col, i.positionWSFog.w);
				return half4(col, alpha);
			}
			ENDHLSL
		}
	}
	FallBack Off
}
