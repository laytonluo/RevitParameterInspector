# Revit Version Support

## Supported versions

| Revit Version | Target Framework | How to select it |
|---|---|---|
| 2022 | `net48` | `-p:RevitVersion=2022` (output in `bin/revit2022/`) |
| 2024 | `net48` | default for this TFM |
| 2025 | `net8.0-windows` | default for this TFM |
| 2026 | `net8.0-windows` | `-p:RevitVersion=2026` |

See [build-guide.md](build-guide.md) for the exact build commands and how `RevitInstallDir`
resolution works. Revit 2023 shares 2022's 32-bit `ElementId` API and `net48`, so it should
build the same way, but it is not a supported/tested target.

## Why the split

- **Revit 2022 and 2024** both run on .NET Framework 4.8, so both use the `net48` target - the
  only difference is which `RevitAPI.dll` the build compiles against, selected with
  `-p:RevitVersion`. The 2022 build writes to its own `bin/revit2022/` tree so it never
  overwrites the 2024 output (both are `net48`).
- **Revit 2024** introduced 64-bit `ElementId` support: `ElementId.IntegerValue` (`int`)
  became obsolete in favor of `ElementId.Value` (`long`), and `new ElementId(long)` was added.
  Revit 2022/2023 only have `IntegerValue` and `new ElementId(int)`, so id reads/writes are
  branched in `RevitCompatibility` (`REVIT2024_OR_GREATER` -> `Value`, otherwise
  `IntegerValue`). `Core` models store ids as `long` everywhere regardless.
- **Revit 2025** moved the Revit API itself onto .NET 8, so 2025+ add-ins must be built as
  `net8.0-windows`, not `net48`. 2022/2024 remain on `net48`/.NET Framework.
- **Revit 2026** also targets `net8.0-windows`; the `RevitVersion` MSBuild property
  distinguishes it from 2025 for the handful of cases where API behavior differs between the
  two.

## Where version differences live

All Revit-version-specific code should go in
`src/RevitParameterInspector.Revit/Compatibility/RevitCompatibility.cs`, gated by the
`REVIT2022` / `REVIT2024` / `REVIT2025` / `REVIT2026` / `REVIT2024_OR_GREATER` /
`REVIT2025_OR_GREATER` define constants the `.csproj` sets based on the resolved version (see
build-guide.md's table). Builders and readers elsewhere should call into `RevitCompatibility`
rather than `#if` on Revit version themselves, and must never touch `ElementId.Value` /
`ElementId.IntegerValue` directly - use `RevitCompatibility.GetIdValue(ElementId)` and
`RevitCompatibility.CreateElementId(long)`.

## Current verification status

The Revit 2022 build compiles cleanly against a real Revit 2022 install; running it inside
Revit 2022 is verified per release in the CHANGELOG. Contributions confirming (or fixing)
behavior on a specific version are very welcome.
