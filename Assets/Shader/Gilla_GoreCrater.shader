// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// A wound's flesh walls (GillaWounds): a raw flesh photo projected from the mesh's shape, blood
// over it (a film, patches, pools where it faces up, more round the rim and at the bottom), lit
// as the inside of a hole. Saw cuts, drill carves and a sawn-off part's cut cut it back; a piece
// can lean toward a second bone (GillaWoundBend). Rebuilt from the shipped build.
//
// Mesh channels (GillaWounds):
//   uv0  xy  = a shift of the photo, so pieces don't repeat
//   uv1  xyz = the middle of the hole's mouth (object), w = its radius (object)
//   uv2  x   = depth down the hole (0 the mouth, 1 the bottom), y = how far under the skin
//   uv3  xyz = the way into the hole (object)
//   uv4  x   = how much the vertex follows the second bone (GillaWoundBend)
//   uv5  xyz = where the vertex is in the cut's space (saw kerf, drill carve, sawn-off plane)

Shader "Gilla/GoreCrater" {
	Properties {
		[MainTexture] _BaseMap ("Raw Flesh Photo", 2D) = "white" {}
		[MainColor] _BaseColor ("Tint", Color) = (1,1,1,1)
		_Bump ("How Much the Photo Stands Out", Float) = 0.02
		_Wet ("How Wet", Range(0, 1)) = 0.3
		_Tiles ("Photo Repeats (per unit of the body)", Float) = 6
		[NoScaleOffset] _WoundNoise ("What Breaks the Blood Up", 2D) = "gray" {}
		_DownThere ("Light From All Round at the Bottom", Range(0, 1)) = 0.3
		_Bounce ("Light Bouncing Round Inside", Range(0, 2)) = 0.85
		_Open ("Out in the Open, Not Down a Hole (GillaRip: lit as any surface is)", Range(0, 1)) = 0
		_Film ("Blood Everywhere", Range(0, 1)) = 0.52
		_Runs ("Blood In Patches", Range(0, 1)) = 0.4
		_Least ("Blood At the Least", Range(0, 1)) = 0.35
		_Pool ("Blood Where It Faces Up", Range(0, 1)) = 0.9
		_KerfOn ("A Saw's Cut's Wall: Only As Far As It's Cut (GillaWounds.Kerf)", Float) = 0
		_KerfC ("Saw Cut: Middle, Half Width", Vector) = (0,0,0,0)
		_KerfN ("Saw Cut: Across Its Plane, Half Length", Vector) = (1,0,0,1)
		_KerfD ("Saw Cut: The Way the Saw Went In, Half Depth", Vector) = (0,0,1,1)
		_CarveOn ("The Flesh in a Cut: Gone Where a Drill's Carved (GillaWounds.CarveUniforms)", Float) = 0
		[HideInInspector] _CarveField ("Drill Carve: How Far From Where the Drill's Been (GillaWounds.Carve)", 3D) = "white" {}
		_CarveMin ("Drill Carve: The Box's Corner, Its Cubes' Size", Vector) = (0,0,0,0)
		_CarveSize ("Drill Carve: One Over the Box's Size, the Drill's Radius", Vector) = (0,0,0,0)
		_TopUnder ("Cut This Far Under the Skin (Third UVs' y; a Drill's Walls: GillaWounds.CarveTopUnder)", Float) = 0.03
		_PushBack ("Drawn This Far Back (m; a Drill's Walls: GillaWounds.CarvePushBack)", Float) = 0.01
		_CutPlane ("A Part Sawn Off: Only Its Side of the Cut (Sixth UVs; GillaWounds.CarveSawn)", Vector) = (0,0,0,0)
		_Bends ("Some of It Follows a Second Bone (GillaWoundBend)", Float) = 0
	}
	SubShader {
		Tags { "RenderType"="Opaque" "Queue"="Geometry+1" "RenderPipeline"="UniversalPipeline" }

		// The build has only this pass: no shadow, depth or Meta pass.
		Pass {
			Name "ForwardLit"
			Tags { "LightMode"="UniversalForward" }
			Cull Back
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
				half4 _BaseColor;
				float _Bump;
				float _Tiles;
				half _Wet;
				half _DownThere;
				half _Bounce;
				half _Open;
				half _Film;
				half _Runs;
				half _Least;
				half _Pool;
				half _KerfOn;
				float4 _KerfC;
				float4 _KerfN;
				float4 _KerfD;
				half _CarveOn;
				float4 _CarveMin;
				float4 _CarveSize;
				float _TopUnder;
				float _PushBack;
				float4 _CutPlane;
				float _Bends;
			CBUFFER_END
			// GillaWoundBend sets this per renderer (property block), outside the material's buffer
			float4x4 _OtherBone;
			TEXTURE2D(_BaseMap);    SAMPLER(sampler_BaseMap);
			TEXTURE2D(_WoundNoise); SAMPLER(sampler_WoundNoise);
			TEXTURE3D(_CarveField); SAMPLER(sampler_CarveField);
			#include "GillaGoreWall.hlsl"

			struct Attributes {
				float4 positionOS : POSITION;
				float3 normalOS : NORMAL;
				float2 photoShift : TEXCOORD0;
				float4 mouth : TEXCOORD1;
				float2 depthUnder : TEXCOORD2;
				float3 wayIn : TEXCOORD3;
				float2 bend : TEXCOORD4;
				float3 cutPos : TEXCOORD5;
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};
			struct Varyings {
				float4 positionCS : SV_POSITION;
				float2 photoShift : TEXCOORD0;
				float3 positionWS : TEXCOORD1;
				float3 normalWS : TEXCOORD2;
				float fogFactor : TEXCOORD3;
				float4 mouth : TEXCOORD4;       // world: xyz middle, w radius
				float3 wayIn : TEXCOORD5;
				float2 depthUnder : TEXCOORD6;
				float3 positionOS : TEXCOORD7;
				float3 normalOS : TEXCOORD8;
				float3 cutPos : TEXCOORD9;
				UNITY_VERTEX_INPUT_INSTANCE_ID
				UNITY_VERTEX_OUTPUT_STEREO
			};

			Varyings vert(Attributes i) {
				Varyings o = (Varyings)0;
				UNITY_SETUP_INSTANCE_ID(i);
				UNITY_TRANSFER_INSTANCE_ID(i, o);
				UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

				float3 positionWS = TransformObjectToWorld(i.positionOS.xyz);
				if (_Bends > 0.5 && i.bend.x > 0.0)
					positionWS = lerp(positionWS, mul(_OtherBone, float4(i.positionOS.xyz, 1.0)).xyz, i.bend.x);
				float4 positionCS = TransformWorldToHClip(positionWS);

				// Depth as if _PushBack metres further from the eye (where it shows stays put),
				// so the walls lose to the skin they meet at the rim.
				float3 positionVS = TransformWorldToView(positionWS);
				positionVS.z -= _PushBack;
				float4 pushedCS = mul(UNITY_MATRIX_P, float4(positionVS, 1.0));
				o.positionCS = float4(positionCS.xy, pushedCS.z / pushedCS.w * positionCS.w, positionCS.w);
				o.fogFactor = ComputeFogFactor(positionCS.z);

				o.photoShift = i.photoShift;
				o.positionWS = positionWS;
				o.normalWS = TransformObjectToWorldNormal(i.normalOS);
				o.mouth = float4(TransformObjectToWorld(i.mouth.xyz), i.mouth.w * length(GetObjectToWorldMatrix()[0].xyz));
				o.wayIn = TransformObjectToWorldDir(i.wayIn);
				o.depthUnder = i.depthUnder;
				o.positionOS = i.positionOS.xyz;
				o.normalOS = i.normalOS;
				o.cutPos = i.cutPos;
				return o;
			}

			half4 frag(Varyings i) : SV_Target {
				UNITY_SETUP_INSTANCE_ID(i);
				UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

				// ---- what is cut away
				clip(i.depthUnder.y - _TopUnder);                     // above the cut's top: the skin's
				clip(dot(i.cutPos, _CutPlane.xyz) - _CutPlane.w);     // a sawn-off part: only its side
				if (_KerfOn > 0.5h) {
					// a saw's cut: only as far as the saw has gone (across its length and its depth)
					float3 q = i.cutPos - _KerfC.xyz;
					float along = abs(dot(q, cross(_KerfN.xyz, _KerfD.xyz))) / max(_KerfN.w, 1e-5);
					float deep = abs(dot(q, _KerfD.xyz)) / max(_KerfD.w, 1e-5);
					clip(1.0 - max(along, deep));
				}
				float3 cutDx = ddx(i.cutPos);
				float3 cutDy = ddy(i.cutPos);
				float3 uvw;
				if (_CarveOn > 0.5h && _CarveSize.w > 0.0 && GoreInCarveBox(i.cutPos, uvw)) {
					// a drill's carve: gone within 0.2 radii of where the drill's been
					float keep = GoreCarveDistance(GoreCarveRaw(uvw)) - 0.2;
					if (keep >= 0.0 && keep < 0.06) {
						// just outside the edge: look round it along the surface, so thin slivers go too
						float3 t = cutDx * rsqrt(max(dot(cutDx, cutDx), 1e-16));
						float3 b = cross(cross(cutDx, cutDy), t);
						b *= rsqrt(max(dot(b, b), 1e-16));
						float r = _CarveSize.w * 0.6;
						float raw = max(GoreCarveRaw(saturate((i.cutPos + t * r - _CarveMin.xyz) * _CarveSize.xyz)), 0.0);
						raw = max(raw, GoreCarveRaw(saturate((i.cutPos - t * r - _CarveMin.xyz) * _CarveSize.xyz)));
						raw = max(raw, GoreCarveRaw(saturate((i.cutPos + b * r - _CarveMin.xyz) * _CarveSize.xyz)));
						raw = max(raw, GoreCarveRaw(saturate((i.cutPos - b * r - _CarveMin.xyz) * _CarveSize.xyz)));
						if (GoreCarveDistance(raw) < 0.2)
							keep = -1.0;
					}
					clip(keep);
				}

				// ---- the flesh photo, projected along the object axes and shifted per piece
				float3 w = GoreProjWeights(i.normalOS);
				float3 p = i.positionOS * _Tiles;
				float2 shift = i.photoShift;
				half3 photo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, p.yz + shift).rgb * w.x
				            + SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, p.xz + shift.yx).rgb * w.y
				            + SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, p.xy - shift).rgb * w.z;
				half3 flesh = photo * _BaseColor.rgb * 0.55h;

				float3 nGeo = normalize(i.normalWS);
				half3 V = GetWorldSpaceNormalizeViewDir(i.positionWS);
				float height = dot(flesh, half3(0.3h, 0.59h, 0.11h)) * _Bump;
				float3 N = GoreBumpNormal(i.positionWS, nGeo, height, V);

				// ---- blood: a film, patches, pools facing up, and more at the rim and the bottom
				half depth = saturate(half(i.depthUnder.x));
				half atRim = 1.0h - smoothstep(0.0h, 0.3h, depth);
				half atBottom = smoothstep(0.35h, 0.85h, depth);
				half facingUp = smoothstep(0.35h, 0.9h, half(N.y));
				half patches = GorePatches(GoreNoise(i.positionOS, w, 9.0, 0.0), 0.24h);
				half cover = max(max(_Runs * patches + _Film, _Pool * facingUp), max(atBottom, atRim));
				half3 bloodCol = GoreBloodColour(GoreNoise(i.positionOS, w, 20.0, 0.0), cover);
				half blood = max(GoreBloodAmount(GoreNoise(i.positionOS, w, 5.1, 0.0), cover), _Least);

				GoreWall s;
				s.positionWS = i.positionWS;
				s.normalWS = N;
				s.geoNormalWS = nGeo;
				s.viewDirWS = V;
				s.albedo = lerp(flesh, bloodCol, blood * 0.95h);
				s.spec = (1.0h - blood * 0.8075h) * _Wet;   // thin blood is the wettest
				s.wayIn = normalize(i.wayIn);
				s.mouth = i.mouth;
				s.depth = depth;
				half3 col = GoreWallLighting(s);

				col = MixFog(col, i.fogFactor);
				return half4(col, 1);
			}
			ENDHLSL
		}
	}
	FallBack Off
}
