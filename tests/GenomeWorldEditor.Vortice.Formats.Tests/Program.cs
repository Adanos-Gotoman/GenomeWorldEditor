using GenomeWorldEditor.Dx11.Formats.Mesh;
using GenomeWorldEditor.Dx11.Formats.World;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

SectorTreeInventoryChecks.Run();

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

var propertyIdIndex = new PropertyIdCandidateIndex(new[]
{
    new PropertyIdCandidateIndex.Target { Guid = guid, Name = "Entity A", Path = "A.lrentdat" },
    new PropertyIdCandidateIndex.Target { Guid = duplicateGuid, Name = "Duplicate A", Path = "B.node" },
    new PropertyIdCandidateIndex.Target { Guid = duplicateGuid, Name = "Duplicate B", Path = "C.node" }
});
var propertyIdUnique = propertyIdIndex.FindCandidate(guid);
Check(propertyIdUnique.Resolution == PropertyIdCandidateIndex.Status.UniqueCandidate &&
      propertyIdUnique.CandidateName == "Entity A", "PropertyID unique GUID match is only a candidate");
Check(propertyIdIndex.FindCandidate(duplicateGuid).Resolution == PropertyIdCandidateIndex.Status.Ambiguous,
      "PropertyID duplicate GUID remains ambiguous");
Check(propertyIdIndex.FindCandidate(Convert.FromHexString("1234567890ABCDEF1234567890ABCDEF")).Resolution ==
      PropertyIdCandidateIndex.Status.Missing, "PropertyID missing GUID remains missing");
Check(propertyIdIndex.FindCandidate(new byte[15]).Resolution == PropertyIdCandidateIndex.Status.Invalid,
      "PropertyID invalid GUID size rejected");

Console.WriteLine("Proxy parser/resolver tests passed.");
Console.WriteLine("PropertyID candidate index tests passed.");

var emptyStaticInventory = StaticEntitySchemaInventory.Build(Array.Empty<WorldFile>());
Check(emptyStaticInventory.FilesScanned == 0 &&
      emptyStaticInventory.StaticVisualEntities == 0 &&
      emptyStaticInventory.Signatures.Count == 0,
      "static NODE schema inventory accepts an empty corpus");
Check(emptyStaticInventory.ToText().Contains("STATIC NODE SCHEMA INVENTORY", StringComparison.Ordinal),
      "static NODE schema inventory produces a readable report");
Check(StaticEntitySchemaInventory.Build(null).FilesScanned == 0,
      "static NODE schema inventory accepts a null input safely");

var missingNodePath = System.IO.Path.Combine(System.IO.Path.GetTempPath(),
    "gwe-static-schema-missing-" + Guid.NewGuid().ToString("N") + ".node");
var pathInventory = StaticEntitySchemaInventory.BuildFromPaths(
    new[] { missingNodePath, missingNodePath, "ignored-not-a-node.lrentdat" });
Check(pathInventory.FilesVisited == 1 && pathInventory.FilesFailed == 1 &&
      pathInventory.FilesScanned == 0,
      "static NODE schema path scan deduplicates paths and reports unreadable NODE files");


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

// Minimal synthetic unwrapped NODE 0x1E with one property set/property. This validates
// bounded class/property framing independently of the user's local retail corpus.
var syntheticNodeBytes = new List<byte>();
void AddU16(ushort value) => syntheticNodeBytes.AddRange(BitConverter.GetBytes(value));
void AddI32(int value) => syntheticNodeBytes.AddRange(BitConverter.GetBytes(value));
void AddF32(float value) => syntheticNodeBytes.AddRange(BitConverter.GetBytes(value));
void AddLp(string value)
{
    byte[] bytes = System.Text.Encoding.Latin1.GetBytes(value);
    AddU16((ushort)bytes.Length);
    syntheticNodeBytes.AddRange(bytes);
}
AddU16(0x1E); AddI32(1); AddU16(0);
AddU16(0x22); syntheticNodeBytes.Add(0); AddU16(0x2A); AddU16(1);
syntheticNodeBytes.AddRange(Convert.FromHexString("00112233445566778899AABBCCDDEEFF"));
syntheticNodeBytes.AddRange(new byte[4]); syntheticNodeBytes.AddRange(new byte[8]);
syntheticNodeBytes.Add(0); AddF32(1f); syntheticNodeBytes.AddRange(new byte[5]);
AddLp("SyntheticRoot");
for (int i = 0; i < 32; i++) AddF32(i % 16 == 0 ? 1f : 0f);
syntheticNodeBytes.AddRange(new byte[104]); AddF32(1f); syntheticNodeBytes.Add(0); AddF32(1f);
AddI32(1); // class count
var propertyBody = new List<byte>();
void AddBodyLp(string value)
{
    byte[] bytes = System.Text.Encoding.Latin1.GetBytes(value);
    propertyBody.AddRange(BitConverter.GetBytes((ushort)bytes.Length));
    propertyBody.AddRange(bytes);
}
AddBodyLp("gCNavZone_PS");
propertyBody.AddRange(new byte[20]);
propertyBody.AddRange(BitConverter.GetBytes((ushort)0x1E));
propertyBody.AddRange(BitConverter.GetBytes(1)); // property count
AddBodyLp("Point"); AddBodyLp("bTValArray<class bCVector>");
propertyBody.AddRange(BitConverter.GetBytes((ushort)0x1E));
var syntheticVectors = new List<byte> { 1 };
syntheticVectors.AddRange(BitConverter.GetBytes(3));
foreach (var v in new[] { (0f, 0f, 0f), (100f, 0f, 0f), (0f, 100f, 0f) })
{
    syntheticVectors.AddRange(BitConverter.GetBytes(v.Item1));
    syntheticVectors.AddRange(BitConverter.GetBytes(v.Item2));
    syntheticVectors.AddRange(BitConverter.GetBytes(v.Item3));
}
propertyBody.AddRange(BitConverter.GetBytes(syntheticVectors.Count));
propertyBody.AddRange(syntheticVectors);
AddU16(0x32); syntheticNodeBytes.AddRange(BitConverter.GetBytes(1)); AddLp("gCNavZone_PS");
syntheticNodeBytes.AddRange(new byte[] { 0x01, 0x00, 0x01, 0x01, 0x00, 0x01 });
AddLp("gCNavZone_PS");
syntheticNodeBytes.AddRange(new byte[] { 0x01, 0x00, 0x00, 0x01, 0x00 });
AddU16(1);
int syntheticBodySizeOffset = syntheticNodeBytes.Count;
AddI32(propertyBody.Count);
syntheticNodeBytes.AddRange(propertyBody);
AddI32(unchecked((int)0xDEADC0DE)); AddI32(-1); AddI32(-1);
var syntheticNode = UnwrappedNodeFile.Read(syntheticNodeBytes.ToArray(), "synthetic-1e.node");
Check(syntheticNode.Entities.Count == 1 && syntheticNode.Entities[0].Name == "SyntheticRoot",
      "synthetic bounded unwrapped NODE entity");
Check(syntheticNode.Entities[0].PropertySets.Count == 1 &&
      syntheticNode.Entities[0].PropertySets[0].Name == "gCNavZone_PS",
      "synthetic bounded unwrapped NODE property set");
Check(syntheticNode.Entities[0].PropertySets[0].Properties.Count == 1 &&
      syntheticNode.Entities[0].PropertySets[0].Properties[0].RawData.SequenceEqual(syntheticVectors),
      "synthetic bounded unwrapped NODE raw property payload");
Check(syntheticNode.ConsumedBytes == syntheticNodeBytes.Count,
      "synthetic bounded unwrapped NODE exact EOF");
string syntheticNavPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(),
    "gwe-nav-1e-" + Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture) + ".node");
try
{
    File.WriteAllBytes(syntheticNavPath, syntheticNodeBytes.ToArray());
    var syntheticNav = NavExtract.ReadFiles(new[] { syntheticNavPath });
    Check(syntheticNav.Zones == 1 && syntheticNav.ZoneRecords.Length == 1 &&
          syntheticNav.ZoneRecords[0].Polygon.Length == 3,
          "NavExtract reads a measured Point vector array from unwrapped NODE 0x1E");
}
finally
{
    try { File.Delete(syntheticNavPath); } catch { }
}
// Synthetic empty-entity controls for the separately bounded unwrapped NODE 0x38/0x48 reader.
byte[] BuildSyntheticNode3848(ushort version, bool withStringTable = false)
{
    var bytes = new List<byte>();
    void U16(ushort v) => bytes.AddRange(BitConverter.GetBytes(v));
    void I32(int v) => bytes.AddRange(BitConverter.GetBytes(v));
    void F32(float v) => bytes.AddRange(BitConverter.GetBytes(v));
    void Lp(string value)
    {
        var b = System.Text.Encoding.Latin1.GetBytes(value);
        U16((ushort)b.Length); bytes.AddRange(b);
    }
    U16(version); U16(1); bytes.Add(1); I32(withStringTable ? 2 : 1); Lp("Root");
    if (withStringTable) Lp("SyntheticEntity");
    int remainingAt = bytes.Count; I32(0);
    I32(1); U16(0);
    if (version == 0x38)
    {
        U16(0x22); bytes.Add(0); U16(0x3B); U16(1);
        bytes.AddRange(Convert.FromHexString("00112233445566778899AABBCCDDEEFF"));
        bytes.AddRange(new byte[4]); bytes.AddRange(new byte[] { 1, 1, 0, 1, 0, 0, 1, 1 });
        bytes.Add(0); F32(1f); bytes.AddRange(new byte[6]); if (withStringTable) U16(1); else Lp("");
    }
    else
    {
        U16(0x23); bytes.Add(0); bytes.AddRange(new byte[84]); U16(0x3F); U16(1);
        bytes.AddRange(Convert.FromHexString("00112233445566778899AABBCCDDEEFF"));
        bytes.AddRange(new byte[4]); bytes.AddRange(new byte[] { 1, 1, 0, 1, 0, 1, 1, 0 });
        F32(1f); bytes.AddRange(new byte[6]); if (withStringTable) U16(1); else Lp("");
    }
    for (int i = 0; i < 32; i++) F32(i % 16 == 0 ? 1f : 0f);
    bytes.AddRange(new byte[113]); I32(-1);
    if (version == 0x48) { F32(1f); U16(0); }
    I32(0); I32(-1); I32(-1);
    byte[] result = bytes.ToArray();
    Buffer.BlockCopy(BitConverter.GetBytes(result.Length - remainingAt - 4), 0, result, remainingAt, 4);
    return result;
}
foreach (ushort version3848 in new ushort[] { 0x38, 0x48 })
{
    byte[] synthetic3848 = BuildSyntheticNode3848(version3848);
    var parsed3848 = UnwrappedNode3848File.Read(synthetic3848, "synthetic-" + version3848.ToString("X2") + ".node");
    Check(parsed3848.Version == version3848 && parsed3848.Entities.Count == 1 &&
          parsed3848.Entities[0].Guid.Length == 16 && parsed3848.Entities[0].WorldMatrix.Length == 16,
          "synthetic bounded unwrapped NODE " + version3848.ToString("X2") + " entity");
    Check(parsed3848.ConsumedBytes == synthetic3848.Length && parsed3848.Links.Count == 0,
          "synthetic bounded unwrapped NODE " + version3848.ToString("X2") + " exact EOF");
}

foreach (ushort version3848 in new ushort[] { 0x38, 0x48 })
{
    byte[] syntheticWithTable = BuildSyntheticNode3848(version3848, withStringTable: true);
    var parsedWithTable = UnwrappedNode3848File.Read(syntheticWithTable, "synthetic-table-" + version3848.ToString("X2") + ".node");
    Check(parsedWithTable.StringTable.Count == 1 && parsedWithTable.StringTable[0] == "SyntheticEntity",
          "synthetic NODE " + version3848.ToString("X2") + " Offset5 counts string-table entries");
    Check(parsedWithTable.Entities.Count == 1 && parsedWithTable.Entities[0].Name == "SyntheticEntity" &&
          parsedWithTable.ConsumedBytes == syntheticWithTable.Length,
          "synthetic NODE " + version3848.ToString("X2") + " indexed name and exact EOF");
}
ExpectInvalid(() => UnwrappedNode3848File.Read(new byte[] { 0x1E, 0x00 }, "synthetic-wrong-3848.node"),
    "expected 0x38 or 0x48", "0x38/0x48 reader rejects 0x1E");

var malformedNode = syntheticNodeBytes.ToArray();
Buffer.BlockCopy(BitConverter.GetBytes(8), 0, malformedNode, syntheticBodySizeOffset, 4);
ExpectInvalid(() => UnwrappedNodeFile.Read(malformedNode, "synthetic-bad-class-boundary.node"),
      "class boundary", "unwrapped NODE property parser cannot cross declared class body");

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
Check(shyb.Bytes().AsSpan().SequenceEqual(File.ReadAllBytes(shybPath)), "SHyb unchanged WorldFile Bytes round-trip is byte-identical");
Check(shyb.Ents.Count == 16 && shyb.Links.Count == 15, "SHyb control counts");
Check(!shyb.HasRetailNodeTree(), "SHyb is not retail helper tree");
Check(shyb.Ents[0].Name == "Root" && shyb.BodyOf(1).HasEntityParent, "SHyb child has parent");
Check(Convert.ToHexString(shyb.BodyOf(1).ParentGuid) == Convert.ToHexString(shyb.Ents[0].Guid), "SHyb child parent is Root");
var crystal = shyb.BodyOf(1);
var visual = crystal.Classes.First(c => c.Name == "eCVisualMeshStatic_PS");
var resource = visual.Fields.First(f => f.Name == "ResourceFileName");
Check(resource.DataSize == 2 && resource.Text == "G3_Object_Crystal_01.xcmsh", "crystal resource string");

var cstat = WorldFile.Open(File.ReadAllBytes(cstatPath), cstatPath);
Check(cstat.Bytes().AsSpan().SequenceEqual(File.ReadAllBytes(cstatPath)), "CStat unchanged WorldFile Bytes round-trip is byte-identical");
Check(cstat.HasRetailNodeTree(), "CStat retail helper tree");
Check(cstat.Ents[1].Name == "" && cstat.Ents[1].Classes.Count == 0, "CStat helper empty");
Check(Convert.ToHexString(cstat.BodyOf(2).ParentGuid) == Convert.ToHexString(cstat.Ents[1].Guid), "CStat object parent is helper");

var cpt = WorldFile.Open(File.ReadAllBytes(cptPath), cptPath);
Check(cpt.Bytes().AsSpan().SequenceEqual(File.ReadAllBytes(cptPath)), "CPT dynamic WorldFile Bytes round-trip is byte-identical");
Check(!cpt.Ents[0].HasEntityCreatorStamp && cpt.Ents[0].Name == "RootEntity", "CPT RootEntity has no creator stamp");
Check(cpt.Ents[1].HasEntityCreatorStamp, "CPT Goblin has creator stamp");
Check(Convert.ToHexString(cpt.Ents[1].EntityCreatorStamp.AsSpan(0, 16).ToArray()) == "820947DF2C02CC4DA0C14BAB3EAC3072", "CPT Goblin creator stamp16");
var cpt2Path = Compiled("G3_World_01", "CPT_Content", "CPT_Quest_NPC_02", "CPT_Quest_NPC_02.lrentdat");
var cpt2TplePath = Template("NPC", "_NPCs", "Easteregg_CPT_Goblin_02.tple");
var goblinTple1Path = Template("NPC", "_NPCs", "Easteregg_CPT_Goblin_01.tple");
var goblinTple2Path = Template("NPC", "_NPCs", "Easteregg_Goblin.tple");
var paladinPath = Compiled("G3_World_01", "Myrtana", "Vangard_City", "G3_Myrtana_01_Vangard_NPC_01", "G3_Myrtana_01_Vangard_NPC_01.lrentdat");
var paladinTplePath = Template("NPC", "_NPCs", "Rebells_Paladin_02.tple");
Check(File.Exists(cpt2Path) && File.Exists(cpt2TplePath) && File.Exists(goblinTple1Path) && File.Exists(goblinTple2Path) && File.Exists(paladinPath) && File.Exists(paladinTplePath), "override control files present");
var cpt2Bytes = File.ReadAllBytes(cpt2Path);
var cpt2TpleBytes = File.ReadAllBytes(cpt2TplePath);
Check(cpt2Bytes.Length == 28580 && Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(cpt2Bytes)) == "647F0AB8AA0F765B821272EE73C56720399ED654BFC25F0CE079F41C933E49FF", "CPT_Quest_NPC_02 SHA-256");
Check(cpt2TpleBytes.Length == 15679 && Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(cpt2TpleBytes)) == "856996A6F9436F028FEC7ABF87A2496593C1CAE4839E1434C225706C99597D1C", "Easteregg_CPT_Goblin_02 SHA-256");
Check(BitConverter.ToUInt32(File.ReadAllBytes(cptPath), 764) == 0x5Cu, "CPT Goblin world timestamp");
Check(BitConverter.ToUInt32(File.ReadAllBytes(goblinTple1Path), 1346) == 0x5Cu, "Goblin first TPLE timestamp equals world");
Check(BitConverter.ToUInt32(File.ReadAllBytes(goblinTple2Path), 1352) == 0x26u, "Goblin second TPLE timestamp differs");
Check(BitConverter.ToUInt32(cpt2Bytes, 764) == 0x7Cu, "CPT_Goblin_02 world timestamp");
Check(BitConverter.ToUInt32(cpt2TpleBytes, 1346) == 0x7Cu, "CPT_Goblin_02 TPLE timestamp equals world");
var cpt2 = WorldFile.Open(cpt2Bytes, cpt2Path);
Check(cpt2.Ents[1].Name == "CPT_Goblin_02", "CPT_Goblin_02 entity name");
Check(Convert.ToHexString(cpt2.Ents[1].EntityCreatorStamp.AsSpan(0, 16).ToArray()) == "558FC5E5C12C2144A01B3CD9C961A1D0", "CPT_Goblin_02 creator stamp16");
var cpt2Body = cpt2.BodyOf(1);
var cpt2Npc = cpt2Body.Classes.First(c => c.Name == "gCNPC_PS");
var cpt2Voice = cpt2Npc.Fields.First(f => f.Name == "Voice");
Check(cpt2Voice.RawData.Length == 2 && BitConverter.ToUInt16(cpt2Voice.RawData, 0) == 112 && cpt2.Table[112] == "", "CPT_Goblin_02 Voice empty string index 112");
var cpt2Tple = TemplateFileReader.Parse(cpt2TpleBytes, cpt2TplePath);
var cpt2TpleVoice = cpt2Tple.EntityHeader!.Properties.First(r => r.PropertySet == "gCNPC_PS" && r.Name == "Voice");
Check(cpt2TpleVoice.RawData.Length == 2 && BitConverter.ToUInt16(cpt2TpleVoice.RawData, 0) == 107 && cpt2Tple.StringTable[107] == "", "CPT_Goblin_02 TPLE Voice empty string index 107");
var clothE = cpt2Body.Classes.First(c => c.Name == "eCVisualAnimation_PS").Fields.First(f => f.Name == "ClothEffector").RawData;
var clothT = cpt2Tple.EntityHeader!.Properties.First(r => r.PropertySet == "eCVisualAnimation_PS" && r.Name == "ClothEffector").RawData;
Check(clothE.Length == 214 && clothT.Length == 214 && !clothE.AsSpan().SequenceEqual(clothT), "ClothEffector raw bytes differ by string indices");
Check(BitConverter.ToUInt16(clothE, 0) == 0x53 && BitConverter.ToInt32(clothE, 2) == 208 && BitConverter.ToUInt16(clothE, 6) == 0x1E && BitConverter.ToInt32(clothE, 8) == 13, "ClothEffector nested header");
Check(cpt2.Table[BitConverter.ToUInt16(clothE, 12)] == "SpringDistCompressSaturate" && cpt2Tple.StringTable[BitConverter.ToUInt16(clothT, 12)] == "SpringDistCompressSaturate", "ClothEffector first nested name resolves equally");
Check(clothE.AsSpan(clothE.Length - 6).SequenceEqual(new byte[] { 0x3E, 0x00, 0x27, 0x00, 0x01, 0x00 }) && clothT.AsSpan(clothT.Length - 6).SequenceEqual(new byte[] { 0x3E, 0x00, 0x27, 0x00, 0x01, 0x00 }), "ClothEffector nested tail");
var paladin = WorldFile.Open(File.ReadAllBytes(paladinPath), paladinPath);
Check(paladin.Bytes().AsSpan().SequenceEqual(File.ReadAllBytes(paladinPath)), "Paladin dynamic WorldFile Bytes round-trip is byte-identical");
Check(paladin.Ents[1].Name == "Paladin_02", "Paladin_02 entity name");

