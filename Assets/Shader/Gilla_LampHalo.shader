// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

Shader "Gilla/LampHalo" {
	// Soft flickering glow around the lamps. Additive.
	// The "Halos x,y" meshes are GPU billboards: each halo is 4 vertices sitting on the lamp, with
	// UV0 = corner (-1..1), UV1 = (radius m, pull towards the viewer m, unused, flicker seed) and the
	// vertex colour = lamp colour (alpha = strength). The quad is opened up here, facing the head
	// (centre eye, so both eyes see the same quad), and pulled towards it so it never cuts into
	// the lamp. Ordinary meshes without UV1 data are drawn as they are with UV0 0..1.
	// No Meta pass: it is the lamp's glare as seen by the viewer, not a light source; the lamp and
	// its light already light the baked scene, baking the halo cards too would count it twice.
	Properties {
		_Strength ("Strength", Float) = 1
		_NearFade ("Gone this close (m)", Float) = 0.6
		_FarFade ("Gone this far (m)", Float) = 32
		_FlickerSpeed ("Flicker speed", Float) = 6
	}
	SubShader {
		Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }

		HLSLINCLUDE
		#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
		CBUFFER_START(UnityPerMaterial)
			half _Strength;
			float _NearFade;
			float _FarFade;
			float _FlickerSpeed;
		CBUFFER_END
		ENDHLSL

		Pass {
			Name "LampHalo"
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
				float2 uv : TEXCOORD0;
				float4 halo : TEXCOORD1;   // x radius, y pull towards the viewer, w flicker seed (0 = plain mesh)
				half4 color : COLOR;
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};

			struct Varyings {
				float4 positionCS : SV_POSITION;
				float3 uvFog : TEXCOORD0;   // xy = position in the halo (-1..1), z = fog factor
				half3 color : TEXCOORD1;     // colour * strength * flicker * distance fades
				UNITY_VERTEX_INPUT_INSTANCE_ID
				UNITY_VERTEX_OUTPUT_STEREO
			};

			// The head: halfway between the eyes in stereo, so both eyes build the same billboard.
			float3 HeadPositionWS()
			{
			#if defined(USING_STEREO_MATRICES)
				return 0.5 * (unity_StereoWorldSpaceCameraPos[0] + unity_StereoWorldSpaceCameraPos[1]);
			#else
				return _WorldSpaceCameraPos;
			#endif
			}

			float3 HeadRightWS()
			{
			#if defined(USING_STEREO_MATRICES)
				return unity_StereoMatrixV[0][0].xyz + unity_StereoMatrixV[1][0].xyz;
			#else
				return UNITY_MATRIX_V[0].xyz;
			#endif
			}

			Varyings vert(Attributes v)
			{
				Varyings o = (Varyings)0;
				UNITY_SETUP_INSTANCE_ID(v);
				UNITY_TRANSFER_INSTANCE_ID(v, o);
				UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

				float3 centreWS = TransformObjectToWorld(v.positionOS.xyz);
				float3 toHead = HeadPositionWS() - centreWS;
				float headDist = length(toHead);

				float3 positionWS = centreWS;
				float2 d = v.uv * 2.0 - 1.0;
				float dist = headDist;
				float3 objWS = TransformObjectToWorld(float3(0, 0, 0));
				float seed = frac(sin(dot(objWS, float3(12.9898, 78.233, 37.719))) * 43758.5453);
				bool billboard = v.halo.x > 0.0;
				if (billboard)
				{
					float3 f = toHead / max(headDist, 1e-4);
					float3 r = HeadRightWS();
					r = SafeNormalize(r - f * dot(r, f));
					float3 u = cross(r, f);
					positionWS = centreWS + f * v.halo.y + (r * v.uv.x + u * v.uv.y) * v.halo.x;
					d = v.uv;
					seed = v.halo.w;
					dist = max(headDist - v.halo.y, 0.0);
				}

				float nearF = saturate((dist - _NearFade) / max(_NearFade, 1e-3));
				float farF = saturate((_FarFade - dist) / max(_FarFade * 0.25, 1e-3));
				float t = _Time.y * _FlickerSpeed + seed * 100.0;
				float flicker = 0.85 + 0.1 * sin(t) + 0.05 * sin(t * 2.37 + 1.3);
				float fade = nearF * farF;

				o.positionCS = TransformWorldToHClip(positionWS);
				o.uvFog = float3(d, ComputeFogFactor(o.positionCS.z));
				o.color = v.color.rgb * (half)(v.color.a * fade * flicker * _Strength);

				// A billboard that has faded out entirely is not rasterised at all (all four corners
				// share the fade, so the whole quad goes).
				if (billboard && fade <= 0.0)
					o.positionCS = float4(0.0, 0.0, -2.0, 1.0);
				return o;
			}

			half4 frag(Varyings i) : SV_Target
			{
				UNITY_SETUP_INSTANCE_ID(i);
				UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
				half2 d = (half2)i.uvFog.xy;
				half r2 = dot(d, d);
				half halo = saturate(1.0h - r2);
				halo *= halo;
				halo += exp2(r2 * -17.312340h) * 0.5h;   // exp(-12 r2)
				half3 col = MixFogColor(i.color * halo, half3(0, 0, 0), (half)i.uvFog.z);
				return half4(col, 1.0h);
			}
			ENDHLSL
		}
	}
	FallBack Off
}
