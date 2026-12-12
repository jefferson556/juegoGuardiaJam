Shader "Piso13/Outline" {
 SubShader {
  Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+11" }
  Pass {
   Tags { "LightMode"="SRPDefaultUnlit" }
   Cull Front ZWrite Off ZTest LEqual
   Stencil { Ref 128 ReadMask 128 WriteMask 0 Comp NotEqual Pass Keep }
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   struct Input { float4 position:POSITION; float3 normal:NORMAL; };
   float4 vert(Input v):SV_POSITION {
    float4 p=TransformObjectToHClip(v.position.xyz);
    float3 n=TransformObjectToWorldNormal(v.normal);
    float2 projected=mul((float3x3)UNITY_MATRIX_VP,n).xy;
    projected/=max(length(projected),.0001);
    p.xy+=projected*(2.5*2.0/_ScreenParams.xy)*p.w;
    return p;
   }
   half4 frag():SV_Target { return half4(1,.78,.015,1); }
   ENDHLSL
  }
 }
}
