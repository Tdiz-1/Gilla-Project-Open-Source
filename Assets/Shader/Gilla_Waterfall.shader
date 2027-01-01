// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

Shader "Gilla/Waterfall" {
	// The fall down the Well (Gilla_DeepFall's mesh): a sheet of water pouring off a lake's lip, lit from
	// behind. Its mesh: uv0.x across it (0..1), uv0.y the seconds of falling (under 0 still on the lip,
	// flowing to the edge), uv1.x which of its two sheets (0 the front, 1 the one behind), uv1.y along
	// it (0 its start, 1 its foot in the pool). On the lip it's the lake it pours from (Body, looking
	// down into it); falling it's strands of white water running down at the water's own speed (the
	// ripple map stretched, Across strands across it, Rate to a second of falling) in Tint times Glow,
	// hiding Cover of what's behind it and more where strands bunch; whiter in its spray at the foot,
	// soft at its sides, gone into the pool at its foot.
	Properties {
		_Tint ("Its Colour", Vector) = (0.62,0.78,1,1)
		_Glow ("How Bright", Range(0, 4)) = 0.7
		_Body ("The Water It Pours From (its colour, looking down into it)", Vector) = (0.03,0.19,0.17,1)
		_Cover ("How Much It Hides What's Behind It", Range(0, 1)) = 0.35
		[NoScaleOffset] [Normal] _WaveMap ("The Water's Ripples (normal map, tiling): Its Strands", 2D) = "bump" {}
		_Across ("Strands Across It", Float) = 4
		_Rate ("Strands Down It (to a second of falling)", Float) = 0.3
	}
	SubShader {
		Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }

		HLSLINCLUDE
		#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

		CBUFFER_START(UnityPerMaterial)
			half4 _Tint;
			half _Glow;
			half4 _Body;
			half _Cover;
			float _Across;
			float _Rate;
		CBUFFER_END
		TEXTURE2D(_WaveMap);
		ENDHLSL

		Pass {
			Name "Waterfall"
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
				float2 uv : TEXCOORD0;
				float2 uv1 : TEXCOORD1;
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};

			struct Varyings {
				float4 positionCS : SV_POSITION;
				float4 uv : TEXCOORD0;          // xy uv0, zw uv1
				float4 strandUV : TEXCOORD1;    // the two strand layers, running down with the water
				float fog : TEXCOORD2;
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
				o.uv = float4(v.uv, v.uv1);
				float t = _Time.y;
				float layer = v.uv1.x;
				// uv0.y is seconds of falling, so (uv0.y - time) moves with the water.
				o.strandUV.xy = float2(v.uv.x * _Across + layer * 0.37, (v.uv.y - t) * _Rate);
				o.strandUV.zw = float2(v.uv.x * _Across * 1.7 + 0.21 + layer * 0.53, (v.uv.y - t * 1.13) * _Rate * 0.6);
				o.fog = ComputeFogFactor(p.positionCS.z);
				return o;
			}

			half4 frag(Varyings i) : SV_Target {
				UNITY_SETUP_INSTANCE_ID(i);
				UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
				float2 uv = i.uv.xy;
				float layer = i.uv.z;
				float along = i.uv.w;

				// Strands: the ripple map stretched down the fall, two layers at different paces
				half3 n1 = UnpackNormal(SAMPLE_TEXTURE2D(_WaveMap, sampler_LinearRepeat, i.strandUV.xy));
				half3 n2 = UnpackNormal(SAMPLE_TEXTURE2D(_WaveMap, sampler_LinearRepeat, i.strandUV.zw));
				half strand = saturate(0.5h + (n1.x + n2.x) * 0.9h);

				// Falling (from just past the edge), its foot's spray, its soft sides and ends
				half fall = (half)saturate(uv.y * 6.0 + 0.2);
				half foot = (half)saturate((along - 0.88) * 8.0);
				half sides = (half)saturate(min(uv.x, 1.0 - uv.x) * 7.0);
				half ends = (half)(saturate(along * 14.0) * saturate((1.0 - along) * 16.0));
				half behind = lerp(1.0h, 0.75h, (half)layer);

				half3 lip = _Body.rgb + strand * 0.025h;
				half3 falling = _Tint.rgb * _Glow * (lerp(0.55h, 1.35h, strand) + foot * 0.6h) * behind;
				half3 col = lerp(lip, falling, fall);
				half alpha = lerp(0.85h, saturate(_Cover + strand * 0.45h + foot * 0.35h), fall);
				alpha *= sides * ends;

				col = MixFog(col, i.fog);
				return half4(col, alpha);
			}
			ENDHLSL
		}
	}
	FallBack Off
}
