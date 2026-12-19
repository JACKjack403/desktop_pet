// Build the two cached planes only when the pose or expression changes.
// Stay in BGRA (the GDI byte order) throughout. Fractional translations
// use the same local 890-pixel coordinate system as the software path.
Texture2D<float4> backArt : register(t8);
Texture2D<float4> portrait : register(t9);
Texture2D<float4> details : register(t10);
Texture2D<float> jaw : register(t11);
Texture2D<float4> hair : register(t12);
SamplerState linearBorder : register(s0);
RWTexture2D<float4> rear : register(u2);
RWTexture2D<float4> face : register(u3);
cbuffer Transform : register(b1) {
    float2 origin;
    float2 pivot;
    float2 rotation;
    float2 turn;
};
static const float K=890.0/1254.0;

// Mitchell-Netravali reconstruction as in the high-quality raster path.
float4 weights(float t) {
    float4 x=abs(float4(t+1,t,1-t,2-t));
    float4 outer=(32+x*(-60+x*(36-7*x)))/18;
    float4 inner=(16+x*x*(-36+21*x))/18;
    return float4(outer.x,inner.y,inner.z,outer.w);
}
float4 sampleBack(float2 p) {
    float2 d=p/K-float2(625,685)+turn*float2(1.2,.65);
    float s=sin(.003*turn.x), c=cos(.003*turn.x);
    float2 location=float2(c*d.x-s*d.y,s*d.x+c*d.y)+float2(500,559)-.5;
    int2 base=int2(floor(location))-1;
    float4 wx=weights(frac(location.x)), wy=weights(frac(location.y));
    float4 result=0;
    [unroll] for(int y=0;y<4;y++) {
        float4 row=0;
        [unroll] for(int x=0;x<4;x++) row+=wx[x]*backArt[base+int2(x,y)];
        result+=wy[y]*row;
    }
    return saturate(result);
}
float shadow(float2 p, float2 delta) {
    float2 q=p-K*delta;
    if(q.y<355*K || q.y>=355*K+228) return 0;
    return hair.SampleLevel(linearBorder,q/float2(890,497),0).a;
}

[numthreads(16,16,1)]
void Layers(uint3 id: SV_DispatchThreadID) {
    int2 i=int2(id.xy);
    if(any(i>=890))return;
    float2 p=i+.5;
    if(i.y<696) {
        float4 back=sampleBack(p);
        float cast=shadow(p,float2(-16,47)+turn*float2(-9,10));
        back.rgb=lerp(back.rgb,back.a*float3(187,138,113)/255,.34*cast);
        rear[i]=back;
    }
    float4 faceColor=portrait[i];
    float coverage=jaw[i-int2(224,128)];
    if(coverage>0) {
        float a=shadow(p,float2(-8,17)+turn*float2(-4,5))*.085;
        float b=shadow(p,float2(-4,8)+turn*float2(-2,2))*.115;
        faceColor.rgb=lerp(faceColor.rgb,faceColor.a*float3(121,108,185)/255,coverage*(a+b-a*b));
    }
    float4 eyes=details[i-int2(224,256)];
    float4 front=hair[i];
    faceColor=eyes+(1-eyes.a)*faceColor;
    face[i]=front+(1-front.a)*faceColor;
}
