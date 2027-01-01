Shader "Sandbox/Borgo Limewash"
{
    Properties { _Grain ("Weathering", Range(0, 1)) = 0.5 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half _Grain;
            CBUFFER_END

            struct Vertex
            {
                float4 position : POSITION;
                float3 normal : NORMAL;
                half4 color : COLOR;
            };

            struct Pixel
            {
                float4 clip : SV_POSITION;
                float3 world : TEXCOORD0;
                half3 normal : TEXCOORD1;
                half3 color : TEXCOORD2;
                half fog : TEXCOORD3;
            };

            Pixel Vert(Vertex v)
            {
                Pixel o;
                o.world = TransformObjectToWorld(v.position.xyz);
                o.clip = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(v.normal);
                o.color = v.color.rgb;
                o.fog = ComputeFogFactor(o.clip.z);
                return o;
            }

            float Hash(float2 p)
            {
                float3 q = frac(p.xyx * float3(0.1031, 0.1030, 0.0973));
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            float Noise(float2 p)
            {
                float2 cell = floor(p);
                float2 f = smoothstep(0, 1, frac(p));
                return lerp(lerp(Hash(cell), Hash(cell + float2(1, 0)), f.x),
                            lerp(Hash(cell + float2(0, 1)), Hash(cell + 1), f.x), f.y);
            }

            half4 Frag(Pixel i, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                half3 n = normalize(i.normal) * IS_FRONT_VFACE(face, 1, -1);
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    float4 shadowCoord = ComputeScreenPos(TransformWorldToHClip(i.world));
                #else
                    float4 shadowCoord = TransformWorldToShadowCoord(i.world);
                #endif
                Light sun = GetMainLight(shadowCoord);
                half3 direct = sun.color * saturate(dot(n, sun.direction)) * sun.shadowAttenuation;
                // Project the mottling onto the dominant plane of each flat face.
                float2 uv = abs(n.y) > 0.7 ? i.world.xz : (abs(n.x) > 0.7 ? i.world.zy : i.world.xy);
                float patina = Noise(uv * 1.3) + 0.5 * Noise(uv * 6) + 0.45 * Noise(uv * 40);
                half3 base = i.color * (1 + _Grain * (patina - 0.975));
                half3 light = SampleSH(n) + direct;
                return half4(MixFog(base * light, i.fog), 1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
}