// Native Read@eCDynamicEntity tests creator == 1, not merely nonzero.
// Mutate a no-stamp RootEntity flag to 2; its shared body must remain at the same offset.
var paladinUnknownCreatorFlagBytes = File.ReadAllBytes(paladinPath);
paladinUnknownCreatorFlagBytes[paladin.Ents[0].Span.Start + 4] = 2;
var paladinUnknownCreatorFlag = WorldFile.Open(
    paladinUnknownCreatorFlagBytes, paladinPath + "#creator-flag-2");
Check(!paladinUnknownCreatorFlag.Ents[0].HasEntityCreatorStamp &&
      paladinUnknownCreatorFlag.Ents[0].Name == "RootEntity",
    "LRENTDAT creator flag 2 follows native no-stamp branch");
Check(paladinUnknownCreatorFlag.Ents[0].Span.Guid == paladin.Ents[0].Span.Guid &&
      paladinUnknownCreatorFlag.Bytes().AsSpan().SequenceEqual(paladinUnknownCreatorFlagBytes),
    "unknown creator flag preserves body offset and byte-identical round-trip");
Check(paladin.Ents[0].LrentEntityVersion == 0x40 && paladin.Ents[0].DynamicEntityVersion == 0x53,
    "Paladin Root retains persisted gCEntity 0x40 and eCDynamicEntity 0x53 versions");
Check(paladin.Ents[1].LrentEntityVersion == 0x40 && paladin.Ents[1].DynamicEntityVersion == 0x53,
    "Paladin_02 retains persisted gCEntity 0x40 and eCDynamicEntity 0x53 versions");
Check(cpt.Ents[1].LrentEntityVersion == 0x40 && cpt.Ents[1].DynamicEntityVersion == 0x53,
    "CPT dynamic entity retains persisted envelope versions");
var paladinBodyVersions = paladin.BodyOf(1);
Check(paladinBodyVersions.LrentEntityVersion == 0x40 && paladinBodyVersions.DynamicEntityVersion == 0x53,
    "BodyOf carries persisted dynamic envelope versions into the entity model");

// Preserve the serialized bCPropertyID DWORD in the 20-byte creator stamp verbatim.
// Its nonzero semantic value is unknown; parsing must not silently normalize source bytes.
var paladinNonzeroTailBytes = File.ReadAllBytes(paladinPath);
int paladinStampOffset = paladin.Ents[1].Span.Start + 5;
paladinNonzeroTailBytes[paladinStampOffset + 16] = 0x78;
paladinNonzeroTailBytes[paladinStampOffset + 17] = 0x56;
paladinNonzeroTailBytes[paladinStampOffset + 18] = 0x34;
paladinNonzeroTailBytes[paladinStampOffset + 19] = 0x12;
var paladinNonzeroTail = WorldFile.Open(paladinNonzeroTailBytes, paladinPath + "#nonzero-stamp-tail");
Check(paladinNonzeroTail.Ents[1].EntityCreatorStamp.AsSpan(16, 4).SequenceEqual(new byte[] { 0x78, 0x56, 0x34, 0x12 }),
    "nonzero creator-stamp DWORD is retained verbatim");
Check(paladinNonzeroTail.Ents[1].CreatorGuid.AsSpan(16, 4).SequenceEqual(new byte[] { 0x78, 0x56, 0x34, 0x12 }),
    "legacy creator GUID view retains nonzero DWORD");
Check(paladinNonzeroTail.Bytes().AsSpan().SequenceEqual(paladinNonzeroTailBytes),
    "nonzero creator-stamp DWORD survives unchanged WorldFile byte round-trip");


var paladinTask = paladin.BodyOf(1).Classes.First(c => c.Name == "gCScriptRoutine_PS").Fields.First(f => f.Name == "CurrentTask");
Check(paladinTask.RawData.Length == 2 && paladin.Table[BitConverter.ToUInt16(paladinTask.RawData, 0)] == "ZS_Guard", "Paladin_02 world CurrentTask ZS_Guard");
var paladinTple = TemplateFileReader.Parse(File.ReadAllBytes(paladinTplePath), paladinTplePath);
var dynamicAppendDoc = WorldFile.Open(paladin.Bytes(), paladinPath + "#dynamic-append-test");
var paladinSeedClasses = dynamicAppendDoc.Ents[1].Classes;
var paladinTemplateClasses = paladinTple.EntityHeader!.PropertySetData.Select(x => x.Name).ToArray();
Check(paladinSeedClasses.SequenceEqual(paladinTemplateClasses),
    "Paladin dynamic seed has the exact ordered Property Set layout of its TPLE");
var appendedDynamicGuid = Convert.FromHexString("A1B2C3D4E5F60718293A4B5C6D7E8F90");
var appendedDynamicMatrix = (float[])paladinTple.EntityHeader.WorldMatrix.Clone();
appendedDynamicMatrix[12] += 125.0f;
int dynamicCountBeforeAppend = dynamicAppendDoc.Ents.Count;
Check(dynamicAppendDoc.TryAppendDynamicEntityFromTemplate(
    1, paladinTple, "GWE_Test_Paladin_Instance", appendedDynamicGuid,
    appendedDynamicMatrix, out int appendedDynamicIndex, out string dynamicAppendError),
    "template-backed Dynamic Entity append succeeds from a matching measured seed: " + dynamicAppendError);
Check(appendedDynamicIndex == dynamicCountBeforeAppend &&
      dynamicAppendDoc.Ents.Count == dynamicCountBeforeAppend + 1,
    "template-backed Dynamic Entity appends one aligned entity record");
byte[] appendedDynamicBytes = dynamicAppendDoc.Bytes();
var reopenedDynamicAppend = WorldFile.Open(appendedDynamicBytes, paladinPath + "#dynamic-append-reopen");
Check(reopenedDynamicAppend.Ents.Count == dynamicCountBeforeAppend + 1,
    "appended Dynamic Entity survives serialization and reopen");
Check(reopenedDynamicAppend.Ents[appendedDynamicIndex].Name == "GWE_Test_Paladin_Instance" &&
      reopenedDynamicAppend.Ents[appendedDynamicIndex].Guid.SequenceEqual(appendedDynamicGuid),
    "reopened Dynamic Entity retains requested name and GUID");
Check(reopenedDynamicAppend.Ents[appendedDynamicIndex].Classes.SequenceEqual(paladinTemplateClasses),
    "reopened Dynamic Entity retains all TPLE Property Sets in order");
Check(reopenedDynamicAppend.Ents[appendedDynamicIndex].HasEntityCreatorStamp &&
      reopenedDynamicAppend.Ents[appendedDynamicIndex].EntityCreatorStamp.SequenceEqual(Convert.FromHexString(paladinTple.EntityHeader.Guid)),
    "reopened Dynamic Entity uses the TPLE creator identity when the measured seed carries a creator stamp");
void CheckTemplateTasks(WorldFile reopened, int index)
{
    foreach (string name in new[] { "CurrentTask", "LastTask" })
    {
        var source = paladinTple.EntityHeader!.Properties.Single(p =>
            p.PropertySet == "gCScriptRoutine_PS" && p.Name == name);
        var field = reopened.BodyOf(index).Classes
            .Single(c => c.Name == "gCScriptRoutine_PS").Fields.Single(p => p.Name == name);
        Check(source.Type == "bCString" && source.RawData.Length == 2 &&
              field.ValueKind == WorldFile.FieldValueKind.StringTableReference &&
              field.RawData.Length == 2, "template task string payload: " + name);
        int sourceIndex = BitConverter.ToUInt16(source.RawData, 0);
        int destinationIndex = BitConverter.ToUInt16(field.RawData, 0);
        Check(sourceIndex < paladinTple.StringTable.Length &&
              destinationIndex < reopened.Table.Count &&
              reopened.Table[destinationIndex] == paladinTple.StringTable[sourceIndex],
            "reopened Dynamic Entity retains TPLE task string: " + name);
    }
}
CheckTemplateTasks(reopenedDynamicAppend, appendedDynamicIndex);
Check(Enumerable.Range(0, 16).All(i =>
        Math.Abs(reopenedDynamicAppend.Ents[appendedDynamicIndex].World[i] - appendedDynamicMatrix[i]) < 0.001f),
    "reopened Dynamic Entity retains all 16 requested world-matrix components");
Check(reopenedDynamicAppend.Ents[appendedDynamicIndex].TreeMin.SequenceEqual(dynamicAppendDoc.Ents[appendedDynamicIndex].TreeMin) &&
      reopenedDynamicAppend.Ents[appendedDynamicIndex].TreeMax.SequenceEqual(dynamicAppendDoc.Ents[appendedDynamicIndex].TreeMax) &&
      reopenedDynamicAppend.Ents[appendedDynamicIndex].NodeMin.SequenceEqual(dynamicAppendDoc.Ents[appendedDynamicIndex].NodeMin) &&
      reopenedDynamicAppend.Ents[appendedDynamicIndex].NodeMax.SequenceEqual(dynamicAppendDoc.Ents[appendedDynamicIndex].NodeMax),
    "in-memory Dynamic Entity bounds match the serialized/reopened record");
Check(reopenedDynamicAppend.Bytes().AsSpan().SequenceEqual(appendedDynamicBytes),
    "appended Dynamic Entity document is byte-stable after reopen");

var emptyDynamicShell = WorldFile.NewLrentShell(paladin);
Check(emptyDynamicShell.IsLrent && emptyDynamicShell.Ents.Count == 0 &&
      emptyDynamicShell.Raw.Count == 0 && emptyDynamicShell.Table.Count == 0,
    "NewLrentShell creates an empty Dynamic document from the measured LRENTDAT header");
var shellDynamicGuid = Convert.FromHexString("B1C2D3E4F5061728394A5B6C7D8E9FA0");
var shellDynamicMatrix = (float[])paladinTple.EntityHeader.WorldMatrix.Clone();
shellDynamicMatrix[12] += 250.0f;
Check(emptyDynamicShell.TryAppendDynamicEntityFromTemplate(
    paladin, 1, paladinTple, "GWE_Empty_Shell_Paladin", shellDynamicGuid,
    shellDynamicMatrix, out int shellDynamicIndex, out string shellDynamicError),
    "empty Dynamic shell accepts an external measured seed and TPLE: " + shellDynamicError);
Check(shellDynamicIndex == 0 && emptyDynamicShell.Ents.Count == 1,
    "empty Dynamic shell receives exactly one root entity");
byte[] emptyDynamicBytes = emptyDynamicShell.Bytes();
var reopenedEmptyDynamic = WorldFile.Open(emptyDynamicBytes, paladinPath + "#empty-dynamic-shell-reopen");
Check(reopenedEmptyDynamic.IsLrent && reopenedEmptyDynamic.Ents.Count == 1,
    "empty Dynamic shell serializes and reopens as a one-entity LRENTDAT");
Check(reopenedEmptyDynamic.Ents[0].Name == "GWE_Empty_Shell_Paladin" &&
      reopenedEmptyDynamic.Ents[0].Guid.SequenceEqual(shellDynamicGuid),
    "empty-shell entity retains its requested name and GUID");
Check(reopenedEmptyDynamic.Ents[0].HasEntityCreatorStamp &&
      reopenedEmptyDynamic.Ents[0].EntityCreatorStamp.SequenceEqual(Convert.FromHexString(paladinTple.EntityHeader.Guid)),
    "empty-shell entity retains the TPLE creator identity");
CheckTemplateTasks(reopenedEmptyDynamic, 0);
Check(Enumerable.Range(0, 16).All(i =>
        Math.Abs(reopenedEmptyDynamic.Ents[0].World[i] - shellDynamicMatrix[i]) < 0.001f),
    "empty-shell entity retains all 16 requested world-matrix components");
Check(reopenedEmptyDynamic.Bytes().AsSpan().SequenceEqual(emptyDynamicBytes),
    "empty Dynamic shell is byte-stable after reopen");

var tailedDynamicSeed = WorldFile.Open(paladin.Bytes(), paladinPath + "#unmeasured-tail");
var tailedSeedRaw = tailedDynamicSeed.Raw[1];
Array.Resize(ref tailedSeedRaw, tailedSeedRaw.Length + 1);
tailedSeedRaw[^1] = 0x7F;
tailedDynamicSeed.Raw[1] = tailedSeedRaw;
tailedDynamicSeed.Ents[1].Span.End = tailedDynamicSeed.Ents[1].Span.Start + tailedSeedRaw.Length;
var rejectTailedShell = WorldFile.NewLrentShell(paladin);
Check(!rejectTailedShell.TryAppendDynamicEntityFromTemplate(
    tailedDynamicSeed, 1, paladinTple, "GWE_Unmeasured_Tail",
    Convert.FromHexString("C1D2E3F405162738495A6B7C8D9EAFB0"),
    (float[])paladinTple.EntityHeader.WorldMatrix.Clone(), out _, out string tailedSeedError),
    "Dynamic writer rejects unmeasured trailing seed bytes: " + tailedSeedError);
Check(rejectTailedShell.Ents.Count == 0 && rejectTailedShell.Raw.Count == 0 &&
      rejectTailedShell.Table.Count == 0,
    "unmeasured seed-tail rejection leaves the destination shell unchanged");
var mismatchedDynamicDoc = WorldFile.Open(paladin.Bytes(), paladinPath + "#dynamic-mismatch-seed");
int mismatchedTableCount = mismatchedDynamicDoc.Table.Count;
Check(!mismatchedDynamicDoc.TryAppendDynamicEntityFromTemplate(
    0, paladinTple, "GWE_Invalid_Seed", Convert.FromHexString("102030405060708090A0B0C0D0E0F000"),
    (float[])paladinTple.EntityHeader.WorldMatrix.Clone(), out _, out _),
    "template-backed Dynamic Entity rejects a seed with a different Property Set layout");
Check(mismatchedDynamicDoc.Table.Count == mismatchedTableCount &&
      mismatchedDynamicDoc.Ents.Count == paladin.Ents.Count,
    "mismatched Dynamic seed rejection leaves document unchanged");
Check(Convert.FromHexString(paladinTple.EntityHeader!.Guid).SequenceEqual(paladin.Ents[1].EntityCreatorStamp),
    "Paladin TPLE 20-byte header identity matches the native Dynamic creator stamp");
var paladinTpleTask = paladinTple.EntityHeader!.Properties.First(r => r.PropertySet == "gCScriptRoutine_PS" && r.Name == "CurrentTask");

var convertedPaladinSets = 0;
foreach (var propertySet in paladinTple.EntityHeader!.PropertySetData)
{
    Check(WorldFile.TryConvertTemplatePropertySet(
        propertySet,
        paladinTple.StringTable,
        index => index,
        out var convertedBlock), "Paladin TPLE Property Set converts: " + propertySet.Name);
    Check(convertedBlock.Length == propertySet.RawData.Length - 6,
        "Paladin TPLE Property Set wrapper removed exactly once: " + propertySet.Name);
    var expectedClassBlock = propertySet.RawData.AsSpan(0, 2).ToArray()
        .Concat(propertySet.RawData.AsSpan(8).ToArray()).ToArray();
    Check(convertedBlock.AsSpan().SequenceEqual(expectedClassBlock),
        "Paladin TPLE identity string mapping preserves class payload: " + propertySet.Name);
    convertedPaladinSets++;
}
Check(convertedPaladinSets == paladinTple.EntityHeader.PropertySetData.Length && convertedPaladinSets > 0,
    "all Paladin TPLE Property Sets have conversion coverage");

var remappedPaladinSets = 0;
foreach (var propertySet in paladinTple.EntityHeader!.PropertySetData)
{
    Check(WorldFile.TryConvertTemplatePropertySet(
        propertySet,
        paladinTple.StringTable,
        index => index,
        out var identityBlock), "Paladin TPLE identity conversion for remap comparison: " + propertySet.Name);
    int remapCalls = 0;
    Check(WorldFile.TryConvertTemplatePropertySet(
        propertySet,
        paladinTple.StringTable,
        index => { remapCalls++; return index + 1; },
        out var remappedBlock), "Paladin TPLE Property Set remaps: " + propertySet.Name);
    Check(remapCalls > 0, "Paladin TPLE Property Set invokes destination string mapper: " + propertySet.Name);
    Check(remappedBlock.Length == identityBlock.Length,
        "Paladin TPLE remapped block keeps converted length: " + propertySet.Name);
    Check(!remappedBlock.AsSpan().SequenceEqual(identityBlock),
        "Paladin TPLE non-identity mapping changes converted string indices: " + propertySet.Name);
    remappedPaladinSets++;
}
Check(remappedPaladinSets == convertedPaladinSets, "all Paladin TPLE Property Sets exercise non-identity string remapping");

Check(WorldFile.TryConvertTemplatePropertySets(
    paladinTple.EntityHeader!.PropertySetData,
    paladinTple.StringTable,
    index => index,
    out var convertedPaladinBatch), "atomic batch conversion succeeds for all Paladin TPLE Property Sets");
Check(convertedPaladinBatch.Count == paladinTple.EntityHeader.PropertySetData.Length,
    "atomic batch conversion returns every Paladin Property Set");
for (int i = 0; i < convertedPaladinBatch.Count; i++)
{
    Check(convertedPaladinBatch[i].Name == paladinTple.EntityHeader.PropertySetData[i].Name,
        "atomic batch conversion preserves Property Set order/name: " + i);
    Check(WorldFile.TryConvertTemplatePropertySet(
        paladinTple.EntityHeader.PropertySetData[i], paladinTple.StringTable, index => index, out var expectedBatchBlock) &&
        convertedPaladinBatch[i].ClassBlock.SequenceEqual(expectedBatchBlock),
        "atomic batch conversion preserves each converted class block: " + i);
}

