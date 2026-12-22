// G3 eCShaderDefault diffuse branch with a vertex-controlled eCColorSrcBlend.
cbuffer params : register(b0) { float4x4 worldViewProjection; };
cbuffer material : register(b1)
{
    float4 overlayColor;
    float4 extra;
    float4 colorShift;
    float4 normalShift;
};
Texture2D<float4> ColorA : register(t0);
Texture2D<float4> ColorB : register(t2);
Texture2D<float4> DetailA : register(t3);
Texture2D<float4> DetailB : register(t4);
Texture2D<float4> NormalA : register(t5);
Texture2D<float4> NormalB : register(t6);
SamplerState SurfaceSampler : register(s0);

struct Pixel
{
    float4 position : SV_POSITION;
    float3 normal : NORMAL;
    float4 colorsUv : TEXCOORD0;
    float4 detailsUv : TEXCOORD1;
    float4 normalsUv : TEXCOORD2;
    float weight : TEXCOORD3;
    float3 localPos : TEXCOORD4;
};

Pixel VSMain(float3 position : POSITION, float3 normal : NORMAL,
             float4 colorsUv : TEXCOORD0, float4 detailsUv : TEXCOORD1,
             float4 normalsUv : TEXCOORD2, float weight : TEXCOORD3)
{
    Pixel result;
    result.position = mul(worldViewProjection, float4(position, 1));
    result.normal = normal;
    result.colorsUv = colorsUv;
    result.detailsUv = detailsUv;
    result.normalsUv = normalsUv;
    result.localPos = position;
    result.weight = weight;
    return result;
}

// Reconstruct each layer's tangent frame from its own UV derivatives.
// Unbound normal maps read zero. Degenerate UVs retain the geometric normal.
float3 layerNormal(float3 n, float3 p, float2 uv, float3 encoded)
{
    float3 dx = ddx(p), dy = ddy(p);
    float2 du = ddx(uv), dv = ddy(uv);
    float det = du.x * dv.y - du.y * dv.x;
    float3 t = (dx * dv.y - dy * du.y) * sign(det);
    float3 b = (dy * du.x - dx * dv.x) * sign(det);
    t -= n * dot(t, n);
    if (dot(encoded, encoded) < 1e-8f || dot(t, t) < 1e-16f || dot(b, b) < 1e-16f) return n;
    t = normalize(t);
    float3 bitangent = cross(n, t);
    bitangent *= sign(dot(bitangent, b));
    float2 xy = encoded.rg * 2.0f - 1.0f;
    float z = sqrt(saturate(1.0f - dot(xy, xy)));
    return normalize(t * xy.x + bitangent * xy.y + n * max(z, 0.001f));
}

float4 PSMain(Pixel input) : SV_TARGET
{
    float4 baseUv = input.colorsUv + frac(colorShift);
    float4 normalUv = input.normalsUv + frac(normalShift);
    float3 a = ColorA.Sample(SurfaceSampler, baseUv.xy).rgb;
    float3 b = ColorB.Sample(SurfaceSampler, baseUv.zw).rgb;
    a *= DetailA.Sample(SurfaceSampler, input.detailsUv.xy).rgb;
    b *= DetailB.Sample(SurfaceSampler, input.detailsUv.zw).rgb;
    float3 diffuse = lerp(a, b, saturate(input.weight));
    float3 baseNormal = normalize(input.normal);
    float3 na = layerNormal(baseNormal, input.localPos, normalUv.xy,
                            NormalA.Sample(SurfaceSampler, normalUv.xy).rgb);
    float3 nb = layerNormal(baseNormal, input.localPos, normalUv.zw,
                            NormalB.Sample(SurfaceSampler, normalUv.zw).rgb);
    float3 n = normalize(lerp(na, nb, saturate(input.weight)));
    // File Y becomes local Z in XmshParser.
    float ndl = saturate(dot(n, normalize(float3(0.4f, 0.3f, 1.0f))));
    float fade = extra.w > 0.02f ? saturate(extra.w) : 1.0f;
    return float4(diffuse * (0.35f + ndl * 0.65f), fade);
}
