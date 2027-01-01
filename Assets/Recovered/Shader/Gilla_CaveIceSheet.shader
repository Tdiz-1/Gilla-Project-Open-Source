// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Sheets of ice over cave water / floors. Transparent (alpha blended, but writes depth).
//   - The ice texture is laid with hex "patch" tiling (each triangle cell of a skewed grid gets a random offset and
//     the three nearest cells are blended), so no repeat shows. _BaseMap: rgb = ice, a = frost / cracks.
//   - Clear ice is see-through (_Clear); frost and cracks are solid (_Frost). Deep cracks deeper in the ice are a
//     parallax read of the same alpha (_Depth, _DeepScale), tinted _Deep.
//   - Light: the cave's baked light comes in through the vertex colour (plus _Lift, desaturated by _Cold);
//     lamps are the URP additional lights (wrapped diffuse, a glossy highlight and a broad sheen).
//     There is no main light: caves have none.
//   - Reflection probe with Fresnel; frost reflects less.
// Bumps only act on upward facing parts; the sheet's normal map is read in world space (it lies flat).
Shader "Gilla/CaveIceSheet" {
	Properties {
		_BaseMap ("Ice", 2D) = "white" {}
		_BaseColor ("Tint", Color) = (1,1,1,1)
		[Normal] _BumpMap ("Bumps", 2D) = "bump" {}
		_BumpScale ("Bump Strength", Range(0, 3)) = 1.2
		_Clear ("Clear Ice Solid", Range(0, 1)) = 0.72
		_Frost ("Frost Solid", Range(0, 2)) = 1.4
		_Gloss ("Ice Gloss", Range(0, 1)) = 0.88
		_FrostGloss ("Crack Gloss", Range(0, 1)) = 0.4
		_Reflect ("Reflection", Range(0, 3)) = 1.2
		_ReflectBase ("Reflection Looking Down", Range(0, 1)) = 0.08
		_Lift ("Lift", Range(0, 1)) = 0.12
		_Cold ("Cold", Range(0, 1)) = 0.25
		_CrackGlow ("Crack Glow", Range(0, 2)) = 0.25
		_Deep ("Deep cracks", Color) = (0.55,0.75,0.85,1)
		_DeepScale ("Deep scale", Range(0.3, 2)) = 0.73
		_Depth ("Depth", Range(0, 0.3)) = 0.09
		_Patch ("Patch size", Range(0.2, 2)) = 0.6
		_LampTake ("Lamp Light", Range(0, 4)) = 1
		_LampShine ("Lamp Shine", Range(0, 4)) = 1
		_LampSheen ("Lamp Sheen", Range(0, 2)) = 0.35
	}
	SubShader {
		Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-5" "IgnoreProjector"="True" }

		HLSLINCLUDE
		#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
		CBUFFER_START(UnityPerMaterial)
			float4 _BaseMap_ST;
			half4 _BaseColor;
			half4 _Deep;
			half _BumpScale;
			half _Clear;
			half _Frost;
			half _Gloss;
			half _FrostGloss;
			half _Reflect;
			half _ReflectBase;
			half _Lift;
			half _Cold;
			half _CrackGlow;
			half _DeepScale;
			half _Depth;
			half _Patch;
			half _LampTake;
			half _LampShine;
			half _LampSheen;
		CBUFFER_END
		TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
		TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
		#include "../../Shader/GillaCore.hlsl"
		ENDHLSL

		Pass {
			Name "ForwardLit"
			Tags { "LightMode"="UniversalForward" }
			Blend SrcAlpha OneMinusSrcAlpha
			ZWrite On ZTest LEqual Cull Back

			HLSLPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#pragma multi_compile _ _ADDITIONAL_LIGHTS
			#pragma multi_compile _ _CLUSTER_LIGHT_LOOP
			#pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
			#pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
			#pragma multi_compile_fog
			#pragma multi_compile_instancing

			struct Attributes {
				float4 positionOS : POSITION;
				float3 normalOS : NORMAL;
				half4 color : COLOR;            // baked cave light
				float2 uv : TEXCOORD0;
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};
			struct Varyings {
				float4 positionCS : SV_POSITION;
				half4 color : COLOR;
				float2 uv : TEXCOORD0;
				float3 normalWS : TEXCOORD1;
				float3 positionWS : TEXCOORD2;
				float fogFactor : TEXCOORD3;
				UNITY_VERTEX_INPUT_INSTANCE_ID
				UNITY_VERTEX_OUTPUT_STEREO
			};

			// Dave Hoskins' hash: a random 0..1 offset per cell.
			float2 Hash22(float2 p)
			{
				float3 p3 = frac(p.xyx * float3(0.1031, 0.1030, 0.0973));
				p3 += dot(p3, p3.yzx + 33.33);
				return frac((p3.xx + p3.yz) * p3.zy);
			}

			// Hex patch tiling: skew the uv onto a triangle grid, find the three corners of this pixel's triangle,
			// give each a random uv offset and a sharp (power 4) barycentric blend weight.
			void IcePatches(float2 uv, out float2 uv0, out float2 uv1, out float2 uv2, out float3 weight)
			{
				float2 p = uv / _Patch;
				float2 skewed = float2(p.x - p.y * 0.577350259, p.y * 1.15470052);
				float2 cell = floor(skewed);
				float2 f = frac(skewed);
				float rest = 1.0 - f.x - f.y;
				bool lower = rest > 0.0;
				float2 c0 = lower ? cell : cell + 1.0;
				float2 c1 = lower ? cell + float2(0.0, 1.0) : cell + float2(1.0, 0.0);
				float2 c2 = lower ? cell + float2(1.0, 0.0) : cell + float2(0.0, 1.0);
				float3 w = lower ? float3(rest, f.y, f.x) : float3(-rest, 1.0 - f.y, 1.0 - f.x);
				w *= w;
				w *= w;
				weight = w / max(w.x + w.y + w.z, 1e-4);
				uv0 = uv + Hash22(c0);
				uv1 = uv + Hash22(c1);
				uv2 = uv + Hash22(c2);
			}

			// One bump sample, turned into a flat-lying world normal (tangent z is world up).
			half3 IceBump(float2 uv, float2 dx, float2 dy)
			{
				half3 n = UnpackNormalScale(SAMPLE_TEXTURE2D_GRAD(_BumpMap, sampler_BumpMap, uv, dx, dy), _BumpScale);
				return n.xzy;
			}

			Varyings vert (Attributes v) {
				Varyings o = (Varyings)0;
				UNITY_SETUP_INSTANCE_ID(v);
				UNITY_TRANSFER_INSTANCE_ID(v, o);
				UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
				VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
				o.positionCS = p.positionCS;
				o.positionWS = p.positionWS;
				o.color = v.color;
				o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
				o.normalWS = TransformObjectToWorldNormal(v.normalOS);
				o.fogFactor = ComputeFogFactor(p.positionCS.z);
				return o;
			}

			half4 frag (Varyings i) : SV_Target {
				UNITY_SETUP_INSTANCE_ID(i);
				UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
				float3 positionWS = i.positionWS;

				// ---- Ice texture and bumps, patch tiled. Gradients come from the real uv so mips stay right. ----
				float2 dx = ddx(i.uv);
				float2 dy = ddy(i.uv);
				float2 uv0, uv1, uv2;
				float3 w;
				IcePatches(i.uv, uv0, uv1, uv2, w);
				half4 ice = SAMPLE_TEXTURE2D_GRAD(_BaseMap, sampler_BaseMap, uv0, dx, dy) * w.x
				          + SAMPLE_TEXTURE2D_GRAD(_BaseMap, sampler_BaseMap, uv1, dx, dy) * w.y
				          + SAMPLE_TEXTURE2D_GRAD(_BaseMap, sampler_BaseMap, uv2, dx, dy) * w.z;
				float3 bump = IceBump(uv0, dx, dy) * w.x + IceBump(uv1, dx, dy) * w.y + IceBump(uv2, dx, dy) * w.z;
				half frost = saturate(ice.a * _Frost);

				float3 geomN = normalize(i.normalWS);
				float up = saturate(geomN.y);
				float3 n = normalize(lerp(geomN, normalize(bump), up));
				half3 v = GetWorldSpaceNormalizeViewDir(positionWS);

				// ---- Deep cracks: the crack mask again, rotated, scaled and seen deeper in (parallax) ----
				float3 viewOS = TransformWorldToObjectDir(v);
				float2 parallax = viewOS.xz / max(viewOS.y, 0.3);
				float2 deepUV = (i.uv - parallax * _Depth) * _DeepScale;
				deepUV = float2(deepUV.x * 0.6216 - deepUV.y * 0.7833, dot(deepUV, float2(0.7833, 0.6216))) + float2(0.37, 0.61);
				half deep = up * SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, deepUV).a * (1.0h - frost);

				half gloss = lerp(_Gloss, _FrostGloss, frost);

				// ---- Light: baked cave light from the vertex colour, plus lamps ----
				half3 cave = i.color.rgb + _Lift;
				cave = lerp(cave, dot(cave, half3(0.299h, 0.587h, 0.114h)).xxx, _Cold);

				half specPower = exp2(gloss * 10.0h + 1.0h);
				float specNorm = (specPower + 8.0) * 0.02;
				half3 lampDiffuse = 0;
				half3 lampSpec = 0;
				GILLA_ADDITIONAL_LIGHTS_BEGIN(positionWS, i.positionCS, half4(1, 1, 1, 1))
					half3 radiance = light.color * (light.distanceAttenuation * light.shadowAttenuation);
					lampDiffuse += radiance * saturate(dot(n, light.direction) * 0.7 + 0.3);   // wrapped
					float nh = saturate(dot(n, SafeNormalize(light.direction + float3(v))));
					lampSpec += radiance * (pow(nh, specPower) * specNorm + pow(nh, 12.0) * _LampSheen);
				GILLA_ADDITIONAL_LIGHTS_END
				half3 lighting = cave + lampDiffuse * _LampTake;

				half3 albedo = ice.rgb * _BaseColor.rgb;
				half3 body = lerp(albedo, _Deep.rgb, deep * 0.5h) * lighting + ice.rgb * ice.a * _CrackGlow;
				// How solid the ice is: clear ice lets the water show, frost and deep cracks are opaque.
				half solid = saturate(deep * 0.3h + lerp(_Clear, 1.0h, frost));

				// ---- Reflection ----
				half nv = saturate(dot(n, v));
				half fresnel = Pow4(1.0h - nv) * (1.0h - nv);
				half3 reflectDir = reflect(-v, n);
				half3 env = GlossyEnvironmentReflection(reflectDir, positionWS, 1.0h - gloss, 1.0h, GetNormalizedScreenSpaceUV(i.positionCS));
				half reflectAmount = saturate(lerp(_ReflectBase, 1.0h, fresnel)) * (1.0h - frost * 0.65h);
				half3 shine = lampSpec * ((1.0h - frost * 0.6h) * _LampShine);

				// Composite as premultiplied, then divide back out for SrcAlpha / OneMinusSrcAlpha blending.
				half3 col = body * solid * (1.0h - reflectAmount) + env * _Reflect * reflectAmount + shine;
				half alpha = saturate(solid * (1.0h - reflectAmount) + reflectAmount + dot(shine, half3(0.3h, 0.59h, 0.11h)));
				col /= max(alpha, 0.001h);
				col = MixFog(col, i.fogFactor);
				return half4(col, alpha);
			}
			ENDHLSL
		}
	}
	FallBack Off
}
