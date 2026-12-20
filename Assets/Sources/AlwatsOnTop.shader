Shader "Custom/AlwaysOnTop"
{
    Properties
    {
        _Color ("Main Color", Color) = (0,0,0,1)
        _Darkness ("Darkness Boost", Range(1,5)) = 2
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline"="UniversalPipeline"
            "Queue"="Overlay"
            "RenderType"="Transparent"
        }

        Pass
        {
            Name "AlwaysOnTop"
            Tags { "LightMode"="UniversalForward" }

            ZWrite Off
            ZTest Always
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
            };

            half4 _Color;
            float _Darkness;

            Varyings vert (Attributes v)
            {
                Varyings o;
                o.positionHCS = TransformObjectToHClip(v.positionOS.xyz);
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                // 强制线性空间压暗（关键）
                half3 col = _Color.rgb;
                col = pow(col, _Darkness);   // Darkness 越大越黑
                return half4(col, _Color.a);
            }
            ENDHLSL
        }
    }
}
