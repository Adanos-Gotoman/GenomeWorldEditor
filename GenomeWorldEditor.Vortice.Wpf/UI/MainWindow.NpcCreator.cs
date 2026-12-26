using System.IO;
using System.Windows;
using GenomeWorldEditor.Dx11.Formats.World;
using GenomeWorldEditor.Dx11.Rendering;

namespace GenomeWorldEditor.Dx11.Wpf.UI;

public partial class MainWindow
{
    WorldFile.HumanNpcDressCatalog? _humanNpcDressCache;
    string _humanNpcDressRoot = "";

    private void CreateNpc_Click(object sender, RoutedEventArgs e)
    {
        if (_activeTab != "world" || string.IsNullOrWhiteSpace(_projectDir) ||
            string.IsNullOrWhiteSpace(_openWorldDir) || !Directory.Exists(_openWorldDir))
        {
            MessageBox.Show(this, "Open an original Gothic 3 project before creating an NPC.", "Create NPC",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        string? dataRoot = ResolveHumanNpcDataRoot();
        if (dataRoot == null)
        {
            MessageBox.Show(this,
                "The configured game Data folder does not contain the measured human NPC templates and seed files. " +
                "Add the correct loose Data root to the editor's indexed Data folders. No files were changed.",
                "Create NPC", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        List<DiegoTarget> targets;
        try { targets = FindDiegoTargets(); }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Could not read the project's registered sector layers: " + ex.Message,
                "Create NPC", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (targets.Count == 0)
        {
            MessageBox.Show(this,
                "No registered Dynamic (.lrentdat) layer was found in the enabled sectors of this world. No files were changed.",
                "Create NPC", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var catalog = new WorldFile.HumanNpcFactoryCatalog { DataRoot = dataRoot };
        WorldFile.HumanNpcDressCatalog dress;
        if (_humanNpcDressCache != null && string.Equals(_humanNpcDressRoot, dataRoot, StringComparison.OrdinalIgnoreCase))
        {
            dress = _humanNpcDressCache;
            Log("Create NPC: dress catalog cache");
        }
        else
        {
            Log("Create NPC: loading dress catalog");
            if (!WorldFile.TryLoadHumanNpcDressCatalog(catalog, out dress, out string catalogError))
            {
                MessageBox.Show(this, catalogError, "Create NPC", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            _humanNpcDressCache = dress;
            _humanNpcDressRoot = dataRoot;
        }

        var choices = targets.Select(t => new DiegoTargetChoice { Sector = t.Sector, Layer = t.Layer, Path = t.Path }).ToList();
        var creator = new NpcCreatorWindow(dress, choices, _thumbnails) { Owner = this };
        if (creator.ShowDialog() != true || creator.SelectedHead == null || creator.SelectedBody == null
            || creator.SelectedTarget == null)
            return;

        string destination = creator.SelectedTarget.Path;
        string backup = destination + ".before-npc-" + DateTime.Now.ToString("yyyyMMdd-HHmmss");
        try
        {
            File.Copy(destination, backup, false);
            var eye = _camera.GetEye();
            var target = _camera.Target;
            var forward = target - eye;
            if (forward.LengthSquared() < 0.0001f)
                throw new InvalidOperationException("Camera direction is degenerate; cannot choose a safe spawn transform.");
            forward = System.Numerics.Vector3.Normalize(forward);
            var spawn = eye + forward * 25f;
            float[] matrix =
            {
                1,0,0,0,
                0,1,0,0,
                0,0,1,0,
                spawn.X,spawn.Z,spawn.Y,1
            };
            var request = new WorldFile.HumanNpcCreateRequest
            {
                Name = creator.NpcName,
                HeadTplePath = creator.SelectedHead.TemplatePath,
                BodyTplePath = creator.SelectedBody.TemplatePath,
                WriteCardInventory = true,
                HairTplePath = creator.SelectedHair?.TemplatePath ?? "",
                BeardTplePath = creator.SelectedBeard?.TemplatePath ?? "",
                RightHandGuid = creator.SelectedRightHand?.Guid ?? "",
                LeftHandGuid = creator.SelectedLeftHand?.Guid ?? "",
                HelmetGuid = creator.SelectedHelmet?.Guid ?? "",
                AmuletGuid = creator.SelectedAmulet?.Guid ?? "",
                Ring1Guid = creator.SelectedRing1?.Guid ?? "",
                Ring2Guid = creator.SelectedRing2?.Guid ?? "",
                RangedGuid = creator.SelectedRanged?.Guid ?? "",
                RangedSlot = creator.SelectedRangedSlot
            };
            foreach (var stack in creator.InventoryStacks)
                request.InventoryStacks.Add(stack);

            if (!WorldFile.TryCreateHumanNpcBundle(destination, catalog, request, matrix, out var result))
            {
                try { File.Delete(backup); } catch { }
                MessageBox.Show(this, result.Error, "Create NPC", MessageBoxButton.OK, MessageBoxImage.Error);
                Log("Create NPC failed: " + result.Error);
                return;
            }

            try { MeshViewport.CurrentScene?.InvalidateSourceIndex(); } catch { }
            Log("Create NPC: sector=" + creator.SelectedTarget.Sector + " layer=" + creator.SelectedTarget.Layer);
            Log("Create NPC: " + destination);
            Log("Create NPC: backup " + backup);
            Log("Create NPC: GUID " + Convert.ToHexString(result.NpcGuid));
            Log("Create NPC: name=" + creator.NpcName + " head=" + creator.SelectedHead.TemplateName + " body=" + creator.SelectedBody.TemplateName);
            RefreshSectorPayload(destination);
            ReloadOpenProjectAfterSectorWrite(destination);
            MessageBox.Show(this,
                creator.NpcName + " was created in " + creator.SelectedTarget.Sector + " / " + creator.SelectedTarget.Layer + ".\n\n" +
                "Backup: " + backup,
                "Create NPC", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Create NPC failed: " + ex.Message, "Create NPC",
                MessageBoxButton.OK, MessageBoxImage.Error);
            Log("Create NPC exception: " + ex);
        }
    }

    private string? ResolveHumanNpcDataRoot()
    {
        static bool HasFactorySources(string root)
        {
            string[] required =
            {
                Path.Combine("Templates", "NPC", "_NPCs", "Outlaws_OutNovice_01.tple"),
                Path.Combine("Templates", "Navigation", "Navigation", "Nav_Freepoints_Stand.tple"),
                Path.Combine("Templates", "NPC", "__Master_Humans", "HumanBodyParts_Head_Head01.tple"),
                Path.Combine("Templates", "NPC", "__Master_Humans", "HumanBodyParts_Body_Body_Out_Novice_02.tple"),
                Path.Combine("Projects_compiled", "G3_World_01", "Myrtana", "Vangard_City", "G3_Myrtana_01_Vangard_NPC_01", "G3_Myrtana_01_Vangard_NPC_01.lrentdat"),
                Path.Combine("Projects_compiled", "G3_World_01", "SysDyn_{9A103CC2-4190-4DB3-9618-0419E5445AAD}", "SysDyn_{9A103CC2-4190-4DB3-9618-0419E5445AAD}.lrentdat")
            };
            return required.All(p => File.Exists(Path.Combine(root, p)));
        }

        var candidates = new List<string>();
        if (!string.IsNullOrWhiteSpace(_saveDataFolder)) candidates.Add(_saveDataFolder);
        try { candidates.AddRange(_resolver.Roots); } catch { }
        foreach (string candidate in candidates.Where(Directory.Exists).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                string full = Path.GetFullPath(candidate);
                if (HasFactorySources(full)) return full;
            }
            catch { }
        }
        return null;
    }
}
