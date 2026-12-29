cbuffer Lens : register(b0) { float2 size; float radius; float scale; float2 pointer; float2 pad; };
Texture2D scene : register(t0);
SamplerState filterLinear : register(s0);
float4 vs(uint i:SV_VertexID):SV_Position {
    return float4(i==2?3:-1,i==1?3:-1,0,1);
}
float3 fetch(float2 p) { return scene.SampleLevel(filterLinear,p/size,0).rgb; }
float4 ps(float4 pos:SV_Position):SV_Target {
    float2 p=pos.xy, d=p-size*.5;
    float2 q=abs(d)-size*.5+radius, a=max(q,0);
    float len=length(a);
    float dist=radius-len-min(max(q.x,q.y),0);
    float coverage=saturate(dist+.5);
    float2 n=sign(d)*(len>.001?a/max(len,.001):(q.x>q.y?float2(1,0):float2(0,1)));
    float z=max(0,dist/scale);
    float lip=saturate(1-z/18);
    float2 delta=(p-pointer)/scale;
    float proximity=1/(1+dot(delta,delta)/8800);
    float incidence=dot(n,normalize(float2(.59,.81)+.38*(.5-pointer/size)));
    float2 uv=p-d*.004-n*lip*lip*(12+5*lip+5*proximity)*scale;
    uv+=delta*proximity*lip*.032;
    float2 b=float2(1.55,0)*scale;
    float3 raw=fetch(uv);
    float3 soft=(raw*4+2*(fetch(uv+b)+fetch(uv-b)+fetch(uv+b.yx)+fetch(uv-b.yx))
        +fetch(uv+b.xx)+fetch(uv-b.xx)+fetch(uv+float2(b.x,-b.x))+fetch(uv+float2(-b.x,b.x)))/16;
    float l=dot(soft,float3(.2126,.7152,.0722));
    float3 rgb=lerp(l+1.19*(soft-l),raw,.08+.79*lip*lip);
    rgb=lerp(rgb,float3(.93,.96,.99),saturate((.64-l)/max(.02,.97-l))*(1-.94*lip));
    float bright=saturate((l-.63)*3);
    float rim=saturate(1-z/2.3), bevel=saturate(1-abs(z-3.6)/3.6);
    float glint=proximity*lip*(.14+.19*rim);
    rgb+=min(1-l,rim*(.24-.19*incidence)+.07*lip*lip*incidence);
    rgb-=bright*(bevel*(.083-.036*incidence)+saturate(1-abs(z-.5))*(.13+.08*incidence));
    rgb-=bright*float3(.039,.023,.004)*(.35+.65*p.y/size.y+.65*lip);
    rgb+=glint*(1-.75*l)+.046*proximity*lip*float3(.4,.8,1);
    return float4(saturate(rgb)*coverage,coverage);
}
