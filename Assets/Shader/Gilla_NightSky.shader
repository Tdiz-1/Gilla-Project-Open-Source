// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Christmas update: the starry night seen through the cosy room's skylight. Drawn from the direction you
// look through the glass (so it doesn't swim as you move): a dark gradient from the horizon up, three
// layers of stars on grids over the faces of a cube round you (fine, finer and a few big bright ones),
// a soft moon, and a galaxy band: mottled, brighter toward its core, split by a dark dust lane, with a
// faint haze round it. _Ground darkens everything below the horizon to _GroundColour.
// All procedural (value-noise fbm, no textures), worked out per pixel.
Shader "Gilla/NightSky" {
	Properties {
		_Horizon ("Low sky", Color) = (0.022,0.042,0.11,1)
		_Zenith ("High sky", Color) = (0.004,0.009,0.03,1)
		_StarColour ("Stars", Color) = (1.6,1.7,2,1)
		_StarGrid ("Star cells per face", Float) = 240
		_StarDensity ("Share of cells with a star", Range(0, 0.1)) = 0.02
		_MoonDir ("Moon direction", Vector) = (0.3,0.92,0.22,0)
		_MoonColour ("Moon", Color) = (2.2,2.3,2.5,1)
		_BandNormal ("Galaxy plane normal", Vector) = (0.78,0.16,-0.6,0)
		_BandWidth ("Galaxy width", Range(0.05, 0.5)) = 0.2
		_BandStrength ("Galaxy brightness", Range(0, 3)) = 0.95
		_NebulaA ("Galaxy colour A", Color) = (0.06,0.18,0.68,1)
		_NebulaB ("Galaxy colour B", Color) = (0.03,0.36,0.85,1)
		_CoreColour ("Galaxy core", Color) = (0.48,0.72,1.2,1)
		_Ground ("Ground under the horizon (0 none)", Range(0, 1)) = 0
		_GroundColour ("Ground", Color) = (0.01,0.012,0.018,1)
	}
	SubShader {
		Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
		Pass {
			Name "Unlit"
			Tags { "LightMode"="UniversalForward" }
			Cull Back ZWrite On ZTest LEqual Blend One Zero
			HLSLPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#pragma multi_compile_instancing
			#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
			CBUFFER_START(UnityPerMaterial)
				half4 _Horizon;
				half4 _Zenith;
				half4 _StarColour;
				float _StarGrid;
				float _StarDensity;
				float4 _MoonDir;
				half4 _MoonColour;
				float4 _BandNormal;
				float _BandWidth;
				float _BandStrength;
				half4 _NebulaA;
				half4 _NebulaB;
				half4 _CoreColour;
				float _Ground;
				half4 _GroundColour;
			CBUFFER_END

			struct Attributes {
				float4 positionOS : POSITION;
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};
			struct Varyings {
				float4 positionCS : SV_POSITION;
				float3 positionWS : TEXCOORD0;
				UNITY_VERTEX_INPUT_INSTANCE_ID
				UNITY_VERTEX_OUTPUT_STEREO
			};
			Varyings vert(Attributes IN) {
				Varyings OUT = (Varyings)0;
				UNITY_SETUP_INSTANCE_ID(IN);
				UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
				UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
				OUT.positionWS = TransformObjectToWorld(IN.positionOS.xyz);
				OUT.positionCS = TransformWorldToHClip(OUT.positionWS);
				return OUT;
			}

			// 3D value noise (lattice hash in the 1/pi * 17 style), smooth 0..1.
			float Hash3(float3 p) {
				p = frac(p * 0.3183099 + 0.1) * 17.0;
				return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
			}
			float Noise3(float3 x) {
				float3 i = floor(x);
				float3 f = frac(x);
				float3 u = f * f * (3.0 - 2.0 * f);
				return lerp(lerp(lerp(Hash3(i + float3(0, 0, 0)), Hash3(i + float3(1, 0, 0)), u.x),
				                 lerp(Hash3(i + float3(0, 1, 0)), Hash3(i + float3(1, 1, 0)), u.x), u.y),
				            lerp(lerp(Hash3(i + float3(0, 0, 1)), Hash3(i + float3(1, 0, 1)), u.x),
				                 lerp(Hash3(i + float3(0, 1, 1)), Hash3(i + float3(1, 1, 1)), u.x), u.y), u.z);
			}
			// Fractal noise, normalised to 0..1 (octave weights 1/2, 1/4, ...).
			float Fbm(float3 p, int octaves) {
				float sum = 0.0, amp = 0.5, total = 0.0;
				[unroll] for (int o = 0; o < octaves; o++) {
					sum += amp * Noise3(p);
					total += amp;
					p = p * 2.03 + 17.1;
					amp *= 0.5;
				}
				return sum / total;
			}

			// 2D cell hash.
			float Hash2(float2 c) {
				float2 p = frac(c * float2(123.34, 456.21));
				p += dot(p, p + 45.32);
				return frac(p.x * p.y);
			}

			// Which face of a cube round you d points at, and where on it (-1..1).
			float2 CubeFace(float3 d, out float face) {
				float3 a = abs(d);
				if (a.x > a.y && a.x > a.z) { face = d.x > 0.0 ? 0.0 : 1.0; return d.zy / a.x; }
				if (a.y > a.z)              { face = d.y > 0.0 ? 2.0 : 3.0; return d.xz / a.y; }
				face = d.z > 0.0 ? 4.0 : 5.0;
				return d.xy / a.z;
			}

			// One star layer: the face split into cells of `cells` per unit, a star in some of them.
			// Returns the cell's hash (for its colour / twinkle), `disc` its brightness here.
			float StarCell(float2 uv, float face, float cells, float layer, float threshold, float radiusK,
			               out float4 r, out float disc) {
				float2 g = uv * cells;
				float h = Hash2(floor(g) + (face + layer) * 17.31 + cells);
				r = frac(h * float4(37.1, 71.3, 13.37, 53.1));
				float2 centre = r.xy * 0.5 + 0.25;
				disc = max(1.0 - length(frac(g) - centre) * radiusK, 0.0) * (r.z >= threshold ? 1.0 : 0.0);
				return h;
			}

			half4 frag(Varyings IN) : SV_Target {
				UNITY_SETUP_INSTANCE_ID(IN);
				UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);
				float3 d = normalize(IN.positionWS - GetCameraPositionWS());

				// --- The galaxy band ---
				float mottleA = Fbm(d * 5.1, 4);
				float mottleB = Fbm(d * 15.9 + 5.0, 3);
				float3 bn = normalize(_BandNormal.xyz);
				float across = dot(d, bn) + (mottleA - 0.5) * 0.06;   // ragged edges
				// Its core: toward the side of the plane facing up.
				float3 side = normalize(float3(0.0, 1.0, 0.0) - bn * bn.y);
				float core = pow(saturate(dot(d, side) * 0.5 + 0.5), 10.0);

				float width = ((mottleA - 0.5) * 0.5 + 0.85) * _BandWidth;
				float band = exp(-across * across / (width * width));
				float haze = exp(-across * across / (6.0 * width * width)) * 0.18 + 0.05;

				// The dark dust lane down its middle, wider at the core and broken up by noise.
				float lane = (across - 0.012 + (mottleB - 0.5) * 0.04) / (0.03 + 0.03 * core);
				float laneMask = exp(-lane * lane) * smoothstep(0.3, 0.7, Fbm(d * 9.3 + 11.0, 3));
				float dust = 1.0 - 0.8 * laneMask;

				float brightness = (1.1 * mottleA * mottleA * (mottleB * 0.8 + 0.6) + 0.25) * band * dust;
				float coreAmount = min(band * core * 1.6, 1.0);
				half3 nebula = lerp(_NebulaA.rgb, _NebulaB.rgb, (half)smoothstep(0.38, 0.62, Fbm(d * 3.3 + 31.0, 2)));
				half3 galaxy = lerp(nebula, _CoreColour.rgb, (half)coreAmount) * (half)(brightness * _BandStrength);

				// --- Sky: horizon to zenith, plus the galaxy and the haze round it ---
				half3 col = lerp(_Horizon.rgb, _Zenith.rgb, (half)pow(saturate(d.y), 0.6));
				col += galaxy * (half)(core * 0.9 + 0.6);
				float hazeMottle = Fbm(d * 3.9 + 50.0, 2);
				col += nebula * (half)(haze * hazeMottle * hazeMottle * _BandStrength);

				// --- Stars: more of them in the galaxy ---
				float face;
				float2 uv = CubeFace(d, face);
				float4 r;
				float disc;

				// Fine stars, twinkling.
				float h = StarCell(uv, face, _StarGrid, 0.0, 1.0 - _StarDensity * (band * 3.0 + 1.0), 2.6, r, disc);
				float twinkle = sin(_Time.y * (h * 3.0 + 1.3) + h * 40.0) * 0.35 + 0.65;
				half3 tint = lerp(half3(0.75h, 0.85h, 1.2h), half3(0.95h, 1.0h, 1.12h), (half)frac(h * 7.13));
				col += tint * _StarColour.rgb * (half)(disc * twinkle * (frac(h * 91.7) * 0.65 + 0.35));

				// Finer, faint stars, thick through the galaxy.
				StarCell(uv, face, _StarGrid * 2.3, 7.0, 1.0 - _StarDensity * (band * 9.0 * (mottleA + 0.5) + 0.6), 3.2, r, disc);
				col += _StarColour.rgb * (half)(disc * 0.3 * (r.w * 0.6 + 0.4));

				// A few big bright ones with a sharp core and a soft glow.
				h = StarCell(uv, face, _StarGrid * 0.35, 13.0, 1.0 - _StarDensity * 1.4, 1.4, r, disc);
				float shape = disc * disc * disc * 1.6 + pow(disc, 12.0) * 2.0;
				twinkle = sin(_Time.y * (h * 2.0 + 0.9) + h * 23.0) * 0.25 + 0.75;
				tint = lerp(half3(0.7h, 0.85h, 1.3h), half3(0.95h, 1.0h, 1.15h), (half)frac(h * 5.71));
				col += tint * _StarColour.rgb * (half)(shape * twinkle);

				// --- The moon: a disc with a soft glow round it ---
				float m = dot(d, normalize(_MoonDir.xyz));
				float mc = saturate(m);
				col += _MoonColour.rgb * (half)(smoothstep(0.99935, 0.9996, m) + pow(mc, 600.0) * 0.5 + pow(mc, 60.0) * 0.025);

				// --- The ground below the horizon ---
				half ground = (half)(smoothstep(0.0, 1.0, saturate(-25.0 * d.y)) * _Ground);
				col = lerp(col, _GroundColour.rgb, ground);
				return half4(col, 1.0h);
			}
			ENDHLSL
		}
	}
	FallBack Off
}
