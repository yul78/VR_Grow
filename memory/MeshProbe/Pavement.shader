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
       // Source camera projection, independent of the current eye and HMD pose.
       float f=1310, angle=atan(463.0/f);
       float c=cos(angle),s=sin(angle),k=-42.0*c/f;
       float2 xz=i.vertex.xz;
       float u=(xz.x+k*xz.y)*rsqrt(1+k*k);
       float rz=(xz.y-k*xz.x)*rsqrt(1+k*k);
       o.projected=float3(u,c*1.55-s*rz,s*1.55+c*rz);
       return o;
   }
   half4 frag(Output i):SV_Target {
       UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
       float2 uv=float2(.5,.5)+i.projected.xy/i.projected.z*float2(1310.0/1280,-1310.0/1706);
       // Mirror only the paving at the crop border. Fade beyond the photo.
       float2 outside=max(0,abs(uv-.5)-.5);
       float2 reflected=saturate(uv)-sign(uv-.5)*min(outside,float2(.19,.16));
       half3 color=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,reflected).rgb;
       return half4(color*(1-smoothstep(.035,.49,length(outside))),1);
   }
   ENDHLSL
  }
 }
}
