// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

Shader "Gilla/Rock" {
	// Cave / mine rock walls (static world geometry, baked with Bakery). The rock photo and its
	// normal map are projected from world space along the three axes (no UVs needed, no seams
	// between meshes), one photo every _Tile metres. A very low-frequency look-up of the same
	// photo varies the tint across the cave, and what faces up is tinted _Floor (dust, gravel).
	// Christmas update: the map's snow (GillaSnowTexGlobal's globals, the same snow Gilla/LitSnowTex lays)
	// settles on the rock's floors and frosts its walls in the forward pass. No material property: with the
	// globals at 0 (no GillaSnowTexGlobal, so not Christmas) it's skipped and the rock draws as before.
	Properties {
		_BaseMap ("Rock Photo", 2D) = "white" {}
		_BaseColor ("Colour", Vector) = (1,1,1,1)
		[NoScaleOffset] [Normal] _BumpMap ("Normal Map", 2D) = "bump" {}
		_BumpScale ("Normal Strength", Float) = 1
		_Tile ("Photo's Size (m)", Float) = 2.8
		_Blend ("Side Blend Sharpness", Range(1, 16)) = 6
		_Variation ("Tint Variation", Range(0, 1)) = 0.35
		_Floor ("What Faces Up (tint)", Vector) = (0.78,0.7,0.62,1)
		_Smoothness ("Smoothness", Range(0, 1)) = 0
		// Christmas: the map-wide snow (GillaSnowTexGlobal) shows on this rock only when on. On for the BE THE
		// MONSTER caves' rock alone (GillaXmasCaveSnowOnly), so the base cave and the deep mines stay bare.
		[ToggleUI] _SnowHere ("Christmas Snow On This Rock", Float) = 0
	}
	SubShader {
		Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }

		HLSLINCLUDE
		#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
		CBUFFER_START(UnityPerMaterial)
			float4 _BaseMap_ST;
			half4 _BaseColor;
			half _BumpScale;
			float _Tile;
			half _Blend;
			half _Variation;
			half4 _Floor;
			half _Smoothness;
			half _SnowHere;
		CBUFFER_END
		// Sampled with GillaCore's forced-repeat sampler (world positions aren't 0..1).
		TEXTURE2D(_BaseMap);
		TEXTURE2D(_BumpMap);
		#include "GillaCore.hlsl"

		// World position -> photo space: one photo per _Tile metres, then the photo's tiling/offset.
		float3 RockPhotoSpace(float3 positionWS)
		{
			return positionWS / max(abs(_Tile), 0.01);
		}

		// Quest: a projection weighing under ROCK_SKIP is left out (its samples skipped, the other planes
		// weighted up to make up for it). Across most of a wall or floor only one plane counts, so a pixel
		// takes one photo sample and one normal sample, not three of each; only near edges and slopes do
		// two or three. The planes are sampled with their coordinates' own derivatives (worked out before
		// any is skipped), so leaving a plane out never shows a seam.
		#define ROCK_SKIP 0.02h

		half3 RockWeights(half3 nWS)
		{
			half3 w = GillaTriplanarWeights(nWS, max(_Blend, 1.0h));
			w *= step(ROCK_SKIP, w);
			return w / max(w.x + w.y + w.z, 1e-4h);
		}

		// The three planes' coordinates and their screen derivatives.
		struct RockUV
		{
			float2 x, y, z;
			float2 xdx, xdy, ydx, ydy, zdx, zdy;
		};

		RockUV RockUVs(float3 p)
		{
			RockUV u;
			u.x = TRANSFORM_TEX(p.zy, _BaseMap);
			u.y = TRANSFORM_TEX(p.xz, _BaseMap);
			u.z = TRANSFORM_TEX(p.xy, _BaseMap);
			u.xdx = ddx(u.x); u.xdy = ddy(u.x);
			u.ydx = ddx(u.y); u.ydy = ddy(u.y);
			u.zdx = ddx(u.z); u.zdy = ddy(u.z);
			return u;
		}

		// Albedo: triplanar photo, tint variation, floor tint. p = RockPhotoSpace(positionWS).
		half3 RockAlbedoAt(RockUV u, float3 p, half3 nWS, half3 w)
		{
			half3 photo = 0;
			UNITY_BRANCH if (w.x > 0) photo += SAMPLE_TEXTURE2D_GRAD(_BaseMap, sampler_gilla_trilinear_repeat, u.x, u.xdx, u.xdy).rgb * w.x;
			UNITY_BRANCH if (w.y > 0) photo += SAMPLE_TEXTURE2D_GRAD(_BaseMap, sampler_gilla_trilinear_repeat, u.y, u.ydx, u.ydy).rgb * w.y;
			UNITY_BRANCH if (w.z > 0) photo += SAMPLE_TEXTURE2D_GRAD(_BaseMap, sampler_gilla_trilinear_repeat, u.z, u.zdx, u.zdy).rgb * w.z;
			half3 albedo = photo * _BaseColor.rgb;

			// Tint variation: the photo looked up ~7x larger (and blurred) along a slanted axis (one
			// sample, never flat on any wall or floor), compared with the photo's own average (its
			// last mip), so neighbouring stretches of rock differ in tone and warmth.
			float2 macroUV = float2(p.x + p.y * 0.5, p.z - p.y * 0.5) * 0.14 + 0.37;
			const half3 lumW = half3(0.299h, 0.587h, 0.114h);
			half macro = dot(SAMPLE_TEXTURE2D_BIAS(_BaseMap, sampler_gilla_trilinear_repeat, macroUV, 2.0).rgb, lumW);
			half avg = dot(SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_gilla_trilinear_repeat, float2(0.5, 0.5), 14.0).rgb, lumW);
			half vary = clamp((macro - avg) / max(avg, 0.05h) * 2.0h, -1.0h, 1.0h);
			albedo *= max(1.0h + _Variation * vary * half3(0.85h, 1.0h, 1.2h), 0.0h);

			// What faces up: tinted, with a ragged edge broken up by the photo itself.
			half up = smoothstep(0.45h, 0.8h, nWS.y + (photo.g - 0.5h) * 0.3h);
			albedo *= lerp(half3(1.0h, 1.0h, 1.0h), _Floor.rgb, up);
			return albedo;
		}

		half3 RockAlbedo(float3 p, half3 nWS, half3 w)
		{
			return RockAlbedoAt(RockUVs(p), p, nWS, w);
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
			#pragma shader_feature_local_fragment _NORMALMAP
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
				float4 positionWSFog : TEXCOORD0;  // xyz = world position, w = fog
				half3 normalWS : TEXCOORD1;
				GILLA_GI_VARYINGS(2)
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
				o.positionWSFog = float4(p.positionWS, ComputeFogFactor(p.positionCS.z));
				o.normalWS = TransformObjectToWorldNormal(i.normalOS);
				GILLA_TRANSFER_GI(i.lightmapUV, o.normalWS, o)
				return o;
			}

			// ---- Christmas: the map's snow ------------------------------------------------------------
			// Globals set by GillaSnowTexGlobal (Xmas_WinterCozy's "Snow Texture Over The Map"), the same ones
			// Gilla/LitSnowTex reads, so the rock's snow matches the rest of the map's (lighter in BE THE
			// MONSTER's maps). Quest: one uniform branch (the same for every pixel) skips it all when the
			// amounts are 0, otherwise two looks into the small snow mask and a lerp; no keyword, no pass.
			// The mask is sampled with the position's own derivatives, taken before the branch (gradient
			// operations can't sit inside flow control), as the rock's photo is.
			float _GillaSnowAmount;
			float _GillaSnowWalls;
			float _GillaSnowScale;
			half4 _GillaSnowColour;
			TEXTURE2D(_GillaSnowMask);
			SAMPLER(sampler_GillaSnowMask);

			// Snow settles on what faces up (the more the amount, the steeper; its edge broken up by the
			// mask seen from above), frost creeps over what faces sideways (the mask seen along the wall's
			// own axis, picked by the geometric normal so bumps don't flip it). Both lighten the rock toward
			// the snow colour and give it the snow's soft sheen. n = the normal-mapped normal.
			void RockSnow(float3 positionWS, half3 nGeo, half3 n, inout half3 albedo, inout half gloss)
			{
				float3 dpx = ddx(positionWS);
				float3 dpy = ddy(positionWS);
				UNITY_BRANCH if (_SnowHere > 0.5h && (_GillaSnowAmount > 0.0 || _GillaSnowWalls > 0.0))
				{
					float inv = 1.0 / max(_GillaSnowScale, 0.01);
					bool alongX = abs(nGeo.x) > abs(nGeo.z);
					float2 sideP = alongX ? positionWS.zy : positionWS.xy;
					float2 sideDx = alongX ? dpx.zy : dpx.xy;
					float2 sideDy = alongX ? dpy.zy : dpy.xy;
					half topMask = SAMPLE_TEXTURE2D_GRAD(_GillaSnowMask, sampler_GillaSnowMask, positionWS.xz * inv, dpx.xz * inv, dpy.xz * inv).r;
					half grain = SAMPLE_TEXTURE2D_GRAD(_GillaSnowMask, sampler_GillaSnowMask, positionWS.xz * (inv * 5.3) + 0.37, dpx.xz * (inv * 5.3), dpy.xz * (inv * 5.3)).r;
					half sideMask = SAMPLE_TEXTURE2D_GRAD(_GillaSnowMask, sampler_GillaSnowMask, sideP * inv, sideDx * inv, sideDy * inv).r;
					half amount = (half)_GillaSnowAmount;
					// frost patches, not a solid coat (as GillaLitSnowForwardPass's GillaSnowSurface)
					half edge = 1.0h - amount * 0.75h;
					half patch = smoothstep(edge, edge + 0.18h, topMask) * step(0.0001h, amount);
					half top = patch * smoothstep(0.55h, 0.85h, n.y) * lerp(0.55h, 1.0h, grain) * 0.75h;
					half side = saturate(1.0h - abs(n.y) * 1.5h) * (half)_GillaSnowWalls * smoothstep(0.35h, 0.75h, sideMask);
					half k = saturate(max(top, side * 0.75h));
					albedo = lerp(albedo, _GillaSnowColour.rgb, k);
					gloss = lerp(gloss, 0.3h, k);
				}
			}

			// Triplanar normal mapping, whiteout blend: each plane's tangent-space normal is swizzled
			// into world space around the geometric normal (Ben Golus' method).
			half3 RockNormal(RockUV u, half3 nGeo, half3 w)
			{
			#if defined(_NORMALMAP)
				// (a plane left out adds nothing; its sample is skipped)
				half3 n = 0;
				UNITY_BRANCH if (w.x > 0)
				{
					half3 tX = UnpackNormalScale(SAMPLE_TEXTURE2D_GRAD(_BumpMap, sampler_gilla_trilinear_repeat, u.x, u.xdx, u.xdy), _BumpScale);
					tX = half3(tX.xy + nGeo.zy, abs(tX.z) * nGeo.x);
					n += tX.zyx * w.x;
				}
				UNITY_BRANCH if (w.y > 0)
				{
					half3 tY = UnpackNormalScale(SAMPLE_TEXTURE2D_GRAD(_BumpMap, sampler_gilla_trilinear_repeat, u.y, u.ydx, u.ydy), _BumpScale);
					tY = half3(tY.xy + nGeo.xz, abs(tY.z) * nGeo.y);
					n += tY.xzy * w.y;
				}
				UNITY_BRANCH if (w.z > 0)
				{
					half3 tZ = UnpackNormalScale(SAMPLE_TEXTURE2D_GRAD(_BumpMap, sampler_gilla_trilinear_repeat, u.z, u.zdx, u.zdy), _BumpScale);
					tZ = half3(tZ.xy + nGeo.xy, abs(tZ.z) * nGeo.z);
					n += tZ.xyz * w.z;
				}
				return half3(SafeNormalize(float3(n)));
			#else
				return nGeo;
			#endif
			}

			half4 frag(Varyings i) : SV_Target {
				UNITY_SETUP_INSTANCE_ID(i);
				UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
				float3 positionWS = i.positionWSFog.xyz;
				half3 nGeo = normalize(i.normalWS);
				float3 p = RockPhotoSpace(positionWS);
				half3 w = RockWeights(nGeo);
				RockUV u = RockUVs(p);

				half3 albedo = RockAlbedoAt(u, p, nGeo, w);
				half3 n = RockNormal(u, nGeo, w);
				half gloss = _Smoothness;
				RockSnow(positionWS, nGeo, n, albedo, gloss);
				half3 v = GetWorldSpaceNormalizeViewDir(positionWS);

				GillaGI gi = GillaSurfaceGI(GILLA_GI_UV(i), positionWS, n, i.positionCS);
				half3 col = albedo * gi.bakedGI * gi.ambientOcclusion;
				col += GillaShadeLight(gi.mainLight, n, v, albedo, gloss) * gi.directOcclusion;
				GILLA_ADDITIONAL_LIGHTS_BEGIN(positionWS, i.positionCS, gi.shadowMask)
					col += GillaShadeLight(light, n, v, albedo, gloss);
				GILLA_ADDITIONAL_LIGHTS_END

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

		// What the lightmapper sees: the same world-projected albedo (the bake renders each object
		// with its own transform, so world space is right here too).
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
				half3 nWS = half3(SafeNormalize(TransformObjectToWorldNormal(i.normalOS)));
				half3 albedo = RockAlbedo(RockPhotoSpace(positionWS), nWS, RockWeights(nWS));
				return GillaMetaOutput(i, albedo, 0);
			}
			ENDHLSL
		}
	}
	FallBack Off
}
