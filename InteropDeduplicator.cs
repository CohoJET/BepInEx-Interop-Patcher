using Mono.Cecil;

namespace BepInExInteropPatcher;

// BepInEx's chainloader requires (Namespace, Name) to be unique per module,
// ignoring nesting - unlike Cecil's FullName. Il2CppInterop can emit
// generated types (e.g. "<>O") that collide on that pair and crash it.
internal static class InteropDeduplicator
{
    public static bool Deduplicate(AssemblyDefinition assembly, Action<string>? log = null)
    {
        var allTypes = AllTypes(assembly.MainModule).ToList();
        var duplicateGroups = allTypes
            .GroupBy(t => (t.Namespace, t.Name))
            .Where(g => g.Count() > 1)
            .ToList();

        if (duplicateGroups.Count == 0)
        {
            return false;
        }

        var existingNames = new HashSet<(string Namespace, string Name)>(
            allTypes.Select(t => (t.Namespace, t.Name)));

        foreach (var group in duplicateGroups)
        {
            var (ns, baseName) = group.Key;
            var label = string.IsNullOrEmpty(ns) ? baseName : $"{ns}.{baseName}";
            log?.Invoke($"  Duplicate type: '{label}' ({group.Count()} occurrences)");

            var suffix = 1;
            foreach (var type in group)
            {
                string candidateName;
                do
                {
                    candidateName = $"{baseName}_{suffix++}";
                }
                while (existingNames.Contains((ns, candidateName)));

                // IL references (e.g. `ldsfld <>O::x`) point at the
                // TypeDefinition, not a name string, so they follow the rename.
                var oldFullName = type.FullName;
                type.Name = candidateName;
                existingNames.Add((ns, candidateName));
                log?.Invoke($"    {oldFullName} -> {type.FullName}");
            }
        }

        return true;
    }

    private static IEnumerable<TypeDefinition> AllTypes(ModuleDefinition module)
    {
        var stack = new Stack<TypeDefinition>(module.Types);
        while (stack.Count > 0)
        {
            var type = stack.Pop();
            yield return type;
            foreach (var nested in type.NestedTypes)
            {
                stack.Push(nested);
            }
        }
    }
}
