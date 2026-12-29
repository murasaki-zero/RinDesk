// Shares the day vertex shader and 32-byte constant buffer.
// fixedPalette selects the existing island/control-center dark tone.
cbuffer Lens : register(b0) {
    float2 size; float radius; float scale;
    float2 pointer; float fixedPalette; float active;
};
Texture2D scene : register(t0);
Texture2D grid : register(t1);
SamplerState filterLinear : register(s0);
float4 ps(float4 pos:SV_Position):SV_Target {
    float2 p=pos.xy, d=p-size*.5;
    float2 q=abs(d)-size*.5+radius, a=max(q,0);
    float len=length(a);
    float dist=radius-len-min(max(q.x,q.y),0);
    float coverage=saturate(dist+.5);
    float2 n=sign(d)*(len>.001?a/max(len,.001):(q.x>=q.y?float2(1,0):float2(0,1)));
    float z=max(0,dist/scale);
    float edge=saturate(1-z/12);
    float2 delta=(p-pointer)/scale;
    float nearLight=active/(1+dot(delta,delta)/7400);
    float bend=edge*edge*(11+2*edge+4*nearLight)*scale;
    float2 uv=clamp(p-n*bend-d*.013+delta*nearLight*edge*.023,0,size-1);
    float3 raw=scene.Load(int3(uv,0)).rgb;
    float3 blurred=grid.SampleLevel(filterLinear,(uv+.5)/(5*ceil(size/5)),0).rgb;
    float l=dot(blurred,float3(.2126,.7152,.0722));
    float gain=saturate((104./255.)/max(l,1./255.));
    float clarity=lerp(.10+.81*edge,.045+.865*edge,fixedPalette);
    float3 value=lerp(l+1.22*(blurred-l),raw,clarity);
    float3 tone=value*lerp(gain,1,edge)*lerp(.89,.96,fixedPalette)
        +lerp(float3(3,7,16),float3(2,4,9),fixedPalette)/255.;
    float incidence=dot(n,float2(.59,.81));
    float rim=saturate(1-z/2.4);
    float shine=(edge*(incidence*26-10)+rim*(49-incidence*71))/255.;
    float3 glint=nearLight*(edge*edge*.086+rim*.138)*float3(.82,.94,1);
    return float4(saturate(tone+shine+glint)*coverage,coverage);
}
