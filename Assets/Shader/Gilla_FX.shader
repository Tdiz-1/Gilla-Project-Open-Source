// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

Shader "Gilla/FX" {
	// Soft procedural sprite for particles and trails (embers, flames, smoke, wisps, stardust, the
	// scythe arc). Per-particle colour comes from the vertex colour, the sprite shape from UV0.
	// Blend comes from the material: One/One = additive glow, SrcAlpha/OneMinusSrcAlpha = smoke.
	// No Meta pass: particles and trails are never static lightmapped geometry.
	Properties {
		_Tint ("Tint", Vector) = (1,1,1,1)
		_Brightness ("Brightness", Range(0, 8)) = 1
		_Soft ("Softness", Range(0.2, 4)) = 1.5
		_Shape ("Shape (0 blob, 1 band across a trail)", Range(0, 1)) = 0
		_Ring ("Ring (0 blob, else a ring this thick)", Range(0, 1)) = 0
		[Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Blend From", Float) = 1
		[Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Blend To", Float) = 1
	}
	SubShader {
		Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }

		HLSLINCLUDE
		#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
		CBUFFER_START(UnityPerMaterial)
			half4 _Tint;
			half _Brightness;
			half _Soft;
			half _Shape;
			half _Ring;
			float _SrcBlend;
			float _DstBlend;
		CBUFFER_END
		ENDHLSL

		Pass {
			Name "FX"
			Tags { "LightMode"="UniversalForward" }
			Blend [_SrcBlend] [_DstBlend]
			ZWrite Off
			Cull Off

			HLSLPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#pragma multi_compile_instancing
			#pragma multi_compile_fog

			struct Attributes {
				float4 positionOS : POSITION;
				float2 uv : TEXCOORD0;
				half4 color : COLOR;
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};

			struct Varyings {
				float4 positionCS : SV_POSITION;
				float3 uvFog : TEXCOORD0;   // xy = sprite position (-1..1), z = fog factor
				half4 color : TEXCOORD1;     // rgb = tint * particle colour * brightness, a = tint.a * particle alpha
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
				o.uvFog = float3(v.uv * 2.0 - 1.0, ComputeFogFactor(p.positionCS.z));
				o.color = half4(_Tint.rgb * v.color.rgb * _Brightness, _Tint.a * v.color.a);
				return o;
			}

			half4 frag(Varyings i) : SV_Target {
				UNITY_SETUP_INSTANCE_ID(i);
				UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

				half2 c = (half2)i.uvFog.xy;
				half d = lerp(length(c), abs(c.y), _Shape);
				half ringHalf = _Ring * 0.5h;
				half ringD = abs(d - (1.0h - ringHalf)) / max(ringHalf, 1e-3h);
				d = (_Ring > 0.001h) ? ringD : d;

				half f = pow(saturate(1.0h - d), _Soft);
				half cover = f * i.color.a;
				half a = saturate(cover);

				// SrcAlpha blending multiplies by alpha itself, so the colour goes out straight;
				// every other blend (One/One additive, premultiplied) wants it premultiplied.
				// (Before, smoke was multiplied by its alpha twice and came out too dark.)
				bool straight = abs(_SrcBlend - 5.0) < 0.5;   // BlendMode.SrcAlpha
				half3 col = straight ? i.color.rgb : i.color.rgb * cover;

				// Fog: additive fades to nothing, alpha-blended fades to the fog colour
				// (premultiplied by alpha when the colour is premultiplied).
				bool additive = abs(_DstBlend - 1.0) < 0.5;   // BlendMode.One
				half3 fogTo = additive ? half3(0, 0, 0) : unity_FogColor.rgb * (straight ? 1.0h : a);
				col = MixFogColor(col, fogTo, (half)i.uvFog.z);
				return half4(col, a);
			}
			ENDHLSL
		}
	}
	FallBack Off
}
