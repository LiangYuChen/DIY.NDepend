# DIY.NDepend

A modern, extensible, clean-room recreation inspired by **NDepend**, built from scratch on `.NET 9` (`net9.0` with `<RollForward>Major</RollForward>`) to continuously support modern and future `.NET SDK` releases (`.NET 8`, `.NET 9`, `.NET 10`, `.NET 11+`).

> **Disclaimer**
> This repository is an independent open-source project and is **not affiliated with, endorsed by, or licensed from NDepend / CoderGears**. It contains no proprietary NDepend binaries, assemblies, license keys, or source code. All static analysis, CQLinq compilation, reporting, and visualization code is independently implemented using standard `.NET` libraries (`System.Reflection.Metadata`) and the MIT-licensed Roslyn compiler (`Microsoft.CodeAnalysis.CSharp`).

## Architecture & Continuous .NET SDK Compatibility

1. **Zero In-Process MSBuild Version Coupling**: Evaluates `.csproj`, `.sln`, and modern `.NET 9+` `.slnx` files via out-of-process `dotnet msbuild -getProperty:... -getItem:...` (supported natively from MSBuild 17.8 onward), with an XML fallback parser when offline/un-restored.
2. **Dynamic SDK & TFM Discovery**: Uses `dotnet --list-sdks` and regex pattern scoring (`SdkDiscoveryService`) instead of hardcoded framework enums, so `net10.0`, `net11.0`, `net12.0+` work seamlessly.
3. **Hybrid IL + Roslyn Analysis Engine**:
   - **`System.Reflection.Metadata` + `PEReader` + `OpCodeTable`**: Reflection-driven ECMA-335 IL & Portable/Embedded PDB decoder with `async` / iterator state-machine dependency attribution.
   - **Roslyn `CSharpSyntaxTree` (`LanguageVersion.Preview`)**: Exact logical LOC, comment percentage, source Cyclomatic Complexity, source nesting depth, `[SuppressMessage]` parsing, and Roslyn source-only fallback (including cross-project and type dependencies when target SDKs are unavailable locally).
4. **Real Roslyn CQLinq Engine**: Batch-compiles and runs **49 built-in CQLinq rules**, **10 Quality Gates**, **13 Trend Metrics**, and ad-hoc live CQLinq queries (`warnif`, `failif`, top-level `let`, `CompareContext`, `DeadTypes()`, `ToDebt()`).
5. **Self-Contained Visuals & CI Integrations**: Zero-CDN interactive HTML report (`NDependReport.html`), live `DIY.NDepend.Visual` local web app, SARIF 2.1.0, JSON, Markdown, XML, compressed `.ndsnapshot` baseline diffs, and legacy `.ndproj` import.

## Projects

- `src/DIY.NDepend.Core` — CodeModel, Tarjan SCC, PageRank, LCOM/LCOMHS, Robert C. Martin metrics, DeadCodeAnalyzer, SQALE Technical Debt, Snapshots, CompareContext, TrendStore, `.ndproj` importer.
- `src/DIY.NDepend.Analysis` — Dynamic SDK discovery, `.sln`/`.slnx`/`.csproj`/`.diydproj`/`.ndproj` loader, out-of-process MSBuild evaluator, IL/PDB decoder, Roslyn source & dependency analyzer, Cobertura/OpenCover/VS coverage XML importer.
- `src/DIY.NDepend.CQLinq` — CQLinq preprocessor, Roslyn batch & interactive compiler, 49 built-in rules, 10 Quality Gates, Trend metrics.
- `src/DIY.NDepend.Reporting` — Self-contained interactive HTML report SPA, SARIF 2.1.0, JSON, Markdown, XML.
- `src/DIY.NDepend.Console` — CLI (`analyze`, `query`, `init`, `diff`, `trends`, `powertools`, `sdks`).
- `src/DIY.NDepend.Visual` — Local interactive Web UI on `127.0.0.1` with Live CQLinq Query Editor and Source Viewer.

## Quick Start

Run commands from the repository root:

```powershell
# Build & Run Tests
dotnet build DIY.NDepend.sln
dotnet test DIY.NDepend.sln

# Analyze a solution (.slnx, .sln, .csproj, .ndproj, .diydproj, or .dll)
dotnet run --project src/DIY.NDepend.Console -- analyze path/to/Solution.slnx --build --out ./ndepend-out --save-baseline

# Run a live CQLinq query
dotnet run --project src/DIY.NDepend.Console -- query path/to/Solution.slnx "from t in JustMyCode.Types orderby t.NbLinesOfCode descending select new { t.FullName, t.NbLinesOfCode, t.NbMethods }"

# Launch Visual DIY.NDepend Web UI
dotnet run --project src/DIY.NDepend.Visual -- path/to/Solution.slnx
```

## Security Note

`DIY.NDepend.Visual` intentionally binds strictly to `127.0.0.1` (loopback only) because its `/api/query` endpoint compiles and executes arbitrary Roslyn C# / CQLinq expressions in-process. Keep it bound to localhost and do not expose it directly to untrusted networks.

## License

Licensed under the [MIT License](LICENSE).
