// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Christmas update: the starry night seen through the cosy room's skylight. Drawn from the direction you
// look through the glass (so it doesn't swim as you move): a dark gradient from the horizon up, stars on a
// grid over the faces of a cube round you, a soft moon, and a band of galaxy with a brighter core.
Shader "Gilla/NightSky" {
	Properties {
		_Horizon ("Low sky", Vector) = (0.022,0.042,0.11,1)
		_Zenith ("High sky", Vector) = (0.004,0.009,0.03,1)
		[HDR] _StarColour ("Stars", Vector) = (1.6,1.7,2,1)
		_StarGrid ("Star cells per face", Float) = 240
		_StarDensity ("Share of cells with a star", Range(0, 0.1)) = 0.02
		_MoonDir ("Moon direction", Vector) = (0.3,0.92,0.22,0)
		[HDR] _MoonColour ("Moon", Vector) = (2.2,2.3,2.5,1)
		_BandNormal ("Galaxy plane normal", Vector) = (0.78,0.16,-0.6,0)
		_BandWidth ("Galaxy width", Range(0.05, 0.5)) = 0.2
		_BandStrength ("Galaxy brightness", Range(0, 3)) = 0.95
		[HDR] _NebulaA ("Galaxy colour A", Vector) = (0.06,0.18,0.68,1)
		[HDR] _NebulaB ("Galaxy colour B", Vector) = (0.03,0.36,0.85,1)
		[HDR] _CoreColour ("Galaxy core", Vector) = (0.48,0.72,1.2,1)
	}
	SubShader {
		Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
		Pass {
			Name "Unlit"
			Tags { "LightMode"="UniversalForward" }
			Cull Off ZWrite On Blend Off
			HLSLPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#pragma multi_compile_instancing
			#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
			CBUFFER_START(UnityPerMaterial)
				half4 _Horizon;
				half4 _Zenith;
				half4 _StarColour;
				float _StarGrid;
				float _StarDensity;
				float4 _MoonDir;
				half4 _MoonColour;
				float4 _BandNormal;
				half _BandWidth;
				half _BandStrength;
				half4 _NebulaA;
				half4 _NebulaB;
				half4 _CoreColour;
			CBUFFER_END
			struct Attributes {
				float4 positionOS : POSITION;
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};
			struct Varyings {
				float4 positionCS : SV_POSITION;
				float3 lookWS : TEXCOORD0;   // from the eye through the glass (un-normalised)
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
				OUT.lookWS = -GetWorldSpaceViewDir(p.positionWS);
				return OUT;
			}
			float Hash(float2 p) {
				p = frac(p * float2(123.34, 456.21));
				p += dot(p, p + 45.32);
				return frac(p.x * p.y);
			}
			float Noise(float2 p) {
				float2 i = floor(p), f = frac(p);
				float2 u = f * f * (3.0 - 2.0 * f);
				return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), u.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), u.x), u.y);
			}
			// Stars: the direction's cube face split into cells, a few of them holding a star.
			half Stars(float3 d) {
				float3 a = abs(d);
				float2 uv; float face;
				if (a.x >= a.y && a.x >= a.z) { uv = d.zy / a.x; face = d.x > 0 ? 0 : 1; }
				else if (a.y >= a.z) { uv = d.xz / a.y; face = d.y > 0 ? 2 : 3; }
				else { uv = d.xy / a.z; face = d.z > 0 ? 4 : 5; }
				float2 g = (uv * 0.5 + 0.5) * max(_StarGrid, 1.0);
				float2 cell = floor(g) + face * 1000.0;
				float h = Hash(cell);
				if (h > _StarDensity) return 0;
				float2 c = float2(Hash(cell + 17.0), Hash(cell + 31.0)) * 0.6 + 0.2;
				float r = length(frac(g) - c);
				float size = 0.12 + 0.18 * Hash(cell + 7.0);
				float twinkle = 0.75 + 0.25 * sin(_Time.y * (1.5 + 3.0 * Hash(cell + 3.0)) + h * 100.0);
				return (half)(saturate(1.0 - r / size) * twinkle * (0.4 + 0.6 * Hash(cell + 11.0) / max(_StarDensity, 1e-4)));
			}
			half4 frag(Varyings IN) : SV_Target {
				UNITY_SETUP_INSTANCE_ID(IN);
				UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);
				float3 d = normalize(IN.lookWS);
				half up = (half)saturate(d.y);
				half3 col = lerp(_Horizon.rgb, _Zenith.rgb, sqrt(up));
				// the galaxy: a soft band about a plane, mottled, brighter toward its core
				float3 bn = normalize(_BandNormal.xyz + 1e-5);
				float across = dot(d, bn);
				float band = exp(-(across * across) / max(_BandWidth * _BandWidth, 1e-4));
				float3 side = normalize(cross(bn, float3(0, 1, 0)) + 1e-5);
				float2 bp = float2(dot(d, side), dot(d, cross(bn, side))) * 6.0;
				float mottle = Noise(bp) * 0.6 + Noise(bp * 2.7) * 0.4;
				half3 neb = lerp(_NebulaA.rgb, _NebulaB.rgb, (half)mottle);
				float core = pow(saturate(dot(d, side) * 0.5 + 0.5), 6.0) * band;
				col += (neb * (half)(band * mottle) + _CoreColour.rgb * (half)core * 0.5h) * _BandStrength;
				// stars, fewer through the galaxy's glow near the horizon
				col += _StarColour.rgb * Stars(d) * (0.35h + 0.65h * up);
				// the moon: a disc with a soft glow round it
				float3 md = normalize(_MoonDir.xyz + 1e-5);
				float m = dot(d, md);
				col += _MoonColour.rgb * (half)(smoothstep(0.9993, 0.9996, m) + pow(saturate(m), 400.0) * 0.25);
				return half4(col, 1.0h);
			}
			ENDHLSL
		}
		Pass {
			Name "DepthOnly"
			Tags { "LightMode"="DepthOnly" }
			ZWrite On ColorMask R Cull Off
			HLSLPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#pragma multi_compile_instancing
			#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
			struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
			struct Varyings { float4 positionCS : SV_POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID UNITY_VERTEX_OUTPUT_STEREO };
			Varyings vert(Attributes IN) {
				Varyings OUT = (Varyings)0;
				UNITY_SETUP_INSTANCE_ID(IN);
				UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
				OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
				return OUT;
			}
			half frag(Varyings IN) : SV_Target { return IN.positionCS.z; }
			ENDHLSL
		}
	}
	FallBack Off
}
