using System.Numerics;

namespace GenomeWorldEditor.Dx11.Rendering;

/// <summary>
/// View cull: distance from the camera eye, then the view cone.
/// The item bounding box is not part of the test. A huge mesh radius was
/// pulling vegetation from the next region into the draw, and hiding houses
/// whose box sat just outside a plane.
/// </summary>
public static class SceneCulling
{
    /// <summary>Draw distance from the camera eye, in Gothic centimeters.</summary>
    public static float Radius = 150000f;

    /// <summary>Objects this close to the eye stay loaded in every direction, so the street and a cave under the camera do not pop.</summary>
    public const float NearBubble = 20000f;

    /// <summary>Half-angle of the load cone. Wider than the 45 degree vertical lens so the screen edge stays filled.</summary>
    public const float ViewHalfAngle = 50f * MathF.PI / 180f;

    /// <summary>Extra meters kept resident past the draw cone so a turn does not pop.</summary>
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

    public static bool IsVisible(LoadedScene.Item item, CameraSettings cam)
    {
        if (item == null) return false;
        Vector3 eye = cam.GetEye();
        return InView(eye, Look(cam, eye), item.WorldCenter, Radius, NearBubble, ViewHalfAngle);
    }

    /// <summary>
    /// Center only. reach is the slider distance. nearBubble keeps the ground under the eye.
    /// halfAngleRad is the cone around the look direction. WorldRadius is intentionally unused.
    /// </summary>
    public static bool InView(Vector3 eye, Vector3 lookUnit, Vector3 center, float reach, float nearBubble, float halfAngleRad)
    {
        Vector3 d = center - eye;
        float dist2 = d.X * d.X + d.Y * d.Y + d.Z * d.Z;
        if (dist2 <= nearBubble * nearBubble) return true;
        if (reach < 1f || dist2 > reach * reach) return false;
        float forward = d.X * lookUnit.X + d.Y * lookUnit.Y + d.Z * lookUnit.Z;
        if (forward <= 0f) return false;
        float lat2 = dist2 - forward * forward;
        if (lat2 < 0f) lat2 = 0f;
        float allow = forward * MathF.Tan(halfAngleRad);
        return lat2 <= allow * allow;
    }

    public static Vector3 Look(CameraSettings cam, Vector3 eye)
    {
        Vector3 look = cam.Target - eye;
        if (look.LengthSquared() < 1e-8f) return new Vector3(-1f, 0f, 0f);
        return Vector3.Normalize(look);
    }

    static Vector4 Norm(Vector4 p)
    {
        float l = MathF.Sqrt(p.X * p.X + p.Y * p.Y + p.Z * p.Z);
        if (l < 1e-8f) return p;
        return p / l;
    }
}
