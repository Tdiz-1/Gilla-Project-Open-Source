// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

Shader "Gilla/Mist" {
	// Mist over the deep mines' waters (particle systems of big soft puffs). Each puff a soft round blob
	// in its particle colour, hiding Cover of what's behind it at its middle (times the particle's
	// alpha); gone within Near of your eyes and back over Near Fade more, so you walk through it rather
	// than into a wall of it. No depth texture: cheap on the headset.
	Properties {
		_Cover ("How Much It Hides What's Behind It", Range(0, 1)) = 0.55
		_Near ("Gone This Near You (m)", Float) = 1.5
		_NearFade ("And Back Over This Much More (m)", Float) = 5
	}
	SubShader {
		Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "PreviewType"="Plane" }

		HLSLINCLUDE
		#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

		CBUFFER_START(UnityPerMaterial)
			half _Cover;
			float _Near;
			float _NearFade;
		CBUFFER_END
		ENDHLSL

		Pass {
			Name "Mist"
			Tags { "LightMode"="UniversalForward" }
			Blend SrcAlpha OneMinusSrcAlpha
			ZWrite Off
			Cull Off

			HLSLPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#pragma multi_compile_fog
			#pragma multi_compile_instancing

			struct Attributes {
				float4 positionOS : POSITION;
				half4 color : COLOR;
				float2 uv : TEXCOORD0;
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};

			struct Varyings {
				float4 positionCS : SV_POSITION;
				half4 color : COLOR;
				float4 uvFadeFog : TEXCOORD0;   // xy the puff's uv, z how far it's back (near you), w fog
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
				o.color = v.color;
				float d = distance(p.positionWS, GetCameraPositionWS());
				float back = saturate((d - _Near) / max(_NearFade, 0.01));
				o.uvFadeFog = float4(v.uv, back * back * (3.0 - 2.0 * back), ComputeFogFactor(p.positionCS.z));
				return o;
			}

			half4 frag(Varyings i) : SV_Target {
				UNITY_SETUP_INSTANCE_ID(i);
				UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
				float2 c = i.uvFadeFog.xy * 2.0 - 1.0;
				half blob = saturate(1.0h - (half)dot(c, c));
				blob = blob * blob * (3.0h - 2.0h * blob);
				half alpha = saturate(i.color.a * _Cover * blob * (half)i.uvFadeFog.z);
				half3 col = MixFog(i.color.rgb, i.uvFadeFog.w);
				return half4(col, alpha);
			}
			ENDHLSL
		}
	}
	FallBack Off
}
