using System.Numerics;

namespace GenomeWorldEditor.Dx11.Rendering;

/// <summary>
/// View cull: distance from the look-at point, then the camera frustum.
/// Items outside the view stay out of the GPU upload path.
/// </summary>
public static class SceneCulling
{
    /// <summary>Horizontal draw distance around the camera eye, in Gothic centimeters.</summary>
    public static float Radius = 150000f;

    /// <summary>Extra meters kept resident past the draw frustum so a turn does not pop.</summary>
    public const float PrefetchPad = 5000f;

    public readonly struct Frustum
    {
        public readonly Vector4 Left, Right, Bottom, Top, Near, Far;

        public Frustum(Vector4 left, Vector4 right, Vector4 bottom, Vector4 top, Vector4 near, Vector4 far)
        {
            Left = left; Right = right; Bottom = bottom; Top = top; Near = near; Far = far;
        }

        public bool ContainsSphere(Vector3 center, float radius)
        {
            return Inside(Left, center, radius)
                && Inside(Right, center, radius)
                && Inside(Bottom, center, radius)
                && Inside(Top, center, radius)
                && Inside(Near, center, radius)
                && Inside(Far, center, radius);
        }

        static bool Inside(Vector4 plane, Vector3 center, float radius)
        {
            float d = plane.X * center.X + plane.Y * center.Y + plane.Z * center.Z + plane.W;
            return d >= -radius;
        }
    }

    public static Frustum BuildFrustum(CameraSettings cam, float aspect)
    {
        if (aspect < 0.01f) aspect = 1f;
        Matrix4x4 m = cam.CubeViewProjection(aspect);
        // Row-vector clip = v * M. Planes point inward. Near is clip z >= 0.
        Vector4 c0 = new(m.M11, m.M21, m.M31, m.M41);
        Vector4 c1 = new(m.M12, m.M22, m.M32, m.M42);
        Vector4 c2 = new(m.M13, m.M23, m.M33, m.M43);
        Vector4 c3 = new(m.M14, m.M24, m.M34, m.M44);
        return new Frustum(
            Norm(c3 + c0), Norm(c3 - c0), Norm(c3 + c1), Norm(c3 - c1), Norm(c2), Norm(c3 - c2));
    }

    public static bool IsVisible(LoadedScene.Item item, CameraSettings cam, in Frustum frustum)
        => Test(item, cam, frustum, 0f);

    /// <summary>Draw stays tight. Upload and eviction use this wider test so meshes are already on the GPU.</summary>
    public static bool IsPrefetch(LoadedScene.Item item, CameraSettings cam, in Frustum frustum)
        => Test(item, cam, frustum, PrefetchPad);

    static bool Test(LoadedScene.Item item, CameraSettings cam, in Frustum frustum, float pad)
    {
        if (item == null) return false;
        if (item.Mesh == null || item.Mesh.SubMeshes.Length == 0) return true;
        float reach = Radius + item.WorldRadius + pad;
        if (Vector3.DistanceSquared(cam.Target, item.WorldCenter) > reach * reach) return false;
        return frustum.ContainsSphere(item.WorldCenter, item.WorldRadius + pad);
    }

    static Vector4 Norm(Vector4 p)
    {
        float l = MathF.Sqrt(p.X * p.X + p.Y * p.Y + p.Z * p.Z);
        if (l < 1e-8f) return p;
        return p / l;
    }
}
