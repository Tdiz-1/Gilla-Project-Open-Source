// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

Shader "Gilla/Water" {
	Properties {
		[MainColor] _BaseColor ("Water Colour", Color) = (0.15,0.36,0.21,1)
		_FoamColor ("Foam Colour", Vector) = (0.82,0.88,0.82,1)
		_Smoothness ("Smoothness", Range(0, 1)) = 0.8
		[NoScaleOffset] [Normal] _WaveMap ("Ripples (normal map, tiles in world space)", 2D) = "bump" {}
		_WaveScale ("Ripples' Tile (m)", Float) = 4.5
		_WaveStrength ("Ripples' Strength", Range(0, 2)) = 0.2
		_WaveSpeed ("Ripples' Drift (m/s)", Float) = 0.12
		_RippleSpeed ("Splash Rings' Spread (m/s)", Float) = 0.75
		_RippleSpacing ("Splash Rings' Crests Apart (m)", Float) = 0.14
		_RippleTilt ("Splash Rings' Strength", Range(0, 2)) = 0.6
		_RippleLife ("Splash Rings' Life (s, then they start again)", Float) = 3.2
	}
	SubShader {
		Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }

		HLSLINCLUDE
		#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

		CBUFFER_START(UnityPerMaterial)
			half4 _BaseColor;
			half4 _FoamColor;
			half _Smoothness;
			float4 _WaveMap_ST;
			float _WaveScale;
			half _WaveStrength;
			float _WaveSpeed;
			float _RippleSpeed;
			float _RippleSpacing;
			half _RippleTilt;
			float _RippleLife;
		CBUFFER_END
		TEXTURE2D(_WaveMap);
		#include "GillaCore.hlsl"
		ENDHLSL

		Pass {
			Name "UniversalForward"
			Tags { "LightMode"="UniversalForward" }
			Cull Back
			ZWrite On

			HLSLPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
			#pragma multi_compile _ _ADDITIONAL_LIGHTS
			#pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
			#pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
			#pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
			#pragma multi_compile _ _CLUSTER_LIGHT_LOOP
			#pragma multi_compile _ LIGHTMAP_ON
			#pragma multi_compile _ DIRLIGHTMAP_COMBINED
			#pragma multi_compile _ LIGHTMAP_SHADOW_MIXING
			#pragma multi_compile _ SHADOWS_SHADOWMASK
			#pragma multi_compile_fog
			#pragma multi_compile_instancing

			struct Attributes {
				float4 positionOS : POSITION;
				float3 normalOS : NORMAL;
				float2 lightmapUV : TEXCOORD1;
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};
			struct Varyings {
				float4 positionCS : SV_POSITION;
				float4 positionWSFog : TEXCOORD0;   // xyz = world position, w = fog
				half3 normalWS : TEXCOORD1;
				float4 waveUV : TEXCOORD2;          // the two drifting ripple layers (world xz)
				float2 ringDelta : TEXCOORD3;       // world xz from the object's origin (splash rings)
				GILLA_GI_VARYINGS(4)
				UNITY_VERTEX_INPUT_INSTANCE_ID
				UNITY_VERTEX_OUTPUT_STEREO
			};

			Varyings vert(Attributes v) {
				Varyings o = (Varyings)0;
				UNITY_SETUP_INSTANCE_ID(v);
				UNITY_TRANSFER_INSTANCE_ID(v, o);
				UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
				VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
				o.positionCS = p.positionCS;
				o.positionWSFog = float4(p.positionWS, ComputeFogFactor(p.positionCS.z));
				o.normalWS = TransformObjectToWorldNormal(v.normalOS);

				// World-space ripple uvs are linear in position, so they are done per vertex.
				float invTile = 1.0 / max(_WaveScale, 0.001);
				float2 wxz = p.positionWS.xz;
				float2 drift = _WaveSpeed * _Time.y * invTile;
				o.waveUV.xy = wxz * invTile + float2(1.0, 0.6) * drift;
				o.waveUV.zw = wxz * (invTile / 0.73) + float2(-0.7, 1.0) * drift;
				o.ringDelta = wxz - UNITY_MATRIX_M._m03_m23;
				GILLA_TRANSFER_GI(v.lightmapUV, o.normalWS, o)
				return o;
			}

			half4 frag(Varyings i) : SV_Target {
				UNITY_SETUP_INSTANCE_ID(i);
				UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
				float3 positionWS = i.positionWSFog.xyz;

				// Two drifting layers of the tiling ripple normal map (always repeat: world-space uvs)
				half3 n1 = UnpackNormal(SAMPLE_TEXTURE2D(_WaveMap, sampler_LinearRepeat, i.waveUV.xy));
				half3 n2 = UnpackNormal(SAMPLE_TEXTURE2D(_WaveMap, sampler_LinearRepeat, i.waveUV.zw));
				half2 slopeTS = (n1.xy + n2.xy) * _WaveStrength;

				// Concentric splash rings from the object origin, repeating each life cycle
				float d = length(i.ringDelta);
				float2 dir = i.ringDelta / max(d, 1e-4);
				float life = max(_RippleLife, 0.01);
				float age = fmod(_Time.y, life);
				float spacing = max(_RippleSpacing, 0.001);
				float behind = _RippleSpeed * age - d;
				float mask = saturate(behind / spacing) * exp(-max(behind, 0.0) * 2.0);
				mask *= saturate(1.0 - age / life);
				float phase = behind * (6.2831853 / spacing);
				half slope = half(cos(phase) * mask) * _RippleTilt;
				half crest = half(saturate(sin(phase)) * mask);

				// The ripple map is projected on world xz, so its x/y slopes are along world X/Z.
				half3 N0 = normalize(i.normalWS);
				half3 N = normalize(N0 + half3(slopeTS.x, 0.0h, slopeTS.y));
				N = normalize(N + half3(dir.x, 0.0h, dir.y) * slope);

				half3 V = GetWorldSpaceNormalizeViewDir(positionWS);
				half foam = saturate(crest * crest * 1.5h);
				half3 albedo = lerp(_BaseColor.rgb, _FoamColor.rgb, foam);

				GillaGI gi = GillaSurfaceGI(GILLA_GI_UV(i), positionWS, N, i.positionCS);
				half3 col = albedo * gi.bakedGI * gi.ambientOcclusion;
				col += GillaShadeLight(gi.mainLight, N, V, albedo, _Smoothness) * gi.directOcclusion;
				GILLA_ADDITIONAL_LIGHTS_BEGIN(positionWS, i.positionCS, gi.shadowMask)
					col += GillaShadeLight(light, N, V, albedo, _Smoothness);
				GILLA_ADDITIONAL_LIGHTS_END

				// Sky sheen: the probe lighting in the reflected direction, by Fresnel
				half fresT = 1.0h - saturate(dot(N, V));
				half fresT2 = fresT * fresT;
				col += SampleSH(reflect(-V, N)) * (fresT2 * fresT2 * fresT * _Smoothness);

				col = MixFog(col, i.positionWSFog.w);
				return half4(col, 1);
			}
			ENDHLSL
		}

		Pass {
			Name "ShadowCaster"
			Tags { "LightMode"="ShadowCaster" }
			ZWrite On ZTest LEqual ColorMask 0 Cull Back
			HLSLPROGRAM
			#pragma vertex GillaShadowVert
			#pragma fragment GillaShadowFrag
			#pragma multi_compile_instancing
			#pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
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

		Pass {
			Name "DepthNormals"
			Tags { "LightMode"="DepthNormals" }
			ZWrite On Cull Back
			HLSLPROGRAM
			#pragma vertex GillaDepthNormalsVert
			#pragma fragment GillaDepthNormalsFrag
			#pragma multi_compile_instancing
			#pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
			ENDHLSL
		}

		Pass {
			Name "Meta"
			Tags { "LightMode"="Meta" }
			Cull Off
			HLSLPROGRAM
			#pragma vertex GillaMetaVert
			#pragma fragment frag
			#pragma shader_feature EDITOR_VISUALIZATION
			#include "GillaMeta.hlsl"
			half4 frag(GillaMetaVaryings i) : SV_Target {
				return GillaMetaOutput(i, _BaseColor.rgb, 0);
			}
			ENDHLSL
		}
	}
	FallBack Off
}
