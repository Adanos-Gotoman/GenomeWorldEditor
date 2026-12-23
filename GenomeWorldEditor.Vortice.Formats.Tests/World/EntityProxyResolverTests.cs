using System;
using GenomeWorldEditor.Dx11.Formats.World;
using Xunit;

namespace GenomeWorldEditor.Dx11.Formats.Tests.World
{
    public sealed class EntityProxyResolverTests
    {
        private static readonly byte[] EntityGuid = Convert.FromHexString("00112233445566778899AABBCCDDEEFF");
        private static readonly byte[] TemplateGuid = Convert.FromHexString("FFEEDDCCBBAA99887766554433221100");

        [Fact]
        public void ScalarNull_IsParsedAndPreservesOriginalBytes()
        {
            byte[] raw = { 0x01, 0x00, 0x00 };

            Assert.True(EntityProxyReference.TryParseScalar(EntityProxyKind.Entity, raw, out var reference));
            Assert.NotNull(reference);
            Assert.True(reference.IsNull);
            Assert.True(reference.IsValid);
            Assert.Null(reference.GuidBytes);
            Assert.Equal(raw, reference.RawData);
        }

        [Fact]
        public void ScalarReference_PreservesGuidAndOpaqueTail()
        {
            byte[] raw = Scalar(EntityGuid, new byte[] { 0xDE, 0xAD, 0xBE, 0xEF });

            Assert.True(EntityProxyReference.TryParseScalar(EntityProxyKind.Entity, raw, out var reference));
            Assert.False(reference.IsNull);
            Assert.Equal(EntityGuid, reference.GuidBytes);
            Assert.Equal(new byte[] { 0xDE, 0xAD, 0xBE, 0xEF }, reference.OpaqueTail);
            Assert.Equal(raw, reference.RawData);
        }

        [Theory]
        [InlineData(new byte[] { 0x01, 0x00 })]
        [InlineData(new byte[] { 0x01, 0x00, 0x02 })]
        [InlineData(new byte[] { 0x02, 0x00, 0x00 })]
        [InlineData(new byte[] { 0x01, 0x00, 0x01 })]
        public void ScalarUnknownOrTruncatedLayout_IsNotDecoded(byte[] raw)
        {
            Assert.False(EntityProxyReference.TryParseScalar(EntityProxyKind.Entity, raw, out var reference));
            Assert.Null(reference);
        }

        [Fact]
        public void ArrayEmpty_IsAcceptedOnlyWithMeasuredFiveByteHeader()
        {
            byte[] raw = { 0x01, 0x00, 0x00, 0x00, 0x00 };

            Assert.True(EntityProxyArray.TryParse(EntityProxyKind.Template, raw, out var array));
            Assert.Empty(array.Items);
            Assert.Equal(raw, array.RawData);
        }

        [Fact]
        public void ArrayItems_AreParsedAsNonNullScalarReferences()
        {
            byte[] first = Scalar(TemplateGuid, new byte[4]);
            byte[] secondGuid = Convert.FromHexString("102132435465768798A9BACBDCEDFE0F");
            byte[] second = Scalar(secondGuid, new byte[4]);
            byte[] raw = new byte[5 + first.Length + second.Length];
            raw[0] = 1;
            raw[1] = 2;
            Buffer.BlockCopy(first, 0, raw, 5, first.Length);
            Buffer.BlockCopy(second, 0, raw, 5 + first.Length, second.Length);

            Assert.True(EntityProxyArray.TryParse(EntityProxyKind.Template, raw, out var array));
            Assert.Equal(2, array.Items.Length);
            Assert.Equal(TemplateGuid, array.Items[0].GuidBytes);
            Assert.Equal(secondGuid, array.Items[1].GuidBytes);
        }

