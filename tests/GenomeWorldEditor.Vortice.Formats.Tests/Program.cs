using GenomeWorldEditor.Dx11.Formats.World;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var empty = new byte[] { 0x01, 0x00, 0x00 };
Check(EntityProxyReference.TryParseScalar(EntityProxyKind.Entity, empty, out var nullRef), "empty scalar parse");
Check(nullRef.IsNull && nullRef.GuidBytes == null, "empty scalar identity");

var guid = Convert.FromHexString("00112233445566778899AABBCCDDEEFF");
var payload = new byte[23];
payload[0] = 1; payload[1] = 0; payload[2] = 1;
Buffer.BlockCopy(guid, 0, payload, 3, 16);
// The final four bytes are deliberately non-zero: they must remain opaque and unchanged.
payload[19] = 0xA1; payload[20] = 0xB2; payload[21] = 0xC3; payload[22] = 0xD4;
Check(EntityProxyReference.TryParseScalar(EntityProxyKind.Entity, payload, out var entityRef), "entity scalar parse");
Check(entityRef.GuidHex == Convert.ToHexString(guid), "GUID offset");
Check(entityRef.OpaqueTail.SequenceEqual(new byte[] { 0xA1, 0xB2, 0xC3, 0xD4 }), "opaque tail");
Check(entityRef.RawData.SequenceEqual(payload), "raw payload preservation");
Check(!EntityProxyReference.TryParseScalar(EntityProxyKind.Entity, new byte[] { 1, 0, 2 }, out _), "invalid prefix rejected");
Check(!EntityProxyReference.TryParseScalar(EntityProxyKind.Entity, new byte[22], out _), "invalid size rejected");

var arrayRaw = new byte[28];
arrayRaw[0] = 1; arrayRaw[1] = 1;
Buffer.BlockCopy(payload, 0, arrayRaw, 5, 23);
Check(EntityProxyArray.TryParse(EntityProxyKind.Entity, arrayRaw, out var array), "one-element array parse");
Check(array.Items.Length == 1 && array.Items[0].GuidHex == Convert.ToHexString(guid), "array item");
Check(EntityProxyArray.TryParse(EntityProxyKind.Entity, new byte[] { 1, 0, 0, 0, 0 }, out var emptyArray) &&
      emptyArray.Items.Length == 0, "empty array");
Check(!EntityProxyArray.TryParse(EntityProxyKind.Entity, new byte[] { 1, 2, 0, 0, 0, 0 }, out _),
      "array count/length mismatch rejected");
var nullElementArray = new byte[28];
nullElementArray[0] = 1; nullElementArray[1] = 1;
nullElementArray[5] = 1; // 23-byte element with the measured null scalar prefix is not a valid array item.
Check(!EntityProxyArray.TryParse(EntityProxyKind.Entity, nullElementArray, out _),
      "null scalar element rejected in object array");

var duplicateGuid = Convert.FromHexString("FFEEDDCCBBAA99887766554433221100");
var resolver = new EntityProxyResolver(
    new[]
    {
        new EntityProxyResolver.Target { Guid = guid, Name = "Entity A", Path = "A.lrentdat" },
        new EntityProxyResolver.Target { Guid = duplicateGuid, Name = "Duplicate A", Path = "B.node" },
        new EntityProxyResolver.Target { Guid = duplicateGuid, Name = "Duplicate B", Path = "C.node" }
    },
    new[]
    {
        new EntityProxyResolver.Target { Guid = guid, Name = "Helper", IsHelperTemplate = true },
        new EntityProxyResolver.Target { Guid = duplicateGuid, Name = "Template A" }
    });

Check(resolver.Resolve(entityRef) == EntityProxyResolutionStatus.Unique, "unique entity resolution");
Check(entityRef.ResolvedName == "Entity A", "entity target");
Check(resolver.Resolve((EntityProxyReference)null) == EntityProxyResolutionStatus.Invalid, "null reference is invalid");
var missingPayload = (byte[])payload.Clone();
Buffer.BlockCopy(Convert.FromHexString("1234567890ABCDEF1234567890ABCDEF"), 0, missingPayload, 3, 16);
EntityProxyReference.TryParseScalar(EntityProxyKind.Entity, missingPayload, out var missingRef);
Check(resolver.Resolve(missingRef) == EntityProxyResolutionStatus.Missing, "missing entity remains missing");
Check(resolver.Resolve(array.Items[0]) == EntityProxyResolutionStatus.Unique, "array resolution");

