// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// What's inside a body, seen through a hole (GillaWounds, GillaGoreAssets): bones and meat drawn
// with a photo projected from the mesh's shape, kept pale, bloodied toward a break; back faces
// (a bone's hollow inside) are marrow. Lit as the inside of a hole, as Gilla/GoreCrater is.
// A drill's carve takes it away. Rebuilt from the shipped build.
//
// Mesh channels (GillaWounds):
//   uv0  x   = > 0.5: a speckled piece (the photo broken up finely, its blood in patches)
//          y = how bloody it is here (toward a break)
//   uv1  xyz = the middle of the hole's mouth (object), w = its radius (object)
//   uv2  x   = depth down the hole (0 the mouth, 1 the bottom), y = 0..1 toward the break's edge
//   uv3  xyz = the way into the hole (object)

Shader "Gilla/GoreInside" {
	Properties {
		[MainTexture] _BaseMap ("Photo", 2D) = "white" {}
		_Tile ("Photo Repeats (per unit of the body)", Float) = 9
		_Pale ("How Light the Photo Is Kept", Float) = 0.7
		_Soak ("How Bloody It Is Away From a Break", Float) = 0.28
		_Bump ("How Much the Photo Stands Out", Float) = 0.008
		_Wet ("How Wet", Range(0, 1)) = 0.15
		_Marrow ("Inside", Color) = (0.13,0.025,0.02,1)
		[NoScaleOffset] _WoundNoise ("What Breaks the Blood Up", 2D) = "gray" {}
		_DownThere ("Light From All Round at the Bottom", Range(0, 1)) = 0.3
		_Bounce ("Light Bouncing Round Inside", Range(0, 2)) = 0.85
		_Open ("Out in the Open, Not Down a Hole (GillaRip: lit as any surface is)", Range(0, 1)) = 0
		_CarveOn ("A Drill's Carving: Gone Where It's Carved (GillaWounds.CarveUniforms)", Float) = 0
		[HideInInspector] _CarveField ("Drill Carve: How Far From Where the Drill's Been (GillaWounds.Carve)", 3D) = "white" {}
		_CarveMin ("Drill Carve: The Box's Corner, Its Cubes' Size", Vector) = (0,0,0,0)
		_CarveSize ("Drill Carve: One Over the Box's Size, the Drill's Radius", Vector) = (0,0,0,0)
	}
	SubShader {
		Tags { "RenderType"="Opaque" "Queue"="Geometry+1" "RenderPipeline"="UniversalPipeline" }

		// The build has only this pass: no shadow, depth or Meta pass.
		Pass {
			Name "ForwardLit"
			Tags { "LightMode"="UniversalForward" }
			Cull Off
			ZWrite On
			ZTest LEqual

			HLSLPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
			#pragma multi_compile_fog
			#pragma multi_compile_instancing

			#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
			CBUFFER_START(UnityPerMaterial)
				float4 _BaseMap_ST;     // unused, kept for the build's layout
				float _Tile;
				float _Bump;
				float _Pale;
				float _Soak;
				half _Wet;
				half _DownThere;
				half _Bounce;
				half _Open;
				half4 _Marrow;
				half _CarveOn;
				float4 _CarveMin;
				float4 _CarveSize;
			CBUFFER_END
			TEXTURE2D(_BaseMap);    SAMPLER(sampler_BaseMap);
			TEXTURE2D(_WoundNoise); SAMPLER(sampler_WoundNoise);
			TEXTURE3D(_CarveField); SAMPLER(sampler_CarveField);
			#include "GillaGoreWall.hlsl"

			struct Attributes {
				float4 positionOS : POSITION;
				float3 normalOS : NORMAL;
				float2 kind : TEXCOORD0;
				float4 mouth : TEXCOORD1;
				float2 depthBreak : TEXCOORD2;
				float3 wayIn : TEXCOORD3;
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};
			struct Varyings {
				float4 positionCS : SV_POSITION;
				float2 kind : TEXCOORD0;
				float3 positionWS : TEXCOORD1;
				float3 normalWS : TEXCOORD2;
				float fogFactor : TEXCOORD3;
				float4 mouth : TEXCOORD4;       // world: xyz middle, w radius
				float3 wayIn : TEXCOORD5;
				float2 depthBreak : TEXCOORD6;
				float3 positionOS : TEXCOORD7;
				float3 normalOS : TEXCOORD8;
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
				o.fogFactor = ComputeFogFactor(p.positionCS.z);
				o.kind = i.kind;
				o.positionWS = p.positionWS;
				o.normalWS = TransformObjectToWorldNormal(i.normalOS);
				o.mouth = float4(TransformObjectToWorld(i.mouth.xyz), i.mouth.w * length(GetObjectToWorldMatrix()[0].xyz));
				o.wayIn = TransformObjectToWorldDir(i.wayIn);
				o.depthBreak = i.depthBreak;
				o.positionOS = i.positionOS.xyz;
				o.normalOS = i.normalOS;
				return o;
			}

			half4 frag(Varyings i, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target {
				UNITY_SETUP_INSTANCE_ID(i);
				UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

				// a drill's carve: gone within 0.2 radii of where the drill's been
				float3 uvw;
				if (_CarveOn > 0.5h && _CarveSize.w > 0.0 && GoreInCarveBox(i.positionOS, uvw))
					clip(GoreCarveDistance(GoreCarveRaw(uvw)) - 0.2);

				// ---- the photo, projected along the object axes (a mip softer than usual)
				float3 w = GoreProjWeights(i.normalOS);
				float3 p = i.positionOS * _Tile;
				half3 photo = SAMPLE_TEXTURE2D_BIAS(_BaseMap, sampler_BaseMap, p.yz, 1.0).rgb * w.x
				            + SAMPLE_TEXTURE2D_BIAS(_BaseMap, sampler_BaseMap, p.xz, 1.0).rgb * w.y
				            + SAMPLE_TEXTURE2D_BIAS(_BaseMap, sampler_BaseMap, p.xy, 1.0).rgb * w.z;
				float height = dot(photo, half3(0.3h, 0.59h, 0.11h)) * _Bump;
				half3 pale = photo * _Pale;
				bool speckled = i.kind.x > 0.5;
				if (speckled)
					pale *= GorePatches(GoreNoise(i.positionOS, w, 70.0, 0.0), 0.22h) * 0.55h + 0.45h;

				// ---- blood: toward the break and where the mesh says, patchy away from it
				half patches = GorePatches(GoreNoise(i.positionOS, w, 9.0, 2.0), 0.24h);
				half towardBreak = smoothstep(0.78h, 1.0h, half(i.depthBreak.y));
				half cover = speckled ? patches * 0.35h + 0.4h
				                      : max(patches * 0.36h + half(_Soak), max(towardBreak, half(i.kind.y)));
				half blood = max(GoreBloodAmount(GoreNoise(i.positionOS, w, 5.1, 2.0), cover), 0.15h);
				half spec = (1.0h - blood * 0.8075h) * _Wet;   // thin blood is the wettest

				float3 nGeo = normalize(i.normalWS);
				half3 albedo;
				if (!IS_FRONT_VFACE(face, true, false)) {
					// a back face: the hollow inside, marrow, mottled
					half mottle = (GoreNoise(i.positionOS, w, 37.0, 0.0) - 0.5h) * 0.7h + 0.5h;
					albedo = _Marrow.rgb * (mottle * 0.9h + 0.6h);
					nGeo = -nGeo;
				} else {
					half3 bloodCol = GoreBloodColour(GoreNoise(i.positionOS, w, 20.0, 1.0), cover);
					albedo = lerp(pale, bloodCol, blood * 0.95h);
				}

				half3 V = GetWorldSpaceNormalizeViewDir(i.positionWS);
				GoreWall s;
				s.positionWS = i.positionWS;
				s.normalWS = GoreBumpNormal(i.positionWS, nGeo, height, V);
				s.geoNormalWS = nGeo;
				s.viewDirWS = V;
				s.albedo = albedo;
				s.spec = spec;
				s.wayIn = normalize(i.wayIn);
				s.mouth = i.mouth;
				s.depth = saturate(half(i.depthBreak.x));
				half3 col = GoreWallLighting(s);

				col = MixFog(col, i.fogFactor);
				return half4(col, 1);
			}
			ENDHLSL
		}
	}
	FallBack Off
}
