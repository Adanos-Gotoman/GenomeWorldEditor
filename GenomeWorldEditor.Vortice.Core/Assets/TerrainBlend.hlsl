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
Texture2D<float4> ColorC : register(t7);
Texture2D<float4> ColorD : register(t8);
Texture2D<float4> DetailC : register(t9);
Texture2D<float4> DetailD : register(t10);
Texture2D<float4> NormalC : register(t11);
Texture2D<float4> NormalD : register(t12);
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

struct Contact
{
    float4 colorsUv : TEXCOORD5;
    float4 detailsUv : TEXCOORD6;
    float4 normalsUv : TEXCOORD7;
    float2 weights : TEXCOORD8;
};

struct ContactPixel
{
    Pixel surface;
    Contact layers;
};

ContactPixel VSContact(float3 position : POSITION, float3 normal : NORMAL,
                float4 colorsUv : TEXCOORD0, float4 detailsUv : TEXCOORD1,
                float4 normalsUv : TEXCOORD2, float weight : TEXCOORD3,
                Contact source)
{
    ContactPixel output;
    output.layers = source;
    output.surface = VSMain(position, normal, colorsUv, detailsUv, normalsUv, weight);
    return output;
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

// 0 = shaded, 1 = diffuse only, 2 = vertex mask, 3 = mapped normals.
#define TERRAIN_DEBUG 0
#define TERRAIN_EXPOSURE 0.95f

// Detail should modulate contrast around the local base color. Use the
// coarsest mip as the reference so white fallback textures are neutral.
float3 detailGain(float3 value, float3 reference)
{
    return clamp(1.0f + 0.70f * (value - reference), 0.80f, 1.20f);
}

float4 Shade(Pixel input, Contact edge, bool contacts)
{
    float4 baseUv = input.colorsUv + frac(colorShift);
    float4 normalUv = input.normalsUv + frac(normalShift);
    float3 a = ColorA.Sample(SurfaceSampler, baseUv.xy).rgb;
    float3 b = ColorB.Sample(SurfaceSampler, baseUv.zw).rgb;
    float w = saturate(input.weight);
    float fade = extra.w > 0.02f ? saturate(extra.w) : 1.0f;
#if TERRAIN_DEBUG == 1
    return float4(lerp(a, b, w), fade);
#elif TERRAIN_DEBUG == 2
    return float4(w, w, w, fade);
#else
    float2 center = float2(0.5f, 0.5f);
    a *= detailGain(DetailA.Sample(SurfaceSampler, input.detailsUv.xy).rgb,
                    DetailA.SampleLevel(SurfaceSampler, center, 16.0f).rgb);
    b *= detailGain(DetailB.Sample(SurfaceSampler, input.detailsUv.zw).rgb,
                    DetailB.SampleLevel(SurfaceSampler, center, 16.0f).rgb);
    float3 diffuse = lerp(a, b, w);
    float3 baseNormal = normalize(input.normal);
    float3 na = layerNormal(baseNormal, input.localPos, normalUv.xy,
                            NormalA.Sample(SurfaceSampler, normalUv.xy).rgb);
    float3 nb = layerNormal(baseNormal, input.localPos, normalUv.zw,
                            NormalB.Sample(SurfaceSampler, normalUv.zw).rgb);
    float3 mapped = lerp(na, nb, w);
    // Compile-time variant. Evaluate derivatives uniformly across the entire triangle.
    if (contacts)
    {
        float3 c = ColorC.Sample(SurfaceSampler, edge.colorsUv.xy).rgb;
        float3 d = ColorD.Sample(SurfaceSampler, edge.colorsUv.zw).rgb;
        c *= detailGain(DetailC.Sample(SurfaceSampler, edge.detailsUv.xy).rgb,
                        DetailC.SampleLevel(SurfaceSampler, center, 16.0f).rgb);
        d *= detailGain(DetailD.Sample(SurfaceSampler, edge.detailsUv.zw).rgb,
                        DetailD.SampleLevel(SurfaceSampler, center, 16.0f).rgb);
        float3 nc = layerNormal(baseNormal, input.localPos, edge.normalsUv.xy,
                                NormalC.Sample(SurfaceSampler, edge.normalsUv.xy).rgb);
        float3 nd = layerNormal(baseNormal, input.localPos, edge.normalsUv.zw,
                                NormalD.Sample(SurfaceSampler, edge.normalsUv.zw).rgb);
        float2 t = saturate(edge.weights);
        float keep = saturate(1.0f - t.x - t.y);
        diffuse = diffuse * keep + c * t.x + d * t.y;
        mapped = mapped * keep + nc * t.x + nd * t.y;
    }
    float3 n = normalize(lerp(baseNormal, mapped, 0.45f));
#if TERRAIN_DEBUG == 3
    return float4(n * 0.5f + 0.5f, fade);
#else
    float ndl = saturate(dot(n, normalize(float3(0.4f, 0.3f, 1.0f))));
    // Adjust terrain only. Preserve the shadow floor and avoid boosting midtones.
    float3 lit = diffuse * (0.72f + 0.28f * ndl);
    return float4(saturate(lit * TERRAIN_EXPOSURE), fade);
#endif
#endif
}

float4 PSMain(Pixel input) : SV_TARGET
{
    return Shade(input, (Contact)0, false);
}

float4 PSContact(ContactPixel input) : SV_TARGET
{
    return Shade(input.surface, input.layers, true);
}
