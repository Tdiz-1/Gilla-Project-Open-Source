// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

Shader "Gilla/CaveWater" {
	// A cave's still water (GillaCaveWater's pools and lakes): see-through, dark looking down into it
	// and more solid looking along it, showing what's round it (the reflection probe) by Fresnel. Its
	// ripples are a drifting tiling normal map in world space; the rings GillaWaterSim simulates round
	// the camera (_GillaWaveTex: R height, G speed, 256 x 256 cells of 1/8 m; _GillaWaveRect.xy its
	// corner in cells, zero while none runs) tilt it and light up at their crests. Seen from under it
	// (it's drawn both sides) it's its underside colour, a mirror at a slant.
	// One pass, no shadows, no depth texture: cheap enough to cover a lake on the headset.
	Properties {
		_Deep ("Water (looking down into it)", Vector) = (0.008,0.04,0.042,1)
		_Under ("Its Underside (from under it)", Vector) = (0.05,0.17,0.16,1)
		_AlphaDown ("How Solid, Looking Straight Down", Range(0, 1)) = 0.5
		_AlphaFar ("How Solid, Looking Along It", Range(0, 1)) = 0.95
		_Reflect ("How Much It Shows Of What's Round It", Range(0, 3)) = 1.5
		[NoScaleOffset] [Normal] _WaveMap ("Ripples (normal map, tiling)", 2D) = "bump" {}
		_WaveScale ("Ripples' Tile (m)", Float) = 2.5
		_WaveStrength ("Ripples' Strength", Range(0, 2)) = 0.3
		_WaveSpeed ("Ripples' Drift (m/s)", Float) = 0.06
		_RingTilt ("How Much The Rings Tilt It (GillaWaterSim's waves)", Range(0, 4)) = 2.4
		_RingGlow ("How Much A Ring's Crest Lights Up", Range(0, 2)) = 0.9
	}
	SubShader {
		Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }

		HLSLINCLUDE
		#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
		#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

		CBUFFER_START(UnityPerMaterial)
			half4 _Deep;
			half4 _Under;
			half _AlphaDown;
			half _AlphaFar;
			half _Reflect;
			float _WaveScale;
			half _WaveStrength;
			float _WaveSpeed;
			half _RingTilt;
			half _RingGlow;
		CBUFFER_END
		TEXTURE2D(_WaveMap);

		// GillaWaterSim's waves (globals): see Hidden/Gilla/WaterSim.
		TEXTURE2D(_GillaWaveTex); SAMPLER(sampler_GillaWaveTex);
		float4 _GillaWaveRect;
		#define GILLA_WAVE_CELLS 256.0
		#define GILLA_WAVE_CELLS_PER_M 8.0
		ENDHLSL

		Pass {
			Name "CaveWater"
			Tags { "LightMode"="UniversalForward" }
			Blend SrcAlpha OneMinusSrcAlpha
			ZWrite Off
			Cull Off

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
				float4 positionWSFog : TEXCOORD0;   // xyz world position, w fog
				half3 normalWS : TEXCOORD1;
				float4 waveUV : TEXCOORD2;          // the two drifting ripple layers (world xz)
				float2 ringUV : TEXCOORD3;          // GillaWaterSim's window
				half3 vertexSH : TEXCOORD4;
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
				o.positionWSFog = float4(p.positionWS, ComputeFogFactor(p.positionCS.z));
				o.normalWS = TransformObjectToWorldNormal(v.normalOS);
				// Linear in the world position, so done per vertex.
				float invTile = 1.0 / max(_WaveScale, 0.001);
				float2 wxz = p.positionWS.xz;
				float2 drift = _WaveSpeed * _Time.y * invTile;
				o.waveUV.xy = wxz * invTile + float2(1.0, 0.6) * drift;
				o.waveUV.zw = wxz * (invTile / 0.73) + float2(-0.7, 1.0) * drift;
				o.ringUV = (wxz * GILLA_WAVE_CELLS_PER_M - _GillaWaveRect.xy) * (1.0 / GILLA_WAVE_CELLS);
				o.vertexSH = SampleSH(half3(0.0h, 1.0h, 0.0h));
				return o;
			}

			half4 frag(Varyings i) : SV_Target {
				UNITY_SETUP_INSTANCE_ID(i);
				UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
				float3 positionWS = i.positionWSFog.xyz;
				half3 V = GetWorldSpaceNormalizeViewDir(positionWS);
				half3 N0 = normalize(i.normalWS);
				// From under it: its normal turned to face you.
				half under = dot(N0, V) < 0.0h ? 1.0h : 0.0h;
				half side = 1.0h - 2.0h * under;
				N0 *= side;

				// Ripples: two drifting layers of the tiling normal map (its x/y slopes along world X/Z)
				half3 n1 = UnpackNormal(SAMPLE_TEXTURE2D(_WaveMap, sampler_LinearRepeat, i.waveUV.xy));
				half3 n2 = UnpackNormal(SAMPLE_TEXTURE2D(_WaveMap, sampler_LinearRepeat, i.waveUV.zw));
				half2 slope = (n1.xy + n2.xy) * _WaveStrength;

				// Rings: the simulated height's slope tilts it; crests light up. Faded out at the edge
				// of the simulated square, and off while none runs.
				float2 ruv = i.ringUV;
				float2 edge = saturate((0.5 - abs(ruv - 0.5)) * 40.0);
				half ringOn = any(_GillaWaveRect.xy != 0.0) ? half(edge.x * edge.y) : 0.0h;
				const float texel = 1.0 / GILLA_WAVE_CELLS;
				half h = SAMPLE_TEXTURE2D(_GillaWaveTex, sampler_GillaWaveTex, ruv).r;
				half hx = SAMPLE_TEXTURE2D(_GillaWaveTex, sampler_GillaWaveTex, ruv + float2(texel, 0.0)).r;
				half hz = SAMPLE_TEXTURE2D(_GillaWaveTex, sampler_GillaWaveTex, ruv + float2(0.0, texel)).r;
				half2 ring = half2(hx - h, hz - h) * (4.0h * _RingTilt) * ringOn;
				half crest = saturate(h * 6.0h) * ringOn;

				half3 N = normalize(N0 + half3(slope.x - ring.x, 0.0h, slope.y - ring.y) * side);
				half NdotV = saturate(dot(N, V));
				half facing = saturate(abs(dot(N0, V)));
				half f = 1.0h - NdotV;
				half fresnel = 0.02h + 0.98h * f * f * f * f * f;

				// What's round it, reflected
				half3 R = reflect(-V, N);
				half3 env = GlossyEnvironmentReflection(R, 0.06h, 1.0h) * _Reflect;

				// The sun (if there's one down here): a glint
				Light sun = GetMainLight();
				half3 H = normalize(sun.direction + V);
				half glint = pow(saturate(dot(N, H)), 180.0h) * 2.0h;
				half3 sunCol = sun.color * (sun.distanceAttenuation * glint);

				half3 body = lerp(_Deep.rgb, _Under.rgb, under);
				half3 col = body + body * i.vertexSH * 0.5h;
				col = lerp(col, env, saturate(fresnel * (1.0h + under)));
				col += sunCol * (1.0h - under);
				col += crest * _RingGlow * (_Deep.rgb * 4.0h + env * 0.35h + 0.04h);

				half alpha = lerp(_AlphaFar, _AlphaDown, facing);
				alpha = lerp(alpha, 1.0h, saturate(fresnel + crest * 0.25h));
				alpha = lerp(alpha, lerp(0.55h, 0.97h, 1.0h - facing), under);

				col = MixFog(col, i.positionWSFog.w);
				return half4(col, alpha);
			}
			ENDHLSL
		}
	}
	FallBack Off
}
