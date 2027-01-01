Shader "TestArea/Foliage"
{
    Properties
    {
        _BaseMap ("Albedo (RGB) Alpha (A)", 2D) = "white" {}
        [Normal] _BumpMap ("Normal", 2D) = "bump" {}
        _BaseColor ("Tint", Color) = (1,1,1,1)
        _Cutoff ("Cutoff", Range(0,1)) = 0.4
        _Translucency ("Translucency", Range(0,2)) = 0.7
        _WindStrength ("Wind strength (m)", Float) = 0.05
        _WindHeight ("Wind full height (m)", Float) = 1
        _WindSpeed ("Wind speed", Float) = 1.6
        _RootDarken ("Root darkening", Range(0,1)) = 0
        _TintB ("Second tint (patches)", Color) = (1,1,1,1)
        _PatchSize ("Patch size (m)", Float) = 9
        _Saturation ("Saturation", Range(0,2)) = 1
        _Fade ("Fade out distance (m, 0 = off)", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="TransparentCutout" "Queue"="AlphaTest" }
        Cull Off
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST; half4 _BaseColor; half _Cutoff; half _Translucency; float _WindStrength; float _WindHeight; float _WindSpeed; half _RootDarken; half4 _TintB; float _PatchSize; half _Saturation; float _Fade;
        CBUFFER_END
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap); TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
        struct Attributes { float4 positionOS:POSITION; float3 normalOS:NORMAL; float4 tangentOS:TANGENT; float2 uv:TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
        half FoliageAlpha(half a, float2 uv)
        {
            float2 dx = ddx(uv * 1024.0), dy = ddy(uv * 1024.0);
            float mip = max(0, 0.5 * log2(max(dot(dx, dx), dot(dy, dy))));
            return a * (1 + mip * 0.22);
        }
        float3 WindWS(float3 ws, float3 os)
        {
            float k = saturate(os.y / _WindHeight); k *= k;
            float t = _Time.y * _WindSpeed;
            float gust = 0.55 + 0.45 * sin(dot(ws.xz, float2(0.11, 0.07)) - t * 0.6);
            float2 w = float2(sin(t + ws.x * 0.9 + ws.z * 0.4), cos(t * 0.8 + ws.z * 1.1)) * 0.6 + float2(sin(t * 3.1 + ws.x * 5 + ws.y * 3), sin(t * 2.7 + ws.z * 5)) * 0.18;
            ws.xz += (w + 0.35) * _WindStrength * k * gust;
            return ws;
        }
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
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            struct Varyings { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; float3 positionWS:TEXCOORD1; float3 normalWS:TEXCOORD2; float4 tangentWS:TEXCOORD3; float2 fogH:TEXCOORD4; };
            Varyings vert(Attributes v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Varyings o; float3 ws = WindWS(TransformObjectToWorld(v.positionOS.xyz), v.positionOS.xyz);
                o.positionWS = ws; o.positionCS = TransformWorldToHClip(ws); o.uv = v.uv;
                VertexNormalInputs n = GetVertexNormalInputs(v.normalOS, v.tangentOS); o.normalWS = n.normalWS; o.tangentWS = float4(n.tangentWS, v.tangentOS.w);
                o.fogH = float2(ComputeFogFactor(o.positionCS.z), saturate(v.positionOS.y / _WindHeight)); return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half4 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv) * _BaseColor; float2 pw = i.positionWS.xz / _PatchSize; half patchy = saturate(sin(pw.x * 2.1 + sin(pw.y * 1.7) * 1.3) * 0.32 + sin(pw.y * 2.9 + pw.x * 1.1 + 1.7) * 0.26 + sin(pw.x * 7.3 + pw.y * 5.9) * 0.12 + 0.5); c.rgb = lerp(dot(c.rgb, half3(0.21, 0.72, 0.07)).xxx, c.rgb, _Saturation) * lerp(1, _TintB.rgb, patchy);
                float away = _Fade > 0 ? saturate(distance(i.positionWS, _WorldSpaceCameraPos) / _Fade * 4 - 3) : 0; clip(FoliageAlpha(c.a, i.uv) - _Cutoff - away);
                half3 nt = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv));
                float3 N = normalize(i.normalWS); float3 T = normalize(i.tangentWS.xyz + 1e-4); float3 B = cross(N, T) * i.tangentWS.w;
                N = normalize(nt.x * T + nt.y * B + nt.z * N);
                float4 sc = TransformWorldToShadowCoord(i.positionWS);
                Light l = GetMainLight(sc, i.positionWS, half4(1,1,1,1));
                float3 V = GetWorldSpaceNormalizeViewDir(i.positionWS);
                half wrap = saturate((dot(N, l.direction) + 0.35) / 1.35);
                half back = pow(saturate(dot(V, -l.direction)), 3) * 0.8 + 0.2;
                half ao = 1;
                #if defined(_SCREEN_SPACE_OCCLUSION)
                ao = GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(i.positionCS)).indirectAmbientOcclusion;
                #endif
                half root = lerp(1 - _RootDarken, 1, i.fogH.y);
                half3 col = c.rgb * root * (l.color * l.shadowAttenuation * (wrap + _Translucency * back * half3(1.1, 1.15, 0.5)) + SampleSH(N) * ao);
                half3 H = normalize(V + l.direction); col += l.color * l.shadowAttenuation * pow(saturate(dot(N, H)), 24) * 0.05 * root;
                return half4(MixFog(col, i.fogH.x), 1);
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
            float3 _LightDirection;
            struct V2F { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; };
            V2F vert(Attributes v)
            {
                UNITY_SETUP_INSTANCE_ID(v); V2F o; float3 ws = WindWS(TransformObjectToWorld(v.positionOS.xyz), v.positionOS.xyz);
                o.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(ws, _LightDirection, _LightDirection))); o.uv = v.uv; return o;
            }
            half4 frag(V2F i) : SV_Target { clip(FoliageAlpha(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a, i.uv) - _Cutoff); return 0; }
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
            V2F vert(Attributes v) { UNITY_SETUP_INSTANCE_ID(v); V2F o; o.positionCS = TransformWorldToHClip(WindWS(TransformObjectToWorld(v.positionOS.xyz), v.positionOS.xyz)); o.uv = v.uv; return o; }
            half4 frag(V2F i) : SV_Target { clip(FoliageAlpha(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a, i.uv) - _Cutoff); return 0; }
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
            V2F vert(Attributes v) { UNITY_SETUP_INSTANCE_ID(v); V2F o; o.positionCS = TransformWorldToHClip(WindWS(TransformObjectToWorld(v.positionOS.xyz), v.positionOS.xyz)); o.uv = v.uv; o.n = TransformObjectToWorldNormal(v.normalOS); return o; }
            half4 frag(V2F i) : SV_Target { clip(FoliageAlpha(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a, i.uv) - _Cutoff); return half4(NormalizeNormalPerPixel(i.n), 0); }
            ENDHLSL
        }
    }
}
