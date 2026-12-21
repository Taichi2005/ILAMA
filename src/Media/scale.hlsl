// Resample only the centred video, never the surrounding page.
sampler2D scene : register(s0);
float4 src : register(c0); // origin and extent in physical pixels
float4 dest : register(c1);
float4 params : register(c2); // inverse viewport, sharpening amount
float4 cubic(float x) {
    return float4(-.5*x+x*x-.5*x*x*x,1-2.5*x*x+1.5*x*x*x,.5*x+2*x*x-1.5*x*x*x,-.5*x*x+.5*x*x*x);
}
float3 sampleAt(float2 p) {
    return tex2D(scene,(clamp(p,0,src.zw-1)+src.xy+.5)*params.xy).rgb;
}
float4 main(float2 uv:TEXCOORD0):COLOR0 {
    float2 q=(uv/params.xy-dest.xy)/dest.zw;
    if(any(q<0)||any(q>1))return float4(0,0,0,1);
    float2 p=q*src.zw-.5;
    float2 i=floor(p);
    float4 wx=cubic(frac(p.x)),wy=cubic(frac(p.y));
    float3 rgb=0,nearMin=1,nearMax=0,blur=0;
    [unroll]for(int y=0;y<4;y++){
      [unroll]for(int x=0;x<4;x++){
        float3 s=sampleAt(i+float2(x-1,y-1));
        rgb+=s*wx[x]*wy[y];
        blur+=s*.0625;
        if(x>=1&&x<=2&&y>=1&&y<=2){nearMin=min(s,nearMin);nearMax=max(s,nearMax);}
      }
    }
    // Limit ringing near edges and sharpen luma without shifting chroma.
    float3 wt=float3(.2126,.7152,.0722);
    float detail=dot(rgb-blur,wt);
    float amount=params.z/(1+5*dot(nearMax-nearMin,wt));
    return float4(saturate(clamp(rgb,nearMin,nearMax)+clamp(detail*amount,-.045,.045)),1);
}
