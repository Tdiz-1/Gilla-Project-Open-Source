// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

Shader "Gilla/CaveWater" {
	// A cave's still water (GillaCaveWater's pools and lakes): see-through, dark looking down into it
	// and more solid looking along it, showing what's round it (the reflection probe) by Fresnel. Its
	// ripples are a drifting tiling normal map in world space; the rings GillaWaterSim simulates round
	// the camera (_GillaWaveTex R = height; _GillaWaveRect = corner x, z (m), 1 / size (m), > 0.5 while
	// one runs) tilt it and light up at their crests.
	// "Lit" settings (all 0 = off, the cheap path): the cave's light (the probe, blurred) and lamps (the
	// additional lights, e.g. your headlamp) light the silt in it (_Tint) and glint off the ripples.
	// Seen from under it (it's drawn both sides) it's its underside colour. A slab (_Slab) seen from below
	// shows its underside on both faces.
	// One pass, no shadows, no depth texture: cheap enough to cover a lake on the headset.
	Properties {
		_Deep ("Water (looking down into it)", Color) = (0.008,0.04,0.042,1)
		_Under ("Its Underside (from under it)", Color) = (0.05,0.17,0.16,1)
		_AlphaDown ("How Solid, Looking Straight Down", Range(0, 1)) = 0.5
		_AlphaFar ("How Solid, Looking Along It", Range(0, 1)) = 0.95
		_UnderAlpha ("How Solid, From Under It", Range(0, 1)) = 0.85
		[ToggleUI] _Slab ("A Slab: From Below, Both Faces Its Underside", Float) = 0
		_Reflect ("How Much It Shows Of What's Round It", Range(0, 3)) = 1.5
		_WaveMap ("Ripples (normal map, tiling)", 2D) = "bump" {}
		_WaveScale ("Ripples' Tile (m)", Float) = 2.5
		_WaveStrength ("Ripples' Strength", Range(0, 2)) = 0.3
		_WaveSpeed ("Ripples' Drift (m/s)", Float) = 0.06
		_RingTilt ("How Much The Rings Tilt It (GillaWaterSim's waves)", Range(0, 4)) = 2.4
		_RingGlow ("How Much A Ring's Crest Lights Up", Range(0, 2)) = 0.9
		_Tint ("Lit: The Water Itself (its silt's colour)", Color) = (0.3,0.27,0.24,1)
		_Ambient ("Lit: How Much The Cave's Light Lights It", Range(0, 4)) = 0
		_AmbientBlur ("Lit: How Blurred The Cave's Light Is On It", Range(0, 1)) = 0.6
		_LightTake ("Lit: How Much A Lamp Lights It (your headlamp)", Range(0, 4)) = 0
		_LightShine ("Lit: How Much A Lamp Glints Off The Ripples", Range(0, 8)) = 0
		_ShineSharp ("Lit: How Small The Glints Are", Range(8, 1024)) = 300
		_ShineSteep ("Lit: How Steep Its Ripples Are To A Lamp (more glints from the side)", Range(1, 6)) = 1
	}
	SubShader {
		Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }

		HLSLINCLUDE
		#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

		CBUFFER_START(UnityPerMaterial)
			half4 _Deep;
			half4 _Under;
			half _AlphaDown;
			half _AlphaFar;
			half _UnderAlpha;
			half _Slab;
			half _Reflect;
			float _WaveScale;
			half _WaveStrength;
			float _WaveSpeed;
			half _RingTilt;
			half _RingGlow;
			half4 _Tint;
			half _Ambient;
			half _AmbientBlur;
			half _LightTake;
			half _LightShine;
			float _ShineSharp;
			half _ShineSteep;
		CBUFFER_END
		TEXTURE2D(_WaveMap); SAMPLER(sampler_WaveMap);

		// GillaWaterSim's waves (globals): see Hidden/Gilla/WaterSim.
		TEXTURE2D(_GillaWaveTex); SAMPLER(sampler_GillaWaveTex);
		float4 _GillaWaveRect;
		#define GILLA_WAVE_TEXEL (1.0 / 256.0)

		#include "GillaCore.hlsl"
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
			#pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
			#pragma multi_compile _ _CLUSTER_LIGHT_LOOP
			#pragma multi_compile_fog
			#pragma multi_compile_instancing

			struct Attributes {
				float4 positionOS : POSITION;
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};

			struct Varyings {
				float4 positionCS : SV_POSITION;
				float3 positionWS : TEXCOORD0;
				half fogFactor : TEXCOORD1;
				UNITY_VERTEX_INPUT_INSTANCE_ID
				UNITY_VERTEX_OUTPUT_STEREO
			};

			Varyings vert(Attributes v) {
				Varyings o = (Varyings)0;
				UNITY_SETUP_INSTANCE_ID(v);
				UNITY_TRANSFER_INSTANCE_ID(v, o);
				UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
				o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
				o.positionCS = TransformWorldToHClip(o.positionWS);
				o.fogFactor = (half)ComputeFogFactor(o.positionCS.z);
				return o;
			}

			// The probe (unity_SpecCube0) in direction dir, blurred by perceptual roughness.
			half3 Probe(half3 dir, half roughness) {
				half4 encoded = SAMPLE_TEXTURECUBE_LOD(unity_SpecCube0, samplerunity_SpecCube0, dir, PerceptualRoughnessToMipmapLevel(roughness));
				return DecodeHDREnvironment(encoded, unity_SpecCube0_HDR);
			}

			half4 frag(Varyings i, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target {
				UNITY_SETUP_INSTANCE_ID(i);
				UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
				float3 positionWS = i.positionWS;
				float2 wxz = positionWS.xz;

				// Ripples: two drifting layers of the tiling normal map; their x/y slopes along world X/Z.
				float2 uv = wxz / _WaveScale;
				float drift = _Time.y * _WaveSpeed / _WaveScale;
				half2 n1 = SAMPLE_TEXTURE2D(_WaveMap, sampler_WaveMap, uv + float2(drift, 0.6 * drift)).ag * 2.0h - 1.0h;
				half2 n2 = SAMPLE_TEXTURE2D(_WaveMap, sampler_WaveMap, uv * 1.7 + float2(-0.8 * drift, drift)).ag * 2.0h - 1.0h;
				half2 slope = (n1 + n2) * _WaveStrength;

				// Rings: the simulated height's slope (central differences) tilts it; its crests light up.
				half crest = 0.0h;
				if (_GillaWaveRect.w > 0.5) {
					float2 ruv = (wxz - _GillaWaveRect.xy) * _GillaWaveRect.z;
					crest = SAMPLE_TEXTURE2D_LOD(_GillaWaveTex, sampler_GillaWaveTex, ruv, 0).r;
					half hx = SAMPLE_TEXTURE2D_LOD(_GillaWaveTex, sampler_GillaWaveTex, ruv + float2(GILLA_WAVE_TEXEL, 0.0), 0).r
					        - SAMPLE_TEXTURE2D_LOD(_GillaWaveTex, sampler_GillaWaveTex, ruv - float2(GILLA_WAVE_TEXEL, 0.0), 0).r;
					half hz = SAMPLE_TEXTURE2D_LOD(_GillaWaveTex, sampler_GillaWaveTex, ruv + float2(0.0, GILLA_WAVE_TEXEL), 0).r
					        - SAMPLE_TEXTURE2D_LOD(_GillaWaveTex, sampler_GillaWaveTex, ruv - float2(0.0, GILLA_WAVE_TEXEL), 0).r;
					slope += half2(hx, hz) * _RingTilt;
				}

				half3 V = GetWorldSpaceNormalizeViewDir(positionWS);
				// A slab seen from below: both faces are its underside.
				bool slabFromBelow = _Slab > 0.5h && V.y < 0.0h;
				bool frontFace = IS_FRONT_VFACE(face, true, false);

				half3 col;
				half alpha;
				if (frontFace && !slabFromBelow) {
					half3 N = normalize(half3(slope.x, 1.0h, slope.y));
					half f = 1.0h - saturate(dot(N, V));
					f *= f;
					f *= f;   // (1 - N.V)^4

					// What's round it, reflected (nearly sharp).
					half3 env = Probe(reflect(-V, N), 0.08h);

					half3 body = _Deep.rgb;
					half3 crestCol = _Deep.rgb * 3.0h + 0.1h;
					half3 shine = 0.0h;
					if (_LightTake + _Ambient + _LightShine > 0.0h) {
						// The cave's light: the probe straight up, blurred.
						half3 ambient = Probe(half3(0.0h, 1.0h, 0.0h), _AmbientBlur);
						// Glints use steeper ripples (more of them catch a lamp from the side).
						half3 Ns = normalize(half3(slope.x * _ShineSteep, 1.0h, slope.y * _ShineSteep));
						half3 lampLight = 0.0h;
						half3 lampGlint = 0.0h;
						GILLA_ADDITIONAL_LIGHTS_BEGIN(positionWS, i.positionCS, half4(1.0h, 1.0h, 1.0h, 1.0h))
							half3 radiance = light.color * light.distanceAttenuation;
							// wrapped: a lamp lights the silt in it even at a slant
							lampLight += radiance * saturate(dot(N, light.direction) * 0.8h + 0.2h);
							half3 H = SafeNormalize(float3(light.direction) + float3(V));
							lampGlint += radiance * exp2(log2(saturate(dot(Ns, H))) * _ShineSharp);
						GILLA_ADDITIONAL_LIGHTS_END
						half3 lit = lampLight * _LightTake + ambient * _Ambient;
						body = _Tint.rgb * lit + _Deep.rgb;
						crestCol = lit * 0.5h + _Deep.rgb * 3.0h;
						shine = lampGlint * _LightShine;
					}

					col = lerp(body, env * _Reflect, f * 0.7h + 0.3h) + shine;
					alpha = lerp(_AlphaDown, _AlphaFar, max(1.0h - abs(V.y), 0.0h));
					alpha = max(max(f, alpha), saturate(dot(shine, half3(0.3h, 0.59h, 0.11h))));
					col += saturate(crest * 1.5h) * _RingGlow * crestCol;
				} else {
					// From under it: its underside, mottled a little by the ripples.
					col = _Under.rgb * (saturate(slope.x + slope.y + 0.5h) * 0.5h + 0.75h);
					alpha = slabFromBelow ? _UnderAlpha : 0.85h;
				}

				col = MixFog(col, i.fogFactor);
				return half4(col, alpha);
			}
			ENDHLSL
		}
	}
	FallBack Off
}