var duplicatePayload = (byte[])payload.Clone();
Buffer.BlockCopy(duplicateGuid, 0, duplicatePayload, 3, 16);
EntityProxyReference.TryParseScalar(EntityProxyKind.Entity, duplicatePayload, out var ambiguous);
Check(resolver.Resolve(ambiguous) == EntityProxyResolutionStatus.Ambiguous, "ambiguous entity stays ambiguous");

EntityProxyReference.TryParseScalar(EntityProxyKind.Template, duplicatePayload, out var template);
Check(resolver.Resolve(template) == EntityProxyResolutionStatus.Unique, "template uses template index");
EntityProxyReference.TryParseScalar(EntityProxyKind.Entity, duplicatePayload, out var entityOnly);
Check(resolver.Resolve(entityOnly) == EntityProxyResolutionStatus.Ambiguous,
      "same GUID remains ambiguous in entity index");
EntityProxyReference.TryParseScalar(EntityProxyKind.Template, payload, out var helperOnly);
Check(resolver.Resolve(helperOnly) == EntityProxyResolutionStatus.Missing, "helper template excluded");

Console.WriteLine("Proxy parser/resolver tests passed.");

static void ExpectInvalid(Action action, string fragment, string message)
{
    try
    {
        action();
        throw new InvalidOperationException(message + " (no exception)");
    }
    catch (Exception ex) when (ex is InvalidDataException || ex is EndOfStreamException)
    {
        Check(ex.Message.IndexOf(fragment, StringComparison.Ordinal) >= 0, message + " (" + ex.Message + ")");
    }
}

var node1e = new byte[32];
node1e[0] = 0x1E;
ExpectInvalid(() => WorldFile.Open(node1e, "synthetic-1e.node"), "need GENOMFLE", "unwrapped NODE 0x1E rejected");
var node38 = new byte[32];
node38[0] = 0x38; node38[2] = 0x01; node38[4] = 0x01;
ExpectInvalid(() => WorldFile.Open(node38, "synthetic-38.node"), "need GENOMFLE", "unwrapped NODE 0x38 rejected");
var node48 = new byte[32];
node48[0] = 0x48; node48[2] = 0x01; node48[4] = 0x01;
ExpectInvalid(() => WorldFile.Open(node48, "synthetic-48.node"), "need GENOMFLE", "unwrapped NODE 0x48 rejected");
var stub = new byte[] { 0x47, 0x45, 0x4E, 0x4F, 0x4D, 0x45, 0x44, 0x4C, 0x38, 0x00 };
ExpectInvalid(() => WorldFile.Open(stub, "synthetic-stub.lrentdat"), "file too small", "10-byte LRENTDAT stub rejected");
var tple02 = new byte[48];
tple02[0] = 0x02; tple02[4] = 0x2A; tple02[42] = 0x04;
ExpectInvalid(() => TemplateFileReader.Parse(tple02, "synthetic-02.tple"), "Not a Genome TPLE file", "TPLE 02 header rejected");

Console.WriteLine("Synthetic format-gap rejection tests passed.");

var dataRoot = @"D:\Data\Data";
if (!Directory.Exists(dataRoot))
{
    Console.WriteLine("Local Gothic 3 corpus tests skipped: D:\\Data\\Data is absent.");
    return;
}

string Compiled(params string[] parts) => Path.Combine(new[] { dataRoot, "Projects_compiled" }.Concat(parts).ToArray());
string Template(params string[] parts) => Path.Combine(new[] { dataRoot, "Templates" }.Concat(parts).ToArray());

var shybPath = Compiled("G3_World_01", "Myrtana", "Montera_Outdoor", "G3_Myrtana_01_Outdoor_Montera_Dynamic_Objects_03", "G3_Myrtana_01_Outdoor_Montera_Dynamic_Objects_03_SHyb.node");
var cstatPath = Compiled("G3_World_01", "SysDyn_{9A103CC2-4190-4DB3-9618-0419E5445AAD}", "G3_World_01_x-105000y0z-105000_CStat.node");
var cptPath = Compiled("G3_World_01", "CPT_Content", "CPT_Quest_NPC_01", "CPT_Quest_NPC_01.lrentdat");
var dummyPath = Compiled("G3_World_01", "Myrtana", "Faring_City", "G3_Myrtana_01_Faring_Levelmesh_01", "G3_Test_Faring_Dummy_Water_01_SpG.node");
var vfxLrentPath = Compiled("G3_World_01", "Myrtana", "Faring_City", "G3_Myrtana_01_Faring_VFX", "G3_Myrtana_01_Faring_VFX.lrentdat");
var forcePath = Template("Editor", "EditorTest", "EditorTest_ForceFieldTest.tple");
var waterfallPath = Template("SFX", "SFX_Foley_Animation", "SFX_Environment", "sfx_env_water_waterfall_03.tple");
var baumPath = Template("Editor", "EditorTest", "EditorTest_Baum_MitPilzen_Einzel.tple");
var parentPath = Template("Objects", "Nature", "Nature_Trees_G3_Tree_M_CrepeMyrtle_01.tple");

