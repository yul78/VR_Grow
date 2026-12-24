Shader "Sprout/Vine"
{
    Properties
    {
        _Leaf("Blade colour",2D)="white"{}
        _Opacity("Blade outline",2D)="white"{}
        _Relief("Leaf normals (linear GL)",2D)="bump"{}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="TransparentCutout" "Queue"="AlphaTest" }
        Cull Off
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        TEXTURE2D(_Leaf); SAMPLER(sampler_Leaf);
        TEXTURE2D(_Opacity); SAMPLER(sampler_Opacity);
        TEXTURE2D(_Relief); SAMPLER(sampler_Relief);

        struct InData {
            float4 positionOS: POSITION;
            half3 normalOS: NORMAL;
            half4 tangentOS: TANGENT;
            half4 color: COLOR;
            float3 tex: TEXCOORD0;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        struct Surface {
            float4 positionCS: SV_POSITION;
            float3 world: TEXCOORD0;
            float3 uv: TEXCOORD1;
            half3 n: TEXCOORD2;
            half3 t: TEXCOORD3;
            half3 tint: TEXCOORD4;
            UNITY_VERTEX_OUTPUT_STEREO
        };
        void Silhouette(float3 uv)
        {
            if (uv.z > .5) clip(SAMPLE_TEXTURE2D(_Opacity, sampler_Opacity, uv.xy).r - .60h);
        }
        ENDHLSL

        Pass
        {
            Name "Leaves"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            Surface Vert(InData a)
            {
                Surface o;
                UNITY_SETUP_INSTANCE_ID(a);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.world = TransformObjectToWorld(a.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.world);
                o.uv = a.tex;
                o.n = TransformObjectToWorldNormal(a.normalOS);
                o.t = TransformObjectToWorldDir(a.tangentOS.xyz);
                o.tint = a.color.rgb;
                return o;
            }

            float hash(float2 p)
            {
                float3 q = frac(p.xyx * float3(.1031,.103,.0973));
                q += dot(q, q.yzx+33.33);
                return frac((q.x+q.y)*q.z);
            }
            half4 Frag(Surface i): SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                Silhouette(i.uv);
                half3 view = GetWorldSpaceNormalizeViewDir(i.world);
                Light sun = GetMainLight();
                half3 light = sun.direction;
                half vis = MainLightRealtimeShadow(TransformWorldToShadowCoord(i.world));
                vis = lerp(vis,1.0h,GetMainLightShadowFade(i.world));
                half3 n = normalize(i.n);
                half3 base = i.tint;
                half leaf = step(.5h,i.uv.z);
                half underside = 0;
                if (leaf > .5h)
                {
                    half3 tangent = normalize(i.t);
                    half3 bitangent = normalize(cross(n,tangent));
                    half2 bump = SAMPLE_TEXTURE2D(_Relief, sampler_Relief, i.uv.xy).rg * 2 - 1;
                    underside = step(dot(n,view),0.0h);
                    n = normalize(n + .74h * (tangent*bump.x + bitangent*bump.y));
                    n *= 1.0h - 2.0h*underside;
                    half3 tissue = SAMPLE_TEXTURE2D(_Leaf, sampler_Leaf, i.uv.xy).rgb;
                    tissue = min(tissue, half3(.43h,.57h,.18h));
                    // The petiole and the veins retain warmer tones even in young leaves.
                    // Lift fine venation without flattening dark, mature blades.
                    half vein = saturate((tissue.r - .62h*tissue.g)*6.0h);
                    base *= tissue * half3(.94h,1.17h,1.08h) * (1.0h + .32h*vein);
                    base = lerp(base,base * .88h + half3(.046h,.063h,.017h),underside);
                }
                else
                {
                    // Fine longitudinal fibres interrupted by sparse pale lenticels.
                    float2 st = i.uv.xy;
                    float antialias = saturate(1.35 - fwidth(st.x)*14);
                    float grooves = sin(6.28318*st.x*17 + .86*sin(st.y*4.8)) * .105
                                  + sin(6.28318*st.x*39 + st.y*1.7) * .065;
                    float2 pore = st * float2(8,13);
                    float2 d = frac(pore)-.5;
                    float spot = saturate(1 - dot(d*d,float2(10,32))) * step(.87,hash(floor(pore)));
                    base *= 1 + antialias * (grooves + spot * .96);
                }
                half nl = dot(n,light);
                half3 H = SafeNormalize(light+view);
                half highlight = pow(saturate(dot(n,H)),lerp(19.0h,42.0h,leaf));
                half facing = 1-saturate(dot(n,view));
                half3 sky = lerp(half3(.31,.255,.18),half3(.52,.58,.64),n.y*.5h+.5h);
                half3 lit = sky + sun.color * vis * (.81h*saturate(nl)+.06h);
                half3 transmitted = leaf * half3(1.45h,1.02h,.39h) * saturate(-nl) * (.32h + .45h*vis);
                half spec = (highlight * (.031h+.080h*leaf) * vis * saturate(nl*2) +
                             facing*facing*facing * .028h * leaf) * (1-.65h*underside);
                return half4(base*(lit+transmitted) + spec * sun.color,1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex Cast
            #pragma fragment Shadow
            #pragma multi_compile_instancing
            float3 _LightDirection;
            struct ShadowData { float4 positionCS : SV_POSITION; float3 uv : TEXCOORD0; };
            ShadowData Cast(InData a)
            {
                UNITY_SETUP_INSTANCE_ID(a);
                ShadowData o;
                float3 p = TransformObjectToWorld(a.positionOS.xyz);
                float3 n = TransformObjectToWorldNormal(a.normalOS);
                o.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(p,n,_LightDirection)));
                o.uv = a.tex;
                return o;
            }
            half4 Shadow(ShadowData i):SV_Target { Silhouette(i.uv); return 0; }
            ENDHLSL
        }
    }
}