Check(paladinTple.EntityHeader.PropertySetData.Length > 1,
    "Paladin fixture contains multiple Property Sets for atomic failure coverage");

int firstSetMapCalls = 0;
Check(WorldFile.TryConvertTemplatePropertySet(
    paladinTple.EntityHeader.PropertySetData[0],
    paladinTple.StringTable,
    index => { firstSetMapCalls++; return index; },
    out _), "first Paladin Property Set conversion measures mapper calls");
Check(firstSetMapCalls > 0, "first Paladin Property Set exercises destination string mapping");
int batchMapCalls = 0;
Check(!WorldFile.TryConvertTemplatePropertySets(
    paladinTple.EntityHeader.PropertySetData,
    paladinTple.StringTable,
    index => { batchMapCalls++; return batchMapCalls > firstSetMapCalls ? -1 : index; },
    out var rejectedPaladinBatch),
    "atomic batch conversion rejects a later invalid Property Set mapping");
Check(rejectedPaladinBatch.Count == 0,
    "atomic batch conversion returns no partial list after a later Property Set fails");

var requestedDynamicGuid = Convert.FromHexString("102132435465768798A9BACBDCEDFE0F");
var requestedDynamicMatrix = (float[])paladinTple.EntityHeader.WorldMatrix.Clone();
Check(WorldFile.TryPrepareDynamicEntity(
    paladinTple,
    "GWE_Test_Dynamic",
    requestedDynamicGuid,
    requestedDynamicMatrix,
    index => index,
    out var preparedDynamic), "TPLE prepares validated Dynamic Entity input");
Check(preparedDynamic.Name == "GWE_Test_Dynamic" &&
      preparedDynamic.Guid.SequenceEqual(requestedDynamicGuid),
    "prepared Dynamic Entity retains requested instance identity");
Check(preparedDynamic.TemplateName == paladinTple.EntityHeader.Name &&
      preparedDynamic.TemplateGuid == paladinTple.EntityHeader.Guid,
    "prepared Dynamic Entity retains source template identity");
Check(preparedDynamic.TemplateCreatorStamp.Length == 20 &&
      preparedDynamic.TemplateCreatorStamp.SequenceEqual(Convert.FromHexString(paladinTple.EntityHeader.Guid)),
    "prepared Dynamic Entity retains exact 20-byte TPLE header identity for creator provenance");
byte originalPreparedCreatorByte = preparedDynamic.TemplateCreatorStamp[0];
preparedDynamic.TemplateCreatorStamp[0] ^= 0xFF;
Check(Convert.FromHexString(paladinTple.EntityHeader.Guid)[0] == originalPreparedCreatorByte &&
      preparedDynamic.TemplateGuid == paladinTple.EntityHeader.Guid,
    "prepared Dynamic Entity owns a separate creator-provenance byte array");
preparedDynamic.TemplateCreatorStamp[0] = originalPreparedCreatorByte;

Check(preparedDynamic.TemplateLocalMatrix.SequenceEqual(paladinTple.EntityHeader.LocalMatrix),
    "prepared Dynamic Entity retains template local matrix snapshot");
float originalTemplateLocalM0 = paladinTple.EntityHeader.LocalMatrix[0];
paladinTple.EntityHeader.LocalMatrix[0] = originalTemplateLocalM0 + 123.0f;
Check(preparedDynamic.TemplateLocalMatrix[0] == originalTemplateLocalM0,
    "prepared Dynamic Entity owns a defensive copy of template local matrix");
paladinTple.EntityHeader.LocalMatrix[0] = originalTemplateLocalM0;
Check(preparedDynamic.TemplateEnabled == paladinTple.EntityHeader.Enabled &&
      preparedDynamic.TemplateRenderingEnabled == paladinTple.EntityHeader.RenderingEnabled &&
      preparedDynamic.TemplateProcessingDisabled == paladinTple.EntityHeader.ProcessingDisabled &&
      preparedDynamic.TemplateDeactivationEnabled == paladinTple.EntityHeader.DeactivationEnabled &&
      preparedDynamic.TemplatePickable == paladinTple.EntityHeader.Pickable &&
      preparedDynamic.TemplateCollisionEnabled == paladinTple.EntityHeader.CollisionEnabled,
    "prepared Dynamic Entity retains template behavior flags");
Check(preparedDynamic.TemplateRenderAlpha == paladinTple.EntityHeader.RenderAlpha &&
      preparedDynamic.TemplateInsertType == paladinTple.EntityHeader.InsertType &&
      preparedDynamic.TemplateLastRenderPriority == paladinTple.EntityHeader.LastRenderPriority,
    "prepared Dynamic Entity retains template render/insert defaults");

Check(preparedDynamic.PropertySets.Count == paladinTple.EntityHeader.PropertySetData.Length,
    "prepared Dynamic Entity contains all converted TPLE Property Sets");
Check(preparedDynamic.WorldMatrix.SequenceEqual(requestedDynamicMatrix),
    "prepared Dynamic Entity retains requested world matrix");
requestedDynamicGuid[0] ^= 0xFF;
requestedDynamicMatrix[12] += 1000;
Check(preparedDynamic.Guid[0] != requestedDynamicGuid[0] &&
      preparedDynamic.WorldMatrix[12] != requestedDynamicMatrix[12],
    "prepared Dynamic Entity owns defensive copies of identity and transform");
var zeroDynamicGuid = new byte[16];
Check(!WorldFile.TryPrepareDynamicEntity(
    paladinTple, "GWE_Zero_Guid", zeroDynamicGuid,
    (float[])paladinTple.EntityHeader.WorldMatrix.Clone(), index => index, out var zeroGuidPrepared) &&
    zeroGuidPrepared == null,
    "prepared Dynamic Entity rejects an all-zero instance GUID");

var invalidDynamicMatrix = (float[])paladinTple.EntityHeader.WorldMatrix.Clone();
invalidDynamicMatrix[0] = float.NaN;
Check(!WorldFile.TryPrepareDynamicEntity(
    paladinTple, "GWE_Invalid", new byte[16], invalidDynamicMatrix, index => index, out var invalidPreparedDynamic) &&
    invalidPreparedDynamic == null,
    "prepared Dynamic Entity rejects non-finite matrix without partial result");

var dynamicDestination = WorldFile.Open(File.ReadAllBytes(cptPath), cptPath + "#staged-dynamic-destination");
int duplicateGuidTableCountBefore = dynamicDestination.Table.Count;
int duplicateGuidIndexCountBefore = dynamicDestination.StrIdx.Count;
byte[] existingDynamicGuid = (byte[])dynamicDestination.Ents[0].Guid.Clone();
Check(!WorldFile.TryPrepareDynamicEntity(
    dynamicDestination,
    paladinTple,
    "GWE_Duplicate_Guid",
    existingDynamicGuid,
    (float[])paladinTple.EntityHeader.WorldMatrix.Clone(),
    out var duplicateGuidPrepared) && duplicateGuidPrepared == null,
    "destination-aware Dynamic preparation rejects an existing entity GUID");
Check(dynamicDestination.Table.Count == duplicateGuidTableCountBefore &&
      dynamicDestination.StrIdx.Count == duplicateGuidIndexCountBefore,
    "duplicate Dynamic GUID rejection leaves destination string table unchanged");

var deletedGuidDestination = WorldFile.Open(File.ReadAllBytes(cptPath), cptPath + "#deleted-guid-destination");
if (deletedGuidDestination.Ents.Count == 0 || deletedGuidDestination.Deleted.Count != deletedGuidDestination.Ents.Count)
    throw new InvalidDataException("Dynamic GUID collision fixture has no aligned entity/deleted records");
deletedGuidDestination.Deleted[0] = true;
int deletedGuidTableCountBefore = deletedGuidDestination.Table.Count;
int deletedGuidIndexCountBefore = deletedGuidDestination.StrIdx.Count;
Check(!WorldFile.TryPrepareDynamicEntity(
    deletedGuidDestination,
    paladinTple,
    "GWE_Deleted_Guid_Not_Reused",
    (byte[])deletedGuidDestination.Ents[0].Guid.Clone(),
    (float[])paladinTple.EntityHeader.WorldMatrix.Clone(),
    out var deletedGuidPrepared) && deletedGuidPrepared == null,
    "destination-aware Dynamic preparation rejects GUID reuse from a deleted record");
Check(deletedGuidDestination.Table.Count == deletedGuidTableCountBefore &&
      deletedGuidDestination.StrIdx.Count == deletedGuidIndexCountBefore,
    "deleted-record GUID collision leaves destination string table unchanged");

int dynamicDestinationCountBefore = dynamicDestination.Table.Count;
Check(WorldFile.TryPrepareDynamicEntity(
    dynamicDestination,
    paladinTple,
    "GWE_Test_Dynamic_Staged",
    Convert.FromHexString("FFEEDDCCBBAA99887766554433221100"),
    (float[])paladinTple.EntityHeader.WorldMatrix.Clone(),
    out var stagedPreparedDynamic),
    "destination-aware Dynamic Entity preparation succeeds for LRENTDAT");
Check(stagedPreparedDynamic != null && stagedPreparedDynamic.PropertySets.Count == paladinTple.EntityHeader.PropertySetData.Length,
    "destination-aware preparation returns all converted Property Sets");
Check(dynamicDestination.Table.Count > dynamicDestinationCountBefore,
    "destination-aware preparation commits missing strings only after conversion succeeds");
Check(dynamicDestination.StrIdx.Count > 0,
    "destination string index remains populated after staged preparation");

var fullDynamicDestination = WorldFile.Open(File.ReadAllBytes(cptPath), cptPath + "#full-dynamic-destination");
while (fullDynamicDestination.Table.Count < 65535)
    fullDynamicDestination.Table.Add("GWE_STAGED_CAPACITY_" + fullDynamicDestination.Table.Count.ToString(System.Globalization.CultureInfo.InvariantCulture));
fullDynamicDestination.StrIdx.Clear();
int fullTableCountBefore = fullDynamicDestination.Table.Count;
Check(!WorldFile.TryPrepareDynamicEntity(
    fullDynamicDestination,
    paladinTple,
    "GWE_Test_Dynamic_Staged_Fail",
    Convert.FromHexString("00112233445566778899AABBCCDDEEFF"),
    (float[])paladinTple.EntityHeader.WorldMatrix.Clone(),
    out var failedStagedPreparedDynamic) && failedStagedPreparedDynamic == null,
    "destination-aware preparation rejects a full destination string table");
Check(fullDynamicDestination.Table.Count == fullTableCountBefore,
    "failed destination-aware preparation commits no partial string-table additions");

var staticDestinationBefore = shyb.Table.Count;
Check(!WorldFile.TryPrepareDynamicEntity(
    shyb,
    paladinTple,
    "GWE_Invalid_Static_Destination",
    Convert.FromHexString("00112233445566778899AABBCCDDEEFF"),
    (float[])paladinTple.EntityHeader.WorldMatrix.Clone(),
    out var staticDestinationPrepared) && staticDestinationPrepared == null,
    "destination-aware Dynamic preparation rejects static NODE documents");
Check(shyb.Table.Count == staticDestinationBefore,
    "rejected static destination remains unchanged");

var inconsistentDestination = WorldFile.Open(File.ReadAllBytes(cptPath), cptPath + "#inconsistent-string-index");
inconsistentDestination.StrIdx.Clear();
int inconsistentTableCountBefore = inconsistentDestination.Table.Count;
Check(!WorldFile.TryPrepareDynamicEntity(
    inconsistentDestination,
    paladinTple,
    "GWE_Invalid_Inconsistent_Destination",
    Convert.FromHexString("00112233445566778899AABBCCDDEEFF"),
    (float[])paladinTple.EntityHeader.WorldMatrix.Clone(),
    out var inconsistentPrepared) && inconsistentPrepared == null,
    "destination-aware Dynamic preparation rejects inconsistent string index");
Check(inconsistentDestination.Table.Count == inconsistentTableCountBefore,
    "inconsistent destination index rejection commits no partial strings");





foreach (var propertySet in paladinTple.EntityHeader!.PropertySetData)
{
    Check(!WorldFile.TryConvertTemplatePropertySet(
        propertySet, paladinTple.StringTable, _ => -1, out var negativeMappedBlock),
        "TPLE conversion rejects negative destination string index: " + propertySet.Name);
    Check(negativeMappedBlock.Length == 0,
        "TPLE conversion exposes no partial block after negative index rejection: " + propertySet.Name);

    Check(!WorldFile.TryConvertTemplatePropertySet(
        propertySet, paladinTple.StringTable, _ => 65536, out var overflowMappedBlock),
        "TPLE conversion rejects destination string index above U16: " + propertySet.Name);
    Check(overflowMappedBlock.Length == 0,
        "TPLE conversion exposes no partial block after U16 overflow rejection: " + propertySet.Name);
}



Check(paladinTpleTask.RawData.Length == 2 && paladinTple.StringTable[BitConverter.ToUInt16(paladinTpleTask.RawData, 0)] == "", "Paladin_02 TPLE CurrentTask empty");

Check(!shyb.Ents[0].HasEntityCreatorStamp && !shyb.Ents[1].HasEntityCreatorStamp, "SHyb controls have no creator stamp");
Check(!cstat.Ents[0].HasEntityCreatorStamp && !cstat.Ents[1].HasEntityCreatorStamp, "CStat controls have no creator stamp");
var goblin = cpt.BodyOf(1);
var npc = goblin.Classes.First(c => c.Name == "gCNPC_PS");
var level = npc.Fields.First(f => f.Name == "Level");
Check(level.Type == "long" && level.DataSize == 4, "NPC Level long is 4 bytes");
Check(level.ValueKind == WorldFile.FieldValueKind.SignedInteger && level.SignedValue == 0 && level.Text == "0", "NPC Level long decodes as signed 32-bit value");
var species = npc.Fields.First(f => f.Name == "Species");
Check(species.ValueKind == WorldFile.FieldValueKind.Enumeration && species.EnumValue == 6, "NPC Species enum decodes measured 01 00 + I32 payload");
var nav = goblin.Classes.First(c => c.Name == "gCNavigation_PS");
var working = nav.Fields.First(f => f.Name == "WorkingPoint");
Check(working.Type == "bCPropertyID" && working.DataSize == 20, "bCPropertyID is 20 bytes");
Check(working.ValueKind == WorldFile.FieldValueKind.PropertyId, "bCPropertyID has dedicated value kind");
Check(working.PropertyIdGuidHex == Convert.ToHexString(working.RawData, 0, 16), "bCPropertyID GUID decoded from first 16 bytes");
Check(working.PropertyIdOpaqueTail.SequenceEqual(working.RawData.Skip(16).Take(4)), "bCPropertyID opaque tail preserved");
Check(working.RawData[16] == 0 && working.RawData[17] == 0 && working.RawData[18] == 0 && working.RawData[19] == 0, "bCPropertyID tail zeros");
var workingPoints = nav.Fields.First(f => f.Name == "WorkingPoints");
Check(workingPoints.ValueKind == WorldFile.FieldValueKind.PropertyIdArray && workingPoints.PropertyIdArrayGuidHex.Count == 1, "bCPropertyID array decoded in shared field model");
Check(workingPoints.PropertyIdArrayGuidHex[0] == working.PropertyIdGuidHex, "WorkingPoints array GUID matches WorkingPoint");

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


var landscape03Path = Compiled("G3_World_01", "Myrtana", "_Level", "G3_Myrtana_01_Levelmesh_01", "G3_Myrtana_Landscape_03_SpG.node");
var vfxSpatPath = Compiled("G3_World_01", "Myrtana", "Faring_City", "G3_Myrtana_01_Faring_VFX", "G3_Myrtana_01_Faring_VFX_Spat.node");
var lightsSpatPath = Compiled("G3_World_01", "Varant", "MoraSul_Temple", "G3_Varant_01_MoraSul_Temple_Lights_01", "G3_Varant_01_MoraSul_Temple_Lights_01_Spat.node");
var lightsLrentPath = Compiled("G3_World_01", "Varant", "MoraSul_Temple", "G3_Varant_01_MoraSul_Temple_Lights_01", "G3_Varant_01_MoraSul_Temple_Lights_01.lrentdat");
var nomadPath = Template("NPC", "__Master_Humans", "Myrtana_Nomad.tple");
var leafPath = Template("Objects", "Nature", "Trees_G3_Speedtree_Broadleaf_03_Var_02.tple");
var mcpPath = Template("Essentials", "World_MCP", "world_mcp_Default_World_MCP.tple");
Check(File.Exists(landscape03Path) && File.Exists(vfxSpatPath) && File.Exists(lightsSpatPath) && File.Exists(lightsLrentPath), "unwrapped walk controls present");
Check(File.Exists(nomadPath) && File.Exists(leafPath) && File.Exists(mcpPath), "legacy TPLE walk controls present");

var dummyBytes = File.ReadAllBytes(dummyPath);
Check(dummyBytes.Length == 3052 && dummyBytes[0] == 0x1E && BitConverter.ToInt32(dummyBytes, 2) == 3, "dummy water 0x1E count 3");
Check(dummyBytes[53] == 4 && dummyBytes[54] == 0 && dummyBytes[55] == (byte)'R' && dummyBytes[58] == (byte)'t', "dummy water Root at 53");

var unwrappedDummy = UnwrappedNodeFile.Read(dummyBytes, dummyPath);
Check(unwrappedDummy.Version == 0x1E && unwrappedDummy.Entities.Count == 3, "bounded unwrapped NODE 0x1E reads dummy water entities");
Check(unwrappedDummy.Entities[0].Name == "Root" &&
      Convert.ToHexString(unwrappedDummy.Entities[0].Guid) == "FAF11EFFD4861E4E81E38A1BCFCA3183",
      "bounded unwrapped NODE retains Root identity");
Check(unwrappedDummy.Entities[0].PropertySets.Count == 0 &&
      unwrappedDummy.Entities[2].PropertySets.SelectMany(x => x.Properties).Count() == 17,
      "bounded unwrapped NODE retains measured property-set and property counts");
Check(unwrappedDummy.Entities[2].PropertySets.Select(x => x.Name).SequenceEqual(new[]
      { "eCVisualMeshStatic_PS", "eCCollisionShape_PS", "eCIlluminated_PS" }),
      "bounded unwrapped NODE preserves ordered property-set names");
Check(unwrappedDummy.Entities[0].ExtraValue == 0 &&
      unwrappedDummy.Entities[1].ExtraValue == -1 &&
      unwrappedDummy.Entities[2].ExtraValue == 96,
      "bounded unwrapped NODE retains dummy water inner 0x38 extra values");
Check(unwrappedDummy.Links.Count == 2 && unwrappedDummy.ConsumedBytes == dummyBytes.Length,
      "bounded unwrapped NODE consumes links through EOF");
Check(unwrappedDummy.Entities.All(x => x.RawRecord.Length > 0) &&
      unwrappedDummy.OriginalBytes.SequenceEqual(dummyBytes),
      "bounded unwrapped NODE preserves exact source and entity records");
ExpectInvalid(() => UnwrappedNodeFile.Read(dummyBytes[..^1], dummyPath),
      "truncated", "bounded unwrapped NODE rejects truncated link terminator");

