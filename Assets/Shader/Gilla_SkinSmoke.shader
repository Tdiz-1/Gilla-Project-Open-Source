// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

Shader "Gilla/SkinSmoke" {
	Properties {
		[MainTexture] _BaseMap ("Fur Shading (RGB) and Fur Mask (A)", 2D) = "white" {}
		_Dark ("Smoke", Vector) = (0.022,0.018,0.03,1)
		_Wisp ("Wisps", Vector) = (0.45,0.32,0.7,1)
		_WispStrength ("Wisp Brightness", Range(0, 2)) = 0.45
		_WispWidth ("Wisp Thinness (lower: thinner)", Range(0.01, 0.3)) = 0.12
		_Scale ("Smoke Scale (per model unit)", Float) = 18
		_Rise ("Rise Speed", Float) = 0.35
		_RimColor ("Rim", Vector) = (0.62,0.32,1,1)
		_RimPower ("Rim Tightness", Range(0.5, 8)) = 2.6
		_RimStrength ("Rim Brightness", Range(0, 3)) = 1.1
		_Lit ("How Much the Room Lights It", Range(0, 1)) = 0.2
		[HideInInspector] _StainMap ("What's Landed On It (GillaStains)", 2D) = "black" {}
	}
	SubShader {
		Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

		HLSLINCLUDE
		#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
		CBUFFER_START(UnityPerMaterial)
			float4 _BaseMap_ST;
			float4 _StainMap_ST;
			half4 _Dark;
			half4 _Wisp;
			half _WispStrength;
			float _WispWidth;
			float _Scale;
			float _Rise;
			half4 _RimColor;
			half _RimPower;
			half _RimStrength;
			half _Lit;
		CBUFFER_END
		TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
		TEXTURE2D(_StainMap); SAMPLER(sampler_StainMap);
		#include "GillaCore.hlsl"

		// The fur texture is a UV-unwrapped ape skin (mesh UV0). The smoke is procedural, in
		// object space.
		float hash3(float3 p) {
			p = frac(p * 0.3183099 + 0.1);
			p *= 17.0;
			return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
		}
		float noise3(float3 x) {
			float3 i = floor(x);
			float3 f = frac(x);
			f = f * f * (3.0 - 2.0 * f);
			return lerp(lerp(lerp(hash3(i), hash3(i + float3(1,0,0)), f.x),
			                 lerp(hash3(i + float3(0,1,0)), hash3(i + float3(1,1,0)), f.x), f.y),
			            lerp(lerp(hash3(i + float3(0,0,1)), hash3(i + float3(1,0,1)), f.x),
			                 lerp(hash3(i + float3(0,1,1)), hash3(i + float3(1,1,1)), f.x), f.y), f.z);
		}
		float fbm(float3 p) {
			float v = 0.0; float a = 0.5;
			[unroll] for (int k = 0; k < 4; k++) { v += a * noise3(p); p = p * 2.03 + 1.7; a *= 0.5; }
			return v;
		}

		// Rising smoke coordinate. Linear in the position, so it is computed per vertex.
		float3 SmokePos(float3 positionOS) {
			float3 sp = positionOS * _Scale;
			sp.y -= _Time.y * _Rise * _Scale * 0.1;
			return sp;
		}

		half SmokeWisp(float3 sp) {
			float warp = fbm(sp * 0.5 + float3(0, _Time.y * _Rise, 0));
			float f = fbm(sp + warp * 2.0);
			float band = abs(frac(f * 3.0) - 0.5) * 2.0;
			return (half)saturate(1.0 - smoothstep(0.0, _WispWidth, abs(f - 0.5) * 2.0 * (1.0 - band * 0.5)));
		}

		// Unlit smoke colour: dark body shaded by the fur texture, plus glowing wisps.
		half3 SmokeColor(float3 sp, half4 fur) {
			half3 col = _Dark.rgb * lerp(half3(1, 1, 1), fur.rgb * 2.0h, fur.a);
			return col + _Wisp.rgb * (SmokeWisp(sp) * _WispStrength);
		}

		half3 SmokeLambert(Light l, half3 n) {
			return l.color * (l.distanceAttenuation * l.shadowAttenuation * saturate(dot(n, l.direction)));
		}
		ENDHLSL

		Pass {
			Name "UniversalForward"
			Tags { "LightMode"="UniversalForward" }
			Cull Back
			ZWrite On

			HLSLPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
			#pragma multi_compile _ _ADDITIONAL_LIGHTS
			#pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
			#pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
			#pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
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
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};
			struct Varyings {
				float4 positionCS : SV_POSITION;
				float4 uv : TEXCOORD0;          // xy = fur, zw = stains
				float4 positionWS : TEXCOORD1;  // xyz = position, w = fog factor
				half3 normalWS : TEXCOORD2;
				float3 smokePos : TEXCOORD3;
				GILLA_GI_VARYINGS(4)
				UNITY_VERTEX_INPUT_INSTANCE_ID
				UNITY_VERTEX_OUTPUT_STEREO
			};

			Varyings vert(Attributes v) {
				Varyings o = (Varyings)0;
				UNITY_SETUP_INSTANCE_ID(v);
				UNITY_TRANSFER_INSTANCE_ID(v, o);
				UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
				VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
				o.positionCS = p.positionCS;
				o.positionWS = float4(p.positionWS, ComputeFogFactor(p.positionCS.z));
				o.normalWS = TransformObjectToWorldNormal(v.normalOS);
				o.smokePos = SmokePos(v.positionOS.xyz);
				o.uv.xy = TRANSFORM_TEX(v.uv, _BaseMap);
				o.uv.zw = TRANSFORM_TEX(v.uv, _StainMap);
				GILLA_TRANSFER_GI(v.lightmapUV, o.normalWS, o)
				return o;
			}

			half4 frag(Varyings i) : SV_Target {
				UNITY_SETUP_INSTANCE_ID(i);
				UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
				half4 fur = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv.xy);
				GillaStain stain = GillaStainDecode(SAMPLE_TEXTURE2D(_StainMap, sampler_StainMap, i.uv.zw).rgb, GILLA_STAIN_SMOOTHNESS);
				float3 positionWS = i.positionWS.xyz;
				half3 n = normalize(i.normalWS);
				half3 vdir = GetWorldSpaceNormalizeViewDir(positionWS);

				half3 col = SmokeColor(i.smokePos, fur);

				// lighting
				GillaGI gi = GillaSurfaceGI(GILLA_GI_UV(i), positionWS, n, i.positionCS);
				half3 lit = SmokeLambert(gi.mainLight, n) * gi.directOcclusion;
				GILLA_ADDITIONAL_LIGHTS_BEGIN(positionWS, i.positionCS, gi.shadowMask)
					lit += SmokeLambert(light, n);
				GILLA_ADDITIONAL_LIGHTS_END
				lit += gi.bakedGI * gi.ambientOcclusion;
				col = lerp(col, col * lit * 4.0h, _Lit);

				half rim = pow(1.0h - saturate(dot(n, vdir)), _RimPower);
				col += _RimColor.rgb * (rim * _RimStrength);

				// stains on top (GillaStains mask: blood, yolk, egg white), with their wet highlight
				col = stain.premul * max(lit, 0.2h) + col * (1.0h - stain.alpha);
				col += GillaStainSheen(gi.mainLight, n, vdir, stain) * gi.directOcclusion;

				col = MixFog(col, i.positionWS.w);
				return half4(col, 1);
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
			// Forward: lerp(c, c * light * 4, _Lit) = c * (1 - _Lit) glow + c * 4 * _Lit lit surface.
			half4 frag(GillaMetaVaryings i) : SV_Target {
				half4 fur = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
				half3 c = SmokeColor(SmokePos(i.positionOS), fur);
				return GillaMetaOutput(i, saturate(c * (4.0h * _Lit)), c * (1.0h - _Lit));
			}
			ENDHLSL
		}
	}
	FallBack Off
}
