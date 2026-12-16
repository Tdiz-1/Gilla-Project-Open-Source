// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

Shader "Gilla/BloodSplat" {
	Properties {
		[MainTexture] _BaseMap ("Splats", 2D) = "white" {}
		_Probes ("Lit By Its Own Light Probes (0 = the probe straight up, 1 = its own normal's)", Range(0, 1)) = 0
		_Ambient ("Never Darker Than", Range(0, 1)) = 0.12
		_Bright ("How Light the Blood Is (1 = the texture as it is)", Range(0, 1)) = 0.78
	}
	SubShader {
		Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-10" "IgnoreProjector"="True" }

		HLSLINCLUDE
		// Alpha blended, so main light shadows come from the shadow map itself, never the
		// screen-space shadow texture (that one only holds the opaque surfaces' shadows).
		#define _SURFACE_TYPE_TRANSPARENT 1
		#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
		CBUFFER_START(UnityPerMaterial)
			float4 _BaseMap_ST;
			half _Probes;
			half _Ambient;
			half _Bright;
		CBUFFER_END
		TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
		#include "GillaCore.hlsl"

		half3 SplatLambert(Light l, half3 n)
		{
			return l.color * (l.distanceAttenuation * l.shadowAttenuation * saturate(dot(n, l.direction)));
		}
		ENDHLSL

		// Decal-style blood on floors, walls and fur. Transparent world FX: no depth / shadow
		// passes, and no Meta pass (it isn't emissive, so it has nothing to add to a bake).
		Pass {
			Name "UniversalForward"
			Tags { "LightMode"="UniversalForward" }
			Blend SrcAlpha OneMinusSrcAlpha
			ZWrite Off
			Cull Back
			Offset -1, -1

			HLSLPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
			#pragma multi_compile _ _ADDITIONAL_LIGHTS
			#pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
			#pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
			#pragma multi_compile _ _CLUSTER_LIGHT_LOOP
			#pragma multi_compile _ LIGHTMAP_ON
			#pragma multi_compile _ DIRLIGHTMAP_COMBINED
			#pragma multi_compile _ LIGHTMAP_SHADOW_MIXING
			#pragma multi_compile _ SHADOWS_SHADOWMASK
			#pragma multi_compile_fog
			#pragma multi_compile_instancing

			struct Attributes {
				float4 positionOS : POSITION;
				float3 normalOS : NORMAL;
				float2 uv : TEXCOORD0;
				float2 lightmapUV : TEXCOORD1;
				half4 color : COLOR;
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};

			struct Varyings {
				float4 positionCS : SV_POSITION;
				float3 uvFog : TEXCOORD0;      // xy = uv, z = fog
				float3 positionWS : TEXCOORD1;
				half3 normalWS : TEXCOORD2;
				half4 color : TEXCOORD3;
				GILLA_GI_VARYINGS(4)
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
				OUT.positionWS = p.positionWS;
				OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
				OUT.uvFog.xy = TRANSFORM_TEX(IN.uv, _BaseMap);
				OUT.uvFog.z = ComputeFogFactor(p.positionCS.z);
				OUT.color = IN.color;
				GILLA_TRANSFER_GI(IN.lightmapUV, OUT.normalWS, OUT)
			#if !defined(LIGHTMAP_ON)
				// Probe ambient: floor splats read the probe straight up (so they match the floor
				// they lie on), fur splats their own normal's. Probes are low frequency: per vertex.
				GILLA_GI_UV(OUT) = lerp(SampleSH(half3(0, 1, 0)), GILLA_GI_UV(OUT), _Probes);
			#endif
				return OUT;
			}

			half4 frag(Varyings IN) : SV_Target {
				UNITY_SETUP_INSTANCE_ID(IN);
				UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);
				half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uvFog.xy) * IN.color;
				half3 n = normalize(IN.normalWS);

				// Lightmap when static, probes otherwise; the main light carries realtime + baked
				// (shadowmask / probe occlusion) shadows.
				GillaGI gi = GillaSurfaceGI(GILLA_GI_UV(IN), IN.positionWS, n, IN.positionCS);
				half3 lit = gi.bakedGI + SplatLambert(gi.mainLight, n);
				GILLA_ADDITIONAL_LIGHTS_BEGIN(IN.positionWS, IN.positionCS, gi.shadowMask)
					lit += SplatLambert(light, n);
				GILLA_ADDITIONAL_LIGHTS_END

				lit = max(lit, _Ambient);
				half3 col = MixFog(tex.rgb * (lit * _Bright), IN.uvFog.z);
				return half4(col, tex.a);
			}
			ENDHLSL
		}
	}
	FallBack Off
}
