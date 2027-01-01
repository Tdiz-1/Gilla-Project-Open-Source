// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Gilla/MonsterWounded: a monster's skin (URP Lit-style PBR) that MonsterWounds / GillaWounds cut
// realtime wounds into: holes (the body's inside shows through them, dimly lit raw flesh), raw
// lips, bruise rings and blotches round them, and arms hidden past their cut once they're off.
// Rebuilt from the shipped build's compiled programs. The wounds are in GillaWoundsCommon.hlsl.
Shader "Gilla/MonsterWounded" {
	Properties {
		[MainTexture] _BaseMap ("Albedo", 2D) = "white" {}
		[MainColor] _BaseColor ("Tint", Color) = (1,1,1,1)
		_Smoothness ("Smoothness", Range(0, 1)) = 0.5
		_SmoothFromAlpha ("Smoothness From the Albedo's Alpha", Float) = 0
		_Metallic ("Metallic", Range(0, 1)) = 0
		[NoScaleOffset] _BumpMap ("Normal Map", 2D) = "bump" {}
		_BumpScale ("Normal Scale", Float) = 1
		_UseBump ("Has a Normal Map", Float) = 0
		[NoScaleOffset] _EmissionMap ("Glow", 2D) = "white" {}
		[HDR] _EmissionColor ("Glow Colour", Color) = (0,0,0,1)
		[Header(Wounds)] [NoScaleOffset] _FleshMap ("Raw Flesh Photo", 2D) = "red" {}
		_FleshScale ("Flesh Repeats (per unit of the body)", Float) = 5
		[NoScaleOffset] _WoundNoise ("What Roughens the Edges", 2D) = "gray" {}
		_Wound0 ("Wound", Vector) = (0,0,0,0)
		_Wound1 ("Wound", Vector) = (0,0,0,0)
		_Wound2 ("Wound", Vector) = (0,0,0,0)
		_Wound3 ("Wound", Vector) = (0,0,0,0)
		_Wound4 ("Wound", Vector) = (0,0,0,0)
		_Wound5 ("Wound", Vector) = (0,0,0,0)
		_Axis0 ("Way In, Length", Vector) = (0,0,1,1)
		_Axis1 ("Way In, Length", Vector) = (0,0,1,1)
		_Axis2 ("Way In, Length", Vector) = (0,0,1,1)
		_Axis3 ("Way In, Length", Vector) = (0,0,1,1)
		_Axis4 ("Way In, Length", Vector) = (0,0,1,1)
		_Axis5 ("Way In, Length", Vector) = (0,0,1,1)
		_Side0 ("Round From, Shape", Vector) = (1,0,0,0)
		_Side1 ("Round From, Shape", Vector) = (1,0,0,0)
		_Side2 ("Round From, Shape", Vector) = (1,0,0,0)
		_Side3 ("Round From, Shape", Vector) = (1,0,0,0)
		_Side4 ("Round From, Shape", Vector) = (1,0,0,0)
		_Side5 ("Round From, Shape", Vector) = (1,0,0,0)
		_Spot00 ("Blotch: Where, How Big", Vector) = (0,0,0,0)
		_Spot01 ("Blotch: Where, How Big", Vector) = (0,0,0,0)
		_Spot02 ("Blotch: Where, How Big", Vector) = (0,0,0,0)
		_Spot10 ("Blotch: Where, How Big", Vector) = (0,0,0,0)
		_Spot11 ("Blotch: Where, How Big", Vector) = (0,0,0,0)
		_Spot12 ("Blotch: Where, How Big", Vector) = (0,0,0,0)
		_Spot20 ("Blotch: Where, How Big", Vector) = (0,0,0,0)
		_Spot21 ("Blotch: Where, How Big", Vector) = (0,0,0,0)
		_Spot22 ("Blotch: Where, How Big", Vector) = (0,0,0,0)
		_Spot30 ("Blotch: Where, How Big", Vector) = (0,0,0,0)
		_Spot31 ("Blotch: Where, How Big", Vector) = (0,0,0,0)
		_Spot32 ("Blotch: Where, How Big", Vector) = (0,0,0,0)
		_Spot40 ("Blotch: Where, How Big", Vector) = (0,0,0,0)
		_Spot41 ("Blotch: Where, How Big", Vector) = (0,0,0,0)
		_Spot42 ("Blotch: Where, How Big", Vector) = (0,0,0,0)
		_Spot50 ("Blotch: Where, How Big", Vector) = (0,0,0,0)
		_Spot51 ("Blotch: Where, How Big", Vector) = (0,0,0,0)
		_Spot52 ("Blotch: Where, How Big", Vector) = (0,0,0,0)
		_OffL ("Left Arm Off", Float) = 0
		_OffR ("Right Arm Off", Float) = 0
	}

	SubShader {
		Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

		HLSLINCLUDE
		#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
		CBUFFER_START(UnityPerMaterial)
			float4 _BaseMap_ST;
			half4 _BaseColor;
			half _Smoothness;
			half _SmoothFromAlpha;
			half _Metallic;
			half _BumpScale;
			half _UseBump;
			half4 _EmissionColor;
			float _FleshScale;
			float4 _Wound0, _Wound1, _Wound2, _Wound3, _Wound4, _Wound5;
			float4 _Axis0, _Axis1, _Axis2, _Axis3, _Axis4, _Axis5;
			float4 _Side0, _Side1, _Side2, _Side3, _Side4, _Side5;
			float4 _Spot00, _Spot01, _Spot02, _Spot10, _Spot11, _Spot12;
			float4 _Spot20, _Spot21, _Spot22, _Spot30, _Spot31, _Spot32;
			float4 _Spot40, _Spot41, _Spot42, _Spot50, _Spot51, _Spot52;
			float _OffL;
			float _OffR;
		CBUFFER_END
		TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
		TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
		TEXTURE2D(_EmissionMap); SAMPLER(sampler_EmissionMap);
		TEXTURE2D(_FleshMap); SAMPLER(sampler_FleshMap);
		TEXTURE2D(_WoundNoise); SAMPLER(sampler_WoundNoise);

		// A torn-off arm is hidden past its cut: the mesh's UV1.x says how far past the left arm's
		// cut a vertex is (> 0 = gone once _OffL is set), UV1.y the right's.
		float ArmOff(float2 uv1)
		{
			return max(uv1.x * _OffL, uv1.y * _OffR);
		}
		ENDHLSL

		Pass {
			Name "ForwardLit"
			Tags { "LightMode"="UniversalForward" }
			ZWrite On ZTest LEqual Cull Off   // two-sided: the body's inside shows through the holes

			HLSLPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
			#pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
			#pragma multi_compile_fragment _ _SHADOWS_SOFT
			#pragma multi_compile _ _CLUSTER_LIGHT_LOOP
			#pragma multi_compile_fog
			#pragma multi_compile_instancing

			#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
			#include "GillaWoundsCommon.hlsl"

			struct Attributes {
				float4 positionOS : POSITION;
				float3 normalOS : NORMAL;
				float4 tangentOS : TANGENT;
				float2 uv : TEXCOORD0;
				float2 armUV : TEXCOORD1;      // how far past each arm's cut (see ArmOff)
				float3 restNormal : TEXCOORD2; // MonsterWounds: rest-pose normal ...
				float3 restPos : TEXCOORD3;    // ... and position, the space the wounds are placed in
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};

			struct Varyings {
				float4 positionCS : SV_POSITION;
				float2 uv : TEXCOORD0;
				float3 positionWS : TEXCOORD1;
				float3 normalWS : TEXCOORD2;
				float fogFactor : TEXCOORD3;
				float4 shadowCoord : TEXCOORD4;
				half3 vertexSH : TEXCOORD5;
				float3 restPos : TEXCOORD6;
				float3 restNormal : TEXCOORD7;
				float2 woundInfo : TEXCOORD8;  // x = past an arm's cut (> 0 hidden), y = GillaWoundNearness
				float4 tangentWS : TEXCOORD9;  // xyz = tangent, w = bitangent sign
			#if defined(_ADDITIONAL_LIGHTS_VERTEX)
				half3 vertexLight : TEXCOORD10;
			#endif
				UNITY_VERTEX_INPUT_INSTANCE_ID
				UNITY_VERTEX_OUTPUT_STEREO
			};

			Varyings vert(Attributes v) {
				Varyings o = (Varyings)0;
				UNITY_SETUP_INSTANCE_ID(v);
				UNITY_TRANSFER_INSTANCE_ID(v, o);
				UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
				VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
				VertexNormalInputs n = GetVertexNormalInputs(v.normalOS, v.tangentOS);
				o.positionCS = p.positionCS;
				o.positionWS = p.positionWS;
				o.normalWS = n.normalWS;
				o.tangentWS = float4(n.tangentWS, v.tangentOS.w * GetOddNegativeScale());
				o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
				o.fogFactor = ComputeFogFactor(p.positionCS.z);
				o.shadowCoord = GetShadowCoord(p);     // per vertex, cascades included
				o.vertexSH = SampleSH(n.normalWS);     // the ambient probe per vertex
			#if defined(_ADDITIONAL_LIGHTS_VERTEX)
				o.vertexLight = VertexLighting(p.positionWS, n.normalWS);
			#endif
				o.restPos = v.restPos;
				o.restNormal = v.restNormal;
				o.woundInfo = float2(ArmOff(v.armUV), GillaWoundNearness(v.restPos));
				return o;
			}

			half4 frag(Varyings i, FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC) : SV_Target {
				UNITY_SETUP_INSTANCE_ID(i);
				UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
				clip(-i.woundInfo.x);   // past a torn-off arm's cut

				half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
				half3 albedo = tex.rgb * _BaseColor.rgb;
				half3 viewDir = GetWorldSpaceNormalizeViewDir(i.positionWS);
				float3 geomNormal = NormalizeNormalPerPixel(i.normalWS);
				// Outside = the skin seen from outside. Back faces turned well towards the camera
				// count too; the rest are the body's inside, seen through a hole.
				bool outside = IS_FRONT_VFACE(facing, true, false) || dot(geomNormal, viewDir) > 0.25;
				half3 normalWS = outside ? geomNormal : -geomNormal;

				float3 rest = i.restPos;
				GillaRestDerivs rd = GillaGetRestDerivs(rest);
				bool hasRest = GillaHasRestPose(rest);

				float hole;
				half blotch;
				GillaWounds(rest, hasRest, i.woundInfo.y, outside, hole, blotch);
				clip(hole - 1.0);   // the holes themselves

				// The inside, seen through a hole: dark raw flesh lit by the probe alone.
				UNITY_BRANCH if (!outside)
				{
					half3 inside = hasRest ? GillaFlesh(rest, rd) * 0.15h : albedo * 0.25h;
					return half4(MixFog(inside * SampleSH(normalWS), i.fogFactor), 1.0h);
				}

				half smoothness = _Smoothness * lerp(1.0h, tex.a, _SmoothFromAlpha);
				UNITY_BRANCH if (hasRest)
				{
					GillaWoundBruise(rest, (half3)i.restNormal, rd, blotch, albedo, smoothness);
					half lip = GillaWoundLip(hole);
					UNITY_BRANCH if (lip > 0.0h)
					{
						albedo = lerp(albedo, GillaFlesh(rest, rd) * 0.4h, lip);
						smoothness *= 1.0h - lip;
					}
					albedo *= GillaWoundShade(hole);
				}

				// Normal map and glow are read in branches, so their uv derivatives are taken here.
				float2 uvDx = ddx(i.uv), uvDy = ddy(i.uv);
				half3 n = normalWS;
				UNITY_BRANCH if (_UseBump > 0.5h)
				{
					half3 nTS = UnpackNormalScale(SAMPLE_TEXTURE2D_GRAD(_BumpMap, sampler_BumpMap, i.uv, uvDx, uvDy), _BumpScale);
					float3 bitangent = i.tangentWS.w * cross(normalWS, i.tangentWS.xyz);
					n = NormalizeNormalPerPixel(TransformTangentToWorld(nTS, half3x3(i.tangentWS.xyz, bitangent, normalWS)));
				}
				half3 emission = 0;
				UNITY_BRANCH if (_EmissionColor.r + _EmissionColor.g + _EmissionColor.b > 0.0h)
					emission = SAMPLE_TEXTURE2D_GRAD(_EmissionMap, sampler_EmissionMap, i.uv, uvDx, uvDy).rgb * _EmissionColor.rgb;

				InputData inputData = (InputData)0;
				inputData.positionWS = i.positionWS;
				inputData.positionCS = i.positionCS;
				inputData.normalWS = n;
				inputData.viewDirectionWS = viewDir;
				inputData.shadowCoord = i.shadowCoord;
				inputData.fogCoord = i.fogFactor;
			#if defined(_ADDITIONAL_LIGHTS_VERTEX)
				inputData.vertexLighting = i.vertexLight;
			#endif
				inputData.bakedGI = i.vertexSH;
				inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
				inputData.shadowMask = half4(1, 1, 1, 1);

				SurfaceData surface = (SurfaceData)0;
				surface.albedo = albedo;
				surface.metallic = _Metallic;
				surface.smoothness = smoothness;
				surface.normalTS = half3(0, 0, 1);
				surface.emission = emission;
				surface.occlusion = 1.0h;
				surface.alpha = 1.0h;

				// URP's own PBR (main light + shadow, per-object or clustered extra lights, probe SH,
				// the reflection probe), exactly what the build's forward pass compiles to.
				half4 col = UniversalFragmentPBR(inputData, surface);
				return half4(MixFog(col.rgb, i.fogFactor), 1.0h);
			}
			ENDHLSL
		}

		Pass {
			Name "ShadowCaster"
			Tags { "LightMode"="ShadowCaster" }
			ZWrite On ZTest LEqual ColorMask 0 Cull Back

			HLSLPROGRAM
			#pragma vertex ShadowVert
			#pragma fragment ShadowFrag
			#pragma multi_compile_instancing
			#pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
			#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

			float3 _LightDirection;
			float3 _LightPosition;

			struct Attributes {
				float4 positionOS : POSITION;
				float3 normalOS : NORMAL;
				float2 armUV : TEXCOORD1;
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};
			struct Varyings {
				float4 positionCS : SV_POSITION;
				float armOff : TEXCOORD0;
				UNITY_VERTEX_INPUT_INSTANCE_ID
				UNITY_VERTEX_OUTPUT_STEREO
			};

			// The holes don't cut the shadow (as in the build): only a torn-off arm is left out.
			Varyings ShadowVert(Attributes v) {
				Varyings o = (Varyings)0;
				UNITY_SETUP_INSTANCE_ID(v);
				UNITY_TRANSFER_INSTANCE_ID(v, o);
				UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
				float3 positionWS = TransformObjectToWorld(v.positionOS.xyz);
				float3 normalWS = TransformObjectToWorldNormal(v.normalOS);
			#if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
				float3 lightDirectionWS = normalize(_LightPosition - positionWS);
			#else
				float3 lightDirectionWS = _LightDirection;
			#endif
				o.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS)));
				o.armOff = ArmOff(v.armUV);
				return o;
			}

			half4 ShadowFrag(Varyings i) : SV_Target {
				UNITY_SETUP_INSTANCE_ID(i);
				UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
				clip(-i.armOff);
				return 0;
			}
			ENDHLSL
		}

		Pass {
			Name "DepthOnly"
			Tags { "LightMode"="DepthOnly" }
			ZWrite On ZTest LEqual ColorMask R Cull Back

			HLSLPROGRAM
			#pragma vertex DepthVert
			#pragma fragment DepthFrag
			#pragma multi_compile_instancing

			struct Attributes {
				float4 positionOS : POSITION;
				float2 armUV : TEXCOORD1;
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};
			struct Varyings {
				float4 positionCS : SV_POSITION;
				float armOff : TEXCOORD0;
				UNITY_VERTEX_INPUT_INSTANCE_ID
				UNITY_VERTEX_OUTPUT_STEREO
			};

			Varyings DepthVert(Attributes v) {
				Varyings o = (Varyings)0;
				UNITY_SETUP_INSTANCE_ID(v);
				UNITY_TRANSFER_INSTANCE_ID(v, o);
				UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
				o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
				o.armOff = ArmOff(v.armUV);
				return o;
			}

			half DepthFrag(Varyings i) : SV_Target {
				UNITY_SETUP_INSTANCE_ID(i);
				UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
				clip(-i.armOff);
				return 0;   // the build writes 0 here, not the depth
			}
			ENDHLSL
		}
	}
	FallBack Off
}
