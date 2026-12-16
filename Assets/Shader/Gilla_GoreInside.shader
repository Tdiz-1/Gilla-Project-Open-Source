// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

Shader "Gilla/GoreInside" {
	Properties {
		[MainTexture] _BaseMap ("Photo (tiling, projected from the mesh's shape)", 2D) = "white" {}
		_Tile ("Photo Repeats (per unit of the body)", Float) = 9
		_Pale ("How Light the Photo Is Kept", Float) = 0.7
		_Soak ("How Bloody It Is Away From a Break", Float) = 0.28
		_Bump ("How Much the Photo Stands Out", Float) = 0.008
		_Wet ("How Wet", Range(0, 1)) = 0.15
		_Marrow ("Inside", Vector) = (0.13,0.025,0.02,1)
		[NoScaleOffset] _WoundNoise ("What Breaks the Blood Up", 2D) = "gray" {}
		_DownThere ("Light From All Round at the Bottom", Range(0, 1)) = 0.3
		_Bounce ("Light Bouncing Round Inside", Range(0, 2)) = 0.85
		_Open ("Out in the Open, Not Down a Hole (GillaRip: lit as any surface is)", Range(0, 1)) = 0
	}

	SubShader {
		Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }

		HLSLINCLUDE
		#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
		CBUFFER_START(UnityPerMaterial)
			float4 _BaseMap_ST;
			float _Tile;
			half _Pale;
			half _Soak;
			float _Bump;
			half _Wet;
			half4 _Marrow;
			half _DownThere;
			half _Bounce;
			half _Open;
		CBUFFER_END
		TEXTURE2D(_BaseMap);
		TEXTURE2D(_WoundNoise);
		#include "GillaCore.hlsl"

		#define INSIDE_STEP 0.02   // finite-difference step of the photo bump, in photo repeats

		half3 InsideWeights(half3 nOS)
		{
			half3 n2 = nOS * nOS;
			half3 w = n2 * n2;
			return w / max(w.x + w.y + w.z, 1e-4h);
		}

		half3 InsideSample(float2 uv)
		{
			// Projected coordinates run far outside 0..1: always repeat.
			return SAMPLE_TEXTURE2D(_BaseMap, sampler_gilla_trilinear_repeat, uv).rgb;
		}

		// Bone / organ photo projected along the three object axes (p = position * _Tile), with the
		// photo's tiling/offset applied on each plane.
		half3 InsidePhoto(float3 p, half3 w)
		{
			return InsideSample(TRANSFORM_TEX(p.zy, _BaseMap)) * w.x
			     + InsideSample(TRANSFORM_TEX(p.xz, _BaseMap)) * w.y
			     + InsideSample(TRANSFORM_TEX(p.xy, _BaseMap)) * w.z;
		}

		// Same photo plus the object-space gradient of its brightness (finite differences one
		// INSIDE_STEP along each axis). Each plane only needs the two steps that move it, so this is
		// 9 samples instead of 12, and every brightness uses the same (average) weighting.
		half3 InsidePhotoGrad(float3 p, half3 w, out float3 grad)
		{
			float2 uvX = TRANSFORM_TEX(p.zy, _BaseMap);
			float2 uvY = TRANSFORM_TEX(p.xz, _BaseMap);
			float2 uvZ = TRANSFORM_TEX(p.xy, _BaseMap);
			float2 du = INSIDE_STEP * _BaseMap_ST.xy;
			half3 cX = InsideSample(uvX);
			half3 cY = InsideSample(uvY);
			half3 cZ = InsideSample(uvZ);
			const half3 third = half3(0.333h, 0.333h, 0.333h);
			half hX = dot(cX, third), hY = dot(cY, third), hZ = dot(cZ, third);
			// plane X (zy): moves with z (u) and y (v); plane Y (xz): x (u), z (v); plane Z (xy): x (u), y (v)
			half hXz = dot(InsideSample(uvX + float2(du.x, 0)), third);
			half hXy = dot(InsideSample(uvX + float2(0, du.y)), third);
			half hYx = dot(InsideSample(uvY + float2(du.x, 0)), third);
			half hYz = dot(InsideSample(uvY + float2(0, du.y)), third);
			half hZx = dot(InsideSample(uvZ + float2(du.x, 0)), third);
			half hZy = dot(InsideSample(uvZ + float2(0, du.y)), third);
			grad = float3((hYx - hY) * w.y + (hZx - hZ) * w.z,
			              (hXy - hX) * w.x + (hZy - hZ) * w.z,
			              (hXz - hX) * w.x + (hYz - hY) * w.y) / INSIDE_STEP;
			return cX * w.x + cY * w.y + cZ * w.z;
		}

		// Blood breakup noise, projected the same way (a single planar projection used to streak).
		half InsideNoise(float3 positionOS, half3 w)
		{
			float3 p = positionOS * (_Tile * 0.15);
			return SAMPLE_TEXTURE2D(_WoundNoise, sampler_gilla_trilinear_repeat, p.zy).r * w.x
			     + SAMPLE_TEXTURE2D(_WoundNoise, sampler_gilla_trilinear_repeat, p.xz).r * w.y
			     + SAMPLE_TEXTURE2D(_WoundNoise, sampler_gilla_trilinear_repeat, p.xy).r * w.z;
		}

		half3 InsideAlbedo(half3 photo, half noise, out half blood)
		{
			half lum = dot(photo, half3(0.299h, 0.587h, 0.114h));
			blood = saturate(_Soak + (noise - 0.5h) * 1.5h);
			// the photo as dark red meat, a little of its own colour kept (_Pale): it was the photo's salmon pink
			half3 tissue = lerp(GillaRawMeat(photo), photo * _Pale, 0.15h);
			half3 albedo = lerp(tissue, _Marrow.rgb * (0.6h + lum), blood);
			return lerp(albedo, albedo * 0.6h, _Wet * blood);
		}

		half3 InsideLight(Light l, half3 n, half3 v, half3 albedo, half specPow)
		{
			half3 radiance = l.color * (l.distanceAttenuation * l.shadowAttenuation);
			half ndl = saturate(dot(n, l.direction));
			half3 h = SafeNormalize(float3(l.direction) + float3(v));
			return radiance * ndl * (albedo + pow(saturate(dot(n, h)), specPow) * _Wet * 2.0h);
		}
		ENDHLSL

		Pass {
			Name "UniversalForward"
			Tags { "LightMode"="UniversalForward" }
			Cull Back ZWrite On ZTest LEqual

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
				float3 positionWS : TEXCOORD0;
				half3 normalWS : TEXCOORD1;
				float4 positionOSFog : TEXCOORD2;   // xyz = object position (projection), w = fog
				half3 normalOS : TEXCOORD3;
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
				o.positionWS = p.positionWS;
				o.normalWS = TransformObjectToWorldNormal(v.normalOS);
				o.positionOSFog = float4(v.positionOS.xyz, ComputeFogFactor(p.positionCS.z));
				o.normalOS = v.normalOS;
				GILLA_TRANSFER_GI(v.lightmapUV, o.normalWS, o)
				return o;
			}

			half4 frag(Varyings i) : SV_Target {
				UNITY_SETUP_INSTANCE_ID(i);
				UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

				float3 nOS = normalize(float3(i.normalOS));
				half3 w = InsideWeights(half3(nOS));
				float3 grad;
				half3 photo = InsidePhotoGrad(i.positionOSFog.xyz * _Tile, w, grad);

				// Bump from the photo's brightness gradient (tangential part only).
				grad -= nOS * dot(grad, nOS);
				float3 nBumpOS = normalize(nOS - grad * (_Bump * _Tile));
				half3 nGeo = normalize(i.normalWS);
				half3 N = normalize(TransformObjectToWorldNormal(nBumpOS, false));
				N = dot(N, nGeo) < 0.0h ? nGeo : N;

				half blood;
				half3 albedo = InsideAlbedo(photo, InsideNoise(i.positionOSFog.xyz, w), blood);

				half3 V = GetWorldSpaceNormalizeViewDir(i.positionWS);
				half hole = 1.0h - _Open;
				half specPow = exp2(lerp(0.2h, 0.9h, _Wet) * 10.0h + 1.0h);
				half directScale = lerp(0.25h, 1.0h, _Open);

			#if defined(LIGHTMAP_ON)
				GillaGI gi = GillaSurfaceGI(i.lightmapUV, i.positionWS, N, i.positionCS);
			#else
				// Probe SH: L2 per vertex, the linear band re-evaluated for the bumped normal.
				float3 dn = float3(N) - float3(nGeo);
				half3 shPixel = max(half3(0, 0, 0), i.vertexSH + half3(dot(unity_SHAr.xyz, dn), dot(unity_SHAg.xyz, dn), dot(unity_SHAb.xyz, dn)));
				GillaGI gi = GillaSurfaceGI(shPixel, i.positionWS, N, i.positionCS);
			#endif
				half3 sh = gi.bakedGI * gi.ambientOcclusion;

				half3 col = InsideLight(gi.mainLight, N, V, albedo, specPow) * (directScale * gi.directOcclusion);
				GILLA_ADDITIONAL_LIGHTS_BEGIN(i.positionWS, i.positionCS, gi.shadowMask)
					col += InsideLight(light, N, V, albedo, specPow);
				GILLA_ADDITIONAL_LIGHTS_END

				half ambScale = lerp(_DownThere, 1.0h, _Open);
				col += albedo * sh * ambScale;
				// light bouncing round the inside of the cavity, tinted by marrow
				half3 bounce = albedo * _Marrow.rgb * (4.0h * _Bounce * hole) * (sh + gi.mainLight.color * (0.25h * gi.mainLight.distanceAttenuation));
				col += bounce * 0.5h;

				// wet rim sheen
				half f = 1.0h - saturate(dot(N, V));
				f *= f;
				col += (f * f * _Wet * 0.5h) * sh;

				col = MixFog(col, i.positionOSFog.w);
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
				half3 w = InsideWeights(normalize(half3(i.normalOS)));
				half blood;
				half3 albedo = InsideAlbedo(InsidePhoto(i.positionOS * _Tile, w), InsideNoise(i.positionOS, w), blood);
				return GillaMetaOutput(i, albedo, 0);
			}
			ENDHLSL
		}
	}
	FallBack Off
}
