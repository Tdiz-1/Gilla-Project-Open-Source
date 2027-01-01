// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// The stormy night seen through the PvP hall's windows (and on the floor outside them). Unlit and
// fully procedural apart from two small textures:
//   * Walls / windows: a night sky drawn "behind" the surface with parallax (the view ray is
//     projected onto a far backdrop), clouds from _DropTex.b that light up with each strike,
//     forked lightning bolts drawn from hashes, and four layers of rain streaks (_StreakTex.r)
//     falling at different speeds and depths.
//   * Floors / ceilings (normal mostly up or down): rain ripples, two layers of hashed rings.
//   * _BaseMap.g is a pane-and-bar mask; _Bars blends in the dark glazing bars.
// The lightning shares its clock with Gilla/PvpHall and Gilla/PvpGrass (GillaPvp.hlsl), so the
// bolt outside and the flash inside happen together. Per-draw values (strike timing, rain scroll)
// are worked out once per vertex and passed flat.
Shader "Gilla/PvpStorm" {
	Properties {
		_BaseColor ("Night", Color) = (0.05,0.09,0.22,1)
		_Rain ("Rain", Color) = (0.42,0.52,0.78,1)
		_Flash ("Lightning", Color) = (0.5,0.56,0.84,1)
		_Fall ("Fall Speed", Float) = 6
		_Slant ("Slant", Range(-0.5, 0.5)) = 0.12
		_Size ("Rain Size", Range(1, 8)) = 3
		_FlashEvery ("Lightning Every (s)", Float) = 12
		_Clock ("Clock (s, below 0 live)", Float) = -1
		_BaseMap ("Panes And Their Bars", 2D) = "white" {}
		_Bars ("Glazed In Panes", Range(0, 1)) = 0
		_BarColor ("Bars", Color) = (0.02,0.022,0.028,1)
		[NoScaleOffset] _StreakTex ("Baked Streaks", 2D) = "black" {}
		[NoScaleOffset] _DropTex ("Cloud (in blue)", 2D) = "black" {}
	}
	SubShader {
		Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

		HLSLINCLUDE
		#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
		CBUFFER_START(UnityPerMaterial)
			float4 _BaseMap_ST;
			half4 _BaseColor;
			half4 _Rain;
			half4 _Flash;
			half4 _BarColor;
			float _Fall;
			float _Slant;
			float _Size;
			float _FlashEvery;
			float _Clock;
			half _Bars;
		CBUFFER_END
		TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
		TEXTURE2D(_StreakTex); SAMPLER(sampler_StreakTex);
		TEXTURE2D(_DropTex); SAMPLER(sampler_DropTex);
		#include "GillaPvp.hlsl"
		ENDHLSL

		Pass {
			Name "Storm"
			Tags { "LightMode"="UniversalForward" }
			Cull Back ZWrite On ZTest LEqual
			Blend One Zero

			HLSLPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#pragma multi_compile_fog
			#pragma multi_compile_instancing

			struct Attributes {
				float4 positionOS : POSITION;
				float3 normalOS : NORMAL;
				float2 uv : TEXCOORD0;
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};
			struct Varyings {
				float4 positionCS : SV_POSITION;
				float4 plane : TEXCOORD0;       // world position on the surface's own axes: x across, y up, z = x slanted with the rain; w = fog factor
				float4 view : TEXCOORD1;        // the same for (position - camera): x, y, z = distance in front of the surface, w = x slanted
				float2 uv : TEXCOORD2;          // _BaseMap uv
				nointerpolation float4 rainScroll : TEXCOORD3;  // how far each of the four rain layers has fallen (0..1)
				nointerpolation float4 strike : TEXCOORD4;      // x = bolt brightness, y = lightning slot, z = seconds into the strike, w = 1 on floors/ceilings
				nointerpolation float3 clock : TEXCOORD5;       // x = clock (s), y = cloud scroll, z = sky flash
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
				float3 n = normalize(TransformObjectToWorldNormal(v.normalOS));

				// The surface's axes: "up" is world up on walls and world +z on floors and ceilings,
				// "across" is perpendicular to it in the surface.
				float flat = abs(n.y) >= 0.5 ? 1.0 : 0.0;
				float3 up = flat > 0.5 ? float3(0, 0, 1) : float3(0, 1, 0);
				float3 across = normalize(cross(up, n) + float3(1e-5, 0, 0));

				float2 onPlane = float2(dot(p.positionWS, across), dot(p.positionWS, up));
				o.plane = float4(onPlane, onPlane.x + onPlane.y * _Slant, ComputeFogFactor(p.positionCS.z));
				float3 rel = p.positionWS - _WorldSpaceCameraPos;
				float2 relPlane = float2(dot(rel, across), dot(rel, up));
				o.view = float4(relPlane, dot(rel, -n), relPlane.x + relPlane.y * _Slant);
				o.uv = TRANSFORM_TEX(v.uv, _BaseMap);

				float clockT = GillaPvpClock(_Clock);
				// four rain layers, world fall speeds of about 0.94, 1.03, 0.98 and 0.05 x _Fall
				// (the streak texture is 15.6 m tall at layer A's scale)
				o.rainScroll = frac(clockT * _Fall * float4(0.94, 1.2875, 1.47, 0.125) / 15.6 + float4(0.13, 0.41, 0.67, 0.89));

				GillaPvpStrike s = GillaPvpLightning(clockT, _FlashEvery);
				float on = s.t >= 0.0 ? 1.0 : 0.0;
				// The bolt itself: three quick flickers (at 0.03, 0.2 and 0.34 s), then a dimmer afterglow, gone by 1.6 s.
				float3 pulse = max(1.0 - abs(s.t - float3(0.03, 0.2, 0.34)) * float3(20.0, 25.0, 20.0), 0.0);
				float bolt = pulse.x + pulse.y * 0.75 + pulse.z * 0.55;
				bolt += s.t >= 0.34 ? 0.3 * exp(-4.0 * (s.t - 0.34)) : 0.0;
				bolt = min(bolt, 1.0) * on * s.strikes * (s.t <= 1.6 ? 1.0 : 0.0);
				o.strike = float4(bolt, s.slot, s.t, flat);

				// how bright the sky gets: the hall's flash (a little dimmer) or the bolt, whichever is more
				float skyFlash = max(s.light * 0.55, bolt);
				o.clock = float3(clockT, frac(clockT * (5.67 / 3600.0)), skyFlash);
				return o;
			}

			// One layer of rain ripples. cellUV is in ripple cells: one expanding ring per cell,
			// starting somewhere random in it, at its own speed. Returns the ring brightness.
			float Ripples(float2 cellUV, float clockT) {
				float2 cell = floor(cellUV);
				uint h = GillaPvpHash2(cell);
				float speed = 0.9 + GillaPvpByte(h, 2) / 255.0 * 0.7;
				float phase = GillaPvpByte(h, 3) / 255.0 * 7.0;
				float t = clockT * speed + phase;
				float life = frac(t);
				// each drop lands somewhere new
				uint h2 = GillaPvpHash2(floor(t) * 17.0 + cell);
				float2 centre = 0.3 + float2(GillaPvpByte(h2, 0), GillaPvpByte(h2, 1)) * (0.4 / 255.0);
				float r = length(cellUV - cell - centre);
				float ring = max(1.0 - abs(r - 0.04 - life * 0.24) * 22.0, 0.0);
				return ring * (1.0 - life) * (1.0 - life);
			}

			// 1D value noise: linear between hashed values at whole numbers of y (row picks the stream).
			float ValueNoise(float y, float row) {
				float i = floor(y);
				float a = GillaPvpRand(GillaPvpHash2(float2(i, row)));
				float b = GillaPvpRand(GillaPvpHash2(float2(i + 1.0, row)));
				return lerp(a, b, y - i);
			}

			// A forked lightning bolt in sky space (x across, y up from the horizon). aa = one pixel in sky units.
			half3 Lightning(float2 sky, float slot, float aa) {
				// The bolt sits in one of a row of 1.35-wide columns, the row shifted at random each strike.
				float x = sky.x + GillaPvpRand(GillaPvpHash1(slot, 2514204431u)) * 1.35;
				float column = floor(x / 1.35);
				float row = column * 5.0 + slot * 13.0;
				uint h = GillaPvpHash2(float2(floor(slot * 7.0 + 3.0), column));
				float bx = x - (column + 0.3 + GillaPvpByte(h, 0) * (0.4 / 255.0)) * 1.35;

				// Main channel: jagged at three scales.
				float jag = (ValueNoise(sky.y * 7.0, floor(row)) - 0.5) * 0.16
				          + (ValueNoise(sky.y * 27.0, floor(row + 1.0)) - 0.5) * 0.07
				          + (ValueNoise(sky.y * 83.0, floor(row + 2.0)) - 0.5) * 0.026;
				float d = abs(bx - jag);
				float mainBolt = saturate((0.0022 - d) / aa + 0.5) + exp(-55.0 * d) * 0.35 + exp(-12.0 * d) * 0.14;

				// One branch, forking off somewhere between 0.22 and 0.47 up and running down to one side.
				float forkY = 0.22 + GillaPvpByte(h, 1) * (0.25 / 255.0);
				float below = forkY - sky.y;
				float side = GillaPvpByte(h, 2) > 127.5 ? 1.0 : -1.0;
				float branchX = (ValueNoise(forkY * 7.0, floor(row)) - 0.5) * 0.16 + below * side * 0.7
				              + (ValueNoise(sky.y * 29.0, floor(row + 3.0)) - 0.5) * 0.06 * saturate(below * 12.0);
				float db = abs(bx - branchX);
				float branchOn = (below >= 0.0 ? 1.0 : 0.0) * saturate(1.0 - below * 4.5);
				float branch = (saturate((0.00132 - db) / aa + 0.5) * 0.8 + exp(-70.0 * db) * 0.25) * branchOn;

				float boltMask = max(branch, mainBolt);
				boltMask *= smoothstep(0.0, 1.0, saturate((sky.y + 0.01) * 25.0));   // reaches down to the horizon
				boltMask *= GillaPvpByte(h, 3) >= 25.5 ? 1.0 : 0.0;                   // ~10% of columns stay dark
				return boltMask * half3(0.8, 0.88, 1.0);
			}

			half4 frag (Varyings i) : SV_Target {
				UNITY_SETUP_INSTANCE_ID(i);
				UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
				float isFlat = i.strike.w;
				float clockT = i.clock.x;
				half skyFlash = i.clock.z;

				// Parallax onto a backdrop: divide by depth (but not less than 12% of the distance,
				// so it stays steady at grazing angles). sky.xy = across/up, sky.z = across slanted.
				float depth = max(length(i.view.xyz) * 0.12, i.view.z);
				float3 sky = i.view.xyw / depth;

				// Clouds: stretched taller on walls, scrolled sideways slowly.
				float2 cloudUV = float2(sky.x, sky.y * lerp(2.2, 1.0, isFlat)) * 0.2625 + float2(i.clock.y, 0.0);
				half cloud = SAMPLE_TEXTURE2D(_DropTex, sampler_DropTex, cloudUV).b;
				float elevation = lerp(sky.y, 1.0, isFlat);
				half horizon = exp(-3.5 * abs(elevation));                                  // glow near the horizon
				half ground = smoothstep(0.0, 1.0, saturate((0.03 - elevation) / 0.12));    // below the horizon
				half night = lerp(cloud * 0.5h + 0.6h + horizon * 0.45h, 0.5h + horizon * 0.4h, ground);
				half cloudLit = lerp(smoothstep(0.0, 1.0, saturate((cloud - 0.3h) * 2.0h)) * 0.62h + 0.18h + horizon * 0.2h,
				                     0.15h + horizon * 0.5h, ground);
				half flashLit = cloudLit * skyFlash;
				half3 col = _BaseColor.rgb * (night * (1.0h - flashLit)) + _Flash.rgb * (flashLit * (1.0h - ground * 0.55h));

				if (isFlat > 0.5) {
					// Floors and ceilings: rain ripples, two layers at different sizes and times.
					float ripple = Ripples(i.plane.xy * 1.25, clockT)
					             + Ripples((i.plane.xy + 7.3) * 2.0, clockT + 3.1) * 0.8;
					col += _Rain.rgb * (ripple * (skyFlash * 0.8h + 0.3h));
				} else {
					// Walls: a lightning bolt while one is striking...
					float bolt = i.strike.x;
					if (bolt > 0.02 && i.strike.z < 0.42) {
						float2 fw = abs(ddx(i.plane.xy)) + abs(ddy(i.plane.xy));
						float aa = max(length(fw) * 0.6, 1e-5) / depth;
						col += Lightning(sky.xy, i.strike.y, aa) * smoothstep(0.0, 1.0, saturate((bolt - 0.15) / 0.45));
					}
					// ...and rain: four streak layers, nearer ones with more parallax (9, 4, 1.5, none).
					float2 near = i.plane.zy / _Size;   // slanted across, up
					float2 flat2 = i.plane.xy / _Size;  // straight across, up
					float bias = -0.6;                  // a little sharper than the mip would give
					float2 uvA = (sky.zy * 9.0 + near) * float2(1.0 / 6.4, 1.0 / 15.6) + float2(0.0, i.rainScroll.x);
					float2 uvB = (sky.zy * 4.0 + near) * float2(1.0 / 4.8, 1.25 / 15.6) + float2(0.29, i.rainScroll.y);
					float2 uvC = (sky.zy * 1.5 + near) * float2(1.0 / 3.84, 1.5 / 15.6) + float2(0.58, i.rainScroll.z);
					float2 uvD = flat2 * float2(1.0 / 9.6, 2.5 / 15.6) + float2(0.87, i.rainScroll.w);
					half rain = SAMPLE_TEXTURE2D_BIAS(_StreakTex, sampler_StreakTex, uvA, bias).r * 0.55h
					          + SAMPLE_TEXTURE2D_BIAS(_StreakTex, sampler_StreakTex, uvB, bias).r * 0.7h
					          + SAMPLE_TEXTURE2D_BIAS(_StreakTex, sampler_StreakTex, uvC, bias).r * 0.8h
					          + SAMPLE_TEXTURE2D_BIAS(_StreakTex, sampler_StreakTex, uvD, bias).r * 0.35h;
					col += _Rain.rgb * (saturate(rain) * (skyFlash * 1.2h + 0.75h));
				}

				// Glazing: the panes (bright in _BaseMap.g) show the storm, the bars between are dark.
				half pane = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).g;
				half paneMask = smoothstep(0.3h, 0.5h, pane);
				half3 glazed = lerp(_BarColor.rgb, col * (pane * 1.1h + 0.2h), paneMask);
				col = lerp(col, glazed, _Bars);

				col = MixFog(col, i.plane.w);
				return half4(col, 1);
			}
			ENDHLSL
		}
	}
	FallBack Off
}
