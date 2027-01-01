// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

Shader "Gilla/Statue" {
	Properties {
		[MainTexture] _BaseMap ("Plaster (tiling texture, projected in world space)", 2D) = "white" {}
		[MainColor] _BaseColor ("Tint", Color) = (0.78,0.78,0.76,1)
		_Tile ("Plaster tile (m)", Float) = 0.35
		_AO ("How dark the creases go (vertex colour)", Range(0, 1.5)) = 1
		_Rim ("Edge light", Range(0, 1)) = 0.12
	}
	SubShader {
		Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

		HLSLINCLUDE
		#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
		CBUFFER_START(UnityPerMaterial)
			float4 _BaseMap_ST;
			half4 _BaseColor;
			float _Tile;
			half _AO;
			half _Rim;
		CBUFFER_END
		TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
		#include "GillaCore.hlsl"

		// Plaster is a plain tiling texture, so it is projected triplanar in world space
		// (_Tile metres per repeat, then the material's tiling/offset). It uses the texture's own
		// sampler so its import filtering is kept; the plaster texture is imported with Repeat wrap.
		half3 Plaster(float3 pws, half3 n) {
			half3 w = n * n;
			w *= w;                                   // |n|^4
			w /= max(w.x + w.y + w.z, 1e-4h);
			float3 p = pws * (1.0 / max(_Tile, 1e-3));
			return SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, TRANSFORM_TEX(p.zy, _BaseMap)).rgb * w.x
			     + SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, TRANSFORM_TEX(p.xz, _BaseMap)).rgb * w.y
			     + SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, TRANSFORM_TEX(p.xy, _BaseMap)).rgb * w.z;
		}

		half3 StatueLambert(Light l, half3 n) {
			return l.color * (l.distanceAttenuation * l.shadowAttenuation * saturate(dot(n, l.direction)));
		}
		ENDHLSL

		Pass {
			Name "UniversalForward"
			Tags { "LightMode"="UniversalForward" }
			Cull Back ZWrite On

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
				half4 color : COLOR;            // baked crease AO
				float2 lightmapUV : TEXCOORD1;
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};
			struct Varyings {
				float4 positionCS : SV_POSITION;
				float4 positionWS : TEXCOORD0;  // xyz = position, w = fog factor
				half4 normalWS : TEXCOORD1;     // xyz = normal, w = vertex AO
				GILLA_GI_VARYINGS(2)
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
				o.positionWS = float4(p.positionWS, ComputeFogFactor(p.positionCS.z));
				half3 normalWS = TransformObjectToWorldNormal(v.normalOS);
				// the AO average is linear in the colour, so it is taken per vertex
				o.normalWS = half4(normalWS, dot(v.color.rgb, half3(0.333, 0.333, 0.334)));
				GILLA_TRANSFER_GI(v.lightmapUV, normalWS, o)
				return o;
			}

			half4 frag (Varyings i) : SV_Target {
				UNITY_SETUP_INSTANCE_ID(i);
				UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
				float3 positionWS = i.positionWS.xyz;
				half3 n = normalize(i.normalWS.xyz);
				half3 v = GetWorldSpaceNormalizeViewDir(positionWS);
				half3 albedo = Plaster(positionWS, n) * _BaseColor.rgb;

				half vAO = i.normalWS.w;
				half hemi = saturate(n.y * 0.5h + 0.5h);
				half ao = saturate(lerp(1.0h, vAO * lerp(0.75h, 1.0h, hemi), saturate(_AO)));
				ao = saturate(ao - max(_AO - 1.0h, 0.0h) * (1.0h - ao));

				GillaGI gi = GillaSurfaceGI(GILLA_GI_UV(i), positionWS, n, i.positionCS);
				half3 diff = StatueLambert(gi.mainLight, n) * gi.directOcclusion;
				GILLA_ADDITIONAL_LIGHTS_BEGIN(positionWS, i.positionCS, gi.shadowMask)
					diff += StatueLambert(light, n);
				GILLA_ADDITIONAL_LIGHTS_END

				half3 amb = gi.bakedGI * (ao * gi.ambientOcclusion);
				half rimBase = 1.0h - saturate(dot(n, v));
				half rim = rimBase * rimBase * rimBase * _Rim;
				half3 col = albedo * (diff * lerp(1.0h, ao, 0.5h) + amb) + rim * (gi.mainLight.color * 0.5h + amb);
				col = MixFog(col, i.positionWS.w);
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
				float3 positionWS = TransformObjectToWorld(i.positionOS);
				half3 n = TransformObjectToWorldNormal(i.normalOS);   // normalizes
				return GillaMetaOutput(i, Plaster(positionWS, n) * _BaseColor.rgb, 0);
			}
			ENDHLSL
		}
	}
	FallBack Off
}
