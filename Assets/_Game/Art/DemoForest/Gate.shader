Shader "FateRogue/DemoForest/Gate"
{
    Properties
    {
        [MainTexture] _BaseMap("Base Map", 2D) = "white" {}
        [MainColor] _BaseColor("Color", Color) = (1,1,1,1)
        _Smoothness("Smoothness", Range(0,1)) = 0.14
        _Metallic("Metallic", Range(0,1)) = 0
        [Toggle(_GATE_GEM)] _Gem("Glowing gem", Float) = 0
        [HideInInspector] _Cull("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
        float4 _GateActors[24];
        int _GateCount;
        float _GateScale;

        void CutGate(float3 world, float2 screen)
        {
            // 仅处理合批网格中门体所在区域，按固定正交镜头投影比较距离。
            float scale = max(_GateScale, 1.0);
            if (abs(world.z - 3.05 * scale) > 0.9 * scale || abs(world.x) > 2.85 * scale) return;
            for (int i = 0; i < _GateCount; i++)
            {
                float3 delta = TransformWorldToViewDir(world - _GateActors[i].xyz, false);
                float2 uv = delta.xy / float2(1.05, 1.42);
                if (delta.z <= 0.0) continue;
                // 屏幕像素固定的抖动过渡，中心完全让出角色轮廓。
                float2 pixel = floor(screen);
                float noise = frac(52.982 * frac(dot(pixel, float2(0.06711, 0.00584))));
                clip(dot(uv, uv) - _GateActors[i].w * (0.54 + 0.72 * noise));
            }
        }
        ENDHLSL

        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex LitPassVertex
            #pragma fragment GateFragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma shader_feature_local_fragment _GATE_GEM
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"

            half4 GateFragment(Varyings input) : SV_Target
            {
                CutGate(input.positionWS, input.positionCS.xy);
                #ifdef _GATE_GEM
                    return _BaseColor;
                #else
                    half4 color;
                    LitPassFragment(input, color);
                    return color;
                #endif
            }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthVertex
            #pragma fragment DepthFragment
            struct DepthData { float4 clipPos : SV_POSITION; float3 world : TEXCOORD0; };
            DepthData DepthVertex(float3 position : POSITION)
            {
                DepthData output;
                output.world = TransformObjectToWorld(position);
                output.clipPos = TransformWorldToHClip(output.world);
                return output;
            }
            float DepthFragment(DepthData input) : SV_Target
            {
                CutGate(input.world, input.clipPos.xy);
                return input.clipPos.z;
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
    }
}
