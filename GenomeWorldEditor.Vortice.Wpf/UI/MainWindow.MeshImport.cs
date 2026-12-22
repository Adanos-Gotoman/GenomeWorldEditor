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

public partial class MainWindow
{
    private void ImportMesh_Click(object sender, RoutedEventArgs e)
    {
        Log("Import Mesh: open dialog");
        var dlg = new OpenFileDialog { Filter = "Mesh (*.xcmsh;*.xmsh;*.xnvmsh)|*.xcmsh;*.xmsh;*.xnvmsh|All files (*.*)|*.*", Title = "Import Mesh" };
        if (dlg.ShowDialog(this) != true) { Log("Import Mesh: canceled"); return; }
        LoadMeshFile(dlg.FileName);
    }

    private void ImportActor_Click(object sender, RoutedEventArgs e)
    {
        Log("Import Actor: open dialog");
        var dlg = new OpenFileDialog { Filter = "Actor (*.xact;*.xmac;*._xmac)|*.xact;*.xmac;*._xmac|All files (*.*)|*.*", Title = "Import Actor" };
        if (dlg.ShowDialog(this) != true) { Log("Import Actor: canceled"); return; }
        LoadMeshFile(dlg.FileName);
    }

    private void LoadMeshFile(string path)
    {
        try
        {
            var result = AssetImport.LoadMeshFile(path);
            var loaded = result.Mesh;
            string name = Path.GetFileName(path) ?? path;
            bool merge = _activeTab == "viewer" && ChkViewerMerge.IsChecked == true;
            var existing = MeshViewport.CurrentScene;
            if (merge && existing != null && existing.Items.Count > 0)
            {
                var item = new LoadedScene.Item
                {
                    Mesh = loaded,
                    Transform = System.Numerics.Matrix4x4.Identity,
                    OriginalTransform = System.Numerics.Matrix4x4.Identity,
                    WorldCenter = loaded.Center,
                    OriginalWorldCenter = loaded.Center,
                    WorldRadius = loaded.Radius,
                    LocalMin = loaded.LocalMin,
                    LocalMax = loaded.LocalMax,
                    Name = name,
                    SourceFile = path
                };
                existing.Items.Add(item);
                AddSectorStatItem(item);
                int index = existing.Items.Count - 1;
                FrameSceneItems(existing);
                MeshViewport.NoteSceneGrew();
                MeshViewport.Select(-1);
                RefreshScenePanels();
                Log($"Mesh merged: {name} subs={loaded.SubMeshes.Length} center={loaded.Center} radius={loaded.Radius:0.##}");
                return;
            }

            _actorSkin = null;
            _currentMotion = null;
            _animPlaying = false;
            _animTime = 0f;
            SetAnimTransportVisible(false);
            _actorSkin = result.Skin;

            _sceneBuiltFromIndex = false;
            var scene = new LoadedScene();
            scene.Items.Add(new LoadedScene.Item { Mesh = loaded, Transform = System.Numerics.Matrix4x4.Identity, OriginalTransform = System.Numerics.Matrix4x4.Identity, WorldCenter = loaded.Center, OriginalWorldCenter = loaded.Center, WorldRadius = loaded.Radius, LocalMin = loaded.LocalMin, LocalMax = loaded.LocalMax, Name = name, SourceFile = path });
            scene.Center = loaded.Center;
            scene.Radius = loaded.Radius;
            MeshViewport.SetScene(scene);
            MeshViewport.Select(_activeTab == "world" ? 0 : -1);
            _camera.Target = loaded.Center;
            RefreshScenePanels();
            if (Math.Abs(_camera.Distance - 25f) < 0.01f) _camera.Distance = CameraSettings.FitDistance(loaded.Radius);
            try { if (BtnAnimAdminImportAni != null) BtnAnimAdminImportAni.IsEnabled = result.IsActor && _actorSkin != null; } catch { }
            if (result.IsActor)
            {
                Log("Actor loaded - Import ANI enabled.");
            }
            Log($"Mesh loaded: {name} subs={loaded.SubMeshes.Length} center={loaded.Center} radius={loaded.Radius:0.##}");
        }
        catch (Exception ex) { Log("Mesh import error: " + ex); MessageBox.Show(this, ex.ToString(), "Mesh import error"); }
    }

    private void FrameSceneItems(LoadedScene scene)
    {
        var min = new Vector3(float.MaxValue);
        var max = new Vector3(float.MinValue);
        bool any = false;
        for (int i = 0; i < scene.Items.Count; i++)
        {
            var it = scene.Items[i];
            if (it.LocalMax.X < it.LocalMin.X && it.WorldRadius <= 0f) continue;
            any = true;
            min = Vector3.Min(min, it.LocalMin);
            max = Vector3.Max(max, it.LocalMax);
        }
        if (!any) return;
        var center = (min + max) * 0.5f;
        var ext = max - min;
        float radius = Math.Max(ext.X, Math.Max(ext.Y, ext.Z)) * 0.5f;
        if (radius < 1f) radius = 1f;
        scene.Center = center;
        scene.Radius = radius;
        _camera.Target = center;
        _camera.Distance = CameraSettings.FitDistance(radius);
    }

