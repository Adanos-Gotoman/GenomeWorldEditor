using System.ComponentModel;
using System.Numerics;

namespace GenomeWorldEditor.Dx11.Rendering;

public sealed class CameraSettings
{
    [Category("Camera (Eye)"), DisplayName("x")]
    public float EyeX { get; set; }
    [Category("Camera (Eye)"), DisplayName("y")]
    public float EyeY { get; set; }
    [Category("Camera (Eye)"), DisplayName("z")]
    public float EyeZ { get; set; } = 2;

    [Category("Camera (At)"), DisplayName("x")]
    public float AtX { get; set; }
    [Category("Camera (At)"), DisplayName("y")]
    public float AtY { get; set; }
    [Category("Camera (At)"), DisplayName("z")]
    public float AtZ { get; set; }

    [Category("Camera (Up)"), DisplayName("x")]
    public float UpX { get; set; }
    [Category("Camera (Up)"), DisplayName("y")]
    public float UpY { get; set; } = 0;
    [Category("Camera (Up)"), DisplayName("z")]
    public float UpZ { get; set; } = 1;

    // Orbit controls used by viewport
    public float Yaw { get; set; } = 0.6f;
    public float Pitch { get; set; } = 0.4f;
    public float Distance { get; set; } = 25f;
    public Vector3 Target { get; set; } = Vector3.Zero;

    /// <summary>
    /// Orbit distance for a scene of the given radius, in Gothic centimeters.
    /// A mesh is framed. A continent is not: the camera stays at street scale
    /// so the world can be navigated and textures are not sampled from the 1x1 mip.
    /// </summary>
    public static float FitDistance(float radius)
    {
        float fit = Math.Max(2f, radius * 2.2f);
        const float street = 8000f;
        return fit > street * 4f ? street : fit;
    }

    public void Orbit(float dx, float dy)
    {
        Yaw += dx;
        Pitch += dy;
        float limit = 1.45f;
        if (Pitch > limit) Pitch = limit;
        if (Pitch < -limit) Pitch = -limit;
    }

    /// <summary>Turn in place. The eye stays where it is; only the look direction changes.</summary>
    public void LookFromEye(float dYaw, float dPitch)
    {
        Vector3 eye = GetEye();
        Orbit(dYaw, dPitch);
        AnchorEye(eye);
    }

    /// <summary>Keep this eye after a yaw, pitch, or zoom change. The look-at point is just a point ahead of the eye.</summary>
    public void AnchorEye(Vector3 eye)
    {
        float cp = MathF.Cos(Pitch);
        Vector3 offset = new Vector3(cp * MathF.Cos(Yaw), cp * MathF.Sin(Yaw), MathF.Sin(Pitch)) * Distance;
        Target = eye - offset;
    }

    public void Pan(float dx, float dy)
    {
        Vector3 eye = GetEye();
        Vector3 forward = Vector3.Normalize(Target - eye);
        Vector3 right = Vector3.Normalize(Vector3.Cross(forward, new Vector3(UpX, UpY, UpZ)));
        Vector3 up = Vector3.Normalize(Vector3.Cross(right, forward));
        float s = Distance * 0.002f;
        Target += (-dx * s) * right + (dy * s) * up;
    }

    /// <summary>
    /// Slide the eye along the look and the screen-right. The look-at point moves with the eye,
    /// so the camera is not pinned to an object or an orbit target.
    /// </summary>
    public void MoveFly(float forward, float strafe, float seconds, float speed)
    {
        Vector3 eye = GetEye();
        Vector3 look = Target - eye;
        if (look.LengthSquared() < 1e-8f) return;
        look = Vector3.Normalize(look);
        Vector3 worldUp = new Vector3(UpX, UpY, UpZ);
        Vector3 right = Vector3.Cross(look, worldUp);
        if (right.LengthSquared() < 1e-8f)
            right = Vector3.Normalize(Vector3.Cross(look, Vector3.UnitX));
        else
            right = Vector3.Normalize(right);
        float step = speed * seconds;
        Vector3 delta = look * (forward * step) + right * (strafe * step);
        Target += delta;
    }

    public void Zoom(float delta)
    {
        Distance *= delta > 0 ? 0.9f : 1.1f;
        if (Distance < 0.01f) Distance = 0.01f;
        if (Distance > 10000000f) Distance = 10000000f;
    }

    public Vector3 GetEye()
    {
        float cp = MathF.Cos(Pitch);
        // Z-up orbit (Blender-like): yaw around Z, pitch up/down
        return Target + new Vector3(cp * MathF.Cos(Yaw), cp * MathF.Sin(Yaw), MathF.Sin(Pitch)) * Distance;
    }

    internal Matrix4x4 GridViewProjection(float aspect)
        => ViewProjection(new Vector3(EyeX, EyeY, EyeZ), new Vector3(AtX, AtY, AtZ), aspect);

    internal Matrix4x4 CubeViewProjection(float aspect)
        => ViewProjection(GetEye(), Target, aspect);

    /// <summary>
    /// View-projection with the eye at the origin. World matrices must be
    /// translated by -eye before this multiply, so clip positions stay small
    /// and texture mip selection does not flicker on a centimeter-scale world.
    /// </summary>
    internal Matrix4x4 RelativeViewProjection(float aspect, out Vector3 eye)
    {
        eye = GetEye();
        return ViewProjection(Vector3.Zero, Target - eye, aspect);
    }

    private Matrix4x4 ViewProjection(Vector3 eye, Vector3 target, float aspect)
    {
        var view = Matrix4x4.CreateLookAt(eye, target, new Vector3(UpX, UpY, UpZ));
        float dist = Math.Max(1f, (eye - target).Length());
        float near = Math.Clamp(dist / 1000f, 0.05f, 50f);
        float far = Math.Clamp(dist * 5000f, 50000f, 5000000f);
        var projection = Matrix4x4.CreatePerspectiveFieldOfView(MathF.PI / 4, aspect, near, far);
        return view * projection;
    }
}
