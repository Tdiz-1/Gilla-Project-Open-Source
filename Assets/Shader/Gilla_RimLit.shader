// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

Shader "Gilla/RimLit" {
	// A photo-textured, diffuse-lit surface (crystals, ore, keyboards) with a sky-photo reflection, rainbow
	// "fire" in its facets, an optional self glow, and a one-sided screen outline drawn around it.
	//
	// Newer build (rebuilt from the shipped shader):
	//  - The probes' light comes per vertex, or from the vertex colours (_VertexSH: a merged mesh such as
	//    GillaKeysAtRest's keyboard bakes each key's probe light into its colours, since one renderer only
	//    gets one probe). The reflection and the fire are lit by the probes in the reflected direction.
	//  - The reflection photo is soft-clipped (x / (x + 0.5) * 1.5) so a bright sky doesn't blow out.
	//  - The map's snow (GillaSnowTexGlobal's _GillaSnowTex* globals) settles on what faces up, on the UVs.
	//  - The outline is the back faces pushed out sideways in view space (along the smoothed normals in
	//    UV3 when the mesh has them), only where no front face of this object drew (stencil bit 128).
	//  - No lightmaps, specular or DepthNormals pass (the build has none).
	Properties {
		[MainTexture] _BaseMap ("Photo", 2D) = "white" {}
		[MainColor] _BaseColor ("Tint", Color) = (1,1,1,1)
		_Smoothness ("Smoothness", Range(0, 1)) = 0.1
		[Header(Reflection)] [NoScaleOffset] _EnvMap ("Sky Photo (equirectangular)", 2D) = "black" {}
		_EnvColor ("Reflection Tint", Color) = (1,1,1,1)
		_EnvStrength ("Reflection", Range(0, 4)) = 0
		_Fire ("Fire (colour in the facets)", Range(0, 1)) = 0
		_Glow ("Glow (lit from inside: the base cave's ore and its crystal)", Range(0, 4)) = 0
		[HideInInspector] _VertexSH ("Light probes' light from the vertex colours (a merged keyboard: GillaKeysAtRest)", Float) = 0
		[Header(Outline)] _OutlineColor ("Outline Colour", Color) = (1,1,1,1)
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
			half _Smoothness;       // kept for the materials; the build's shading has no highlight
			half4 _EnvColor;
			half _EnvStrength;
			half _Fire;
			half _Glow;
			half4 _OutlineColor;
			float _EdgeWidth;
			float _EdgePixels;
			half _RimReach;
			float4 _RimSide;
			half _VertexSH;
		CBUFFER_END

		TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
		TEXTURE2D(_EnvMap); SAMPLER(sampler_EnvMap);

		// The map's snow, set by GillaSnowTexGlobal (0 amount: no snow).
		TEXTURE2D(_GillaSnowTex); SAMPLER(sampler_GillaSnowTex);
		float _GillaSnowTexAmount;
		float4 _GillaSnowTexColor;
		float _GillaSnowTexWalls;
		float _GillaSnowTexUVTiles;

		#include "GillaCore.hlsl"

		half3 RimLitAlbedo(float2 uv) {
			return SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).rgb * _BaseColor.rgb;
		}
		ENDHLSL

		Pass {
			Name "ForwardLit"
			Tags { "LightMode"="UniversalForward" }
			Cull Back ZWrite On
			// Mark where the object itself drew, so the outline only shows around it.
			Stencil { Ref 128 WriteMask 128 Comp Always Pass Replace }

			HLSLPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
			#pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
			#pragma multi_compile_fragment _ _SHADOWS_SOFT
			#pragma multi_compile_fog
			#pragma multi_compile_instancing

			struct Attributes {
				float4 positionOS : POSITION;
				float3 normalOS : NORMAL;
				float2 uv : TEXCOORD0;
				half4 color : COLOR;            // probe light baked per key (_VertexSH)
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};
			struct Varyings {
				float4 positionCS : SV_POSITION;
				float2 uv : TEXCOORD0;
				float3 positionWS : TEXCOORD1;
				float3 normalWS : TEXCOORD2;
				float fogFactor : TEXCOORD3;
				float4 shadowCoord : TEXCOORD4;  // per vertex, cascade picked per vertex too
				half3 ambient : TEXCOORD5;       // the probes' light (or the vertex colours)
			#if defined(_ADDITIONAL_LIGHTS_VERTEX)
				half3 vertexLight : TEXCOORD6;
			#endif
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
				o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
				o.fogFactor = ComputeFogFactor(p.positionCS.z);
				o.shadowCoord = GetShadowCoord(p);
				o.ambient = _VertexSH > 0.5h ? v.color.rgb : SampleSH(o.normalWS);
			#if defined(_ADDITIONAL_LIGHTS_VERTEX)
				o.vertexLight = VertexLighting(p.positionWS, o.normalWS);
			#endif
				return o;
			}

			// The map's snow on what faces up (and up the walls by _GillaSnowTexWalls), its edge broken up by
			// the snow mask laid on the UVs: two octaves, the second rotated and ~2.4x larger.
			half RimLitSnow(float2 uv, half up) {
				UNITY_BRANCH if (_GillaSnowTexAmount <= 0.001)
					return 0.0h;
				float2 suv = uv * (_GillaSnowTexUVTiles > 0.0 ? _GillaSnowTexUVTiles : 3.0);
				float2 suv2 = float2(suv.x * 0.8 - suv.y * 0.6, suv.x * 0.6 + suv.y * 0.8) * 0.4142 + float2(0.37, 0.71);
				half m = SAMPLE_TEXTURE2D(_GillaSnowTex, sampler_GillaSnowTex, suv).r * 0.62h
				       + SAMPLE_TEXTURE2D(_GillaSnowTex, sampler_GillaSnowTex, suv2).r * 0.38h;
				m = saturate((m - 0.5h) * 1.6h + 0.5h);
				half cover = lerp((half)_GillaSnowTexWalls, 1.0h, saturate(up)) * (half)_GillaSnowTexAmount;
				half threshold = 1.0h - cover * saturate(up * 4.0h + 1.0h);   // none under overhangs
				return saturate((m - threshold) * 5.0h);
			}

			half3 Hue(half h) {
				return saturate(abs(frac(h + half3(0.0h, 0.667h, 0.333h)) * 6.0h - 3.0h) - 1.0h);
			}

			half4 frag(Varyings i) : SV_Target {
				UNITY_SETUP_INSTANCE_ID(i);
				UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
				half3 n = normalize(i.normalWS);
				half3 v = GetWorldSpaceNormalizeViewDir(i.positionWS);

				half3 albedo = RimLitAlbedo(i.uv);
				albedo = lerp(albedo, (half3)_GillaSnowTexColor.rgb, RimLitSnow(i.uv, n.y));

				// Diffuse only: the probes' light, the main light (shadowed), the other lights.
				Light mainLight = GetMainLight(i.shadowCoord, i.positionWS, half4(1, 1, 1, 1));
				half3 light = i.ambient;
				light += mainLight.color * (mainLight.distanceAttenuation * mainLight.shadowAttenuation * saturate(dot(n, mainLight.direction)));
			#if defined(_ADDITIONAL_LIGHTS)
				uint count = GetAdditionalLightsCount();
				[loop] for (uint li = 0u; li < count; ++li) {
					Light l = GetAdditionalLight(li, i.positionWS);
					light += l.color * (l.distanceAttenuation * saturate(dot(n, l.direction)));
				}
			#endif
			#if defined(_ADDITIONAL_LIGHTS_VERTEX)
				light += i.vertexLight;
			#endif
				half3 col = albedo * light;

				// Sky photo reflection (equirectangular; no mips, so LOD 0 also hides the atan2 seam), lit by
				// the probes in the reflected direction, stronger at grazing angles.
				float3 r = reflect(-float3(v), float3(n));
				float2 euv = float2(atan2(r.x, r.z) * (0.5 * INV_PI) + 0.5, asin(clamp(r.y, -1.0, 1.0)) * INV_PI + 0.5);
				half3 sky = SAMPLE_TEXTURE2D_LOD(_EnvMap, sampler_EnvMap, euv, 0).rgb;
				sky = sky / (sky + 0.5h) * 1.5h;                        // soft clip
				half3 probeR = SampleSH(half3(r));
				half f = 1.0h - saturate(dot(n, v));
				half fres = 0.35h + 0.65h * f * f * f;
				col += sky * probeR * _EnvColor.rgb * (fres * _EnvStrength);

				// Fire: rainbow dispersion that shifts with the facet and the view.
				col += Hue(dot(n * 1.7h + v, half3(1.3h, 2.1h, 0.9h))) * probeR * _Fire;

				// Self glow (crystals, ore): its own colour, whatever light falls on it.
				col += albedo * _Glow;

				col = MixFog(col, i.fogFactor);
				return half4(col, 1);
			}
			ENDHLSL
		}

		// One-sided screen outline: the back faces pushed out sideways (in view space) toward _RimSide,
		// only where the object itself didn't draw. Not mirrored into the depth / shadow passes on
		// purpose (the outline should not cast or occlude).
		Pass {
			Name "WhiteEdge"
			Tags { "LightMode"="UniversalForwardOnly" }
			Cull Front ZWrite On
			Stencil { Ref 128 ReadMask 128 Comp NotEqual }

			HLSLPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#pragma multi_compile_fog
			#pragma multi_compile_instancing

			struct Attributes {
				float4 positionOS : POSITION;
				float3 normalOS : NORMAL;
				float3 smoothNormal : TEXCOORD3;   // averaged normals so hard edges don't split the outline
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};
			struct Varyings {
				float4 positionCS : SV_POSITION;
				float fogFactor : TEXCOORD0;
				UNITY_VERTEX_INPUT_INSTANCE_ID
				UNITY_VERTEX_OUTPUT_STEREO
			};

			Varyings vert(Attributes v) {
				Varyings o = (Varyings)0;
				UNITY_SETUP_INSTANCE_ID(v);
				UNITY_TRANSFER_INSTANCE_ID(v, o);
				UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
				float3 nOS = dot(v.smoothNormal, v.smoothNormal) > 0.25 ? v.smoothNormal : v.normalOS;
				float3 nWS = TransformObjectToWorldNormal(nOS);
				float2 nVS = mul((float3x3)UNITY_MATRIX_V, nWS).xy;
				float nLen = length(nVS);
				float2 dir = nVS / max(nLen, 1e-4);
				// Only on the chosen side, and fading out where the normal points at the camera.
				float side = dot(dir, normalize(_RimSide.xy));
				float push = min(nLen * 6.0, 1.0) * smoothstep(_RimReach, _RimReach + 0.45, side);

				float3 pVS = TransformWorldToView(TransformObjectToWorld(v.positionOS.xyz));
				float pixel = -2.0 * pVS.z / (_ScaledScreenParams.y * abs(UNITY_MATRIX_P[1][1]));   // one pixel here, in metres
				pVS.xy += dir * (push * max(pixel * _EdgePixels, _EdgeWidth));

				float4 cs = mul(UNITY_MATRIX_P, float4(pVS, 1.0));
				o.fogFactor = ComputeFogFactor(cs.z);
				// Depth from 3 mm nearer the camera, so the outline wins against the surface it hugs.
				float4 csNear = mul(UNITY_MATRIX_P, float4(pVS + float3(0.0, 0.0, 0.003), 1.0));
				cs.z = csNear.z / csNear.w * cs.w;
				o.positionCS = cs;
				return o;
			}

			half4 frag(Varyings i) : SV_Target {
				UNITY_SETUP_INSTANCE_ID(i);
				UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
				return half4(MixFog(_OutlineColor.rgb, i.fogFactor), 1);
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

		// Editor only (lightmap baking: the light it bounces and the glow it gives off).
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
