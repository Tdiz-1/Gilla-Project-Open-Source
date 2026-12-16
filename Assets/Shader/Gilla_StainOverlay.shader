// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

Shader "Gilla/StainOverlay" {
	// What's landed on things whose own shader knows nothing of GillaStains (worn cosmetics):
	// GillaBloodied loads this from Resources ("GillaStainOverlay") and draws it over the mesh as
	// an extra material, with the item's own stain sheet in _StainMap (per renderer, through a
	// MaterialPropertyBlock), read with the mesh's UV0.
	// The sheet is a mask, one channel per stuff (GillaStains.Paint / Fade):
	//   R = blood (stays), G = egg yolk, B = egg white (both fade away over time).
	// Alpha blended over the surface (premultiplied), lit like the Gilla surfaces, a little wet.
	Properties {
		_Smoothness ("Smoothness", Range(0, 1)) = 0.2
		[HideInInspector] _StainMap ("What's Landed On It (GillaStains)", 2D) = "black" {}
	}
	SubShader {
		Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }

		HLSLINCLUDE
		// Transparent: main light shadows come from the shadow map, not the screen-space copy.
		#define _SURFACE_TYPE_TRANSPARENT 1
		#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
		CBUFFER_START(UnityPerMaterial)
			float4 _StainMap_ST;
			half _Smoothness;
		CBUFFER_END
		TEXTURE2D(_StainMap); SAMPLER(sampler_StainMap);
		#include "GillaCore.hlsl"
		ENDHLSL

		Pass {
			Name "StainOverlay"
			Tags { "LightMode"="UniversalForward" }
			Blend One OneMinusSrcAlpha
			ZWrite Off
			ZTest LEqual
			Offset -1, -1
			Cull Back

			HLSLPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
			#pragma multi_compile _ _ADDITIONAL_LIGHTS
			#pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
			#pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
			#pragma multi_compile _ _CLUSTER_LIGHT_LOOP
			#pragma multi_compile_fog
			#pragma multi_compile_instancing

			struct Attributes {
				float4 positionOS : POSITION;
				float3 normalOS : NORMAL;
				float2 uv : TEXCOORD0;
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};
			struct Varyings {
				float4 positionCS : SV_POSITION;
				float2 uv : TEXCOORD0;
				float4 positionWSFog : TEXCOORD1;  // xyz = world position, w = fog
				half3 normalWS : TEXCOORD2;
				half3 vertexSH : TEXCOORD3;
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
				o.uv = TRANSFORM_TEX(i.uv, _StainMap);
				// Worn items move: light probes only (no lightmap variants).
				o.vertexSH = SampleSH(o.normalWS);
				return o;
			}

			// Diffuse on the (premultiplied) stain colour, highlight scaled by how wet/covered it is.
			half3 StainLight(Light l, half3 n, half3 v, half3 premul, half wet, half gloss)
			{
				half3 radiance = l.color * (l.distanceAttenuation * l.shadowAttenuation);
				half ndl = saturate(dot(n, l.direction));
				half3 h = SafeNormalize(float3(l.direction) + float3(v));
				half spec = pow(saturate(dot(n, h)), exp2(gloss * 10.0h + 1.0h)) * gloss;
				return radiance * ndl * (premul + spec * wet);
			}

			half4 frag(Varyings i) : SV_Target {
				UNITY_SETUP_INSTANCE_ID(i);
				UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
				// GillaStains mask -> premultiplied stain (GillaCore: R blood, G yolk, B egg white).
				GillaStain stain = GillaStainDecode(SAMPLE_TEXTURE2D(_StainMap, sampler_StainMap, i.uv).rgb, _Smoothness);
				clip(stain.alpha - 0.001h);
				half3 premul = stain.premul;
				half alpha = stain.alpha;
				half gloss = stain.smoothness;
				half wet = alpha;

				float3 positionWS = i.positionWSFog.xyz;
				half3 n = normalize(i.normalWS);
				half3 v = GetWorldSpaceNormalizeViewDir(positionWS);
				GillaGI gi = GillaSurfaceGI(i.vertexSH, positionWS, n, i.positionCS);

				half3 col = premul * gi.bakedGI;
				col += StainLight(gi.mainLight, n, v, premul, wet, gloss);
				GILLA_ADDITIONAL_LIGHTS_BEGIN(positionWS, i.positionCS, gi.shadowMask)
					col += StainLight(light, n, v, premul, wet, gloss);
				GILLA_ADDITIONAL_LIGHTS_END

				// Fog on a premultiplied colour: blend towards the fog colour scaled by coverage.
				col = MixFogColor(col, unity_FogColor.rgb * alpha, i.positionWSFog.w);
				return half4(col, alpha);
			}
			ENDHLSL
		}
	}
	FallBack Off
}
