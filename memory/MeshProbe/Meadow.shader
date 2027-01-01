Shader "Memory/Pavement" {
 Properties { _MainTex("Original photograph",2D)="white"{} }
 SubShader {
  Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" "RenderType"="Opaque" }
  Pass {
   Cull Off ZWrite On ZTest LEqual
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_instancing
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
   struct Input { float3 vertex:POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
   struct Output { float4 pos:SV_POSITION; float3 projected:TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
   Output vert(Input i) {
       Output o=(Output)0;
       UNITY_SETUP_INSTANCE_ID(i);
       UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
       o.pos=TransformObjectToHClip(i.vertex);
       o.projected=i.vertex.xyz;
       return o;
   }
   half4 frag(Output i):SV_Target {
       UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
       float3 p=i.projected;
       // Fold unseen foreground back onto grass in fixed world coordinates.
       // Beyond the frame rotate the sampling direction back into the field.
       float theta=atan2(abs(p.x),max(.0001,p.z));
       float extra=max(0,theta-.57);
       float a=theta-extra-.30*abs(sin(extra/.30));
       float2 field=length(p.xz)*float2(sign(p.x)*sin(a),cos(a));
       float z=3+abs(field.y-3);
       float c=rsqrt(1+72.0*72/(1310*1310)),s=c*72/1310;
       float2 xy=float2(field.x,-p.y*c-s*z);
       float2 pixel=mul(float2x2(1,-.024,.024,1),xy)*rsqrt(1+.024*.024)*1310/(c*z-s*p.y);
       float2 uv=.5+pixel/float2(1706,-1280);
       float2 outside=max(0,abs(uv-.5)-.5);
       float2 reflected=saturate(uv)-sign(uv-.5)*min(outside,float2(.35,.16));
       half3 color=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,reflected).rgb;
       return half4(color*(1-smoothstep(.025,.38,length(outside)))*smoothstep(-3,-.3,p.z),1);
   }
   ENDHLSL
  }
 }
}
