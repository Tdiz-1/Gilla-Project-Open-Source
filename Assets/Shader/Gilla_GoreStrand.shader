// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

Shader "Gilla/GoreStrand" {
	Properties {
		_Glint ("Wet Glint", Range(0, 2)) = 0.7
		_Ambient ("Never Darker Than", Range(0, 1)) = 0.18
	}
	SubShader {
		Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }

		HLSLINCLUDE
		#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
		CBUFFER_START(UnityPerMaterial)
			half _Glint;
			half _Ambient;
		CBUFFER_END
		#include "GillaCore.hlsl"

		// Gore base: dark wet red. GillaStrands tints it per vertex.
		#define STRAND_RED half3(0.45, 0.03, 0.03)

		// Lambert diffuse and a tight wet highlight (exponent 64, not scaled by N.L), kept apart
		// because the "never darker than" floor only applies to the diffuse part.
		void StrandLight(Light l, half3 n, half3 v, half occlusion, inout half3 diffuse, inout half3 spec)
		{
			half3 radiance = l.color * (l.distanceAttenuation * l.shadowAttenuation * occlusion);
			half3 h = SafeNormalize(float3(l.direction) + float3(v));
			diffuse += radiance * saturate(dot(n, l.direction));
			spec += radiance * pow(saturate(dot(n, h)), 64.0h);
		}

		// Strands are thin double-sided ribbons, so the back face uses the flipped normal.
		half4 StrandDepthNormalsFrag(GillaDepthNormalsVaryings i, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
		{
			UNITY_SETUP_INSTANCE_ID(i);
			UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
			float3 n = NormalizeNormalPerPixel(i.normalWS);
			n = IS_FRONT_VFACE(face, n, -n);
		#if defined(_GBUFFER_NORMALS_OCT)
			float2 oct = PackNormalOctQuadEncode(n);
			return half4(PackFloat2To888(saturate(oct * 0.5 + 0.5)), 0.0);
		#else
			return half4(n, 0.0);
		#endif
		}
		ENDHLSL

		Pass {
			Name "UniversalForward"
			Tags { "LightMode"="UniversalForward" }
			Cull Off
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
				float4 color : COLOR;
				float2 lightmapUV : TEXCOORD1;
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};
			struct Varyings {
				float4 positionCS : SV_POSITION;
				float3 positionWS : TEXCOORD0;
				half3 normalWS : TEXCOORD1;
				half4 albedoFog : TEXCOORD2;    // rgb = tinted base colour, a = fog
				GILLA_GI_VARYINGS(3)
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
				o.albedoFog = half4(STRAND_RED * half3(i.color.rgb), ComputeFogFactor(p.positionCS.z));
				GILLA_TRANSFER_GI(i.lightmapUV, o.normalWS, o)
				return o;
			}

			half4 frag(Varyings i, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target {
				UNITY_SETUP_INSTANCE_ID(i);
				UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
				half3 nGeo = normalize(i.normalWS);
				half3 n = IS_FRONT_VFACE(face, nGeo, -nGeo);
				half3 v = GetWorldSpaceNormalizeViewDir(i.positionWS);
				half3 albedo = i.albedoFog.rgb;

			#if defined(LIGHTMAP_ON)
				GillaGI gi = GillaSurfaceGI(i.lightmapUV, i.positionWS, n, i.positionCS);
			#else
				// Probe SH is evaluated per vertex for the front normal; flipping the normal on the back
				// face only flips the linear band, so add that difference back per pixel (3 dot products).
				float3 dn = float3(n) - float3(nGeo);
				half3 sh = max(half3(0, 0, 0), i.vertexSH + half3(dot(unity_SHAr.xyz, dn), dot(unity_SHAg.xyz, dn), dot(unity_SHAb.xyz, dn)));
				GillaGI gi = GillaSurfaceGI(sh, i.positionWS, n, i.positionCS);
			#endif

				half3 diffuse = 0;
				half3 spec = 0;
				StrandLight(gi.mainLight, n, v, gi.directOcclusion, diffuse, spec);
				GILLA_ADDITIONAL_LIGHTS_BEGIN(i.positionWS, i.positionCS, gi.shadowMask)
					StrandLight(light, n, v, 1.0h, diffuse, spec);
				GILLA_ADDITIONAL_LIGHTS_END

				half3 col = albedo * (diffuse + gi.bakedGI * gi.ambientOcclusion);
				col = max(col, albedo * _Ambient);
				// wet rim glint
				half f = 1.0h - saturate(dot(n, v));
				f *= f;
				half rim = f * f * _Glint * 0.25h;
				col += spec * _Glint + rim * half3(1.0h, 0.6h, 0.6h);
				col = MixFog(col, i.albedoFog.a);
				return half4(col, 1.0h);
			}
			ENDHLSL
		}

		Pass {
			Name "ShadowCaster"
			Tags { "LightMode"="ShadowCaster" }
			ZWrite On ZTest LEqual ColorMask 0 Cull Off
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
			ZWrite On ColorMask R Cull Off
			HLSLPROGRAM
			#pragma vertex GillaDepthVert
			#pragma fragment GillaDepthFrag
			#pragma multi_compile_instancing
			ENDHLSL
		}

		Pass {
			Name "DepthNormals"
			Tags { "LightMode"="DepthNormals" }
			ZWrite On Cull Off
			HLSLPROGRAM
			#pragma vertex GillaDepthNormalsVert
			#pragma fragment StrandDepthNormalsFrag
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
			// The per-vertex tint isn't available to the lightmapper, so it bakes with the base red.
			half4 frag(GillaMetaVaryings i) : SV_Target {
				return GillaMetaOutput(i, STRAND_RED, 0);
			}
			ENDHLSL
		}
	}
	FallBack Off
}
