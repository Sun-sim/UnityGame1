Shader "FateRogue/SunVeil" {
Properties { _Beam ("Beam",Color) = (1,0.66,0.22,0) }
SubShader {
Tags { "Queue"="Transparent+50" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
Pass {
Blend One One
ZWrite Off Cull Off
HLSLPROGRAM
#pragma vertex vert
#pragma fragment frag
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
float4 _Beam;
struct Out { float4 pos:SV_POSITION;float2 uv:TEXCOORD0; };
Out vert(float3 pos:POSITION,float2 uv:TEXCOORD0){
Out o;o.pos=TransformObjectToHClip(pos);o.uv=uv;return o;
}
float4 frag(Out i):SV_Target{
float2 p=i.uv;
float x=p.x+0.42*p.y+0.004*sin(_Time.y*0.6);
float d=abs(x-0.63);
float bands=pow(saturate(0.55+0.22*sin(x*105)+0.17*sin(x*267)+0.13*cos(x*48)),3);
float rays=exp(-d*d*46)*pow(p.y,1.7)*(0.16+bands*0.7);
float mist=pow(saturate(2*abs(p.x-0.5)),4)*0.08;
return float4(lerp(float3(1,0.66,0.22),_Beam.rgb,_Beam.a)*rays+float3(0.08,0.75,1)*mist,0);
}
ENDHLSL
}
}
}