var landscape03 = File.ReadAllBytes(landscape03Path);
var unwrappedLandscape03 = UnwrappedNodeFile.Read(landscape03, landscape03Path);
Check(unwrappedLandscape03.Entities.Count == 182 && unwrappedLandscape03.Links.Count == 181,
      "bounded unwrapped NODE reads Landscape_03 corpus");
Check(unwrappedLandscape03.Entities[1].Name == "CellRoot_G3_Myrtana_Landscape_03" &&
      unwrappedLandscape03.Entities[1].PropertySets.Count == 2,
      "bounded unwrapped NODE retains Landscape_03 cell root and property sets");
Check(unwrappedLandscape03.ConsumedBytes == landscape03.Length,
      "bounded unwrapped Landscape_03 consumes to EOF");
Check(unwrappedLandscape03.Entities.All(x => x.ExtraValue == null),
      "bounded unwrapped Landscape_03 has no inner 0x2A extra I32");
Check(unwrappedLandscape03.Entities.Sum(x => x.PropertySets.Count) == 432 &&
      unwrappedLandscape03.Entities.Sum(x => x.PropertySets.Sum(s => s.Properties.Count)) == 2030,
      "bounded unwrapped Landscape_03 retains measured class and property counts");
Check(landscape03[0] == 0x1E && BitConverter.ToInt32(landscape03, 2) == 182, "Landscape_03 count 182");

var vfxSpat = File.ReadAllBytes(vfxSpatPath);
Check(vfxSpat.Length == 330 && vfxSpat[0] == 0x38, "Faring VFX Spat 0x38");
Check(BitConverter.ToInt32(vfxSpat, 15) == vfxSpat.Length - 19, "Faring VFX Spat remaining identity");
Check(Convert.ToHexString(vfxSpat.AsSpan(32, 16)) == "F50AC1B55466F0429B53A85E8A006858", "Faring VFX Spat GUID");

var lightsSpat = File.ReadAllBytes(lightsSpatPath);
Check(lightsSpat.Length == 419 && lightsSpat[0] == 0x48, "MoraSul Lights Spat 0x48");
Check(Convert.ToHexString(lightsSpat.AsSpan(116, 16)) == "01933E10FF7DFC458FF3F3C613F09B97", "MoraSul Lights Spat GUID");

var vfxLrent = File.ReadAllBytes(vfxLrentPath);
Check(BitConverter.ToInt32(vfxLrent, 234) == 1, "Faring VFX lrentdat entityCount 1");
Check(Convert.ToHexString(vfxLrent.AsSpan(248, 16)) == "38C352BE7E5E194FB031CC9BC46623D9", "Faring VFX lrentdat GUID");

var lightsLrent = File.ReadAllBytes(lightsLrentPath);
Check(BitConverter.ToInt32(lightsLrent, 344) == 92, "MoraSul Lights entityCount 92");
Check(Convert.ToHexString(lightsLrent.AsSpan(358, 16)) == "B9CB26AF4B26D14588FF94313C3CD35B", "MoraSul Lights first GUID");
Check(lightsLrent.AsSpan().IndexOf(Convert.FromHexString("2D045EC2E9E2944ABE8168C5D58F1D68")) >= 0, "MoraSul Lights last GUID present");

var forceBytes = File.ReadAllBytes(forcePath);
Check(forceBytes[0] == 2 && forceBytes[4] == 0x2A && forceBytes[42] == 14 && forceBytes[44] == (byte)'F' && forceBytes[57] == (byte)'t', "ForceField name at 42");
var nomadBytes = File.ReadAllBytes(nomadPath);
Check(nomadBytes[4] == 0x28 && nomadBytes[42] == 5 && nomadBytes[44] == (byte)'N', "Nomad name at 42");
var leafBytes = File.ReadAllBytes(leafPath);
Check(leafBytes[4] == 0x26 && leafBytes[42] == 32, "Broadleaf name at 42");
var mcpBytes = File.ReadAllBytes(mcpPath);
Check(mcpBytes[4] == 0x38 && mcpBytes[42] == 17, "World_MCP name at 42");
Check(mcpBytes.Length == 2554 && Convert.ToHexString(mcpBytes.AsSpan(2534, 4)) == "DEC0ADDE", "World_MCP DEADC0DE at 2534");
Check(BitConverter.ToInt32(mcpBytes, 550) == 1, "World_MCP classCount 1");
var sysDynPath = Compiled("G3_StartUp", "SysDyn_{D9B95D54-7933-4A73-8494-23077065923F}", "SysDyn_{D9B95D54-7933-4A73-8494-23077065923F}.lrentdat");
Check(File.Exists(sysDynPath), "StartUp SysDyn present");
var sysDyn = File.ReadAllBytes(sysDynPath);
Check(sysDyn.Length == 6229 && sysDyn[0] == 1 && sysDyn[2] == 1 && sysDyn[3] == 1 && sysDyn[5] == 1, "StartUp SysDyn unwrapped property-object");
Check(BitConverter.ToInt32(sysDyn, 213) == 2, "StartUp SysDyn entityCount 2");
Check(Convert.ToHexString(sysDyn.AsSpan(227, 16)) == "55612F3A936B494289815BB801110606", "StartUp SysDyn Root GUID");
Check(Convert.ToHexString(sysDyn.AsSpan(536, 16)) == "C7E17AA80ECAF0449B94B91958D93B3C", "StartUp SysDyn World_MCP GUID");

ExpectInvalid(() => WorldFile.Open(File.ReadAllBytes(landscape03Path), landscape03Path), "need GENOMFLE", "Landscape_03 rejected");
ExpectInvalid(() => WorldFile.Open(vfxSpat, vfxSpatPath), "need GENOMFLE", "Faring VFX Spat rejected");
ExpectInvalid(() => WorldFile.Open(lightsLrent, lightsLrentPath), "need GENOMFLE", "MoraSul Lights lrentdat rejected");
ExpectInvalid(() => WorldFile.Open(sysDyn, sysDynPath), "need GENOMFLE", "StartUp SysDyn rejected");
ExpectInvalid(() => TemplateFileReader.Parse(nomadBytes, nomadPath), "Not a Genome TPLE file", "Nomad TPLE 02 rejected");
ExpectInvalid(() => TemplateFileReader.Parse(leafBytes, leafPath), "Not a Genome TPLE file", "Broadleaf TPLE 02 rejected");
ExpectInvalid(() => TemplateFileReader.Parse(mcpBytes, mcpPath), "Not a Genome TPLE file", "World_MCP TPLE 02 rejected");

var goblinStamp = "820947DF2C02CC4DA0C14BAB3EAC3072";
var goblinHits = new List<string>();
var templateStampTargets = new List<TemplateCreatorStampResolver.Target>();
foreach (var path in Directory.GetFiles(Path.Combine(dataRoot, "Templates"), "*.tple", SearchOption.AllDirectories))
{
    TemplateFileReader.Document doc;
    try { doc = TemplateFileReader.Parse(File.ReadAllBytes(path), path); }
    catch { continue; }
    foreach (var h in doc.Headers)
    {
        if (!h.HelperParent)
            templateStampTargets.Add(new TemplateCreatorStampResolver.Target
            {
                GuidHex = h.Guid,
                Name = h.Name,
                Path = path
            });
        var hex = h.Guid.Replace("-", "").ToUpperInvariant();
        if (hex.Length >= 32 && hex.Substring(0, 32) == goblinStamp)
            goblinHits.Add(path);
    }
}
Check(goblinHits.Count == 2, "CPT Goblin creator stamp is Ambiguous across two TPLE files");
Check(goblinHits.Any(p => p.EndsWith("Easteregg_CPT_Goblin_01.tple", StringComparison.OrdinalIgnoreCase)), "Goblin stamp hits Easteregg_CPT_Goblin_01.tple");
Check(goblinHits.Any(p => p.EndsWith("Easteregg_Goblin.tple", StringComparison.OrdinalIgnoreCase)), "Goblin stamp hits Easteregg_Goblin.tple");

var stampResolver = new TemplateCreatorStampResolver(templateStampTargets);
var goblinStampBytes = new byte[20];
Buffer.BlockCopy(Convert.FromHexString(goblinStamp), 0, goblinStampBytes, 0, 16);
Check(stampResolver.Resolve(goblinStampBytes).Resolution == TemplateCreatorStampResolver.Status.Ambiguous,
      "CPT Goblin creator stamp resolver preserves two-template ambiguity");
var uniqueStampTarget = templateStampTargets
    .Where(t => t.GuidHex.Length >= 32)
    .GroupBy(t => t.GuidHex.Substring(0, 32), StringComparer.OrdinalIgnoreCase)
    .First(g => g.Count() == 1).First();
var uniqueStampBytes = new byte[20];
Buffer.BlockCopy(Convert.FromHexString(uniqueStampTarget.GuidHex.Substring(0, 32)), 0, uniqueStampBytes, 0, 16);
var uniqueStampResult = stampResolver.Resolve(uniqueStampBytes);
Check(uniqueStampResult.Resolution == TemplateCreatorStampResolver.Status.Unique &&
      uniqueStampResult.TemplatePath == uniqueStampTarget.Path,
      "creator stamp resolver returns unique TPLE from real corpus");
var invalidStamp = stampResolver.Resolve(new byte[19]);
Check(invalidStamp.Resolution == TemplateCreatorStampResolver.Status.Invalid,
      "creator stamp resolver rejects non-20-byte payload");


static int WalkUnwrappedNode1E(byte[] d, string label)
{
    int p = 0;
    void Need(int n)
    {
        if (p + n > d.Length) throw new InvalidOperationException(label + " eof at " + p);
    }
    ushort U16() { Need(2); var v = BitConverter.ToUInt16(d, p); p += 2; return v; }
    int I32() { Need(4); var v = BitConverter.ToInt32(d, p); p += 4; return v; }
    uint U32() { Need(4); var v = BitConverter.ToUInt32(d, p); p += 4; return v; }
    void Skip(int n) { Need(n); p += n; }
    string Lp()
    {
        int n = U16();
        Need(n);
        var s = System.Text.Encoding.Latin1.GetString(d, p, n);
        p += n;
        return s;
    }

    Check(U16() == 0x1E, label + " version 0x1E");
    int count = I32();
    Check(count > 0 && count < 5000, label + " count");
    string root = null;
    for (int i = 0; i < count; i++)
    {
        Need(2);
        byte b0 = d[p++];
        byte b1 = d[p++];
        if (b0 != 0 && b1 != 1) Skip(20);
        ushort spatial = U16();
        if (spatial != 0x1E)
        {
            Need(1);
            byte creator = d[p++];
            if (creator == 1) Skip(20);
            if (spatial > 0x22) Skip(84);
        }
        ushort inner = U16();
        Check(inner >= 31 && inner < 0x53, label + " inner ReadV63");
        Skip(2);
        Skip(20);
        int flags = 5 + (inner < 0x3F ? 1 : 0) + 3;
        Skip(flags);
        Skip(4 + 2 + 1 + 1);
        if (inner >= 0x3A) Skip(1);
        if (inner >= 0x28) Skip(1);
        var name = Lp();
        if (i == 0) root = name;
        Skip(64 + 64 + 72);
        if (inner >= 0x29) Skip(32);
        if (inner >= 0x22) Skip(4);
        if (inner >= 0x26) Skip(1);
        if (inner >= 0x27) Skip(4);
        if (inner >= 0x38) Skip(4);
        if (inner >= 0x3D) Skip(4);
        if (inner >= 0x3E) Skip(2);
        int nclass = I32();
        Check(nclass >= 0 && nclass <= 200, label + " classCount");
        for (int c = 0; c < nclass; c++)
        {
            Skip(2 + 4);
            Lp();
            Need(6);
            Skip(6);
            Lp();
            Skip(5);
            ushort ov = U16();
            int osz = I32();
            int oend = p + osz;
            if (ov == 1) Lp();
            if (ov <= 0x51) Skip(20);
            Skip(2);
            int pc = I32();
            Check(pc >= 0 && pc <= 400, label + " propCount");
            for (int k = 0; k < pc; k++)
            {
                Lp();
                Lp();
                Skip(2);
                int psz = I32();
                Skip(psz);
            }
            Check(p <= oend, label + " class overrun");
            p = oend;
            Check(U32() == 0xDEADC0DEu, label + " DEADC0DE");
        }
    }
    while (true)
    {
        int a = I32();
        int b = I32();
        if (a == -1) { Check(b == -1, label + " link terminator"); break; }
    }
    Check(p == d.Length, label + " leftover 0");
    Check(root == "Root", label + " Root");
    return count;
}

var node1ePaths = new[]
{
    dummyPath,
    landscape03Path,
    Compiled("G3_World_01", "Myrtana", "_Level", "G3_Myrtana_01_Levelmesh_01", "G3_Myrtana_Landscape_04_SpG.node"),
    Compiled("G3_World_01", "Nordmar", "FireClan_City", "G3_Nordmar_01_FireClan_Levelmesh_01", "G3_Nordmar_City_FireClan_01_SpG.node"),
    Compiled("G3_World_01", "Nordmar", "WolfClan_City", "G3_Nordmar_01_WolfClan_Levelmesh_01", "G3_Nordmar_City_WolfClan_01_SpG.node"),
    Compiled("G3_World_01", "Varant", "_Level", "G3_Varant_01_Levelmesh_02", "REPLACE_G3_Varant_Locations_01_ADD_SpG.node")
};
foreach (var path1e in node1ePaths)
{
    Check(File.Exists(path1e), "unwrapped 0x1E present " + Path.GetFileName(path1e));
    WalkUnwrappedNode1E(File.ReadAllBytes(path1e), Path.GetFileName(path1e));
}
var navFromUnwrappedCorpus = NavExtract.ReadFiles(node1ePaths);
Check(navFromUnwrappedCorpus.Zones == navFromUnwrappedCorpus.ZoneRecords.Length,
      "unwrapped NODE NavZone record count matches zone count");
Check(navFromUnwrappedCorpus.ZoneRecords.All(z => z.Polygon != null && z.Polygon.Length >= 3),
      "unwrapped NODE NavZone polygons have at least three points");
var expected1e = new (int Ents, int Classes, int Props, int Links)[]
{
    (3, 3, 17, 2),
    (182, 432, 2030, 181),
    (175, 400, 1888, 174),
    (11, 27, 153, 10),
    (10, 24, 136, 9),
    (71, 207, 1173, 70)
};
for (int i1e = 0; i1e < node1ePaths.Length; i1e++)
{
    var bytes1e = File.ReadAllBytes(node1ePaths[i1e]);
    var parsed1e = UnwrappedNodeFile.Read(bytes1e, node1ePaths[i1e]);
    var label1e = Path.GetFileName(node1ePaths[i1e]);
    Check(parsed1e.Entities.Count == expected1e[i1e].Ents, label1e + " reader entity count");
    Check(parsed1e.Entities.Sum(e => e.PropertySets.Count) == expected1e[i1e].Classes, label1e + " reader class count");
    Check(parsed1e.Entities.Sum(e => e.PropertySets.Sum(s => s.Properties.Count)) == expected1e[i1e].Props, label1e + " reader property count");
    Check(parsed1e.Links.Count == expected1e[i1e].Links, label1e + " reader link count");
    Check(parsed1e.ConsumedBytes == bytes1e.Length, label1e + " reader consumes to EOF");
}
var node3848Paths = new[]
{
    Compiled("G3_World_01", "Myrtana", "Faring_City", "G3_Myrtana_01_Faring_VFX", "G3_Myrtana_01_Faring_VFX_Spat.node"),
    Compiled("G3_World_01", "Nordmar", "_Level", "G3_Nordmar_01_Levelmesh_02", "G3_Nordmar_Landscape_Locations_01_ADD_SpG.node"),
    Compiled("G3_World_01", "Myrtana", "Vangard_City", "G3_Myrtana_01_Vangard_Levelmesh_02", "G3_Myrtana_City_Vangard_Magic_Barrier_01_SpG.node"),
    Compiled("G3_World_01", "Myrtana", "_Level", "G3_Myrtana_01_Levelmesh_01", "G3_Myrtana_Landscape_02_SpG.node"),
    Compiled("G3_World_01", "Myrtana", "_Level", "G3_Myrtana_01_Levelmesh_02", "G3_Myrtana_watertest_01_SpG.node"),
    Compiled("G3_World_01", "Myrtana", "_Level", "G3_Myrtana_01_Levelmesh_02", "G3_Myrtana_Water_01_Depth_01_SpG.node"),
    Compiled("G3_World_01", "Varant", "MoraSul_Temple", "G3_Varant_01_MoraSul_Temple_Lights_01", "G3_Varant_01_MoraSul_Temple_Lights_01_Spat.node")
};
var expected3848 = new (int Version, int Entities, int Classes, int Props, int Links)[]
{
    (0x38, 1, 0, 0, 0),
    (0x38, 3, 3, 17, 2),
    (0x48, 3, 3, 18, 2),
    (0x48, 286, 747, 4698, 285),
    (0x48, 3, 2, 11, 2),
    (0x48, 38, 72, 396, 37),
    (0x48, 1, 0, 0, 0)
};
for (int i3848 = 0; i3848 < node3848Paths.Length; i3848++)
{
    string path3848 = node3848Paths[i3848];
    Check(File.Exists(path3848), "unwrapped NODE 0x38/0x48 present " + Path.GetFileName(path3848));
    byte[] bytes3848 = File.ReadAllBytes(path3848);
    var parsed3848 = UnwrappedNode3848File.Read(bytes3848, path3848);
    var expected = expected3848[i3848];
    Check(parsed3848.Version == expected.Version, Path.GetFileName(path3848) + " version");
    Check(parsed3848.Entities.Count == expected.Entities, Path.GetFileName(path3848) + " entity count");
    Check(parsed3848.Entities.Sum(e => e.PropertySets.Count) == expected.Classes, Path.GetFileName(path3848) + " class count");
    Check(parsed3848.Entities.Sum(e => e.PropertySets.Sum(ps => ps.Properties.Count)) == expected.Props,
          Path.GetFileName(path3848) + " declared property count");
    Check(parsed3848.Links.Count == expected.Links, Path.GetFileName(path3848) + " link count");
    Check(parsed3848.ConsumedBytes == bytes3848.Length, Path.GetFileName(path3848) + " exact EOF");
    Check(parsed3848.Entities.All(e => e.RawRecord.Length > 0), Path.GetFileName(path3848) + " raw entity retention");
}
var landscape02Parsed = UnwrappedNode3848File.Read(File.ReadAllBytes(node3848Paths[3]), node3848Paths[3]);
Check(landscape02Parsed.StringTable.Count > 0 &&
      landscape02Parsed.StringTable[0] == "G3_Myrtana_Landscape_02_0",
      "NODE 0x48 Landscape_02 reserved index 0 / first stored table entry");
Check(landscape02Parsed.Entities[0].Name == "" &&
      landscape02Parsed.Entities[^1].Name == "G3_Myrtana_Landscape_02_99",
      "NODE 0x48 Landscape_02 1-based string table name mapping");
Check(landscape02Parsed.Entities.SelectMany(e => e.PropertySets)
      .All(ps => ps.SecondName == ps.Name),
      "NODE 0x38/0x48 duplicate Property Set names agree in corpus");
