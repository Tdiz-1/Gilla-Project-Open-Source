// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Weathered walls and floors made from one photo without it visibly repeating. The photo (and its
// normal map) is laid at _Tile metres per repeat (on the mesh uv) and shifted by a random amount that
// changes in soft world-space patches (3D value noise, about 4 m across); neighbouring shifts are
// blended where the photo's own brightness lets them meet unnoticed. _ShiftStep snaps the shifts so
// bricks / tiles stay on their grid. _DampMap, laid twice at different sizes and divided by its own
// average colour, darkens and stains it in large patches (_Damp). Lit with URP's standard PBR
// (non-metallic): main light + shadows, additional lights, light probes, reflection probe and fog.
// The shipped build has no lightmap variant (probes only), so neither does this.
Shader "Gilla/Weathered" {
	Properties {
		_BaseMap ("Photo", 2D) = "white" {}
		[NoScaleOffset] [Normal] _BumpMap ("Normal Map", 2D) = "bump" {}
		_BaseColor ("Tint", Color) = (1,1,1,1)
		_Tile ("Photo Size (m)", Float) = 4
		_ShiftStep ("Shifts in Steps Of (of the photo; 0 for any)", Float) = 0
		_DampMap ("Damp (soft patches)", 2D) = "grey" {}
		_DampSize ("Damp Patches' Size (m)", Float) = 13
		_Damp ("How Strong the Damp Is", Range(0, 1)) = 0
		_Smoothness ("Smoothness", Range(0, 1)) = 0
	}
	SubShader {
		Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

		HLSLINCLUDE
		#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
		CBUFFER_START(UnityPerMaterial)
			half4 _BaseColor;
			float _Tile;
			float _ShiftStep;
			float _DampSize;
			float _Damp;
			half _Smoothness;
		CBUFFER_END
		TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
		TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
		TEXTURE2D(_DampMap); SAMPLER(sampler_DampMap);
		#include "../../Shader/GillaCore.hlsl"
		ENDHLSL

		Pass {
			Name "ForwardLit"
			Tags { "LightMode"="UniversalForward" }
			Cull Back ZWrite On ZTest LEqual
			Blend One Zero

			HLSLPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
			#pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
			#pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
			#pragma multi_compile_fragment _ _SHADOWS_SOFT
			#pragma multi_compile _ _CLUSTER_LIGHT_LOOP
			#pragma multi_compile_fog
			#pragma multi_compile_instancing

			struct Attributes {
				float4 positionOS : POSITION;
				float3 normalOS : NORMAL;
				float4 tangentOS : TANGENT;
				float2 uv : TEXCOORD0;
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};
			struct Varyings {
				float4 positionCS : SV_POSITION;
				float2 uv : TEXCOORD0;
				float3 positionWS : TEXCOORD1;
				float3 normalWS : TEXCOORD2;
				float4 tangentWS : TEXCOORD3;   // w = bitangent sign
				half4 fogAndVertexLight : TEXCOORD4;   // x = fog factor, yzw = per-vertex additional lights
			#if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
				float4 shadowCoord : TEXCOORD5;
			#endif
				half3 vertexSH : TEXCOORD6;     // light probes, per vertex
				UNITY_VERTEX_INPUT_INSTANCE_ID
				UNITY_VERTEX_OUTPUT_STEREO
			};

			Varyings vert (Attributes v) {
				Varyings o = (Varyings)0;
				UNITY_SETUP_INSTANCE_ID(v);
				UNITY_TRANSFER_INSTANCE_ID(v, o);
				UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
				VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
				VertexNormalInputs nrm = GetVertexNormalInputs(v.normalOS, v.tangentOS);
				o.positionCS = p.positionCS;
				o.uv = v.uv;
				o.positionWS = p.positionWS;
				o.normalWS = nrm.normalWS;
				o.tangentWS = float4(nrm.tangentWS, v.tangentOS.w * GetOddNegativeScale());
				o.fogAndVertexLight = half4(ComputeFogFactor(p.positionCS.z), VertexLighting(p.positionWS, nrm.normalWS));
			#if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
				o.shadowCoord = GetShadowCoord(p);
			#endif
				o.vertexSH = SampleSH(nrm.normalWS);
				return o;
			}

			// Dave Hoskins' hashes (hash13 / hash12), as the build uses them.
			float Hash13(float3 p) {
				float3 p3 = frac(p * 0.1031);
				p3 += dot(p3, p3.zyx + 31.32);
				return frac((p3.x + p3.y) * p3.z);
			}
			float Hash12(float2 p) {
				float3 p3 = frac(p.xyx * 0.1031);
				p3 += dot(p3, p3.yzx + 33.33);
				return frac((p3.x + p3.y) * p3.z);
			}

			// Smooth 3D value noise, 0..1, one cell per unit.
			float ValueNoise3(float3 x) {
				float3 i = floor(x);
				float3 f = frac(x);
				float3 w = f * f * (3.0 - 2.0 * f);
				float n00 = lerp(Hash13(i),                    Hash13(i + float3(1, 0, 0)), w.x);
				float n10 = lerp(Hash13(i + float3(0, 1, 0)),  Hash13(i + float3(1, 1, 0)), w.x);
				float n01 = lerp(Hash13(i + float3(0, 0, 1)),  Hash13(i + float3(1, 0, 1)), w.x);
				float n11 = lerp(Hash13(i + float3(0, 1, 1)),  Hash13(i + float3(1, 1, 1)), w.x);
				return lerp(lerp(n00, n10, w.y), lerp(n01, n11, w.y), w.z);
			}

			// Where the photo is shifted to for one patch id (0..1 of the photo, snapped to _ShiftStep).
			float2 PhotoShift(float id) {
				float2 shift = frac(float2(Hash12(float2(id, 3.7)), Hash12(float2(7.1, id))) + 0.5);
				if (_ShiftStep > 0.0)
					shift = floor(shift / _ShiftStep) * _ShiftStep;
				return shift;
			}

			half4 frag (Varyings i) : SV_Target {
				UNITY_SETUP_INSTANCE_ID(i);
				UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

				// --- The photo, re-shifted patch by patch ---
				float2 uv = i.uv / _Tile;
				float2 dx = ddx(uv), dy = ddy(uv);   // gradients of the unshifted uv: no mip seams at the jumps
				float patches = ValueNoise3(i.positionWS * 0.25) * 4.0;
				float id = floor(patches);
				float2 uvA = uv + PhotoShift(id);
				float2 uvB = uv + PhotoShift(id + 1.0);
				half3 photoA = SAMPLE_TEXTURE2D_GRAD(_BaseMap, sampler_BaseMap, uvA, dx, dy).rgb;
				half3 photoB = SAMPLE_TEXTURE2D_GRAD(_BaseMap, sampler_BaseMap, uvB, dx, dy).rgb;
				// cross over from A to B, sooner where B is the brighter of the two
				float crossing = frac(patches) - dot(photoA - photoB, 1.0) * 0.15;
				half blend = smoothstep(0.3, 0.7, crossing);
				half3 normalA = UnpackNormal(SAMPLE_TEXTURE2D_GRAD(_BumpMap, sampler_BumpMap, uvA, dx, dy));
				half3 normalB = UnpackNormal(SAMPLE_TEXTURE2D_GRAD(_BumpMap, sampler_BumpMap, uvB, dx, dy));
				half3 normalTS = normalize(lerp(normalA, normalB, blend));

				// --- Damp: two layers of the damp map (one turned and smaller), each divided by the
				// map's average colour (its smallest mip) so 1 means "unchanged" ---
				half3 damp = 1.0h;
				if (_Damp > 0.0) {
					float2 dampUV = i.uv / _DampSize;
					float2 turned = float2(dot(i.uv, float2(0.7986, 0.6018)), dot(i.uv, float2(-0.6018, 0.7986)));
					float2 dampUV2 = turned / (_DampSize * 0.64) + float2(2.17, 1.31);
					half3 average = max(SAMPLE_TEXTURE2D_LOD(_DampMap, sampler_DampMap, float2(0.5, 0.5), 12).rgb, 0.05h);
					half3 d1 = SAMPLE_TEXTURE2D_GRAD(_DampMap, sampler_DampMap, dampUV, ddx(dampUV), ddy(dampUV)).rgb / average;
					half3 d2 = SAMPLE_TEXTURE2D_GRAD(_DampMap, sampler_DampMap, dampUV2, ddx(dampUV2), ddy(dampUV2)).rgb / average;
					damp = lerp(1.0h, d1 * d2, (half)_Damp);
				}
				half3 albedo = lerp(photoA, photoB, blend) * _BaseColor.rgb * damp;

				// --- URP PBR lighting ---
				float sgn = i.tangentWS.w;
				float3 bitangentWS = sgn * cross(i.normalWS, i.tangentWS.xyz);
				half3 normalWS = NormalizeNormalPerPixel(TransformTangentToWorld(normalTS, half3x3(i.tangentWS.xyz, bitangentWS, i.normalWS)));

				InputData inputData = (InputData)0;
				inputData.positionWS = i.positionWS;
				inputData.positionCS = i.positionCS;
				inputData.normalWS = normalWS;
				inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
			#if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
				inputData.shadowCoord = i.shadowCoord;
			#elif defined(MAIN_LIGHT_CALCULATE_SHADOWS)
				inputData.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
			#else
				inputData.shadowCoord = float4(0, 0, 0, 0);
			#endif
				inputData.fogCoord = i.fogAndVertexLight.x;
				inputData.vertexLighting = i.fogAndVertexLight.yzw;
				inputData.bakedGI = i.vertexSH;
				inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
				inputData.shadowMask = half4(1, 1, 1, 1);

				SurfaceData surface = (SurfaceData)0;
				surface.albedo = albedo;
				surface.metallic = 0.0h;
				surface.specular = half3(0.0h, 0.0h, 0.0h);
				surface.smoothness = _Smoothness;
				surface.normalTS = normalTS;
				surface.occlusion = 1.0h;
				surface.alpha = 1.0h;

				half4 col = UniversalFragmentPBR(inputData, surface);
				col.rgb = MixFog(col.rgb, inputData.fogCoord);
				return half4(col.rgb, 1);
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
			ZWrite On ZTest LEqual ColorMask R Cull Back
			HLSLPROGRAM
			#pragma vertex GillaDepthVert
			#pragma fragment GillaDepthFrag
			#pragma multi_compile_instancing
			ENDHLSL
		}
	}
	FallBack Off
}
