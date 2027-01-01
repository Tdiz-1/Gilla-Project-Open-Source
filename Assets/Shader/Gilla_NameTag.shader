// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

Shader "Gilla/NameTag" {
	// Name tag over a player's head: NameTag draws the letters into a small point-filtered texture,
	// faces the quad at the camera on the CPU and sets _BaseMap / _TagColour / _TagLight through a
	// MaterialPropertyBlock. The title colours sweep across the title (not the name) in diagonal bands. Alpha blended,
	// world-space (so it is stereo-correct as it is), fogged like the world around it.
	Properties {
		[MainTexture] _BaseMap ("Letters", 2D) = "white" {}
		[MainColor] _BaseColor ("Tint", Color) = (1,1,1,1)
		_TagColour ("Title's Colour (NameTag sets it)", Vector) = (1,1,1,1)
		_TagLight ("Title's Lighter Colour (NameTag sets it)", Vector) = (1,1,1,1)
		_Period ("Texels To A Band", Float) = 34
		_Speed ("Bands A Second", Float) = 0.5
	}
	SubShader {
		Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }

		HLSLINCLUDE
		#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
		CBUFFER_START(UnityPerMaterial)
			float4 _BaseMap_ST;
			float4 _BaseMap_TexelSize;
			half4 _BaseColor;
			half4 _TagColour;
			half4 _TagLight;
			float _Period;
			float _Speed;
		CBUFFER_END
		TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
		ENDHLSL

		Pass {
			Name "NameTag"
			Tags { "LightMode"="UniversalForward" }
			Blend SrcAlpha OneMinusSrcAlpha
			ZWrite Off
			Cull Back

			HLSLPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#pragma multi_compile_instancing
			#pragma multi_compile_fog

			struct Attributes {
				float4 positionOS : POSITION;
				float2 uv : TEXCOORD0;
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};

			struct Varyings {
				float4 positionCS : SV_POSITION;
				float4 uvBandFog : TEXCOORD0;   // xy = letters uv, z = band phase, w = fog factor
				half4 color : TEXCOORD1;         // tint (alpha also * title alpha)
				UNITY_VERTEX_INPUT_INSTANCE_ID
				UNITY_VERTEX_OUTPUT_STEREO
			};

			Varyings vert(Attributes v)
			{
				Varyings o = (Varyings)0;
				UNITY_SETUP_INSTANCE_ID(v);
				UNITY_TRANSFER_INSTANCE_ID(v, o);
				UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
				VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
				o.positionCS = p.positionCS;
				float2 uv = TRANSFORM_TEX(v.uv, _BaseMap);
				// Diagonal bands measured in texels of the letters texture (linear in uv, so per vertex);
				// time is wrapped so the phase keeps its precision in long sessions.
				float2 texel = uv * _BaseMap_TexelSize.zw;
				float phase = (texel.x + texel.y) / max(_Period, 1.0) - frac(_Time.y * _Speed);
				o.uvBandFog = float4(uv, phase, ComputeFogFactor(p.positionCS.z));
				// No vertex colour: the tag is Unity's built-in quad, which has none, and a missing colour reads
				// as black/clear on some graphics APIs, which drew the whole tag invisible.
				o.color = _BaseColor * half4(1.0h, 1.0h, 1.0h, _TagColour.a);
				return o;
			}

			half4 frag(Varyings i) : SV_Target
			{
				UNITY_SETUP_INSTANCE_ID(i);
				UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
				half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uvBandFog.xy);

				half band = (half)(0.5 + 0.5 * sin(i.uvBandFog.z * TWO_PI));
				band = smoothstep(0.35h, 0.65h, band);
				half3 title = lerp(_TagColour.rgb, _TagLight.rgb, band);
				// Only the title (the letters texture's top half: NameTag draws it at rows 2-8 of 24, the name
				// at rows 14-20) takes the title's colours; the name stays white whatever tag is worn.
				title = lerp(half3(1.0h, 1.0h, 1.0h), title, (half)step(0.5, frac(i.uvBandFog.y)));

				half4 col;
				col.rgb = tex.rgb * title * i.color.rgb;
				col.a = saturate(tex.a * i.color.a);
				col.rgb = MixFog(col.rgb, (half)i.uvBandFog.w);
				return col;
			}
			ENDHLSL
		}
	}
	FallBack Off
}