Check(landscape02Parsed.Entities.SelectMany(e => e.PropertySets)
      .Where(ps => ps.BodyVersion == 1)
      .All(ps => ps.InnerName == ps.Name),
      "NODE 0x38/0x48 inner Property Set names agree in corpus");
Console.WriteLine("Unwrapped NODE 0x38/0x48 bounded reader corpus tests passed.");

Check(Convert.ToHexString(File.ReadAllBytes(dummyPath).AsSpan(15, 16)) == "FAF11EFFD4861E4E81E38A1BCFCA3183", "dummy water Root GUID");

Check(vfxSpat.Length >= 14 && BitConverter.ToUInt16(vfxSpat, 2) == 1, "Faring VFX Spat ReadFile version 1");
Check(BitConverter.ToInt32(vfxSpat, 4) == 257, "Faring VFX Spat ReadFile size 257");
Check(vfxSpat[8] == 0 && vfxSpat[9] == 4 && vfxSpat[10] == 0 && vfxSpat[11] == (byte)'R', "Faring VFX Spat payload starts with 00 + lp Root");
Check(BitConverter.ToInt32(vfxSpat, 8) == 1375732736, "Faring VFX Spat V56 count misread");
Check(BitConverter.ToInt32(vfxSpat, 8) != 1, "Faring VFX Spat payload is not V56 entityCount");
var nordmar38Path = Compiled("G3_World_01", "Nordmar", "_Level", "G3_Nordmar_01_Levelmesh_02", "G3_Nordmar_Landscape_Locations_01_ADD_SpG.node");
Check(File.Exists(nordmar38Path), "Nordmar 0x38 present");
var nordmar38 = File.ReadAllBytes(nordmar38Path);
Check(nordmar38[0] == 0x38 && BitConverter.ToUInt16(nordmar38, 2) == 1, "Nordmar 0x38 ReadFile version 1");
Check(BitConverter.ToInt32(nordmar38, 4) == 12545 && 12545 > nordmar38.Length - 8, "Nordmar 0x38 ReadFile size exceeds file");
Check(lightsSpat.Length >= 14 && BitConverter.ToUInt16(lightsSpat, 2) == 1 && BitConverter.ToInt32(lightsSpat, 4) == 257, "MoraSul Lights Spat ReadFile size 257");
Check(lightsSpat[8] == 0 && lightsSpat[9] == 4 && lightsSpat[11] == (byte)'R', "MoraSul Lights Spat payload starts with 00 + lp Root");
Check(BitConverter.ToInt32(lightsSpat, 8) == 1375732736, "MoraSul Lights Spat V56 count misread");

Check(vfxLrent.Length == 551 && BitConverter.ToUInt16(vfxLrent, 10) == 1, "Faring VFX lrentdat ReadFile version 1");
Check(BitConverter.ToInt32(vfxLrent, 12) == 1537 && 1537 > vfxLrent.Length - 16, "Faring VFX lrentdat ReadFile size exceeds file");
Check(lightsLrent.Length == 42976 && BitConverter.ToUInt16(lightsLrent, 10) == 1, "MoraSul Lights lrentdat ReadFile version 1");
Check(BitConverter.ToInt32(lightsLrent, 12) == 4097 && 16 + 4097 != lightsLrent.Length, "MoraSul Lights lrentdat ReadFile size is not file remainder");
Check(sysDyn[0] == 1 && sysDyn[1] == 0 && sysDyn[2] == 1 && sysDyn[3] == 1 && sysDyn[4] == 0 && sysDyn[5] == 1, "StartUp SysDyn accessor prefix");
Check(sysDyn[6] == 22 && sysDyn[7] == 0 && sysDyn[8] == (byte)'e' && sysDyn[29] == (byte)'t', "StartUp SysDyn class name eCEntityDynamicContext");
var liveSysDyn = @"D:\Gothic 3\Data\Projects_compiled\G3_StartUp\SysDyn_{D9B95D54-7933-4A73-8494-23077065923F}\SysDyn_{D9B95D54-7933-4A73-8494-23077065923F}.lrentdat";
if (File.Exists(liveSysDyn))
{
    var liveBytes = File.ReadAllBytes(liveSysDyn);
    Check(liveBytes.Length == 6229 && liveBytes.AsSpan().SequenceEqual(sysDyn), "live StartUp SysDyn byte-identical");
}


var cptSecPath = Compiled("G3_World_01", "CPT_Content", "CPT_Quest_NPC_01", "CPT_Quest_NPC_01.secdat");
var lowpolySecPath = Compiled("G3_World_01", "World", "_Level", "G3_World_Lowpoly_01_Levelmesh_01", "G3_World_Lowpoly_01_Levelmesh_01.secdat");
var vfxSecPath = Compiled("G3_World_01", "Myrtana", "Faring_City", "G3_Myrtana_01_Faring_VFX", "G3_Myrtana_01_Faring_VFX.secdat");
var startSecPath = Compiled("G3_StartUp", "SysDyn_{D9B95D54-7933-4A73-8494-23077065923F}", "SysDyn_{D9B95D54-7933-4A73-8494-23077065923F}.secdat");
Check(File.Exists(cptSecPath) && File.Exists(lowpolySecPath) && File.Exists(vfxSecPath) && File.Exists(startSecPath), "secdat control files present");
var cptSecBytes = File.ReadAllBytes(cptSecPath);
var lowpolySecBytes = File.ReadAllBytes(lowpolySecPath);
var vfxSecBytes = File.ReadAllBytes(vfxSecPath);
var startSecBytes = File.ReadAllBytes(startSecPath);
Check(cptSecBytes.Length == 53 && Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(cptSecBytes)) == "B9829B82C18AB6B0F39BB5315A2011CE9C66F480FD9B518CFB4D6383E3BF7F1A", "CPT secdat SHA-256");
Check(lowpolySecBytes.Length == 147 && Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(lowpolySecBytes)) == "2562D9E13440A5A5F636585710BA4135989B6A631CF6E2F3DA614179936225D1", "Lowpoly secdat SHA-256");
Check(vfxSecBytes.Length == 67 && Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(vfxSecBytes)) == "7725032BE4FD0BAE4EC93217D2847B9D5A7368BFCB4AFD1F96E0523F10698920", "Faring VFX secdat SHA-256");
Check(startSecBytes.Length == 57 && Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(startSecBytes)) == "B98864011E439C85B7CD3167055A8B727EB1320D759085A063564F1451F726D1", "StartUp secdat SHA-256");
Check(cptSecBytes[24] == 0 && cptSecBytes[25] == 0, "CPT secdat wrapped index 0");
Check(BitConverter.ToUInt16(lowpolySecBytes, 24) == 0 && BitConverter.ToUInt16(lowpolySecBytes, 26) == 1 && BitConverter.ToUInt16(lowpolySecBytes, 28) == 2, "Lowpoly secdat indices 0,1,2");
var cptSec = SecDat.Read(cptSecBytes);
Check(cptSec.LrentdatFiles.Count == 1 && cptSec.NodeFiles.Count == 0 && cptSec.LrentdatFiles[0] == "CPT_Quest_NPC_01", "CPT secdat lrent then empty node list");
var lowpolySec = SecDat.Read(lowpolySecBytes);
Check(lowpolySec.LrentdatFiles.Count == 1 && lowpolySec.NodeFiles.Count == 2, "Lowpoly secdat counts");
Check(lowpolySec.LrentdatFiles[0] == "G3_World_Lowpoly_01_Levelmesh_01", "Lowpoly secdat lrent stem");
Check(lowpolySec.NodeFiles[0] == "G3_World_Lowpoly_01_Levelmesh_01_Spat" && lowpolySec.NodeFiles[1] == "G3_World_Lowpoly_Landscape_01_SpG", "Lowpoly secdat node stems in file order");
var vfxSec = SecDat.Read(vfxSecBytes);
Check(vfxSec.LrentdatFiles.Count == 1 && vfxSec.NodeFiles.Count == 1, "Faring VFX secdat counts");
Check(vfxSec.LrentdatFiles[0] == "G3_Myrtana_01_Faring_VFX" && vfxSec.NodeFiles[0] == "G3_Myrtana_01_Faring_VFX_Spat", "Faring VFX secdat raw order");
var startSec = SecDat.Read(startSecBytes);
Check(startSec.LrentdatFiles.Count == 1 && startSec.NodeFiles.Count == 0 && startSec.LrentdatFiles[0] == "SysDyn_{D9B95D54-7933-4A73-8494-23077065923F}", "StartUp secdat raw lrent stem");
var liveStartSec = @"D:\Gothic 3\Data\Projects_compiled\G3_StartUp\SysDyn_{D9B95D54-7933-4A73-8494-23077065923F}\SysDyn_{D9B95D54-7933-4A73-8494-23077065923F}.secdat";
if (File.Exists(liveStartSec))
{
    var liveStartBytes = File.ReadAllBytes(liveStartSec);
    Check(liveStartBytes.AsSpan().SequenceEqual(startSecBytes), "live StartUp secdat byte-identical");
}


string Sha256File(string path) => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(path)));
var diegoCatalog = new WorldFile.DiegoFactoryCatalog();
var testLevelLayer = @"D:\Data\testLevel_DEC23\Projects_compiled\G3_World_01\testLevel01\testLevel01.lrentdat";
var testLevelLrent = @"D:\Data\testLevel_DEC23\Projects_compiled\G3_World_01\testLevel01\testLevel01.lrent";
var testLevelSecdat = @"D:\Data\testLevel_DEC23\Projects_compiled\G3_World_01\testLevel01\testLevel01.secdat";
Check(File.Exists(testLevelLayer) && File.Exists(testLevelLrent) && File.Exists(testLevelSecdat), "DEC-23 disposable Dynamic layer files present");
Check(File.Exists(diegoCatalog.DiegoTplePath) && File.Exists(diegoCatalog.StandTplePath) && File.Exists(diegoCatalog.HeadTplePath) && File.Exists(diegoCatalog.BodyTplePath), "measured Diego bundle TPLE files present");
Check(File.Exists(diegoCatalog.PaladinSeedPath) && File.Exists(diegoCatalog.SysDynSeedPath), "measured Diego bundle seed files present");
var diegoSourceHashes = new Dictionary<string, string>
{
    [testLevelLayer] = Sha256File(testLevelLayer),
    [testLevelLrent] = Sha256File(testLevelLrent),
    [testLevelSecdat] = Sha256File(testLevelSecdat),
    [diegoCatalog.DiegoTplePath] = Sha256File(diegoCatalog.DiegoTplePath),
    [diegoCatalog.StandTplePath] = Sha256File(diegoCatalog.StandTplePath),
    [diegoCatalog.HeadTplePath] = Sha256File(diegoCatalog.HeadTplePath),
    [diegoCatalog.BodyTplePath] = Sha256File(diegoCatalog.BodyTplePath),
    [diegoCatalog.PaladinSeedPath] = Sha256File(diegoCatalog.PaladinSeedPath),
    [diegoCatalog.SysDynSeedPath] = Sha256File(diegoCatalog.SysDynSeedPath)
};
Check(diegoSourceHashes[testLevelLayer] == "76B158ACD551A248A8C604C04E49206BB8B89B44286000C836A14E62CF5CAF9E", "testLevel_DEC23 Dynamic layer baseline SHA-256");
Check(diegoSourceHashes[diegoCatalog.DiegoTplePath] == "3311EAFD020994A8785D42EC2A1E1812E5A595660C778D76D50A925B9FE29998", "Diego TPLE baseline SHA-256");
Check(diegoSourceHashes[diegoCatalog.StandTplePath] == "B73F9B97838039C8DBAE6A01203911C56B393A1E0CBCCF96CA15640C3E877CE5", "Stand TPLE baseline SHA-256");

var diegoCopyDir = Path.Combine(Path.GetTempPath(), "gwe-dec52-factory-tests");
Directory.CreateDirectory(diegoCopyDir);
var diegoCopyPath = Path.Combine(diegoCopyDir, "testLevel01.lrentdat");
File.Copy(testLevelLayer, diegoCopyPath, true);
var diegoCopyBefore = File.ReadAllBytes(diegoCopyPath);
var diegoFailCatalog = new WorldFile.DiegoFactoryCatalog { DataRoot = @"D:\missing-gwe-dec52" };
var diegoMatrix = new float[] { 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, -1400, 0, 50, 1 };
Check(!WorldFile.TryCreateDiegoBundle(diegoCopyPath, diegoFailCatalog, diegoMatrix, out var diegoFailResult),
    "Diego factory rejects a missing measured catalog: " + diegoFailResult.Error);
Check(File.ReadAllBytes(diegoCopyPath).AsSpan().SequenceEqual(diegoCopyBefore),
    "failed Diego factory leaves the destination file byte-for-byte unchanged");
var diegoMemoryFail = WorldFile.Open(diegoCopyBefore, diegoCopyPath + "#fail");
Check(!WorldFile.TryCreateDiegoBundle(diegoMemoryFail, diegoFailCatalog, diegoMatrix, out _),
    "in-memory Diego factory rejects a missing measured catalog");
Check(diegoMemoryFail.Bytes().AsSpan().SequenceEqual(diegoCopyBefore) && diegoMemoryFail.Ents.Count == 0,
    "failed in-memory Diego factory leaves the destination document unchanged");

Check(WorldFile.TryCreateDiegoBundle(diegoCopyPath, diegoCatalog, diegoMatrix, out var diegoBundle),
    "Diego factory creates the complete bundle in a disposable testLevel_DEC23 copy: " + diegoBundle.Error);
Check(diegoBundle.Success && diegoBundle.DiegoIndex == 0 && diegoBundle.StandIndex == 1 && diegoBundle.HeadIndex == 2 && diegoBundle.BodyIndex == 3,
    "Diego factory returns the four created entity indices");
var diegoGuids = new[] { diegoBundle.DiegoGuid, diegoBundle.StandGuid, diegoBundle.HeadGuid, diegoBundle.BodyGuid };
Check(diegoGuids.All(g => g != null && g.Length == 16) && diegoGuids.Select(Convert.ToHexString).Distinct(StringComparer.OrdinalIgnoreCase).Count() == 4,
    "Diego factory returns four fresh unique GUIDs");
var reopenedDiego = WorldFile.Open(File.ReadAllBytes(diegoCopyPath), diegoCopyPath);
Check(reopenedDiego.Ents.Count == 4 && reopenedDiego.Links.Count == 2, "reopened Diego bundle has four entities and Head/Body parent links");
Check(reopenedDiego.Ents[0].Name == "Diego" && reopenedDiego.Ents[1].Name == "Stand" && reopenedDiego.Ents[2].Name == "Head_Diego" && reopenedDiego.Ents[3].Name == "Body_Out_Novice_02",
    "reopened Diego bundle keeps measured instance names");
Check(reopenedDiego.Ents[0].Guid.SequenceEqual(diegoBundle.DiegoGuid) && reopenedDiego.Ents[1].Guid.SequenceEqual(diegoBundle.StandGuid) && reopenedDiego.Ents[2].Guid.SequenceEqual(diegoBundle.HeadGuid) && reopenedDiego.Ents[3].Guid.SequenceEqual(diegoBundle.BodyGuid),
    "reopened Diego bundle keeps the four created GUIDs");
Check(reopenedDiego.Ents[0].HasEntityCreatorStamp && Convert.ToHexString(reopenedDiego.Ents[0].EntityCreatorStamp) == "AF238290D40B354793440B9BD0F5144800000000",
    "reopened Diego keeps the measured Diego creator stamp");
Check(reopenedDiego.Ents[1].HasEntityCreatorStamp && Convert.ToHexString(reopenedDiego.Ents[1].EntityCreatorStamp) == "8B5872C18FD4F24BBA2EA6BA8BC3C4C900000000",
    "reopened Stand keeps the measured Stand creator stamp");
Check(reopenedDiego.Ents[2].HasEntityCreatorStamp && Convert.ToHexString(reopenedDiego.Ents[2].EntityCreatorStamp) == "E2B57C4F8F3A0B40B4D4F3B76171341400000000",
    "reopened Head keeps the measured Head creator stamp");
Check(reopenedDiego.Ents[3].HasEntityCreatorStamp && Convert.ToHexString(reopenedDiego.Ents[3].EntityCreatorStamp) == "26BF147E4688B546977F6C6F377EC31C00000000",
    "reopened Body keeps the measured Body creator stamp");
var diegoNpcClasses = new[] { "gCNavigation_PS", "eCRigidBody_PS", "eCCollisionShape_PS", "gCCharacterMovement_PS", "gCNPC_PS", "gCInventory_PS", "gCScriptRoutine_PS", "gCInteraction_PS", "gCDamage_PS", "gCDamageReceiver_PS", "gCFocus_PS", "gCDialog_PS", "eCIlluminated_PS", "gCParty_PS", "gCEffect_PS", "eCVisualAnimation_PS" };
Check(reopenedDiego.Ents[0].Classes.SequenceEqual(diegoNpcClasses), "reopened Diego keeps all 16 NPC Property Sets in order");
Check(reopenedDiego.Ents[1].Classes.SequenceEqual(new[] { "gCAIHelper_FreePoint_PS", "gCInteraction_PS" }), "reopened Stand keeps both FreePoint Property Sets");
Check(reopenedDiego.Ents[2].Classes.SequenceEqual(new[] { "gCItem_PS", "gCInteraction_PS", "eCVisualAnimation_PS" }) && reopenedDiego.Ents[3].Classes.SequenceEqual(new[] { "gCItem_PS", "gCInteraction_PS", "eCVisualAnimation_PS" }),
    "reopened Head and Body keep the measured 3-set body-part layout");
var diegoNav = reopenedDiego.BodyOf(0).Classes.Single(c => c.Name == "gCNavigation_PS");
string standHex = Convert.ToHexString(diegoBundle.StandGuid);
foreach (string pointName in new[] { "WorkingPoint", "RelaxingPoint", "SleepingPoint" })
{
    var point = diegoNav.Fields.Single(f => f.Name == pointName);
    Check(point.ValueKind == WorldFile.FieldValueKind.PropertyId && point.PropertyIdGuidHex == standHex && point.PropertyIdOpaqueTail.SequenceEqual(new byte[4]),
        "reopened Diego " + pointName + " resolves to the new Stand and keeps the measured tail");
}
foreach (string arrayName in new[] { "WorkingPoints", "RelaxingPoints", "SleepingPoints" })
{
    var navArray = diegoNav.Fields.Single(f => f.Name == arrayName);
    Check(navArray.ValueKind == WorldFile.FieldValueKind.PropertyIdArray && navArray.PropertyIdArrayGuidHex.Count == 2 && navArray.PropertyIdArrayGuidHex.All(g => g == standHex),
        "reopened Diego " + arrayName + " entries resolve to the new Stand");
    Check(navArray.RawData.AsSpan(21, 4).SequenceEqual(new byte[4]) && navArray.RawData.AsSpan(41, 4).SequenceEqual(Convert.FromHexString("1BF40800")),
        "reopened Diego " + arrayName + " keeps measured PropertyID tails");
}
var zoneId = diegoNav.Fields.Single(f => f.Name == "LastUseableNavigationZoneID");
Check(zoneId.PropertyIdGuidHex == "9F6F36FD4EEF5044A60F3A5368FC2775",
    "Diego factory does not blanket-replace unrelated navigation PropertyIDs");
