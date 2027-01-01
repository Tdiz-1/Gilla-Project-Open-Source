// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// The tablet's screen (GillaTablet): a map of the floor round it, drawn from the map GillaTablet scans
// (_MapTex: a world-anchored grid of cells that wraps, Cells x Cells, a cell _CellSize m, its colours
// floor / wall / another floor / a drop, its alpha 0 where nothing's known yet), turned so the screen's
// up is the way the tablet points (_Up: world x, z) and centred on it (_Centre: world x, z, and the
// floor's height). Half the screen's height is _Range m; its width _Aspect of that. Everything's drawn
// in _Ink on _Back, walls brightest, with the dots over it (_Dots: world x, z and the kind: 0 you,
// 1 another player, 2 a monster; _DotCount of them, set by GillaTablet, not properties), and it fades
// to black as it's switched off (_Power). Self-lit, single pass, stereo instanced (Quest).
Shader "Gilla/TabletMap" {
	Properties {
		_MapTex ("Map (GillaTablet's)", 2D) = "black" {}
		_Cells ("Map Cells Across", Float) = 64
		_CellSize ("Cell (m)", Float) = 0.5
		_Range ("Half The Screen's Height (m)", Float) = 12
		_Aspect ("Screen's Width / Height", Float) = 0.75
		_Ink ("Map Colour", Vector) = (0.25,0.95,0.45,1)
		_Back ("Background", Vector) = (0.004,0.018,0.01,1)
		_Power ("On", Range(0, 1)) = 1
		_Centre ("Where (world x, z) and the floor's height", Vector) = (0,0,0,0)
		_Up ("The Screen's Up (world x, z)", Vector) = (0,1,0,0)
	}
	SubShader {
		Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }

		HLSLINCLUDE
		#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
		#define TABLET_MOST_DOTS 16
		CBUFFER_START(UnityPerMaterial)
			float4 _MapTex_ST;
			float _Cells;
			float _CellSize;
			float _Range;
			float _Aspect;
			half4 _Ink;
			half4 _Back;
			half _Power;
			float4 _Centre;
			float4 _Up;
		CBUFFER_END
		// set by GillaTablet every frame (not properties: arrays can't be)
		float4 _Dots[TABLET_MOST_DOTS];
		float _DotCount;
		TEXTURE2D(_MapTex); SAMPLER(sampler_MapTex);
		#include "GillaCore.hlsl"
		ENDHLSL

		Pass {
			Name "Unlit"
			Tags { "LightMode"="UniversalForward" }
			Cull Back
			ZWrite On
			Blend Off

			HLSLPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#pragma multi_compile_instancing

			struct Attributes {
				float4 positionOS : POSITION;
				float2 uv : TEXCOORD0;
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};

			struct Varyings {
				float4 positionCS : SV_POSITION;
				float2 uv : TEXCOORD0;
				UNITY_VERTEX_INPUT_INSTANCE_ID
				UNITY_VERTEX_OUTPUT_STEREO
			};

			Varyings vert(Attributes IN) {
				Varyings OUT = (Varyings)0;
				UNITY_SETUP_INSTANCE_ID(IN);
				UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
				UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
				OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
				OUT.uv = IN.uv;
				return OUT;
			}

			// A round dot of radius r (m) at d (m from it): 1 inside, soft at its edge.
			half Dot(float d, float r, float soft) {
				return (half)(1.0 - smoothstep(r - soft, r + soft, d));
			}

			half4 frag(Varyings IN) : SV_Target {
				UNITY_SETUP_INSTANCE_ID(IN);
				UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);
				float range = max(_Range, 0.5);
				// the screen's way up and right, flat in the world (x, z)
				float2 up = _Up.xy;
				up = dot(up, up) > 1e-6 ? normalize(up) : float2(0.0, 1.0);
				float2 right = float2(up.y, -up.x);
				float2 s = (IN.uv - 0.5) * 2.0;                // -1..1 across the screen
				float2 off = right * (s.x * range * max(_Aspect, 0.05)) + up * (s.y * range);
				float2 world = _Centre.xy + off;
				float dist = length(off);
				float metrePerPixel = range * 2.0 * max(fwidth(IN.uv.y), 1e-5);

				// the map: its cell here (point sampled, wrapping as GillaTablet writes it)
				float cell = max(_CellSize, 0.05);
				float cells = max(_Cells, 1.0);
				float2 mapUV = world / (cell * cells);
				half4 m = SAMPLE_TEXTURE2D_LOD(_MapTex, sampler_MapTex, mapUV, 0);
				half bright = dot(m.rgb, half3(0.3h, 0.59h, 0.11h));
				half known = m.a * (half)(1.0 - smoothstep(range * 0.92, range, dist));
				half3 ink = _Ink.rgb;
				half3 col = _Back.rgb;
				col = lerp(col, ink * saturate(bright * 1.7h + 0.05h), known);
				// walls brighter still (a little bloom to them), and a faint grid of metres
				col += ink * (half)saturate((bright - 0.7h) * 3.0h) * 0.35h * known;
				float2 g = abs(frac(world / 2.0 + 0.5) - 0.5) * 2.0;   // every 2 m
				half grid = (half)(1.0 - smoothstep(0.0, metrePerPixel * 1.5 / 2.0, min(g.x, g.y)));
				col += ink * grid * 0.06h;
				// the edge of what it reaches
				half ring = (half)(1.0 - smoothstep(0.0, metrePerPixel * 1.5, abs(dist - range * 0.96)));
				col += ink * ring * 0.25h;

				// the dots: you (white), the others (the ink, bright), the monsters (red, pulsing)
				float r = max(range * 0.03, 0.18);
				float soft = metrePerPixel;
				int count = (int)min(_DotCount, (float)TABLET_MOST_DOTS);
				[loop]
				for (int i = 0; i < count; i++) {
					float4 d = _Dots[i];
					float dd = length(world - d.xy);
					int kind = (int)(d.z + 0.5);
					if (kind == 0) {
						half a = Dot(dd, r * 1.15, soft);
						half rim = Dot(dd, r * 1.6, soft) - Dot(dd, r * 1.35, soft);
						col = lerp(col, half3(1.0h, 1.0h, 1.0h), a);
						col = lerp(col, half3(1.0h, 1.0h, 1.0h), rim * 0.6h);
					} else if (kind == 2) {
						half pulse = 0.75h + 0.25h * (half)sin(_Time.y * 8.0);
						half a = Dot(dd, r * 1.25, soft);
						col = lerp(col, half3(1.0h, 0.16h, 0.1h) * pulse, a);
					} else {
						half a = Dot(dd, r, soft);
						col = lerp(col, saturate(ink * 1.4h + 0.15h), a);
					}
				}

				// a screen's look: scan lines, darker at its edges, and switched on or off
				half scan = 0.9h + 0.1h * (half)step(0.5, frac(IN.uv.y * 160.0));
				float2 e = abs(IN.uv - 0.5) * 2.0;
				half edge = (half)(1.0 - smoothstep(0.85, 1.0, max(e.x, e.y)) * 0.5);
				half on = saturate(_Power);
				col *= scan * edge;
				col = lerp(half3(0.0h, 0.0h, 0.0h), col, on);
				return half4(col, 1.0h);
			}
			ENDHLSL
		}

		Pass {
			Name "DepthOnly"
			Tags { "LightMode"="DepthOnly" }
			ZWrite On ColorMask R Cull Back
			HLSLPROGRAM
			#pragma vertex GillaDepthVert
			#pragma fragment GillaDepthFrag
			#pragma multi_compile_instancing
			ENDHLSL
		}
	}
	Fallback Off
}
