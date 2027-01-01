Shader "TestArea/Hills"
{
    Properties
    {
        _Near ("Near colour", Color) = (0.10,0.15,0.09,1)
        _Far ("Haze colour", Color) = (0.62,0.72,0.84,1)
        _HazeStart ("Haze start (m)", Float) = 90
        _HazeEnd ("Haze end (m)", Float) = 620
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry+10" }
        Pass
        {
            Name "ForwardLit" Tags { "LightMode"="UniversalForward" } Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Near, _Far; float _HazeStart, _HazeEnd;
            CBUFFER_END
            struct V2F { float4 positionCS:SV_POSITION; float3 ws:TEXCOORD0; float3 n:TEXCOORD1; };
            V2F vert(float4 p:POSITION, float3 n:NORMAL) { V2F o; o.ws = TransformObjectToWorld(p.xyz); o.positionCS = TransformWorldToHClip(o.ws); o.n = TransformObjectToWorldNormal(n); return o; }
            float H(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float Noise(float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f); return lerp(lerp(H(i), H(i + float2(1,0)), f.x), lerp(H(i + float2(0,1)), H(i + 1), f.x), f.y); }
            half4 frag(V2F i) : SV_Target
            {
                float g = Noise(i.ws.xz * 0.35 + i.ws.y * 0.2) * 0.5 + Noise(i.ws.xz * 0.09) * 0.3 + Noise(i.ws.xz * 1.1 + i.ws.y) * 0.2; Light l = GetMainLight(); half3 c = _Near.rgb * (0.45 + g * 1.1) * (l.color * (saturate(dot(normalize(i.n), l.direction)) * 0.55 + 0.12) + SampleSH(float3(0,1,0)) * 0.7);
                float d = distance(i.ws, _WorldSpaceCameraPos), haze = saturate((d - _HazeStart) / (_HazeEnd - _HazeStart)); haze = pow(haze, 0.55); return half4(lerp(c, _Far.rgb, haze), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly" Tags { "LightMode"="DepthOnly" } ZWrite On ColorMask R Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Near, _Far; float _HazeStart, _HazeEnd;
            CBUFFER_END
            float4 vert(float4 p:POSITION) : SV_POSITION { return TransformObjectToHClip(p.xyz); }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
