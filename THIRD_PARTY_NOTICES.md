# IoTMate third-party notices

This file is the release checklist for the IoTMate desktop client. It covers the AtomUI and Avalonia UI dependency graph resolved for `net10.0` on 2026-12-25. The client uses C# composition with AtomUI on Avalonia. No additional desktop UI framework or Windows-only control layer is part of the client.

Before a release, regenerate the resolved package list with:

```text
dotnet list src/IoTMate.Client/IoTMate.Client.csproj package --include-transitive
```

The release package must include this notice and the license files required by the packages below. Package licenses are read from the restored `.nuspec` or package license file. A package update requires a fresh review of the package license, repository commit, native assets and Native AOT behavior.

## Direct UI packages

| Package | Version | License | Source and release obligation |
|---|---:|---|---|
| `AtomUI.Desktop.Controls.Themes.AntDesign` | 6.3.1 | LGPL-3.0 | [AtomUI repository](https://github.com/AtomUI/AtomUI), package `LICENSE` must accompany the release. The linked application must preserve the LGPL notice and relinkability terms. |
| `AtomUI.Fonts.AlibabaSans` | 6.3.2 | Package LGPL-3.0 plus embedded font provenance notice | [AtomUI.Fonts repository](https://github.com/AtomUI/AtomUI.Fonts), package `LICENSE`, `PACKAGE-LICENSE.txt` and `FONT-NOTICE.txt` must be reviewed and included when the font assets are distributed. The package records Alibaba Sans provenance and does not grant extra rights beyond its source notices. |

## Resolved AtomUI and Avalonia graph

The following packages were resolved transitively by the two direct packages. AtomUI packages use the AtomUI package license. Avalonia packages use the Avalonia project license. Native and rendering packages retain their own license notices.

| Package family | Resolved versions | License review |
|---|---|---|
| `AtomUI.Controls`, `AtomUI.Controls.Shared`, `AtomUI.Controls.Themes.AntDesign`, `AtomUI.Core`, `AtomUI.DesignLanguages.AntDesign`, `AtomUI.Desktop.Controls`, `AtomUI.Fonts.Shared`, `AtomUI.Icons.AntDesign`, `AtomUI.Localization`, `AtomUI.Native` | 6.3.1, `AtomUI.Fonts.Shared` 1.0.0 | LGPL-3.0 package license. Preserve the package license and AtomUI attribution. |
| `Avalonia`, `Avalonia.Desktop`, `Avalonia.FreeDesktop`, `Avalonia.FreeDesktop.AtSpi`, `Avalonia.HarfBuzz`, `Avalonia.Native`, `Avalonia.Remote.Protocol`, `Avalonia.Skia`, `Avalonia.Wayland`, `Avalonia.Win32`, `Avalonia.X11` | 12.2.0 | MIT. Preserve Avalonia copyright and license text. |
| `Avalonia.BuildServices` | 12.0.0 | MIT. Used by the Avalonia build/runtime graph. |
| `Avalonia.Angle.Windows.Natives` | 2.1.27548.20260419 | Review the package notice and native redistribution terms before Windows release. |

## Other resolved runtime dependencies

These packages are included by the resolved Avalonia/AtomUI graph and must remain in the generated release inventory. Their exact notices should be copied from the resolved package versions during packaging.

```text
DynamicData 9.4.31                 MIT
ExCSS 4.3.1                        package license review required
HarfBuzzSharp 8.3.1.3             MIT/native notice review
HarfBuzzSharp.NativeAssets.*       8.3.1.3, native notice review
MicroCom.Runtime 0.11.7            MIT
NWayland 0.11.0                    package license review required
ReactiveUI 23.2.28                 MIT
ReactiveUI.Avalonia 12.0.3         MIT
ShimSkiaSharp 5.2.1                package license review required
SkiaSharp 3.119.4                  MIT
SkiaSharp.NativeAssets.*            3.119.4, native notice review
SkiaSharp.QrCode 0.12.0            package license review required
Splat, Splat.Builder, Splat.Core,
Splat.Logging 19.4.1               MIT/package notice review
Svg.Controls.Avalonia 12.0.0.15    package license review required
Svg.Custom, Svg.Model,
Svg.SceneGraph 5.2.1               package license review required
System.Reactive 6.1.0              MIT
Tmds.DBus.Protocol 0.94.1          MIT
```

## Portal knowledge dependencies

The Portal now references SonnetDB.Core for the reviewed knowledge stream and domain-aware RAG. This is a server-side dependency and is separate from the desktop UI graph.

| Package | Version | License | AOT and release review |
|---|---:|---|---|
| SonnetDB.Core | 5.3.0 | MIT | Used by IoTMate.Portal for RagIngestionWriter and RagGenerationSearch. Portal Windows Native AOT publish passed for the current graph. |
| SonnetDB.Protocol | 5.3.0 | MIT | Transitive dependency of SonnetDB.Core. Preserve the SonnetDB attribution and review the resolved graph before a release update. |
| System.IO.Hashing | 10.0.14 | MIT | Transitive dependency. Keep the package license with the server release inventory. |
| System.Numerics.Tensors | 10.0.14 | MIT | Transitive dependency. Keep the package license with the server release inventory. |

The exact transitive package inventory must be regenerated from the restored Portal project before a production release. The current feature uses a single pinned SonnetDB.Core version and does not add a second vector database.

## Release gate

- Keep the complete package license files with the published client.
- Keep the AtomUI LGPL-3.0 notice visible in the release archive.
- Keep the Alibaba Sans font notice with the distributed font assets.
- Record the package graph, package hashes, native assets and target RID in the release manifest.
- Do not claim a license review for a package whose version or native asset set changed after this inventory.
