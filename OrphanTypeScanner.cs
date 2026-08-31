using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

namespace BepInExInteropPatcher;

// Il2CppInterop's unstripper can emit TypeDef rows that carry nested
// visibility flags but have no matching NestedClass row - types that claim to
// be nested without naming an enclosing type. CoreCLR resolves such a row into
// the global namespace as if it were top-level, where the generated names
// collide ("<>O", "<>c") and the chainloader dies with
// "BadImageFormatException: Duplicate type with name '<>O'".
internal static class OrphanTypeScanner
{
    // Names of the orphaned types, or an empty list if the assembly is clean.
    public static IReadOnlyList<string> Scan(byte[] image)
    {
        using var stream = new MemoryStream(image, writable: false);
        using var pe = new PEReader(stream);
        if (!pe.HasMetadata)
        {
            return Array.Empty<string>();
        }

        var metadata = pe.GetMetadataReader();
        var orphans = new List<string>();

        foreach (var handle in metadata.TypeDefinitions)
        {
            var type = metadata.GetTypeDefinition(handle);

            // Anything above Public in the mask is one of the Nested* values.
            if ((type.Attributes & TypeAttributes.VisibilityMask) <= TypeAttributes.Public ||
                !type.GetDeclaringType().IsNil)
            {
                continue;
            }

            var ns = metadata.GetString(type.Namespace);
            var name = metadata.GetString(type.Name);
            orphans.Add(string.IsNullOrEmpty(ns) ? name : $"{ns}.{name}");
        }

        return orphans;
    }
}
