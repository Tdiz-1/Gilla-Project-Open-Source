// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

Shader "Gilla/Hologram" {
	// Shop item preview: green gradient up the item, bright rim, rising scanlines, flicker. Additive.
	// ShopStand sets _Base / _Height per item through a MaterialPropertyBlock.
	// No Meta pass: it is a runtime preview spawned by the shop, never static scene geometry.
	Properties {
		_TopColor ("Top", Vector) = (0.25,1,0.55,1)
		_BottomColor ("Foot", Vector) = (0,0.07,0.03,1)
		_RimColor ("Rim", Vector) = (0.7,1,0.8,1)
		_RimPower ("Rim Tightness", Range(0.5, 8)) = 2.5
		_Base ("Gradient Foot (world Y)", Float) = 0
		_Height ("Gradient Height (m)", Float) = 0.5
		_ScanDensity ("Scanlines per Metre", Float) = 90
		_ScanSpeed ("Scanline Rise (per s)", Float) = 0.6
		_ScanStrength ("Scanline Brightness", Range(0, 1)) = 0.35
		_Flicker ("Flicker", Range(0, 0.5)) = 0.08
	}
	SubShader {
		Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }

		HLSLINCLUDE
		#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
		CBUFFER_START(UnityPerMaterial)
			half4 _TopColor;
			half4 _BottomColor;
			half4 _RimColor;
			half _RimPower;
			float _Base;
			float _Height;
			float _ScanDensity;
			float _ScanSpeed;
			half _ScanStrength;
			half _Flicker;
		CBUFFER_END
		ENDHLSL

		Pass {
			Name "Hologram"
			Tags { "LightMode"="UniversalForward" }
			Blend One One
			ZWrite Off
			Cull Back

			HLSLPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#pragma multi_compile_instancing
			#pragma multi_compile_fog

			struct Attributes {
				float4 positionOS : POSITION;
				float3 normalOS : NORMAL;
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};

			struct Varyings {
				float4 positionCS : SV_POSITION;
				float3 viewWS : TEXCOORD0;     // towards this eye, unnormalised
				half3 normalWS : TEXCOORD1;
				float4 misc : TEXCOORD2;       // x = gradient (unclamped), y = scanline phase, z = flicker, w = fog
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
				o.viewWS = GetCameraPositionWS() - p.positionWS;
				o.normalWS = TransformObjectToWorldNormal(v.normalOS);

				float y = p.positionWS.y;
				o.misc.x = (y - _Base) / max(_Height, 1e-4);
				// Time is wrapped first so the phase keeps its precision in long sessions.
				o.misc.y = y * _ScanDensity - frac(_Time.y * _ScanSpeed * _ScanDensity);
				float fl = sin(frac(_Time.y * (37.0 / TWO_PI)) * TWO_PI) * sin(frac(_Time.y * (13.3 / TWO_PI)) * TWO_PI + 1.7);
				o.misc.z = 1.0 - _Flicker * (0.5 + 0.5 * fl);
				o.misc.w = ComputeFogFactor(p.positionCS.z);
				return o;
			}

			half4 frag(Varyings i) : SV_Target {
				UNITY_SETUP_INSTANCE_ID(i);
				UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
				half3 n = normalize(i.normalWS);
				half3 vdir = (half3)normalize(i.viewWS);
				half3 col = lerp(_BottomColor.rgb, _TopColor.rgb, (half)saturate(i.misc.x));

				half rim = pow(1.0h - saturate(abs(dot(n, vdir))), _RimPower);
				col += _RimColor.rgb * rim;

				half scan = (half)frac(i.misc.y);
				scan = smoothstep(0.0h, 0.5h, scan) * smoothstep(1.0h, 0.5h, scan);
				col *= (1.0h + scan * _ScanStrength) * (half)i.misc.z;

				// Additive: fog fades it to nothing. (Was col *= ComputeFogIntensity(), which is 0
				// when fog is off, so the hologram went black in any scene without fog.)
				col = MixFogColor(col, half3(0, 0, 0), (half)i.misc.w);
				return half4(col, 1.0h);
			}
			ENDHLSL
		}
	}
	FallBack Off
}
