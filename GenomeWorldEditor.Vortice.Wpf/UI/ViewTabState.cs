using GenomeWorldEditor.Dx11.Formats.Mesh;
using GenomeWorldEditor.Dx11.Formats.World;
using GenomeWorldEditor.Dx11.Geometry;
using GenomeWorldEditor.Dx11.Interfaces;
using GenomeWorldEditor.Dx11.Rendering;
using Microsoft.Win32;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Numerics;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace GenomeWorldEditor.Dx11.Wpf.UI;

internal sealed class ViewTabState
{
    // Only UI rows live here. Geometry and selection remain in the viewport context.
    public System.Collections.ObjectModel.ObservableCollection<EyeRow> SceneRows { get; set; } = new();
    public LoadedScene? Scene;
    public Vector3 CamTarget = Vector3.Zero;
    public float CamDistance = 25f;
    public float CamYaw = 0.6f;
    public float CamPitch = 0.4f;
    public XmotData? Motion;
    public float AnimTime;
    public bool AnimPlaying;
    public DateTime AnimLastTick = DateTime.UtcNow;
    public Matrix4x4 AnimBaseTransform = Matrix4x4.Identity;
    public int AnimItemIndex = -1;
    public XactActor? Actor;
    public ActorSkinData? ActorSkin;
    public Matrix4x4[] RestGlobals = Array.Empty<Matrix4x4>();
    public Matrix4x4[] InvBind = Array.Empty<Matrix4x4>();
    public VertexPositionNormalTexture[][] BindPoseVerts = Array.Empty<VertexPositionNormalTexture[]>();
    public int[][] SubmeshVertToOrg = Array.Empty<int[]>();
}
