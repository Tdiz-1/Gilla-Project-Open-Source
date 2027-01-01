// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// The PvP arena's grass. Unlit, lit by the arena's own baked light texture (_LightMap on the second
// uv: rgb = the bake, alpha = how much of the storm's lightning reaches it), like Gilla/PvpHall.
// The grass texture is laid twice (the second copy turned and _Second the size) so it doesn't
// visibly repeat, and it shades from _BaseColor towards _FarColor where it is seen edge-on, which
// reads as looking along the blades. All the colour work is per vertex.
Shader "Gilla/PvpGrass" {
	Properties {
		_BaseMap ("Grass", 2D) = "white" {}
		[NoScaleOffset] _LightMap ("Baked Light (in its alpha, the storm's)", 2D) = "gray" {}
		_LightScale ("Baked Light Scale", Float) = 1
		_Storm ("Lightning's Light", Color) = (0,0,0,1)
		_FlashEvery ("Lightning Every (s)", Float) = 12
		_Clock ("Clock (s, below 0 live)", Float) = -1
		_BaseColor ("Colour", Color) = (1,1,1,1)
		_FarColor ("Colour along the blades", Color) = (1,1,1,1)
		_Boost ("Light", Range(0, 4)) = 2
		_Second ("Second size", Range(0.05, 1)) = 0.31
		_Blades ("Blades", Range(0.5, 6)) = 2
	}
	SubShader {
		Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

		HLSLINCLUDE
		#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
		CBUFFER_START(UnityPerMaterial)
			float4 _BaseMap_ST;
			half4 _BaseColor;
			half4 _FarColor;
			half4 _Storm;
			half _Boost;
			half _Blades;
			half _LightScale;
			float _Second;
			float _FlashEvery;
			float _Clock;
		CBUFFER_END
		TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
		TEXTURE2D(_LightMap); SAMPLER(sampler_LightMap);
		#include "GillaPvp.hlsl"
		ENDHLSL

		Pass {
			Name "Grass"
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
				float2 uv : TEXCOORD0;
				float2 bakedUV : TEXCOORD1;     // uv of _LightMap
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};
			struct Varyings {
				float4 positionCS : SV_POSITION;
				float4 uv : TEXCOORD0;          // xy = grass uv, zw = the second, turned copy's uv
				float3 baked : TEXCOORD1;       // xy = _LightMap uv, z = lightning light
				half4 tint : TEXCOORD2;         // rgb = colour * _Boost, w = fog factor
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

				float2 uv = TRANSFORM_TEX(v.uv, _BaseMap);
				// second copy: turned about 37 degrees and scaled by _Second
				float2 turned = float2(uv.x * 0.7986 - uv.y * 0.6018, uv.x * 0.6018 + uv.y * 0.7986);
				o.uv = float4(uv, turned * _Second);

				GillaPvpStrike strike = GillaPvpLightning(GillaPvpClock(_Clock), _FlashEvery);
				o.baked = float3(v.bakedUV, strike.light);

				// edge-on (grazing view) grass shows more of its blades
				half3 normalWS = TransformObjectToWorldNormal(v.normalOS);
				half3 viewWS = GetWorldSpaceNormalizeViewDir(p.positionWS);
				half along = pow(1.0h - saturate(dot(normalWS, viewWS)), _Blades);
				o.tint = half4(lerp(_BaseColor.rgb, _FarColor.rgb, along) * _Boost, ComputeFogFactor(p.positionCS.z));
				return o;
			}

			half4 frag (Varyings i) : SV_Target {
				UNITY_SETUP_INSTANCE_ID(i);
				UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
				half4 baked = SAMPLE_TEXTURE2D(_LightMap, sampler_LightMap, i.baked.xy);
				half3 light = GillaPvpBakedLight(baked, _LightScale, _Storm.rgb, i.baked.z) * i.tint.rgb;
				half3 grass = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv.xy).rgb * 0.55h
				            + SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv.zw).rgb * 0.45h;
				half3 col = MixFog(light * grass, i.tint.w);
				return half4(col, 1);
			}
			ENDHLSL
		}
	}
	FallBack Off
}
