// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

Shader "Gilla/Ore" {
	// Mineable ore (GillaOre's mineral / crystal views and the carried ore items).
	// The ore meshes are low-poly and flat shaded, with the parts painted in the vertex colour:
	// white = mineral (_PrimaryColor), black = rock (_SecondaryColor). Every texture is projected
	// from the object's own shape (scaled to metres, so it rides along with a carried piece) on
	// the axis each flat face looks along most: one sample per texture, no seams on a facet.
	//   Veins: _VeinMap seen _VeinDepth metres below the surface (along your view), glowing
	//          the mineral's colour, through the rock too at _RockGlow strength.
	//   Hits:  GillaOre sets _Health (1 whole .. 0 broken) and _Flash (1 at a hit, dying away)
	//          with a MaterialPropertyBlock, and _CrackAt: where it was struck, object space
	//          (not a material property: a plain uniform, so the material stays SRP batched).
	//          _CrackMap red is the crack line, green when that crack opens: high green opens
	//          first, nearer the strike opens first, and an open crack widens and glows.
	//   Outline: the one-sided screen outline of Gilla/RimLit (back faces pushed out along the
	//          smooth normal the ore meshes carry in UV3, so it doesn't split at the facets).
	Properties {
		_PrimaryColor ("Mineral", Vector) = (0.65,0.31,0.16,1)
		_SecondaryColor ("Rock", Vector) = (0.21,0.37,0.47,1)
		_PrimarySmoothness ("Mineral Smoothness", Range(0, 1)) = 0.6
		_SecondarySmoothness ("Rock Smoothness", Range(0, 1)) = 0.05
		[NoScaleOffset] _RockMap ("Rock Photo (grey, tinted the rock's colour)", 2D) = "white" {}
		_RockTiling ("Rock Photo Tiling (per metre)", Float) = 1.6
		[Header(Glow)] [NoScaleOffset] _VeinMap ("Veins (grey)", 2D) = "black" {}
		_VeinTiling ("Vein Tiling (per metre)", Float) = 1.1
		_VeinDepth ("Vein Depth (m, along your view)", Range(0, 0.2)) = 0.05
		_GlowBase ("Glow Everywhere", Range(0, 2)) = 0.12
		_RockGlow ("Rock Glow (so its seams read in the dark, not as holes)", Range(0, 1)) = 0.35
		_Glow ("Glow Through The Veins", Range(0, 8)) = 1.4
		[HDR] _FresnelColor ("Rim", Vector) = (2,2,2,1)
		_FresnelPower ("Rim Tightness", Range(1, 16)) = 6
		[Header(Hits)] [NoScaleOffset] _CrackMap ("Cracks (red line, green when it opens)", 2D) = "black" {}
		_CrackTiling ("Crack Tiling (per metre)", Float) = 1.8
		[HDR] _CracksColor ("Cracks", Vector) = (3,3,3,1)
		_Health ("Health", Range(0, 1)) = 1
		_Flash ("Flash", Range(0, 1)) = 0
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
			half4 _PrimaryColor;
			half4 _SecondaryColor;
			half _PrimarySmoothness;
			half _SecondarySmoothness;
			float _RockTiling;
			float _VeinTiling;
			float _VeinDepth;
			half _GlowBase;
			half _RockGlow;
			half _Glow;
			half4 _FresnelColor;
			half _FresnelPower;
			float _CrackTiling;
			half4 _CracksColor;
			half _Health;
			half _Flash;
			half4 _OutlineColor;
			float _EdgeWidth;
			float _EdgePixels;
			float4 _RimSide;
			half _RimReach;
		CBUFFER_END
		// GillaOre (CrackAtId): the strike point in object space. Script-only uniform, outside the
		// material CBUFFER on purpose; (0,0,0) = the middle of the ore.
		float4 _CrackAt;

		TEXTURE2D(_RockMap);
		TEXTURE2D(_VeinMap);
		TEXTURE2D(_CrackMap);
		#include "GillaCore.hlsl"

		// Uniform object scale, so "per metre" means metres on a scaled ore too.
		float OreScale()
		{
			float4x4 m = GetObjectToWorldMatrix();
			return length(float3(m[0].x, m[1].x, m[2].x));
		}

		// The plane a facet looks along most (n = object normal, flat across a facet).
		float2 OreProject(float3 p, half3 n)
		{
			half3 a = abs(n);
			return (a.x >= a.y && a.x >= a.z) ? p.zy : ((a.y >= a.z) ? p.xz : p.xy);
		}

		struct OreSurface
		{
			half3 albedo;
			half3 emission;     // view independent glow (veins, cracks, flash)
			half smoothness;
			half mineral;       // 1 mineral, 0 rock
		};

		// pS = object position in metres, veinP = where the veins are looked up (pS pushed in along
		// the view), nOS = object normal, mineral = vertex colour mask, distStrike = metres to _CrackAt.
		OreSurface OreSurfaceAt(float3 pS, float3 veinP, half3 nOS, half mineral, float distStrike)
		{
			OreSurface s;
			s.mineral = mineral;

			half rockPhoto = SAMPLE_TEXTURE2D(_RockMap, sampler_gilla_trilinear_repeat, OreProject(pS, nOS) * _RockTiling).r;
			half vein = SAMPLE_TEXTURE2D(_VeinMap, sampler_gilla_trilinear_repeat, OreProject(veinP, nOS) * _VeinTiling).r;
			half2 crk = SAMPLE_TEXTURE2D(_CrackMap, sampler_gilla_trilinear_repeat, OreProject(pS, nOS) * _CrackTiling).rg;

			half3 rock = _SecondaryColor.rgb * rockPhoto;
			half3 mineralCol = _PrimaryColor.rgb * lerp(1.0h, rockPhoto, 0.25h);
			half3 albedo = lerp(rock, mineralCol, mineral);

			// Cracks: a crack (green = when it opens) opens once its green, pulled up near the
			// strike, beats the health; the more open it is, the more of the red line shows.
			half near = half(saturate(1.0 - distStrike / 0.45));
			half open = saturate((crk.g * 0.65h + near * 0.35h - _Health) * 8.0h);
			half crack = saturate((crk.r - (1.0h - open)) * 4.0h);
			albedo *= 1.0h - 0.8h * crack;

			half3 glowTint = _PrimaryColor.rgb;
			half rockShare = lerp(_RockGlow, 1.0h, mineral);
			half3 emission = glowTint * ((_GlowBase + _Glow * vein) * rockShare);
			emission += _CracksColor.rgb * (0.35h + 0.65h * glowTint) * crack;
			emission += (0.5h + glowTint) * (1.5h * _Flash);

			s.albedo = albedo;
			s.emission = emission;
			s.smoothness = lerp(_SecondarySmoothness, _PrimarySmoothness, mineral);
			return s;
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
				half4 color : COLOR;            // r: 1 mineral, 0 rock
				float2 lightmapUV : TEXCOORD1;
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};
			struct Varyings {
				float4 positionCS : SV_POSITION;
				float4 positionWSFog : TEXCOORD0;   // xyz = world position, w = fog
				half3 normalWS : TEXCOORD1;
				float4 positionSStrike : TEXCOORD2; // xyz = object position in metres, w = metres to the strike
				float4 viewOSMineral : TEXCOORD3;   // xyz = object-space view vector (un-normalised), w = mineral
				half3 normalOS : TEXCOORD4;
				GILLA_GI_VARYINGS(5)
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
				o.normalOS = i.normalOS;
				float scale = OreScale();
				o.positionSStrike = float4(i.positionOS.xyz * scale, distance(i.positionOS.xyz, _CrackAt.xyz) * scale);
				// Linear in the vertex position, so it interpolates exactly (per eye in stereo).
				o.viewOSMineral = float4(TransformWorldToObjectDir(GetWorldSpaceViewDir(p.positionWS), false), i.color.r);
				GILLA_TRANSFER_GI(i.lightmapUV, o.normalWS, o)
				return o;
			}

			half4 frag(Varyings i) : SV_Target {
				UNITY_SETUP_INSTANCE_ID(i);
				UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
				float3 positionWS = i.positionWSFog.xyz;
				half3 n = normalize(i.normalWS);
				half3 v = GetWorldSpaceNormalizeViewDir(positionWS);

				float3 pS = i.positionSStrike.xyz;
				float3 vOS = SafeNormalize(i.viewOSMineral.xyz);
				float3 veinP = pS - vOS * _VeinDepth;
				OreSurface s = OreSurfaceAt(pS, veinP, i.normalOS, half(saturate(i.viewOSMineral.w)), i.positionSStrike.w);

				GillaGI gi = GillaSurfaceGI(GILLA_GI_UV(i), positionWS, n, i.positionCS);
				half3 col = s.albedo * gi.bakedGI * gi.ambientOcclusion;
				col += GillaShadeLight(gi.mainLight, n, v, s.albedo, s.smoothness) * gi.directOcclusion;
				GILLA_ADDITIONAL_LIGHTS_BEGIN(positionWS, i.positionCS, gi.shadowMask)
					col += GillaShadeLight(light, n, v, s.albedo, s.smoothness);
				GILLA_ADDITIONAL_LIGHTS_END

				// Self glow + rim
				half ndv = saturate(dot(n, v));
				col += s.emission;
				col += _FresnelColor.rgb * (pow(1.0h - ndv, _FresnelPower) * lerp(0.5h, 1.0h, s.mineral));

				col = MixFog(col, i.positionWSFog.w);
				return half4(col, 1);
			}
			ENDHLSL
		}

		// One-sided screen outline (as Gilla/RimLit): the back faces pushed out along the smooth
		// normal (UV3, else the mesh normal). Not mirrored into the depth / shadow passes on purpose.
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
				float4 smoothNormal : TEXCOORD3;   // ore meshes: averaged normal across the facets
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
				float3 nOS = dot(v.smoothNormal.xyz, v.smoothNormal.xyz) > 0.25 ? v.smoothNormal.xyz : v.normalOS;
				float3 pWS = TransformObjectToWorld(v.positionOS.xyz);
				float3 nWS = TransformObjectToWorldNormal(nOS);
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

		// What the lightmapper sees. Its own vertex stage (GillaMetaVert has no vertex colour, and
		// the mineral / rock split lives there). No viewer: the veins are taken at the surface,
		// the rim and the hit effects are left out.
		Pass {
			Name "Meta"
			Tags { "LightMode"="Meta" }
			Cull Off
			HLSLPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#pragma shader_feature EDITOR_VISUALIZATION
			#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/MetaInput.hlsl"

			struct Attributes {
				float4 positionOS : POSITION;
				float3 normalOS : NORMAL;
				half4 color : COLOR;
				float2 uv0 : TEXCOORD0;
				float2 uv1 : TEXCOORD1;
				float2 uv2 : TEXCOORD2;
			};
			struct Varyings {
				float4 positionCS : SV_POSITION;
				float4 positionSMineral : TEXCOORD0;   // xyz = object position in metres, w = mineral
				half3 normalOS : TEXCOORD1;
			#if defined(EDITOR_VISUALIZATION)
				float2 VizUV : TEXCOORD2;
				float4 LightCoord : TEXCOORD3;
			#endif
			};

			Varyings vert(Attributes i) {
				Varyings o = (Varyings)0;
				o.positionCS = UnityMetaVertexPosition(i.positionOS.xyz, i.uv1, i.uv2);
				o.positionSMineral = float4(i.positionOS.xyz * OreScale(), i.color.r);
				o.normalOS = i.normalOS;
			#if defined(EDITOR_VISUALIZATION)
				UnityEditorVizData(i.positionOS.xyz, i.uv0, i.uv1, i.uv2, o.VizUV, o.LightCoord);
			#endif
				return o;
			}

			half4 frag(Varyings i) : SV_Target {
				float3 pS = i.positionSMineral.xyz;
				// Health 1 / no flash in a bake: pass a strike distance far enough to keep cracks shut.
				OreSurface s = OreSurfaceAt(pS, pS, i.normalOS, half(saturate(i.positionSMineral.w)), 1e3);
				UnityMetaInput m = (UnityMetaInput)0;
				m.Albedo = s.albedo;
				m.Emission = s.emission;
			#if defined(EDITOR_VISUALIZATION)
				m.VizUV = i.VizUV;
				m.LightCoord = i.LightCoord;
			#endif
				return UnityMetaFragment(m);
			}
			ENDHLSL
		}
	}
	FallBack Off
}
