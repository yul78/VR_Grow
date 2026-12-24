Shader "Sprout/Botanical"
{
    Properties {
        _Color("Tint", Color) = (1,1,1,1)
        _Mask("Room passthrough if zero", Float) = 15
        _Veneer("Wood surface", 2D) = "white" {}
        _Wood("Use veneer", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Off
            ZWrite On
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Mask;
                float _Wood;
            CBUFFER_END
            TEXTURE2D(_Veneer); SAMPLER(sampler_Veneer);
            struct Attributes {
                float4 positionOS: POSITION;
                half3 normalOS: NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings {
                float4 positionCS: SV_POSITION;
                float3 world: TEXCOORD0;
                half3 n: TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Varyings Vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.world = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.world);
                o.n = TransformObjectToWorldNormal(input.normalOS);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half vis = MainLightRealtimeShadow(TransformWorldToShadowCoord(i.world));
                vis = lerp(vis,1.0h,GetMainLightShadowFade(i.world));
                // The room depth is real geometry. Only premultiplied black shadows cover passthrough.
                if (_Mask < .5) return half4(0,0,0,(1-vis)*.32h);
                half3 albedo = _Color.rgb;
                Light sun = GetMainLight();
                half3 n = i.n;
                half key = saturate(dot(n,sun.direction));
                half sky = n.y*.5h + .5h;
                float3 p = i.world;
                if (_Wood > .5)
                {
                    float2 st = abs(n.y)>.6 ? p.xz : (abs(n.z)>.6 ? float2(p.x, .43-p.y+.76) : p.zy);
                    half3 raw = SAMPLE_TEXTURE2D(_Veneer,sampler_Veneer,st*1.45+.48).rgb;
                    albedo *= raw * half3(.77h,.77h,.76h);
                }
                half light = .26h+.18h*sky;
                half3 diffuse = albedo * (light*half3(.89h,.95h,1.0h) + sun.color*(.70h*key+.03h)*vis);
                // Broad light falloff in the desktop test room only.
                half window = saturate(.98h - .3h*p.x - .25h*p.z);
                return half4(diffuse*(.68h+.32h*window),1);
            }
            ENDHLSL
        }
    }
}
