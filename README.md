# BepInEx Interop Patcher

Fixes a BepInEx IL2CPP crash: with unstripping enabled, Il2CppInterop can emit
`TypeDef` rows that carry nested visibility flags but have no matching
`NestedClass` row - types claiming to be nested without naming an enclosing
type. CoreCLR resolves those into the global namespace as if top-level, where
generated names like `<>O` collide and the chainloader dies with
`BadImageFormatException: Duplicate type with name '<>O'` before any plugin
loads. The duplication is the symptom; the orphaning is the bug. Same-name
types at different nesting levels are legal and are left alone.

## How it works

A BepInEx preloader patcher ([InteropPatcher.cs](InteropPatcher.cs)) runs
between interop DLL generation and `AssemblyPatcher` loading them - the only
point where the fix can land before the chainloader hits the crash.
[OrphanTypeScanner.cs](OrphanTypeScanner.cs) flags every `TypeDef` whose
visibility is one of the `Nested*` values while its `NestedClass` lookup comes
back empty, and only those assemblies are rewritten.

The rewrite is a plain Cecil read/write with no edits. Cecil decides nesting
from the visibility flags, so an orphaned row appears in neither
`ModuleDefinition.Types` nor any type's `NestedTypes` and is simply not
emitted on write.

Nothing is lost by dropping them: an orphaned row has no resolvable enclosing
type, so the runtime refuses to construct it either way - asking for one by
name throws `TypeLoadException ... because the format is invalid` even on an
unpatched assembly.

## Install

Build and drop `BepInEx.Interop.Patcher.dll` into `BepInEx/patchers/`. No
configuration needed.

## Build

Compiling references BepInEx's own `Mono.Cecil.dll` / `BepInEx.Core.dll` /
`BepInEx.Preloader.Core.dll` directly.

Copy [BepInExCoreDir.props.example](BepInExCoreDir.props.example) to
`BepInExCoreDir.props` and point it at your `BepInEx/core` folder, or pass
`-p:BepInExCoreDir=<path>` on the command line.
