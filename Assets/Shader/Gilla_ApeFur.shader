// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

Shader "Gilla/ApeFur" {
	// The apes' fur: the fur texture (UV-unwrapped skins), diffuse lit, with what has landed on it
	// (GillaStains' _StainMap) drawn over it and a screen-side rim outline.
	//
	// Newer build (rebuilt from the shipped shader):
	//  - _FurColor tints the fur where the texture's alpha says fur, when _FurMask is 1 (a Skin_ part's copy
	//    of the material; CosmeticSkin hands the wearer's fur colour on). The seamless tiling mode is gone.
	//  - The stains are drawn with ragged, noisy edges (_StainNoise, a global GillaStains sets), raised a
	//    little where they're thick, and with a wet sheen. _StainMap channels:
	//        R blood (stays)   G egg yolk   B egg white   A snow   (B and A together: a wet blue)
	//  - The outline's edges are anti-aliased by their own screen derivatives, and stains hide it.
	//  - No lightmaps, specular or DepthNormals pass (the build has none; _Smoothness is kept for the
	//    materials but unused).
	Properties {
		[MainTexture] _BaseMap ("Fur Texture", 2D) = "white" {}
		[MainColor] _BaseColor ("Tint", Color) = (1,1,1,1)
		_FurColor ("Fur Colour, where the texture's alpha says fur (white: none)", Color) = (1,1,1,1)
		[HideInInspector] _FurMask ("Takes Fur Colour From The Texture's Alpha (1: a Skin_ part's copy)", Float) = 0
		_Smoothness ("Smoothness", Range(0, 1)) = 0.08
		[Header(Outline)] _OutlineColor ("Outline Colour", Color) = (1,1,1,1)
		_EdgeWidth ("Outline Width", Range(0.02, 0.7)) = 0.25
		_RimSide ("Outline Side, as you see it (x right, y up)", Vector) = (1,0.3,0,0)
		_RimReach ("How Far Round It Reaches (higher = less of the outline)", Range(-0.9, 0.9)) = 0.15
		[HideInInspector] _StainMap ("What's Landed On It (GillaStains)", 2D) = "black" {}
	}
	SubShader {
		Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

		HLSLINCLUDE
		#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
		CBUFFER_START(UnityPerMaterial)
			float4 _BaseMap_ST;
			half4 _BaseColor;
			half4 _FurColor;
			half _FurMask;
			half _Smoothness;
			half4 _OutlineColor;
			half _EdgeWidth;
			half _RimReach;
			float4 _RimSide;
		CBUFFER_END
		TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
		TEXTURE2D(_StainMap); SAMPLER(sampler_StainMap);
		TEXTURE2D(_StainNoise); SAMPLER(sampler_StainNoise);   // global, set by GillaStains
		#include "GillaCore.hlsl"

		half3 FurAlbedo(float2 uv)
		{
			half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv);
			half3 fur = lerp(half3(1.0h, 1.0h, 1.0h), _FurColor.rgb, tex.a * _FurMask);
			return tex.rgb * fur * _BaseColor.rgb;
		}
		ENDHLSL

		Pass {
			Name "ForwardLit"
			Tags { "LightMode"="UniversalForward" }
			Cull Back
			ZWrite On
			HLSLPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
			#pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
			#pragma multi_compile_fragment _ _SHADOWS_SOFT
			#pragma multi_compile_fog
			#pragma multi_compile_instancing

			struct Attributes {
				float4 positionOS : POSITION;
				float3 normalOS : NORMAL;
				float2 uv : TEXCOORD0;
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};
			struct Varyings {
				float4 positionCS : SV_POSITION;
				float2 uv : TEXCOORD0;            // fur and stains share the UVs
				float3 positionWS : TEXCOORD1;
				float3 normalWS : TEXCOORD2;
				float fogFactor : TEXCOORD3;
				float4 shadowCoord : TEXCOORD4;   // per vertex, cascade picked per vertex too
				half3 vertexSH : TEXCOORD5;       // the probes' light
			#if defined(_ADDITIONAL_LIGHTS_VERTEX)
				half3 vertexLight : TEXCOORD6;
			#endif
				UNITY_VERTEX_INPUT_INSTANCE_ID
				UNITY_VERTEX_OUTPUT_STEREO
			};

			Varyings vert(Attributes i) {
				Varyings o = (Varyings)0;
				UNITY_SETUP_INSTANCE_ID(i);
				UNITY_TRANSFER_INSTANCE_ID(i, o);
				UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
				VertexPositionInputs p = GetVertexPositionInputs(i.positionOS.xyz);
				o.positionCS = p.positionCS;
				o.positionWS = p.positionWS;
				o.normalWS = TransformObjectToWorldNormal(i.normalOS);
				o.uv = TRANSFORM_TEX(i.uv, _BaseMap);
				o.fogFactor = ComputeFogFactor(p.positionCS.z);
				o.shadowCoord = GetShadowCoord(p);
				o.vertexSH = SampleSH(o.normalWS);
			#if defined(_ADDITIONAL_LIGHTS_VERTEX)
				o.vertexLight = VertexLighting(p.positionWS, o.normalWS);
			#endif
				return o;
			}

			// What the stains leave for the lighting.
			struct FurStains {
				half3 bump;        // world-space tilt of the surface where the stains are thick
				half3 sheenTint;   // colour of the wet rim light
				half wet;          // how strong the sheen is
				half hide;         // how much the stains cover the outline
				half bloodShine;   // blood's tighter highlight (vs the others' broad one)
				half grain;        // fine noise, roughens the sheen
			};

			// How thick a stain sheet tap is (any channel; the egg white and snow count a bit less).
			half StainHeight(half4 t) {
				return smoothstep(0.0h, 1.0h, max(max(t.r, t.a * 0.8h), max(t.g, t.b * 0.7h)));
			}

			// The stains over the albedo. The sheet is 256 px, so its edges are made by thresholding the
			// (filtered) mask plus noise, softened by aa (how much of the sheet a pixel covers).
			FurStains StainFur(float2 uv, float3 positionWS, inout half3 albedo) {
				FurStains st;
				st.bump = 0.0h;
				st.sheenTint = 1.0h;
				st.wet = 0.0h;
				st.hide = 0.0h;
				st.bloodShine = 0.0h;
				st.grain = 0.5h;

				// Derivatives first: everything below is inside per-pixel branches.
				float2 uvDx = ddx(uv), uvDy = ddy(uv);
				float3 pDx = ddx(positionWS), pDy = ddy(positionWS);

				half4 here = SAMPLE_TEXTURE2D(_StainMap, sampler_StainMap, uv);
				UNITY_BRANCH if (here.r + here.g + here.b + here.a <= 0.012h)
					return st;

				// Four taps half a texel around, averaged (smooths the 256 px sheet) and differenced (the slope).
				const float d = 0.5 / 256.0;
				half4 t00 = SAMPLE_TEXTURE2D_LOD(_StainMap, sampler_StainMap, uv + float2(-d, -d), 0);
				half4 t10 = SAMPLE_TEXTURE2D_LOD(_StainMap, sampler_StainMap, uv + float2( d, -d), 0);
				half4 t01 = SAMPLE_TEXTURE2D_LOD(_StainMap, sampler_StainMap, uv + float2(-d,  d), 0);
				half4 t11 = SAMPLE_TEXTURE2D_LOD(_StainMap, sampler_StainMap, uv + float2( d,  d), 0);
				half4 avg = (t00 + t10 + t01 + t11) * 0.25h;
				half both = min(avg.a, avg.b);       // egg white and snow together
				half whiteOnly = avg.b - both;
				half snowOnly = avg.a - both;

				// Thick stains stand up a little: the height's slope across the sheet turned into world space
				// with the UVs' own tangent frame (from the screen derivatives).
				half h00 = StainHeight(t00), h10 = StainHeight(t10), h01 = StainHeight(t01), h11 = StainHeight(t11);
				float dHdu = ((h10 + h11) - (h00 + h01)) * 64.0;
				float dHdv = ((h01 + h11) - (h00 + h10)) * 64.0;
				float det = uvDx.x * uvDy.y - uvDy.x * uvDx.y;
				float3 dPdu = (pDx * uvDy.y - pDy * uvDx.y) / det;
				float3 dPdv = (pDy * uvDx.x - pDx * uvDy.x) / det;
				float3 bump = dHdu * dPdu / max(dot(dPdu, dPdu), 1e-6) + dHdv * dPdv / max(dot(dPdv, dPdv), 1e-6);
				st.bump = abs(det) > 1e-12 ? (half3)(bump * 0.004) : half3(0.0h, 0.0h, 0.0h);

				// Two octaves of noise for the ragged edges (explicit gradients: we're in a branch).
				half n1 = SAMPLE_TEXTURE2D_GRAD(_StainNoise, sampler_StainNoise, uv * 7.0, uvDx * 7.0, uvDy * 7.0).r;
				half n2 = SAMPLE_TEXTURE2D_GRAD(_StainNoise, sampler_StainNoise, uv * 16.0 + 0.37, uvDx * 16.0, uvDy * 16.0).r;
				half aa = (half)clamp(34.0 * sqrt(max(dot(uvDx, uvDx), dot(uvDy, uvDy))), 0.014, 0.3);
				st.grain = n2;
				half3 tint = half3(1.0h, 1.0h, 1.0h);

				// Egg: the white (thin, glassy, a darker ring at its edge), then the yolk over it.
				UNITY_BRANCH if (avg.g + whiteOnly > 0.012h) {
					half vW = whiteOnly + (n1 - 0.48h) * 0.32h + (n2 - 0.48h) * 0.05h;
					half white = smoothstep(0.28h - aa, 0.28h + aa, vW);
					half ring = white * (1.0h - saturate((vW - 0.28h) * 4.0h));
					albedo = lerp(albedo, albedo * 0.86h + half3(0.05h, 0.046h, 0.024h), white) * (1.0h - ring * 0.22h);
					half vY = avg.g + (n1 - 0.48h) * 0.32h + (n2 - 0.48h) * 0.05h;
					half yolk = smoothstep(0.28h - aa, 0.28h + aa, vY);
					half deep = saturate((vY - 0.3h) * 1.5h + (n1 - 0.5h) * 0.7h);
					albedo = lerp(albedo, lerp(half3(0.88h, 0.27h, 0.012h), half3(0.98h, 0.58h, 0.05h), deep), yolk);
					st.wet = max(yolk, white * 0.8h);
					st.hide = max(yolk, white * 0.45h);
					tint = half3(1.0h, 1.0h - 0.2h * yolk, 1.0h - 0.5h * yolk);
				}
				// Blood: soaks a dark halo into the fur, then dark red, darkest where thick.
				UNITY_BRANCH if (avg.r > 0.012h) {
					half v = avg.r + (n1 - 0.48h) * 0.62h;
					half halo = smoothstep(0.36h, 0.5h, v);
					half thick = saturate((v - 0.5h) * 2.4h);
					albedo *= lerp(half3(1.0h, 1.0h, 1.0h), half3(0.622h, 0.44h, 0.426h), halo);
					half blood = smoothstep(0.5h - aa, 0.5h + aa, v + (n2 - 0.48h) * 0.1h);
					half3 bloodCol = lerp(half3(0.3325h, 0.0091h, 0.0065h), half3(0.0762h, 0.0015h, 0.0021h), thick) * (n2 * 0.2h + 0.9h);
					albedo = lerp(albedo, bloodCol, blood);
					tint = lerp(tint, half3(0.9h, 0.3h, 0.27h), blood);
					st.wet = max(st.wet, blood * (0.62h + 0.38h * thick));
					st.hide = max(st.hide, blood);
					st.bloodShine = blood;
				}
				// Egg white and snow together: a wet blue (lighter at its rim).
				UNITY_BRANCH if (both > 0.012h) {
					half v = both + (n1 - 0.48h) * 0.36h + (n2 - 0.48h) * 0.08h;
					half blue = smoothstep(0.26h - aa, 0.26h + aa, v);
					half ring = blue * (1.0h - saturate((v - 0.26h) * 4.0h));
					half3 blueCol = lerp(half3(0.3h, 0.62h, 0.98h), half3(0.06h, 0.3h, 0.9h), saturate((v - 0.26h) * 1.6h)) * (n2 * 0.1h + 0.62h);
					albedo = lerp(albedo, albedo * 0.35h + blueCol, blue) * (1.0h - ring * 0.2h);
					st.wet = max(st.wet, blue * 0.9h);
					st.hide = max(st.hide, blue * 0.6h);
					tint = lerp(tint, half3(0.7h, 0.88h, 1.0h), blue);
					st.bloodShine *= 1.0h - blue;
				}
				// Snow: pale blue-white, nearly matte.
				UNITY_BRANCH if (snowOnly > 0.012h) {
					half v = snowOnly + (n1 - 0.48h) * 0.42h + (n2 - 0.48h) * 0.22h;
					half snow = smoothstep(0.3h - aa, 0.3h + aa, v);
					half3 snowCol = lerp(half3(0.56h, 0.64h, 0.75h), half3(0.86h, 0.9h, 0.95h), saturate((v - 0.3h) * 1.8h)) * (n2 * 0.2h + 0.9h);
					albedo = lerp(albedo, snowCol, snow);
					st.hide = max(st.hide, snow);
					st.wet = lerp(st.wet, 0.1h, snow);
					tint = lerp(tint, half3(0.8h, 0.88h, 1.0h), snow);
					st.bloodShine *= 1.0h - snow;
				}
				st.sheenTint = tint;
				return st;
			}

			half4 frag(Varyings i) : SV_Target {
				UNITY_SETUP_INSTANCE_ID(i);
				UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
				half3 albedo = FurAlbedo(i.uv);
				FurStains st = StainFur(i.uv, i.positionWS, albedo);

				half3 n = normalize(i.normalWS);
				half3 v = GetWorldSpaceNormalizeViewDir(i.positionWS);

				// Diffuse only: the probes' light, the main light (shadowed), the other lights.
				Light mainLight = GetMainLight(i.shadowCoord, i.positionWS, half4(1, 1, 1, 1));
				half3 light = i.vertexSH;
				light += mainLight.color * (mainLight.distanceAttenuation * mainLight.shadowAttenuation * saturate(dot(n, mainLight.direction)));
			#if defined(_ADDITIONAL_LIGHTS)
				uint count = GetAdditionalLightsCount();
				[loop] for (uint li = 0u; li < count; ++li) {
					Light l = GetAdditionalLight(li, i.positionWS);
					light += l.color * (l.distanceAttenuation * saturate(dot(n, l.direction)));
				}
			#endif
			#if defined(_ADDITIONAL_LIGHTS_VERTEX)
				light += i.vertexLight;
			#endif
				half3 col = albedo * light;

				// The stains' wet sheen: a highlight from a fixed light above (so it shows in any lighting,
				// scaled by the probes' light), plus a rim, on the stain's own bumped, grainy surface.
				UNITY_BRANCH if (st.wet > 0.004h) {
					half3 nb = normalize(n - st.bump + (st.grain - 0.5h) * half3(0.3h, 0.16h, 0.3h));
					half3 h = normalize(v + half3(0.22h, 0.93h, 0.18h));
					half s = saturate(dot(nb, h));
					half s2 = s * s, s4 = s2 * s2, s8 = s4 * s4;
					half s16 = s8 * s8, s32 = s16 * s16, s64 = s32 * s32;
					half spec = lerp(3.0h * s64, 0.75h * s64 * s64, st.bloodShine);
					half fr = 1.0h - saturate(dot(nb, v));
					fr *= fr;
					half rim = fr * fr * 0.24h + s8 * 0.13h;
					col += (st.sheenTint * rim + spec) * ((i.vertexSH + 0.018h) * st.wet);
				}

				// Screen-side rim outline, its edges anti-aliased by their own screen derivatives.
				half fres = 1.0h - saturate(dot(n, v));
				float2 nVS = mul((float3x3)UNITY_MATRIX_V, float3(n)).xy;
				nVS *= rsqrt(max(dot(nVS, nVS), 1e-8));
				half side = dot(nVS, normalize(_RimSide.xy));
				half edgeAt = 1.0h - _EdgeWidth;
				half fwEdge = max(fwidth(fres), 1e-4h);
				half fwSide = max(fwidth(side), 1e-4h);
				half edge = smoothstep(edgeAt - fwEdge, edgeAt + fwEdge, fres);
				half facing = smoothstep(_RimReach - fwSide, _RimReach + fwSide, side);
				col = lerp(col, _OutlineColor.rgb, edge * facing * (1.0h - st.hide));

				col = MixFog(col, i.fogFactor);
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

		// Editor only (lightmap baking: the light the fur bounces).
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
			half4 frag(GillaMetaVaryings i) : SV_Target {
				return GillaMetaOutput(i, FurAlbedo(i.uv), 0);
			}
			ENDHLSL
		}
	}
	FallBack Off
}
