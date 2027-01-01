// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

Shader "Hidden/Gilla/WaterSim" {
	// One step of the splash-wave height field, run by GillaWaterSim with
	// Graphics.Blit(front, back, mat): 256 x 256 cells of 1/8 m that follow the camera.
	//   _MainTex   last step's state (Graphics.Blit's source): R = height, G = vertical speed
	//   _Shift     how far the window moved since that step, in uv (whole cells)
	//   _SimRect   the window's world corner (x, z) in metres, then its size (32 m)
	//   _SolidTex  the pool's foam map (R = distance to its edge / a pillar, 0 = solid)
	//   _SolidRect the foam map's world corner (x, z), then 1 / its size
	//   _C         how quick waves spread; _Damp: speed kept each step; _Keep: height kept each step
	//   _Drops     up to 8 splashes (x, z, radius m, depth), _DropCount of them
	// The result is published as _GillaWaveTex / _GillaWaveRect for Gilla/DotWater.
	Properties {
		_MainTex ("", 2D) = "black" {}
	}
	SubShader {
		Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
		ZWrite Off ZTest Always Cull Off Blend Off

		Pass {
			Name "WaterSim"
			HLSLPROGRAM
			#pragma vertex Vert
			#pragma fragment Frag
			#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

			TEXTURE2D(_MainTex);
			TEXTURE2D(_SolidTex);

			CBUFFER_START(UnityPerMaterial)
				float4 _MainTex_ST;
				float4 _MainTex_TexelSize;
				float4 _Shift;
				float4 _SimRect;
				float4 _SolidRect;
				float _C;
				float _Damp;
				float _Keep;
				float _DropCount;
			CBUFFER_END
			float4 _Drops[8];

			// Graphics.Blit draws a quad with an ortho matrix and binds the source as _MainTex,
			// so this uses the mesh path (not Blit.hlsl's procedural Vert / _BlitTexture, which
			// Graphics.Blit never sets). Blit keeps uv orientation consistent on every API, so
			// uv -> world below matches what DotWater samples.
			struct Attributes {
				float4 positionOS : POSITION;
				float2 uv : TEXCOORD0;
			};
			struct Varyings {
				float4 positionCS : SV_POSITION;
				float2 uv : TEXCOORD0;
			};

			Varyings Vert(Attributes v)
			{
				Varyings o;
				o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
				o.uv = v.uv;
				return o;
			}

			float4 Frag(Varyings i) : SV_Target
			{
				float2 uv = i.uv;
				float2 texel = _MainTex_TexelSize.xy;

				// The window follows the camera: this cell was at uv + _Shift last step.
				float2 src = uv + _Shift.xy;
				float inside = all(abs(src - 0.5) < 0.5) ? 1.0 : 0.0;   // newly uncovered cells start flat
				float2 c = SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_PointClamp, src, 0).rg;
				float l = SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_PointClamp, src - float2(texel.x, 0), 0).r;
				float r = SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_PointClamp, src + float2(texel.x, 0), 0).r;
				float d = SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_PointClamp, src - float2(0, texel.y), 0).r;
				float u = SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_PointClamp, src + float2(0, texel.y), 0).r;

				// Wave equation, semi-implicit: speed follows the neighbours' average, height follows speed.
				// (_C = 0.22 spreads at about 2 m/s with 1/8 m cells at 72 steps a second.)
				float vel = (c.g + ((l + r + d + u) * 0.25 - c.r) * _C) * _Damp;
				float h = (c.r + vel) * _Keep;

				// Splashes push the water down in a smooth dimple
				float2 world = _SimRect.xy + uv * _SimRect.z;
				int count = min((int)_DropCount, 8);
				[loop] for (int k = 0; k < count; k++)
				{
					float4 drop = _Drops[k];
					float2 dd = world - drop.xy;
					float f = saturate(1.0 - dot(dd, dd) / max(drop.z * drop.z, 1e-4));
					h -= drop.w * f * f;
				}

				// Pool edges and pillars hold the water still (and reflect the waves)
				float solid = SAMPLE_TEXTURE2D_LOD(_SolidTex, sampler_LinearClamp, (world - _SolidRect.xy) * _SolidRect.zw, 0).r;
				float wet = step(0.02, solid) * inside;
				return float4(h * wet, vel * wet, 0, 0);
			}
			ENDHLSL
		}
	}
	Fallback Off
}
