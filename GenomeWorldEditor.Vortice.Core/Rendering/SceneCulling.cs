using System.Numerics;

namespace GenomeWorldEditor.Dx11.Rendering;

/// <summary>
/// Dynamic scene culling by camera distance. Items outside the cull radius
/// are kept in the scene/memory but are not drawn and not pickable.
/// </summary>
public static class SceneCulling
{
    /// <summary>Cull radius: an item is visible when distance(cam.Target, item.WorldCenter) <= Radius.</summary>
    public static float Radius = 1000000f;

    public static bool IsVisible(LoadedScene.Item item, CameraSettings cam)
    {
        if (item == null) return false;
        if (item.Mesh == null || item.Mesh.SubMeshes.Length == 0) return true;
        float d = Vector3.Distance(cam.Target, item.WorldCenter);
        // Softer: keep items whose bounding sphere can intersect the cull radius.
        return d <= Radius + item.WorldRadius;
    }
}
