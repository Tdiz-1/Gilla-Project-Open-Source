// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

Shader "Gilla/Dither" {
	Properties {
		_MainTex ("Picture", 2D) = "white" {}
		_Tint ("Tint", Vector) = (1,1,1,1)
		_Cells ("Pixels across, down", Vector) = (160,160,0,0)
		_Lod ("Mip level to read (the source's size over the pixels')", Float) = 0
		_Levels ("Levels a channel", Float) = 6
		_Gain ("Brightness", Range(0, 1)) = 1
		_Reveal ("Reveal from the middle", Range(0, 1.5)) = 1.5
		_Glitch ("Glitch shove (pixels)", Float) = 0
		_GlitchBand ("Glitch band (middle, half height, 0 to 1)", Vector) = (0.5,0.05,0,0)
	}
	SubShader {
		Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }

		// The loading screen's floating panel (GillaLoading): a transparent quad, so no depth,
		// shadow or Meta passes.
		Pass {
			Name "Unlit"
			Tags { "LightMode"="UniversalForward" }
			Blend SrcAlpha OneMinusSrcAlpha
			ZWrite Off
			Cull Back

			HLSLPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#pragma multi_compile_instancing
			#pragma multi_compile_fog
			#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

			TEXTURE2D(_MainTex);
			SAMPLER(sampler_MainTex);

			CBUFFER_START(UnityPerMaterial)
				float4 _MainTex_ST;
				half4 _Tint;
				float4 _Cells;
				float _Lod;
				half _Levels;
				half _Gain;
				half _Reveal;
				float _Glitch;
				float4 _GlitchBand;
			CBUFFER_END

			struct Attributes {
				float4 positionOS : POSITION;
				float2 uv : TEXCOORD0;
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};

			struct Varyings {
				float4 positionCS : SV_POSITION;
				float3 uvFog : TEXCOORD0;   // xy = uv, z = fog
				UNITY_VERTEX_INPUT_INSTANCE_ID
				UNITY_VERTEX_OUTPUT_STEREO
			};

			Varyings vert (Attributes v) {
				Varyings o = (Varyings)0;
				UNITY_SETUP_INSTANCE_ID(v);
				UNITY_TRANSFER_INSTANCE_ID(v, o);
				UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
				o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
				o.uvFog.xy = TRANSFORM_TEX(v.uv, _MainTex);
				o.uvFog.z = ComputeFogFactor(o.positionCS.z);
				return o;
			}

			// 4x4 ordered-dither threshold (0..15 + 0.5) / 16, from the cell's integer position.
			// Built from its bits instead of a lookup table (dynamically indexed arrays spill to
			// memory on mobile GPUs); & 3 is also a true modulo for negative cells.
			half Bayer4(float2 cell)
			{
				uint2 q = (uint2)(int2)cell & 3u;
				uint x = q.x ^ q.y;
				uint m = ((x & 1u) << 3) | ((q.y & 1u) << 2) | (x & 2u) | (q.y >> 1);
				return (half(m) + 0.5h) * (1.0h / 16.0h);
			}

			half4 frag (Varyings i) : SV_Target {
				UNITY_SETUP_INSTANCE_ID(i);
				UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
				float2 cells = max(_Cells.xy, 1.0);
				float2 uv = i.uvFog.xy;

				// Glitch: shove rows inside the band sideways by whole pixels
				float inBand = step(abs(uv.y - _GlitchBand.x), max(_GlitchBand.y, 1e-5));
				uv.x += inBand * _Glitch / cells.x;

				float2 cell = floor(uv * cells);
				float2 cuv = (cell + 0.5) / cells;

				// Point-sampled cell centres with an explicit mip (implicit derivatives jump at
				// every cell edge and would pick the wrong mip there).
				half4 col = SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, cuv, _Lod) * _Tint;
				col.rgb *= _Gain;

				// Ordered dither + quantize
				half steps = max(_Levels, 2.0h) - 1.0h;
				half d = Bayer4(cell);
				col.rgb = floor(saturate(col.rgb) * steps + d) / steps;

				// Reveal from the middle (cell-stepped, dithered edge)
				float r = length(cuv - 0.5) * 2.0;
				col.a *= step(r, _Reveal + (d - 0.5h) * 0.1h);

				col.rgb = MixFog(col.rgb, i.uvFog.z);
				return col;
			}
			ENDHLSL
		}
	}
	FallBack Off
}