        [Fact]
        public void ArrayWithMismatchedCountOrNullElement_RemainsRaw()
        {
            byte[] wrongCount = { 0x01, 0x02, 0x00, 0x00, 0x00, 0x00 };
            Assert.False(EntityProxyArray.TryParse(EntityProxyKind.Entity, wrongCount, out _));

            byte[] nullElement = new byte[28];
            nullElement[0] = 1;
            nullElement[1] = 1;
            nullElement[5] = 1;
            Assert.False(EntityProxyArray.TryParse(EntityProxyKind.Entity, nullElement, out _));
        }

        [Fact]
        public void Resolver_UsesTypeSpecificIndexes()
        {
            var resolver = new EntityProxyResolver(
                new[] { Target(EntityGuid, "Entity", "world.node") },
                new[] { Target(TemplateGuid, "Template", "template.tple") });

            var entityReference = Parse(EntityProxyKind.Entity, EntityGuid);
            var templateReference = Parse(EntityProxyKind.Template, TemplateGuid);
            var wrongTypeEntity = Parse(EntityProxyKind.Entity, TemplateGuid);
            var wrongTypeTemplate = Parse(EntityProxyKind.Template, EntityGuid);

            Assert.Equal(EntityProxyResolutionStatus.Unique, resolver.Resolve(entityReference));
            Assert.Equal("Entity", entityReference.ResolvedName);
            Assert.Equal(EntityProxyResolutionStatus.Unique, resolver.Resolve(templateReference));
            Assert.Equal("Template", templateReference.ResolvedName);
            Assert.Equal(EntityProxyResolutionStatus.Missing, resolver.Resolve(wrongTypeEntity));
            Assert.Equal(EntityProxyResolutionStatus.Missing, resolver.Resolve(wrongTypeTemplate));
        }

        [Fact]
        public void Resolver_DistinguishesMissingAmbiguousAndHelperTemplate()
        {
            var duplicateGuid = Convert.FromHexString("11111111111111111111111111111111");
            var missingGuid = Convert.FromHexString("22222222222222222222222222222222");
            var resolver = new EntityProxyResolver(
                new[]
                {
                    Target(duplicateGuid, "First", "a.node"),
                    Target(duplicateGuid, "Second", "b.node")
                },
                new[]
                {
                    Target(TemplateGuid, "Helper", "helper.tple", true)
                });

            var ambiguous = Parse(EntityProxyKind.Entity, duplicateGuid);
            var missing = Parse(EntityProxyKind.Entity, missingGuid);
            var helperOnly = Parse(EntityProxyKind.Template, TemplateGuid);

            Assert.Equal(EntityProxyResolutionStatus.Ambiguous, resolver.Resolve(ambiguous));
            Assert.Empty(ambiguous.ResolvedName);
            Assert.Empty(ambiguous.ResolvedPath);
            Assert.Equal(EntityProxyResolutionStatus.Missing, resolver.Resolve(missing));
            Assert.Equal(EntityProxyResolutionStatus.Missing, resolver.Resolve(helperOnly));
        }

        [Fact]
        public void Resolver_NullReferenceIsNotResolvedToAnArbitraryTarget()
        {
            Assert.Equal(
                EntityProxyResolutionStatus.Invalid,
                new EntityProxyResolver(null, null).Resolve(null));
        }

        private static byte[] Scalar(byte[] guid, byte[] tail)
        {
            var raw = new byte[23];
            raw[0] = 1;
            raw[1] = 0;
            raw[2] = 1;
            Buffer.BlockCopy(guid, 0, raw, 3, 16);
            Buffer.BlockCopy(tail, 0, raw, 19, 4);
            return raw;
        }

        private static EntityProxyReference Parse(EntityProxyKind kind, byte[] guid)
        {
            Assert.True(EntityProxyReference.TryParseScalar(kind, Scalar(guid, new byte[4]), out var reference));
            return reference;
        }

        private static EntityProxyResolver.Target Target(byte[] guid, string name, string path, bool helper = false)
        {
            return new EntityProxyResolver.Target
            {
                Guid = (byte[])guid.Clone(),
                Name = name,
                Path = path,
                IsHelperTemplate = helper
            };
        }
    }
}
