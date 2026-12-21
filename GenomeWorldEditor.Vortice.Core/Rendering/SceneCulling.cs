using System.Numerics;

namespace GenomeWorldEditor.Dx11.Rendering;

/// <summary>
/// View cull: distance from the camera eye, then the view cone.
/// A huge mesh radius is not added to the reach: that pulled the next region into view.
/// A fixed slack of a few dozen meters keeps a house whose center sits just outside the cone.
/// </summary>
public static class SceneCulling
{
    /// <summary>Draw distance from the camera eye, in Gothic centimeters.</summary>
    public static float Radius = 150000f;

    /// <summary>Objects this close to the eye stay loaded in every direction, so the street and a cave under the camera do not pop.</summary>
    public const float NearBubble = 20000f;

    /// <summary>Half-angle of the load cone. Wider than the 45 degree vertical lens so the screen edge stays filled.</summary>
    public const float ViewHalfAngle = 50f * MathF.PI / 180f;

    /// <summary>Fixed pad past the cone edge, in centimeters. This is not the mesh bounding radius.</summary>
    public const float ExtentSlack = 4000f;

    /// <summary>Meshes smaller than this bounding radius only draw inside SmallObjectReach. Grass and clutter, not a house.</summary>
    public const float SmallObjectRadius = 500f;

    /// <summary>Draw distance for small meshes, in centimeters. The slider still shortens this.</summary>
    public const float SmallObjectReach = 20000f;

    /// <summary>Props and trees smaller than this use MediumObjectReach. A house-sized mesh uses the slider.</summary>
    public const float MediumObjectRadius = 4000f;

    /// <summary>Cap for trees and mid-size props, in centimeters. The slider still shortens this. Landscape and large meshes use the slider itself.</summary>
    public const float MediumObjectReach = 40000f;

    /// <summary>How far this mesh may stream. The slider is the ceiling. Clutter and trees stop sooner so a long horizon does not draw the forest.</summary>
    public static float ReachFor(float worldRadius, float slider)
    {
        if (IsSmallMesh(worldRadius)) return MathF.Min(slider, SmallObjectReach);
        if (worldRadius < MediumObjectRadius) return MathF.Min(slider, MediumObjectReach);
        return slider;
    }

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
    /// halfAngleRad is the cone around the look direction. A fixed ExtentSlack covers a house
    /// whose center is just outside the cone. The mesh bounding radius is not added.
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
        float allow = forward * MathF.Tan(halfAngleRad) + ExtentSlack;
        return lat2 <= allow * allow;
    }

    /// <summary>Grass, clutter, and other small meshes stay near the camera. A mesh at least MediumObjectRadius uses the slider.</summary>
    public static bool IsSmallMesh(float worldRadius) => worldRadius > 0f && worldRadius < SmallObjectRadius;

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
