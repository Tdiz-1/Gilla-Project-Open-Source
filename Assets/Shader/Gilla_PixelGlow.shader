// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

Shader "Gilla/PixelGlow" {
	// A fizzing glow hugging a surface (the glow pedestals): screen-pixel sparkles, densest at the
	// foot of the volume and thinning out upwards, re-rolled _Fizz times a second. Additive.
	// Each eye rolls its own sparkles on purpose (uncorrelated static reads as shimmer, not as a
	// screen-door floating at infinity).
	Properties {
		[HDR] _Color ("Colour", Vector) = (2.2,2.4,2.1,1)
		_Density ("Density at the Surface (per metre)", Range(0, 60)) = 20
		_Falloff ("Thins Out Over (metres up)", Range(0.01, 0.5)) = 0.09
		_DotSize ("Dot Size (screen pixels)", Range(1, 4)) = 2
		_Fizz ("Fizz (times each dot changes a second)", Range(0, 30)) = 12
		_FadeStart ("Starts Fizzling Out At (metres)", Range(0, 30)) = 3
		_FadeEnd ("Gone By (metres)", Range(0.1, 40)) = 6
	}
	SubShader {
		Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }

		HLSLINCLUDE
		#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
		CBUFFER_START(UnityPerMaterial)
			half4 _Color;
			float _Density;
			float _Falloff;
			float _DotSize;
			float _Fizz;
			float _FadeStart;
			float _FadeEnd;
		CBUFFER_END

		// Height above the surface the glow sits on, in "halvings" of the density (for exp2).
		// The surface is the foot of the volume (its renderer bounds), not the object's pivot:
		// the pedestal volumes float 0.55 m above their pivot, where the old pivot-relative
		// density had already fallen to ~0, so they never showed.
		float GlowHalvings(float3 positionWS)
		{
			float h = max(positionWS.y - unity_RendererBounds_Min.y, 0.0);
			return h * (1.0 / (max(_Falloff, 0.001) * 0.69314718));
		}

		// Share of pixels lit, before the distance fade.
		half GlowCoverage(float halvings)
		{
			return (half)saturate(_Density * 0.02 * exp2(-halvings));
		}

		float Hash13(float3 p)
		{
			p = frac(p * 0.1031);
			p += dot(p, p.zyx + 31.32);
			return frac((p.x + p.y) * p.z);
		}
		ENDHLSL

		Pass {
			Name "PixelGlow"
			Tags { "LightMode"="UniversalForward" }
			Blend One One
			ZWrite Off
			Cull Off

			HLSLPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#pragma multi_compile_instancing
			#pragma multi_compile_fog

			struct Attributes {
				float4 positionOS : POSITION;
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};

			struct Varyings {
				float4 positionCS : SV_POSITION;
				float3 glow : TEXCOORD0;   // x = height in halvings, y = distance fade, z = fog factor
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
				o.glow.x = GlowHalvings(p.positionWS);
				// The volumes are small next to the fade range, so the fade is per vertex.
				float dist = distance(GetCameraPositionWS(), p.positionWS);
				o.glow.y = 1.0 - saturate((dist - _FadeStart) / max(_FadeEnd - _FadeStart, 0.001));
				o.glow.z = ComputeFogFactor(p.positionCS.z);
				return o;
			}

			half4 frag(Varyings i) : SV_Target
			{
				UNITY_SETUP_INSTANCE_ID(i);
				UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

				float2 cell = floor(i.positionCS.xy / max(_DotSize, 1.0));
				float tStep = floor(_Time.y * _Fizz);
				float eye = 0.0;
			#if defined(UNITY_STEREO_INSTANCING_ENABLED) || defined(UNITY_STEREO_MULTIVIEW_ENABLED)
				eye = unity_StereoEyeIndex;
			#endif
				float rnd = Hash13(float3(cell, tStep + eye * 97.0));

				half prob = GlowCoverage(i.glow.x) * (half)i.glow.y;
				half dotOn = rnd <= prob ? 1.0h : 0.0h;
				half3 col = _Color.rgb * (_Color.a * dotOn);
				col = MixFogColor(col, half3(0, 0, 0), (half)i.glow.z);
				return half4(col, 1.0h);
			}
			ENDHLSL
		}

		// Lightmap baking: the glow lights the pedestal it sits on with its average brightness
		// (colour x share of lit pixels). Albedo 0: it is light, not a surface that bounces any.
		// Note: the lightmapper only uses Meta emission when the material's Global Illumination
		// flag is Baked (material.globalIlluminationFlags = BakedEmissive).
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
				float3 positionWS = TransformObjectToWorld(i.positionOS);
				half3 emission = _Color.rgb * (_Color.a * GlowCoverage(GlowHalvings(positionWS)));
				return GillaMetaOutput(i, half3(0, 0, 0), emission);
			}
			ENDHLSL
		}
	}
	FallBack Off
}
