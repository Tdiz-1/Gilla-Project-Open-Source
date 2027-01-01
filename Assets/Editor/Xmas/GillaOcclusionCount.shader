// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Editor only (GillaOcclusionVerify): while _GillaOccCountOn is 1, every mesh the camera draws (one that got past the
// frustum and occlusion culling, wherever it lands) puts one pure white pixel in its own slot (pixel _Id of a 256-wide
// target), so the check can count how many meshes occlusion culling saves. Draws nothing otherwise.
Shader "Hidden/GillaOcclusionCount"
{
    Properties
    {
        _Id ("Id", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            ZTest Always
            ZWrite Off
            Cull Off
            Blend One Zero
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma geometry Geom
            #pragma fragment Frag
            #pragma target 4.0
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float _Id;
            float _GillaOccCountOn;

            struct Attributes { float4 positionOS : POSITION; };
            struct V2G { float4 positionCS : SV_POSITION; };
            struct G2F { float4 positionCS : SV_POSITION; };

            V2G Vert(Attributes input)
            {
                V2G o;
                o.positionCS = float4(0, 0, 0.5, 1);
                return o;
            }

            // one tiny triangle over the middle of the mesh's slot, for its first triangle only
            [maxvertexcount(3)]
            void Geom(triangle V2G input[3], uint primitive : SV_PrimitiveID, inout TriangleStream<G2F> stream)
            {
                if (primitive != 0 || _GillaOccCountOn < 0.5) return;
                uint id = (uint)_Id;
                float2 middle = (float2(id % 256u, id / 256u) + 0.5) / 128.0 - 1.0;
                float pixel = 1.0 / 128.0;
                G2F o;
                o.positionCS = float4(middle + float2(-0.4, -0.4) * pixel, 0.5, 1);
                stream.Append(o);
                o.positionCS = float4(middle + float2(0.8, -0.4) * pixel, 0.5, 1);
                stream.Append(o);
                o.positionCS = float4(middle + float2(-0.4, 0.8) * pixel, 0.5, 1);
                stream.Append(o);
            }

            half4 Frag(G2F input) : SV_Target
            {
                return half4(1, 1, 1, 1);
            }
            ENDHLSL
        }
    }
}
