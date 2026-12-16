// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

Shader "Gilla/GoreCrater" {
	Properties {
		[MainTexture] _BaseMap ("Raw Flesh Photo (tiling, projected from the mesh's shape)", 2D) = "white" {}
		[MainColor] _BaseColor ("Tint", Color) = (1,1,1,1)
		_Bump ("How Much the Photo Stands Out", Float) = 0.02
		_Wet ("How Wet", Range(0, 1)) = 0.3
		_Tiles ("Photo Repeats (per unit of the body)", Float) = 6
		[NoScaleOffset] _WoundNoise ("What Breaks the Blood Up", 2D) = "gray" {}
		_DownThere ("Light From All Round at the Bottom", Range(0, 1)) = 0.3
		_Bounce ("Light Bouncing Round Inside", Range(0, 2)) = 0.85
		_Open ("Out in the Open, Not Down a Hole (GillaRip: lit as any surface is)", Range(0, 1)) = 0
		_Film ("Blood Everywhere", Range(0, 1)) = 0.52
		_Runs ("Blood In Patches", Range(0, 1)) = 0.4
		_Least ("Blood At the Least", Range(0, 1)) = 0.35
		_Pool ("Blood Where It Faces Up", Range(0, 1)) = 0.9
		[Header(Raw Meat Look)] _Raw ("How Raw (dark maroon meat, pale fat kept; 0 = the photo as it is)", Range(0, 1)) = 1
		_MeatTint ("Meat (linear colour, times the photo's brightness)", Vector) = (0.20, 0.012, 0.012, 0)
		_FatTint ("Fat (linear colour, times the photo)", Vector) = (0.45, 0.12, 0.10, 0)
		_FatFrom ("Fat From (photo brightness: below it's meat)", Range(0, 1)) = 0.7
		_FatTo ("Fat To (photo brightness: above it's fat)", Range(0, 1)) = 0.9
		_BloodTint ("Blood (linear colour)", Vector) = (0.22, 0.012, 0.012, 0)
		[Header(Saw Cut)] _KerfOn ("Saw Cut (GillaWounds: show only what the saw has opened so far)", Float) = 0
		_KerfC ("Saw Cut: Middle, Half Length (0 = right across)", Vector) = (0,0,0,0)
		_KerfN ("Saw Cut: Blade Normal", Vector) = (1,0,0,1)
		_KerfD ("Saw Cut: Way In, Half Depth", Vector) = (0,0,1,1)
	}
	SubShader {
		Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }

		HLSLINCLUDE
		#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
		CBUFFER_START(UnityPerMaterial)
			float4 _BaseMap_ST;
			half4 _BaseColor;
			float _Bump;
			half _Wet;
			float _Tiles;
			half _DownThere;
			half _Bounce;
			half _Open;
			half _Film;
			half _Runs;
			half _Least;
			half _Pool;
			half _Raw;
			half4 _MeatTint;
			half4 _FatTint;
			half _FatFrom;
			half _FatTo;
			half4 _BloodTint;
			half _KerfOn;
			float4 _KerfC;
			float4 _KerfN;
			float4 _KerfD;
		CBUFFER_END
		TEXTURE2D(_BaseMap);
		TEXTURE2D(_WoundNoise);
		#include "GillaCore.hlsl"

		// The crater walls have no useful UVs, so the (tiling) flesh photo is projected from object
		// space along the three axes. Tiling/offset of the photo are applied on each plane, and the
		// sampler forces repeat so a clamped import can't smear it.
		half3 CraterFlesh(float3 positionOS, half3 nOS, out half lum)
		{
			half3 n2 = nOS * nOS;
			half3 w = n2 * n2;
			w /= max(w.x + w.y + w.z, 1e-4h);
			float3 p = positionOS * _Tiles;
			half3 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_gilla_trilinear_repeat, TRANSFORM_TEX(p.zy, _BaseMap)).rgb * w.x
			        + SAMPLE_TEXTURE2D(_BaseMap, sampler_gilla_trilinear_repeat, TRANSFORM_TEX(p.xz, _BaseMap)).rgb * w.y
			        + SAMPLE_TEXTURE2D(_BaseMap, sampler_gilla_trilinear_repeat, TRANSFORM_TEX(p.xy, _BaseMap)).rgb * w.z;
			// raw meat: the photo's mid tones go dark maroon (keeping its mottling), its light streaks stay pale fat
			half lc = dot(c, half3(0.299h, 0.587h, 0.114h));
			half3 meat = _MeatTint.rgb * (0.3h + 1.2h * lc);
			half3 fat = c * _FatTint.rgb;
			half3 rawLook = lerp(meat, fat, smoothstep(_FatFrom, _FatTo, lc));
			c = lerp(c, rawLook, _Raw);
			lum = dot(c, half3(0.299h, 0.587h, 0.114h));
			return c;
		}

		half CraterNoise(float3 positionOS, half3 nOS)
		{
			half3 w = abs(nOS);
			w /= max(w.x + w.y + w.z, 1e-4h);
			float3 p = positionOS * (_Tiles * 0.35);
			return SAMPLE_TEXTURE2D(_WoundNoise, sampler_gilla_trilinear_repeat, p.zy).r * w.x
			     + SAMPLE_TEXTURE2D(_WoundNoise, sampler_gilla_trilinear_repeat, p.xz).r * w.y
			     + SAMPLE_TEXTURE2D(_WoundNoise, sampler_gilla_trilinear_repeat, p.xy).r * w.z;
		}

		// How much blood covers the flesh: a film everywhere, patches, and pools where it faces up.
		half3 CraterAlbedo(half3 flesh, half lum, half noise, half upY, out half blood)
		{
			half patches = smoothstep(0.5h - _Runs * 0.3h, 0.6h, noise);
			half film = _Film * lerp(1.0h, patches, _Runs);
			half up = saturate(upY) * _Pool * smoothstep(0.3h, 0.7h, noise + 0.2h);
			blood = saturate(max(_Least, max(film, up)));
			half3 bloodCol = _BloodTint.rgb * (0.6h + 0.4h * lum);
			return lerp(flesh, bloodCol, blood);
		}

		// ---- Saw cut (GillaWounds.KerfBox puts one kerf on a copy of this material for the flesh
		// walls of a saw slot). The kerf is the box Gilla/ApeWounded cuts out of the skin:
		//   _KerfC xyz = middle, w = half length along the cut (0 = right across)
		//   _KerfN xyz = the blade normal (the walls lie across it, so its w is not used here)
		//   _KerfD xyz = the way the saw goes in, w = half the depth sawn so far
		// With _KerfOn the walls show only inside the box depth and length: they open up as the
		// saw goes in. Measured in the rest pose (UV2 normal / UV3 position) when the mesh carries
		// one, as the skin does, else in object space.
		float KerfOutside(float3 p)   // > 0 outside the sawn part, roughly metres
		{
			float3 nn = _KerfN.xyz * rsqrt(max(dot(_KerfN.xyz, _KerfN.xyz), 1e-8));
			float3 dd = _KerfD.xyz - nn * dot(_KerfD.xyz, nn);
			dd *= rsqrt(max(dot(dd, dd), 1e-8));
			float3 ll = cross(nn, dd);
			float3 q = p - _KerfC.xyz;
			float2 a = abs(float2(dot(q, dd), dot(q, ll))) - float2(_KerfD.w, _KerfC.w > 0.0 ? _KerfC.w : 1e4);
			return max(a.x, a.y);
		}

		// clip() value: negative (cut away) outside the sawn part while _KerfOn.
		float KerfKeep(float3 kerfPos)
		{
			return _KerfOn > 0.5h ? -KerfOutside(kerfPos) : 1.0;
		}

		float3 KerfSpace(float3 positionOS, float3 restNormal, float3 restPos)
		{
			return dot(restNormal, restNormal) > 0.01 ? restPos : positionOS;
		}

		// Utility passes with the cut (as GillaCore's, plus the kerf position).
		struct KerfUtilAttributes
		{
			float4 positionOS : POSITION;
			float3 normalOS   : NORMAL;
			float3 restNormal : TEXCOORD2;
			float3 restPos    : TEXCOORD3;
			UNITY_VERTEX_INPUT_INSTANCE_ID
		};

		struct KerfUtilVaryings
		{
			float4 positionCS : SV_POSITION;
			float3 kerfPos    : TEXCOORD0;
			UNITY_VERTEX_INPUT_INSTANCE_ID
			UNITY_VERTEX_OUTPUT_STEREO
		};

		struct KerfDepthNormalsVaryings
		{
			float4 positionCS : SV_POSITION;
			float3 kerfPos    : TEXCOORD0;
			half3  normalWS   : TEXCOORD1;
			UNITY_VERTEX_INPUT_INSTANCE_ID
			UNITY_VERTEX_OUTPUT_STEREO
		};

		KerfUtilVaryings KerfShadowVert(KerfUtilAttributes i)
		{
			KerfUtilVaryings o = (KerfUtilVaryings)0;
			UNITY_SETUP_INSTANCE_ID(i);
			UNITY_TRANSFER_INSTANCE_ID(i, o);
			UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
			float3 positionWS = TransformObjectToWorld(i.positionOS.xyz);
			float3 normalWS = TransformObjectToWorldNormal(i.normalOS);
		#if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
			float3 lightDirectionWS = normalize(_LightPosition - positionWS);
		#else
			float3 lightDirectionWS = _LightDirection;
		#endif
			o.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS)));
			o.kerfPos = KerfSpace(i.positionOS.xyz, i.restNormal, i.restPos);
			return o;
		}

		half4 KerfShadowFrag(KerfUtilVaryings i) : SV_Target
		{
			UNITY_SETUP_INSTANCE_ID(i);
			UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
			clip(KerfKeep(i.kerfPos));
			return 0;
		}

		KerfUtilVaryings KerfDepthVert(KerfUtilAttributes i)
		{
			KerfUtilVaryings o = (KerfUtilVaryings)0;
			UNITY_SETUP_INSTANCE_ID(i);
			UNITY_TRANSFER_INSTANCE_ID(i, o);
			UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
			o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
			o.kerfPos = KerfSpace(i.positionOS.xyz, i.restNormal, i.restPos);
			return o;
		}

		half KerfDepthFrag(KerfUtilVaryings i) : SV_Target
		{
			UNITY_SETUP_INSTANCE_ID(i);
			UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
			clip(KerfKeep(i.kerfPos));
			return i.positionCS.z;
		}

		KerfDepthNormalsVaryings KerfDepthNormalsVert(KerfUtilAttributes i)
		{
			KerfDepthNormalsVaryings o = (KerfDepthNormalsVaryings)0;
			UNITY_SETUP_INSTANCE_ID(i);
			UNITY_TRANSFER_INSTANCE_ID(i, o);
			UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
			o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
			o.normalWS = TransformObjectToWorldNormal(i.normalOS);
			o.kerfPos = KerfSpace(i.positionOS.xyz, i.restNormal, i.restPos);
			return o;
		}

		half4 KerfDepthNormalsFrag(KerfDepthNormalsVaryings i) : SV_Target
		{
			UNITY_SETUP_INSTANCE_ID(i);
			UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
			clip(KerfKeep(i.kerfPos));
			float3 n = NormalizeNormalPerPixel(i.normalWS);
		#if defined(_GBUFFER_NORMALS_OCT)
			float2 oct = PackNormalOctQuadEncode(n);
			return half4(PackFloat2To888(saturate(oct * 0.5 + 0.5)), 0.0);
		#else
			return half4(n, 0.0);
		#endif
		}

		half3 CraterLight(Light l, half3 n, half3 v, half3 albedo, half wet, half shininess)
		{
			half3 radiance = l.color * (l.distanceAttenuation * l.shadowAttenuation);
			half ndl = saturate(dot(n, l.direction));
			half3 h = SafeNormalize(float3(l.direction) + float3(v));
			return radiance * ndl * (albedo + wet * pow(saturate(dot(n, h)), shininess));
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
				float3 restNormal : TEXCOORD2;  // saw walls: rest pose, the space the kerf is given in
				float3 restPos : TEXCOORD3;
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};
			struct Varyings {
				float4 positionCS : SV_POSITION;
				float3 positionWS : TEXCOORD0;
				half3 normalWS : TEXCOORD1;
				float4 positionOSFog : TEXCOORD2;   // xyz = object position (projection), w = fog
				half3 normalOS : TEXCOORD3;
				GILLA_GI_VARYINGS(4)
				float3 kerfPos : TEXCOORD5;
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
				o.positionOSFog = float4(i.positionOS.xyz, ComputeFogFactor(p.positionCS.z));
				o.normalOS = i.normalOS;
				o.kerfPos = KerfSpace(i.positionOS.xyz, i.restNormal, i.restPos);
				GILLA_TRANSFER_GI(i.lightmapUV, o.normalWS, o)
				return o;
			}

			half4 frag(Varyings i) : SV_Target {
				UNITY_SETUP_INSTANCE_ID(i);
				UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

				// Saw cut: only what the saw has opened so far; freshest (darker, wetter) at its edge.
				float kerfKeep = KerfKeep(i.kerfPos);
				clip(kerfKeep);
				half kerfEdge = _KerfOn > 0.5h ? half(saturate(1.0 - kerfKeep / 0.008)) : 0.0h;

				half3 nOS = i.normalOS;   // only used for projection weights (ratios): no normalize needed
				float3 nGeo = normalize(float3(i.normalWS));
				half lum;
				half3 flesh = CraterFlesh(i.positionOSFog.xyz, nOS, lum) * _BaseColor.rgb;

				// Bump from the photo's luminance, using screen-space derivatives. These values are
				// tiny (pixel-sized), so this part stays in full float precision.
				float3 dpx = ddx(i.positionWS);
				float3 dpy = ddy(i.positionWS);
				float dhx = ddx(float(lum)) * _Bump;
				float dhy = ddy(float(lum)) * _Bump;
				float3 r1 = cross(dpy, nGeo);
				float3 r2 = cross(nGeo, dpx);
				float det = dot(dpx, r1);
				float3 grad = sign(det) * (dhx * r1 + dhy * r2);
				float3 bumped = abs(det) * nGeo - grad * 50.0;
				float bumpedLen2 = dot(bumped, bumped);
				half3 N = half3(bumpedLen2 > 1e-30 ? bumped * rsqrt(bumpedLen2) : nGeo);

				// blood
				half noise = CraterNoise(i.positionOSFog.xyz, nOS);
				half blood;
				half3 albedo = CraterAlbedo(flesh, lum, noise, N.y, blood);
				albedo *= 1.0h - 0.45h * kerfEdge;
				half wet = saturate(_Wet + blood * 0.5h + kerfEdge * 0.4h);
				half3 V = GetWorldSpaceNormalizeViewDir(i.positionWS);
				half shininess = lerp(16.0h, 256.0h, wet);

			#if defined(LIGHTMAP_ON)
				GillaGI gi = GillaSurfaceGI(i.lightmapUV, i.positionWS, N, i.positionCS);
				half3 sh = gi.bakedGI;
				half3 holeAmb = gi.bakedGI;
			#else
				// Probe SH: L2 per vertex, the linear band re-evaluated for the bumped normal.
				float3 dn = float3(N) - nGeo;
				half3 sh = max(half3(0, 0, 0), i.vertexSH + half3(dot(unity_SHAr.xyz, dn), dot(unity_SHAg.xyz, dn), dot(unity_SHAb.xyz, dn)));
				GillaGI gi = GillaSurfaceGI(sh, i.positionWS, N, i.positionCS);
				sh = gi.bakedGI;
				half3 holeAmb = SampleSH(half3(0, 1, 0));   // constant normal: folds to a few adds
			#endif
				sh *= gi.ambientOcclusion;
				holeAmb *= _DownThere * gi.ambientOcclusion;

				half3 direct = CraterLight(gi.mainLight, N, V, albedo, wet, shininess) * gi.directOcclusion;
				GILLA_ADDITIONAL_LIGHTS_BEGIN(i.positionWS, i.positionCS, gi.shadowMask)
					direct += CraterLight(light, N, V, albedo, wet, shininess);
				GILLA_ADDITIONAL_LIGHTS_END

				// down a hole: direct light occluded, ambient flattened, bounce tinted by flesh
				half3 bounce = albedo * albedo * _Bounce * (dot(sh, half3(0.333h, 0.333h, 0.333h)) + 0.15h);
				half3 hole = albedo * holeAmb + bounce * 0.5h + direct * 0.25h;
				half3 open = albedo * sh + direct;
				half3 col = lerp(hole, open, _Open);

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
			#pragma vertex KerfShadowVert
			#pragma fragment KerfShadowFrag
			#pragma multi_compile_instancing
			#pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
			ENDHLSL
		}

		Pass {
			Name "DepthOnly"
			Tags { "LightMode"="DepthOnly" }
			ZWrite On ColorMask R Cull Back
			HLSLPROGRAM
			#pragma vertex KerfDepthVert
			#pragma fragment KerfDepthFrag
			#pragma multi_compile_instancing
			ENDHLSL
		}

		Pass {
			Name "DepthNormals"
			Tags { "LightMode"="DepthNormals" }
			ZWrite On Cull Back
			HLSLPROGRAM
			#pragma vertex KerfDepthNormalsVert
			#pragma fragment KerfDepthNormalsFrag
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
				half3 nOS = i.normalOS;
				half lum;
				half3 flesh = CraterFlesh(i.positionOS, nOS, lum) * _BaseColor.rgb;
				half noise = CraterNoise(i.positionOS, nOS);
				half blood;
				half3 albedo = CraterAlbedo(flesh, lum, noise, TransformObjectToWorldNormal(i.normalOS).y, blood);
				return GillaMetaOutput(i, albedo, 0);
			}
			ENDHLSL
		}
	}
	FallBack Off
}