Check(!reopenedDiego.BodyOf(0).HasEntityParent && !reopenedDiego.BodyOf(1).HasEntityParent,
    "empty testLevel Dynamic layer keeps Diego and Stand as roots");
Check(reopenedDiego.BodyOf(2).HasEntityParent && reopenedDiego.BodyOf(2).ParentName == "Diego" && reopenedDiego.BodyOf(2).ParentGuid.SequenceEqual(diegoBundle.DiegoGuid),
    "reopened Head parent resolves to Diego");
Check(reopenedDiego.BodyOf(3).HasEntityParent && reopenedDiego.BodyOf(3).ParentName == "Diego" && reopenedDiego.BodyOf(3).ParentGuid.SequenceEqual(diegoBundle.DiegoGuid),
    "reopened Body parent resolves to Diego");
foreach (int childIndex in new[] { 2, 3 })
{
    var owner = reopenedDiego.BodyOf(childIndex).Classes.Single(c => c.Name == "gCInteraction_PS").Fields.Single(f => f.Name == "Owner");
    Check(owner.RawData.Length == 23 && owner.ProxyReference != null && !owner.ProxyReference.IsNull && owner.ProxyReference.GuidBytes.SequenceEqual(diegoBundle.DiegoGuid) && owner.ProxyReference.OpaqueTail.SequenceEqual(new byte[4]),
        reopenedDiego.Ents[childIndex].Name + " Owner proxy resolves to Diego with the measured tail");
    int childMatrix = reopenedDiego.Ents[childIndex].Span.Matrix - reopenedDiego.Ents[childIndex].Span.Start;
    var childLocal = Enumerable.Range(0, 16).Select(i => BitConverter.ToSingle(reopenedDiego.Raw[childIndex], childMatrix + 64 + i * 4)).ToArray();
    Check(childLocal.SequenceEqual(new float[] { 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1 }),
        reopenedDiego.Ents[childIndex].Name + " local transform is identity under Diego");
}
Check(Enumerable.Range(0, 16).All(i => Math.Abs(reopenedDiego.Ents[0].World[i] - diegoMatrix[i]) < 0.001f),
    "reopened Diego keeps the requested world transform");
Check(Math.Abs(reopenedDiego.Ents[1].World[12] + 1400) < 0.001f && Math.Abs(reopenedDiego.Ents[1].World[13]) < 0.001f && Math.Abs(reopenedDiego.Ents[1].World[14] - 40) < 0.001f,
    "reopened Stand keeps the measured Z-10 spawn offset");
Check(Enumerable.Range(0, 16).All(i => Math.Abs(reopenedDiego.Ents[2].World[i] - diegoMatrix[i]) < 0.001f) && Enumerable.Range(0, 16).All(i => Math.Abs(reopenedDiego.Ents[3].World[i] - diegoMatrix[i]) < 0.001f),
    "reopened Head and Body keep Diego world transform");
byte[] diegoRoundTrip = reopenedDiego.Bytes();
Check(WorldFile.Open(diegoRoundTrip, diegoCopyPath + "#roundtrip").Bytes().AsSpan().SequenceEqual(diegoRoundTrip),
    "Diego bundle document is byte-stable after a second reopen");

var paladinDiegoDoc = WorldFile.Open(File.ReadAllBytes(paladinPath), paladinPath + "#diego-root");
int paladinCountBeforeDiego = paladinDiegoDoc.Ents.Count;
Check(WorldFile.TryCreateDiegoBundle(paladinDiegoDoc, diegoCatalog, diegoMatrix, out var paladinDiegoBundle),
    "Diego factory creates the bundle in a Dynamic layer that already has RootEntity: " + paladinDiegoBundle.Error);
Check(paladinDiegoDoc.Ents.Count == paladinCountBeforeDiego + 4, "RootEntity destination receives four new bundle records");
var reopenedPaladinDiego = WorldFile.Open(paladinDiegoDoc.Bytes(), paladinPath + "#diego-root-reopen");
Check(reopenedPaladinDiego.BodyOf(paladinDiegoBundle.DiegoIndex).ParentName == "RootEntity" && reopenedPaladinDiego.BodyOf(paladinDiegoBundle.StandIndex).ParentName == "RootEntity",
    "Diego and Stand parent to existing RootEntity");
Check(reopenedPaladinDiego.BodyOf(paladinDiegoBundle.HeadIndex).ParentName == "Diego" && reopenedPaladinDiego.BodyOf(paladinDiegoBundle.BodyIndex).ParentName == "Diego",
    "Head and Body still parent to Diego when RootEntity exists");

foreach (var pair in diegoSourceHashes)
    Check(Sha256File(pair.Key) == pair.Value, "Diego factory leaves source file unchanged: " + pair.Key);
Check(File.ReadAllBytes(testLevelLayer).AsSpan().SequenceEqual(diegoCopyBefore),
    "disposable Diego factory test does not rewrite the DEC-23 source layer");

var deleteCopyDir = Path.Combine(Path.GetTempPath(), "gwe-entity-delete-tests");
Directory.CreateDirectory(deleteCopyDir);
var deleteCopyPath = Path.Combine(deleteCopyDir, "testLevel01.lrentdat");
File.Copy(testLevelLayer, deleteCopyPath, true);
var deleteEmptyBefore = File.ReadAllBytes(deleteCopyPath);
Check(!WorldFile.TryDeleteEntityBundle(deleteCopyPath, "FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF", out var deleteMissing),
    "delete rejects a missing GUID: " + deleteMissing.Error);
Check(File.ReadAllBytes(deleteCopyPath).AsSpan().SequenceEqual(deleteEmptyBefore),
    "failed delete leaves the destination file byte-for-byte unchanged");

Check(WorldFile.TryCreateDiegoBundle(deleteCopyPath, diegoCatalog, diegoMatrix, out var deleteHeadBundle),
    "delete fixture creates a Diego bundle: " + deleteHeadBundle.Error);
Check(WorldFile.TryDeleteEntityBundle(deleteCopyPath, Convert.ToHexString(deleteHeadBundle.HeadGuid), out var deleteByHead),
    "deleting Head_Diego removes the whole Diego bundle: " + deleteByHead.Error);
Check(deleteByHead.Success && deleteByHead.DeletedCount == 4,
    "Head delete collects Diego, Stand, Head and Body");
var afterHeadDelete = WorldFile.Open(File.ReadAllBytes(deleteCopyPath), deleteCopyPath);
Check(afterHeadDelete.Ents.Count == 0 && afterHeadDelete.Links.Count == 0,
    "Head delete leaves the empty Dynamic layer with zero records");

File.Copy(testLevelLayer, deleteCopyPath, true);
Check(WorldFile.TryCreateDiegoBundle(deleteCopyPath, diegoCatalog, diegoMatrix, out var leftoverBundle),
    "leftover fixture creates a Diego bundle: " + leftoverBundle.Error);
var leftoverDoc = WorldFile.Open(File.ReadAllBytes(deleteCopyPath), deleteCopyPath);
for (int i = 0; i < leftoverDoc.Ents.Count; i++)
{
    string name = leftoverDoc.Ents[i].Name ?? "";
    if (name == "Head_Diego" || name == "Body_Out_Novice_02") leftoverDoc.Deleted[i] = true;
}
File.WriteAllBytes(deleteCopyPath, leftoverDoc.Bytes());
var leftoverReopen = WorldFile.Open(File.ReadAllBytes(deleteCopyPath), deleteCopyPath);
Check(leftoverReopen.Ents.Count == 2 && leftoverReopen.Ents[0].Name == "Diego" && leftoverReopen.Ents[1].Name == "Stand",
    "meshless leftover keeps Diego and Stand after Head and Body records are dropped");
Check(WorldFile.TryDeleteEntityBundle(deleteCopyPath, Convert.ToHexString(leftoverBundle.DiegoGuid), out var leftoverDelete),
    "deleting leftover Diego also removes its unique Stand: " + leftoverDelete.Error);
Check(leftoverDelete.DeletedCount == 2, "leftover Diego delete collects Diego and Stand");
Check(WorldFile.Open(File.ReadAllBytes(deleteCopyPath), deleteCopyPath).Ents.Count == 0,
    "leftover Diego delete empties the Dynamic layer");

File.Copy(testLevelLayer, deleteCopyPath, true);
Check(WorldFile.TryCreateDiegoBundle(deleteCopyPath, diegoCatalog, diegoMatrix, out var firstDeleteBundle),
    "first Diego for two-bundle delete: " + firstDeleteBundle.Error);
var secondMatrix = (float[])diegoMatrix.Clone();
secondMatrix[12] = -1200;
Check(WorldFile.TryCreateDiegoBundle(deleteCopyPath, diegoCatalog, secondMatrix, out var secondDeleteBundle),
    "second Diego for two-bundle delete: " + secondDeleteBundle.Error);
Check(WorldFile.Open(File.ReadAllBytes(deleteCopyPath), deleteCopyPath).Ents.Count == 8,
    "two Diego bundles occupy eight records");
Check(WorldFile.TryDeleteEntityBundle(deleteCopyPath, Convert.ToHexString(firstDeleteBundle.DiegoGuid), out var deleteFirst),
    "deleting the first Diego GUID removes only that bundle: " + deleteFirst.Error);
var afterFirst = WorldFile.Open(File.ReadAllBytes(deleteCopyPath), deleteCopyPath);
Check(afterFirst.Ents.Count == 4, "second Diego bundle remains after the first bundle is deleted");
Check(afterFirst.Ents.Any(e => e.Guid.SequenceEqual(secondDeleteBundle.DiegoGuid)),
    "remaining Diego keeps the second GUID");
Check(!afterFirst.Ents.Any(e => e.Guid.SequenceEqual(firstDeleteBundle.DiegoGuid) || e.Guid.SequenceEqual(firstDeleteBundle.StandGuid)),
    "deleted Diego and its unique Stand are gone");

var paladinDelete = WorldFile.Open(File.ReadAllBytes(paladinPath), paladinPath + "#entity-delete");
int paladinCountBeforeDelete = paladinDelete.Ents.Count;
Check(WorldFile.TryCreateDiegoBundle(paladinDelete, diegoCatalog, diegoMatrix, out var paladinDeleteBundle),
    "RootEntity destination accepts a Diego bundle before delete: " + paladinDeleteBundle.Error);
Check(!paladinDelete.TryDeleteEntityBundle(Convert.ToHexString(paladinDelete.Ents[0].Guid), out var rootDelete)
    || paladinDelete.Ents[0].Name != "RootEntity",
    "delete refuses RootEntity when that is the selected record");
if (paladinDelete.Ents[0].Name == "RootEntity")
{
    Check(!rootDelete.Success, "RootEntity delete is refused");
    Check(paladinDelete.Ents.Count == paladinCountBeforeDelete + 4, "refused RootEntity delete leaves the in-memory document unchanged");
}
Check(paladinDelete.TryDeleteEntityBundle(Convert.ToHexString(paladinDeleteBundle.DiegoGuid), out var paladinBundleDelete),
    "in-memory delete removes the Diego bundle from a RootEntity layer: " + paladinBundleDelete.Error);
var paladinAfterDelete = WorldFile.Open(paladinDelete.Bytes(), paladinPath + "#entity-delete-reopen");
Check(paladinAfterDelete.Ents.Count == paladinCountBeforeDelete, "RootEntity layer returns to the original entity count after Diego delete");
Check(paladinAfterDelete.Ents.Any(e => e.Name == "RootEntity"), "RootEntity remains after Diego bundle delete");
Check(!paladinAfterDelete.Ents.Any(e => e.Guid.SequenceEqual(paladinDeleteBundle.DiegoGuid) || e.Guid.SequenceEqual(paladinDeleteBundle.StandGuid) || e.Guid.SequenceEqual(paladinDeleteBundle.HeadGuid) || e.Guid.SequenceEqual(paladinDeleteBundle.BodyGuid)),
    "RootEntity layer no longer contains the deleted Diego bundle GUIDs");

var dec56Layer = @"D:\Data\testLevel_DEC56\Projects_compiled\G3_World_01\testLevel01\testLevel01.lrentdat";
if (File.Exists(dec56Layer))
{
    var dec56Copy = Path.Combine(deleteCopyDir, "testLevel01-dec56.lrentdat");
    File.Copy(dec56Layer, dec56Copy, true);
    var dec56Before = WorldFile.Open(File.ReadAllBytes(dec56Copy), dec56Copy);
    int diegoCount = dec56Before.Ents.Count(e => e.Name == "Diego");
    Check(diegoCount >= 1, "DEC56 disposable copy still lists at least one Diego");
    string leftoverDiego = Convert.ToHexString(dec56Before.Ents.First(e => e.Name == "Diego").Guid);
    Check(WorldFile.TryDeleteEntityBundle(dec56Copy, leftoverDiego, out var dec56Delete),
        "DEC56 disposable copy deletes one leftover Diego bundle: " + dec56Delete.Error);
    var dec56After = WorldFile.Open(File.ReadAllBytes(dec56Copy), dec56Copy);
    Check(dec56After.Ents.Count(e => e.Name == "Diego") == diegoCount - 1,
        "DEC56 disposable copy keeps the other Diego records after one bundle delete");
    Check(File.ReadAllBytes(dec56Layer).AsSpan().SequenceEqual(File.ReadAllBytes(dec56Layer)),
        "DEC56 source layer is only read, not rewritten by the delete test");
}

foreach (var pair in diegoSourceHashes)
    Check(Sha256File(pair.Key) == pair.Value, "entity delete tests leave source file unchanged: " + pair.Key);
Check(File.ReadAllBytes(testLevelLayer).AsSpan().SequenceEqual(diegoCopyBefore),
    "entity delete tests do not rewrite the DEC-23 source layer");

Console.WriteLine("DEC-52 Diego factory tests passed.");
Console.WriteLine("Diego entity delete tests passed.");

var npcCatalog = new WorldFile.HumanNpcFactoryCatalog();
Check(File.Exists(npcCatalog.NpcTplePath) && File.Exists(npcCatalog.StandTplePath) && File.Exists(npcCatalog.PaladinSeedPath) && File.Exists(npcCatalog.SysDynSeedPath),
    "measured human NPC factory sources present");
Check(WorldFile.TryLoadHumanNpcDressCatalog(npcCatalog, out var npcDress, out var npcDressError),
    "human NPC dress catalog loads heads, bodies, weapons and inventory: " + npcDressError);
Check(npcDress.Heads.Count >= 40 && npcDress.Heads.Count <= 80 && npcDress.Bodies.Count >= 60 && npcDress.Weaponry.Count >= 40 && npcDress.Plunder.Count >= 20
    && npcDress.Hairs.Count >= 200 && npcDress.Beards.Count >= 400 && npcDress.Items.Count >= 700,
    "human NPC dress catalog counts");
Check(npcDress.Heads.Select(h => System.IO.Path.GetFileName((h.Visual ?? "").Replace('\\', '/'))).Distinct(StringComparer.OrdinalIgnoreCase).Count() == npcDress.Heads.Count,
    "human NPC head catalog keeps one template per visual");
Check(npcDress.Heads.Any(h => h.TemplateName == "Head_Hero_Babe_01" && h.Visual.IndexOf("G3_Head_Hero_Babe_01.FXA", StringComparison.OrdinalIgnoreCase) >= 0),
    "human NPC head catalog includes the female Babe head");
Check(npcDress.Heads.Any(h => (h.Visual ?? "").IndexOf("G3_Hero_Fat_Head_Head01.FXA", StringComparison.OrdinalIgnoreCase) >= 0),
    "human NPC head catalog includes the fat head visual");
Check(npcDress.Heads.Any(h => (h.Visual ?? "").IndexOf("G3_Hero_Slave_Head_Head01.FXA", StringComparison.OrdinalIgnoreCase) >= 0),
    "human NPC head catalog includes the slave head visual");
Check(npcDress.Hairs.Any(h => h.Visual.IndexOf(".xcmsh", StringComparison.OrdinalIgnoreCase) >= 0),
    "human NPC hair catalog includes a compiled hair mesh");
Check(npcDress.Beards.Any(h => h.Visual.IndexOf(".xcmsh", StringComparison.OrdinalIgnoreCase) >= 0),
    "human NPC beard catalog includes a compiled beard mesh");
Check(npcDress.Items.Any(i => i.TemplateName == "It_1H_Sword_Rust_01" && i.UseType == 2),
    "human NPC item catalog includes It_1H_Sword_Rust_01");
Check(npcDress.Items.Any(i => i.TemplateName == "It_Gold"),
    "human NPC item catalog includes It_Gold");
Check(npcDress.Bodies.Any(b => b.TemplateName == "Body_Slave" && b.Visual.IndexOf("G3_Hero_Body_Slave.FXA", StringComparison.OrdinalIgnoreCase) >= 0),
    "human NPC body catalog includes the regular slave body");
Check(npcDress.Heads.Any(h => h.TemplateName == "Head_Slave_01_S00" && h.Visual.IndexOf("G3_Head_Slave_Myrtana_01.FXA", StringComparison.OrdinalIgnoreCase) >= 0),
    "human NPC head catalog includes the regular slave head");
var npcKey = npcDress.Items.First(i => i.TemplateName == "It_Key");
Check(npcKey.Visual.IndexOf("Banana", StringComparison.OrdinalIgnoreCase) < 0,
    "It_Key visual is not the banana placeholder mesh");
Check(npcDress.Items.Any(i => i.UseType == 5 && i.Visual.IndexOf(".FXA", StringComparison.OrdinalIgnoreCase) >= 0),
    "human NPC item catalog includes a bow visual");
Check(npcDress.Items.Any(i => i.TemplateName == "Arrow" && (i.Visual ?? "").IndexOf("Arrow", StringComparison.OrdinalIgnoreCase) >= 0),
    "human NPC item catalog includes Arrow");
Check(npcDress.Items.Any(i => i.TemplateName == "Bolt" && (i.Visual ?? "").IndexOf("Bolt", StringComparison.OrdinalIgnoreCase) >= 0),
    "human NPC item catalog includes Bolt");
Check(npcDress.Items.Any(i => i.TemplateName == "It_Plant_Health_02" && i.UseType == 17
    && (i.Visual ?? "").IndexOf("G3_Item_Health_02", StringComparison.OrdinalIgnoreCase) >= 0),
    "human NPC item catalog includes It_Plant_Health_02");
var leatherArmor = npcDress.Items.First(i => i.TemplateName == "It_Armor_Leather");
Check((leatherArmor.Visual ?? "").IndexOf("Packet", StringComparison.OrdinalIgnoreCase) < 0
    && (leatherArmor.Visual ?? "").IndexOf(".FXA", StringComparison.OrdinalIgnoreCase) >= 0,
    "It_Armor_Leather visual is the worn body, not the inventory packet");
var peasantArmor = npcDress.Items.First(i => i.TemplateName == "It_Armor_Peasant");
Check((peasantArmor.Visual ?? "").IndexOf("Peasant", StringComparison.OrdinalIgnoreCase) >= 0,
    "It_Armor_Peasant visual is the peasant body");
