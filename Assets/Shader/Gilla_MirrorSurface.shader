// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

Shader "Gilla/MirrorSurface" {
	Properties {
		_Tint ("Tint", Vector) = (0.94,0.96,1,1)
		[HideInInspector] [NoScaleOffset] _MirrorTexL ("Left Eye's Reflection", 2D) = "black" {}
		[HideInInspector] [NoScaleOffset] _MirrorTexR ("Right Eye's Reflection", 2D) = "black" {}
	}
	SubShader {
		Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }

		HLSLINCLUDE
		#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
		CBUFFER_START(UnityPerMaterial)
			half4 _Tint;
		CBUFFER_END
		TEXTURE2D(_MirrorTexL); SAMPLER(sampler_MirrorTexL);
		TEXTURE2D(_MirrorTexR); SAMPLER(sampler_MirrorTexR);
		#include "GillaCore.hlsl"
		ENDHLSL

		// Shows the reflection MirrorSurface.cs renders for each eye. It is not lit itself: the
		// lighting is already in the reflected picture.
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

			// Set per renderer by MirrorSurface.cs: world -> that eye's mirror camera clip space
			// (the exact matrices each picture was rendered with, so the reflection stays put in the
			// world on frames the mirror isn't re-rendered).
			float4x4 _MirrorLookupL;
			float4x4 _MirrorLookupR;

			struct Attributes {
				float4 positionOS : POSITION;
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};

			struct Varyings {
				float4 positionCS : SV_POSITION;
				float4 mirrorFog : TEXCOORD0;   // xyz = mirror camera clip x, y, w; w = fog
				UNITY_VERTEX_INPUT_INSTANCE_ID
				UNITY_VERTEX_OUTPUT_STEREO
			};

			// The lookup is linear in world position, so it is done per vertex and only the
			// perspective divide is left for the pixel.
			float3 MirrorClip(float3 positionWS)
			{
				float4 p = float4(positionWS, 1.0);
			#if defined(UNITY_STEREO_INSTANCING_ENABLED) || defined(UNITY_STEREO_MULTIVIEW_ENABLED)
				float4 c = unity_StereoEyeIndex == 0 ? mul(_MirrorLookupL, p) : mul(_MirrorLookupR, p);
			#else
				float4 c = mul(_MirrorLookupL, p);
			#endif
				return c.xyw;
			}

			// The pictures are camera render textures, which Unity stores bottom-up on every API
			// (it flips the projection when rendering into a texture on D3D / Vulkan), and the
			// lookup uses GL-style projections, so clip y maps straight to v: no
			// UNITY_UV_STARTS_AT_TOP flip. The X mirroring is already in the lookup matrix.
			half3 SampleMirror(float3 clip)
			{
				float2 uv = clip.xy / max(abs(clip.z), 1e-5) * 0.5 + 0.5;
			#if defined(UNITY_STEREO_INSTANCING_ENABLED) || defined(UNITY_STEREO_MULTIVIEW_ENABLED)
				// Only this eye's picture is read; the gradients are taken outside the branch so
				// the mip choice stays right.
				float2 dx = ddx(uv);
				float2 dy = ddy(uv);
				half3 c;
				UNITY_BRANCH
				if (unity_StereoEyeIndex == 0)
					c = SAMPLE_TEXTURE2D_GRAD(_MirrorTexL, sampler_MirrorTexL, uv, dx, dy).rgb;
				else
					c = SAMPLE_TEXTURE2D_GRAD(_MirrorTexR, sampler_MirrorTexR, uv, dx, dy).rgb;
				return c;
			#else
				return SAMPLE_TEXTURE2D(_MirrorTexL, sampler_MirrorTexL, uv).rgb;
			#endif
			}

			Varyings vert (Attributes IN) {
				Varyings OUT = (Varyings)0;
				UNITY_SETUP_INSTANCE_ID(IN);
				UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
				UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
				VertexPositionInputs vpi = GetVertexPositionInputs(IN.positionOS.xyz);
				OUT.positionCS = vpi.positionCS;
				OUT.mirrorFog.xyz = MirrorClip(vpi.positionWS);
				OUT.mirrorFog.w = ComputeFogFactor(vpi.positionCS.z);
				return OUT;
			}

			half4 frag (Varyings IN) : SV_Target {
				UNITY_SETUP_INSTANCE_ID(IN);
				UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);
				half3 col = SampleMirror(IN.mirrorFog.xyz) * _Tint.rgb;
				col = MixFog(col, IN.mirrorFog.w);
				return half4(col, 1.0h);
			}
			ENDHLSL
		}

		// A mirror is a solid pane, so it can cast shadows (the scene's glass has Cast Shadows off,
		// so nothing changes there).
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

		// Lightmapper: a mirror sends back almost all the light that hits it (just in one direction,
		// which a diffuse bake can't do), so it bounces its tint.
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
				return GillaMetaOutput(i, _Tint.rgb, 0);
			}
			ENDHLSL
		}
	}
	FallBack Off
}
