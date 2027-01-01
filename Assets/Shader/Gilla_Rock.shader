// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

Shader "Gilla/Rock" {
	// Cave / mine rock walls (static world geometry, lightmapped). The rock photo and its normal map are
	// projected from world space along the three axes (no UVs needed, no seams between meshes), one photo
	// every _Tile metres, each axis offset so the three projections don't line up. Two octaves of 3D value
	// noise vary the tint across the cave, what faces up is tinted _Floor and what lies deep (below
	// _DeepFrom, by its own or the world's height) is tinted _Deep. Lit with URP's PBR (non-metal).
	//
	// Newer build (rebuilt from the shipped shader):
	//  - _LOWER_REGION: the material carries its photos in 2D arrays (_RockArray/_BumpArray: slice 0 the
	//    rock's own, slice 1 the lower cave's). Past _LowerPlane (a line across the world's x/z) the rock
	//    turns into the lower cave's photo, in noisy patches rather than along a straight line.
	//  - _SEAM_FADE: near a seam (_SeamAt, along _SeamWay) the rock fades into the next cave's rock: its
	//    colours blend smoothly and its photo swaps over patch by patch (the same patches, optionally
	//    counted from the other side).
	//  - The map's snow (GillaSnowTexGlobal's _GillaSnowTex* globals, the same snow Gilla/LitSnowTex lays)
	//    settles on what faces up and creeps up the walls. With _GillaSnowTexAmount at 0 it's skipped.
	//    (The old per-material _SnowHere toggle is gone: the build dropped it.)
	Properties {
		_BaseMap ("Rock Photo", 2D) = "white" {}
		_BaseColor ("Colour", Color) = (1,1,1,1)
		_BumpMap ("Normal Map", 2D) = "bump" {}
		_BumpScale ("Normal Strength", Float) = 1
		_Tile ("Photo's Size (m)", Float) = 2.8
		_Blend ("Side Blend Sharpness", Range(1, 16)) = 6
		_Variation ("Tint Variation", Range(0, 1)) = 0.35
		_Floor ("What Faces Up (tint)", Color) = (0.78,0.7,0.62,1)
		_Smoothness ("Smoothness", Range(0, 1)) = 0
		_Deep ("What's Deep (tint)", Color) = (1,1,1,1)
		_DeepFrom ("Deep From (its own height, m)", Float) = -1000
		_DeepTo ("All Deep At (its own height, m)", Float) = -1001
		_DeepWorld ("Deep by the World's Height, Not Its Own (0 or 1)", Float) = 0
		[Toggle(_LOWER_REGION)] _LowerRegion ("Has a Lower Cave (its own photo)", Float) = 0
		_RockArray ("Photos (2D array: the rock's own, the lower cave's)", 2DArray) = "" {}
		_BumpArray ("Normal Maps (2D array, as the photos)", 2DArray) = "" {}
		_LowerTint ("Lower Cave's Tint", Color) = (1,1,1,1)
		_LowerTile ("Lower Cave's Photo Size (m)", Float) = 3.4
		_LowerPlane ("Where the Lower Cave Is (the world's x and z, a start: 0 to 1)", Vector) = (0,0,-1,0)
		[Toggle(_SEAM_FADE)] _SeamFade ("Fades Into The Next Cave's Rock At A Seam", Float) = 0
		_SeamAt ("The Seam's Middle (the world's; w: fade half-width, m)", Vector) = (0,0,0,4)
		_SeamWay ("Toward The Next Rock (w: how far from the way's middle it holds, m)", Vector) = (0,0,1,4)
		_SeamFlip ("Its Patches Counted From The Other Side (0 or 1)", Float) = 0
		_SeamSlice ("The Next Rock's Photo (in the arrays: 0 or 1)", Float) = 0
		_SeamTile ("The Next Rock's Photo Size (m)", Float) = 2.8
		_SeamColour ("The Next Rock's Colour", Color) = (1,1,1,1)
		_SeamFloor ("The Next Rock's What Faces Up (tint)", Color) = (1,1,1,1)
		_SeamDeep ("The Next Rock's Deep Tint", Color) = (1,1,1,1)
		_SeamDeepFrom ("Its Deep From (the world's height, m)", Float) = -1000
		_SeamDeepTo ("Its All Deep At (the world's height, m)", Float) = -1001
	}
	SubShader {
		Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }

		HLSLINCLUDE
		#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
		// Same members, same order as the build's UnityPerMaterial (SRP Batcher).
		CBUFFER_START(UnityPerMaterial)
			half4 _BaseColor;
			half4 _Floor;
			half4 _Deep;
			half4 _LowerTint;
			half _BumpScale;
			half _Variation;
			half _Smoothness;
			float _Tile;
			float _Blend;
			float _DeepFrom;
			float _DeepTo;
			float _DeepWorld;
			float _LowerTile;
			float4 _LowerPlane;
			float4 _SeamAt;
			float4 _SeamWay;
			half4 _SeamColour;
			half4 _SeamFloor;
			half4 _SeamDeep;
			float _SeamFlip;
			float _SeamSlice;
			float _SeamTile;
			float _SeamDeepFrom;
			float _SeamDeepTo;
		CBUFFER_END
		// Sampled with GillaCore's forced-repeat sampler (world positions aren't 0..1).
		TEXTURE2D(_BaseMap);
		TEXTURE2D(_BumpMap);
		TEXTURE2D_ARRAY(_RockArray);
		TEXTURE2D_ARRAY(_BumpArray);
		#include "GillaCore.hlsl"

		// The lower cave and the seam both pick a photo per pixel, so they read the arrays.
		#if defined(_LOWER_REGION) || defined(_SEAM_FADE)
			#define ROCK_ARRAYS 1
		#endif

		// ---- 3D value noise (iq's hash), 0..1 -----------------------------------------------------
		float RockHash(float3 p)
		{
			p = frac(p * 0.3183099 + 0.1) * 17.0;
			return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
		}

		float RockNoise(float3 x)
		{
			float3 i = floor(x);
			float3 f = frac(x);
			f = f * f * (3.0 - 2.0 * f);
			return lerp(lerp(lerp(RockHash(i + float3(0, 0, 0)), RockHash(i + float3(1, 0, 0)), f.x),
			                 lerp(RockHash(i + float3(0, 1, 0)), RockHash(i + float3(1, 1, 0)), f.x), f.y),
			            lerp(lerp(RockHash(i + float3(0, 0, 1)), RockHash(i + float3(1, 0, 1)), f.x),
			                 lerp(RockHash(i + float3(0, 1, 1)), RockHash(i + float3(1, 1, 1)), f.x), f.y), f.z);
		}

		// Everything about the rock that doesn't depend on lighting.
		struct RockSurface
		{
			half3 albedo;
			half3 w;            // triplanar weights (x, y, z planes)
			float2 uvX, uvY, uvZ;
			float slice;        // which array photo (0 the rock's own, 1 the lower cave's)
		};

		RockSurface RockSurfaceAt(float3 positionWS, half3 nGeo)
		{
			RockSurface s;

			// What faces up, what's deep (by its own height, or the world's).
			half up = saturate((nGeo.y - 0.55h) / 0.35h);
			float ownY = mul(GetWorldToObjectMatrix(), float4(positionWS, 1.0)).y;
			float height = lerp(ownY, positionWS.y, _DeepWorld);
			half deep = saturate((_DeepFrom - height) / max(_DeepFrom - _DeepTo, 0.001));
			half3 tint = lerp(1.0h, _Deep.rgb, deep) * lerp(1.0h, _Floor.rgb, up) * _BaseColor.rgb;

			float tile = _Tile;
			s.slice = 0.0;
		#if defined(ROCK_ARRAYS)
			// Patches (~0.8 m): which side of a boundary a pixel falls on is decided by this noise,
			// so boundaries come out ragged instead of straight.
			float patch = saturate(RockNoise(positionWS * 1.3 + 2.7)) * 0.96 + 0.02;
			#if defined(_LOWER_REGION)
				float lowerSide = saturate(dot(positionWS.xz, _LowerPlane.xy) + _LowerPlane.z);
				float isLower = patch < lowerSide ? 1.0 : 0.0;
				s.slice = isLower;
				tile = lerp(_Tile, _LowerTile, isLower);
			#endif
			#if defined(_SEAM_FADE)
				// How far through the seam (along _SeamWay), held only near the way's middle.
				float3 d = positionWS - _SeamAt.xyz;
				float along = dot(d, _SeamWay.xyz);
				float across = length(d - _SeamWay.xyz * along);
				float through = smoothstep(0.0, 1.0, saturate((along + _SeamAt.w) / (2.0 * _SeamAt.w)));
				float hold = 1.0 - smoothstep(0.0, 1.0, saturate((across - _SeamWay.w) / _SeamWay.w));
				float seam = through * hold;
				// The photo swaps patch by patch, the colours blend smoothly.
				float seamPatch = lerp(patch, 1.0 - patch, _SeamFlip);
				if (seamPatch < seam)
				{
					s.slice = _SeamSlice;
					tile = _SeamTile;
				}
				half seamDeep = saturate((_SeamDeepFrom - positionWS.y) / max(_SeamDeepFrom - _SeamDeepTo, 0.001));
				half3 seamTint = lerp(1.0h, _SeamFloor.rgb, up) * _SeamColour.rgb * lerp(1.0h, _SeamDeep.rgb, seamDeep);
				tint = lerp(tint, seamTint, (half)seam);
			#endif
		#endif

			// Triplanar: each plane's projection offset so they don't repeat in step.
			half3 w = pow(abs(nGeo), (half)_Blend);
			s.w = w / max(w.x + w.y + w.z, 1e-4h);
			float3 p = positionWS / tile;
			s.uvX = p.zy + float2(0.37, 0.11);
			s.uvY = p.xz + float2(0.71, 0.53);
			s.uvZ = p.xy + float2(0.19, 0.83);

		#if defined(ROCK_ARRAYS)
			half3 photo = SAMPLE_TEXTURE2D_ARRAY(_RockArray, sampler_gilla_trilinear_repeat, s.uvX, s.slice).rgb * s.w.x
			            + SAMPLE_TEXTURE2D_ARRAY(_RockArray, sampler_gilla_trilinear_repeat, s.uvY, s.slice).rgb * s.w.y
			            + SAMPLE_TEXTURE2D_ARRAY(_RockArray, sampler_gilla_trilinear_repeat, s.uvZ, s.slice).rgb * s.w.z;
			photo *= lerp(1.0h, _LowerTint.rgb, (half)s.slice);
		#else
			half3 photo = SAMPLE_TEXTURE2D(_BaseMap, sampler_gilla_trilinear_repeat, s.uvX).rgb * s.w.x
			            + SAMPLE_TEXTURE2D(_BaseMap, sampler_gilla_trilinear_repeat, s.uvY).rgb * s.w.y
			            + SAMPLE_TEXTURE2D(_BaseMap, sampler_gilla_trilinear_repeat, s.uvZ).rgb * s.w.z;
		#endif

			// Tint variation: two octaves of noise (~9 m and ~2.7 m), warmer where darker.
			half vary = (half)((RockNoise(positionWS * 0.11) * 2.0 - 1.0) * 0.7
			                 + (RockNoise(positionWS * 0.37 + 5.3) * 2.0 - 1.0) * 0.3);
			photo *= 1.0h + vary * _Variation * half3(0.9h, 0.8h, 0.7h);

			s.albedo = tint * photo;
			return s;
		}
		ENDHLSL

		Pass {
			Name "ForwardLit"
			Tags { "LightMode"="UniversalForward" }
			Cull Back
			ZWrite On
			ZTest LEqual
			HLSLPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#pragma shader_feature_local_fragment _NORMALMAP
			#pragma shader_feature_local_fragment _LOWER_REGION
			#pragma shader_feature_local_fragment _SEAM_FADE
			#pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
			#pragma multi_compile _ _CLUSTER_LIGHT_LOOP
			#pragma multi_compile _ LIGHTMAP_ON
			#pragma multi_compile _ DIRLIGHTMAP_COMBINED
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
				float3 normalWS : TEXCOORD1;
				float fogFactor : TEXCOORD2;
				GILLA_GI_VARYINGS(3)
			#if defined(_ADDITIONAL_LIGHTS_VERTEX)
				half3 vertexLight : TEXCOORD4;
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
				o.fogFactor = ComputeFogFactor(p.positionCS.z);
				// lightmap uv, or the probes' light per vertex
				GILLA_TRANSFER_GI(i.lightmapUV, o.normalWS, o)
			#if defined(_ADDITIONAL_LIGHTS_VERTEX)
				o.vertexLight = VertexLighting(p.positionWS, o.normalWS);
			#endif
				return o;
			}

			// ---- The map's snow ----------------------------------------------------------------------
			// Globals set by GillaSnowTexGlobal, the same ones Gilla/LitSnowTex reads.
			TEXTURE2D(_GillaSnowTex);
			SAMPLER(sampler_GillaSnowTex);
			float4 _GillaSnowTex_TexelSize;
			float _GillaSnowTexAmount;
			float _GillaSnowTexScale;
			float4 _GillaSnowTexColor;
			float _GillaSnowTexWalls;

			// One plane of the snow mask: the texture plus a rotated, ~2.4x larger copy of itself (a
			// mip lower) so it doesn't visibly tile, contrast pushed up a little.
			half RockSnowPlane(float2 uv, float lod)
			{
				float2 uv2 = float2(uv.x * 0.8 - uv.y * 0.6, uv.x * 0.6 + uv.y * 0.8) * 0.4142 + float2(0.37, 0.71);
				half m = SAMPLE_TEXTURE2D_LOD(_GillaSnowTex, sampler_GillaSnowTex, uv, lod).r * 0.62h
				       + SAMPLE_TEXTURE2D_LOD(_GillaSnowTex, sampler_GillaSnowTex, uv2, lod - 1.27).r * 0.38h;
				return saturate((m - 0.5h) * 1.6h + 0.5h);
			}

			// Snow settles on what faces up (and, by _GillaSnowTexWalls, up the walls), its edge broken
			// up by the mask projected triplanar. n = the geometric normal.
			void RockSnow(float3 positionWS, half3 n, inout half3 albedo)
			{
				// The mask's mip, from the position's own derivatives (taken before the branch).
				float3 sp = positionWS / max(_GillaSnowTexScale, 0.01);
				float3 dx = ddx(sp);
				float3 dy = ddy(sp);
				UNITY_BRANCH if (_GillaSnowTexAmount > 0.001)
				{
					float lod = 0.5 * log2(max(max(dot(dx, dx), dot(dy, dy)), 1e-12)) + log2(max(_GillaSnowTex_TexelSize.z, 1.0));
					// Sharp triplanar weights: a plane only counts where it's near the dominant one.
					half3 a = abs(n);
					half3 tw = a / max(max(a.x, a.y), max(a.z, 0.001h));
					tw = smoothstep(0.0h, 1.0h, saturate(tw * 2.0h - 1.0h));
					half3 m = 0.5h;
					UNITY_BRANCH if (tw.x > 0.0h) m.x = RockSnowPlane(sp.zy + float2(0.37, 0.11), lod);
					UNITY_BRANCH if (tw.y > 0.0h) m.y = RockSnowPlane(sp.xz, lod);
					UNITY_BRANCH if (tw.z > 0.0h) m.z = RockSnowPlane(sp.xy + float2(0.19, 0.83), lod);
					half mask = saturate(dot(m - 0.5h, tw) * rsqrt(dot(tw, tw)) + 0.5h);

					half cover = lerp((half)_GillaSnowTexWalls, 1.0h, saturate(n.y)) * (half)_GillaSnowTexAmount;
					half threshold = 1.0h - cover * saturate(n.y * 4.0h + 1.0h);   // none under overhangs
					half snow = saturate((mask - threshold) * 5.0h);
					albedo = lerp(albedo, (half3)_GillaSnowTexColor.rgb, snow);
				}
			}

			// Triplanar normal mapping, whiteout blend: each plane's tangent-space normal is swizzled
			// into world space around the geometric normal.
			half3 RockNormal(RockSurface s, half3 nGeo)
			{
			#if defined(_NORMALMAP)
				half3 tX, tY, tZ;
				#if defined(ROCK_ARRAYS)
					// arrays can't be imported as normal maps: plain rgb, strength on xy
					tX = SAMPLE_TEXTURE2D_ARRAY(_BumpArray, sampler_gilla_trilinear_repeat, s.uvX, s.slice).rgb * 2.0h - 1.0h;
					tY = SAMPLE_TEXTURE2D_ARRAY(_BumpArray, sampler_gilla_trilinear_repeat, s.uvY, s.slice).rgb * 2.0h - 1.0h;
					tZ = SAMPLE_TEXTURE2D_ARRAY(_BumpArray, sampler_gilla_trilinear_repeat, s.uvZ, s.slice).rgb * 2.0h - 1.0h;
					tX.xy *= _BumpScale;
					tY.xy *= _BumpScale;
					tZ.xy *= _BumpScale;
				#else
					tX = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_gilla_trilinear_repeat, s.uvX), _BumpScale);
					tY = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_gilla_trilinear_repeat, s.uvY), _BumpScale);
					tZ = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_gilla_trilinear_repeat, s.uvZ), _BumpScale);
				#endif
				half3 nX = half3(nGeo.x * abs(tX.z), tX.y + nGeo.y, tX.x + nGeo.z);
				half3 nY = half3(tY.x + nGeo.x, nGeo.y * abs(tY.z), tY.y + nGeo.z);
				half3 nZ = half3(tZ.xy + nGeo.xy, nGeo.z * abs(tZ.z));
				return normalize(nX * s.w.x + nY * s.w.y + nZ * s.w.z);
			#else
				return nGeo;
			#endif
			}

			half4 frag(Varyings i) : SV_Target {
				UNITY_SETUP_INSTANCE_ID(i);
				UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
				half3 nGeo = normalize(i.normalWS);

				RockSurface s = RockSurfaceAt(i.positionWS, nGeo);
				half3 albedo = s.albedo;
				RockSnow(i.positionWS, nGeo, albedo);
				half3 n = RockNormal(s, nGeo);

				InputData input = (InputData)0;
				input.positionWS = i.positionWS;
				input.positionCS = i.positionCS;
				input.normalWS = n;
				input.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
				input.fogCoord = i.fogFactor;
			#if defined(_ADDITIONAL_LIGHTS_VERTEX)
				input.vertexLighting = i.vertexLight;
			#endif
			#if defined(LIGHTMAP_ON)
				input.bakedGI = SampleLightmap(i.lightmapUV, n);   // decoded as URP does (RGBM / directional)
			#else
				input.bakedGI = i.vertexSH;
			#endif
				input.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
				input.shadowMask = half4(1, 1, 1, 1);

				SurfaceData surf = (SurfaceData)0;
				surf.albedo = albedo;
				surf.metallic = 0.0h;
				surf.specular = 0.0h;
				surf.smoothness = _Smoothness;
				surf.occlusion = 1.0h;
				surf.alpha = 1.0h;

				half4 col = UniversalFragmentPBR(input, surf);
				col.rgb = MixFog(col.rgb, i.fogFactor);
				return half4(col.rgb, 1);
			}
			ENDHLSL
		}

		Pass {
			Name "DepthOnly"
			Tags { "LightMode"="DepthOnly" }
			ZWrite On ZTest LEqual ColorMask R Cull Back
			HLSLPROGRAM
			#pragma vertex GillaDepthVert
			#pragma fragment GillaDepthFrag
			#pragma multi_compile_instancing
			ENDHLSL
		}

		Pass {
			Name "DepthNormals"
			Tags { "LightMode"="DepthNormals" }
			ZWrite On ZTest LEqual Cull Back
			HLSLPROGRAM
			#pragma vertex GillaDepthNormalsVert
			#pragma fragment GillaDepthNormalsFrag
			#pragma multi_compile_instancing
			ENDHLSL
		}

		// What the lightmapper sees: the same world-projected albedo (the bake renders each object with
		// its own transform, so world space is right here too). Editor only: a player build strips it.
		Pass {
			Name "Meta"
			Tags { "LightMode"="Meta" }
			Cull Off
			HLSLPROGRAM
			#pragma vertex GillaMetaVert
			#pragma fragment frag
			#pragma shader_feature EDITOR_VISUALIZATION
			#pragma shader_feature_local_fragment _LOWER_REGION
			#pragma shader_feature_local_fragment _SEAM_FADE
			#include "GillaMeta.hlsl"
			half4 frag(GillaMetaVaryings i) : SV_Target {
				float3 positionWS = TransformObjectToWorld(i.positionOS);
				half3 nWS = half3(SafeNormalize(TransformObjectToWorldNormal(i.normalOS)));
				return GillaMetaOutput(i, RockSurfaceAt(positionWS, nWS).albedo, 0);
			}
			ENDHLSL
		}
	}
	FallBack Off
}