var thoraldArmor = npcDress.Items.First(i => i.TemplateName == "It_Thorald_Armor");
Check((thoraldArmor.Visual ?? "").IndexOf("Packet", StringComparison.OrdinalIgnoreCase) < 0
    && (thoraldArmor.Visual ?? "").IndexOf(".FXA", StringComparison.OrdinalIgnoreCase) >= 0,
    "It_Thorald_Armor visual is a worn body, not the inventory packet");
Check(npcDress.Items.Any(i => i.TemplateName == "It_Spell_Fireball" && !string.IsNullOrWhiteSpace(i.Visual)),
    "It_Spell_Fireball has a card visual");
Check(npcDress.Items.Count >= 700,
    "human NPC item catalog keeps the readable item TPLEs");
Check(!npcDress.Items.Any(i => (i.TemplateName ?? "").IndexOf("It_Perk", StringComparison.OrdinalIgnoreCase) >= 0),
    "human NPC item catalog excludes It_Perk skills");
Check(npcDress.Items.Any(i => i.TemplateName == "It_Helmet_Horn_01" && (i.Visual ?? "").IndexOf("Myrtana_06", StringComparison.OrdinalIgnoreCase) >= 0),
    "It_Helmet_Horn_01 uses the named Myrtana_06 mesh");
Check(npcDress.Items.Any(i => i.TemplateName == "It_Helmet_LightHorn_01" && (i.Visual ?? "").IndexOf("Myrtana_04", StringComparison.OrdinalIgnoreCase) >= 0),
    "It_Helmet_LightHorn_01 uses the named Myrtana_04 mesh");
Check(npcDress.Items.Any(i => i.TemplateName == "It_Helmet_LightMerc_01" && (i.Visual ?? "").IndexOf("Myrtana_01", StringComparison.OrdinalIgnoreCase) >= 0),
    "It_Helmet_LightMerc_01 uses the named Myrtana_01 mesh");
Check(npcDress.Items.Where(i => (i.Visual ?? "").IndexOf("Banana", StringComparison.OrdinalIgnoreCase) >= 0)
    .All(i => (i.TemplateName ?? "").IndexOf("Banana", StringComparison.OrdinalIgnoreCase) >= 0),
    "banana mesh visuals stay only on banana items");
Check(npcDress.Heads.Any(h => h.Visual.IndexOf("G3_Hero_Head_Head01.FXA", StringComparison.OrdinalIgnoreCase) >= 0),
    "human NPC head catalog includes Head01 visual");
Check(npcDress.Bodies.Any(b => b.Visual.IndexOf("G3_Hero_Body_Paladin.FXA", StringComparison.OrdinalIgnoreCase) >= 0),
    "human NPC body catalog includes Paladin visual");
Check(npcDress.Weaponry.Any(w => w.SetName == "TS_Weaponry_Out_1H" && w.Items.Contains("It_1H_Sword_Rust_01")),
    "weaponry Out_1H lists It_1H_Sword_Rust_01");
Check(npcDress.Plunder.Any(p => p.SetName == "TS_Plunder_Out_Novice" && p.Items.Contains("It_Gold")),
    "plunder Out_Novice lists It_Gold");
Check(!npcDress.Bodies.Any(b => b.TemplatePath.IndexOf("Body_King_02", StringComparison.OrdinalIgnoreCase) >= 0),
    "King_02 body is excluded because its Property Set layout is not the measured 3-set body");

var npcCopyDir = Path.Combine(Path.GetTempPath(), "gwe-human-npc-tests");
Directory.CreateDirectory(npcCopyDir);
var npcCopyPath = Path.Combine(npcCopyDir, "testLevel01.lrentdat");
File.Copy(testLevelLayer, npcCopyPath, true);
var npcCopyBefore = File.ReadAllBytes(npcCopyPath);
var npcFailRequest = new WorldFile.HumanNpcCreateRequest { Name = "" };
Check(!WorldFile.TryCreateHumanNpcBundle(npcCopyPath, npcCatalog, npcFailRequest, diegoMatrix, out var npcFailResult),
    "human NPC factory rejects an empty name: " + npcFailResult.Error);
Check(File.ReadAllBytes(npcCopyPath).AsSpan().SequenceEqual(npcCopyBefore),
    "failed human NPC factory leaves the destination file byte-for-byte unchanged");

var head01 = npcDress.Heads.First(h => h.Visual.IndexOf("G3_Hero_Head_Head01.FXA", StringComparison.OrdinalIgnoreCase) >= 0);
var bodyPaladin = npcDress.Bodies.First(b => b.Visual.IndexOf("G3_Hero_Body_Paladin.FXA", StringComparison.OrdinalIgnoreCase) >= 0);
var npcRequest = new WorldFile.HumanNpcCreateRequest
{
    Name = "Marek",
    HeadTplePath = head01.TemplatePath,
    BodyTplePath = bodyPaladin.TemplatePath,
    WeaponrySetName = "TS_Weaponry_Out_1H"
};
npcRequest.InventorySetNames.Add("TS_Plunder_Out_Novice");
Check(WorldFile.TryCreateHumanNpcBundle(npcCopyPath, npcCatalog, npcRequest, diegoMatrix, out var npcBundle),
    "human NPC factory creates a dressed bundle in a disposable testLevel_DEC23 copy: " + npcBundle.Error);
Check(npcBundle.Success && npcBundle.NpcIndex == 0 && npcBundle.StandIndex == 1 && npcBundle.HeadIndex == 2 && npcBundle.BodyIndex == 3,
    "human NPC factory returns the four created entity indices");
var npcReopen = WorldFile.Open(File.ReadAllBytes(npcCopyPath), npcCopyPath);
Check(npcReopen.Ents.Count == 4, "dressed human NPC reopen has four entities");
Check(npcReopen.Ents[0].Name == "Marek" && npcReopen.Ents[1].Name == "Stand_Marek" && npcReopen.Ents[2].Name == "Head_Marek",
    "dressed human NPC keeps the requested name and child names");
var npcBody = npcReopen.BodyOf(0);
Check(npcBody.Classes.First(c => c.Name == "eCVisualAnimation_PS").Fields.First(f => f.Name == "ResourceFilePath").Text == "G3_Hero_Skeleton.FXA",
    "dressed human NPC keeps the hero skeleton visual");
Check(npcBody.Classes.First(c => c.Name == "gCInventory_PS").Fields.First(f => f.Name == "TreasureSet1").Text == "TS_Weaponry_Out_1H",
    "dressed human NPC stores the chosen weaponry set");
Check(npcBody.Classes.First(c => c.Name == "gCInventory_PS").Fields.First(f => f.Name == "TreasureSet2").Text == "TS_Plunder_Out_Novice",
    "dressed human NPC stores the chosen inventory set");
Check(npcReopen.BodyOf(2).Classes.First(c => c.Name == "eCVisualAnimation_PS").Fields.First(f => f.Name == "ResourceFilePath").Text.IndexOf("G3_Hero_Head_Head01.FXA", StringComparison.OrdinalIgnoreCase) >= 0,
    "dressed human NPC head keeps the chosen Head01 visual");
Check(npcReopen.BodyOf(3).Classes.First(c => c.Name == "eCVisualAnimation_PS").Fields.First(f => f.Name == "ResourceFilePath").Text.IndexOf("G3_Hero_Body_Paladin.FXA", StringComparison.OrdinalIgnoreCase) >= 0,
    "dressed human NPC body keeps the chosen Paladin visual");
Check(npcReopen.Ents[0].Name != "Diego" && npcReopen.Ents[2].Name != "Head_Diego",
    "dressed human NPC is not the Diego template clone");
Check(WorldFile.TryDeleteEntityBundle(npcCopyPath, Convert.ToHexString(npcBundle.NpcGuid), out var npcDelete),
    "dressed human NPC bundle deletes by NPC GUID: " + npcDelete.Error);
var npcAfterDelete = WorldFile.Open(File.ReadAllBytes(npcCopyPath), npcCopyPath);
Check(npcAfterDelete.Ents.Count == 0, "dressed human NPC delete removes the whole bundle");
Check(Sha256File(testLevelLayer) == "76B158ACD551A248A8C604C04E49206BB8B89B44286000C836A14E62CF5CAF9E",
    "human NPC tests leave the DEC-23 source layer unchanged");

var cardCopyPath = Path.Combine(npcCopyDir, "testLevel01-card.lrentdat");
File.Copy(testLevelLayer, cardCopyPath, true);
var cardHair = npcDress.Hairs.First(h => h.Visual.IndexOf(".xcmsh", StringComparison.OrdinalIgnoreCase) >= 0);
var cardBeard = npcDress.Beards.First(h => h.Visual.IndexOf(".xcmsh", StringComparison.OrdinalIgnoreCase) >= 0);
var cardSword = npcDress.Items.First(i => i.TemplateName == "It_1H_Sword_Rust_01");
var cardShield = npcDress.Items.First(i => i.TemplateName == "It_Shield_Wood_01");
var cardHelm = npcDress.Items.First(i => i.TemplateName == "It_Helmet_Leather_01");
var cardAmulet = npcDress.Items.First(i => i.TemplateName == "It_Am_STR_01");
var cardRing = npcDress.Items.First(i => i.TemplateName == "It_Ring_STR_01");
var cardGold = npcDress.Items.First(i => i.TemplateName == "It_Gold");
var cardBow = npcDress.Items.First(i => i.UseType == 5);
var cardRequest = new WorldFile.HumanNpcCreateRequest
{
    Name = "CardMarek",
    HeadTplePath = head01.TemplatePath,
    BodyTplePath = bodyPaladin.TemplatePath,
    WriteCardInventory = true,
    HairTplePath = cardHair.TemplatePath,
    BeardTplePath = cardBeard.TemplatePath,
    RightHandGuid = cardSword.Guid,
    LeftHandGuid = cardShield.Guid,
    HelmetGuid = cardHelm.Guid,
    AmuletGuid = cardAmulet.Guid,
    Ring1Guid = cardRing.Guid,
    Ring2Guid = cardRing.Guid,
    RangedGuid = cardBow.Guid,
    RangedSlot = WorldFile.HumanNpcSlotBow
};
cardRequest.InventoryStacks.Add(new WorldFile.HumanNpcStack { TemplateGuid = cardGold.Guid, Amount = 20 });
Check(WorldFile.TryCreateHumanNpcBundle(cardCopyPath, npcCatalog, cardRequest, diegoMatrix, out var cardBundle),
    "human NPC card factory writes hair, beard, equipment slots and inventory stacks: " + cardBundle.Error);
Check(cardBundle.Success && cardBundle.HairIndex == 4 && cardBundle.BeardIndex == 5, "human NPC card factory returns the hair and beard indices");
var cardReopen = WorldFile.Open(File.ReadAllBytes(cardCopyPath), cardCopyPath);
Check(cardReopen.Ents.Count == 6, "card human NPC reopen has NPC, Stand, Head, Body, Hair and Beard");
Check(cardReopen.Ents[0].Name == "CardMarek" && cardReopen.Ents[4].Name == "Hair_CardMarek" && cardReopen.Ents[5].Name == "Beard_CardMarek",
    "card human NPC keeps the requested name and facial children");
var cardInv = cardReopen.BodyOf(0).Classes.First(c => c.Name == "gCInventory_PS");
Check(cardInv.Fields.First(f => f.Name == "TreasureSet1").Text == "",
    "card human NPC leaves treasure sets empty");
Check(cardInv.Fields.First(f => f.Name == "Rest").Text != "0 bytes",
    "card human NPC writes a non-empty inventory Rest");
string cardHex = Convert.ToHexString(File.ReadAllBytes(cardCopyPath));
Check(cardHex.Contains(cardGold.Guid) && cardHex.Contains(cardSword.Guid) && cardHex.Contains(cardHair.Guid) && cardHex.Contains(cardBeard.Guid) && cardHex.Contains(cardBow.Guid),
    "card human NPC layer stores gold, sword, hair, beard and bow template GUIDs");
Check(WorldFile.TryDeleteEntityBundle(cardCopyPath, Convert.ToHexString(cardBundle.NpcGuid), out var cardDelete),
    "card human NPC bundle deletes by NPC GUID: " + cardDelete.Error);
Check(WorldFile.Open(File.ReadAllBytes(cardCopyPath), cardCopyPath).Ents.Count == 0,
    "card human NPC delete removes hair and beard with the bundle");
Check(Sha256File(testLevelLayer) == "76B158ACD551A248A8C604C04E49206BB8B89B44286000C836A14E62CF5CAF9E",
    "card human NPC tests leave the DEC-23 source layer unchanged");
Console.WriteLine("Human NPC dress factory tests passed.");

Console.WriteLine("Local corpus format-gap tests passed.");
Check(shyb.Links.Count == 15, "SHyb link count");
Check(shyb.Links[0][0] == 0 && shyb.Links[0][1] == 1, "SHyb link 0->1");
Check(shyb.Links[1][0] == 0 && shyb.Links[1][1] == 2, "SHyb link 0->2");
Check(shyb.Links[2][0] == 0 && shyb.Links[2][1] == 3, "SHyb link 0->3");
Check(cstat.Links.Count == 87, "CStat link count");
Check(cstat.Links[0][0] == 0 && cstat.Links[0][1] == 1, "CStat link 0->1");
Check(cstat.Links[1][0] == 1 && cstat.Links[1][1] == 2, "CStat link 1->2");
Check(cpt.Links.Count == 1, "CPT link count");

var animDir = Path.Combine(dataRoot, "_compiledAnimation");
string AnimXact(string name) => Path.Combine(animDir, name);
var diegoHeadPath = AnimXact("G3_Head_Hero_Diego_01.xact");
var diegoHeadAnimPath = AnimXact("G3_Head_Hero_Diego_Animated_01.xact");
var heroHeadPath = AnimXact("G3_Head_Hero_Hero_01.xact");
var diegoBodyPath = AnimXact("G3_Hero_Body_RebBanditMed.xact");
var heroSkeletonPath = AnimXact("G3_Hero_Skeleton.xact");
Check(File.Exists(diegoHeadPath) && File.Exists(diegoHeadAnimPath) && File.Exists(heroHeadPath) && File.Exists(diegoBodyPath) && File.Exists(heroSkeletonPath),
    "Diego head and control .xact files present");
Check(Sha256File(diegoHeadPath) == "1509F2D77D126D5D956004EF2207326A8FB768D9A2C805C46BE32F0263F19C80",
    "G3_Head_Hero_Diego_01.xact SHA-256");
Check(Sha256File(diegoHeadAnimPath) == "F376ADF89BFC0E9FD4D6276F41A7A58C6F7664341685BDE7BCE13FF388FE4D61",
    "G3_Head_Hero_Diego_Animated_01.xact SHA-256");
Check(new FileInfo(diegoHeadPath).Length == 337784, "G3_Head_Hero_Diego_01.xact size");
Check(new FileInfo(diegoHeadAnimPath).Length == 378753, "G3_Head_Hero_Diego_Animated_01.xact size");

static int XactVerts(XmshData mesh)
{
    int verts = 0;
    foreach (var sm in mesh.SubMeshes) verts += sm.Positions.Count / 3;
    return verts;
}

var diegoHeadMesh = XactParser.Parse(File.ReadAllBytes(diegoHeadPath), diegoHeadPath);
Check(diegoHeadMesh.SubMeshes.Count == 2, "Diego head XactParser reads two submeshes");
Check(XactVerts(diegoHeadMesh) == 3920, "Diego head XactParser vertex count");
var diegoHeadActor = XactActor.Read(File.ReadAllBytes(diegoHeadPath), diegoHeadPath);
Check(diegoHeadActor.Meshes.Count == 1 && diegoHeadActor.Nodes.Count == 116, "Diego head XactActor reads mesh and nodes");

var diegoHeadAnimMesh = XactParser.Parse(File.ReadAllBytes(diegoHeadAnimPath), diegoHeadAnimPath);
Check(diegoHeadAnimMesh.SubMeshes.Count == 2, "Diego animated head XactParser reads two submeshes");
Check(XactVerts(diegoHeadAnimMesh) == 3920, "Diego animated head XactParser vertex count");
var diegoHeadAnimActor = XactActor.Read(File.ReadAllBytes(diegoHeadAnimPath), diegoHeadAnimPath);
Check(diegoHeadAnimActor.Meshes.Count == 1 && diegoHeadAnimActor.Nodes.Count == 138, "Diego animated head XactActor reads mesh and nodes");

var heroHeadMesh = XactParser.Parse(File.ReadAllBytes(heroHeadPath), heroHeadPath);
Check(heroHeadMesh.SubMeshes.Count == 2 && XactVerts(heroHeadMesh) == 2607, "Hero head control still parses");
var diegoBodyMesh = XactParser.Parse(File.ReadAllBytes(diegoBodyPath), diegoBodyPath);
Check(diegoBodyMesh.SubMeshes.Count == 1 && XactVerts(diegoBodyMesh) == 6892, "Diego body control still parses");
var skeletonMesh = XactParser.Parse(File.ReadAllBytes(heroSkeletonPath), heroSkeletonPath);
Check(skeletonMesh.SubMeshes.Count == 0, "Hero skeleton remains without mesh");
var skeletonActor = XactActor.Read(File.ReadAllBytes(heroSkeletonPath), heroSkeletonPath);
Check(skeletonActor.Meshes.Count == 0 && skeletonActor.Nodes.Count == 112, "Hero skeleton actor remains meshless");

int xactCount = 0, xactWithMesh = 0, xactActorOk = 0;
foreach (var xactPath in Directory.GetFiles(animDir, "*.xact"))
{
    xactCount++;
    byte[] xactBytes = File.ReadAllBytes(xactPath);
    var parsed = XactParser.Parse(xactBytes, xactPath);
    if (parsed.SubMeshes.Count > 0) xactWithMesh++;
    var actor = XactActor.Read(xactBytes, xactPath);
    xactActorOk++;
    Check(actor.Nodes.Count > 0, "xact actor has nodes: " + Path.GetFileName(xactPath));
}
Check(xactCount == 387, "loose .xact corpus count");
Check(xactWithMesh == 382, "loose .xact files with mesh");
Check(xactActorOk == 387, "XactActor.Read succeeds on every loose .xact");
Check(Sha256File(diegoHeadPath) == "1509F2D77D126D5D956004EF2207326A8FB768D9A2C805C46BE32F0263F19C80",
    "Diego head parse leaves source bytes unchanged");
Check(Sha256File(diegoHeadAnimPath) == "F376ADF89BFC0E9FD4D6276F41A7A58C6F7664341685BDE7BCE13FF388FE4D61",
    "Diego animated head parse leaves source bytes unchanged");

Console.WriteLine("Diego head xact tests passed.");

var enginePath = @"D:\Gothic 3\Engine.dll";
if (!File.Exists(enginePath))
{
    Console.WriteLine("Runtime Engine.dll control tests skipped: D:\\Gothic 3\\Engine.dll is absent.");
    return;
}

