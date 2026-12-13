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
                    Matrix4x4 local = LocalMatrix(node, motion, time);
                    Matrix4x4 parent = node.Parent >= 0 ? g[node.Parent] : Matrix4x4.Identity;
                    g[i] = local * parent; // row-vector: childWorld = local * parentWorld
                    done[i] = true; progress = true;
                }
                if (!progress) break;
            }
            for (int i = 0; i < n; i++) if (!done[i])
            {
                var node = actor.Nodes[i];
                Matrix4x4 local = LocalMatrix(node, motion, time);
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

        /// <summary>
        /// Max exports each deform bone as Name_ROOT (pivot) + Name (keys) + Name_END (length to the next joint).
        /// The .xmot keys are already in the space of the previous animated bone, so they include that pivot and length.
        /// Leaving the helper bind pose in the chain applies it twice and folds the torso and legs in half.
        /// Helpers with no track become identity while a motion is playing. The bind pose (motion == null) keeps them,
        /// so the rest mesh stays put.
        /// </summary>
        private static Matrix4x4 LocalMatrix(XactActor.Node node, XmotData? motion, float time)
        {
            if (motion != null && IsBindHelper(node.Name))
            {
                XmotData.Joint? exact = ExactTrack(motion, node.Name);
                if (exact == null) return Matrix4x4.Identity;
                Matrix4x4 helped = node.Transform;
                ApplyXmot(ref helped, node, exact, time);
                return helped;
            }
            Matrix4x4 local = node.Transform;
            if (motion != null)
            {
                XmotData.Joint? t = FindTrack(motion, node.Name);
                if (t != null) ApplyXmot(ref local, node, t, time);
            }
            return local;
        }

        private static bool IsBindHelper(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            return name.EndsWith("_ROOT", StringComparison.OrdinalIgnoreCase)
                || name.EndsWith("_END", StringComparison.OrdinalIgnoreCase);
        }

        private static XmotData.Joint? ExactTrack(XmotData motion, string nodeName)
        {
            for (int i = 0; i < motion.Joints.Count; i++)
                if (string.Equals(motion.Joints[i].Name, nodeName, StringComparison.OrdinalIgnoreCase))
                    return motion.Joints[i];
            return null;
        }

        /// <summary>
        /// EMFX SkeletalMotionInstance::CalcNodeTransform writes the sampled track,
        /// or the motion pose when that track has no keys. It does not add a delta
        /// on top of the actor bind.
        /// </summary>
        private static void ApplyXmot(ref Matrix4x4 local, XactActor.Node node, XmotData.Joint t, float time)
        {
            Vector3 pos = t.PositionKeys.Count > 0 ? t.SamplePosition(time) : t.PosePosition;
            Quaternion rot = t.RotationKeys.Count > 0 ? t.SampleRotation(time) : t.PoseRotation;
            Vector3 scale = t.ScaleKeys.Count > 0 ? t.SampleScale(time) : t.PoseScale;
            Matrix4x4 o = XactActor.Mat.BuildLocalMatrix(pos, Norm(rot), scale, node.OrgScaleOrient, node.OrgShear);
            GenomeCoords.ShiftMatrix(ref o);
            local = o;
        }

        private static Quaternion Norm(Quaternion q) { float l = q.Length(); return l > 1e-6f ? Quaternion.Normalize(q) : Quaternion.Identity; }
    }
}
