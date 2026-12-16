// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

Shader "Gilla/VoxelFx" {
	// The cubes of a blast (GillaBlast: Gilla_FxVoxelBall) or a fuse's sparks (GillaDynamite: Gilla_FxVoxelBud).
	// The meshes are made of cubes, 24 vertices each: a vertex's position is its corner of the cube (+-1), and
	// every vertex of a cube carries the cube's own numbers (the same in all 24):
	//   TEXCOORD0  xyz: where it goes (m; a spark's: its launch velocity, m/s), w: what it is
	//              0 fireball, 1 spark, 2 smoke, 3 flash
	//   TEXCOORD1  x: delay (s), y: life (s), z: size (in _Cell), w: a random number 0..1
	// Each cube is placed, sized and coloured from those and _Age (seconds since it went off; below 0 nothing
	// is drawn). Fire, sparks and the flash glow (added light); smoke darkens what's behind it (premultiplied
	// alpha, so both draw in one pass). GillaBlast / GillaDynamite set _Age and _Turn (a random turn about the
	// vertical) through a MaterialPropertyBlock. No Meta pass: never baked.
	Properties {
		_Cell ("Cube Size Unit (m)", Float) = 0.125
		_DotSize ("(unused)", Range(1, 4)) = 2
		_Age ("How Long Since It Went Off (s; before that, nothing)", Float) = -1
		_Turn ("Turned About The Vertical (cos, sin)", Vector) = (1,0,0,0)
		_Glow ("Brightness", Range(0, 4)) = 1.4
	}
	SubShader {
		Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }

		HLSLINCLUDE
		#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
		CBUFFER_START(UnityPerMaterial)
			float _Cell;
			float _DotSize;
			float _Age;
			float4 _Turn;
			half _Glow;
		CBUFFER_END
		ENDHLSL

		Pass {
			Name "VoxelFx"
			Tags { "LightMode"="UniversalForward" }
			Blend One OneMinusSrcAlpha
			ZWrite Off
			// the meshes' cubes are wound inside out: both sides drawn
			Cull Off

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
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};

			struct Varyings {
				float4 positionCS : SV_POSITION;
				half4 color : TEXCOORD0;   // premultiplied: rgb light added, a how much of what's behind it hides
				float fog : TEXCOORD1;
				UNITY_VERTEX_OUTPUT_STEREO
			};

			float3 Turned(float3 p)
			{
				float2 cs = _Turn.xy * rcp(max(length(_Turn.xy), 1e-4));
				return float3(p.x * cs.x - p.z * cs.y, p.y, p.x * cs.y + p.z * cs.x);
			}

			// Fire cooling as it ages (heat 1 white hot .. 0 a dull ember), brightness built in.
			half3 Fire(half heat)
			{
				// (hundreds of cubes overlap: each is only a little bright)
				half3 white = half3(1.0, 0.92, 0.70) * 1.6;
				half3 yellow = half3(1.0, 0.62, 0.14) * 1.15;
				half3 orange = half3(0.95, 0.28, 0.05) * 0.7;
				half3 ember = half3(0.30, 0.05, 0.02) * 0.25;
				half3 c = lerp(ember, orange, smoothstep(0.0h, 0.35h, heat));
				c = lerp(c, yellow, smoothstep(0.35h, 0.65h, heat));
				return lerp(c, white, smoothstep(0.75h, 0.95h, heat));
			}

			Varyings vert(Attributes v)
			{
				Varyings o = (Varyings)0;
				UNITY_SETUP_INSTANCE_ID(v);
				UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

				float3 corner = v.positionOS.xyz;
				float type = round(v.cube.w);
				float delay = v.more.x;
				float life = max(v.more.y, 1e-3);
				float size = v.more.z;
				float rnd = v.more.w;
				float t = _Age - delay;
				float u = t / life;
				// The blast's scale: drift and fall are as big as its cubes (the fuse's sparks are tiny).
				float k = max(_Cell, 1e-4) / 0.125;
				float3 way = Turned(v.cube.xyz);
				float half_ = 0.5 * max(_Cell, 1e-4) * size;
				half shade = (half)(0.78 + 0.22 * v.normalOS.y + 0.08 * v.normalOS.x);
				float flicker = 0.85 + 0.15 * sin(_Age * 37.0 + rnd * 40.0);

				float3 centre = 0;
				half4 col = 0;
				if (type < 0.5)
				{
					// Fireball: bursts out from a tight core to its place, rising a little, swelling then
					// shrinking away, white hot cooling to an ember.
					float e = 1.0 - pow(1.0 - saturate(u * 1.5), 3.0);
					centre = way * lerp(0.2, 1.0, e) + float3(0, 0.9 * k * u * u, 0);
					half_ *= smoothstep(0.0, 0.1, u) * (1.0 - u * u) * lerp(0.9, 1.3, rnd);
					half heat = (half)saturate(1.0 - u * 1.15 + (rnd - 0.5) * 0.25);
					col.rgb = Fire(heat) * (half)(flicker * (1.0 - u * 0.5));
					// a little solid too (it hides some of what's behind it), less as it cools
					col.a = (half)(0.4 * (1.0 - u));
				}
				else if (type < 1.5)
				{
					// Spark: thrown out (way is its velocity), slowed by the air, falling; burns out.
					float drag = 1.4;
					float3 fly = way * (1.0 - exp(-drag * t)) / drag;
					fly.y -= 0.5 * 9.81 * k * t * t;
					centre = fly;
					half_ *= 1.0 - u * 0.8;
					col.rgb = lerp(half3(1.0, 0.85, 0.45) * 2.5, half3(1.0, 0.32, 0.06) * 1.0, (half)u) * (half)flicker;
				}
				else if (type < 2.5)
				{
					// Smoke: billows out and up, growing, drifting; dark, hides what's behind it, thinning out.
					float swirl = rnd * 6.2832 + t * 0.8;
					centre = way * (0.6 + 0.7 * u) + float3(0.15 * k * sin(swirl), 1.8 * k * u, 0.15 * k * cos(swirl));
					half_ *= lerp(0.6, 1.6, u) * smoothstep(0.0, 0.12, u);
					half a = (half)(0.6 * smoothstep(0.0, 0.12, u) * pow(saturate(1.0 - u), 1.5));
					half grey = (half)lerp(0.07, 0.2, rnd) * (half)(0.6 + 0.4 * u);
					// it's lit from inside by the fire for a moment as it starts
					half3 glow = Fire(0.5h) * (half)(0.25 * saturate(1.0 - u * 4.0));
					col.rgb = (half3(grey, grey, grey) * shade + glow) * a;
					col.a = a;
				}
				else
				{
					// Flash: big blocks at the heart, blinding for a moment.
					centre = way * (0.4 + 0.6 * u);
					half_ *= 1.0 - u * 0.6;
					col.rgb = half3(1.0, 0.92, 0.75) * 2.5 * (half)((1.0 - u) * (1.0 - u));
				}
				if (type < 1.5 || type > 2.5)
				{
					col.rgb *= shade * _Glow;   // glowing (the fireball also a little solid: its a)
				}

				float3 p = centre + corner * half_;
				float3 positionWS = TransformObjectToWorld(p);
				o.positionCS = TransformWorldToHClip(positionWS);
				o.fog = ComputeFogFactor(o.positionCS.z);
				o.color = col;

				// Not yet, or burnt out (or nothing's gone off): every vertex outside the clip volume, so the
				// cube's culled before it's rasterised.
				if (_Age < 0.0 || t < 0.0 || u >= 1.0 || half_ <= 0.0)
				{
					o.positionCS = float4(0.0, 0.0, -2.0, 1.0);
				}
				return o;
			}

			half4 frag(Varyings i) : SV_Target
			{
				UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
				half3 col = MixFogColor(i.color.rgb, half3(0, 0, 0), (half)i.fog);
				return half4(col, i.color.a);
			}
			ENDHLSL
		}
	}
	FallBack Off
}
