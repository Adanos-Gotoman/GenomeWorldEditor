struct VSInput {
    float3 Position : POSITION;
    float3 Normal : NORMAL;
    float2 Texcoord : TEXCOORD0;
};

struct PSInput {
    float4 Position : SV_POSITION;
    float3 Normal : NORMAL;
    float2 Texcoord : TEXCOORD0;
};

cbuffer params : register(b0) {
    float4x4 worldViewProjection;
};
cbuffer material : register(b1) {
    float4 overlayColor; // rgb=color, a>0.5 => force solid color (wireframe overlay)
    float4 extra;        // y > 0.5 = alpha card. z > 0.5 = spider web. w in (0.02, 1) fades the mesh in.
};

Texture2D<float4> Texture: register(t0); 
Texture2D<float4> SpecTexture: register(t1);
SamplerState TextureSampler: register(s0);

PSInput VSMain(in VSInput input) {
    PSInput result;
    result.Position = mul(worldViewProjection, float4(input.Position, 1.0f));
    result.Normal = input.Normal;
    result.Texcoord = input.Texcoord;
    return result;
}

float4 PSMain(in PSInput input) : SV_TARGET{
    if (overlayColor.a > 0.5f) return overlayColor;
    float fade = extra.w > 0.02f ? saturate(extra.w) : 1.0f;
    float4 tex = Texture.Sample(TextureSampler, input.Texcoord);
    float3 n = normalize(input.Normal);
    float3 lightDir = normalize(float3(0.4f, 1.0f, 0.3f));
    float ndl = saturate(dot(n, lightDir));
    float3 color = tex.rgb * (0.35f + ndl * 0.65f);
    if (extra.y > 0.5f)
    {
        float a = tex.a;
        if (extra.z > 0.5f)
        {
            float lum = dot(tex.rgb, float3(0.299f, 0.587f, 0.114f));
            if (a > 0.92f) a = lum;
        }
        if (a < (extra.z > 0.5f ? 0.08f : 0.04f)) discard;
        if (overlayColor.a > 0.02f) return float4(overlayColor.rgb, overlayColor.a);
        return float4(color, a * fade);
    }
    if (overlayColor.a > 0.02f) return float4(overlayColor.rgb, overlayColor.a);
    return float4(color, fade);
}
