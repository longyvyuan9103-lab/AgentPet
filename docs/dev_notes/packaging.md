# Single-file self-contained packaging

## Visual Studio

Use **Build > Publish** and create a Folder profile with:

- Configuration: `Release`
- Target framework: `net8.0-windows`
- Deployment mode: `Self-contained`
- Target runtime: `win-x64`
- Produce single file: enabled

Visual Studio publish profiles vary by version. The repository script is the
reproducible path.

## Command line

From the repository root:

```powershell
pwsh scripts/package.ps1 -Version 0.1.0-alpha.2
```

The equivalent direct command is:

```powershell
dotnet publish src/SessionPaws.App/SessionPaws.App.csproj `
  -c Release `
  -r win-x64 `
  --self-contained true `
  -p:PublishSingleFile=true `
  -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:PublishTrimmed=false `
  -p:EnableCompressionInSingleFile=true `
  -p:DebugType=None `
  -p:DebugSymbols=false `
  -o artifacts/publish/win-x64
```

The generated ZIP defaults to:

```text
artifacts/package/SessionPaws-<version>-win-x64.zip
```

Its top-level directory is `SessionPaws-<version>-win-x64/`. Extract that
directory to an ordinary local folder and run `启动 SessionPaws.cmd` or
`SessionPaws.App.exe` from inside it.

It does not require a separate .NET runtime on the destination computer.

Community skins are excluded by default. Include them only after the licensing
gate is closed:

```powershell
pwsh scripts/package.ps1 -IncludeCommunitySkins
```

## Trimming warning

WPF is not a trimming-safe workload in .NET 8. `PublishTrimmed=true` can remove
XAML, reflection, resource, and serialization members that only appear at
runtime. This project therefore keeps trimming disabled.

Prefer these lower-risk size reductions:

- `EnableCompressionInSingleFile=true`.
- Exclude community skins from official builds.
- Disable debug symbols and PDB generation.
- Publish only the `win-x64` runtime identifier.
- Measure startup time and working set after each size optimization.

If trimming is attempted experimentally, run the complete packaged executable
test matrix, including XAML loading, skin selection, tray menus, settings,
single-instance activation, and log monitoring. A build without warnings is not
proof that a trimmed WPF application works.
