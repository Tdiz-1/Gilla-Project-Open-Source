// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

Shader "Gilla/Ore" {
	// Mineable ore (GillaOre's mineral / crystal views and the carried ore items).
	// The ore meshes are low-poly and flat shaded, with the parts painted in the vertex colour:
	// white = mineral (_PrimaryColor), black = rock (_SecondaryColor, tinting the grey rock photo).
	// Textures are projected triplanar from the object's own position and normal, so they ride along
	// with a carried piece. Lit with plain Lambert (main light with its realtime shadow, extra lights,
	// probe light per vertex), no highlight.
	//   Veins: _VeinMap seen _VeinDepth below the surface (along your view), glowing the mineral's
	//          colour; the rock glows a little too (_RockGlow) so its seams read in the dark.
	//   Rim:   a Fresnel rim in the mineral's colour.
	//   Hits:  GillaOre sets _Health (1 whole .. 0 broken), _Flash (1 at a hit, dying away) and _CrackAt
	//          (where it was struck, its own space) with a MaterialPropertyBlock. The newer build draws the
	//          cracks procedurally (no crack texture): the edges between Voronoi pieces (_CrackCells per
	//          unit) crack open, reaching further from the strike and widening as health drops; a crack
	//          darkens the surface (_CrackDark) and glows in its core (_CrackCore x the mineral's colour).
	//   Snow:  the map's snow (GillaSnowTexGlobal's _GillaSnowTex* globals) settles on the rock, a lot
	//          less on the mineral.
	//   Outline: "WhiteEdge": back faces pushed out sideways in view space along the smooth normal (UV3),
	//          only towards _RimSide, drawn only around the ore (stencil bit 128 the forward pass marks).
	Properties {
		_PrimaryColor ("Mineral", Color) = (0.65,0.31,0.16,1)
		_SecondaryColor ("Rock", Color) = (0.21,0.37,0.47,1)
		_PrimarySmoothness ("Mineral Smoothness", Range(0, 1)) = 0.6
		_SecondarySmoothness ("Rock Smoothness", Range(0, 1)) = 0.05
		_RockMap ("Rock Photo (grey, tinted the rock's colour)", 2D) = "white" {}
		_RockTiling ("Rock Photo Tiling (per metre)", Float) = 1.6
		[Header(Glow)] _VeinMap ("Veins (grey)", 2D) = "black" {}
		_VeinTiling ("Vein Tiling (per metre)", Float) = 1.1
		_VeinDepth ("Vein Depth (m, along your view)", Range(0, 0.2)) = 0.05
		_GlowBase ("Glow Everywhere", Range(0, 2)) = 0.12
		_RockGlow ("Rock Glow (so its seams read in the dark, not as holes)", Range(0, 1)) = 0.35
		_Glow ("Glow Through The Veins", Range(0, 8)) = 1.4
		_FresnelColor ("Rim", Color) = (40,40,40,1)
		_FresnelPower ("Rim Tightness", Range(1, 16)) = 8
		[Header(Hits)] _CrackCells ("Crack Pieces (per metre)", Float) = 6.5
		_CrackWidth ("Crack Width (of a piece, at its widest)", Range(0.01, 0.2)) = 0.12
		_CrackDark ("Inside A Crack (its darkness, 0 black)", Range(0, 1)) = 0.05
		_CrackCore ("Crack Core Glow (times the mineral's colour)", Color) = (0.6,0.6,0.6,1)
		_Health ("Health", Range(0, 1)) = 1
		_Flash ("Flash", Range(0, 1)) = 0
		_CrackAt ("Cracks From (its own space)", Vector) = (0,0.2,0,0)
		_CrackSpread ("Crack Reach Times (a deep mines' growth's go further)", Float) = 1
		[Header(Outline)] _OutlineColor ("Outline Colour", Color) = (1,1,1,1)
		_EdgeWidth ("Outline Width (m)", Range(0, 0.01)) = 0.0015
		_EdgePixels ("At Least (screen pixels, for far away)", Range(0, 4)) = 1.2
		_RimSide ("Outline Side, as you see it (x right, y up)", Vector) = (1,0.3,0,0)
		_RimReach ("How Far Round It Reaches (higher = less of the outline)", Range(-0.9, 0.9)) = 0.15
	}
	SubShader {
		Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }

		HLSLINCLUDE
		#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
		// The build's UnityPerMaterial order (forward pass members, then the outline's). The two
		// smoothness properties are no longer read by the build; kept last so materials still batch.
		CBUFFER_START(UnityPerMaterial)
			half4 _PrimaryColor;
			half4 _SecondaryColor;
			float _RockTiling;
			float _VeinTiling;
			float _VeinDepth;
			float _CrackCells;
			float _CrackWidth;
			float _CrackSpread;
			half _GlowBase;
			half _RockGlow;
			half _Glow;
			half _FresnelPower;
			half _CrackDark;
			half4 _FresnelColor;
			half4 _CrackCore;
			half _Health;
			half _Flash;
			float4 _CrackAt;        // GillaOre (CrackAtId), through its MaterialPropertyBlock
			half4 _OutlineColor;
			float _EdgeWidth;
			float _EdgePixels;
			half _RimReach;
			float4 _RimSide;
			half _PrimarySmoothness;
			half _SecondarySmoothness;
		CBUFFER_END
		TEXTURE2D(_RockMap);
		TEXTURE2D(_VeinMap);
		#include "GillaCore.hlsl"
		ENDHLSL

		Pass {
			Name "ForwardLit"
			Tags { "LightMode"="UniversalForward" }
			Cull Back
			ZWrite On
			ZTest LEqual
			// Mark the ore (bit 128) so the outline only draws around it.
			Stencil {
				Ref 128
				WriteMask 128
				Comp Always
				Pass Replace
			}
			HLSLPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
			#pragma multi_compile_fragment _ _SHADOWS_SOFT
			#pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
			#pragma multi_compile_fog
			#pragma multi_compile_instancing

			struct Attributes {
				float4 positionOS : POSITION;
				float3 normalOS : NORMAL;
				half4 color : COLOR;            // r: 1 mineral, 0 rock
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};
			struct Varyings {
				float4 positionCS : SV_POSITION;
				float3 positionWS : TEXCOORD0;
				float3 normalWS : TEXCOORD1;
				float3 positionOS : TEXCOORD2;
				float3 normalOS : TEXCOORD3;
				half mineral : TEXCOORD4;
				float fogFactor : TEXCOORD5;
				float4 shadowCoord : TEXCOORD6;  // per vertex, as the build does (cascade picked per vertex)
				half3 vertexSH : TEXCOORD7;
			#if defined(_ADDITIONAL_LIGHTS_VERTEX)
				half3 vertexLight : TEXCOORD8;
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
				o.positionOS = i.positionOS.xyz;
				o.normalOS = i.normalOS;
				o.mineral = i.color.r;
				o.fogFactor = ComputeFogFactor(p.positionCS.z);
			#if !defined(_MAIN_LIGHT_SHADOWS_SCREEN)
				o.shadowCoord = TransformWorldToShadowCoord(p.positionWS);
			#endif
				o.vertexSH = SampleSH(o.normalWS);
			#if defined(_ADDITIONAL_LIGHTS_VERTEX)
				o.vertexLight = VertexLighting(p.positionWS, o.normalWS);
			#endif
				return o;
			}

			// ---- The map's snow (globals set by GillaSnowTexGlobal) ------------------------------------
			TEXTURE2D(_GillaSnowTex);
			SAMPLER(sampler_GillaSnowTex);
			float4 _GillaSnowTex_TexelSize;
			float _GillaSnowTexAmount;
			float _GillaSnowTexScale;
			float4 _GillaSnowTexColor;
			float _GillaSnowTexWalls;

			// One plane of the snow mask: the texture plus a rotated, ~2.4x larger copy of itself (a mip
			// lower) so it doesn't visibly tile, contrast pushed up a little.
			half OreSnowPlane(float2 uv, float lod)
			{
				float2 uv2 = float2(uv.x * 0.8 - uv.y * 0.6, uv.x * 0.6 + uv.y * 0.8) * 0.4142 + float2(0.37, 0.71);
				half m = SAMPLE_TEXTURE2D_LOD(_GillaSnowTex, sampler_GillaSnowTex, uv, lod).r * 0.62h
				       + SAMPLE_TEXTURE2D_LOD(_GillaSnowTex, sampler_GillaSnowTex, uv2, lod - 1.27).r * 0.38h;
				return saturate((m - 0.5h) * 1.6h + 0.5h);
			}

			// How much snow lies here (0..1): the same snow as Gilla/Rock's, laid out in the ore's own
			// space (so it rides along with a carried piece), facing taken from the world normal.
			half OreSnow(float3 positionOS, half3 nWS)
			{
				float3 sp = positionOS / max(_GillaSnowTexScale, 0.01);
				float3 dx = ddx(sp);
				float3 dy = ddy(sp);
				half snow = 0.0h;
				UNITY_BRANCH if (_GillaSnowTexAmount > 0.001)
				{
					float lod = 0.5 * log2(max(max(dot(dx, dx), dot(dy, dy)), 1e-12)) + log2(max(_GillaSnowTex_TexelSize.z, 1.0));
					half3 a = abs(nWS);
					half3 tw = a / max(max(a.x, a.y), max(a.z, 0.001h));
					tw = smoothstep(0.0h, 1.0h, saturate(tw * 2.0h - 1.0h));
					half3 m = 0.5h;
					UNITY_BRANCH if (tw.x > 0.0h) m.x = OreSnowPlane(sp.zy + float2(0.37, 0.11), lod);
					UNITY_BRANCH if (tw.y > 0.0h) m.y = OreSnowPlane(sp.xz, lod);
					UNITY_BRANCH if (tw.z > 0.0h) m.z = OreSnowPlane(sp.xy + float2(0.19, 0.83), lod);
					half mask = saturate(dot(m - 0.5h, tw) * rsqrt(dot(tw, tw)) + 0.5h);
					half cover = lerp((half)_GillaSnowTexWalls, 1.0h, saturate(nWS.y)) * (half)_GillaSnowTexAmount;
					half threshold = 1.0h - cover * saturate(nWS.y * 4.0h + 1.0h);
					snow = saturate((mask - threshold) * 5.0h);
				}
				return snow;
			}

			// ---- Procedural cracks ----------------------------------------------------------------------
			// Dave Hoskins' hashes.
			float3 OreHash33(float3 p)
			{
				float3 p3 = frac(p * float3(0.1031, 0.1030, 0.0973));
				p3 += dot(p3, p3.yxz + 33.33);
				return frac((p3.xxy + p3.yxx) * p3.zyx);
			}

			float OreHash31(float3 p)
			{
				float3 p3 = frac(p * float3(0.1031, 0.1030, 0.0973));
				p3 += dot(p3, p3.yxz + 33.33);
				return frac((p3.x + p3.y) * p3.z);
			}

			// Darkens col inside a crack and adds the crack's glowing core. Only called once damaged.
			void OreCracks(float3 positionOS, half damage, inout half3 col)
			{
				// The pieces: a 3D Voronoi of _CrackCells per unit, its lattice warped so the
				// edges wander instead of running straight.
				float3 c = positionOS * _CrackCells;
				float3 q = c + sin(c.yzx * 2.3 + sin(c.zxy * 1.7) * 1.3) * 0.22;
				float3 cell = floor(q);
				float3 f = frac(q);

				// Nearest two feature points (offsets r1, r2) and their cells.
				float3 r1 = 0, r2 = 0, id1 = 0, id2 = 0;
				float d1 = 8.0, d2 = 8.0;
				[unroll] for (int z = -1; z <= 1; z++)
				[unroll] for (int y = -1; y <= 1; y++)
				[unroll] for (int x = -1; x <= 1; x++)
				{
					float3 o = float3(x, y, z);
					float3 id = cell + o;
					float3 r = o + OreHash33(id) - f;
					float d = dot(r, r);
					if (d < d1)
					{
						r2 = r1; id2 = id1; d2 = d1;
						r1 = r; id1 = id; d1 = d;
					}
					else if (d < d2)
					{
						r2 = r; id2 = id; d2 = d;
					}
				}
				// Distance to the edge between the two nearest pieces.
				float edge = dot((r1 + r2) * 0.5, normalize(r2 - r1));
				// Each edge (the pair of pieces, either way round) cracks or not: three in four do.
				float edgeCracks = OreHash31(id1 + id2 + 0.37) <= 0.75 ? 1.0 : 0.0;

				// As health drops the cracks reach further from the strike, widen and glow more.
				half3 grow = damage * half3(0.5h, 0.4h, 0.6h) + half3(0.1h, 0.6h, 0.4h);
				float reach = grow.x * _CrackSpread;
				float width = grow.y * _CrackWidth;
				float near = 1.0 - saturate(distance(positionOS, _CrackAt.xyz) / reach);
				float wobble = sin(dot(c, float3(3.1, 4.7, 2.3))) * 0.4 + 0.6;
				width *= wobble * min(near * 3.0, 1.0) * (near * 0.55 + 0.45) * edgeCracks;

				// Anti-aliased against the edge distance's own screen rate; too-thin cracks fade out.
				float aa = max(abs(ddx(edge)) + abs(ddy(edge)), 1e-4);
				float show = saturate(width / aa);
				half dark = (half)((1.0 - smoothstep(width - aa, width + aa, edge)) * show);
				half core = (half)((1.0 - smoothstep(width * 0.22 - aa, width * 0.22 + aa, edge)) * show);

				col = lerp(col, col * _CrackDark, dark);
				col += _PrimaryColor.rgb * _CrackCore.rgb * (core * grow.z);
			}

			half3 OreLambert(Light l, half3 n, half3 albedo)
			{
				return albedo * l.color * (l.distanceAttenuation * l.shadowAttenuation * saturate(dot(n, l.direction)));
			}

			half4 frag(Varyings i) : SV_Target {
				UNITY_SETUP_INSTANCE_ID(i);
				UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
				float3 pOS = i.positionOS;
				half3 n = normalize(i.normalWS);
				half3 v = GetWorldSpaceNormalizeViewDir(i.positionWS);
				half mineral = saturate(i.mineral);

				// Triplanar weights from the object normal (to the 4th power: sharp, the facets are flat).
				half3 nOS = normalize(i.normalOS);
				half3 w = nOS * nOS;
				w *= w;
				w /= w.x + w.y + w.z;

				half rockPhoto = SAMPLE_TEXTURE2D(_RockMap, sampler_gilla_trilinear_repeat, pOS.yz * _RockTiling).r * w.x
				               + SAMPLE_TEXTURE2D(_RockMap, sampler_gilla_trilinear_repeat, pOS.xz * _RockTiling).r * w.y
				               + SAMPLE_TEXTURE2D(_RockMap, sampler_gilla_trilinear_repeat, pOS.xy * _RockTiling).r * w.z;
				half3 rock = _SecondaryColor.rgb * rockPhoto;
				half3 albedo = lerp(rock, _PrimaryColor.rgb, mineral);

				// Snow: on the rock, a lot less on the mineral.
				half snow = OreSnow(pOS, n) * (1.0h - mineral * 0.7h);
				albedo = lerp(albedo, (half3)_GillaSnowTexColor.rgb, snow);

				// Lambert: main light (realtime shadow), probes, extra lights.
			#if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
				float4 shadowCoord = GillaShadowCoord(i.positionWS, i.positionCS);
			#else
				float4 shadowCoord = i.shadowCoord;
			#endif
				Light mainLight = GetMainLight(shadowCoord, i.positionWS, half4(1, 1, 1, 1));
				half3 col = OreLambert(mainLight, n, albedo);
				col += i.vertexSH * albedo;
			#if defined(_ADDITIONAL_LIGHTS)
				uint lightCount = GetAdditionalLightsCount();
				for (uint li = 0u; li < lightCount; ++li)
					col += OreLambert(GetAdditionalLight(li, i.positionWS), n, albedo);
			#endif
			#if defined(_ADDITIONAL_LIGHTS_VERTEX)
				col += i.vertexLight * albedo;
			#endif

				// Veins, looked up _VeinDepth below the surface along the view (in its own space).
				float3 vOS = normalize(TransformWorldToObjectDir(v, false));
				float3 veinP = (pOS - vOS * _VeinDepth) * _VeinTiling;
				half vein = SAMPLE_TEXTURE2D(_VeinMap, sampler_gilla_trilinear_repeat, veinP.yz).r * w.x
				          + SAMPLE_TEXTURE2D(_VeinMap, sampler_gilla_trilinear_repeat, veinP.xz).r * w.y
				          + SAMPLE_TEXTURE2D(_VeinMap, sampler_gilla_trilinear_repeat, veinP.xy).r * w.z;
				col += mineral * _PrimaryColor.rgb * (vein * _Glow + _GlowBase);
				col += rock * (1.0h - mineral) * _RockGlow;

				// Rim, in the mineral's colour (weaker on the rock).
				half rim = pow(1.0h - saturate(dot(n, v)), _FresnelPower);
				col += _PrimaryColor.rgb * _FresnelColor.rgb * rim * (mineral * 0.65h + 0.35h);

				half damage = 1.0h - _Health;
				UNITY_BRANCH if (damage > 0.001h)
					OreCracks(pOS, damage, col);

				col += _Flash;
				col = MixFog(col, i.fogFactor);
				return half4(col, 1);
			}
			ENDHLSL
		}

		// One-sided outline: the back faces pushed out sideways (in view space) along the smooth normal
		// the ore meshes carry in UV3, only on the _RimSide side, at least _EdgePixels wide. It draws
		// only where the ore itself isn't (stencil bit 128 from ForwardLit), a hair nearer than it is.
		Pass {
			Name "WhiteEdge"
			Tags { "LightMode"="UniversalForwardOnly" }
			Cull Front
			ZWrite On
			ZTest LEqual
			Stencil {
				Ref 128
				ReadMask 128
				Comp NotEqual
			}
			HLSLPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#pragma multi_compile_fog
			#pragma multi_compile_instancing

			struct Attributes {
				float4 positionOS : POSITION;
				float3 normalOS : NORMAL;
				float3 smoothNormal : TEXCOORD3;   // ore meshes: averaged normal across the facets
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};
			struct Varyings {
				float4 positionCS : SV_POSITION;
				float fogFactor : TEXCOORD0;
				UNITY_VERTEX_INPUT_INSTANCE_ID
				UNITY_VERTEX_OUTPUT_STEREO
			};

			Varyings vert(Attributes i) {
				Varyings o = (Varyings)0;
				UNITY_SETUP_INSTANCE_ID(i);
				UNITY_TRANSFER_INSTANCE_ID(i, o);
				UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
				float3 nOS = dot(i.smoothNormal, i.smoothNormal) > 0.25 ? i.smoothNormal : i.normalOS;
				float3 nWS = TransformObjectToWorldNormal(nOS);

				// The normal as seen on screen: which way to push, and how much it faces sideways.
				float2 nVS = mul((float3x3)UNITY_MATRIX_V, nWS).xy;
				float sideways = length(nVS);
				float2 dir = nVS / max(sideways, 1e-4);
				float2 side = normalize(_RimSide.xy);
				float onSide = smoothstep(0.0, 1.0, saturate((dot(dir, side) - _RimReach) / 0.45));
				float2 push = dir * (min(sideways * 6.0, 1.0) * onSide);

				// Width: _EdgeWidth metres, or _EdgePixels screen pixels if that's more.
				float3 positionVS = TransformWorldToView(TransformObjectToWorld(i.positionOS.xyz));
				float pixel = -positionVS.z * 2.0 / (_ScaledScreenParams.y * abs(UNITY_MATRIX_P[1][1]));
				positionVS.xy += push * max(pixel * _EdgePixels, _EdgeWidth);

				float4 positionCS = TransformWViewToHClip(positionVS);
				// Depth from 3 mm nearer the eye (kept at this w), so it isn't lost in the ore's own depth.
				float4 nearerCS = TransformWViewToHClip(positionVS + float3(0, 0, 0.003));
				o.positionCS = float4(positionCS.xy, nearerCS.z / nearerCS.w * positionCS.w, positionCS.w);
				o.fogFactor = ComputeFogFactor(positionCS.z);
				return o;
			}

			half4 frag(Varyings i) : SV_Target {
				UNITY_SETUP_INSTANCE_ID(i);
				UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
				return half4(MixFog(_OutlineColor.rgb, i.fogFactor), 1);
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