    private void PlaceMeshInFront(string path)
    {
        try
        {
            var result = AssetImport.LoadMeshFile(path);
            var loaded = result.Mesh;
            var eye = _camera.GetEye();
            var look = _camera.Target - eye;
            if (look.LengthSquared() < 1e-8f) look = new System.Numerics.Vector3(-1f, 0f, 0f);
            else look = System.Numerics.Vector3.Normalize(look);
            float dist = MathF.Max(600f, loaded.Radius * 2.8f);
            var center = eye + look * dist;
            var tr = System.Numerics.Matrix4x4.CreateTranslation(center - loaded.Center);
            var scene = MeshViewport.CurrentScene ?? new LoadedScene();
            bool fresh = MeshViewport.CurrentScene == null;
            if (fresh) _sceneBuiltFromIndex = false;
            string guid = NewSceneGuid(scene);
            var item = new LoadedScene.Item
            {
                Mesh = loaded,
                Transform = tr,
                OriginalTransform = tr,
                WorldCenter = center,
                OriginalWorldCenter = center,
                WorldRadius = loaded.Radius,
                LocalMin = loaded.LocalMin,
                LocalMax = loaded.LocalMax,
                Name = System.IO.Path.GetFileName(path) ?? path,
                SourceFile = path,
                Guid = guid,
                Kind = KindForPlaced(path),
                Terrain = (System.IO.Path.GetFileName(path) ?? "").Contains("Landscape_Cell", StringComparison.OrdinalIgnoreCase),
                Inserted = true
            };
            bool appendRow = SceneMeshesList.Items.Count == scene.Items.Count;
            scene.Items.Add(item);
            int index = scene.Items.Count - 1;
            if (fresh) MeshViewport.SetScene(scene);
            else MeshViewport.NoteSceneGrew();
            AddSectorStatItem(item);
            if (appendRow)
                CurrentTabState.SceneRows.Add(new EyeRow(SceneRowLabel(index, item), item.SourceFile ?? "", index, EyeRow.Kind.SceneItem, false));
            else RefreshScenePanels();
            RevealPlaced(item);
            MeshViewport.Select(index);
            _syncingListSelection = true;
            try
            {
                if (index >= 0 && index < SceneMeshesList.Items.Count)
                {
                    SceneMeshesList.SelectedIndex = index;
                    SceneMeshesList.ScrollIntoView(SceneMeshesList.Items[index]);
                }
            }
            finally { _syncingListSelection = false; }
            RefreshObjectParams();
            _listsHeld = false;
            AnnotateSectorRowsForSources(new[] { item.SourceFile });
            _undo.Push(new SceneOp { Kind = SceneOpKind.Insert, Item = item, Index = index });
            _redo.Clear();
            FocusPlaced(item);
            Log($"Placed in front of camera: {item.Name} guid={guid}. Select one sector in Sector Data and Save world. The mesh is registered in that file, including when the sector has never used it.");
        }
        catch (Exception ex) { Log("Place mesh error: " + ex); MessageBox.Show(this, ex.ToString(), "Mesh import error"); }
    }

    private void RevealPlaced(LoadedScene.Item item)
    {
        int bit = FilterKindBit(item.Kind);
        if (bit != 0) _filterHave |= bit;
        bool hidden = !MeshViewport.CategoryVisible(item);
        if (hidden)
        {
            switch (item.Kind)
            {
                case LoadedScene.StreamKind.Actor: MeshViewport.ShowActors = true; Log("Actors: ON"); break;
                case LoadedScene.StreamKind.Node: MeshViewport.ShowNodes = true; Log("Nodes: ON"); break;
                case LoadedScene.StreamKind.Entity: MeshViewport.ShowEntities = true; Log("Entities: ON"); break;
                case LoadedScene.StreamKind.Tree: MeshViewport.ShowTrees = true; Log("Trees: ON"); break;
                case LoadedScene.StreamKind.Grass: MeshViewport.ShowGrass = true; Log("Grass: ON"); break;
            }
        }
        SyncFilterChecks();
    }

    private void FocusPlaced(LoadedScene.Item item)
    {
        _camera.Target = item.WorldCenter;
        float r = item.WorldRadius;
        if (!(r > 1f) || float.IsNaN(r)) r = 400f;
        if (r > 8000f) r = 8000f;
        float dist = r * 2.8f;
        if (dist < 400f) dist = 400f;
        if (dist > 20000f) dist = 20000f;
        _camera.Distance = dist;
    }

    private static LoadedScene.StreamKind KindForPlaced(string path)
    {
        string ext = System.IO.Path.GetExtension(path).ToLowerInvariant();
        if (ext == ".spt") return LoadedScene.StreamKind.Tree;
        if (ext == ".xact" || ext == ".xmac" || ext == "._xmac") return LoadedScene.StreamKind.Actor;
        return LoadedScene.StreamKind.Node;
    }

    private static string NewSceneGuid(LoadedScene scene)
    {
        for (int n = 0; n < 6; n++)
        {
            string g = Guid.NewGuid().ToString("N").ToUpperInvariant();
            bool hit = false;
            for (int i = 0; i < scene.Items.Count; i++)
            {
                if (string.Equals(scene.Items[i].Guid, g, StringComparison.OrdinalIgnoreCase)) { hit = true; break; }
            }
            if (!hit) return g;
        }
        return Guid.NewGuid().ToString("N").ToUpperInvariant();
    }
}
