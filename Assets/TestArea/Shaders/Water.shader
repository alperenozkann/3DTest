Shader "TestArea/Water"
{
    Properties
    {
        _Shallow ("Shallow", Color) = (0.20,0.30,0.22,1)
        _Deep ("Deep", Color) = (0.018,0.045,0.040,1)
        _Clarity ("Visibility (m)", Float) = 0.75
        _Ripple ("Ripple strength", Range(0,1)) = 0.055
        _Scale ("Ripple scale", Float) = 1.3
        _Speed ("Ripple speed", Float) = 0.35
        _Refraction ("Refraction", Range(0,0.2)) = 0.045
        _Smoothness ("Smoothness", Range(0,1)) = 0.94
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-10" }
        Pass
        {
            Name "ForwardLit" Tags { "LightMode"="UniversalForward" } ZWrite Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Shallow, _Deep; float _Clarity, _Ripple, _Scale, _Speed, _Refraction; half _Smoothness;
            CBUFFER_END
            struct V2F { float4 positionCS:SV_POSITION; float3 positionWS:TEXCOORD0; float fog:TEXCOORD1; };
            V2F vert(float4 p:POSITION) { V2F o; o.positionWS = TransformObjectToWorld(p.xyz); o.positionCS = TransformWorldToHClip(o.positionWS); o.fog = ComputeFogFactor(o.positionCS.z); return o; }
            float2 H2(float2 p) { p = float2(dot(p, float2(127.1, 311.7)), dot(p, float2(269.5, 183.3))); return frac(sin(p) * 43758.5453) * 2 - 1; }
            float Noise(float2 p) { float2 i = floor(p), f = frac(p), u = f * f * f * (f * (f * 6 - 15) + 10); return lerp(lerp(dot(H2(i), f), dot(H2(i + float2(1,0)), f - float2(1,0)), u.x), lerp(dot(H2(i + float2(0,1)), f - float2(0,1)), dot(H2(i + 1), f - 1), u.x), u.y); }
            float Waves(float2 p) { float t = _Time.y * _Speed; return Noise(p * _Scale + float2(t, t * 0.6)) * 0.55 + Noise(p * _Scale * 2.3 + float2(-t * 1.1, t * 0.8)) * 0.30 + Noise(p * _Scale * 5.1 + float2(t * 0.7, -t * 1.3)) * 0.15; }
            half4 frag(V2F i) : SV_Target
            {
                float2 p = i.positionWS.xz; float far = distance(i.positionWS, _WorldSpaceCameraPos), calm = _Ripple * lerp(1, 0.35, saturate(far / 45)) * (0.45 + 0.9 * saturate(Noise(p * 0.16 + _Time.y * 0.03) + 0.5)); float e = 0.03, h = Waves(p); float3 N = normalize(float3(-(Waves(p + float2(e, 0)) - h) / e * calm, 1, -(Waves(p + float2(0, e)) - h) / e * calm)); float3 V = GetWorldSpaceNormalizeViewDir(i.positionWS);
                float2 uv = GetNormalizedScreenSpaceUV(i.positionCS); float eye = i.positionCS.w, raw = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams), depth0 = max(0, raw - eye);
                float2 uv2 = uv + N.xz * _Refraction * saturate(depth0 * 1.5); float behind = LinearEyeDepth(SampleSceneDepth(uv2), _ZBufferParams); if (behind < eye) { uv2 = uv; behind = raw; }
                float path = max(0, behind - eye), vertical = path * abs(V.y) + path * 0.25; half murk = 1 - exp(-vertical / _Clarity);
                half3 under = SampleSceneColor(uv2); Light l = GetMainLight(TransformWorldToShadowCoord(i.positionWS), i.positionWS, half4(1,1,1,1)); half3 lit = l.color * l.shadowAttenuation * saturate(l.direction.y) * 0.45 + SampleSH(float3(0,1,0)) * 0.8;
                half3 body = lerp(under * lerp(1, _Shallow.rgb * 2.2, saturate(murk * 1.4)), lerp(_Shallow.rgb * 0.35, _Deep.rgb, saturate(vertical / (_Clarity * 2))) * lit, murk);
                half F = 0.02 + 0.98 * pow(1 - saturate(dot(N, V)), 5); float3 R = reflect(-V, N); R.y = abs(R.y); half3 refl = GlossyEnvironmentReflection(R, i.positionWS, 1 - _Smoothness, 1, uv);
                half3 col = lerp(body, refl, F); float3 H = normalize(V + l.direction); col += l.color * l.shadowAttenuation * pow(saturate(dot(N, H)), 700) * 6 * F * 4;
                half edge = saturate(depth0 / 0.10); col = lerp(under, col, smoothstep(0, 1, edge)); return half4(MixFog(col, i.fog), 1);
            }
            ENDHLSL
        }
    }
}
