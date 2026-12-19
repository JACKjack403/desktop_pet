// The two small displacement grids are already posed by HairMesh. Inverse
// sampling at pixel centres avoids cracks where neighbouring cells meet.
Texture2D<uint> cap : register(t0);
Texture2D<uint> bang : register(t1);
Texture2D<uint> lightMap : register(t2);
Texture2D<float2> capGrid : register(t3);
Texture2D<float2> bangGrid : register(t4);
RWTexture2D<float4> outputMap : register(u0);
cbuffer Layout : register(b0) {
    int4 CAP_BOUNDS;
    int4 BANG_BOUNDS;
    int2 MAP_SIZE;
    int CELL_SIZE;
};

float4 unpackPixel(uint value) {
    return float4(value & 255, (value >> 8) & 255, (value >> 16) & 255, value >> 24);
}

cbuffer Lighting : register(b2) {
    float2 center;
};
float3 illumination(int2 p) {
    float4 bands=unpackPixel(lightMap[p]);
    float d=length((p+.5)*(1254.0/890.0)-center);
    float shade=43*saturate((d-105)/(.55*465))+77*saturate((d-105-.55*465)/(.45*465));
    bands.z+=round(round(shade)*(1-bands.a/255));
    return bands.xyz;
}

uint4 layer(int2 p, int4 bounds, Texture2D<uint> textureMap, Texture2D<float2> grid) {
    if (any(p < bounds.xy) || any(p >= bounds.zw)) return 0;
    int2 local = p-bounds.xy;
    int2 i = local / CELL_SIZE;
    float2 uv = float2(local-i*CELL_SIZE) / CELL_SIZE;
    float2 displacement = lerp(
        lerp(grid[i],grid[i+int2(0,1)],uv.y),
        lerp(grid[i+int2(1,0)],grid[i+int2(1,1)],uv.y),uv.x);
    float2 shift = floor(displacement);
    float2 f = displacement-shift;
    int2 q = p+int2(shift);
    uint a=textureMap[q], b=textureMap[q+int2(1,0)];
    uint c=textureMap[q+int2(0,1)], d=textureMap[q+1];
    if ((a|b|c|d)==0) return 0;

    // Interpolate in straight alpha, weighting each colour by its coverage.
    float4 weights=float4(1-f.x,f.x,1-f.x,f.x)*float4(1-f.y,1-f.y,f.y,f.y);
    float4 sampleWeights=weights*float4(a>>24,b>>24,c>>24,d>>24);
    float alpha=dot(sampleWeights,1);
    if (alpha<.5) return 0;
    float3 bgr=floor((unpackPixel(a).xyz*sampleWeights.x + unpackPixel(b).xyz*sampleWeights.y +
                      unpackPixel(c).xyz*sampleWeights.z + unpackPixel(d).xyz*sampleWeights.w) / alpha + .5);
    if (bgr.z>100) {
        float3 light=illumination(q)*weights.x
                    +illumination(q+int2(1,0))*weights.y
                    +illumination(q+int2(0,1))*weights.z
                    +illumination(q+1)*weights.w;
        bgr -= floor(light.z * float3(.125,.224,.28)+.5);
        float gloss=light.x/255*smoothstep(120,185,bgr.z);
        bgr += floor((255-bgr)*gloss+.5);
    }
    uint opacity=uint(alpha+.5);
    return uint4((uint3(bgr)*opacity+127)/255,opacity);
}

[numthreads(16,16,1)]
void Fringe(uint3 id : SV_DispatchThreadID) {
    int2 p=id.xy;
    if (any(p>=MAP_SIZE)) return;
    uint4 dst=layer(p,CAP_BOUNDS,cap,capGrid);
    uint4 src=layer(p,BANG_BOUNDS,bang,bangGrid);
    uint4 rgba=src+((dst*(256-src.w))>>8);
    outputMap[p]=float4(rgba)/255;
}
