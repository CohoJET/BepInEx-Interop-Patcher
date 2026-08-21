# BepInEx Interop Patcher

Fixes a BepInEx IL2CPP crash: with unstripping enabled, Il2CppInterop can
emit multiple generated types (e.g. `<>O`) that collide on their bare
`(Namespace, Name)` pair even when nested under different declaring types.
BepInEx's chainloader rejects this with `BadImageFormatException: Duplicate
type with name '<>O'`, crashing before any plugin loads.

## How it works

A BepInEx preloader patcher ([InteropPatcher.cs](InteropPatcher.cs)) runs
between interop DLL generation and `AssemblyPatcher` loading them - the only
point where the fix can land before the chainloader hits the crash.
[InteropDeduplicator.cs](InteropDeduplicator.cs) walks every type (including
nested), groups by `(Namespace, Name)`, and renames collisions until unique
(`<>O` -> `<>O_1`, `<>O_2`, ...). Renaming through Cecil's object model is
enough on its own - IL references follow the `TypeDefinition`, not a name.

## Install

Build and drop `BepInEx Interop Patcher.dll` into `BepInEx/patchers/`. No
configuration needed.

## Build

Compiling references BepInEx's own `Mono.Cecil.dll` / `BepInEx.Core.dll` /
`BepInEx.Preloader.Core.dll` directly.

Copy [BepInExCoreDir.props.example](BepInExCoreDir.props.example) to
`BepInExCoreDir.props` and point it at your `BepInEx/core` folder, or pass
`-p:BepInExCoreDir=<path>` on the command line.
