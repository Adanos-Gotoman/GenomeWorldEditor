using System.Numerics;
using GenomeWorldEditor.Dx11.Formats.Mesh;
using GenomeWorldEditor.Dx11.Geometry;
using GenomeWorldEditor.Dx11.Rendering;

namespace GenomeWorldEditor.Dx11.Wpf.UI;

internal static class ActorSkinning
{
    public static void Apply(ActorSkinData skin, XmotData motion, float time, int itemIndex)
    {
        var scene = MeshViewport.CurrentScene;
        if (scene == null || itemIndex < 0 || itemIndex >= scene.Items.Count) return;
        var item = scene.Items[itemIndex];
        var actor = skin.Actor;
        var globals = AnimationRuntime.ComputeGlobals(actor, motion, time);
        Span<int> bIdx = stackalloc int[4];
        Span<float> bW = stackalloc float[4];

        for (int si = 0; si < item.Mesh.SubMeshes.Length && si < skin.BindPose.Length; si++)
        {
            var sub = item.Mesh.SubMeshes[si];
            var bind = skin.BindPose[si];
            var v2o = skin.VertToOrg[si];
            int mi = si < skin.SubMeshToActorMesh.Length ? skin.SubMeshToActorMesh[si] : 0;
            if (mi < 0 || mi >= actor.Meshes.Count) continue;
            var am = actor.Meshes[mi];

            for (int vi = 0; vi < sub.Vertices.Length && vi < bind.Length; vi++)
            {
                int org = vi < v2o.Length ? v2o[vi] : -1;
                var bp = bind[vi];
                if (org < 0 || org >= am.FirstWeightIndexPerVertex.Length || am.SkinBoneIds.Length == 0)
                {
                    sub.Vertices[vi] = bp;
                    continue;
                }
                int start = am.FirstWeightIndexPerVertex[org];
                int end = (org + 1 < am.FirstWeightIndexPerVertex.Length) ? am.FirstWeightIndexPerVertex[org + 1] : am.SkinWeightCount;
                if (end > am.SkinWeights.Length) end = am.SkinWeights.Length;

                Matrix4x4 skinMat = Matrix4x4.Identity;
                bool hasSkin = false;
                float sum = 0f;
                int count = 0;
                float minW = float.MaxValue;
                int minI = 0;
                for (int wi = start; wi < end && wi < am.SkinWeights.Length; wi++)
                {
                    int remappedBone = wi < am.SkinBoneIndices.Length ? am.SkinBoneIndices[wi] : -1;
                    int bone = remappedBone >= 0 && remappedBone < am.SkinBoneIds.Length ? am.SkinBoneIds[remappedBone] : remappedBone;
                    float w = am.SkinWeights[wi];
                    if (bone < 0 || bone >= globals.Length || w <= 1e-6f) continue;
                    if (count < 4) { bIdx[count] = bone; bW[count] = w; if (w < minW) { minW = w; minI = count; } count++; }
                    else if (w > minW) { bIdx[minI] = bone; bW[minI] = w; minW = bW[0]; minI = 0; for (int j = 1; j < 4; j++) if (bW[j] < minW) { minW = bW[j]; minI = j; } }
                }
                if (count > 0)
                {
                    for (int j = 0; j < count; j++) sum += bW[j];
                    if (sum > 1e-6f)
                    {
                        skinMat = default;
                        for (int j = 0; j < count; j++)
                        {
                            float w = bW[j] / sum;
                            var smat = skin.InvBind[bIdx[j]] * globals[bIdx[j]];
                            skinMat = AddWeighted(skinMat, smat, w);
                        }
                        hasSkin = true;
                    }
                }
                if (!hasSkin)
                {
                    int node = Math.Min(am.Node, globals.Length - 1);
                    skinMat = node >= 0 && node < skin.InvBind.Length ? skin.InvBind[node] * globals[node] : Matrix4x4.Identity;
                }

                Vector3 sp = Vector3.Transform(bp.Position, skinMat);
                Vector3 sn = Vector3.TransformNormal(bp.Normal, skinMat);
                float nl = sn.Length();
                if (nl > 1e-6f) sn /= nl; else sn = Vector3.UnitZ;
                sub.Vertices[vi] = new VertexPositionNormalTexture(sp, sn, bp.TextureCoordinate);
            }
        }

        MeshViewport.InvalidateItemVertices(itemIndex);
    }

    static Matrix4x4 AddWeighted(Matrix4x4 acc, Matrix4x4 m, float w)
    {
        acc.M11 += m.M11 * w; acc.M12 += m.M12 * w; acc.M13 += m.M13 * w; acc.M14 += m.M14 * w;
        acc.M21 += m.M21 * w; acc.M22 += m.M22 * w; acc.M23 += m.M23 * w; acc.M24 += m.M24 * w;
        acc.M31 += m.M31 * w; acc.M32 += m.M32 * w; acc.M33 += m.M33 * w; acc.M34 += m.M34 * w;
        acc.M41 += m.M41 * w; acc.M42 += m.M42 * w; acc.M43 += m.M43 * w; acc.M44 += m.M44 * w;
        return acc;
    }
}
