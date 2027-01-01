// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

Shader "Gilla/DotGlow" {
	// Glowing dots in stacked tiers (the pod / shop glow volumes): the foot tier is densest and each
	// tier above keeps _Step of the dots of the one under it. Additive.
	// The GlowVolume meshes carry the tier index in UV0.y (tier + 0.5, U unused), so the dots are
	// laid out on the faces themselves (object space, each flat face gets its own square grid):
	// pinned to the surface, identical in both eyes, no stretching.
	// Pulses (_Pulse, the shop bundle stands): waves of light climb the tiers, one every
	// 1/_PulseSpeed seconds, each taking _PulseRise seconds to climb a tier; _FootStays keeps the
	// foot tier steady while the waves run up the rest. Averaged over a beat the brightness is
	// unchanged (the Meta pass needs no change).
	Properties {
		[HDR] _Color ("Colour", Vector) = (1,0.15,0.11,1)
		_Base ("The Foot Tier's Share of Dots", Range(0, 1)) = 0.85
		_Step ("Each Tier's Share of the One Under It's", Range(0.1, 1)) = 0.6
		_DotSize ("Dot Size", Range(1, 4)) = 2
		_FadeStart ("Starts Fading At (metres)", Range(0, 30)) = 10
		_FadeEnd ("Gone By (metres)", Range(0.1, 40)) = 18
		[Header(Pulses)] _Pulse ("Pulses Rising Up (0 = steady)", Range(0, 1)) = 0
		_PulseSpeed ("Pulses a Second", Range(0.05, 4)) = 0.7
		_PulseRise ("Seconds a Pulse Takes to Climb a Tier", Range(0, 1)) = 0.12
		[ToggleUI] _FootStays ("Foot Tier Stays Lit (doesn't pulse)", Float) = 0
	}
	SubShader {
		Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" "IgnoreProjector"="True" }

		HLSLINCLUDE
		#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
		CBUFFER_START(UnityPerMaterial)
			half4 _Color;
			half _Base;
			half _Step;
			float _DotSize;
			float _FadeStart;
			float _FadeEnd;
			half _Pulse;
			float _PulseSpeed;
			float _PulseRise;
			half _FootStays;
		CBUFFER_END

		// Dots per metre before dividing by _DotSize (was the _Density property, now fixed).
		#define GILLA_DOT_DENSITY 400.0

		float DotTier(float tierUV) { return floor(max(tierUV, 0.0)); }

		// Share of the tier's cells that hold a dot.
		half DotShare(float tier)
		{
			return _Base * (half)pow(max((float)_Step, 1e-4), tier);
		}
		ENDHLSL

		Pass {
			Name "DotGlow"
			Tags { "LightMode"="UniversalForward" }
			Blend One One
			ZWrite Off
			Cull Off

			HLSLPROGRAM
			#pragma target 3.5
			#pragma vertex vert
			#pragma fragment frag
			#pragma multi_compile_instancing

			struct Attributes {
				float4 positionOS : POSITION;
				float3 normalOS : NORMAL;
				float2 uv : TEXCOORD0;
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};

			struct Varyings {
				float4 positionCS : SV_POSITION;
				float3 cellTier : TEXCOORD0;   // xy = dot grid coordinate, z = tier
				half4 glow : TEXCOORD1;         // rgb = colour * fade, a = fade (what goes out per lit dot)
				half share : TEXCOORD2;         // this tier's share of lit cells
				UNITY_VERTEX_INPUT_INSTANCE_ID
				UNITY_VERTEX_OUTPUT_STEREO
			};

			// A 2D grid on the face: caps use XZ, walls use (along the wall, up).
			float2 DotPlane(float3 p, float3 n)
			{
				if (abs(n.y) > 0.7)
					return p.xz;
				float2 t = float2(-n.z, n.x);
				t *= rsqrt(max(dot(t, t), 1e-8));
				return float2(dot(p.xz, t), p.y);
			}

			// Brightness of a tier right now. Each tier sees the beat _PulseRise seconds after the one
			// under it; a beat is a quick flare that dies away (0.3 + 2.8 (1 - t)^3, which averages 1).
			// The whole tier shares it, so it is worked out per vertex.
			half DotPulse(float tier)
			{
				float t = frac((_Time.y - tier * _PulseRise) * _PulseSpeed);
				float fall = 1.0 - t;
				half beat = (half)(0.3 + 2.8 * fall * fall * fall);
				half gain = lerp(1.0h, beat, saturate(_Pulse));
				return (_FootStays > 0.5h && tier < 0.5) ? 1.0h : gain;
			}

			// Integer hash (PCG): stays random for any cell id, even in world space after static batching.
			float DotHash(int3 p)
			{
				uint h = (uint)p.x * 1664525u ^ (uint)p.y * 22695477u ^ (uint)p.z * 2891336453u;
				h = h * 747796405u + 2891336453u;
				h = ((h >> ((h >> 28u) + 4u)) ^ h) * 277803737u;
				h = (h >> 22u) ^ h;
				return (float)(h >> 8) * (1.0 / 16777216.0);
			}

			Varyings vert(Attributes v)
			{
				Varyings o = (Varyings)0;
				UNITY_SETUP_INSTANCE_ID(v);
				UNITY_TRANSFER_INSTANCE_ID(v, o);
				UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
				VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
				o.positionCS = p.positionCS;

				float tier = DotTier(v.uv.y);
				o.cellTier.xy = DotPlane(v.positionOS.xyz, v.normalOS) * (GILLA_DOT_DENSITY / max(_DotSize, 1.0));
				o.cellTier.z = tier;
				o.share = DotShare(tier);

				// The volumes are ~1 m across and the fade runs over metres, so it is per vertex.
				float dist = distance(GetCameraPositionWS(), p.positionWS);
				half k = (half)(1.0 - saturate((dist - _FadeStart) / max(_FadeEnd - _FadeStart, 0.001))) * _Color.a;
				k *= DotPulse(tier);
				o.glow = half4(_Color.rgb * k, k);
				return o;
			}

			half4 frag(Varyings i) : SV_Target
			{
				UNITY_SETUP_INSTANCE_ID(i);
				UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
				float2 c = i.cellTier.xy;
				float rnd = DotHash(int3(floor(c), i.cellTier.z + 0.5));
				half dotOn = rnd < i.share ? 1.0h : 0.0h;
				// Once a dot is smaller than a pixel it would only sparkle: blend to the tier's
				// average brightness instead (same total light, no shimmer in VR).
				float2 fw = fwidth(c);
				half tiny = (half)saturate(max(fw.x, fw.y) * 2.0 - 1.0);
				dotOn = lerp(dotOn, i.share, tiny);
				return i.glow * dotOn;
			}
			ENDHLSL
		}

		// Lightmap baking: each tier glows with its average brightness (colour x share of dots).
		// Albedo 0: it is light, not a surface. Note: the lightmapper only uses Meta emission when
		// the material's Global Illumination flag is Baked (globalIlluminationFlags = BakedEmissive).
		Pass {
			Name "Meta"
			Tags { "LightMode"="Meta" }
			Cull Off
			HLSLPROGRAM
			#pragma vertex GillaMetaVert
			#pragma fragment frag
			#pragma shader_feature EDITOR_VISUALIZATION
			#include "GillaMeta.hlsl"
			half4 frag(GillaMetaVaryings i) : SV_Target {
				half3 emission = _Color.rgb * (_Color.a * DotShare(DotTier(i.rawUV.y)));
				return GillaMetaOutput(i, half3(0, 0, 0), emission);
			}
			ENDHLSL
		}
	}
	FallBack Off
}
