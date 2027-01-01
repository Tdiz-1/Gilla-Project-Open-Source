// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

Shader "Gilla/StainOverlay" {
	// What's landed on things whose own shader knows nothing of GillaStains (worn cosmetics):
	// GillaBloodied loads this from Resources ("GillaStainOverlay") and draws it over the mesh as
	// an extra material, with the item's own stain sheet in _StainMap and _StainUV2 = 1 when the
	// sheet is laid out on the mesh's second UV set.
	// The sheet is a mask, one channel per stuff (GillaStains.Paint / Fade):
	//   R = blood (stays), G = egg yolk, B = egg white, A = snow / water; B and A painted together
	//   make a layer of their own. Each stuff is a soft blot ramp, roughened by the global
	//   _StainNoise (GillaStains sets it to the wounds' edge noise) and given a crisp anti-aliased edge.
	// Alpha blended over the surface, lit by the main light (with its shadows) and the probes,
	// with a wet sheen and a little bump from the blots' own thickness.
	// Rebuilt from the shipped build's compiled program.
	Properties {
		_Smoothness ("Smoothness", Range(0, 1)) = 0.2
		_StainMap ("What's Landed On It (GillaStains)", 2D) = "black" {}
		_StainUV2 ("Second Layout", Float) = 0
	}
	SubShader {
		Tags { "RenderType"="Transparent" "Queue"="Transparent-20" "RenderPipeline"="UniversalPipeline" }

		HLSLINCLUDE
		// Alpha blended: main light shadows come from the shadow map, never the screen-space copy
		// (the _MAIN_LIGHT_SHADOWS_SCREEN variant reads the shadow map like _MAIN_LIGHT_SHADOWS).
		#define _SURFACE_TYPE_TRANSPARENT 1
		#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
		#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
		CBUFFER_START(UnityPerMaterial)
			half _Smoothness;   // kept for the material; the build's code never reads it
			half _StainUV2;
		CBUFFER_END
		TEXTURE2D(_StainMap); SAMPLER(sampler_StainMap);
		// Global, set by GillaStains (Shader.SetGlobalTexture("_StainNoise", ...)).
		TEXTURE2D(_StainNoise); SAMPLER(sampler_StainNoise);
		ENDHLSL

		Pass {
			Name "ForwardLit"
			Tags { "LightMode"="UniversalForward" }
			Blend SrcAlpha OneMinusSrcAlpha
			ZWrite Off
			ZTest LEqual
			Offset -1, -1
			Cull Back

			HLSLPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
			#pragma multi_compile_fog
			#pragma multi_compile_instancing

			struct Attributes {
				float4 positionOS : POSITION;
				float3 normalOS : NORMAL;
				float2 uv : TEXCOORD0;
				float2 uv2 : TEXCOORD1;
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
				o.fogFactor = ComputeFogFactor(p.positionCS.z);
				o.uv = _StainUV2 > 0.5 ? i.uv2 : i.uv;
				o.normalWS = TransformObjectToWorldNormal(i.normalOS);
				// Shadow coordinates (the cascade is picked here too) and probes are per vertex.
				o.shadowCoord = TransformWorldToShadowCoord(p.positionWS);
				o.vertexSH = SampleSH(o.normalWS);
				return o;
			}

			// How thick a stain is at one tap: the strongest stuff (egg white and A count a bit less).
			half Thickness(half4 s)
			{
				half h = max(max(s.r, s.a * 0.8h), max(s.g, s.b * 0.7h));
				return h * h * (3.0h - 2.0h * h);
			}

			half4 frag(Varyings i) : SV_Target {
				UNITY_SETUP_INSTANCE_ID(i);
				UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
				float2 uv = i.uv;

				half3 albedo = 0;
				half alpha = 0;
				half wet = 0;               // how strong the wet sheen is
				half3 sheenTint = 1;        // colour of the sheen's grazing glint
				half bloodCover = 0;        // blood on top: its highlight is tighter
				half grain = 0.5h;          // fine noise, also wobbles the sheen's normal
				float3 bump = 0;            // world-space slope of the stain's thickness

				half4 here = SAMPLE_TEXTURE2D(_StainMap, sampler_StainMap, uv);
				// Screen derivatives are taken out here, before the branch.
				float2 duvdx = ddx(uv), duvdy = ddy(uv);
				float3 dpdx = ddx(i.positionWS), dpdy = ddy(i.positionWS);
				UNITY_BRANCH
				if (here.r + here.g + here.b + here.a > 0.012h)
				{
					// Four taps half a texel (the sheet is 256 px) around: a smoother mask and its slope.
					const float o = 1.0 / 512.0;
					half4 s00 = SAMPLE_TEXTURE2D_LOD(_StainMap, sampler_StainMap, uv + float2(-o, -o), 0);
					half4 s10 = SAMPLE_TEXTURE2D_LOD(_StainMap, sampler_StainMap, uv + float2( o, -o), 0);
					half4 s01 = SAMPLE_TEXTURE2D_LOD(_StainMap, sampler_StainMap, uv + float2(-o,  o), 0);
					half4 s11 = SAMPLE_TEXTURE2D_LOD(_StainMap, sampler_StainMap, uv + float2( o,  o), 0);
					half4 mask = (s00 + s10 + s01 + s11) * 0.25h;
					half both = min(mask.a, mask.b);   // B and A painted together
					half whiteOnly = mask.b - both;
					half aOnly = mask.a - both;

					// Bump: the thickness' slope in uv, carried to world space through the uv -> position
					// Jacobian (built from the screen derivatives).
					half h00 = Thickness(s00), h10 = Thickness(s10), h01 = Thickness(s01), h11 = Thickness(s11);
					float dHdu = ((h10 + h11) - (h00 + h01)) * 64.0;
					float dHdv = ((h01 + h11) - (h00 + h10)) * 64.0;
					float det = duvdx.x * duvdy.y - duvdy.x * duvdx.y;
					if (abs(det) > 1e-12)
					{
						float3 dpdu = (dpdx * duvdy.y - dpdy * duvdx.y) / det;
						float3 dpdv = (dpdy * duvdx.x - dpdx * duvdy.x) / det;
						bump = (dpdu * dHdu / max(dot(dpdu, dpdu), 1e-6)
						      + dpdv * dHdv / max(dot(dpdv, dpdv), 1e-6)) * 0.004;
					}

					// Two octaves of the edge noise (explicit gradients: we're inside a branch).
					half n7 = SAMPLE_TEXTURE2D_GRAD(_StainNoise, sampler_StainNoise, uv * 7.0, duvdx * 7.0, duvdy * 7.0).r;
					grain = SAMPLE_TEXTURE2D_GRAD(_StainNoise, sampler_StainNoise, uv * 16.0 + 0.37, duvdx * 16.0, duvdy * 16.0).r;
					half nA = n7 - 0.48h;
					half nB = grain - 0.48h;
					// Edge softness: about a pixel of the sheet on screen, kept between sane limits.
					half fw = (half)clamp(sqrt(max(dot(duvdx, duvdx), dot(duvdy, duvdy))) * 34.0, 0.014, 0.3);

					// Egg: the white (a thin, dark, glassy film) under the yolk.
					if (mask.g + whiteOnly > 0.012h)
					{
						half whiteV = whiteOnly + nA * 0.32h + nB * 0.05h;
						half white = smoothstep(0.28h - fw, 0.28h + fw, whiteV);
						half whiteInner = white * (1.0h - saturate((whiteV - 0.28h) * 4.0h));
						half3 whiteCol = white * half3(0.05h, 0.046h, 0.024h) * (1.0h - whiteInner * 0.22h);

						half yolkV = mask.g + nA * 0.32h + nB * 0.05h;
						half yolk = smoothstep(0.28h - fw, 0.28h + fw, yolkV);
						half yolkT = saturate((yolkV - 0.3h) * 1.5h + (n7 - 0.5h) * 0.7h);
						half3 yolkCol = half3(0.88h, 0.27h, 0.012h) + yolkT * half3(0.1h, 0.31h, 0.038h);

						albedo = lerp(whiteCol, yolkCol, yolk);
						wet = max(yolk, white * 0.8h);
						alpha = max(yolk, white * 0.45h);
						sheenTint.yz = 1.0h - yolk * half2(0.2h, 0.5h);
					}

					// Blood: soaks in and darkens what's under it; thick blood goes darker and wetter.
					if (mask.r > 0.048h)
					{
						half bloodV = mask.r + nA * 0.62h;
						half soak = smoothstep(0.0h, 1.0h, saturate((bloodV - 0.36h) * 7.142858h));
						half thick = saturate((bloodV - 0.5h) * 2.4h);
						half3 under = albedo * (1.0h - soak * half3(0.378h, 0.56h, 0.574h));
						half blood = smoothstep(0.5h - fw, 0.5h + fw, bloodV + nB * 0.1h);
						half4 bloodCol = lerp(half4(0.3325h, 0.0091h, 0.0065h, 0.62h), half4(0.0762h, 0.0015h, 0.0021h, 1.0h), thick);
						albedo = lerp(under, bloodCol.rgb * (grain * 0.2h + 0.9h), blood);
						sheenTint = lerp(sheenTint, half3(0.9h, 0.3h, 0.27h), blood);
						wet = max(blood * bloodCol.a, wet);   // bloodCol.a: how wet
						alpha = max(blood, alpha);
						bloodCover = blood;
					}

					// B and A together: a see-through, very glossy, bluish film over everything.
					if (both > 0.012h)
					{
						half v = both + nA * 0.36h + nB * 0.08h;
						half a = smoothstep(0.26h - fw, 0.26h + fw, v);
						half t = saturate((v - 0.26h) * 1.6h);
						half inner = a * (1.0h - saturate((v - 0.26h) * 4.0h));
						half3 col = (half3(0.3h, 0.62h, 0.98h) + t * half3(-0.24h, -0.32h, -0.08h)) * (grain * 0.1h + 0.62h)
						          + albedo * 0.35h;
						albedo = lerp(albedo, col, a) * (1.0h - inner * 0.2h);
						wet = max(a * 0.9h, wet);
						alpha = max(alpha, a * 0.6h);
						sheenTint = lerp(sheenTint, half3(0.7h, 0.88h, 1.0h), a);
						bloodCover *= 1.0h - a;
					}

					// A on its own: a pale, nearly matte, solid clump.
					if (aOnly > 0.012h)
					{
						half v = aOnly + nA * 0.42h + nB * 0.22h;
						half a = smoothstep(0.3h - fw, 0.3h + fw, v);
						half t = saturate((v - 0.3h) * 1.8h);
						half3 col = (half3(0.56h, 0.64h, 0.75h) + t * half3(0.3h, 0.26h, 0.2h)) * (grain * 0.2h + 0.9h);
						albedo = lerp(albedo, col, a);
						alpha = max(alpha, a);
						wet = lerp(wet, 0.1h, a);
						sheenTint = lerp(sheenTint, half3(0.8h, 0.88h, 1.0h), a);
						bloodCover *= 1.0h - a;
					}
				}
				clip(alpha - 0.004h);

				// Main light (hard realtime shadow, faded out at the shadow distance) and the probes.
				float3 normalWS = normalize(i.normalWS);
				Light mainLight = GetMainLight(i.shadowCoord, i.positionWS, half4(1, 1, 1, 1));
				half ndl = saturate(dot((half3)normalWS, mainLight.direction));
				half3 col = albedo * (mainLight.color * (mainLight.shadowAttenuation * mainLight.distanceAttenuation) * ndl)
				          + i.vertexSH * albedo;

				// Wet sheen: a fixed sky highlight (not the main light's) plus a grazing glint, on the
				// normal tilted by the stain's bump and the fine noise, lit by the probes.
				if (wet > 0.004h)
				{
					half3 v = GetWorldSpaceNormalizeViewDir(i.positionWS);
					float3 nb = normalize(normalWS - bump + (grain - 0.5h) * float3(0.3, 0.16, 0.3));
					float3 h = normalize((float3)v + float3(0.22, 0.93, 0.18));
					float p = saturate(dot(nb, h));
					p *= p; p *= p; p *= p;             // ^8
					float p64 = p * p; p64 *= p64; p64 *= p64;   // ^64
					float rim = 1.0 - saturate(dot(nb, (float3)v));
					rim *= rim;
					float glint = rim * rim * 0.24 + p * 0.13;
					half spec = lerp(3.0 * p64, 0.75 * p64 * p64, bloodCover);   // blood: tighter, dimmer
					col += wet * (i.vertexSH + 0.018h) * (sheenTint * (half)glint + spec);
				}

				col = MixFog(col, i.fogFactor);
				return half4(col, alpha);
			}
			ENDHLSL
		}
	}
	FallBack Off
}
