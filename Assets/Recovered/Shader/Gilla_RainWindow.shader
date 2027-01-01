// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// A rainy night seen through a window pane. Everything is procedural, drawn on the glass itself:
//   - the night sky behind the glass (parallax through the pane), with clouds, a horizon glow and the ground
//   - lightning: every _FlashEvery seconds there may be a flash that lights the clouds, plus a forked bolt
//   - four layers of falling rain streaks at different depths outside
//   - beads of water stuck to the glass (they come and go) and drops running down it, leaving little beads behind
// The slow work (streak shapes, bead layout, drop shading, random numbers) is baked into textures by a script;
// the "(bake again)" properties, _Shine included, only feed that bake and are not read here.
// Glass space: u runs across the pane (horizontal, in metres), y is world height.
// Per-frame values that are the same for the whole pane (clock, flash) are worked out per vertex and passed flat.
Shader "Gilla/RainWindow" {
	Properties {
		_BaseColor ("Night", Color) = (0.05,0.09,0.22,1)
		_Rain ("Rain", Color) = (0.42,0.52,0.78,1)
		_Drop ("Drops", Color) = (0.72,0.82,1,1)
		_Flash ("Lightning", Color) = (0.5,0.56,0.84,1)
		_Amount ("Rain Amount (bake again)", Range(0, 1)) = 0.7
		_Fall ("Fall Speed (m/s)", Float) = 7
		_Slant ("Slant", Range(-0.5, 0.5)) = 0.1
		_Beads ("Drops On Glass", Range(0, 1)) = 0.6
		_DropSize ("Drop Size (bake again)", Range(0.5, 2)) = 1.35
		_Shine ("Drop Shine (bake again)", Range(0, 3)) = 1
		_FlashEvery ("Lightning Every (s)", Float) = 12
		_Clock ("Clock (s, below 0 live)", Float) = -1
		[NoScaleOffset] _StreakTex ("Baked Streaks", 2D) = "black" {}
		[NoScaleOffset] _BeadTex ("Baked Drops", 2D) = "black" {}
		[NoScaleOffset] _DropTex ("Baked Drop Shading", 2D) = "black" {}
		[NoScaleOffset] _RandomTex ("Baked Random", 2D) = "gray" {}
	}
	SubShader {
		Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" "IgnoreProjector"="True" }

		HLSLINCLUDE
		#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
		// The build's material block (as shipped; _Shine is bake-only and not in it).
		CBUFFER_START(UnityPerMaterial)
			half4 _BaseColor;
			half4 _Rain;
			half4 _Drop;
			half4 _Flash;
			float _Amount;
			float _Fall;
			float _Slant;
			float _Beads;
			float _DropSize;
			float _FlashEvery;
			float _Clock;
		CBUFFER_END
		TEXTURE2D(_StreakTex); SAMPLER(sampler_StreakTex);  // r = streak brightness, tiles
		TEXTURE2D(_BeadTex);   SAMPLER(sampler_BeadTex);    // beads on glass: x = lens, y = highlight, z = big/small cell, w = coverage
		TEXTURE2D(_DropTex);   SAMPLER(sampler_DropTex);    // xy = drop shading (lens, highlight) by position in drop, z = clouds
		TEXTURE2D(_RandomTex);                              // 64x64 random numbers, read with Load
		#include "../../Shader/GillaCore.hlsl"

		// Integer hash of a 2D cell (signed cells are offset by 32768 so negatives hash too).
		uint RainHash(int2 p)
		{
			uint2 q = uint2(p + 32768) * uint2(1597334677u, 3812015801u);
			uint n = (q.x ^ q.y) * 1597334677u;
			n ^= n >> 16;
			n *= 2246822519u;
			n ^= n >> 13;
			return n;
		}
		float RainHash01(int2 p) { return RainHash(p) * (1.0 / 4294967296.0); }

		// 1D value noise along x (linear between cells), one independent line per row.
		float RainNoise(float x, float row)
		{
			float i = floor(x);
			return lerp(RainHash01(int2(i, row)), RainHash01(int2(i + 1.0, row)), x - i);
		}

		half4 RainRandom(int x, int y) { return LOAD_TEXTURE2D(_RandomTex, int2(x & 63, y & 63)); }
		ENDHLSL

		Pass {
			Name "RainWindow"
			Tags { "LightMode"="UniversalForward" }
			Cull Back ZWrite On ZTest LEqual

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
				float4 glass : TEXCOORD0;                    // x = u, y = height, z = u slanted with the rain, w = fog factor
				float4 view : TEXCOORD1;                     // camera to pixel: x = across, y = up, z = into the pane, w = across slanted
				nointerpolation float4 streakScroll : TEXCOORD2; // scroll of the four rain layers
				nointerpolation float4 flash : TEXCOORD3;    // x = flash brightness, y = flash number, z = seconds into the flash, w = cloud drift
				nointerpolation float2 clock : TEXCOORD4;    // x = seconds (wraps every hour), y = bead clock
				UNITY_VERTEX_INPUT_INSTANCE_ID
				UNITY_VERTEX_OUTPUT_STEREO
			};

			Varyings vert (Attributes v) {
				Varyings o = (Varyings)0;
				UNITY_SETUP_INSTANCE_ID(v);
				UNITY_TRANSFER_INSTANCE_ID(v, o);
				UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
				float3 positionWS = TransformObjectToWorld(v.positionOS.xyz);
				o.positionCS = TransformWorldToHClip(positionWS);
				float3 normalWS = normalize(TransformObjectToWorldNormal(v.normalOS));

				// Horizontal direction along the pane.
				float2 across = normalize(float2(normalWS.z, -normalWS.x) + float2(1e-5, 0.0));
				float u = dot(positionWS.xz, across);
				o.glass = float4(u, positionWS.y, u + positionWS.y * _Slant, ComputeFogFactor(o.positionCS.z));

				float3 rel = positionWS - _WorldSpaceCameraPos.xyz;
				float relU = dot(rel.xz, across);
				o.view = float4(relU, rel.y, dot(rel, -normalWS), relU + rel.y * _Slant);

				// Clock: live time, or a fixed _Clock for stills. It wraps every hour to keep precision.
				float hour = fmod((_Clock < 0.0 ? _Time.y : _Clock) / 3600.0, 1.0);
				float t = hour * 3600.0;
				o.streakScroll = frac(t * _Fall * float4(0.0602564141, 0.0825320482, 0.102424756, 0.152714938)
				                      + float4(0.13, 0.41, 0.67, 0.89));

				// Lightning: one chance per _FlashEvery seconds (70% of periods flash), at a random moment in it.
				float period = max(_FlashEvery, 2.0);
				float flashIndex = floor(t / period);
				float sinceStart = t - flashIndex * period;
				float flashTime = sinceStart - RainHash01(int2(flashIndex, 1234)) * (period - 1.8);
				bool flashes = RainHash01(int2(flashIndex, 99)) >= 0.3;
				// Three quick pulses, then a short afterglow.
				float3 pulse = max(1.0 - abs(flashTime - float3(0.03, 0.2, 0.34)) * float3(20.0, 25.0, 20.0), 0.0);
				float flash = pulse.x + pulse.y * 0.75 + pulse.z * 0.55;
				flash += (flashTime >= 0.34 ? 0.3 : 0.0) * exp(-4.0 * (flashTime - 0.34));
				flash = min(flash, 1.0) * (flashTime >= 0.0 ? 1.0 : 0.0) * (flashTime <= 1.6 ? 1.0 : 0.0);
				o.flash = float4(flashes ? flash : 0.0, flashIndex, flashTime, frac(hour * 5.67));
				o.clock = float2(t, hour * 108.0);
				return o;
			}

			half4 frag (Varyings i) : SV_Target {
				UNITY_SETUP_INSTANCE_ID(i);
				UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
				half flash = i.flash.x;

				// Direction through the pane, per metre of depth beyond it (the sky is "far", so this is pure parallax).
				float depth = max(length(i.view.xyz) * 0.12, i.view.z);
				float4 ray = i.view.xywy / depth;          // x = across, y = up, z = across slanted, w = up
				// Pixel footprint on the glass, in metres, for anti-aliasing.
				float2 fwGlass = abs(ddx(i.glass.xy)) + abs(ddy(i.glass.xy));
				float footprint = max(length(fwGlass) * 0.6, 1e-5);

				// ---- Sky: clouds, horizon glow, dark ground below the horizon ----
				half cloud = SAMPLE_TEXTURE2D(_DropTex, sampler_DropTex, ray.xy * float2(0.2625, 0.5775) + float2(i.flash.w, 0.0)).z;
				half horizon = exp(-3.5h * abs(ray.y));
				half ground = smoothstep(0.03h, -0.09h, ray.y);
				half4 k = horizon * half4(0.45h, 0.4h, 0.2h, 0.5h) + half4(0.6h, 0.5h, 0.18h, 0.15h);
				half skyLight = lerp(cloud * 0.5h + k.x, k.y, ground);
				half cloudFlash = lerp(smoothstep(0.3h, 0.8h, cloud) * 0.62h + k.z, k.w, ground);
				half flashLight = cloudFlash * flash;
				half3 col = _BaseColor.rgb * (skyLight * (1.0h - flashLight)) + _Flash.rgb * (flashLight * (1.0h - ground * 0.55h));

				// ---- Lightning bolt, during the first part of a flash ----
				if (flash > 0.02h && i.flash.z < 0.42) {
					float aa = footprint / depth;
					float flashIndex = floor(i.flash.y);
					float sx = ray.x + RainHash01(int2(flashIndex, 7)) * 1.35;
					// The sky is cut into 1.35 wide cells; each may hold a bolt.
					float cell = floor(sx / 1.35);
					uint cellHash = RainHash(int2(floor(flashIndex * 7.0 + 3.0), cell));
					float4 bytes = float4(cellHash & 255u, (cellHash >> 8) & 255u, (cellHash >> 16) & 255u, cellHash >> 24);
					float row = cell * 5.0 + flashIndex * 13.0;
					float bx = sx - (cell + 0.3 + bytes.x * (0.4 / 255.0)) * 1.35;

					// Main channel: three octaves of jitter up its height.
					float jag = (RainNoise(ray.y * 7.0, floor(row)) - 0.5) * 0.16
					          + (RainNoise(ray.y * 27.0, floor(row + 1.0)) - 0.5) * 0.07
					          + (RainNoise(ray.y * 83.0, floor(row + 2.0)) - 0.5) * 0.026;
					float d = abs(bx - jag);
					float bolt = saturate((0.0022 - d) / aa + 0.5) + exp(-55.0 * d) * 0.35 + exp(-12.0 * d) * 0.14;

					// A fork leaves the channel at a random height and angles off to one side.
					float forkY = 0.22 + bytes.y * (0.25 / 255.0);
					float below = forkY - ray.y;
					float side = bytes.z > 127.5 ? 1.0 : -1.0;
					float fork = (RainNoise(forkY * 7.0, floor(row)) - 0.5) * 0.16 + below * side * 0.7;
					fork += (RainNoise(ray.y * 29.0, floor(row + 3.0)) - 0.5) * 0.06 * saturate(below * 12.0);
					float fd = abs(bx - fork);
					float forkMask = (below >= 0.0 ? 1.0 : 0.0) * saturate(1.0 - below * 4.5);
					float forkGlow = (saturate((0.00132 - fd) / aa + 0.5) * 0.8 + exp(-70.0 * fd) * 0.25) * forkMask;

					float light = max(forkGlow, bolt);
					light *= smoothstep(-0.01, 0.03, ray.y);       // only above the horizon
					light *= bytes.w >= 25.5 ? 1.0 : 0.0;          // about 90% of cells have a bolt
					col += light * float3(0.8, 0.88, 1.0) * smoothstep(0.15h, 0.6h, flash);
				}

				// ---- Rain outside: four streak layers at different depths, scrolling down ----
				float bias = -0.6;
				half streaks =
					  SAMPLE_TEXTURE2D_BIAS(_StreakTex, sampler_StreakTex, (ray.zw * 7.0  + i.glass.zy) * float2(0.15625, 0.0641025677) + float2(0.0,  i.streakScroll.x), bias).x * 0.5h
					+ SAMPLE_TEXTURE2D_BIAS(_StreakTex, sampler_StreakTex, (ray.zw * 3.2  + i.glass.zy) * float2(0.240384609, 0.0801282078) + float2(0.29, i.streakScroll.y), bias).x * 0.65h
					+ SAMPLE_TEXTURE2D_BIAS(_StreakTex, sampler_StreakTex, (ray.zw * 1.3  + i.glass.zy) * float2(0.3125, 0.104515053) + float2(0.58, i.streakScroll.z), bias).x * 0.75h
					+ SAMPLE_TEXTURE2D_BIAS(_StreakTex, sampler_StreakTex, (ray.zw * 0.35 + i.glass.zy) * float2(0.260416657, 0.141402721) + float2(0.87, i.streakScroll.w), bias).x * 0.8h;
				col += _Rain.rgb * (saturate(streaks) * (flash * 1.2h + 0.75h));

				// ---- Beads stuck on the glass ----
				// drops: x = lens (light bent through the water), y = highlight, z = how much of the view the water covers.
				float lod = log2(footprint * 2895.92749) - 0.7;
				float2 beadUV = i.glass.xy * 2.40384603;
				beadUV.x += floor(beadUV.y) * 0.375;           // offset each row so the tiling doesn't line up
				float beadLod = max(lod, 0.0);
				half4 bead = SAMPLE_TEXTURE2D_LOD(_BeadTex, sampler_BeadTex, beadUV, beadLod);
				bool bigBead = bead.z >= 0.5h;
				half3 cellKind = bigBead ? half3(8.0h, 31.0h, 0.85h) : half3(24.0h, 0.0h, 1.0h);   // cells per tile, random row, share
				float2 beadCell = floor(beadUV * cellKind.x);
				half3 beadRnd = RainRandom((int)(cellKind.y + beadCell.x), (int)beadCell.y).xyz;
				// Each bead lives a while, then the next life of that cell may or may not have one.
				float beadPhase = i.clock.y * (beadRnd.y * 0.6h + 0.6h) + beadRnd.x;
				float beadLife = floor(beadPhase);
				float beadAge = beadPhase - beadLife;
				float beadShow = saturate(min(beadAge * 20.0, (1.0 - beadAge) * 10.0));
				float beadShare = cellKind.z * _Beads;
				beadShow *= beadShare >= frac(beadLife * 0.618 + beadRnd.z) ? 1.0 : 0.0;
				// Far away the beads are smaller than a pixel: use their average instead.
				float beadAmount = lerp(beadShow, _Beads * cellKind.z, saturate(lod * 0.8 - 2.4));
				half3 drops = half3(bead.x, bead.y * (1.0h + 0.15h * min(beadLod, 2.0)), bead.w) * beadAmount;

				// ---- Drops running down the glass, only up close ----
				half near = saturate(3.0 - footprint * 500.0);
				if (near > 0.0h) {
					float4 wobbleY = i.glass.xyyy * float4(11.1111107, 8.0, 21.0, 53.0);
					float column = floor(wobbleY.x);                  // 9 cm wide columns
					half3 colRnd = RainRandom((int)column, 11).yzw;
					// Each column's drops fall at their own speed, with a little stutter.
					float fall = i.clock.x * (colRnd.x * 0.15h + 0.07h) + colRnd.y * 40.0h;
					fall += sin(fall * 15.0 + colRnd.z * 6.3h) * 0.05;
					float along = fall + i.glass.y;
					float slot = floor(along / 1.4);                  // one drop per 1.4 m of column
					along -= slot * 1.4;
					half4 dropRnd = RainRandom((int)column, (int)(slot + 20.0));
					float exists = (_Amount * 0.5 + 0.4) >= dropRnd.w ? 1.0 : 0.0;

					float dy = along - 0.08 - dropRnd.z * 0.3;        // above the drop's head is positive
					float size = (dropRnd.y * 0.0045h + 0.0065h) * _DropSize;
					float wiggle = dot(sin(dropRnd.xyz * 6.3 + wobbleY.yzw), float3(0.011, 0.006, 0.0025));
					float dx = i.glass.x - (column + 0.42 + dropRnd.x * 0.16) * 0.09 - wiggle;

					// The head: a teardrop, narrow and longer on top.
					float2 q = float2(dx, dy) / size;
					float2 headShape = float2(q.x * (saturate(q.y) * 0.3 + 1.0), q.y * (q.y > 0.0 ? 0.56 : 0.9));
					float head = saturate((1.0 - length(headShape)) * size / footprint + 0.5) * saturate(size / footprint);

					// The wet trail it leaves above itself.
					float across = abs(dx) / size;
					float trailOn = (dy >= 0.0 ? 1.0 : 0.0) * exists * saturate(1.0 - dy * 1.1111);
					half trail = trailOn * smoothstep(1.2h, 0.6h, across);
					half trailDark = min(trail * 3.0h, 1.0h);
					half trailLit = trail * (smoothstep(0.3h, 0.85h, across) * 0.55h + 0.45h);

					// Small beads left behind in the trail.
					float beadRow = floor(i.glass.y * 47.6190491);
					half4 trailRnd = RainRandom((int)(column * 3.0 + 5.0), (int)beadRow);
					float by = i.glass.y - (beadRow + 0.35 + trailRnd.x * 0.3) * 0.021;
					float aboveHead = dy - by;
					float bsize = size * (trailRnd.y * 0.4h + 0.22h) * saturate(1.0 - aboveHead * 1.1111);
					bsize = clamp(bsize, 1e-5, 0.00714);
					float2 bq = float2(dx - (trailRnd.z - 0.5h) * 0.003, by) / bsize;
					float trailBead = saturate((1.0 - length(bq)) * bsize / footprint + 0.5) * min(bsize / footprint, 1.0);
					trailBead *= aboveHead >= size * 1.4 ? 1.0 : 0.0;
					trailBead = trailRnd.w <= 0.85h ? trailBead : 0.0;

					float2 shapeUV = head < trailBead ? bq : headShape;
					half cover = max(trailBead, head) * exists;
					half2 shade = SAMPLE_TEXTURE2D_LOD(_DropTex, sampler_DropTex, saturate(shapeUV * 0.4 + 0.5), 0).xy * cover;

					// The trail brightens what is behind it a little.
					col += (col * 0.5h + _Drop.rgb * 0.018h) * (trailLit * near);
					half keep = (1.0h - near * trailDark) * (1.0h - cover * near);
					drops = drops * keep + near * half3(shade, cover);
				}

				// ---- Put it together: water hides the view, bends light and catches highlights ----
				col = col * (1.0h - drops.z) + _BaseColor.rgb * (drops.x * 3.0h * (1.0h - flash * 0.8h));
				col += _Flash.rgb * (drops.x * drops.x * 3.2h * flash);
				col += _Drop.rgb * drops.y;
				col = MixFog(col, i.glass.w);
				return half4(col, 1.0h);
			}
			ENDHLSL
		}

		Pass {
			Name "DepthOnly"
			Tags { "LightMode"="DepthOnly" }
			ZWrite On ZTest LEqual ColorMask R Cull Back
			HLSLPROGRAM
			#pragma vertex GillaDepthVert
			#pragma fragment GillaDepthFrag
			#pragma multi_compile_instancing
			ENDHLSL
		}
	}
	FallBack Off
}
