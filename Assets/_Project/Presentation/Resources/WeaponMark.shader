// Light that shows where weapons hit, in three kinds. Reach: the far side of a ball with a grid, so that its
// size is easy to read even from inside. Line: fades towards both sides. End: a white ball with a coloured edge.
Shader "Game/Weapon Mark"
{
    Properties
    {
        _Color ("Colour", Color) = (0.1, 0.85, 1, 1)
        _Kind ("0 reach, 1 line, 2 end", Float) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Hidden side", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Kind;
                half _Cull;
            CBUFFER_END

            struct Vertex
            {
                float4 position : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Pixel
            {
                float4 clip : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 ball : TEXCOORD1;
                float2 uv : TEXCOORD2;
            };

            Pixel Vert(Vertex v)
            {
                Pixel o;
                o.world = TransformObjectToWorld(v.position.xyz);
                o.clip = TransformWorldToHClip(o.world);
                if (_Kind > 1.5)
                {
                    // Drawn where it is, but 1 m nearer, or what was hit would hide it.
                    float4 nearer = TransformWorldToHClip(o.world + GetWorldSpaceNormalizeViewDir(o.world));
                    o.clip.z = nearer.z / nearer.w * o.clip.w;
                }

                o.ball = v.position.xyz;
                o.uv = v.uv;
                return o;
            }

            // 1 on a grid line, and about two pixels wide at least.
            half Grid(float angle, float lines, float width)
            {
                float place = angle * lines / TWO_PI;
                float away = abs(frac(place + 0.5) - 0.5) / lines * TWO_PI;
                return 1 - smoothstep(width, width * 1.5, away);
            }

            half4 Frag(Pixel i) : SV_Target
            {
                if (_Kind > 0.5 && _Kind < 1.5)
                {
                    half across = 1 - abs(i.uv.y * 2 - 1);
                    return half4(_Color.rgb, _Color.a * across * across);
                }

                // The ball is round, whatever its faces are.
                float3 normal = normalize(i.ball);
                half facing = abs(dot(normalize(TransformObjectToWorldDir(normal)), GetWorldSpaceNormalizeViewDir(i.world)));
                if (_Kind > 1.5)
                {
                    return half4(lerp(_Color.rgb, half3(1, 1, 1), smoothstep(0.55, 0.75, facing)), _Color.a);
                }

                float level = sqrt(saturate(1 - normal.y * normal.y));
                half grid = Grid(asin(clamp(normal.y, -1, 1)), 12, 0.012);

                // Lines from pole to pole keep their width, and end before they meet.
                grid = max(grid, Grid(atan2(normal.x, normal.z), 12, 0.012 / max(level, 0.05)) * step(0.3, level));
                half outline = pow(1 - facing, 3);
                return half4(_Color.rgb, _Color.a * saturate(0.14 + 0.5 * grid + 0.7 * outline));
            }
            ENDHLSL
        }
    }
}
