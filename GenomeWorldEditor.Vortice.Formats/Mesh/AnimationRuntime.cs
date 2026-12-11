using System;
using System.Numerics;

namespace GenomeWorldEditor.Dx11.Formats.Mesh
{
    /// <summary>Port of Android GenomeDataViewer animation helpers (computeGlobals/applyXmot).</summary>
    public static class AnimationRuntime
    {
        public static Matrix4x4[] ComputeGlobals(XactActor actor, XmotData? motion, float time)
        {
            int n = actor.Nodes.Count;
            var g = new Matrix4x4[n];
            var done = new bool[n];
            for (int i = 0; i < n; i++) g[i] = Matrix4x4.Identity;

            for (int pass = 0; pass < n; pass++)
            {
                bool progress = false;
                for (int i = 0; i < n; i++)
                {
                    if (done[i]) continue;
                    var node = actor.Nodes[i];
                    if (node.Parent >= 0 && !done[node.Parent]) continue;
                    Matrix4x4 local = node.Transform;
                    XmotData.Joint? t = motion != null ? FindTrack(motion, node.Name) : null;
                    if (t != null) ApplyXmot(ref local, node, actor, t, time);
                    Matrix4x4 parent = node.Parent >= 0 ? g[node.Parent] : Matrix4x4.Identity;
                    g[i] = local * parent; // row-vector: childWorld = local * parentWorld
                    done[i] = true; progress = true;
                }
                if (!progress) break;
            }
            for (int i = 0; i < n; i++) if (!done[i])
            {
                var node = actor.Nodes[i];
                Matrix4x4 local = node.Transform;
                XmotData.Joint? t = motion != null ? FindTrack(motion, node.Name) : null;
                if (t != null) ApplyXmot(ref local, node, actor, t, time);
                g[i] = node.Parent >= 0 && node.Parent < n ? local * g[node.Parent] : local;
            }
            return g;
        }

        public static XmotData.Joint? FindTrack(XmotData motion, string nodeName)
        {
            for (int i = 0; i < motion.Joints.Count; i++)
                if (string.Equals(motion.Joints[i].Name, nodeName, StringComparison.OrdinalIgnoreCase))
                    return motion.Joints[i];
            // suffix fallback like XactActor.FindNode
            int us = nodeName.IndexOf('_');
            string suf = us > 0 ? nodeName.Substring(us + 1) : nodeName;
            if (suf == nodeName) return null;
            int best = -1;
            for (int i = 0; i < motion.Joints.Count; i++)
            {
                string nn = motion.Joints[i].Name;
                int us2 = nn.IndexOf('_');
                string suf2 = us2 > 0 ? nn.Substring(us2 + 1) : nn;
                if (string.Equals(suf2, suf, StringComparison.OrdinalIgnoreCase)) { if (best < 0) best = i; else { best = -2; break; } }
            }
            return best >= 0 ? motion.Joints[best] : null;
        }

        private static void ApplyXmot(ref Matrix4x4 local, XactActor.Node node, XactActor actor, XmotData.Joint t, float time)
        {
            Vector3 sp = t.SamplePosition(time);
            Quaternion sq = t.SampleRotation(time);
            Vector3 ss = t.SampleScale(time);
            Quaternion so = node.OrgScaleOrient;
            Vector3 shv = node.OrgShear;

            bool forceUsePose = node.Parent < 0;
            if (!forceUsePose && node.Parent >= 0 && node.Parent < actor.Nodes.Count)
            {
                if (actor.Nodes[node.Parent].Parent < 0) forceUsePose = true;
            }
            Vector3 basePos = forceUsePose ? t.PosePosition : node.OrgPos;
            Vector3 baseScale = forceUsePose ? t.PoseScale : node.OrgScale;
            Quaternion baseRot = forceUsePose ? t.PoseRotation : node.OrgRot;

            Vector3 outPos = new Vector3(basePos.X + (sp.X - t.PosePosition.X), basePos.Y + (sp.Y - t.PosePosition.Y), basePos.Z + (sp.Z - t.PosePosition.Z));
            Vector3 outScale = new Vector3(baseScale.X + (ss.X - t.PoseScale.X), baseScale.Y + (ss.Y - t.PoseScale.Y), baseScale.Z + (ss.Z - t.PoseScale.Z));

            Matrix4x4 poseR = Matrix4x4.CreateFromQuaternion(Norm(t.PoseRotation));
            Matrix4x4 sampR = Matrix4x4.CreateFromQuaternion(Norm(sq));
            Matrix4x4 baseR = Matrix4x4.CreateFromQuaternion(Norm(baseRot));
            Matrix4x4 invPoseR; Matrix4x4.Invert(poseR, out invPoseR);
            Matrix4x4 outRotM = baseR * invPoseR * sampR;
            Quaternion outRot = XactActor.Mat.ToQuat(outRotM);

            Matrix4x4 o = XactActor.Mat.BuildLocalMatrix(outPos, outRot, outScale, so, shv);
            XactActor.Mat.ShiftMatrixCoords(ref o);
            local = o;
        }

        private static Quaternion Norm(Quaternion q) { float l = q.Length(); return l > 1e-6f ? Quaternion.Normalize(q) : Quaternion.Identity; }
    }
}
