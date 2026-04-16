Shader "Custom/SunVisual" {
    Properties {
        [HDR] _SunColor("Core Color", Color) = (1, 0.5, 0, 1)
        [HDR] _GlowColor("Glow Color", Color) = (1, 0.2, 0, 1) // Deep saturated version
        _GlowPower("Glow Spread", Range(0.5, 10.0)) = 3.0
        _GlowIntensity("Glow Brightness", Range(0, 50)) = 5.0
    }
    SubShader {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass {
            ZWrite On
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct appdata {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
            };

            struct v2f {
                float4 posCS : SV_POSITION;
                float3 worldNormal : TEXCOORD0;
                float3 viewDir : TEXCOORD1;
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _SunColor;
                float4 _GlowColor;
                float _GlowPower;
                float _GlowIntensity;
            CBUFFER_END

            v2f vert (appdata v) {
                v2f o;
                o.posCS = TransformObjectToHClip(v.vertex.xyz);
                o.worldNormal = TransformObjectToWorldNormal(v.normal);
                o.viewDir = normalize(GetCameraPositionWS() - TransformObjectToWorld(v.vertex.xyz));
                return o;
            }

            half4 frag (v2f i) : SV_Target {
                float3 normal = normalize(i.worldNormal);
                float3 viewDir = normalize(i.viewDir);

                // Fresnel for the outer ring
                float fresnel = 1.0 - saturate(dot(normal, viewDir));
                float glowMask = pow(fresnel, _GlowPower);

                // Calculate Glow: Multiply glow color by intensity
                float3 glowRGB = _GlowColor.rgb * (glowMask * _GlowIntensity);
                
                // Final RGB: Core + Glow
                // The Core stays at a lower intensity to keep its color, 
                // while the glow pushes the Bloom to trigger.
                float3 finalRGB = _SunColor.rgb + glowRGB;
                
                return half4(finalRGB, 1.0);
            }
            ENDHLSL
        }
    }
}