// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

Shader "Gilla/DreadOverlay" {
	// Scribbled marks crowding in from the edge of view as the monster nears (MonsterDread puts a
	// small sphere round the camera and drives _Density). Drawn over everything.
	// Stereo: the marks sit on a plane _Distance in front of the head (the centre eye), and each
	// eye looks at that same plane through its own pixel, so both eyes see the same marks at that
	// depth. (Before, each eye laid the marks out on its own view directions, which put them at
	// infinity, drawn over everything nearer - uncomfortable, and not what _Distance says.)
	Properties {
		[NoScaleOffset] _Scribbles ("Scribbles (8 marks across, 4 takes of each up)", 2D) = "black" {}
		_Color ("Ink", Vector) = (0.11,0.025,0.02,1)
		_Density ("Density (how near the monster is)", Range(0, 1)) = 0
		_Amount ("Share of the outer cells with a mark, at full density", Range(0, 1)) = 0.36
		_Cell ("Cell size (a mark at most in each)", Range(0.05, 0.5)) = 0.4
		_Clear ("Clear middle: no marks this near it", Range(0, 1)) = 0.3
		_Full ("As thick with marks as it gets from here out", Range(0.1, 2)) = 0.8
		_Switch ("Redraws a second", Range(0, 30)) = 16
		_Life ("Seconds a mark stays put", Range(0.05, 3)) = 0.45
		_Distance ("How far off the marks sit (m)", Range(0.3, 10)) = 2
	}
	SubShader {
		Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Overlay" "IgnoreProjector"="True" }

		HLSLINCLUDE
		#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
		CBUFFER_START(UnityPerMaterial)
			float4 _Scribbles_TexelSize;
			half4 _Color;
			float _Density;
			float _Amount;
			float _Cell;
			float _Clear;
			float _Full;
			float _Switch;
			float _Life;
			float _Distance;
		CBUFFER_END
		TEXTURE2D(_Scribbles); SAMPLER(sampler_Scribbles);
		ENDHLSL

		Pass {
			Name "DreadOverlay"
			Tags { "LightMode"="UniversalForward" }
			Blend SrcAlpha OneMinusSrcAlpha
			ZWrite Off
			ZTest Always
			Cull Off

			HLSLPROGRAM
			#pragma target 3.5
			#pragma vertex vert
			#pragma fragment frag
			#pragma multi_compile_instancing

			struct Attributes {
				float4 positionOS : POSITION;
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};

			struct Varyings {
				float4 positionCS : SV_POSITION;
				// Where this eye's ray meets the marks' plane, homogeneous: xy / z = metres across
				// the plane from straight ahead of the head. Linear in the vertex position, so it
				// interpolates exactly and the fragment only divides.
				float3 plane : TEXCOORD0;
				UNITY_VERTEX_INPUT_INSTANCE_ID
				UNITY_VERTEX_OUTPUT_STEREO
			};

			// Integer hash (PCG). The old float hash was fed ids that grow with time and lost all
			// its randomness after a few minutes of play.
			uint Pcg(uint v)
			{
				uint s = v * 747796405u + 2891336453u;
				uint w = ((s >> ((s >> 28u) + 4u)) ^ s) * 277803737u;
				return (w >> 22u) ^ w;
			}
			float Rand(inout uint s)
			{
				s = Pcg(s);
				return (float)(s >> 8) * (1.0 / 16777216.0);
			}

			Varyings vert(Attributes v) {
				Varyings o = (Varyings)0;
				UNITY_SETUP_INSTANCE_ID(v);
				UNITY_TRANSFER_INSTANCE_ID(v, o);
				UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
				float3 positionWS = TransformObjectToWorld(v.positionOS.xyz);
				o.positionCS = TransformWorldToHClip(positionWS);

			#if defined(USING_STEREO_MATRICES)
				float3 head = 0.5 * (unity_StereoWorldSpaceCameraPos[0] + unity_StereoWorldSpaceCameraPos[1]);
				float3 right = normalize(unity_StereoMatrixV[0][0].xyz + unity_StereoMatrixV[1][0].xyz);
				float3 up = normalize(unity_StereoMatrixV[0][1].xyz + unity_StereoMatrixV[1][1].xyz);
				float3 fwd = -normalize(unity_StereoMatrixV[0][2].xyz + unity_StereoMatrixV[1][2].xyz);
			#else
				float3 head = _WorldSpaceCameraPos;
				float3 right = UNITY_MATRIX_V[0].xyz;
				float3 up = UNITY_MATRIX_V[1].xyz;
				float3 fwd = -UNITY_MATRIX_V[2].xyz;
			#endif
				float3 eye = GetCameraPositionWS();
				float3 dir = positionWS - eye;
				float3 eyeOff = eye - head;
				// eye + dir * t is on the plane dot(x - head, fwd) = _Distance when
				// t = k / w; the point relative to head is (eyeOff * w + dir * k) / w.
				float w = dot(dir, fwd);
				float k = _Distance - dot(eyeOff, fwd);
				float3 n = eyeOff * w + dir * k;
				o.plane = float3(dot(n, right), dot(n, up), w);
				return o;
			}

			half4 frag(Varyings i) : SV_Target {
				UNITY_SETUP_INSTANCE_ID(i);
				UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
				if (_Density <= 0.0001) discard;

				float2 p = i.plane.xy / max(i.plane.z, 1e-4);

				// radial coverage: none inside _Clear, full beyond _Full (in tangent of the angle off centre)
				float r = length(p) / max(_Distance, 1e-3);
				float cover = saturate((r - _Clear) / max(_Full - _Clear, 1e-3));

				float2 q = p / max(_Cell, 1e-3);
				float2 cellId = floor(q);
				float2 local = q - cellId;

				float tick = floor(_Time.y * _Switch);
				float t = (_Switch > 0.001) ? tick / _Switch : _Time.y;
				int2 ci = (int2)cellId;
				uint cellSeed = Pcg((uint)ci.x + Pcg((uint)ci.y));
				uint s0 = cellSeed;
				float h0 = Rand(s0);
				float epoch = floor(t / max(_Life, 0.05) + h0);
				uint s = Pcg(cellSeed ^ (uint)(int)epoch);

				float present = Rand(s);
				if (present >= _Amount * _Density * cover) discard;

				float mark = floor(Rand(s) * 8.0);
				float take = (_Switch > 0.001) ? fmod(tick + floor(h0 * 4.0), 4.0) : 0.0;

				// slight jitter/scale inside the cell
				float sc = lerp(0.75, 1.0, Rand(s));
				float2 off = (float2(Rand(s), Rand(s)) - 0.5) * (1.0 - sc);
				float2 uv = (local - 0.5 - off) / sc + 0.5;
				if (any(uv < 0.0) || any(uv > 1.0)) discard;

				// Keep the bilinear footprint inside this mark's tile of the atlas (no bleeding from
				// the neighbours), then pick the tile. The uv jumps from cell to cell and the atlas
				// has no mips, so sample level 0 explicitly (no derivatives across the jump).
				float2 inset = _Scribbles_TexelSize.xy * float2(4.0, 2.0);   // half a texel, in tile units
				uv = clamp(uv, inset, 1.0 - inset);
				uv = (uv + float2(mark, take)) * float2(0.125, 0.25);

				half4 sc4 = SAMPLE_TEXTURE2D_LOD(_Scribbles, sampler_Scribbles, uv, 0);
				half ink = max(max(sc4.r, sc4.g), sc4.b) * sc4.a;
				return half4(_Color.rgb, saturate(ink * _Color.a));
			}
			ENDHLSL
		}
	}
	FallBack Off
}
