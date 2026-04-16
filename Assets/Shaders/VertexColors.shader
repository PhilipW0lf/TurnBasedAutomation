Shader "Custom/HexPlanet_DynamicRotation" {
    SubShader {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Pass {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct appdata {
                float4 vertex : POSITION;
                float4 color : COLOR;
            };

            struct v2f {
                float4 posCS : SV_POSITION;
                float4 color : COLOR;
                float3 worldPos : TEXCOORD0;
                float3 objectPos : TEXCOORD1; 
            };

            v2f vert (appdata v) {
                v2f o;
                o.posCS = TransformObjectToHClip(v.vertex.xyz);
                o.worldPos = TransformObjectToWorld(v.vertex.xyz);
                o.objectPos = v.vertex.xyz; 
                o.color = v.color;
                return o;
            }

            half4 frag (v2f i) : SV_Target {
                // 1. DYNAMIC NORMAL CALCULATION
                // Convert the local hex direction (objectPos) into a World Space direction
                // This ensures the normal "rotates" with the planet transform.
                float3 worldNormal = normalize(TransformObjectToWorldDir(i.objectPos));
                
                float3 finalLight = float3(0,0,0);
                InputData inputData = (InputData)0;
                inputData.positionWS = i.worldPos;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.posCS);

                uint pixelLightCount = GetAdditionalLightsCount();

                // 2. LIGHT LOOP
                LIGHT_LOOP_BEGIN(pixelLightCount)
                    Light light = GetAdditionalLight(lightIndex, i.worldPos);
                    
                    // The light.direction is the vector from current pixel to the Point Light
                    // dot(worldNormal, light.direction) tells us if this hex face is looking at the light
                    float diffuse = saturate(dot(worldNormal, light.direction));
                    
                    finalLight += light.color * (diffuse * light.distanceAttenuation);
                LIGHT_LOOP_END

                finalLight = max(0.05, finalLight); // Slight ambient

                return half4(i.color.rgb * finalLight, 1.0);
            }
            ENDHLSL
        }
    }
}