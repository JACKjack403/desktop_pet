// All three textures contain premultiplied BGRA, stored without swizzling.
// The head is scaled about the neck and the cardigan pivots independently.
Texture2D<float4> rear : register(t5);
Texture2D<float4> face : register(t6);
Texture2D<float4> body : register(t7);
Texture2D<float4> desk : register(t13);
Texture2D<float2> mat : register(t14);
Texture2D<float4> mouse : register(t15);
Texture2D<float4> leftClick : register(t16);
Texture2D<float4> rightClick : register(t17);
SamplerState linearBorder : register(s0);
RWTexture2D<float4> scene : register(u1);
cbuffer Transform : register(b1) {
    float2 origin;
    float2 pivot;
    float2 rotation;
    float2 turn;
    float4 pointer;
};

// Match the projection in Table.Project, including the intermediate texel
// grid. The glowing mouse buttons move with the exact same filtered offset.
float4 projectMouse(int2 i) {
    if(any(i<0) || any(i>=int2(281,240))) return 0;
    float2 delta=mat[i]-pointer.xy;
    float2 ab=float2(cos(radians(16)),sin(radians(16)))/.84;
    float2 pos=float2(86,96)+ab*delta.x+float2(-ab.y,ab.x)*delta.y/1.19;
    if(any(pos<.5) || any(pos>=float2(179.5,199.5))) return 0;
    float2 uv=pos/float2(180,200);
    if(pointer.z==1) return leftClick.SampleLevel(linearBorder,uv,0);
    if(pointer.z==2) return rightClick.SampleLevel(linearBorder,uv,0);
    return mouse.SampleLevel(linearBorder,uv,0);
}
float4 mouseLayer(float2 p) {
    float2 q=(p-.16*float2(512,995))/.84-float2(105,698)-.5;
    int2 i=int2(floor(q));
    if(any(i< -1) || any(i>=int2(281,240)))return 0;
    float2 t=frac(q);
    return lerp(lerp(projectMouse(i),projectMouse(i+int2(1,0)),t.x),
                lerp(projectMouse(i+int2(0,1)),projectMouse(i+1),t.x),t.y);
}

[numthreads(16,16,1)]
void Compose(uint3 id : SV_DispatchThreadID) {
    float2 p = (id.xy + .5 - origin) / 1.16;
    float4 background = rear.SampleLevel(linearBorder, p/float2(890,696), 0);
    float4 front = face.SampleLevel(linearBorder, p/890, 0);
    if (front.a < 1 && p.y > 450) {
        float2 delta = p * (1254.0/890.0) - pivot;
        float2 uv = float2(dot(delta,rotation), dot(delta, float2(-rotation.y,rotation.x)));
        uv += float2(627-245,890-705);
        float4 cardigan = body.SampleLevel(linearBorder,uv / float2(770,543),0);
        background = cardigan + (1-cardigan.a) * background;
    }
    float4 color=front+(1-front.a)*background;
    if(pointer.w>0 && id.y>=720) {
        float4 board=desk[int2(id.xy)-int2(80,720)];
        color=board+(1-board.a)*color;
        float4 cursor=mouseLayer(id.xy+.5);
        color=cursor+(1-cursor.a)*color;
    }
    scene[id.xy]=color;
}