Check(File.Exists(shybPath) && File.Exists(cstatPath) && File.Exists(cptPath), "control corpus files present");

var shyb = WorldFile.Open(File.ReadAllBytes(shybPath), shybPath);
Check(shyb.Ents.Count == 16 && shyb.Links.Count == 15, "SHyb control counts");
Check(!shyb.HasRetailNodeTree(), "SHyb is not retail helper tree");
Check(shyb.Ents[0].Name == "Root" && shyb.BodyOf(1).HasEntityParent, "SHyb child has parent");
Check(Convert.ToHexString(shyb.BodyOf(1).ParentGuid) == Convert.ToHexString(shyb.Ents[0].Guid), "SHyb child parent is Root");
var crystal = shyb.BodyOf(1);
var visual = crystal.Classes.First(c => c.Name == "eCVisualMeshStatic_PS");
var resource = visual.Fields.First(f => f.Name == "ResourceFileName");
Check(resource.DataSize == 2 && resource.Text == "G3_Object_Crystal_01.xcmsh", "crystal resource string");

var cstat = WorldFile.Open(File.ReadAllBytes(cstatPath), cstatPath);
Check(cstat.HasRetailNodeTree(), "CStat retail helper tree");
Check(cstat.Ents[1].Name == "" && cstat.Ents[1].Classes.Count == 0, "CStat helper empty");
Check(Convert.ToHexString(cstat.BodyOf(2).ParentGuid) == Convert.ToHexString(cstat.Ents[1].Guid), "CStat object parent is helper");

var cpt = WorldFile.Open(File.ReadAllBytes(cptPath), cptPath);
var goblin = cpt.BodyOf(1);
var npc = goblin.Classes.First(c => c.Name == "gCNPC_PS");
var level = npc.Fields.First(f => f.Name == "Level");
Check(level.Type == "long" && level.DataSize == 4, "NPC Level long is 4 bytes");
Check(level.ValueKind == WorldFile.FieldValueKind.SignedInteger && level.SignedValue == 0 && level.Text == "0", "NPC Level long decodes as signed 32-bit value");
var nav = goblin.Classes.First(c => c.Name == "gCNavigation_PS");
var working = nav.Fields.First(f => f.Name == "WorkingPoint");
Check(working.Type == "bCPropertyID" && working.DataSize == 20, "bCPropertyID is 20 bytes");
Check(working.RawData[16] == 0 && working.RawData[17] == 0 && working.RawData[18] == 0 && working.RawData[19] == 0, "bCPropertyID tail zeros");

ExpectInvalid(() => WorldFile.Open(File.ReadAllBytes(dummyPath), dummyPath), "need GENOMFLE", "Faring dummy water rejected");
ExpectInvalid(() => WorldFile.Open(File.ReadAllBytes(vfxLrentPath), vfxLrentPath), "need GENOMFLE", "Faring VFX lrentdat rejected");
ExpectInvalid(() => TemplateFileReader.Parse(File.ReadAllBytes(forcePath), forcePath), "Not a Genome TPLE file", "ForceField TPLE 02 rejected");
ExpectInvalid(() => TemplateFileReader.Parse(File.ReadAllBytes(waterfallPath), waterfallPath), "requested 24438 bytes", "waterfall table desync");

var baum = TemplateFileReader.Parse(File.ReadAllBytes(baumPath), baumPath);
var child = baum.Headers.First(h => !h.HelperParent && h.Name == "G3_Speedtree_Broadleaf_03_Var_06");
Check(child.PropertySets.Length == 0 && child.Properties.Length == 0, "RefTemplate child stores no Property Sets");
Check(child.RefTemplate == "8243EF1B8F62474FAFACAAAC970CEAF100000000", "RefTemplate GUID");
var parentDoc = TemplateFileReader.Parse(File.ReadAllBytes(parentPath), parentPath);
var parentHeader = parentDoc.Headers.First(h => !h.HelperParent);
Check(parentHeader.Guid == child.RefTemplate, "RefTemplate resolves to parent non-helper GUID");
Check(parentHeader.PropertySets.Length == 4 && parentHeader.Properties.Length == 24, "parent stores Property Sets");

Console.WriteLine("Local corpus format-gap tests passed.");
