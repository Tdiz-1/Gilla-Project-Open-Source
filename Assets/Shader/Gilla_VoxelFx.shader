// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

Shader "Gilla/VoxelFx" {
	// Blocky effects made of cubes (blasts, fuse sparks, embers, smoke, debris, fliers...). The meshes are made
	// of cubes, 24 vertices each: a vertex's position is its corner of the cube (+-1), and every vertex of a
	// cube carries the cube's own numbers (the same in all 24):
	//   TEXCOORD0  xyz: where it goes (m; for some kinds a launch velocity, m/s), w: what kind it is (0..14)
	//   TEXCOORD1  x: delay (s), y: life (s), z: size (in _Cell), w: a random number 0..1
	//   TEXCOORD2  (only read when _Parts is on) xyz: the cube's place inside its part, w: a per-part number
	// Everything is worked out per vertex from those and the clock: _Age (seconds since it went off; below 0
	// nothing), or with _Loop > 0 a repeating clock (_Time + _LoopShift, every _Loop seconds). Each cube's
	// centre snaps to a world grid of _Cell, so the effect stays crisp and pixel-like. Cubes are opaque; a
	// cube's "coverage" is turned into a screen-space dither (_DotSize pixel blocks) so fading cubes break up
	// instead of blending: one cheap opaque pass, no sorting.
	// Colours are a fire palette (_Hot .. _Coal, linear). Scripts set _Age / _Turn per effect
	// (MaterialPropertyBlock); _Spin turns the effect continuously instead of _Turn.
	Properties {
		_Cell ("Blocks On A Grid This Big (m)", Float) = 0.125
		_DotSize ("Dot Size (screen pixels)", Range(1, 4)) = 2
		_Age ("How Long Since It Went Off (s; before that, nothing)", Float) = -1
		_Turn ("Turned About The Vertical (cos, sin)", Vector) = (1,0,0,0)
		_Hot ("Hottest (linear)", Vector) = (1,0.982,0.839,0)
		_Pale ("Pale (linear)", Vector) = (1,0.807,0.156,0)
		_Gold ("Gold (linear)", Vector) = (1,0.434,0.019,0)
		_Orange ("Orange (linear)", Vector) = (0.871,0.107,0.008,0)
		_Red ("Red (linear)", Vector) = (0.305,0.016,0.006,0)
		_Coal ("Coal (linear)", Vector) = (0.027,0.021,0.019,0)
		_Smoke ("Smoke Tint", Vector) = (1,1,1,0)
		_Scale ("Size", Float) = 1
		_Loop ("Loop Every (s, 0 off)", Float) = 0
		_LoopShift ("Loop Shift (s)", Float) = 0
		_Spin ("Spin (rad/s)", Float) = 0
		_NoSmoke ("No Smoke", Float) = 0
		_Floor ("Floor (m)", Float) = -0.6
		_Parts ("Has Parts", Float) = 0
	}
	SubShader {
		Tags { "RenderType"="TransparentCutout" "Queue"="AlphaTest" "RenderPipeline"="UniversalPipeline" }

		HLSLINCLUDE
		#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
		CBUFFER_START(UnityPerMaterial)
			float _Cell;
			float _DotSize;
			float _Age;
			float4 _Turn;
			float4 _Hot;
			float4 _Pale;
			float4 _Gold;
			float4 _Orange;
			float4 _Red;
			float4 _Coal;
			float4 _Smoke;
			float _Scale;
			float _Loop;
			float _LoopShift;
			float _Spin;
			float _NoSmoke;
			float _Floor;
			float _Parts;
		CBUFFER_END
		ENDHLSL

		Pass {
			Name "Unlit"
			Tags { "LightMode"="UniversalForward" }
			ZWrite On
			ZTest LEqual
			Cull Back
			Blend One Zero

			HLSLPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#pragma multi_compile_instancing
			#pragma multi_compile_fog

			struct Attributes {
				float4 positionOS : POSITION;
				float3 normalOS : NORMAL;
				float4 cube : TEXCOORD0;
				float4 more : TEXCOORD1;
				float4 part : TEXCOORD2;
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};

			struct Varyings {
				float4 positionCS : SV_POSITION;
				half3 color : COLOR0;
				float coverage : TEXCOORD0;   // 0..1, dithered out in the fragment shader
				float fogFactor : TEXCOORD1;
				UNITY_VERTEX_OUTPUT_STEREO
			};

			// Turn p about the vertical by the angle whose (sin, cos) is sc.
			float3 TurnY(float3 p, float2 sc) {
				return float3(p.x * sc.y - p.z * sc.x, p.y, p.x * sc.x + p.z * sc.y);
			}

			// Eases from 0 towards 1 with time constant tau (seconds).
			float Approach(float t, float tau) {
				return 1.0 - exp(-t / tau);
			}

			// Hashes in the classic sin(dot) style.
			float Hash(float x) {
				return frac(sin(x) * 43758.5469);
			}

			// The fire palette, by heat (1 white hot .. 0 coal).
			half3 HeatColour(float heat) {
				return heat > 0.82 ? _Hot.rgb : heat > 0.62 ? _Pale.rgb : heat > 0.42 ? _Gold.rgb
				     : heat > 0.25 ? _Orange.rgb : heat > 0.1 ? _Red.rgb : _Coal.rgb;
			}
			// ...and how solid a cube that hot is (cooler cubes thin out).
			float HeatCoverage(float heat) {
				return heat > 0.42 ? 1.0 : heat > 0.25 ? 0.85 : heat > 0.1 ? 0.6 : 0.36;
			}

			Varyings vert(Attributes v) {
				Varyings o = (Varyings)0;
				UNITY_SETUP_INSTANCE_ID(v);
				UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

				// The clock: one-shot (_Age) or looping.
				float age = _Loop > 0.0 ? fmod(_Time.y + _LoopShift, _Loop) : _Age;
				float rnd = v.more.w;
				float t = age - v.more.x;          // this cube's own time
				float u = t / v.more.y;            // 0..1 over its life
				float size = (t >= 0.0 && u < 1.0) ? v.more.z : 0.0;   // 0 hides it
				float tc = max(t, 0.0);

				// Turned about the vertical: spinning, or by _Turn.
				float2 sc = _Spin != 0.0 ? float2(sin(_Time.y * _Spin + _LoopShift), cos(_Time.y * _Spin + _LoopShift)) : _Turn.yx;
				float3 way = TurnY(v.cube.xyz, sc);
				float4 part = _Parts > 0.5 ? v.part : 0.0;

				float3 centre = way;               // where the cube is (before _Scale)
				float3 partOffset = part.xyz;      // its place in its part (turned below), 0 for some kinds
				float3 cellOffset = 0.0;           // added after snapping, in cells
				half3 col = _Coal.rgb;
				float coverage = 1.0;

				int kind = (int)round(v.cube.w);
				if (kind <= 0) {
					// Fireball: bursts out to its place and rises; hot at the heart, cooling as it ages.
					centre = way * Approach(tc, 0.085) + float3(0.0, 0.5 * tc * tc, 0.0);
					float heat = (1.0 - u) * (1.0 - 0.3 * min(length(way) / 2.1, 1.0)) + (rnd - 0.5) * 0.12;
					heat = max(heat, 1.0 - tc / 0.07);   // everything white hot for the first instant
					col = HeatColour(heat);
					coverage = HeatCoverage(heat);
				} else if (kind == 1) {
					// Spark: thrown out (way is its velocity), slowed by the air (drag 1.6/s), falling.
					centre = way * (Approach(tc, 0.625) * 0.625) + float3(0.0, -4.4 * tc * tc, 0.0);
					col = HeatColour((1.0 - u) * 0.95);
				} else if (kind == 2) {
					// Smoke: billows out and rises, darkening and thinning as it goes.
					centre = way * Approach(tc, 0.3) + float3(0.0, tc * 0.25 + tc * tc * 0.22, 0.0);
					half3 grey = u < 0.35 ? half3(0.08h, 0.08h, 0.087h) : u < 0.65 ? half3(0.042h, 0.042h, 0.047h) : half3(0.019h, 0.019h, 0.022h);
					col = grey * _Smoke.rgb;
					coverage = u < 0.35 ? 0.85 : u < 0.65 ? 0.6 : u < 0.85 ? 0.36 : 0.2;
					if (_NoSmoke > 0.5) size = 0.0;
				} else if (kind == 3) {
					// Glow: snaps out to its place, a thin haze of warm blocks.
					centre = way * Approach(tc, 0.06);
					col = rnd < 0.25 ? _Gold.rgb : rnd < 0.75 ? _Orange.rgb : _Red.rgb;
					coverage = (rnd < 0.25 ? 0.42 : rnd < 0.75 ? 0.26 : 0.14) * (u < 0.6 ? 1.0 : 0.55);
				} else if (kind == 4) {
					// Twinkle: stays put, flickering on and off.
					if (frac(part.w * 13.7 + age * 15.0) >= 0.65) size = 0.0;
					col = rnd < 0.35 ? _Hot.rgb : rnd < 0.75 ? _Pale.rgb : _Gold.rgb;
				} else if (kind == 5) {
					// Swirl: turns about the vertical as it pulls in, shrinking.
					float a = u * 2.2;
					float2 swirlSC = float2(sin(a), cos(a));
					centre = TurnY(way, swirlSC) * (1.0 - u * u);
					size *= 1.0 - u * 0.5;
					col = rnd < 0.3 ? _Hot.rgb : rnd < 0.7 ? _Pale.rgb : _Gold.rgb;
				} else if (kind == 6) {
					// Burst: eases out (cubic) to its place, cooling.
					float k = 1.0 - saturate(u * 1.4);
					centre = way * (1.0 - k * k * k);
					float heat = (1.0 - u) * 0.9 + (rnd - 0.5) * 0.1;
					col = HeatColour(heat);
					coverage = HeatCoverage(heat);
				} else if (kind == 7) {
					// Fleck: grows in and out at its place.
					size *= saturate(u * 6.0) * saturate((1.0 - u) * 5.0);
					col = rnd > 0.8 ? _Pale.rgb : _Coal.rgb;
				} else if (kind == 8) {
					// Debris: thrown (way.xz per second, cube.y up), falls under gravity to _Floor, then
					// slides to a stop; bouncy parts (part.w > 0.01) bounce and tumble, others splat flat.
					float vy = v.cube.y;
					float3 flying = float3(way.x * tc, vy * tc - 4.9 * tc * tc, way.z * tc);
					float tumbleTime = tc;
					bool landed = flying.y < _Floor;
					if (landed) {
						float landSpeed = sqrt(max(vy * vy - 19.6 * _Floor, 0.0));
						float tLand = (vy + landSpeed) / 9.8;
						float after = tc - tLand;
						bool bouncy = part.w > 0.01;
						float slide = Approach(after, 1.0 / 3.0);
						float travel = tLand + (bouncy ? 0.6 : 0.08) * slide / 3.0;
						float bounceY = max(part.w * landSpeed * after - 4.9 * after * after, 0.0);
						centre = float3(way.x * travel, bounceY + _Floor, way.z * travel);
						tumbleTime = tLand + slide * 0.33;
					} else {
						centre = flying;
					}
					if (part.w > 0.01) {
						// tumble the part (about its local z), slowing as it slides to a stop
						float spin = (frac(dot(v.cube.xyz, float3(12.9898, 78.233, 37.719))) - 0.5) * tumbleTime * 16.0;
						float s = sin(spin), c = cos(spin);
						partOffset = float3(part.x * c - part.y * s, part.y * c + part.x * s, part.z);
					} else if (landed) {
						partOffset = part.xyz * float3(1.5, 0.2, 1.5);   // splatted flat
					}
					col = rnd < 0.25 ? _Pale.rgb : rnd < 0.75 ? _Gold.rgb : rnd < 0.92 ? _Orange.rgb : _Coal.rgb;
					coverage = u < 0.8 ? 1.0 : 0.5;
				} else if (kind == 9) {
					// Drop: flicks out to its place, hangs for part.w seconds, then falls to the floor.
					float e = Approach(tc, 0.07);
					float fall = max(tc - part.w, 0.0);
					centre = float3(way.x * e, max(v.cube.y * e - 4.9 * fall * fall, _Floor), way.z * e);
					col = rnd < 0.3 ? _Hot.rgb : rnd < 0.7 ? _Pale.rgb : _Gold.rgb;
					coverage = u < 0.85 ? 1.0 : 0.45;
				} else if (kind == 10) {
					// Flame: spreads out and licks upward, cooling.
					centre = float3(way.x * Approach(tc, 0.3), v.cube.y * Approach(tc, 0.45) + 0.35 * tc, way.z * Approach(tc, 0.3));
					float heat = (1.0 - u) * 0.95 + (rnd - 0.5) * 0.15;
					col = HeatColour(heat);
					coverage = HeatCoverage(heat);
				} else if (kind == 11) {
					// Spray: from its place, flung along part.xyz (a velocity, drag 2.6/s), sagging; flickers late.
					float3 fling = TurnY(part.xyz, sc);
					centre = way + fling * (Approach(tc, 1.0 / 2.6) / 2.6) - float3(0.0, 0.6 * tc * tc, 0.0);
					col = tc < 0.08 ? _Hot.rgb : part.w < 0.25 ? _Pale.rgb : part.w < 0.5 ? _Gold.rgb : part.w < 0.75 ? _Orange.rgb : _Red.rgb;
					if (!(frac(rnd * 7.3 + age * 14.0) < 0.55 || u < 0.55)) size = 0.0;
					coverage = u < 0.7 ? 1.0 : 0.6;
					partOffset = 0.0;
				} else if (kind == 12) {
					// Crackle: pops in, jitters sideways a few times a second, then drops out cube by cube.
					float grow = u < 0.05 ? 0.35 : u < 0.1 ? 0.7 : 1.0;
					float h = Hash(floor(age * 12.0) * 12.9898 + part.w * 78.233);
					float jitter = h < 0.35 ? (h / 0.175 - 1.0) * 0.45 : 0.0;
					centre = way * grow + float3(sc.y * jitter, 0.0, sc.x * jitter);   // along its turned x
					float dieAt = Hash(part.w * 91.7 + 3.1);
					if (u > 0.5 && dieAt < (u - 0.5) * 2.2) size = 0.0;
					if (frac(rnd * 11.3 + age * 17.0) >= 0.88) size = 0.0;
					col = rnd < 0.4 ? _Pale.rgb : rnd < 0.7 ? _Gold.rgb : rnd < 0.86 ? _Hot.rgb : _Coal.rgb;
				} else if (kind == 13) {
					// Vortex: whirls round the vertical (faster near the middle), then after part.w seconds
					// flies outward and drops to the floor.
					float whirl = tc * 9.0 / (length(way.xz) + 0.4);
					float2 whirlSC = float2(sin(whirl), cos(whirl));
					float fall = max(tc - part.w, 0.0);
					float3 turned = TurnY(way, whirlSC);
					centre = float3(turned.x * (fall * 1.8 + 1.0), max(v.cube.y + 0.3 * tc - 3.0 * fall * fall, _Floor), turned.z * (fall * 1.8 + 1.0));
					col = rnd < 0.45 ? _Pale.rgb : rnd < 0.8 ? _Gold.rgb : rnd < 0.93 ? _Orange.rgb : _Coal.rgb;
					coverage = (rnd < 0.45 ? 0.6 : 1.0) * (u < 0.8 ? 1.0 : 0.5);
				} else {
					// Flier: a little flapping sprite circling. cube = (start angle, height, orbit radius);
					// part = (its pixel across, pixel up, which wing frames it shows in (bit mask), its seed).
					float seed = part.w;
					float wobbleA = frac(seed * 3.31 + 0.71) * 6.283;
					float wobbleR = frac(seed * 7.13 + 0.17) * 6.283;
					float wobbleY = frac(seed * 13.7 + 0.53) * 6.283;
					float speed = (frac(seed * 7.13 + 0.17) * 1.5 + 1.7) * (frac(seed * 13.7 + 0.53) < 0.2 ? -1.0 : 1.0);
					float angle = speed * tc + v.cube.x + sin(tc * 2.3 + wobbleA) * 0.5;
					float leave = max(tc - (v.more.y - 0.8), 0.0);   // the last 0.8 s: flies off up and out
					float radius = Approach(tc, 0.22) * v.cube.z + sin(tc * 3.1 + wobbleR) * 0.22 + leave * (leave * 2.2 + 1.2);
					float height = v.cube.y * Approach(tc, 0.3) + 0.15 + sin(tc * 4.3 + wobbleY) * 0.2 + leave * (leave * 1.5 + 1.0);
					float2 orbit = float2(cos(angle), sin(angle)) * radius;
					centre = float3(orbit.x * sc.y - orbit.y * sc.x, height, orbit.x * sc.x + orbit.y * sc.y);

					// Its sprite faces the camera: lay its pixels out along the camera's sideways direction.
					float2 originXZ = GetObjectToWorldMatrix()._m03_m23;
					float2 toCam = GetCameraPositionWS().xz - (centre.xz * _Scale + originXZ);
					float2 side = normalize(float2(-toCam.y + 1e-4, toCam.x));
					cellOffset = float3(side.x * part.x * 0.5, part.y * 0.5, side.y * part.x * 0.5);

					// Wing frames 0, 1, 2, 1 (4 per flap); part.z's bit for the frame says if this pixel shows.
					float frame = floor(frac(age * 5.0 + seed * 3.7) * 4.0);
					float bit = frame > 2.5 ? 2.0 : exp2(frame);
					if (frac(floor(part.z / bit + 0.01) * 0.5) <= 0.25) size = 0.0;

					col = rnd < 0.3 ? _Coal.rgb : rnd < 0.9 ? _Red.rgb : _Hot.rgb;
					coverage = (u < 0.88 || rnd > 0.9) ? 1.0 : 0.5;
					partOffset = 0.0;
				}

				// Place it: the effect at the object's position (only its position is used), snapped to
				// the _Cell grid, then the cube's corner.
				float3 originWS = GetObjectToWorldMatrix()._m03_m13_m23;
				float3 positionWS = (centre + TurnY(partOffset, sc)) * _Scale + originWS;
				positionWS = floor(positionWS / _Cell + 0.5) * _Cell + cellOffset * _Cell;
				positionWS += v.positionOS.xyz * (_Cell * size * 0.5);
				o.positionCS = TransformWorldToHClip(positionWS);
				o.fogFactor = ComputeFogFactor(o.positionCS.z);

				// Flat block shading by face: top bright, bottom dark, sides between.
				half shade = v.normalOS.y > 0.5 ? 1.0h : v.normalOS.y < -0.5 ? 0.62h : abs(v.normalOS.x) > 0.5 ? 0.86h : 0.74h;
				o.color = col * shade;
				o.coverage = coverage;
				return o;
			}

			// 4x4 ordered-dither index (0..15): the bits of (x ^ y) and y, interleaved and reversed.
			uint Bayer4x4(uint2 p) {
				uint xy = p.x ^ p.y;
				return ((xy & 1u) << 3) | ((p.y & 1u) << 2) | (xy & 2u) | ((p.y >> 1) & 1u);
			}

			half4 frag(Varyings i) : SV_Target {
				UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
				float threshold = ((float)Bayer4x4((uint2)floor(i.positionCS.xy / _DotSize)) + 0.5) * 0.0625;
				clip(i.coverage - threshold - 0.001);
				half3 col = MixFog(i.color, i.fogFactor);
				return half4(col, 1.0h);
			}
			ENDHLSL
		}
	}
	FallBack Off
}
