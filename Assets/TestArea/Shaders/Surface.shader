Shader "TestArea/Surface"
{
    Properties
    {
        _BaseMap ("Albedo", 2D) = "white" {}
        [Normal] _BumpMap ("Normal", 2D) = "bump" {}
        _MaskMap ("AO (R) Roughness (G) Metal (B)", 2D) = "white" {}
        _BaseColor ("Tint", Color) = (1,1,1,1)
        _NormalStrength ("Normal strength", Range(0,2)) = 1
        _RoughMin ("Roughness at 0", Range(0,1)) = 0
        _RoughMax ("Roughness at 1", Range(0,1)) = 1
        _Metal ("Metal amount", Range(0,1)) = 0
        _Saturation ("Saturation", Range(0,2)) = 1
        _Flatten ("Calm the pattern", Range(0,1)) = 0
        _Average ("Average colour", Color) = (0.6,0.6,0.6,1)
        _VertexTint ("Use vertex colour", Range(0,1)) = 0
        _MossColor ("Moss colour", Color) = (0.17,0.20,0.06,1)
        _Moss ("Moss on top faces", Range(0,1)) = 0
        _Tiling ("Triplanar tiles per metre", Float) = 0.4
        [HDR] _EmissionColor ("Emission", Color) = (0,0,0,1)
        _EmberCut ("Glow only where the pattern is darker than", Range(0,0.3)) = 0
        [Toggle(_TRIPLANAR)] _Triplanar ("Triplanar", Float) = 0
        [Toggle(_STRAW)] _Straw ("Ragged straw ends", Float) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Cull [_Cull]
        HLSLINCLUDE
        #pragma target 4.5
        #pragma shader_feature_local _TRIPLANAR
        #pragma shader_feature_local _STRAW
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST; half4 _BaseColor, _Average, _MossColor, _EmissionColor; half _NormalStrength, _RoughMin, _RoughMax, _Metal, _Saturation, _Flatten, _VertexTint, _Moss, _EmberCut; float _Tiling; half _Triplanar, _Straw, _Cull;
        CBUFFER_END
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap); TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap); TEXTURE2D(_MaskMap); SAMPLER(sampler_MaskMap);
        struct Attributes { float4 positionOS:POSITION; float3 normalOS:NORMAL; float4 tangentOS:TANGENT; float2 uv:TEXCOORD0; half4 color:COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
        float Hash(float n) { return frac(sin(n * 127.1) * 43758.5453); }
        void Ragged(float2 uv)
        {
            #if defined(_STRAW)
            float c = uv.x * 95.0, i = floor(c), len = Hash(i) * 0.62 + Hash(floor(c * 0.21)) * 0.30; float gap = abs(frac(c) - 0.5) * 2.0; clip(uv.y - len - max(0, gap - 0.62) * (1 - uv.y) * 1.8);
            #endif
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
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _LIGHT_LAYERS
            struct Varyings { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; float3 positionWS:TEXCOORD1; float3 normalWS:TEXCOORD2; float4 tangentWS:TEXCOORD3; half4 color:TEXCOORD4; float fog:TEXCOORD5; };
            Varyings vert(Attributes v)
            {
                UNITY_SETUP_INSTANCE_ID(v); Varyings o; o.positionWS = TransformObjectToWorld(v.positionOS.xyz); o.positionCS = TransformWorldToHClip(o.positionWS); o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                VertexNormalInputs n = GetVertexNormalInputs(v.normalOS, v.tangentOS); o.normalWS = n.normalWS; o.tangentWS = float4(n.tangentWS, v.tangentOS.w * GetOddNegativeScale()); o.color = v.color; o.fog = ComputeFogFactor(o.positionCS.z); return o;
            }
            half4 frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                Ragged(i.uv); float3 G = normalize(i.normalWS) * (front ? 1 : -1), N; half3 c, arm;
                #if defined(_TRIPLANAR)
                float3 w = pow(abs(G), 5); w /= dot(w, 1); float3 p = i.positionWS * _Tiling;
                c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, p.zy).rgb * w.x + SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, p.xz).rgb * w.y + SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, p.xy).rgb * w.z;
                arm = SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, p.zy).rgb * w.x + SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, p.xz).rgb * w.y + SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, p.xy).rgb * w.z;
                half3 nx = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, p.zy), _NormalStrength), ny = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, p.xz), _NormalStrength), nz = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, p.xy), _NormalStrength);
                N = normalize(float3(0, nx.y, nx.x) * w.x + float3(ny.x, 0, ny.y) * w.y + float3(nz.x, nz.y, 0) * w.z + G);
                #else
                c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb; arm = SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, i.uv).rgb;
                half3 nt = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv), _NormalStrength); float3 T = normalize(i.tangentWS.xyz + 1e-5); float3 B = cross(G, T) * i.tangentWS.w; N = normalize(nt.x * T + nt.y * B + nt.z * G);
                #endif
                half raw = dot(c, half3(0.21, 0.72, 0.07)); c = lerp(c, _Average.rgb, _Flatten); c = lerp(dot(c, half3(0.21, 0.72, 0.07)).xxx, c, _Saturation) * _BaseColor.rgb; c *= lerp(1, i.color.rgb * 2, _VertexTint);
                half grain = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.positionWS.xz * 0.23 + i.positionWS.y * 0.17).g, patchy = saturate(sin(i.positionWS.x * 1.7 + sin(i.positionWS.z * 2.3) * 1.4) * 0.35 + sin(i.positionWS.z * 1.1 + i.positionWS.y * 2.1) * 0.3 + 0.55);
                half moss = saturate((_Moss * saturate(N.y * 1.7 - 0.35) + i.color.a * _VertexTint * saturate(N.y * 0.6 + 0.62)) * (0.35 + patchy) * 1.5 - (1 - grain) * 0.35); c = lerp(c, _MossColor.rgb * (0.55 + grain * 1.1), moss);
                InputData d = (InputData)0; d.positionWS = i.positionWS; d.positionCS = i.positionCS; d.normalWS = N; d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.positionWS); d.shadowCoord = TransformWorldToShadowCoord(i.positionWS); d.fogCoord = i.fog; d.bakedGI = SampleSH(N); d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS); d.shadowMask = half4(1,1,1,1);
                SurfaceData s = (SurfaceData)0; s.albedo = c; s.metallic = arm.b * _Metal; s.smoothness = 1 - lerp(_RoughMin, _RoughMax, lerp(arm.g, 0.95, moss)); s.occlusion = arm.r; s.alpha = 1; s.normalTS = half3(0,0,1); s.emission = _EmissionColor.rgb;
                if (_EmberCut > 0) { half k = saturate(1 - raw / _EmberCut); s.emission *= k * sqrt(k) * (0.7 + 0.3 * sin(_Time.y * 2.1 + dot(i.positionWS, float3(19, 31, 23)))); }
                half4 col = UniversalFragmentPBR(d, s); return half4(MixFog(col.rgb, i.fog), 1);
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
                o.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(ws, n, l))); o.uv = v.uv; return o;
            }
            half4 frag(V2F i) : SV_Target { Ragged(i.uv); return 0; }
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
            V2F vert(Attributes v) { UNITY_SETUP_INSTANCE_ID(v); V2F o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); o.uv = v.uv; return o; }
            half4 frag(V2F i) : SV_Target { Ragged(i.uv); return 0; }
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
            V2F vert(Attributes v) { UNITY_SETUP_INSTANCE_ID(v); V2F o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); o.uv = v.uv; o.n = TransformObjectToWorldNormal(v.normalOS); return o; }
            half4 frag(V2F i) : SV_Target { Ragged(i.uv); return half4(NormalizeNormalPerPixel(i.n), 0); }
            ENDHLSL
        }
        Pass
        {
            Name "Meta" Tags { "LightMode"="Meta" } Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/MetaInput.hlsl"
            struct MetaIn { float4 positionOS:POSITION; float2 uv:TEXCOORD0; float2 uv1:TEXCOORD1; float2 uv2:TEXCOORD2; half4 color:COLOR; };
            struct V2F { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; half4 color:TEXCOORD1; };
            V2F vert(MetaIn v) { V2F o; o.positionCS = UnityMetaVertexPosition(v.positionOS.xyz, v.uv1, v.uv2); o.uv = TRANSFORM_TEX(v.uv, _BaseMap); o.color = v.color; return o; }
            half4 frag(V2F i) : SV_Target
            {
                half3 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb; c = lerp(c, _Average.rgb, _Flatten) * _BaseColor.rgb * lerp(1, i.color.rgb * 2, _VertexTint);
                UnityMetaInput m = (UnityMetaInput)0; m.Albedo = c; m.Emission = _EmissionColor.rgb; return UnityMetaFragment(m);
            }
            ENDHLSL
        }
    }
}
