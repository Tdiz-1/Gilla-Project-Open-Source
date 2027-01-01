// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

Shader "Gilla/SkinVoid" {
	Properties {
		[MainTexture] _BaseMap ("Fur Shading (RGB) and Fur Mask (A)", 2D) = "white" {}
		_Deep ("Deep Space", Vector) = (0.01,0.012,0.05,1)
		_NebulaA ("Nebula", Vector) = (0.32,0.07,0.55,1)
		_NebulaB ("Nebula Hot", Vector) = (0.95,0.25,0.65,1)
		_NebulaC ("Nebula Cold", Vector) = (0.08,0.55,0.95,1)
		_NebulaScale ("Nebula Scale", Float) = 2.6
		_NebulaStrength ("Nebula Brightness", Range(0, 2)) = 0.9
		_StarDensity ("Star Density", Float) = 70
		_StarBrightness ("Star Brightness", Range(0, 4)) = 1.8
		_Drift ("Drift (turns per minute)", Float) = 0.35
		_RimColor ("Rim", Vector) = (0.45,0.85,1,1)
		_RimPower ("Rim Tightness", Range(0.5, 8)) = 3
		_RimStrength ("Rim Brightness", Range(0, 3)) = 1.2
		_PatchDark ("Face and Palms Darkness", Range(0, 1)) = 0.75
		[HideInInspector] _StainMap ("What's Landed On It (GillaStains)", 2D) = "black" {}
	}
	SubShader {
		Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

		HLSLINCLUDE
		#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
		CBUFFER_START(UnityPerMaterial)
			float4 _BaseMap_ST;
			float4 _StainMap_ST;
			half4 _Deep;
			half4 _NebulaA;
			half4 _NebulaB;
			half4 _NebulaC;
			float _NebulaScale;
			half _NebulaStrength;
			float _StarDensity;
			half _StarBrightness;
			float _Drift;
			half4 _RimColor;
			half _RimPower;
			half _RimStrength;
			half _PatchDark;
		CBUFFER_END
		TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
		TEXTURE2D(_StainMap); SAMPLER(sampler_StainMap);
		#include "GillaCore.hlsl"

		// The skin texture (fur shading + fur mask) is a UV-unwrapped ape skin, so it follows the
		// mesh UVs. The space itself is procedural, generated in object space.
		float hash31(float3 p) {
			p = frac(p * 0.1031);
			p += dot(p, p.yzx + 33.33);
			return frac((p.x + p.y) * p.z);
		}
		float vnoise(float3 p) {
			float3 i = floor(p); float3 f = frac(p);
			f = f * f * (3.0 - 2.0 * f);
			float a = hash31(i), b = hash31(i + float3(1,0,0));
			float c = hash31(i + float3(0,1,0)), d = hash31(i + float3(1,1,0));
			float e = hash31(i + float3(0,0,1)), g = hash31(i + float3(1,0,1));
			float h = hash31(i + float3(0,1,1)), k = hash31(i + float3(1,1,1));
			return lerp(lerp(lerp(a,b,f.x), lerp(c,d,f.x), f.y),
			            lerp(lerp(e,g,f.x), lerp(h,k,f.x), f.y), f.z);
		}
		float fbm(float3 p) {
			float v = 0, a = 0.5;
			[unroll] for (int i = 0; i < 4; i++) { v += a * vnoise(p); p = p * 2.03 + 1.7; a *= 0.5; }
			return v;
		}

		// Object-space position slowly turned about Y. It is linear in the position, so it is
		// computed per vertex and interpolated (identical result, no per-pixel sincos).
		float3 VoidSpacePos(float3 p) {
			float s, c; sincos(_Time.y * _Drift * (TWO_PI / 60.0), s, c);
			return float3(c * p.x + s * p.z, p.y, -s * p.x + c * p.z);
		}

		// Nebula + stars at a point of the (drifting) object space.
		half3 VoidSpace(float3 sp) {
			float n1 = fbm(sp * _NebulaScale);
			float n2 = fbm(sp * (_NebulaScale * 1.7) + 5.3);
			half3 neb = lerp(_NebulaA.rgb, _NebulaB.rgb, (half)smoothstep(0.4, 0.75, n1));
			neb = lerp(neb, _NebulaC.rgb, (half)smoothstep(0.45, 0.8, n2) * 0.7h);
			half nebMask = (half)smoothstep(0.35, 0.8, n1 * 0.6 + n2 * 0.5);
			half3 space = _Deep.rgb + neb * (nebMask * _NebulaStrength);

			float3 sc = sp * _StarDensity;
			float3 cell = floor(sc);
			float3 fr = frac(sc) - 0.5;
			float h = hash31(cell);
			float3 off = float3(hash31(cell + 11.1), hash31(cell + 23.7), hash31(cell + 37.3)) - 0.5;
			float d = length(fr - off * 0.6);
			half star = (half)(step(0.9, h) * saturate(1.0 - d * 5.0));
			star *= star;
			half twinkle = 0.6h + 0.4h * (half)sin(_Time.y * (2.0 + h * 6.0) + h * 50.0);
			return space + star * twinkle * _StarBrightness;
		}

		// Emissive colour of the skin before lighting (fur mask darkens the face / palm patches).
		half3 VoidColor(float3 sp, half4 baseTex) {
			half fur = baseTex.a;
			half3 space = VoidSpace(sp) * lerp(1.0h - _PatchDark, 1.0h, fur);
			half3 shade = lerp(half3(1, 1, 1), baseTex.rgb, fur);
			return space * shade;
		}

		half3 VoidLambert(Light l, half3 n) {
			return l.color * (l.distanceAttenuation * l.shadowAttenuation * saturate(dot(n, l.direction)));
		}
		ENDHLSL

		Pass {
			Name "UniversalForward"
			Tags { "LightMode"="UniversalForward" }
			Cull Back ZWrite On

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
				float4 uv : TEXCOORD0;          // xy = skin, zw = stains
				float4 positionWS : TEXCOORD1;  // xyz = position, w = fog factor
				half3 normalWS : TEXCOORD2;
				float3 spacePos : TEXCOORD3;    // drifting object-space position for the pattern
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
				OUT.positionWS = float4(p.positionWS, ComputeFogFactor(p.positionCS.z));
				OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
				OUT.spacePos = VoidSpacePos(IN.positionOS.xyz);
				OUT.uv.xy = TRANSFORM_TEX(IN.uv, _BaseMap);
				OUT.uv.zw = TRANSFORM_TEX(IN.uv, _StainMap);
				GILLA_TRANSFER_GI(IN.lightmapUV, OUT.normalWS, OUT)
				return OUT;
			}

			half4 frag(Varyings IN) : SV_Target {
				UNITY_SETUP_INSTANCE_ID(IN);
				UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);

				half4 baseTex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv.xy);
				GillaStain stain = GillaStainDecode(SAMPLE_TEXTURE2D(_StainMap, sampler_StainMap, IN.uv.zw).rgb, GILLA_STAIN_SMOOTHNESS);
				float3 positionWS = IN.positionWS.xyz;
				half3 n = normalize(IN.normalWS);
				half3 v = GetWorldSpaceNormalizeViewDir(positionWS);
				half fur = baseTex.a;

				half3 voidCol = VoidColor(IN.spacePos, baseTex);

				// Lighting (subtle; the void is mostly emissive)
				GillaGI gi = GillaSurfaceGI(GILLA_GI_UV(IN), positionWS, n, IN.positionCS);
				half3 lit = VoidLambert(gi.mainLight, n) * gi.directOcclusion;
				GILLA_ADDITIONAL_LIGHTS_BEGIN(positionWS, IN.positionCS, gi.shadowMask)
					lit += VoidLambert(light, n);
				GILLA_ADDITIONAL_LIGHTS_END
				lit += gi.bakedGI * gi.ambientOcclusion;

				half3 col = voidCol * (0.55h + 0.45h * saturate(lit));

				// Rim
				half rim = pow(1.0h - saturate(dot(n, v)), _RimPower);
				col += _RimColor.rgb * (rim * _RimStrength * lerp(1.0h - _PatchDark * 0.5h, 1.0h, fur));

				// Stains on top (GillaStains mask: blood, yolk, egg white), with their wet highlight
				col = stain.premul * lit + col * (1.0h - stain.alpha);
				col += GillaStainSheen(gi.mainLight, n, v, stain) * gi.directOcclusion;

				col = MixFog(col, IN.positionWS.w);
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
			// Forward: col = voidCol * (0.55 + 0.45 * light), i.e. 55% glow and 45% lit surface.
			half4 frag(GillaMetaVaryings i) : SV_Target {
				half4 baseTex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
				half3 voidCol = VoidColor(VoidSpacePos(i.positionOS), baseTex);
				return GillaMetaOutput(i, voidCol * 0.45h, voidCol * 0.55h);
			}
			ENDHLSL
		}
	}
	FallBack Off
}
