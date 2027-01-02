// Light that shows where weapons hit, in three kinds. Reach: the far side of a ball, as a faint
// outline with a line around its middle. Line: fades towards both sides. End: a white ball with a coloured edge.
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

                // One thin line at the height of the chest, and a hint of the outline. More gets in the way.
                half middle = 1 - smoothstep(0.008, 0.014, abs(normal.y));
                half outline = pow(1 - facing, 4);
                return half4(_Color.rgb, _Color.a * saturate(0.015 + 0.4 * middle + 0.3 * outline));
            }
            ENDHLSL
        }
    }
}
