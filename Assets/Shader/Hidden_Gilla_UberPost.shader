// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

Shader "Hidden/Gilla/UberPost" {
	// The Mobile (Quest) renderer's uber post shader (Gilla_PostProcessData.uberPostPS): URP's
	// post-processing pass blits the camera colour through it with Blitter (_BlitTexture /
	// _BlitScaleBias), pass 0, or draws the XR visibility mesh with pass 1 when the headset
	// provides one. It replaces URP's uber effects with a cheap fixed look: mild vignette and a
	// gentle contrast curve. Of the keywords URP sets on the uber material it honours the ones
	// that affect correctness: linear -> sRGB output and alpha output.
	Properties {
	}

	HLSLINCLUDE
	#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
	#include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

	half4 FragUberPost(Varyings input) : SV_Target
	{
		UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
		float2 uv = input.texcoord;
		half4 col = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv);

		// Mild vignette, centred on each eye's view: undo the blit scale/bias (RTHandle scaling,
		// y-flip) so the centre stays put with dynamic resolution.
		float2 d = (uv - _BlitScaleBias.zw) / _BlitScaleBias.xy - 0.5;
		half vig = saturate(1.0h - half(dot(d, d)) * 0.6h);

		// Vignette, then the gentle contrast curve ((c - 0.5) * 1.05 + 0.5), in one MAD
		col.rgb = saturate(col.rgb * (vig * 1.05h) - 0.025h);

		// Set by URP when this pass writes straight into a non-sRGB back buffer.
		#if _LINEAR_TO_SRGB_CONVERSION
			#if _USE_FAST_SRGB_LINEAR_CONVERSION
			col.rgb = FastLinearToSRGB(col.rgb);
			#else
			col.rgb = LinearToSRGB(col.rgb);
			#endif
		#endif

		#if _ENABLE_ALPHA_OUTPUT
		return half4(col.rgb, saturate(col.a));
		#else
		return half4(col.rgb, 1.0h);
		#endif
	}
	ENDHLSL

	SubShader {
		Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }

		Pass {
			Name "UberPost"
			ZWrite Off ZTest Always Cull Off Blend Off

			HLSLPROGRAM
			#pragma vertex Vert
			#pragma fragment FragUberPost
			#pragma multi_compile_local_fragment _ _LINEAR_TO_SRGB_CONVERSION
			#pragma multi_compile_local_fragment _ _USE_FAST_SRGB_LINEAR_CONVERSION
			#pragma multi_compile_local_fragment _ _ENABLE_ALPHA_OUTPUT
			ENDHLSL
		}

		// URP draws this pass (index 1) instead of the full-screen triangle when the XR device
		// provides a visibility mesh, so pixels hidden by the lens are never shaded.
		Pass {
			Name "UberPostXR"
			ZWrite Off ZTest LEqual Blend Off Cull Off

			HLSLPROGRAM
			#include "Packages/com.unity.render-pipelines.universal/Shaders/XR/XRVisibilityMeshHelper.hlsl"
			#pragma vertex VertVisibilityMeshXR
			#pragma fragment FragUberPost
			#pragma multi_compile_local_fragment _ _LINEAR_TO_SRGB_CONVERSION
			#pragma multi_compile_local_fragment _ _USE_FAST_SRGB_LINEAR_CONVERSION
			#pragma multi_compile_local_fragment _ _ENABLE_ALPHA_OUTPUT
			ENDHLSL
		}
	}
	Fallback Off
}
