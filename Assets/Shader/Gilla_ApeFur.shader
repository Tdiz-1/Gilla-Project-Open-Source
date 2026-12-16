// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

Shader "Gilla/ApeFur" {
	Properties {
		[MainTexture] _BaseMap ("Fur Texture", 2D) = "white" {}
		[MainColor] _BaseColor ("Tint", Color) = (1,1,1,1)
		_Smoothness ("Smoothness", Range(0, 1)) = 0.08
		[Toggle(_FUR_TRIPLANAR)] _FurTriplanar ("Seamless Tiling Mode (only for tiling fur textures, not UV skins)", Float) = 0
		_FurTile ("Seamless Tiling (repeats per metre)", Float) = 7
		[Header(Outline)] _OutlineColor ("Outline Colour", Vector) = (1,1,1,1)
		_EdgeWidth ("Outline Width", Range(0.02, 0.7)) = 0.25
		_RimSide ("Outline Side, as you see it (x right, y up)", Vector) = (1,0.3,0,0)
		_RimReach ("How Far Round It Reaches (higher = less of the outline)", Range(-0.9, 0.9)) = 0.15
		[HideInInspector] _StainMap ("What's Landed On It (GillaStains)", 2D) = "black" {}
	}
	SubShader {
		Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

		HLSLINCLUDE
		#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
		CBUFFER_START(UnityPerMaterial)
			float4 _BaseMap_ST;
			float4 _StainMap_ST;
			half4 _BaseColor;
			half _Smoothness;
			half4 _OutlineColor;
			half _EdgeWidth;
			float4 _RimSide;
			half _RimReach;
			float _FurTile;
			half _FurTriplanar;
		CBUFFER_END
		TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
		TEXTURE2D(_StainMap); SAMPLER(sampler_StainMap);
		#include "GillaCore.hlsl"

		// The fur textures are UV-unwrapped ape skins (face, belly, palms), so by default they
		// follow the mesh UVs. Seamless mode is for plain tiling fur textures: it projects the
		// texture from the rest-pose shape (GillaFurMap fills UV2/UV3) so it never stretches.
		half3 FurAlbedo(float2 uv, float3 triP, half3 triN)
		{
		#if defined(_FUR_TRIPLANAR)
			half3 tex = GillaTriplanar(TEXTURE2D_ARGS(_BaseMap, sampler_BaseMap), triP, triN, 4).rgb;
		#else
			half3 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).rgb;
		#endif
			return tex * _BaseColor.rgb;
		}
		ENDHLSL

		Pass {
			Name "UniversalForward"
			Tags { "LightMode"="UniversalForward" }
			Cull Back
			ZWrite On
			HLSLPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#pragma shader_feature_local _FUR_TRIPLANAR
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
				float2 uv : TEXCOORD0;
				float2 lightmapUV : TEXCOORD1;
			#if defined(_FUR_TRIPLANAR)
				float3 bindPos : TEXCOORD2;   // GillaFurMap: rest-pose position, so the fur never slides
				float3 bindNrm : TEXCOORD3;
			#endif
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};
			struct Varyings {
				float4 positionCS : SV_POSITION;
				float4 uv : TEXCOORD0;          // xy = fur, zw = stains
				float3 positionWS : TEXCOORD1;
				half3 normalWS : TEXCOORD2;
				half fogFactor : TEXCOORD3;
				GILLA_GI_VARYINGS(4)
			#if defined(_FUR_TRIPLANAR)
				float3 triP : TEXCOORD5;
				half3 triN : TEXCOORD6;
			#endif
				UNITY_VERTEX_INPUT_INSTANCE_ID
				UNITY_VERTEX_OUTPUT_STEREO
			};

			Varyings vert(Attributes i) {
				Varyings o = (Varyings)0;
				UNITY_SETUP_INSTANCE_ID(i);
				UNITY_TRANSFER_INSTANCE_ID(i, o);
				UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
				VertexPositionInputs p = GetVertexPositionInputs(i.positionOS.xyz);
				o.positionCS = p.positionCS;
				o.positionWS = p.positionWS;
				o.normalWS = TransformObjectToWorldNormal(i.normalOS);
				o.uv.xy = TRANSFORM_TEX(i.uv, _BaseMap);
				o.uv.zw = TRANSFORM_TEX(i.uv, _StainMap);
			#if defined(_FUR_TRIPLANAR)
				bool baked = dot(i.bindNrm, i.bindNrm) > 0.01;
				o.triP = (baked ? i.bindPos : i.positionOS.xyz) * _FurTile;
				o.triN = baked ? i.bindNrm : i.normalOS;
			#endif
				GILLA_TRANSFER_GI(i.lightmapUV, o.normalWS, o)
				o.fogFactor = ComputeFogFactor(p.positionCS.z);
				return o;
			}

			half4 frag(Varyings i) : SV_Target {
				UNITY_SETUP_INSTANCE_ID(i);
				UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
			#if defined(_FUR_TRIPLANAR)
				half3 albedo = FurAlbedo(i.uv.xy, i.triP, normalize(i.triN));
			#else
				half3 albedo = FurAlbedo(i.uv.xy, 0, 0);
			#endif
				half smooth = _Smoothness;
				GillaStainOver(SAMPLE_TEXTURE2D(_StainMap, sampler_StainMap, i.uv.zw).rgb, albedo, smooth);

				half3 n = normalize(i.normalWS);
				half3 v = GetWorldSpaceNormalizeViewDir(i.positionWS);
				GillaGI gi = GillaSurfaceGI(GILLA_GI_UV(i), i.positionWS, n, i.positionCS);

				half3 col = albedo * gi.bakedGI * gi.ambientOcclusion;
				col += GillaShadeLight(gi.mainLight, n, v, albedo, smooth) * gi.directOcclusion;
				GILLA_ADDITIONAL_LIGHTS_BEGIN(i.positionWS, i.positionCS, gi.shadowMask)
					col += GillaShadeLight(light, n, v, albedo, smooth);
				GILLA_ADDITIONAL_LIGHTS_END

				// Screen-side rim outline
				half3 nVS = mul((float3x3)UNITY_MATRIX_V, float3(n));
				half fres = 1.0h - saturate(dot(n, v));
				half edge = smoothstep(1.0h - _EdgeWidth, 1.0h - _EdgeWidth + 0.05h, fres);
				half2 side = _RimSide.xy;
				side = dot(side, side) > 1e-5h ? normalize(side) : half2(0, 1);
				half2 nxy = nVS.xy;
				nxy = dot(nxy, nxy) > 1e-5h ? normalize(nxy) : half2(0, 0);
				half facing = smoothstep(_RimReach - 0.05h, _RimReach + 0.05h, dot(nxy, side));
				col = lerp(col, _OutlineColor.rgb, edge * facing * _OutlineColor.a);

				col = MixFog(col, i.fogFactor);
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
			#pragma shader_feature_local _FUR_TRIPLANAR
			#pragma shader_feature EDITOR_VISUALIZATION
			#define GILLA_META_ST _BaseMap_ST
			#include "GillaMeta.hlsl"
			half4 frag(GillaMetaVaryings i) : SV_Target {
				half3 albedo = FurAlbedo(i.uv, i.positionOS * _FurTile, normalize(i.normalOS));
				return GillaMetaOutput(i, albedo, 0);
			}
			ENDHLSL
		}
	}
	FallBack Off
}
