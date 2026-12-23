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
