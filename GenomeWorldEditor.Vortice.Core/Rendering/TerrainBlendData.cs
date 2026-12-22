using System.Numerics;
using System.Runtime.InteropServices;

namespace GenomeWorldEditor.Dx11.Rendering;

// Extra input slot only for blended surfaces. Geometry and animation keep their existing stride.
[StructLayout(LayoutKind.Sequential)]
public struct TerrainSample
{
    public Vector4 ColorsUv;
    public Vector4 DetailsUv;
    public Vector4 NormalsUv;
    public float Weight;
    public Vector3 Normal;
}

public sealed record TerrainBlendData(TerrainSample[] Samples, byte[] First, byte[] Second,
    byte[]? FirstDetail, byte[]? SecondDetail, byte[]? FirstNormal, byte[]? SecondNormal,
    Vector4 ColorVelocity, Vector4 NormalVelocity)
{
    public TerrainContact? Contact { get; init; }
}

// Only allocated for landscape parts with contacts outside the original two layers.
[StructLayout(LayoutKind.Sequential)]
public struct TerrainContactSample
{
    public Vector4 ColorsUv, DetailsUv, NormalsUv;
    public Vector2 Weights;
}

public sealed record TerrainContact(TerrainContactSample[] Samples, byte[] First, byte[] Second,
    byte[]? FirstDetail, byte[]? SecondDetail, byte[]? FirstNormal, byte[]? SecondNormal);
