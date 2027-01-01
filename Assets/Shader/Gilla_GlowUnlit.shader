// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

Shader "Gilla/GlowUnlit" {
	Properties {
		[MainTexture] _BaseMap ("Texture", 2D) = "white" {}
		[MainColor] _BaseColor ("Colour", Color) = (1,1,1,1)
		_Glow ("Brightness", Range(0, 6)) = 1.5
		_RimColor ("Rim Colour", Vector) = (1,1,1,1)
		_RimPower ("Rim Tightness", Range(0.5, 12)) = 3
		_RimStrength ("Rim Brightness", Range(0, 6)) = 0
		_DarkMiddle ("Darken Middle (black hole)", Range(0, 1)) = 0
		_Pulse ("Pulse", Range(0, 1)) = 0
	}
	SubShader {
		Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }

		HLSLINCLUDE
		#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
		CBUFFER_START(UnityPerMaterial)
			float4 _BaseMap_ST;
			half4 _BaseColor;
			half _Glow;
			half4 _RimColor;
			half _RimPower;
			half _RimStrength;
			half _DarkMiddle;
			half _Pulse;
		CBUFFER_END
		TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
		#include "GillaCore.hlsl"
		ENDHLSL

		// Self-lit: it shows the same colour whatever light falls on it, so it doesn't sample
		// lightmaps or probes. Its Meta pass is what makes it light a baked scene.
		Pass {
			Name "Unlit"
			Tags { "LightMode"="UniversalForward" }
			Cull Back
			ZWrite On
			Blend Off

			HLSLPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#pragma multi_compile_instancing
			#pragma multi_compile_fog

			struct Attributes {
				float4 positionOS : POSITION;
				float3 normalOS : NORMAL;
				float2 uv : TEXCOORD0;
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};

			struct Varyings {
				float4 positionCS : SV_POSITION;
				float4 uvFogPulse : TEXCOORD0;  // xy = uv, z = fog, w = pulse (same for the whole draw)
				half3 normalWS : TEXCOORD1;
				float3 viewDirWS : TEXCOORD2;   // un-normalised, so it interpolates exactly
				UNITY_VERTEX_INPUT_INSTANCE_ID
				UNITY_VERTEX_OUTPUT_STEREO
			};

			Varyings vert(Attributes IN) {
				Varyings OUT = (Varyings)0;
				UNITY_SETUP_INSTANCE_ID(IN);
				UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
				UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
				VertexPositionInputs p = GetVertexPositionInputs(IN.positionOS.xyz);
				OUT.positionCS = p.positionCS;
				OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
				OUT.viewDirWS = GetWorldSpaceViewDir(p.positionWS);   // per eye in stereo
				OUT.uvFogPulse.xy = TRANSFORM_TEX(IN.uv, _BaseMap);
				OUT.uvFogPulse.z = ComputeFogFactor(p.positionCS.z);
				OUT.uvFogPulse.w = 1.0 + _Pulse * 0.5 * sin(_Time.y * 4.0);
				return OUT;
			}

			half4 frag(Varyings IN) : SV_Target {
				UNITY_SETUP_INSTANCE_ID(IN);
				UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);
				half3 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uvFogPulse.xy).rgb;
				half3 n = normalize(IN.normalWS);
				half3 v = half3(normalize(IN.viewDirWS));
				half ndv = saturate(dot(n, v));
				half pulse = half(IN.uvFogPulse.w);

				// black hole: darken where it faces the camera (lerp(1, 1 - ndv, _DarkMiddle))
				half3 col = tex * _BaseColor.rgb * (_Glow * pulse * (1.0h - ndv * _DarkMiddle));
				col += _RimColor.rgb * (pow(1.0h - ndv, _RimPower) * _RimStrength * pulse);

				col = MixFog(col, IN.uvFogPulse.z);
				return half4(col, 1.0h);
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

		// What the lightmapper sees. The bake has no viewer, so the view-dependent parts are
		// averaged over every direction the surface can be seen from (cosine weighted): the
		// pulse averages to 1, the dark middle (1 - N.V) to 1/3 and the rim (1 - N.V)^p to
		// 2 / ((p + 1)(p + 2)).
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
			half4 frag(GillaMetaVaryings i) : SV_Target {
				half3 baseCol = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _BaseColor.rgb;
				half3 emission = baseCol * (_Glow * (1.0h - _DarkMiddle * (2.0h / 3.0h)))
				               + _RimColor.rgb * (_RimStrength * 2.0h / ((_RimPower + 1.0h) * (_RimPower + 2.0h)));
				return GillaMetaOutput(i, baseCol, emission);
			}
			ENDHLSL
		}
	}
	FallBack Off
}
