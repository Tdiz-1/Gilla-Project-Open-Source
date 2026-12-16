// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

Shader "Gilla/RimLit" {
	Properties {
		[MainTexture] _BaseMap ("Photo", 2D) = "white" {}
		[MainColor] _BaseColor ("Tint", Color) = (1,1,1,1)
		_Smoothness ("Smoothness", Range(0, 1)) = 0.1
		[Header(Reflection)] [NoScaleOffset] _EnvMap ("Sky Photo (equirectangular)", 2D) = "black" {}
		_EnvColor ("Reflection Tint", Vector) = (1,1,1,1)
		_EnvStrength ("Reflection", Range(0, 4)) = 0
		_Fire ("Fire (colour in the facets)", Range(0, 1)) = 0
		_Glow ("Glow (lights itself in its own colour)", Range(0, 4)) = 0
		[Header(Outline)] _OutlineColor ("Outline Colour", Vector) = (1,1,1,1)
		_EdgeWidth ("Outline Width (m)", Range(0, 0.01)) = 0.0015
		_EdgePixels ("At Least (screen pixels, for far away)", Range(0, 4)) = 1.2
		_RimSide ("Outline Side, as you see it (x right, y up)", Vector) = (1,0.3,0,0)
		_RimReach ("How Far Round It Reaches (higher = less of the outline)", Range(-0.9, 0.9)) = 0.15
	}

	SubShader {
		Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }

		HLSLINCLUDE
		#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

		CBUFFER_START(UnityPerMaterial)
			float4 _BaseMap_ST;
			half4 _BaseColor;
			half _Smoothness;
			half4 _EnvColor;
			half _EnvStrength;
			half _Fire;
			half _Glow;
			half4 _OutlineColor;
			float _EdgeWidth;
			float _EdgePixels;
			float4 _RimSide;
			half _RimReach;
		CBUFFER_END

		TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
		TEXTURE2D(_EnvMap); SAMPLER(sampler_EnvMap);
		#include "GillaCore.hlsl"

		half3 RimLitAlbedo(float2 uv) {
			return SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).rgb * _BaseColor.rgb;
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
				float2 uv : TEXCOORD0;
				float2 lightmapUV : TEXCOORD1;
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};
			struct Varyings {
				float4 positionCS : SV_POSITION;
				float2 uv : TEXCOORD0;
				float4 positionWS : TEXCOORD1;  // xyz = position, w = fog factor
				half3 normalWS : TEXCOORD2;
				GILLA_GI_VARYINGS(3)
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
				o.positionWS = float4(p.positionWS, ComputeFogFactor(p.positionCS.z));
				o.normalWS = TransformObjectToWorldNormal(v.normalOS);
				o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
				GILLA_TRANSFER_GI(v.lightmapUV, o.normalWS, o)
				return o;
			}

			half3 Hue(half h) {
				half3 c = abs(frac(h + half3(0, 2.0/3.0, 1.0/3.0)) * 6.0h - 3.0h) - 1.0h;
				return saturate(c);
			}

			half4 frag(Varyings i) : SV_Target {
				UNITY_SETUP_INSTANCE_ID(i);
				UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
				half3 albedo = RimLitAlbedo(i.uv);
				float3 positionWS = i.positionWS.xyz;
				half3 n = normalize(i.normalWS);
				float3 V = GetWorldSpaceNormalizeViewDir(positionWS);
				half3 v = V;

				GillaGI gi = GillaSurfaceGI(GILLA_GI_UV(i), positionWS, n, i.positionCS);
				half3 col = albedo * gi.bakedGI * gi.ambientOcclusion;
				col += GillaShadeLight(gi.mainLight, n, v, albedo, _Smoothness) * gi.directOcclusion;
				GILLA_ADDITIONAL_LIGHTS_BEGIN(positionWS, i.positionCS, gi.shadowMask)
					col += GillaShadeLight(light, n, v, albedo, _Smoothness);
				GILLA_ADDITIONAL_LIGHTS_END

				// equirectangular reflection (no mips on the sky photo, so LOD 0 also hides the atan2 seam)
				float3 r = reflect(-V, float3(n));
				float2 euv = float2(atan2(r.x, r.z) * (0.5 * INV_PI) + 0.5, asin(clamp(r.y, -1.0, 1.0)) * INV_PI + 0.5);
				half3 env = SAMPLE_TEXTURE2D_LOD(_EnvMap, sampler_EnvMap, euv, 0).rgb * (_EnvColor.rgb * _EnvStrength);
				half f = 1.0h - saturate(dot(n, v));
				half f2 = f * f;
				half fres = 0.04h + 0.96h * (f2 * f2 * f);
				env *= lerp(0.3h, 1.0h, fres);

				// fire: dispersion colour per facet. The derivative cross product flips sign with the
				// render target's y direction (backbuffer vs flipped RT, D3D vs GL), so only its
				// magnitude against the view is used to keep the colours the same everywhere.
				float3 fn = normalize(cross(ddy(positionWS), ddx(positionWS)));
				half3 fire = Hue((half)abs(dot(fn, V)) * 3.0h + dot(half3(r), half3(0.3, 0.5, 0.7)) * 2.0h);
				env = lerp(env, env * fire * 2.0h + fire * (0.15h * _EnvStrength), _Fire);
				col += env;

				// self glow (crystals): its own colour, whatever light falls on it
				col += albedo * _Glow;

				col = MixFog(col, i.positionWS.w);
				return half4(col, 1);
			}
			ENDHLSL
		}

		// One-sided screen outline: the back faces pushed out along the normal. Not mirrored into the
		// depth / shadow passes on purpose (the outline should not cast or occlude).
		Pass {
			Name "Outline"
			Tags { "LightMode"="SRPDefaultUnlit" }
			Cull Front ZWrite On

			HLSLPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#pragma multi_compile_fog
			#pragma multi_compile_instancing

			struct Attributes {
				float4 positionOS : POSITION;
				float3 normalOS : NORMAL;
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};
			struct Varyings {
				float4 positionCS : SV_POSITION;
				half4 normalVS : TEXCOORD0;     // xyz = view-space normal, w = fog factor
				UNITY_VERTEX_INPUT_INSTANCE_ID
				UNITY_VERTEX_OUTPUT_STEREO
			};

			Varyings vert(Attributes v) {
				Varyings o = (Varyings)0;
				UNITY_SETUP_INSTANCE_ID(v);
				UNITY_TRANSFER_INSTANCE_ID(v, o);
				UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
				float3 pWS = TransformObjectToWorld(v.positionOS.xyz);
				float3 nWS = TransformObjectToWorldNormal(v.normalOS);
				float dist = length(GetCameraPositionWS() - pWS);
				float pix = dist * 2.0 / max(_ScreenParams.y * abs(UNITY_MATRIX_P[1][1]), 1e-4);
				if (unity_OrthoParams.w > 0.5) pix = 2.0 * unity_OrthoParams.y / _ScreenParams.y;
				float w = max(_EdgeWidth, _EdgePixels * pix);
				pWS += nWS * w;
				o.positionCS = TransformWorldToHClip(pWS);
				// No outline wanted (width and pixels both 0): move the triangle outside the clip
				// volume so the un-inflated back faces don't speckle along the silhouette.
				if (w <= 0.0) o.positionCS = float4(2.0, 2.0, 2.0, 1.0);
				o.normalVS = half4(TransformWorldToViewDir(nWS, true), ComputeFogFactor(o.positionCS.z));
				return o;
			}

			half4 frag(Varyings i) : SV_Target {
				UNITY_SETUP_INSTANCE_ID(i);
				UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
				half2 side = _RimSide.xy;
				side = dot(side, side) > 1e-6h ? normalize(side) : half2(1, 0);
				half2 nv = i.normalVS.xy;
				nv = dot(nv, nv) > 1e-6h ? normalize(nv) : half2(0, 0);
				clip(dot(nv, side) - _RimReach);
				return half4(MixFog(_OutlineColor.rgb, i.normalVS.w), 1);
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
			#define GILLA_META_ST _BaseMap_ST
			#include "GillaMeta.hlsl"
			// The sky reflection is view dependent, not light the object gives off; only _Glow is.
			half4 frag(GillaMetaVaryings i) : SV_Target {
				half3 albedo = RimLitAlbedo(i.uv);
				return GillaMetaOutput(i, albedo, albedo * _Glow);
			}
			ENDHLSL
		}
	}
	FallBack Off
}
