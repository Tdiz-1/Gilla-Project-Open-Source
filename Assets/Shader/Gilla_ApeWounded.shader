// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Gilla/ApeWounded: the ape's fur skin (Lambert lit, with Gilla/ApeFur's screen-side outline) once
// GillaWounds has started on it: bullet / blowout holes, saw cuts (kerfs), drill carving, the tear of
// a rip, all with raw lips and bruise rings, plus what has landed on the body (GillaStains: blood,
// yolk, egg white, water, snow) and, for a GillaWounds.CapCopy material, only the flesh caps of the
// joints that are open. Rebuilt from the shipped build's compiled programs. The wounds themselves
// are in GillaWoundsCommon.hlsl (shared with Gilla/MonsterWounded).
Shader "Gilla/ApeWounded" {
	Properties {
		[MainTexture] _BaseMap ("Fur Texture", 2D) = "white" {}
		[MainColor] _BaseColor ("Tint", Color) = (1,1,1,1)
		_FurColor ("Fur Colour, where the texture's alpha says fur (white: none)", Color) = (1,1,1,1)
		[HideInInspector] _FurMask ("Takes Fur Colour From The Texture's Alpha (1: a Skin_ part's copy)", Float) = 0
		_Smoothness ("Smoothness", Range(0, 1)) = 0.08
		[Header(Outline)] _OutlineColor ("Outline Colour", Color) = (1,1,1,1)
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
		[HideInInspector] _HolesShut ("Holes Shut (1: a chunk of a burst body, solid behind its skin: raw flesh where a hole was, not a hole)", Float) = 0
		_Kerf0C ("Saw Cut: Middle, Half Width (GillaWounds.Kerf)", Vector) = (0,0,0,0)
		_Kerf0N ("Saw Cut: Across Its Plane, Half Length", Vector) = (1,0,0,0)
		_Kerf0D ("Saw Cut: The Way the Saw Went In, Half Depth", Vector) = (0,0,1,0)
		_Kerf1C ("Saw Cut: Middle, Half Width", Vector) = (0,0,0,0)
		_Kerf1N ("Saw Cut: Across Its Plane, Half Length", Vector) = (1,0,0,0)
		_Kerf1D ("Saw Cut: The Way the Saw Went In, Half Depth", Vector) = (0,0,1,0)
		[HideInInspector] _CarveField ("Drill Carve: How Far From Where the Drill's Been (GillaWounds.Carve)", 3D) = "white" {}
		_CarveMin ("Drill Carve: The Box's Corner, Its Cubes' Size", Vector) = (0,0,0,0)
		_CarveSize ("Drill Carve: One Over the Box's Size, the Drill's Radius", Vector) = (0,0,0,0)
		[HideInInspector] _StainMap ("What's Landed On It (GillaStains)", 2D) = "black" {}
		[Header(Joint Caps)] _CapJoints ("The Flesh Caps At the Joints, Drawn Joint By Joint (GillaWounds.CapCopy)", Float) = 0
		_CapsOpen ("Which Joints Are Open (1 the neck, 2 the left shoulder, 4 the right)", Float) = 7
		_CapNeck ("The Neck's Joint, In the Body's Coordinates", Vector) = (10000,10000,10000,0)
		_CapL ("The Left Shoulder's", Vector) = (10000,10000,10000,0)
		_CapR ("The Right Shoulder's", Vector) = (10000,10000,10000,0)
		_InsideLight ("How Lit the Inside of the Body Is, Seen Through a Hole (its meat, as a face of it turned to you)", Range(0, 2)) = 1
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
			half _Smoothness;     // kept for the layout; the build's code never reads it (Lambert only)
			half4 _OutlineColor;
			half _EdgeWidth;
			half _RimReach;
			float4 _RimSide;
			float _FleshScale;
			float4 _Wound0, _Wound1, _Wound2, _Wound3, _Wound4, _Wound5;
			float4 _Axis0, _Axis1, _Axis2, _Axis3, _Axis4, _Axis5;
			float4 _Side0, _Side1, _Side2, _Side3, _Side4, _Side5;
			float4 _Spot00, _Spot01, _Spot02, _Spot10, _Spot11, _Spot12;
			float4 _Spot20, _Spot21, _Spot22, _Spot30, _Spot31, _Spot32;
			float4 _Spot40, _Spot41, _Spot42, _Spot50, _Spot51, _Spot52;
			float _RipOn;
			float _HolesShut;
			float4 _Kerf0C, _Kerf0N, _Kerf0D;
			float4 _Kerf1C, _Kerf1N, _Kerf1D;
			float4 _CarveMin;
			float4 _CarveSize;
			float _CapJoints;
			float _CapsOpen;
			float _InsideLight;
			float4 _CapNeck;
			float4 _CapL;
			float4 _CapR;
		CBUFFER_END
		TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
		TEXTURE2D(_FleshMap); SAMPLER(sampler_FleshMap);
		TEXTURE2D(_WoundNoise); SAMPLER(sampler_WoundNoise);
		TEXTURE2D(_StainMap); SAMPLER(sampler_StainMap);
		TEXTURE3D(_CarveField); SAMPLER(sampler_CarveField);
		// Global, set by GillaStains (Shader.SetGlobalTexture): the noise that breaks up stain edges.
		TEXTURE2D(_StainNoise); SAMPLER(sampler_StainNoise);

		// GillaWounds.CapCopy: a copy of the body drawing only the flesh caps at its joints. Each
		// vertex belongs to its nearest joint (rest pose); a joint whose bit in _CapsOpen is clear
		// (1 neck, 2 left shoulder, 4 right) is thrown off screen. Every pass does this.
		bool CapHidden(float3 restPos)
		{
			if (_CapJoints < 0.5 || dot(restPos, restPos) < 1e-7)
				return false;
			float dNeck = dot(restPos - _CapNeck.xyz, restPos - _CapNeck.xyz);
			float dL = dot(restPos - _CapL.xyz, restPos - _CapL.xyz);
			float dR = dot(restPos - _CapR.xyz, restPos - _CapR.xyz);
			float bit = (dR >= dNeck && dL >= dNeck) ? 1.0 : (dR >= dL ? 2.0 : 4.0);
			return fmod(floor(_CapsOpen / bit + 0.01) * 0.5, 1.0) < 0.25;   // that bit not set
		}

		float4 CapClip(float4 positionCS, float3 restPos)
		{
			return CapHidden(restPos) ? float4(2.0, 2.0, 2.0, 1.0) : positionCS;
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
			#pragma multi_compile_fog
			#pragma multi_compile_instancing

			#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
			#include "GillaWoundsCommon.hlsl"

			struct Attributes {
				float4 positionOS : POSITION;
				float3 normalOS : NORMAL;
				float2 uv : TEXCOORD0;
				float2 uv1 : TEXCOORD1;        // GillaRip: x = how far from the tear
				float3 restNormal : TEXCOORD2; // GillaWounds: rest-pose normal ...
				float3 restPos : TEXCOORD3;    // ... and position, the space every wound is placed in
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};

			struct Varyings {
				float4 positionCS : SV_POSITION;
				float2 uv : TEXCOORD0;          // fur and stains
				float3 positionWS : TEXCOORD1;
				float3 normalWS : TEXCOORD2;
				float fogFactor : TEXCOORD3;
				float4 shadowCoord : TEXCOORD4;
				half3 vertexSH : TEXCOORD5;
				float3 restPos : TEXCOORD6;
				float3 restNormal : TEXCOORD7;
				float2 woundInfo : TEXCOORD8;   // x = distance from the tear, y = GillaWoundNearness
			#if defined(_ADDITIONAL_LIGHTS_VERTEX)
				half3 vertexLight : TEXCOORD9;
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
				float3 normalWS = TransformObjectToWorldNormal(v.normalOS);
				o.positionCS = CapClip(p.positionCS, v.restPos);
				o.positionWS = p.positionWS;
				o.normalWS = normalWS;
				o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
				o.fogFactor = ComputeFogFactor(p.positionCS.z);
				o.shadowCoord = GetShadowCoord(p);     // per vertex, cascades included
				o.vertexSH = SampleSH(normalWS);       // the ambient probe per vertex
			#if defined(_ADDITIONAL_LIGHTS_VERTEX)
				o.vertexLight = VertexLighting(p.positionWS, normalWS);
			#endif
				o.restPos = v.restPos;
				o.restNormal = v.restNormal;
				o.woundInfo = float2(v.uv1.x, GillaWoundNearness(v.restPos));
				return o;
			}

			// ---- Saw cuts (GillaWounds.Kerf): two slots, each a box in the rest pose ----
			//   C xyz = its middle, w = half its width across the cut's plane (0 = slot unused)
			//   N xyz = the plane's normal, w = half its length (along N x D)
			//   D xyz = the way the saw went in, w = half the depth sawn
			// box: < 1 inside (cut open). ring: bruise round it.
			void Kerf(float3 p, float4 C, float4 N, float4 D, half widthNoise, inout float box, inout half ring)
			{
				float3 q = p - C.xyz;
				float across = abs(dot(q, N.xyz));
				float along = abs(dot(q, cross(N.xyz, D.xyz))) / max(N.w, 1e-5);
				float depth = abs(dot(q, D.xyz)) / max(D.w, 1e-5);
				float b = max(max(depth, along), across / (widthNoise * C.w));
				float r = max(across / (C.w * 6.0), max(depth / 1.18, along / 1.12));
				half rg = 1.0h - smoothstep(0.35, 1.0, r);
				bool used = C.w > 0.0;
				box = min(box, used ? b : GILLA_NO_WOUND);
				ring = max(ring, used ? rg : 0.0h);
			}

			// ---- Drill carving (GillaWounds.Carve): a distance field over a box of the rest pose ----
			// _CarveField R8: (byte - 128) / 16 cubes; _CarveMin w = a cube's size; _CarveSize xyz =
			// one over the box's size, w = the drill's radius. Distances below are in drill radii.
			float CarveDistance(float3 c)
			{
				half f = SAMPLE_TEXTURE3D_LOD(_CarveField, sampler_CarveField, c, 0).r;
				return (f * 255.0 - 128.0) * (_CarveMin.w * 0.0625) / _CarveSize.w;
			}

			float3 CarveCoord(float3 p)
			{
				return (p - _CarveMin.xyz) * _CarveSize.xyz;
			}

			// ---- What's landed on the body (GillaStains sheet, 256 px RGBA) ----
			// R blood, G yolk, B egg white, A water/snow: where B and A overlap it is drawn as the
			// glossy blue-grey wet layer, A alone as the white matte one.
			struct ApeStain
			{
				half3 tint;        // colour of the stain's wet sheen
				float3 bump;       // its thickness as a world-space bump (from the sheet's slope)
				half gloss;        // how much wet sheen
				half cover;        // how much of the skin it hides (the outline doesn't show through)
				half blood;        // how much of it is blood (a tighter highlight)
				half noise;        // the fine stain noise, for the sheen
			};

			// A tap's thickness: the most of any stuff (water and white a little thinner).
			half StainHeight(half4 t)
			{
				return smoothstep(0.0h, 1.0h, max(max(t.r, t.a * 0.8h), max(t.g, t.b * 0.7h)));
			}

			ApeStain Stains(float2 uv, float3 positionWS, inout half3 albedo)
			{
				ApeStain s;
				s.tint = 1.0h; s.bump = 0; s.gloss = 0; s.cover = 0; s.blood = 0; s.noise = 0.5h;
				float2 dUVx = ddx(uv), dUVy = ddy(uv);
				float3 dPx = ddx(positionWS), dPy = ddy(positionWS);
				half4 here = SAMPLE_TEXTURE2D(_StainMap, sampler_StainMap, uv);
				UNITY_BRANCH if (here.r + here.g + here.b + here.a <= 0.012h)
					return s;

				// Four taps half a texel round the pixel: a smoother mask, and the slope for the bump.
				const float o = 1.0 / 512.0;
				half4 t00 = SAMPLE_TEXTURE2D_LOD(_StainMap, sampler_StainMap, uv + float2(-o, -o), 0);
				half4 t10 = SAMPLE_TEXTURE2D_LOD(_StainMap, sampler_StainMap, uv + float2( o, -o), 0);
				half4 t01 = SAMPLE_TEXTURE2D_LOD(_StainMap, sampler_StainMap, uv + float2(-o,  o), 0);
				half4 t11 = SAMPLE_TEXTURE2D_LOD(_StainMap, sampler_StainMap, uv + float2( o,  o), 0);
				half4 avg = (t00 + t10 + t01 + t11) * 0.25h;
				half snowWater = min(avg.a, avg.b);        // B and A together
				half whiteOnly = avg.b - snowWater;
				half aOnly = avg.a - snowWater;

				// Bump: the thickness slope over the sheet, turned into world space through the
				// uv -> position derivatives.
				half h00 = StainHeight(t00), h10 = StainHeight(t10), h01 = StainHeight(t01), h11 = StainHeight(t11);
				float slopeU = ((h10 + h11) - (h00 + h01)) * 64.0;
				float slopeV = ((h01 + h11) - (h00 + h10)) * 64.0;
				float det = dUVx.x * dUVy.y - dUVy.x * dUVx.y;
				float3 dPdu = (dPx * dUVy.y - dPy * dUVx.y) / det;
				float3 dPdv = (dPy * dUVx.x - dPx * dUVy.x) / det;
				float3 bump = (slopeU * dPdu / max(dot(dPdu, dPdu), 1e-6) + slopeV * dPdv / max(dot(dPdv, dPdv), 1e-6)) * 0.004;
				s.bump = abs(det) > 1e-12 ? bump : 0;

				half n7 = SAMPLE_TEXTURE2D_GRAD(_StainNoise, sampler_StainNoise, uv * 7.0, dUVx * 7.0, dUVy * 7.0).r;
				half n16 = SAMPLE_TEXTURE2D_GRAD(_StainNoise, sampler_StainNoise, uv * 16.0 + 0.37, dUVx * 16.0, dUVy * 16.0).r;
				half c7 = n7 - 0.48h, c16 = n16 - 0.48h;
				// edge softness: about a pixel of the sheet
				float aa = clamp(sqrt(max(dot(dUVx, dUVx), dot(dUVy, dUVy))) * 34.0, 0.014, 0.3);

				// Egg: the white (a glassy film that darkens a little at its rim), the yolk on it.
				UNITY_BRANCH if (avg.g + whiteOnly > 0.012h)
				{
					half w = c7 * 0.32h + whiteOnly + c16 * 0.05h;
					half white = smoothstep(0.28 - aa, 0.28 + aa, w);
					half whiteRim = white * (1.0h - saturate((w - 0.28h) * 4.0h));
					albedo = lerp(albedo, albedo * 0.86h + half3(0.05h, 0.046h, 0.024h), white) * (1.0h - whiteRim * 0.22h);
					half y = avg.g + c7 * 0.32h + c16 * 0.05h;
					half yolk = smoothstep(0.28 - aa, 0.28 + aa, y);
					half deep = saturate((y - 0.3h) * 1.5h + (n7 - 0.5h) * 0.7h);
					albedo = lerp(albedo, half3(0.88h, 0.27h, 0.012h) + deep * half3(0.1h, 0.31h, 0.038h), yolk);
					s.gloss = max(yolk, white * 0.8h);
					s.cover = max(yolk, white * 0.45h);
					s.tint.yz = 1.0h - yolk * half2(0.2h, 0.5h);
				}
				// Blood: soaks the skin dark round it, thin bright red to thick dark red.
				UNITY_BRANCH if (avg.r > 0.048h)
				{
					half b = c7 * 0.62h + avg.r;
					albedo *= 1.0h - smoothstep(0.36h, 0.5h, b) * half3(0.378h, 0.56h, 0.574h);
					half blood = smoothstep(0.5 - aa, 0.5 + aa, b + c16 * 0.1h);
					half thick = saturate((b - 0.5h) * 2.4h);
					half4 bloodCol = lerp(half4(0.3325h, 0.0091h, 0.0065h, 0.62h), half4(0.0762h, 0.0015h, 0.0021h, 1.0h), thick);
					albedo = lerp(albedo, bloodCol.rgb * (n16 * 0.2h + 0.9h), blood);
					s.tint = lerp(half3(1.0h, s.tint.y, s.tint.z), half3(0.9h, 0.3h, 0.27h), blood);
					s.gloss = max(bloodCol.a * blood, s.gloss);
					s.cover = max(s.cover, blood);
					s.blood = blood;
				}
				// Where B and A lie together: a wet, glossy blue-grey layer, a little darker at its rim.
				UNITY_BRANCH if (snowWater > 0.012h)
				{
					half v = c7 * 0.36h + snowWater + c16 * 0.08h;
					half wet = smoothstep(0.26 - aa, 0.26 + aa, v);
					half2 depth = saturate((v - 0.26h) * half2(1.6h, 4.0h));
					half3 col = (half3(0.3h, 0.62h, 0.98h) + depth.x * half3(-0.24h, -0.32h, -0.08h)) * (n16 * 0.1h + 0.62h);
					albedo = lerp(albedo, albedo * 0.35h + col, wet) * (1.0h - wet * (1.0h - depth.y) * 0.2h);
					s.gloss = max(s.gloss, wet * 0.9h);
					s.cover = max(s.cover, wet * 0.6h);
					s.tint = lerp(s.tint, half3(0.7h, 0.88h, 1.0h), wet);
					s.blood *= 1.0h - wet;
				}
				// A alone: a white, matte layer.
				UNITY_BRANCH if (aOnly > 0.012h)
				{
					half v = c7 * 0.42h + aOnly + c16 * 0.22h;
					half snow = smoothstep(0.3 - aa, 0.3 + aa, v);
					half3 col = (half3(0.56h, 0.64h, 0.75h) + saturate((v - 0.3h) * 1.8h) * half3(0.3h, 0.26h, 0.2h)) * (n16 * 0.2h + 0.9h);
					albedo = lerp(albedo, col, snow);
					s.cover = max(s.cover, snow);
					s.gloss = lerp(s.gloss, 0.1h, snow);
					s.tint = lerp(s.tint, half3(0.8h, 0.88h, 1.0h), snow);
					s.blood *= 1.0h - snow;
				}
				s.noise = n16;
				return s;
			}

			// The stain's wet sheen: a fixed highlight from above (lit by the probe), sharper on blood.
			half3 StainSheen(ApeStain s, half3 n, half3 viewDir, half3 vertexSH)
			{
				float3 nb = normalize(n - s.bump + (s.noise - 0.5h) * float3(0.3, 0.16, 0.3));
				float3 h = normalize(viewDir + float3(0.22, 0.93, 0.18));
				float nh = saturate(dot(nb, h));
				float s8 = nh * nh; s8 *= s8; s8 *= s8;
				float s64 = s8 * s8; s64 *= s64; s64 *= s64;
				half spec = lerp(3.0 * s64, 0.75 * s64 * s64, s.blood);
				float fr = 1.0 - saturate(dot(nb, viewDir));
				fr *= fr;
				half rim = fr * fr * 0.24 + s8 * 0.13;
				return (s.tint * rim + spec) * ((vertexSH + 0.018h) * s.gloss);
			}

			half3 Lambert(Light l, half3 n)
			{
				return l.color * (l.distanceAttenuation * l.shadowAttenuation * saturate(dot(n, l.direction)));
			}

			half4 frag(Varyings i, FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC) : SV_Target {
				UNITY_SETUP_INSTANCE_ID(i);
				UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

				half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
				// A Skin_ part's copy takes _FurColor where the texture's alpha says fur.
				half3 albedo = tex.rgb * lerp(half3(1, 1, 1), _FurColor.rgb, tex.a * _FurMask) * _BaseColor.rgb;
				half3 viewDir = GetWorldSpaceNormalizeViewDir(i.positionWS);
				float3 geomNormal = NormalizeNormalPerPixel(i.normalWS);
				// Outside = the skin seen from outside (back faces turned well towards the camera count
				// too); the rest is the body's inside, seen through a hole.
				bool outside = IS_FRONT_VFACE(facing, true, false) || dot(geomNormal, viewDir) > 0.25;
				half3 n = outside ? geomNormal : -geomNormal;

				float3 rest = i.restPos;
				half3 restNormal = (half3)i.restNormal;
				GillaRestDerivs rd = GillaGetRestDerivs(rest);
				bool hasRest = GillaHasRestPose(rest);
				bool holesShut = _HolesShut > 0.5;
				half shut = 0;   // HolesShut: how much a hole is filled in here

				// Holes. A chunk of a burst body (_HolesShut) is solid: no hole, it's filled in instead.
				float hole;
				half blotch;
				GillaWounds(rest, hasRest, i.woundInfo.y, outside, hole, blotch);
				clip(holesShut || hole >= 1.0 ? 1 : -1);
				shut = holesShut ? 1.0h - smoothstep(0.93, 1.0, hole) : 0.0h;

				// Saw cuts.
				half kerfLip = 0, kerfRing = 0;
				UNITY_BRANCH if (hasRest && (_Kerf0C.w > 0.0 || _Kerf1C.w > 0.0))
				{
					half kn = (GillaWoundNoise(rest, rd, GillaTriWeights2(restNormal), 70.0) - 0.5h) * 0.7h + 0.5h;
					half widthNoise = kn * 0.9h + 0.55h;
					float box = GILLA_NO_WOUND;
					Kerf(rest, _Kerf0C, _Kerf0N, _Kerf0D, widthNoise, box, kerfRing);
					Kerf(rest, _Kerf1C, _Kerf1N, _Kerf1D, widthNoise, box, kerfRing);
					if (holesShut)
					{
						shut = max(shut, box <= 1.0 ? 1.0h : 0.0h);
						box = max(box, 1.0);
					}
					clip(box - 1.0);
					kerfLip = 1.0h - smoothstep(1.0, 1.5, box);
				}

				// Drill carving.
				half carveLip = 0, carveRing = 0;
				float carveDist = GILLA_NO_WOUND;
				UNITY_BRANCH if (hasRest && _CarveSize.w > 0.0)
				{
					float3 c = CarveCoord(rest);
					UNITY_BRANCH if (all(c > 0.0) && all(c < 1.0))
					{
						half cn = (GillaWoundNoise(rest, rd, GillaTriWeights2(restNormal), 90.0) - 0.5h) * 0.7h + 0.5h;
						carveDist = CarveDistance(c);
						float d = carveDist - 0.2;   // < 0: drilled away
						// A thin sliver of skin left with the drill all round it goes too: look 0.6 drill
						// radii each way along the surface; if all four are drilled, so is this.
						UNITY_BRANCH if (d >= 0.0 && d < 0.06)
						{
							float3 rn = normalize(i.restNormal);   // the build guards the length (1e-12)
							float3 t1 = normalize(cross(rn, abs(rn.y) < 0.9 ? float3(0, 1, 0) : float3(1, 0, 0)));
							float3 t2 = cross(rn, t1);
							float r = _CarveSize.w * 0.6;
							half m = max(max(SAMPLE_TEXTURE3D_LOD(_CarveField, sampler_CarveField, saturate(CarveCoord(rest + t1 * r)), 0).r,
							                 SAMPLE_TEXTURE3D_LOD(_CarveField, sampler_CarveField, saturate(CarveCoord(rest - t1 * r)), 0).r),
							             max(SAMPLE_TEXTURE3D_LOD(_CarveField, sampler_CarveField, saturate(CarveCoord(rest + t2 * r)), 0).r,
							                 SAMPLE_TEXTURE3D_LOD(_CarveField, sampler_CarveField, saturate(CarveCoord(rest - t2 * r)), 0).r));
							if ((m * 255.0 - 128.0) * (_CarveMin.w * 0.0625) / _CarveSize.w < 0.2)
								d = -1.0;
						}
						if (holesShut)
						{
							shut = max(shut, d <= 0.0 ? 1.0h : 0.0h);
							d = max(d, 0.0);
						}
						clip(d);
						float e = d - cn * 0.1;
						carveLip = 1.0h - smoothstep(0.0, 0.12, e);
						carveRing = 1.0h - smoothstep(0.0, 0.6, e);
					}
				}

				// The body's inside, seen through a hole: its meat, lit as a face of it turned to you.
				UNITY_BRANCH if (!outside)
				{
					clip(carveDist < 0.42 && !holesShut ? -1 : 1);   // the drill's hole goes right through
					half3 inside = hasRest
						? lerp(GillaFlesh(rest, rd), half3(0.1878h, 0.0037h, 0.004h), 0.7h) * (_InsideLight * 0.28h) * SampleSH(viewDir)
						: albedo * 0.25h * SampleSH(n);
					return half4(MixFog(inside, i.fogFactor), 1.0h);
				}

				// Stains (the build only lays them on materials that draw an outline).
				half keep = 1.0h;   // what still shows the outline
				ApeStain stain = (ApeStain)0;
				stain.tint = 1.0h; stain.noise = 0.5h;
				UNITY_BRANCH if (_EdgeWidth > 0.002h)
				{
					stain = Stains(i.uv, i.positionWS, albedo);
					keep = 1.0h - stain.cover;
				}

				// Round the wounds: bruise, raw lips, a little darker skin.
				UNITY_BRANCH if (hasRest)
				{
					bool ripOn = _RipOn > 0.5;
					float tear = i.woundInfo.x;   // GillaRip: distance from the tear
					half ripRing = 1.0h - smoothstep(0.012, 0.012 + 0.073, tear);
					half ripLip = 1.0h - smoothstep(0.0015, 0.0015 + 0.0045, tear);
					half ring = max(ripOn ? max(blotch, ripRing) : blotch, max(carveRing, kerfRing));
					GillaWoundBruise(rest, restNormal, rd, ring, albedo, keep);
					half lip = GillaWoundLip(hole);
					lip = max(max(carveLip, kerfLip), ripOn ? max(ripLip, lip) : lip);
					UNITY_BRANCH if (lip > 0.0h)
					{
						// where a shut hole was, only a fifth of the lip colour
						albedo = lerp(albedo, GillaFlesh(rest, rd) * 0.4h, lip * (1.0h - shut * 0.8h));
						keep *= 1.0h - lip;
					}
					albedo *= GillaWoundShade(hole);
				}

				// Lambert: the probe, the main light (with its shadow), the extra lights.
				Light mainLight = GetMainLight(i.shadowCoord, i.positionWS, half4(1, 1, 1, 1));
				half3 lit = i.vertexSH + Lambert(mainLight, n);
			#if defined(_ADDITIONAL_LIGHTS)
				uint lightCount = GetAdditionalLightsCount();
				for (uint li = 0u; li < lightCount; li++)
					lit += Lambert(GetAdditionalLight(li, i.positionWS), n);
			#endif
			#if defined(_ADDITIONAL_LIGHTS_VERTEX)
				lit += i.vertexLight;
			#endif
				half3 col = albedo * lit;
				UNITY_BRANCH if (stain.gloss > 0.004h)
					col += StainSheen(stain, n, viewDir, i.vertexSH);

				// Screen-side outline (as Gilla/ApeFur): the grazing edge on the _RimSide side of the
				// silhouette, anti-aliased by its own screen derivatives; not over wounds or stains.
				half fres = 1.0h - saturate(dot(n, viewDir));
				float2 nVS = mul((float3x3)UNITY_MATRIX_V, (float3)n).xy;
				nVS *= rsqrt(max(dot(nVS, nVS), 1e-8));
				float side = dot(nVS, normalize(_RimSide.xy));
				float2 fw = max(float2(fwidth(fres), fwidth(side)), 1e-4);
				half edgeAt = 1.0h - _EdgeWidth;
				half edge = smoothstep(edgeAt - fw.x, edgeAt + fw.x, fres);
				half towards = smoothstep(_RimReach - fw.y, _RimReach + fw.y, side);
				col = lerp(col, _OutlineColor.rgb, edge * towards * keep);

				return half4(MixFog(col, i.fogFactor), 1.0h);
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
				float3 restPos : TEXCOORD3;
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};
			struct Varyings {
				float4 positionCS : SV_POSITION;
				UNITY_VERTEX_INPUT_INSTANCE_ID
				UNITY_VERTEX_OUTPUT_STEREO
			};

			// The wounds don't cut the shadow (as in the build); only closed joint caps are left out.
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
				float4 positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS)));
				o.positionCS = CapClip(positionCS, v.restPos);
				return o;
			}

			half4 ShadowFrag(Varyings i) : SV_Target {
				UNITY_SETUP_INSTANCE_ID(i);
				UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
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
				float3 restPos : TEXCOORD3;
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};
			struct Varyings {
				float4 positionCS : SV_POSITION;
				UNITY_VERTEX_INPUT_INSTANCE_ID
				UNITY_VERTEX_OUTPUT_STEREO
			};

			Varyings DepthVert(Attributes v) {
				Varyings o = (Varyings)0;
				UNITY_SETUP_INSTANCE_ID(v);
				UNITY_TRANSFER_INSTANCE_ID(v, o);
				UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
				o.positionCS = CapClip(TransformObjectToHClip(v.positionOS.xyz), v.restPos);
				return o;
			}

			half DepthFrag(Varyings i) : SV_Target {
				UNITY_SETUP_INSTANCE_ID(i);
				UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
				return 0;   // the build writes 0 here, not the depth
			}
			ENDHLSL
		}
	}
	FallBack Off
}
