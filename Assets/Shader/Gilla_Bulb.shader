// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Christmas update: a fairy-light bulb. Self-lit in its colour, whiter in the middle where it faces you
// (_Core), deeper at its edges (_Edge). GillaTwinkle animates _BaseColor. Its Meta pass lets it glow in a bake.
Shader "Gilla/Bulb" {
	Properties {
		_BaseColor ("Colour", Vector) = (1,0.55,0.12,1)
		_Core ("How White Its Middle", Range(0, 1)) = 0.3
		_Edge ("How Deep Its Edges", Range(0, 1)) = 0.7
	}
	SubShader {
		Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
		HLSLINCLUDE
		#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
		CBUFFER_START(UnityPerMaterial)
			half4 _BaseColor;
			half _Core;
			half _Edge;
		CBUFFER_END
		#include "GillaCore.hlsl"
		ENDHLSL
		Pass {
			Name "Unlit"
			Tags { "LightMode"="UniversalForward" }
			Cull Back ZWrite On Blend Off
			HLSLPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#pragma multi_compile_instancing
			#pragma multi_compile_fog
			struct Attributes {
				float4 positionOS : POSITION;
				float3 normalOS : NORMAL;
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};
			struct Varyings {
				float4 positionCS : SV_POSITION;
				half3 normalWS : TEXCOORD0;
				float3 viewDirWS : TEXCOORD1;
				float fog : TEXCOORD2;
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
				OUT.viewDirWS = GetWorldSpaceViewDir(p.positionWS);
				OUT.fog = ComputeFogFactor(p.positionCS.z);
				return OUT;
			}
			half4 frag(Varyings IN) : SV_Target {
				UNITY_SETUP_INSTANCE_ID(IN);
				UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);
				half ndv = saturate(dot(normalize(IN.normalWS), half3(normalize(IN.viewDirWS))));
				half3 col = _BaseColor.rgb * lerp(1.0h, ndv * ndv, _Edge);
				half core = _Core * pow(ndv, 4.0h);
				col = lerp(col, max(_BaseColor.rgb, half3(1, 1, 1)) * max(max(_BaseColor.r, _BaseColor.g), _BaseColor.b), core);
				col = MixFog(col, IN.fog);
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
			Name "Meta"
			Tags { "LightMode"="Meta" }
			Cull Off
			HLSLPROGRAM
			#pragma vertex GillaMetaVert
			#pragma fragment frag
			#pragma shader_feature EDITOR_VISUALIZATION
			#include "GillaMeta.hlsl"
			half4 frag(GillaMetaVaryings i) : SV_Target {
				// averaged over every view: the edges' N.V^2 averages to 1/2
				half3 emission = _BaseColor.rgb * lerp(1.0h, 0.5h, _Edge);
				return GillaMetaOutput(i, _BaseColor.rgb, emission);
			}
			ENDHLSL
		}
	}
	FallBack Off
}
