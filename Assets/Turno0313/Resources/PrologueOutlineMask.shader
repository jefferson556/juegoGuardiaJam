Shader "Piso13/OutlineMask" {
 SubShader {
  Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+10" }
  Pass {
   Tags { "LightMode"="SRPDefaultUnlit" }
   Cull Back ZWrite Off ZTest LEqual ColorMask 0
   Stencil { Ref 128 ReadMask 128 WriteMask 128 Comp Always Pass Replace }
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   float4 vert(float4 p:POSITION):SV_POSITION { return TransformObjectToHClip(p.xyz); }
   half4 frag():SV_Target { return 0; }
   ENDHLSL
  }
 }
}