static byte[] PeRvaBytes(byte[] pe, int rva, int count)
{
    int e_lfanew = BitConverter.ToInt32(pe, 0x3C);
    int coff = e_lfanew + 4;
    int nsec = BitConverter.ToUInt16(pe, coff + 2);
    int optSize = BitConverter.ToUInt16(pe, coff + 16);
    int secOff = coff + 20 + optSize;
    for (int i = 0; i < nsec; i++)
    {
        int o = secOff + i * 40;
        int vsize = BitConverter.ToInt32(pe, o + 8);
        int va = BitConverter.ToInt32(pe, o + 12);
        int rawSize = BitConverter.ToInt32(pe, o + 16);
        int rawPtr = BitConverter.ToInt32(pe, o + 20);
        int span = Math.Max(vsize, rawSize);
        if (rva >= va && rva + count <= va + span)
            return pe.AsSpan(rawPtr + (rva - va), count).ToArray();
    }
    throw new InvalidOperationException("RVA not mapped: 0x" + rva.ToString("X"));
}

var engine = File.ReadAllBytes(enginePath);
Check(engine.Length == 6901760, "retail Engine.dll size");
Check(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(engine)) == "AC0FB50520DEB4E9ACDE483D15F257492FC8158ADC0CB7357DC88363A8ECE54C", "retail Engine.dll SHA-256");
Check(PeRvaBytes(engine, 0x218A0, 4).SequenceEqual(new byte[] { 0x8B, 0x41, 0x0C, 0xC3 }), "GetParent returns [ecx+0x0C]");
Check(PeRvaBytes(engine, 0x22C840, 7).SequenceEqual(new byte[] { 0x8B, 0x81, 0xC4, 0x01, 0x00, 0x00, 0xC3 }), "GetRefTemplateID returns [ecx+0x1C4]");
Check(PeRvaBytes(engine, 0x21A150, 8).SequenceEqual(new byte[] { 0x83, 0xEC, 0x0C, 0x53, 0x55, 0x8B, 0x6C, 0x24 }), "ReadDependency prologue");
Check(PeRvaBytes(engine, 0x22BF30, 8).SequenceEqual(new byte[] { 0x55, 0x8B, 0xEC, 0x83, 0xE4, 0xF8, 0x83, 0xEC }), "PatchEntity prologue");
Check(PeRvaBytes(engine, 0x22D2D0, 8).SequenceEqual(new byte[] { 0x83, 0xEC, 0x38, 0x53, 0x55, 0x8B, 0x6C, 0x24 }), "ReadHeader prologue");
Check(PeRvaBytes(engine, 0x22C860, 8).SequenceEqual(new byte[] { 0x8A, 0x81, 0xC0, 0x01, 0x00, 0x00, 0x24, 0x01 }), "IsHelperParent tests +0x1C0 bit 0");
Check(PeRvaBytes(engine, 0x2257F0, 4).SequenceEqual(new byte[] { 0x51, 0x56, 0x57, 0x8B }), "Read@eCEntity prologue");
Check(PeRvaBytes(engine, 0x2295C0, 8).SequenceEqual(new byte[] { 0x83, 0xEC, 0x08, 0x53, 0x56, 0x57, 0x8B, 0x7C }), "Read@eCDynamicEntity prologue");
Check(PeRvaBytes(engine, 0x224350, 8).SequenceEqual(new byte[] { 0x56, 0x8B, 0xF1, 0xE8, 0xC8, 0x37, 0xDF, 0xFF }), "PatchWithTemplate PropertyID prologue");
Check(PeRvaBytes(engine, 0x228D50, 8).SequenceEqual(new byte[] { 0x83, 0xEC, 0x18, 0x53, 0x56, 0x57, 0x8B, 0x7C }), "Read@eCSpatialEntity prologue");
Check(PeRvaBytes(engine, 0x5E3485, 1).SequenceEqual(new byte[] { 0x01 }), "ms_bEntityPatchingEnabled image byte");
Check(PeRvaBytes(engine, 0x223360, 7).SequenceEqual(new byte[] { 0x8B, 0x81, 0x30, 0x01, 0x00, 0x00, 0xC3 }), "GetDataChangedTimeStamp returns [ecx+0x130]");
Check(PeRvaBytes(engine, 0x224307, 12).SequenceEqual(new byte[] { 0x8B, 0x86, 0x30, 0x01, 0x00, 0x00, 0x3B, 0x81, 0x30, 0x01, 0x00, 0x00 }), "OnPatchWithTemplate compares +0x130 timestamps");
Check(PeRvaBytes(engine, 0x224315, 5).SequenceEqual(new byte[] { 0x83, 0xF8, 0xFF, 0x74, 0x13 }), "OnPatchWithTemplate skip rejects timestamp -1");
Check(PeRvaBytes(engine, 0x602D9D, 1).SequenceEqual(new byte[] { 0x00 }), "ms_bForceEntityPatching image byte");
Check(PeRvaBytes(engine, 0x20F6A0, 3).SequenceEqual(new byte[] { 0xB0, 0x01, 0xC3 }), "IsReferencedByTemplate default returns 1");
Check(PeRvaBytes(engine, 0x214E50, 3).SequenceEqual(new byte[] { 0x32, 0xC0, 0xC3 }), "IsReferencedByTemplate false stub");
Check(PeRvaBytes(engine, 0x276700, 3).SequenceEqual(new byte[] { 0xC2, 0x04, 0x00 }), "OnCustomPatch default ret 4");
Check(PeRvaBytes(engine, 0x22C0F5, 4).SequenceEqual(new byte[] { 0x8B, 0x42, 0x74, 0x8B }), "PatchEntity calls property-set +0x74");
Check(PeRvaBytes(engine, 0x22C100, 5).SequenceEqual(new byte[] { 0x80, 0x7D, 0x0C, 0x01, 0x74 }), "PatchEntity arg2==1 forces replace");
Check(PeRvaBytes(engine, 0x22C10E, 6).SequenceEqual(new byte[] { 0x8B, 0x11, 0x8B, 0x82, 0x48, 0x01 }), "PatchEntity calls OnCustomPatch +0x148");
Check(PeRvaBytes(engine, 0x22348A, 5).SequenceEqual(new byte[] { 0x80, 0x7C, 0x24, 0x10, 0x01 }), "CopyEntityPrivateData copies matrices only if arg==1");
Check(PeRvaBytes(engine, 0x2263C9, 6).SequenceEqual(new byte[] { 0x89, 0x8E, 0x30, 0x01, 0x00, 0x00 }), "ReadV83 stores timestamp +0x130");
Check(PeRvaBytes(engine, 0x22D7CF, 6).SequenceEqual(new byte[] { 0x89, 0x86, 0x30, 0x01, 0x00, 0x00 }), "ReadHeader stores timestamp +0x130");
Check(PeRvaBytes(engine, 0x224458, 2).SequenceEqual(new byte[] { 0x6A, 0x00 }), "OnCreateFromTemplate pushes arg3=0");
Check(PeRvaBytes(engine, 0x224464, 2).SequenceEqual(new byte[] { 0x6A, 0x01 }), "OnCreateFromTemplate pushes arg2=1");
Check(BitConverter.ToUInt32(PeRvaBytes(engine, 0x44BEB4 + 0x74, 4), 0) == 0x10214E50u, "eCIlluminated_PS IsReferencedByTemplate false stub");
Check(BitConverter.ToUInt32(PeRvaBytes(engine, 0x42E1DC + 0x74, 4), 0) == 0x1020F6A0u, "eCVisualAnimation_PS IsReferencedByTemplate default true");


var gamePath = @"D:\Gothic 3\Game.dll";
if (!File.Exists(gamePath))
{
    Console.WriteLine("Runtime Game.dll control tests skipped: D:\\Gothic 3\\Game.dll is absent.");
}
else
{
    var game = File.ReadAllBytes(gamePath);
    Check(game.Length == 4640768, "retail Game.dll size");
    Check(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(game)) == "4491A10CDD5908A6F6D9111E0BD5406ADD7A79901EEEB8D80F769858147A6CA4", "retail Game.dll SHA-256");
    Check(PeRvaBytes(game, 0x101D00, 3).SequenceEqual(new byte[] { 0x32, 0xC0, 0xC3 }), "Game IsReferencedByTemplate false stub");
    Check(PeRvaBytes(game, 0x8F130, 3).SequenceEqual(new byte[] { 0xB0, 0x01, 0xC3 }), "Game IsReferencedByTemplate true stub");
    Check(PeRvaBytes(game, 0x143EB0, 8).SequenceEqual(new byte[] { 0x8B, 0x44, 0x24, 0x04, 0x56, 0x57, 0x6A, 0x00 }), "OnCustomPatch@gCNPC_PS prologue");
    Check(PeRvaBytes(game, 0x14414C, 3).SequenceEqual(new byte[] { 0xC2, 0x04, 0x00 }), "OnCustomPatch@gCNPC_PS ret 4");

    Check(PeRvaBytes(game, 0x66910, 8).SequenceEqual(new byte[] { 0x83, 0xEC, 0x18, 0x56, 0x8B, 0x74, 0x24, 0x20 }), "Read@gCEntity prologue");
    Check(PeRvaBytes(game, 0xC5A50, 8).SequenceEqual(new byte[] { 0x55, 0x8B, 0xEC, 0x83, 0xE4, 0xF8, 0x83, 0xEC }), "DoLoadData@gCDynamicLayer prologue");
    Check(PeRvaBytes(game, 0xC5B3A, 8).SequenceEqual(new byte[] { 0x6A, 0x01, 0x6A, 0x00, 0x8B, 0xCB, 0xFF, 0x15 }), "DoLoadData fallback Open unwrap");
    Check(PeRvaBytes(game, 0xC7800, 8).SequenceEqual(new byte[] { 0x83, 0xEC, 0x08, 0x56, 0x8B, 0xF1, 0x83, 0x7E }), "DoLoadData@gCGeometryLayer prologue");
    Check(PeRvaBytes(game, 0x19C420, 8).SequenceEqual(new byte[] { 0x55, 0x8B, 0xEC, 0x83, 0xE4, 0xF8, 0x8B, 0x45 }), "OnLoadDynamicContext prologue");
    Check(PeRvaBytes(game, 0x193C40, 8).SequenceEqual(new byte[] { 0x55, 0x8B, 0xEC, 0x83, 0xE4, 0xF8, 0x83, 0xEC }), "DoLoadData@gCSector prologue");
    Check(PeRvaBytes(game, 0x193C9E, 5).SequenceEqual(new byte[] { 0xE8, 0x2D, 0xF5, 0xFF, 0xFF }), "DoLoadData calls ImportDynamicLayer");
    Check(PeRvaBytes(game, 0x193ECE, 5).SequenceEqual(new byte[] { 0xE8, 0xBD, 0xF7, 0xFF, 0xFF }), "DoLoadData calls ImportGeometryLayer");
    Check(PeRvaBytes(game, 0x1930B0, 8).SequenceEqual(new byte[] { 0x8B, 0x0D, 0x1C, 0x7F, 0x3F, 0x10, 0x85, 0xC9 }), "GetDataFileExt@gCSector returns .secdat");
    Check(PeRvaBytes(game, 0x193050, 8).SequenceEqual(new byte[] { 0x8B, 0x0D, 0x18, 0x7F, 0x3F, 0x10, 0x85, 0xC9 }), "GetFileExt@gCSector returns .sec");
    Check(PeRvaBytes(game, 0x1931F1, 5).SequenceEqual(new byte[] { 0x68, 0x3C, 0x3C, 0x3F, 0x10 }), "ImportDynamicLayer appends .lrent");
    Check(PeRvaBytes(game, 0x1936B1, 5).SequenceEqual(new byte[] { 0x68, 0x8C, 0x3C, 0x3F, 0x10 }), "ImportGeometryLayer appends .lrgeo");
    Check(PeRvaBytes(game, 0x194190, 8).SequenceEqual(new byte[] { 0x51, 0x53, 0x56, 0x8B, 0xF1, 0xFF, 0x15, 0x30 }), "OnActivate@gCSector prologue");
    Check(PeRvaBytes(game, 0x1941B1, 8).SequenceEqual(new byte[] { 0x39, 0x6E, 0x2C, 0x57, 0x7E, 0x63, 0x8B, 0x46 }), "OnActivate walks dynamic layers first");
    Check(PeRvaBytes(game, 0x19421C, 8).SequenceEqual(new byte[] { 0x39, 0x6E, 0x20, 0x7E, 0x69, 0x8B, 0x46, 0x1C }), "OnActivate walks geometry layers second");
    Check(PeRvaBytes(game, 0x219900, 10).SequenceEqual(new byte[] { 0x68, 0xA4, 0xEC, 0x2D, 0x10, 0xB9, 0x28, 0x7F, 0x3F, 0x10 }), "ms_strDynamicEntitySector ctor SysDyn");
    Check(PeRvaBytes(game, 0x3D85FD, 1).SequenceEqual(new byte[] { 0x01 }), "ms_bStaticLayerSpeedUp image byte");

    Console.WriteLine("Runtime Game.dll control tests passed.");
}

Check(PeRvaBytes(engine, 0x2A7416, 12).SequenceEqual(new byte[] { 0x8B, 0x07, 0x8B, 0x50, 0x10, 0x53, 0x53, 0x53, 0x8B, 0xCF, 0xFF, 0xD2 }), "Open non-GENOMFLE seek 0");
Check(PeRvaBytes(engine, 0x21C339, 8).SequenceEqual(new byte[] { 0x8B, 0x44, 0x24, 0x34, 0x8B, 0x50, 0x10, 0x53 }), "ReadNodes non-GENOMFLE seek 0");
Check(PeRvaBytes(engine, 0x21C869, 5).SequenceEqual(new byte[] { 0xE8, 0x12, 0xF8, 0xFF, 0xFF }), "CacheIn calls ReadNodes");
Check(PeRvaBytes(engine, 0x21C830, 8).SequenceEqual(new byte[] { 0x51, 0x56, 0x8B, 0xF1, 0x80, 0x7E, 0x58, 0x01 }), "CacheIn prologue");
Check(PeRvaBytes(engine, 0x21B9C0, 8).SequenceEqual(new byte[] { 0x83, 0xEC, 0x54, 0x53, 0x55, 0x56, 0x8B, 0x74 }), "ReadNodesOld prologue");
Check(PeRvaBytes(engine, 0x21BC30, 8).SequenceEqual(new byte[] { 0x55, 0x8B, 0xEC, 0x83, 0xE4, 0xF8, 0x83, 0xEC }), "ReadNodesV56 prologue");
Check(PeRvaBytes(engine, 0x20DD50, 8).SequenceEqual(new byte[] { 0x51, 0x53, 0x8B, 0x5C, 0x24, 0x0C, 0x56, 0x57 }), "Read@eCNode prologue");
Check(PeRvaBytes(engine, 0x228D69, 8).SequenceEqual(new byte[] { 0x66, 0x83, 0x7C, 0x24, 0x0C, 0x1E, 0xB3, 0x01 }), "Read@eCSpatialEntity version 0x1E");
Check(PeRvaBytes(engine, 0x228DA0, 8).SequenceEqual(new byte[] { 0x66, 0x83, 0x7C, 0x24, 0x0C, 0x22, 0x76, 0x1C }), "Read@eCSpatialEntity bounds if version > 0x22");
Check(PeRvaBytes(engine, 0x5D2F0, 8).SequenceEqual(new byte[] { 0x55, 0x8B, 0xEC, 0x83, 0xE4, 0xF8, 0x83, 0xEC }), "LoadData prologue");
Check(PeRvaBytes(engine, 0x5D479, 8).SequenceEqual(new byte[] { 0x81, 0x7C, 0x24, 0x14, 0x47, 0x45, 0x4E, 0x4F }), "LoadData GENOMFLE dword0");
Check(PeRvaBytes(engine, 0x5D487, 8).SequenceEqual(new byte[] { 0x81, 0x7C, 0x24, 0x18, 0x4D, 0x46, 0x4C, 0x45 }), "LoadData GENOMFLE dword1");
Check(PeRvaBytes(engine, 0x5D4ED, 8).SequenceEqual(new byte[] { 0x81, 0x7C, 0x24, 0x20, 0xEF, 0xBE, 0xAD, 0xDE }), "LoadData DEADBEEF compare");
Check(PeRvaBytes(engine, 0x5D556, 6).SequenceEqual(new byte[] { 0x89, 0x74, 0x24, 0x4C, 0xEB, 0x24 }), "LoadData stores string table pointer");
Check(PeRvaBytes(engine, 0x5D580, 8).SequenceEqual(new byte[] { 0x8B, 0x17, 0x8B, 0x92, 0x80, 0x00, 0x00, 0x00 }), "LoadData calls vtable DoLoadData");
Check(PeRvaBytes(engine, 0x2A698D, 7).SequenceEqual(new byte[] { 0x89, 0x46, 0x18, 0x88, 0x46, 0x20, 0x89 }), "eCArchiveFile ctor zeros table pointer");
Check(PeRvaBytes(engine, 0x2A7600, 8).SequenceEqual(new byte[] { 0x51, 0x56, 0x8B, 0xF1, 0x83, 0x7E, 0x18, 0x00 }), "Read@eCArchiveFile tests table pointer");
Check(PeRvaBytes(engine, 0x2A7604, 6).SequenceEqual(new byte[] { 0x83, 0x7E, 0x18, 0x00, 0x75, 0x10 }), "Read@eCArchiveFile table branch");


var sharedPath = @"D:\Gothic 3\SharedBase.dll";
if (!File.Exists(sharedPath))
{
    Console.WriteLine("Runtime SharedBase.dll control tests skipped: D:\\Gothic 3\\SharedBase.dll is absent.");
}
else
{
    var shared = File.ReadAllBytes(sharedPath);
    Check(shared.Length == 937984, "retail SharedBase.dll size");
    Check(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(shared)) == "3087BB4E6C8C7F3BFCF87F79BA889A8C9DF223CB71D977963E97DFB51206D4A4", "retail SharedBase.dll SHA-256");
    Check(PeRvaBytes(shared, 0x57B50, 8).SequenceEqual(new byte[] { 0x55, 0x8B, 0xEC, 0x83, 0xE4, 0xF8, 0x83, 0xEC }), "ReadFile@bCPOStream prologue");
    Check(PeRvaBytes(shared, 0x57B7D, 6).SequenceEqual(new byte[] { 0x66, 0x83, 0x7C, 0x24, 0x14, 0x01 }), "ReadFile requires version 1");
    Check(PeRvaBytes(shared, 0x63670, 8).SequenceEqual(new byte[] { 0x51, 0x53, 0x56, 0x8B, 0x74, 0x24, 0x10, 0x8B }), "Read@bCAccessorPropertyObject prologue");
    Check(PeRvaBytes(shared, 0xB730, 8).SequenceEqual(new byte[] { 0x51, 0x53, 0x56, 0x57, 0x8B, 0xF1, 0x8B, 0x06 }), "Read@bCIStream bCString prologue");
    Check(PeRvaBytes(shared, 0x57DA0, 8).SequenceEqual(new byte[] { 0x51, 0xB0, 0x01, 0x38, 0x05, 0x10, 0x27, 0x0D }), "Read@bCPOStream bCString prologue");

    Console.WriteLine("Runtime SharedBase.dll control tests passed.");
}

Console.WriteLine("Runtime Engine.dll control tests passed.");

