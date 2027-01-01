// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Christmas update: a soft shaft of light (the moonlight falling through the cosy room's skylight).
// Added on top of what's behind it: brightest near its top (uv.y 0) and fading down its length
// (_LengthFalloff), soft at its sides (_EdgeSoftness: by how square-on you see the surface), soft right at
// its tip (_ApexSoftness), and fading out as your eyes come within _CameraFade metres of it.
Shader "Gilla/LightCone" {
	Properties {
		[HDR] _Color ("Colour", Vector) = (1,0.92,0.75,1)
		_Intensity ("Intensity", Float) = 0.42
		_LengthFalloff ("Length falloff", Float) = 1.5
		_EdgeSoftness ("Edge softness", Float) = 1.9
		_ApexSoftness ("Tip softness", Float) = 0.05
		_CameraFade ("Fade near the eyes (m)", Float) = 0.55
	}
	SubShader {
		Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
		Pass {
			Name "Unlit"
			Tags { "LightMode"="UniversalForward" }
			Cull Off ZWrite Off Blend One One
			HLSLPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#pragma multi_compile_instancing
			#pragma multi_compile_fog
			#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
			CBUFFER_START(UnityPerMaterial)
				half4 _Color;
				half _Intensity;
				half _LengthFalloff;
				half _EdgeSoftness;
				half _ApexSoftness;
				half _CameraFade;
			CBUFFER_END
			struct Attributes {
				float4 positionOS : POSITION;
				float3 normalOS : NORMAL;
				float2 uv : TEXCOORD0;
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};
			struct Varyings {
				float4 positionCS : SV_POSITION;
				float3 uvFog : TEXCOORD0;
				half3 normalWS : TEXCOORD1;
				float3 viewDirWS : TEXCOORD2;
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
				OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
				OUT.viewDirWS = GetWorldSpaceViewDir(p.positionWS);
				OUT.uvFog.xy = IN.uv;
				OUT.uvFog.z = ComputeFogFactor(p.positionCS.z);
				return OUT;
			}
			half4 frag(Varyings IN) : SV_Target {
				UNITY_SETUP_INSTANCE_ID(IN);
				UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);
				float dist = length(IN.viewDirWS);
				half3 v = half3(IN.viewDirWS / max(dist, 1e-4));
				half facing = abs(dot(normalize(IN.normalWS), v));
				half along = saturate(IN.uvFog.y);
				half k = pow(saturate(1.0h - along), max(_LengthFalloff, 0.01h));
				k *= pow(facing, max(_EdgeSoftness, 0.01h));
				k *= smoothstep(0.0h, max(_ApexSoftness, 1e-3h), along);
				k *= smoothstep(0.0h, max(_CameraFade, 1e-3h), (half)dist);
				half3 col = _Color.rgb * (_Intensity * k);
				col *= ComputeFogIntensity(IN.uvFog.z);   // fades into fog (added light, so toward black)
				return half4(col, 0.0h);
			}
			ENDHLSL
		}
	}
	FallBack Off
}
