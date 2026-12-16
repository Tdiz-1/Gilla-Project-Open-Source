// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

Shader "Gilla/ApeWounded" {
	Properties {
		[MainTexture] _BaseMap ("Fur Texture (UV-mapped skin, as Gilla/ApeFur)", 2D) = "white" {}
		[MainColor] _BaseColor ("Tint", Color) = (1,1,1,1)
		_Smoothness ("Smoothness", Range(0, 1)) = 0.08
		[Header(Outline)] _OutlineColor ("Outline Colour", Vector) = (1,1,1,1)
		_EdgeWidth ("Outline Width", Range(0.001, 0.7)) = 0.25
		_RimSide ("Outline Side, as you see it (x right, y up)", Vector) = (1,0.3,0,0)
		_RimReach ("How Far Round It Reaches (higher = less of the outline)", Range(-0.9, 0.9)) = 0.15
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
		_RipOn ("Ripped In Two (GillaRip: its second UVs say how far from the tear)", Float) = 0
		[Header(Saw Cuts)] _Kerf0C ("Saw Cut: Middle (rest pose), Half Length (0 = right across)", Vector) = (0,0,0,0)
		_Kerf0N ("Saw Cut: Blade's Normal, Half Width (0 = a blade's)", Vector) = (1,0,0,0)
		_Kerf0D ("Saw Cut: Way In, Half Depth (0 = no cut)", Vector) = (0,0,1,0)
		_Kerf1C ("Saw Cut: Middle (rest pose), Half Length (0 = right across)", Vector) = (0,0,0,0)
		_Kerf1N ("Saw Cut: Blade's Normal, Half Width (0 = a blade's)", Vector) = (1,0,0,0)
		_Kerf1D ("Saw Cut: Way In, Half Depth (0 = no cut)", Vector) = (0,0,1,0)
		[HideInInspector] _StainMap ("What's Landed On It (GillaStains)", 2D) = "black" {}
	}

	SubShader {
		Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }

		HLSLINCLUDE
		#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
		CBUFFER_START(UnityPerMaterial)
			float4 _BaseMap_ST;
			half4 _BaseColor;
			half _Smoothness;
			half4 _OutlineColor;
			half _EdgeWidth;
			float4 _RimSide;
			half _RimReach;
			float _FleshScale;
			float4 _Wound0, _Wound1, _Wound2, _Wound3, _Wound4, _Wound5;
			float4 _Axis0, _Axis1, _Axis2, _Axis3, _Axis4, _Axis5;
			float4 _Side0, _Side1, _Side2, _Side3, _Side4, _Side5;
			float4 _Spot00, _Spot01, _Spot02, _Spot10, _Spot11, _Spot12;
			float4 _Spot20, _Spot21, _Spot22, _Spot30, _Spot31, _Spot32;
			float4 _Spot40, _Spot41, _Spot42, _Spot50, _Spot51, _Spot52;
			half _RipOn;
			float4 _StainMap_ST;
			float4 _Kerf0C, _Kerf0N, _Kerf0D;
			float4 _Kerf1C, _Kerf1N, _Kerf1D;
		CBUFFER_END
		TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
		TEXTURE2D(_FleshMap);
		TEXTURE2D(_WoundNoise);
		TEXTURE2D(_StainMap); SAMPLER(sampler_StainMap);
		#include "GillaCore.hlsl"

		// The fur is the same UV-unwrapped ape skin Gilla/ApeFur draws, so it follows the mesh UVs.
		half3 FurAlbedo(float2 uv)
		{
			return SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).rgb * _BaseColor.rgb;
		}

		// ---- Saw cuts (GillaWounds kerfs; RobotSaw / GillaSaw bite a slot into the body) ----
		// Two slots, each a box in the same rest-pose space as the wounds:
		//   _KerfNC  xyz = the box's middle,            w = half its length along the cut (0 = right across)
		//   _KerfNN  xyz = the blade's normal,           w = half the slot's width (0 = a saw blade's, 3 mm)
		//   _KerfND  xyz = the way the saw goes in,      w = half the depth sawn so far (0 = slot unused)
		// Inside the box the skin is cut away (the saw's flesh walls fill the slot); round it the
		// skin turns to raw flesh with a bloody rim. Same cut in the shadow and depth passes.
		float KerfBox(float3 p, float4 c, float4 n, float4 d)
		{
			float3 nn = n.xyz * rsqrt(max(dot(n.xyz, n.xyz), 1e-8));
			float3 dd = d.xyz - nn * dot(d.xyz, nn);
			dd *= rsqrt(max(dot(dd, dd), 1e-8));
			float3 ll = cross(nn, dd);
			float3 q = p - c.xyz;
			float3 extent = float3(n.w > 0.0 ? n.w : 0.003, d.w, c.w > 0.0 ? c.w : 1e4);
			float3 a = abs(float3(dot(q, nn), dot(q, dd), dot(q, ll))) - extent;
			return max(a.x, max(a.y, a.z));   // < 0 inside, else roughly metres outside
		}

		// Distance to the nearest saw cut (1e4 with none). Each slot is skipped while unused.
		float KerfDistance(float3 p)
		{
			float k = 1e4;
			UNITY_BRANCH if (_Kerf0D.w > 0.0) k = min(k, KerfBox(p, _Kerf0C, _Kerf0N, _Kerf0D));
			UNITY_BRANCH if (_Kerf1D.w > 0.0) k = min(k, KerfBox(p, _Kerf1C, _Kerf1N, _Kerf1D));
			return k;
		}

		// Utility passes with the cut: like GillaCore's, but they carry the rest pose (UV2 / UV3,
		// as the forward pass) because the cuts are placed in it.
		struct KerfUtilAttributes
		{
			float4 positionOS : POSITION;
			float3 normalOS   : NORMAL;
			float3 restNormal : TEXCOORD2;
			float3 restPos    : TEXCOORD3;
			UNITY_VERTEX_INPUT_INSTANCE_ID
		};

		struct KerfUtilVaryings
		{
			float4 positionCS : SV_POSITION;
			float3 restPos    : TEXCOORD0;
			UNITY_VERTEX_INPUT_INSTANCE_ID
			UNITY_VERTEX_OUTPUT_STEREO
		};

		struct KerfDepthNormalsVaryings
		{
			float4 positionCS : SV_POSITION;
			float3 restPos    : TEXCOORD0;
			half3  normalWS   : TEXCOORD1;
			UNITY_VERTEX_INPUT_INSTANCE_ID
			UNITY_VERTEX_OUTPUT_STEREO
		};

		float3 KerfRestPos(KerfUtilAttributes i)
		{
			return dot(i.restNormal, i.restNormal) > 0.01 ? i.restPos : i.positionOS.xyz;
		}

		KerfUtilVaryings KerfShadowVert(KerfUtilAttributes i)
		{
			KerfUtilVaryings o = (KerfUtilVaryings)0;
			UNITY_SETUP_INSTANCE_ID(i);
			UNITY_TRANSFER_INSTANCE_ID(i, o);
			UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
			float3 positionWS = TransformObjectToWorld(i.positionOS.xyz);
			float3 normalWS = TransformObjectToWorldNormal(i.normalOS);
		#if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
			float3 lightDirectionWS = normalize(_LightPosition - positionWS);
		#else
			float3 lightDirectionWS = _LightDirection;
		#endif
			o.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS)));
			o.restPos = KerfRestPos(i);
			return o;
		}

		half4 KerfShadowFrag(KerfUtilVaryings i) : SV_Target
		{
			UNITY_SETUP_INSTANCE_ID(i);
			UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
			clip(KerfDistance(i.restPos));
			return 0;
		}

		KerfUtilVaryings KerfDepthVert(KerfUtilAttributes i)
		{
			KerfUtilVaryings o = (KerfUtilVaryings)0;
			UNITY_SETUP_INSTANCE_ID(i);
			UNITY_TRANSFER_INSTANCE_ID(i, o);
			UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
			o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
			o.restPos = KerfRestPos(i);
			return o;
		}

		half KerfDepthFrag(KerfUtilVaryings i) : SV_Target
		{
			UNITY_SETUP_INSTANCE_ID(i);
			UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
			clip(KerfDistance(i.restPos));
			return i.positionCS.z;
		}

		KerfDepthNormalsVaryings KerfDepthNormalsVert(KerfUtilAttributes i)
		{
			KerfDepthNormalsVaryings o = (KerfDepthNormalsVaryings)0;
			UNITY_SETUP_INSTANCE_ID(i);
			UNITY_TRANSFER_INSTANCE_ID(i, o);
			UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
			o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
			o.normalWS = TransformObjectToWorldNormal(i.normalOS);
			o.restPos = KerfRestPos(i);
			return o;
		}

		half4 KerfDepthNormalsFrag(KerfDepthNormalsVaryings i) : SV_Target
		{
			UNITY_SETUP_INSTANCE_ID(i);
			UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
			clip(KerfDistance(i.restPos));
			float3 n = NormalizeNormalPerPixel(i.normalWS);
		#if defined(_GBUFFER_NORMALS_OCT)
			float2 oct = PackNormalOctQuadEncode(n);
			return half4(PackFloat2To888(saturate(oct * 0.5 + 0.5)), 0.0);
		#else
			return half4(n, 0.0);
		#endif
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
				float2 uv1 : TEXCOORD1;        // GillaRip: x = how far from the tear (also the lightmap UV when baked)
				float3 restNormal : TEXCOORD2; // GillaWounds / GillaRip: rest-pose normal
				float3 restPos : TEXCOORD3;    // ... and rest-pose position, the space the wounds are given in
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};
			struct Varyings {
				float4 positionCS : SV_POSITION;
				float4 uv : TEXCOORD0;          // xy = fur, zw = stains
				float4 positionWSRip : TEXCOORD1; // xyz = world position, w = distance from the tear
				half4 normalWSFog : TEXCOORD2;  // xyz = world normal, w = fog
				float3 restPos : TEXCOORD3;
				half3 restNormal : TEXCOORD4;
				GILLA_GI_VARYINGS(5)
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
				o.positionWSRip = float4(p.positionWS, v.uv1.x);
				half3 normalWS = TransformObjectToWorldNormal(v.normalOS);
				o.normalWSFog = half4(normalWS, ComputeFogFactor(p.positionCS.z));
				o.uv.xy = TRANSFORM_TEX(v.uv, _BaseMap);
				o.uv.zw = TRANSFORM_TEX(v.uv, _StainMap);
				// Wounds are placed in the mesh's rest pose (GillaWounds works them out from the bind
				// poses), and the wounded meshes carry that pose in UV2/UV3 so the wounds don't slide
				// while the body bends. A mesh without them falls back to its own object space.
				bool carried = dot(v.restNormal, v.restNormal) > 0.01;
				o.restPos = carried ? v.restPos : v.positionOS.xyz;
				o.restNormal = carried ? v.restNormal : v.normalOS;
				GILLA_TRANSFER_GI(v.uv1, normalWS, o)
				return o;
			}

			float WoundMask(float3 pos, float4 w, float4 a, float4 s, float noiseTerm) {
				float3 d = pos - w.xyz;
				float3 ax = normalize(a.xyz + 1e-5);
				float along = dot(d, ax);
				float3 perp = d - ax * along;
				float3 sd = normalize(s.xyz - ax * dot(s.xyz, ax) + 1e-5);
				float sc = dot(perp, sd);
				float3 rest = perp - sd * sc;
				float r = w.w;
				float depthLen = max(a.w, 0.01) * r;
				float e = sc / (r * (1.0 + max(s.w, 0.0)));
				float dist = sqrt(e * e + dot(rest, rest) / (r * r) + (along * along) / (depthLen * depthLen));
				return saturate((1.0 - dist + noiseTerm) * 8.0);
			}

			float SpotMask(float3 pos, float4 sp, float noiseTerm) {
				float dist = length(pos - sp.xyz) / max(sp.w, 1e-6);
				return sp.w > 0.0 ? saturate((1.0 - dist + noiseTerm) * 6.0) : 0.0;
			}

			// Flesh photo and edge noise, projected from the rest pose (both tile). Repeat is forced.
			half3 FleshTri(float3 pos, half3 w) {
				float3 p = pos * _FleshScale;
				return SAMPLE_TEXTURE2D(_FleshMap, sampler_gilla_trilinear_repeat, p.zy).rgb * w.x
				     + SAMPLE_TEXTURE2D(_FleshMap, sampler_gilla_trilinear_repeat, p.xz).rgb * w.y
				     + SAMPLE_TEXTURE2D(_FleshMap, sampler_gilla_trilinear_repeat, p.xy).rgb * w.z;
			}
			half NoiseTri(float3 pos, half3 w) {
				float3 p = pos * (_FleshScale * 0.5);
				return SAMPLE_TEXTURE2D(_WoundNoise, sampler_gilla_trilinear_repeat, p.zy).r * w.x
				     + SAMPLE_TEXTURE2D(_WoundNoise, sampler_gilla_trilinear_repeat, p.xz).r * w.y
				     + SAMPLE_TEXTURE2D(_WoundNoise, sampler_gilla_trilinear_repeat, p.xy).r * w.z;
			}

			half4 frag(Varyings i) : SV_Target {
				UNITY_SETUP_INSTANCE_ID(i);
				UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
				float3 positionWS = i.positionWSRip.xyz;
				half3 n = normalize(i.normalWSFog.xyz);
				half3 v = GetWorldSpaceNormalizeViewDir(positionWS);

				half3 fur = FurAlbedo(i.uv.xy);

				float3 po = i.restPos;
				half3 bw = abs(i.restNormal);           // weights are ratios: no normalize needed
				bw /= bw.x + bw.y + bw.z + 1e-4h;
				half noise = NoiseTri(po, bw);

				// Wounds: each block is skipped (uniform branch) while that slot is empty.
				float woundNoise = (noise - 0.5) * 0.5;
				float wound = 0;
				#define GILLA_WOUND(k) UNITY_BRANCH if (_Wound##k.w > 0.0) wound = max(wound, WoundMask(po, _Wound##k, _Axis##k, _Side##k, woundNoise));
				GILLA_WOUND(0) GILLA_WOUND(1) GILLA_WOUND(2) GILLA_WOUND(3) GILLA_WOUND(4) GILLA_WOUND(5)
				#undef GILLA_WOUND

				float spotNoise = (noise - 0.5) * 0.6;
				float spot = 0;
				#define GILLA_SPOTS(k) UNITY_BRANCH if (max(_Spot##k##0.w, max(_Spot##k##1.w, _Spot##k##2.w)) > 0.0) { \
					spot = max(spot, SpotMask(po, _Spot##k##0, spotNoise)); \
					spot = max(spot, SpotMask(po, _Spot##k##1, spotNoise)); \
					spot = max(spot, SpotMask(po, _Spot##k##2, spotNoise)); }
				GILLA_SPOTS(0) GILLA_SPOTS(1) GILLA_SPOTS(2) GILLA_SPOTS(3) GILLA_SPOTS(4) GILLA_SPOTS(5)
				#undef GILLA_SPOTS

				// Rip: second UV x = distance from tear
				float rip = _RipOn > 0.5h ? saturate((0.05 - i.positionWSRip.w + (noise - 0.5) * 0.04) * 40.0) : 0.0;

				// Saw cuts: the slot itself is open, its lips raw (~1 cm) inside a bloody rim (~3 cm).
				float kerf = KerfDistance(po);
				clip(kerf);
				float kerfLip = saturate(1.0 - kerf / (0.012 + (noise - 0.5) * 0.008));
				spot = max(spot, saturate(1.0 - kerf / (0.03 + (noise - 0.5) * 0.02)));

				half woundH = half(max(max(wound, rip), kerfLip));
				half spotH = half(spot);

				half3 flesh = GillaRawMeat(FleshTri(po, bw));   // dark red, not the photo's salmon
				half3 albedo = fur;
				albedo = lerp(albedo, flesh * 0.45h, spotH * 0.7h);
				albedo = lerp(albedo, flesh, woundH);

				half smooth = lerp(_Smoothness, 0.6h, woundH);
				GillaStainOver(SAMPLE_TEXTURE2D(_StainMap, sampler_StainMap, i.uv.zw).rgb, albedo, smooth);

				// Lit exactly as Gilla/ApeFur, so an ape doesn't change when it swaps to this material.
				GillaGI gi = GillaSurfaceGI(GILLA_GI_UV(i), positionWS, n, i.positionCS);
				half3 col = albedo * gi.bakedGI * gi.ambientOcclusion;
				col += GillaShadeLight(gi.mainLight, n, v, albedo, smooth) * gi.directOcclusion;
				GILLA_ADDITIONAL_LIGHTS_BEGIN(positionWS, i.positionCS, gi.shadowMask)
					col += GillaShadeLight(light, n, v, albedo, smooth);
				GILLA_ADDITIONAL_LIGHTS_END

				// Screen-side rim outline (as Gilla/ApeFur), not over the wounds
				half3 nVS = mul((float3x3)UNITY_MATRIX_V, float3(n));
				half fres = 1.0h - saturate(dot(n, v));
				half edge = smoothstep(1.0h - _EdgeWidth, 1.0h - _EdgeWidth + 0.05h, fres);
				half2 side = _RimSide.xy;
				side = dot(side, side) > 1e-5h ? normalize(side) : half2(0, 1);
				half2 nxy = nVS.xy;
				nxy = dot(nxy, nxy) > 1e-5h ? normalize(nxy) : half2(0, 0);
				half facing = smoothstep(_RimReach - 0.05h, _RimReach + 0.05h, dot(nxy, side));
				col = lerp(col, _OutlineColor.rgb, edge * facing * _OutlineColor.a * (1.0h - woundH));

				col = MixFog(col, i.normalWSFog.w);
				return half4(col, 1);
			}
			ENDHLSL
		}

		Pass {
			Name "ShadowCaster"
			Tags { "LightMode"="ShadowCaster" }
			ZWrite On ZTest LEqual ColorMask 0 Cull Back
			HLSLPROGRAM
			#pragma vertex KerfShadowVert
			#pragma fragment KerfShadowFrag
			#pragma multi_compile_instancing
			#pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
			ENDHLSL
		}

		Pass {
			Name "DepthOnly"
			Tags { "LightMode"="DepthOnly" }
			ZWrite On ColorMask R Cull Back
			HLSLPROGRAM
			#pragma vertex KerfDepthVert
			#pragma fragment KerfDepthFrag
			#pragma multi_compile_instancing
			ENDHLSL
		}

		Pass {
			Name "DepthNormals"
			Tags { "LightMode"="DepthNormals" }
			ZWrite On Cull Back
			HLSLPROGRAM
			#pragma vertex KerfDepthNormalsVert
			#pragma fragment KerfDepthNormalsFrag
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
			half4 frag(GillaMetaVaryings i) : SV_Target {
				return GillaMetaOutput(i, FurAlbedo(i.uv), 0);
			}
			ENDHLSL
		}
	}
	FallBack Off
}
