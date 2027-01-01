// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// The PvP hall's walls and floor. Unlit: the light comes from the hall's own baked light texture
// (_LightMap on the second uv; rgb = the bake, alpha = how much of the storm's lightning reaches
// each spot), so it does not use Unity's lightmaps. Vertex colour (rgb) tints it, vertex alpha
// seeds the candle flicker. Snow from the GillaSnowTex globals can settle on it, and below
// _VoidHigh it fades into the void colour.
Shader "Gilla/PvpHall" {
	Properties {
		_BaseMap ("Texture", 2D) = "white" {}
		_BaseColor ("Colour", Color) = (1,1,1,1)
		[NoScaleOffset] _LightMap ("Baked Light (in its alpha, the storm's)", 2D) = "white" {}
		_LightScale ("Baked Light Scale", Float) = 1
		_Storm ("Lightning's Light", Color) = (0,0,0,1)
		_FlashEvery ("Lightning Every (s)", Float) = 12
		_Clock ("Clock (s, below 0 live)", Float) = -1
		_Boost ("Light", Range(0, 4)) = 2
		_Flicker ("Flicker", Range(0, 1)) = 0
		_Snow ("Takes Snow", Range(0, 1)) = 0
		_VoidColor ("Void colour", Color) = (0,0,0,1)
		_VoidLow ("Void from (m)", Float) = -1000
		_VoidHigh ("Clear from (m)", Float) = -999
		_VoidFast ("Void sooner", Range(0, 1)) = 0
	}
	SubShader {
		Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

		HLSLINCLUDE
		#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
		CBUFFER_START(UnityPerMaterial)
			float4 _BaseMap_ST;
			half4 _BaseColor;
			half4 _VoidColor;
			half4 _Storm;
			half _Boost;
			half _Flicker;
			half _VoidFast;
			half _Snow;
			half _LightScale;
			float _VoidLow;
			float _VoidHigh;
			float _FlashEvery;
			float _Clock;
		CBUFFER_END
		TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
		TEXTURE2D(_LightMap); SAMPLER(sampler_LightMap);

		// Snow, set for the whole scene by the GillaSnowTex global script (not per material).
		TEXTURE2D(_GillaSnowTex); SAMPLER(sampler_GillaSnowTex);
		float _GillaSnowTexAmount;  // 0 = no snow anywhere
		float _GillaSnowTexScale;   // metres per repeat of the snow texture
		float4 _GillaSnowTexColor;
		float _GillaSnowTexWalls;   // how much settles on walls (1 = as much as on floors)

		#include "GillaPvp.hlsl"
		ENDHLSL

		Pass {
			Name "Hall"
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
				half3 normalOS : NORMAL;
				half4 color : COLOR;            // rgb tint, a = flicker phase
				float2 uv : TEXCOORD0;
				float2 bakedUV : TEXCOORD1;     // uv of _LightMap
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};
			struct Varyings {
				float4 positionCS : SV_POSITION;
				float4 uv : TEXCOORD0;          // xy = _BaseMap uv, zw = _LightMap uv
				half4 tint : TEXCOORD1;         // rgb = colour * flicker, w = fog factor
				float4 positionWS : TEXCOORD2;  // xyz = position, w = height through the void band (0 void, 1 clear)
				half4 normalWS : TEXCOORD3;     // xyz = normal, w = lightning light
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
				o.uv = float4(TRANSFORM_TEX(v.uv, _BaseMap), v.bakedUV);

				// Candle flicker: two sines, each vertex out of step by its vertex alpha.
				float2 waves = sin(_Time.y * float2(7.3, 11.9) + v.color.a * float2(40.0, 23.0)) * 0.5;
				float flicker = 1.0 + _Flicker * 0.22 * (waves.x + waves.y);
				o.tint = half4(v.color.rgb * _BaseColor.rgb * _Boost * flicker, ComputeFogFactor(p.positionCS.z));

				o.positionWS = float4(p.positionWS, (p.positionWS.y - _VoidLow) / (_VoidHigh - _VoidLow));

				GillaPvpStrike strike = GillaPvpLightning(GillaPvpClock(_Clock), _FlashEvery);
				o.normalWS = half4(TransformObjectToWorldNormal(v.normalOS), strike.light);
				return o;
			}

			// How much snow lies here, 0..1 (before _Snow). Projected on the plane the normal faces most.
			half HallSnow(float3 positionWS, half3 n) {
				if (_GillaSnowTexAmount <= 0.001)
					return 0.0h;
				float2 p = abs(n.y) >= max(abs(n.z), abs(n.x)) ? positionWS.xz
				         : (abs(n.x) >= abs(n.z) ? positionWS.zy : positionWS.xy);
				p /= max(_GillaSnowTexScale, 0.01);
				// a second, rotated and smaller copy breaks up the repeat
				float2 p2 = float2(p.x * 0.8 - p.y * 0.6, p.x * 0.6 + p.y * 0.8) * 0.4142 + float2(0.37, 0.71);
				float drift = SAMPLE_TEXTURE2D(_GillaSnowTex, sampler_GillaSnowTex, p).r * 0.62
				            + SAMPLE_TEXTURE2D(_GillaSnowTex, sampler_GillaSnowTex, p2).r * 0.38;
				half drifts = saturate((drift - 0.5) * 1.6 + 0.5);
				// floors take it all, walls only _GillaSnowTexWalls of it, ceilings none
				float cover = lerp(_GillaSnowTexWalls, 1.0, saturate(n.y)) * _GillaSnowTexAmount;
				half threshold = 1.0h - cover * saturate(n.y * 4.0h + 1.0h);
				return saturate((drifts - threshold) * 5.0h);
			}

			half4 frag (Varyings i) : SV_Target {
				UNITY_SETUP_INSTANCE_ID(i);
				UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
				half3 n = i.normalWS.xyz;
				half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv.xy).rgb * i.tint.rgb;
				if (_Snow > 0.0h)
					albedo = lerp(albedo, (half3)_GillaSnowTexColor.rgb, HallSnow(i.positionWS.xyz, n) * _Snow);

				half4 baked = SAMPLE_TEXTURE2D(_LightMap, sampler_LightMap, i.uv.zw);
				half3 col = albedo * GillaPvpBakedLight(baked, _LightScale, _Storm.rgb, i.normalWS.w);
				col = MixFog(col, i.tint.w);

				// Below _VoidHigh the hall sinks into the void; _VoidFast makes it go sooner.
				float h = saturate(i.positionWS.w);
				float clear = smoothstep(0.0, 1.0, h) * lerp(1.0, h * h, _VoidFast);
				col = lerp(_VoidColor.rgb, col, clear);
				return half4(col, 1);
			}
			ENDHLSL
		}
	}
	FallBack Off
}
