// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

Shader "Gilla/DotDrop" {
	Properties {
		_DotSize ("Dot Size (4 mm grid cells: 1 = sparse, 4 = nearly solid)", Range(1, 4)) = 2
	}
	SubShader {
		Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
		LOD 100

		HLSLINCLUDE
		#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
		CBUFFER_START(UnityPerMaterial)
			float _DotSize;
		CBUFFER_END

		// Dot grid fixed in the world (250 cells a metre, slanted by z so floors and walls both get
		// it; a screen-space grid would swim with the head in VR). Each cell of the pattern is
		// _DotSize + 1 grid cells wide and the dot fills _DotSize of them; the rest is cut away.
		float2 DotGrid(float3 positionWS)
		{
			return (positionWS.xy + positionWS.z * 0.7071) * 250.0;
		}

		void DotClip(float2 grid)
		{
			float dotSize = max(1.0, floor(_DotSize + 0.5));
			float cell = dotSize + 1.0;
			float2 pix = floor(grid);
			// Positive modulo (fmod mirrors below zero, which filled in the pattern at negative
			// coordinates). pix is whole, so the +0.5 keeps the division clear of rounding.
			float2 local = pix - cell * floor((pix + 0.5) / cell);
			clip(dotSize - 0.5 - max(local.x, local.y));
		}

		// Shadow / depth passes cut the same holes (GillaCore calls this).
		#define GILLA_CLIP
		void GillaClip(float2 uv, float3 positionOS)
		{
			DotClip(DotGrid(TransformObjectToWorld(positionOS)));
		}
		#include "GillaCore.hlsl"
		ENDHLSL

		// Unlit vertex colour.
		Pass {
			Name "Unlit"
			Tags { "LightMode"="UniversalForward" }
			Cull Back
			ZWrite On
			ZTest LEqual
			Blend Off

			HLSLPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#pragma multi_compile_instancing
			#pragma multi_compile_fog

			struct Attributes {
				float4 positionOS : POSITION;
				half4 color : COLOR;
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};

			struct Varyings {
				float4 positionCS : SV_POSITION;
				float3 gridFog : TEXCOORD0;   // xy = dot grid position (linear in world position), z = fog
				half3 color : TEXCOORD1;
				UNITY_VERTEX_INPUT_INSTANCE_ID
				UNITY_VERTEX_OUTPUT_STEREO
			};

			Varyings vert (Attributes v) {
				Varyings o = (Varyings)0;
				UNITY_SETUP_INSTANCE_ID(v);
				UNITY_TRANSFER_INSTANCE_ID(v, o);
				UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
				VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
				o.positionCS = p.positionCS;
				o.gridFog.xy = DotGrid(p.positionWS);
				o.gridFog.z = ComputeFogFactor(p.positionCS.z);
				o.color = v.color.rgb;
				return o;
			}

			half4 frag (Varyings i) : SV_Target {
				UNITY_SETUP_INSTANCE_ID(i);
				UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
				DotClip(i.gridFog.xy);
				half3 col = MixFog(i.color, i.gridFog.z);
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

		// Lightmapper: the colour comes from the vertices, so this pass carries them (GillaMetaVert
		// doesn't). The 4 mm dots are far finer than a lightmap texel, so instead of cutting them
		// the colour is scaled by the share of the surface they cover.
		Pass {
			Name "Meta"
			Tags { "LightMode"="Meta" }
			Cull Off
			HLSLPROGRAM
			#pragma vertex metaVert
			#pragma fragment metaFrag
			#pragma shader_feature EDITOR_VISUALIZATION
			#include "GillaMeta.hlsl"

			struct MetaAttributes {
				float4 positionOS : POSITION;
				float2 uv0 : TEXCOORD0;
				float2 uv1 : TEXCOORD1;
				float2 uv2 : TEXCOORD2;
				half4 color : COLOR;
			};
			struct MetaVaryings {
				float4 positionCS : SV_POSITION;
				half3 color : TEXCOORD0;
			#if defined(EDITOR_VISUALIZATION)
				float2 VizUV : TEXCOORD1;
				float4 LightCoord : TEXCOORD2;
			#endif
			};

			MetaVaryings metaVert(MetaAttributes i) {
				MetaVaryings o = (MetaVaryings)0;
				o.positionCS = UnityMetaVertexPosition(i.positionOS.xyz, i.uv1, i.uv2);
				o.color = i.color.rgb;
			#if defined(EDITOR_VISUALIZATION)
				UnityEditorVizData(i.positionOS.xyz, i.uv0, i.uv1, i.uv2, o.VizUV, o.LightCoord);
			#endif
				return o;
			}

			half4 metaFrag(MetaVaryings i) : SV_Target {
				float dotSize = max(1.0, floor(_DotSize + 0.5));
				half coverage = half(Sq(dotSize / (dotSize + 1.0)));
				half3 c = i.color * coverage;
				GillaMetaVaryings m = (GillaMetaVaryings)0;
			#if defined(EDITOR_VISUALIZATION)
				m.VizUV = i.VizUV;
				m.LightCoord = i.LightCoord;
			#endif
				return GillaMetaOutput(m, c, c);   // unlit, so it glows its colour
			}
			ENDHLSL
		}
	}
	FallBack Off
}
