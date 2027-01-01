// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

Shader "Gilla/Glass" {
	Properties {
		[MainColor] _BaseColor ("Colour (alpha: how solid)", Color) = (0.55,0.78,1,0.28)
		_Smoothness ("Smoothness", Range(0, 1)) = 0.85
		_Fade ("How Much of It Is There", Range(0, 1)) = 1
		_DitherCell ("Shadow Dither Cell (m)", Range(0.002, 0.1)) = 0.012
		[Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
	}
	SubShader {
		// Redux: real see-through glass (alpha blended, premultiplied), not a screen-door dither.
		// Only its shadow is still a world-space screen-door, so the glass casts a partial shadow
		// that matches how solid it is (and fades out with _Fade).
		Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }

		HLSLINCLUDE
		// Transparent: main light shadows come from the shadow map, never the screen-space
		// shadow texture (that only holds the opaque surfaces behind the glass), and SSAO is off.
		#define _SURFACE_TYPE_TRANSPARENT 1
		#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

		CBUFFER_START(UnityPerMaterial)
			half4 _BaseColor;
			half _Smoothness;
			half _Fade;
			float _DitherCell;
			half _Cull;
		CBUFFER_END

		float GlassHash(float3 p)
		{
			p = frac(p * float3(0.1031, 0.1030, 0.0973));
			p += dot(p, p.yxz + 33.33);
			return frac((p.x + p.y) * p.z);
		}

		// World-space screen-door dither: each cell of size _DitherCell is either present or not.
		void GlassDitherClip(float3 positionWS)
		{
			float cov = saturate(_BaseColor.a) * saturate(_Fade);
			float3 cell = floor(positionWS / max(_DitherCell, 0.0005));
			clip(cov - GlassHash(cell) - 0.0001);
		}

		// Shadow caster hook (GillaCore utility passes).
		#define GILLA_CLIP
		void GillaClip(float2 uv, float3 positionOS)
		{
			GlassDitherClip(TransformObjectToWorld(positionOS));
		}
		#include "GillaCore.hlsl"
		ENDHLSL

		Pass {
			Name "UniversalForward"
			Tags { "LightMode"="UniversalForward" }
			Cull [_Cull]
			ZWrite Off
			Blend One OneMinusSrcAlpha

			HLSLPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
			#pragma multi_compile _ _ADDITIONAL_LIGHTS
			#pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
			#pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
			// (no _SCREEN_SPACE_OCCLUSION: URP never applies SSAO to transparent surfaces)
			#pragma multi_compile _ _CLUSTER_LIGHT_LOOP
			#pragma multi_compile _ LIGHTMAP_ON
			#pragma multi_compile _ DIRLIGHTMAP_COMBINED
			#pragma multi_compile _ LIGHTMAP_SHADOW_MIXING
			#pragma multi_compile _ SHADOWS_SHADOWMASK
			#pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
			#pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
			#pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
			#pragma multi_compile_fragment _ REFLECTION_PROBE_ROTATION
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
				float4 positionWSFog : TEXCOORD0;   // xyz = world position, w = fog
				half3 normalWS : TEXCOORD1;
				GILLA_GI_VARYINGS(2)
				UNITY_VERTEX_INPUT_INSTANCE_ID
				UNITY_VERTEX_OUTPUT_STEREO
			};

			Varyings vert(Attributes v)
			{
				Varyings o = (Varyings)0;
				UNITY_SETUP_INSTANCE_ID(v);
				UNITY_TRANSFER_INSTANCE_ID(v, o);
				UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
				VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
				o.positionCS = p.positionCS;
				o.positionWSFog = float4(p.positionWS, ComputeFogFactor(p.positionCS.z));
				o.normalWS = TransformObjectToWorldNormal(v.normalOS);
				GILLA_TRANSFER_GI(v.lightmapUV, o.normalWS, o)
				return o;
			}

			// Body light (tinted, scaled by how solid it is) and highlight (added on top, not by alpha).
			void GlassLight(Light l, half3 n, float3 v, half3 bodyCol, float specPow, half smooth, inout half3 col, inout half3 shine)
			{
				half3 atten = l.color * (l.distanceAttenuation * l.shadowAttenuation);
				half ndl = saturate(dot(n, l.direction));
				float3 h = SafeNormalize(float3(l.direction) + v);
				half spec = half(pow(saturate(dot(float3(n), h)), specPow)) * smooth;
				col += atten * bodyCol * ndl;
				shine += atten * (spec * ndl * 4.0h);
			}

			half4 frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
			{
				UNITY_SETUP_INSTANCE_ID(i);
				UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
				float3 positionWS = i.positionWSFog.xyz;
				half3 n = normalize(i.normalWS) * (front ? 1.0h : -1.0h);
				float3 v = GetWorldSpaceNormalizeViewDir(positionWS);
				half smooth = saturate(_Smoothness);
				float specPow = exp2(10.0 * smooth + 1.0);
				half3 albedo = _BaseColor.rgb;
				half solid = saturate(_BaseColor.a);
				half fade = saturate(_Fade);

				GillaGI gi = GillaSurfaceGI(GILLA_GI_UV(i), positionWS, n, i.positionCS);

				// The body of the glass: a faint tint of what's behind it (alpha below), lit softly.
				half3 col = gi.bakedGI * albedo * saturate(solid + 0.25h);
				half3 shine = 0;
				half3 bodyCol = albedo * solid;
				GlassLight(gi.mainLight, n, v, bodyCol, specPow, smooth, col, shine);
				GILLA_ADDITIONAL_LIGHTS_BEGIN(positionWS, i.positionCS, gi.shadowMask)
					GlassLight(light, n, v, bodyCol, specPow, smooth, col, shine);
				GILLA_ADDITIONAL_LIGHTS_END

				// Fresnel reflection of the environment (reflection probes, blended / box projected)
				half fresT = 1.0h - saturate(dot(n, v));
				half fresT2 = fresT * fresT;
				half fres = fresT2 * fresT2 * fresT;
				half3 r = reflect(-v, n);
				half3 env = GlossyEnvironmentReflection(r, positionWS, 1.0h - smooth, 1.0h, GetNormalizedScreenSpaceUV(i.positionCS));
				shine += env * (lerp(0.14h, 1.0h, fres) * smooth);

				// Premultiplied: the tinted body lets the scene through by (1 - alpha); reflections and
				// highlights are added on top, and the glass gets more solid at glancing angles.
				half alpha = saturate(lerp(max(solid * 1.25h, 0.3h), 1.0h, fres * 0.9h)) * fade;
				col = col * alpha + shine * fade;
				// Premultiplied fog: the glass's own light fades into fog colour weighted by its coverage
				// (fogging to black made distant glass a dark silhouette against the fog).
				col = MixFogColor(col, unity_FogColor.rgb * alpha, i.positionWSFog.w);
				return half4(col, alpha);
			}
			ENDHLSL
		}

		Pass {
			Name "ShadowCaster"
			Tags { "LightMode"="ShadowCaster" }
			Cull [_Cull]
			ZWrite On ZTest LEqual
			ColorMask 0

			HLSLPROGRAM
			#pragma vertex GillaShadowVert
			#pragma fragment GillaShadowFrag
			#pragma multi_compile_instancing
			#pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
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
				// The lightmapper takes the transmission from [MainColor] alpha (RenderType Transparent).
				return GillaMetaOutput(i, _BaseColor.rgb, 0);
			}
			ENDHLSL
		}
	}
	FallBack Off
}
