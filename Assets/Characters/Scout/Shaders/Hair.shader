Shader "Scout/Hair"
{
    Properties
    {
        _BaseMap ("Albedo (RGB) Alpha (A)", 2D) = "white" {}
        [Normal] _BumpMap ("Strands", 2D) = "bump" {}
        _BaseColor ("Tint", Color) = (1,1,1,1)
        _NormalStrength ("Strand relief", Range(0,2)) = 0.8
        _Cutoff ("Alpha cut", Range(0,1)) = 0.42
        _Shine ("Upper highlight", Range(0,1)) = 0.16
        _ShineWidth ("Upper highlight sharpness", Range(4,200)) = 70
        _Glow ("Lower, hair-coloured highlight", Range(0,2)) = 0.55
        _GlowWidth ("Lower highlight sharpness", Range(2,80)) = 16
        _Shift ("Highlight shift", Range(-0.5,0.5)) = 0.10
        _Wrap ("Light through the hair", Range(0,1)) = 0.35
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="TransparentCutout" "Queue"="AlphaTest" }
        Cull Off
        HLSLINCLUDE
        #pragma target 4.5
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST; half4 _BaseColor; half _NormalStrength, _Cutoff, _Shine, _ShineWidth, _Glow, _GlowWidth, _Shift, _Wrap;
        CBUFFER_END
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap); TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
        // The mesh tangent runs along the hair.
        struct Attributes { float4 positionOS:POSITION; float3 normalOS:NORMAL; float4 tangentOS:TANGENT; float2 uv:TEXCOORD0; half4 color:COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
        void Cut(float2 uv) { clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).a - _Cutoff); }
        ENDHLSL

        Pass
        {
            Name "ForwardLit" Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _LIGHT_LAYERS
            struct Varyings { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; float3 positionWS:TEXCOORD1; float3 normalWS:TEXCOORD2; float3 strandWS:TEXCOORD3; half4 color:TEXCOORD4; float fog:TEXCOORD5; };
            Varyings vert(Attributes v)
            {
                UNITY_SETUP_INSTANCE_ID(v); Varyings o; o.positionWS = TransformObjectToWorld(v.positionOS.xyz); o.positionCS = TransformWorldToHClip(o.positionWS); o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS); o.strandWS = TransformObjectToWorldDir(v.tangentOS.xyz); o.color = v.color; o.fog = ComputeFogFactor(o.positionCS.z); return o;
            }

            half Strand(half3 T, half3 H, half power) { half d = dot(T, H); return smoothstep(-1, 0, d) * pow(saturate(sqrt(saturate(1 - d * d))), power); }

            half3 Lit(Light l, half3 N, half3 T1, half3 T2, half3 V, half3 albedo)
            {
                half nl = dot(N, l.direction); half3 H = normalize(l.direction + V); half face = saturate(nl * 0.75 + 0.25);
                half3 col = albedo * saturate((nl + _Wrap) / ((1 + _Wrap) * (1 + _Wrap)));
                col += (Strand(T1, H, _ShineWidth) * _Shine * half3(1, 0.93, 0.86) * 0.35 + Strand(T2, H, _GlowWidth) * _Glow * albedo) * face;
                return col * l.color * (l.distanceAttenuation * l.shadowAttenuation);
            }

            half4 frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                half4 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv); clip(c.a - _Cutoff);
                float3 G = normalize(i.normalWS) * (front ? 1 : -1), T = normalize(i.strandWS - G * dot(i.strandWS, G) * 0.5); float3 across = normalize(cross(G, T));
                half3 nt = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv), _NormalStrength); float3 N = normalize(nt.x * across + nt.y * T + nt.z * G);
                half3 albedo = c.rgb * _BaseColor.rgb * i.color.r * lerp(half3(0.93, 0.97, 1.02), half3(1.10, 1.02, 0.95), i.color.g);
                half tone = dot(c.rgb, half3(0.3, 0.6, 0.1)); half sway = (tone - 0.12) * 0.9; half3 T1 = normalize(T + N * (_Shift + sway)), T2 = normalize(T + N * (_Shift - 0.16 + sway));
                half3 V = GetWorldSpaceNormalizeViewDir(i.positionWS);
                InputData inputData = (InputData)0; inputData.positionWS = i.positionWS; inputData.positionCS = i.positionCS; inputData.normalWS = N; inputData.viewDirectionWS = V; inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS); inputData.shadowCoord = TransformWorldToShadowCoord(i.positionWS); inputData.shadowMask = half4(1, 1, 1, 1);
                half occlusion = 1, direct = 1;
                #if defined(_SCREEN_SPACE_OCCLUSION)
                AmbientOcclusionFactor ao = GetScreenSpaceAmbientOcclusion(inputData.normalizedScreenSpaceUV); occlusion = ao.indirectAmbientOcclusion; direct = ao.directAmbientOcclusion;
                #endif
                uint layers = GetMeshRenderingLayer(); half3 col = SampleSH(normalize(N + G * 0.5)) * albedo * occlusion * lerp(0.55, 1, i.color.r);
                Light sun = GetMainLight(inputData.shadowCoord, i.positionWS, inputData.shadowMask);
                #if defined(_LIGHT_LAYERS)
                if (IsMatchingLightLayer(sun.layerMask, layers))
                #endif
                col += Lit(sun, N, T1, T2, V, albedo) * direct;
                #if defined(_ADDITIONAL_LIGHTS)
                uint count = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    Light l = GetAdditionalLight(lightIndex, i.positionWS, inputData.shadowMask);
                    #if defined(_LIGHT_LAYERS)
                    if (IsMatchingLightLayer(l.layerMask, layers))
                    #endif
                    col += Lit(l, N, T1, T2, V, albedo) * direct;
                LIGHT_LOOP_END
                #endif
                col *= front ? 1 : 0.5; // the side turned to head and neck gets little light
                return half4(MixFog(col, i.fog), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster" Tags { "LightMode"="ShadowCaster" } ZWrite On ColorMask 0
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            float3 _LightDirection, _LightPosition;
            struct V2F { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; };
            V2F vert(Attributes v)
            {
                UNITY_SETUP_INSTANCE_ID(v); V2F o; float3 ws = TransformObjectToWorld(v.positionOS.xyz), n = TransformObjectToWorldNormal(v.normalOS);
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                float3 l = normalize(_LightPosition - ws);
                #else
                float3 l = _LightDirection;
                #endif
                o.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(ws, n, l))); o.uv = TRANSFORM_TEX(v.uv, _BaseMap); return o;
            }
            half4 frag(V2F i) : SV_Target { Cut(i.uv); return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly" Tags { "LightMode"="DepthOnly" } ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            struct V2F { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; };
            V2F vert(Attributes v) { UNITY_SETUP_INSTANCE_ID(v); V2F o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); o.uv = TRANSFORM_TEX(v.uv, _BaseMap); return o; }
            half4 frag(V2F i) : SV_Target { Cut(i.uv); return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals" Tags { "LightMode"="DepthNormals" } ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            struct V2F { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; float3 n:TEXCOORD1; };
            V2F vert(Attributes v) { UNITY_SETUP_INSTANCE_ID(v); V2F o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); o.uv = TRANSFORM_TEX(v.uv, _BaseMap); o.n = TransformObjectToWorldNormal(v.normalOS); return o; }
            half4 frag(V2F i, bool front : SV_IsFrontFace) : SV_Target { Cut(i.uv); return half4(NormalizeNormalPerPixel(i.n) * (front ? 1 : -1), 0); }
            ENDHLSL
        }
    }
}
