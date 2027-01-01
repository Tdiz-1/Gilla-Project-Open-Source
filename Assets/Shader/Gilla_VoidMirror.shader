// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

Shader "Gilla/VoidMirror" {
	Properties {
		[HDR] _Spark ("Speck Colour", Vector) = (0.3,1.8,0.4,1)
		_Cell ("Speck Spacing (m)", Range(0.01, 0.2)) = 0.036
		_Depth ("Specks Behind the Glass (m)", Range(0, 2)) = 0.15
		_Band ("Wave Spacing (m)", Range(0.1, 3)) = 0.9
		_Roll ("Waves Roll Up (m a second)", Range(0, 1)) = 0.05
		_Pulse ("Pulses a Second", Range(0, 3)) = 0.4
		_PulseLength ("Pulse Length (m)", Range(0.2, 5)) = 1.6
		[HDR] _Star ("Star Colour", Vector) = (1.1,1.2,1.1,1)
		_Tint ("Reflection Tint", Vector) = (1,1,1,1)
		[HideInInspector] [NoScaleOffset] _MirrorTexL ("Left Eye's Reflection", 2D) = "black" {}
		[HideInInspector] [NoScaleOffset] _MirrorTexR ("Right Eye's Reflection", 2D) = "black" {}
	}
	SubShader {
		Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }

		HLSLINCLUDE
		#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
		CBUFFER_START(UnityPerMaterial)
			half4 _Spark;
			float _Cell;
			float _Depth;
			float _Band;
			float _Roll;
			float _Pulse;
			float _PulseLength;
			half4 _Star;
			half4 _Tint;
		CBUFFER_END
		TEXTURE2D(_MirrorTexL); SAMPLER(sampler_MirrorTexL);
		TEXTURE2D(_MirrorTexR); SAMPLER(sampler_MirrorTexR);
		#include "GillaCore.hlsl"
		ENDHLSL

		// The players-only reflection MirrorSurface.cs renders for each eye (cleared to black), over
		// sparkling specks that sit behind the glass. Not lit itself.
		Pass {
			Name "Unlit"
			Tags { "LightMode"="UniversalForward" }
			ZWrite On
			Cull Back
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
				float3 normalOS : NORMAL;
				float4 tangentOS : TANGENT;
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};
			struct Varyings {
				float4 positionCS : SV_POSITION;
				float4 mirror : TEXCOORD0;   // xyz = mirror camera clip x, y, w; w = twinkle phase
				float4 glass : TEXCOORD1;    // xy = position on the glass (m), z = wave phase (cycles), w = pulse phase
				float4 viewTSFog : TEXCOORD2; // xyz = un-normalised view vector in the glass's tangent frame, w = fog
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

			Varyings vert(Attributes v) {
				Varyings o = (Varyings)0;
				UNITY_SETUP_INSTANCE_ID(v);
				UNITY_TRANSFER_INSTANCE_ID(v, o);
				UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
				VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
				VertexNormalInputs n = GetVertexNormalInputs(v.normalOS, v.tangentOS);
				o.positionCS = p.positionCS;

				float t = _Time.y;
				o.mirror.xyz = MirrorClip(p.positionWS);
				o.mirror.w = frac(t * (3.0 / TWO_PI)) * TWO_PI;     // sin(t * 3), kept small for precision

				// Everything below is linear in position over the (flat) glass, so it interpolates exactly.
				float y = p.positionWS.y;
				o.glass.xy = float2(dot(p.positionWS, n.tangentWS), dot(p.positionWS, n.bitangentWS));
				o.glass.z = y / _Band - frac(t * _Roll / _Band);
				float pulsePos = frac(t * _Pulse) * (_PulseLength + 4.0) - 2.0;
				o.glass.w = (y - pulsePos) / _PulseLength + 0.5;

				float3 viewWS = GetWorldSpaceViewDir(p.positionWS);   // per eye in stereo
				o.viewTSFog.xyz = float3(dot(viewWS, n.tangentWS), dot(viewWS, n.bitangentWS), dot(viewWS, n.normalWS));
				o.viewTSFog.w = ComputeFogFactor(p.positionCS.z);
				return o;
			}

			float hash21(float2 p) {
				p = frac(p * float2(123.34, 456.21));
				p += dot(p, p + 45.32);
				return frac(p.x * p.y);
			}

			half specks(float2 uv, float cell) {
				float2 g = uv / cell;
				float2 id = floor(g);
				float2 f = frac(g) - 0.5;
				float h = hash21(id);
				float2 off = float2(hash21(id + 7.1), hash21(id + 3.3)) - 0.5;
				float d = length(f - off * 0.6);
				return half(smoothstep(0.18, 0.0, d) * step(0.55, h) * h);
			}

			half4 frag(Varyings i) : SV_Target {
				UNITY_SETUP_INSTANCE_ID(i);
				UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
				half3 col = SampleMirror(i.mirror.xyz) * _Tint.rgb;

				// Parallax specks behind the glass: follow the view ray _Depth metres in. With the
				// un-normalised view vector v this is v.xy / max(v.z, 0.05 |v|), the same as
				// V.xy / max(V.z, 0.05) for the normalised one.
				float3 vT = i.viewTSFog.xyz;
				float2 deepUV = i.glass.xy - vT.xy / max(vT.z, 0.05 * length(vT)) * _Depth;
				half s = specks(deepUV, _Cell);
				half s2 = specks(deepUV * 0.5 + 11.7, _Cell * 3.0);

				half wave = 0.5h + 0.5h * half(sin(i.glass.z * TWO_PI));
				half pulse = half(saturate(1.0 - abs(frac(i.glass.w) - 0.5) * 2.0));
				half glow = wave * 0.6h + pulse * pulse;
				half twinkle = 0.6h + 0.4h * half(sin(i.mirror.w + s2 * 20.0));

				col += _Spark.rgb * (s * glow) + _Star.rgb * (s2 * twinkle);
				col = MixFog(col, i.viewTSFog.w);
				return half4(col, 1.0h);
			}
			ENDHLSL
		}

		// A solid pane, so it can cast shadows (the scene's void mirrors have Cast Shadows off, so
		// nothing changes there).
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

		// Lightmapper: the glass is a black void (it only reflects players), so it bounces nothing;
		// it gives off the specks' average glow. Per speck layer: ~3% of each cell is lit, by a
		// brightness averaging 0.35, so 0.0107; the waves + pulses average 0.633 and the twinkle 0.6.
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
				half3 emission = _Spark.rgb * (0.01065h * 0.633h) + _Star.rgb * (0.01065h * 0.6h);
				return GillaMetaOutput(i, 0, emission);
			}
			ENDHLSL
		}
	}
	FallBack Off
}
