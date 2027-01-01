// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

Shader "Gilla/OreChip" {
	// Chips knocked off ore (GillaOreFX builds the particle systems at runtime with
	// GillaOreVeins.chipMaterial). Everything comes from the vertex colour, which for mesh
	// particles is the particle colour times the chip mesh's colour (white mineral faces,
	// black rock faces):
	//   rgb = the chip's colour (the ore's mineral / rock colour)
	//   a   = how fresh it is: 1 as it breaks off (glows _Glow brighter), down to 0 as it cools.
	//         Drive it with Color over Lifetime alpha; the chip itself stays opaque.
	// Self-lit with a little facet shading so the chips read in the dark mine. Works on mesh and
	// billboard particles (and plain meshes with vertex colours).
	Properties {
		_Bright ("Brightness", Range(0, 2)) = 0.8
		_Glow ("Glow At First", Range(0, 4)) = 1.2
	}
	SubShader {
		Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" "PreviewType"="Plane" }

		HLSLINCLUDE
		#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
		CBUFFER_START(UnityPerMaterial)
			half _Bright;
			half _Glow;
		CBUFFER_END
		#include "GillaCore.hlsl"
		ENDHLSL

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
				half4 color : COLOR;
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};

			struct Varyings {
				float4 positionCS : SV_POSITION;
				half4 color : COLOR;            // rgb = colour already scaled by brightness + glow, a = fog
				half3 normalWS : TEXCOORD0;
				float3 viewDirWS : TEXCOORD1;   // un-normalised, so it interpolates exactly (per eye)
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
				// Glow fades out with the freshness (squared: a quick flash, then a slow cool).
				half fresh = saturate(IN.color.a);
				OUT.color.rgb = IN.color.rgb * (_Bright + _Glow * fresh * fresh);
				OUT.color.a = ComputeFogFactor(p.positionCS.z);
				return OUT;
			}

			half4 frag(Varyings IN) : SV_Target {
				UNITY_SETUP_INSTANCE_ID(IN);
				UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);
				// Facets: brighter where a face turns to you or up (a lamp-on-the-head look), so the
				// tumbling chips flicker as they turn. A zero normal (billboards without the normal
				// stream) shades flat at the middle value.
				half3 n = half3(SafeNormalize(float3(IN.normalWS)));
				half3 v = half3(normalize(IN.viewDirWS));
				half facet = 0.45h + 0.4h * saturate(dot(n, v)) + 0.15h * saturate(n.y);
				half3 col = IN.color.rgb * facet;
				col = MixFog(col, IN.color.a);
				return half4(col, 1.0h);
			}
			ENDHLSL
		}

		// Utility passes, so the chips stay correct with a depth prepass / depth priming and can
		// cast shadows if the particle renderer asks for them.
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
	}
	FallBack Off
}
