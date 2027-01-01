# Third-Party Licence Audit

**Audit date:** 2026-12-29  
**Scope:** all NuGet packages restored for `KiryanaPOS.sln` (direct and transitive), via `dotnet list KiryanaPOS.sln package --include-transitive --format json`, cross-checked against nuget.org registration metadata and each package's `.nuspec`/licence file.

## Zero-cost licence gate

All 93 restored packages use permissive licences that allow commercial use at no charge: **MIT (71)**, **Apache-2.0 (21)**, **BSD-3-Clause (1)**. There are no GPL/AGPL, source-available, trial, or paid packages. `Avalonia.Angle.Windows.Natives` declares its licence as a package file (`LICENSE`) and is BSD-3-Clause (ANGLE project). `xunit.abstractions` uses the legacy `licenseUrl` pointing to xUnit's Apache-2.0 licence text.

The SQLite engine bundled by `SQLitePCLRaw.lib.e_sqlite3` / `SQLitePCLRaw.bundle_e_sqlite3` is public domain; the SQLitePCLRaw wrapper packages are Apache-2.0. .NET 10 itself is MIT-licensed.

## Direct packages

| Package | Version | Licence | Projects using it |
|---|---|---|---|
| `Avalonia.Desktop` | 12.2.2 | MIT | Desktop |
| `Avalonia.Themes.Fluent` | 12.2.2 | MIT | Desktop |
| `CommunityToolkit.Mvvm` | 8.4.2 | MIT | Desktop |
| `Microsoft.EntityFrameworkCore.Design` | 10.0.16 | MIT | Infrastructure |
| `Microsoft.EntityFrameworkCore.Sqlite` | 10.0.16 | MIT | Infrastructure, Api, IntegrationTests |
| `Microsoft.NET.Test.Sdk` | 18.13.0 | MIT | UnitTests, IntegrationTests |
| `Serilog.AspNetCore` | 10.0.0 | Apache-2.0 | Api |
| `Serilog.Sinks.Console` | 6.1.2 | Apache-2.0 | Api |
| `Serilog.Sinks.File` | 8.0.0 | Apache-2.0 | Api |
| `Swashbuckle.AspNetCore` | 11.0.1 | MIT | Api |
| `xunit` | 2.9.3 | Apache-2.0 | UnitTests, IntegrationTests |
| `xunit.runner.visualstudio` | 3.1.5 | Apache-2.0 | UnitTests, IntegrationTests |

## Transitive packages

| Package | Version | Licence | Resolved for projects |
|---|---|---|---|
| `Avalonia` | 12.2.2 | MIT | Desktop |
| `Avalonia.Angle.Windows.Natives` | 2.1.27548.20260419 | BSD-3-Clause | Desktop |
| `Avalonia.BuildServices` | 12.0.0 | MIT | Desktop |
| `Avalonia.FreeDesktop` | 12.2.2 | MIT | Desktop |
| `Avalonia.FreeDesktop.AtSpi` | 12.2.2 | MIT | Desktop |
| `Avalonia.HarfBuzz` | 12.2.2 | MIT | Desktop |
| `Avalonia.Native` | 12.2.2 | MIT | Desktop |
| `Avalonia.Remote.Protocol` | 12.2.2 | MIT | Desktop |
| `Avalonia.Skia` | 12.2.2 | MIT | Desktop |
| `Avalonia.Win32` | 12.2.2 | MIT | Desktop |
| `Avalonia.X11` | 12.2.2 | MIT | Desktop |
| `HarfBuzzSharp` | 8.3.1.3 | MIT | Desktop |
| `HarfBuzzSharp.NativeAssets.Linux` | 8.3.1.3 | MIT | Desktop |
| `HarfBuzzSharp.NativeAssets.macOS` | 8.3.1.3 | MIT | Desktop |
| `HarfBuzzSharp.NativeAssets.WebAssembly` | 8.3.1.3 | MIT | Desktop |
| `HarfBuzzSharp.NativeAssets.Win32` | 8.3.1.3 | MIT | Desktop |
| `Humanizer.Core` | 2.14.1 | MIT | Infrastructure |
| `MicroCom.Runtime` | 0.11.7 | MIT | Desktop |
| `Microsoft.Build.Framework` | 18.0.2 | MIT | Infrastructure |
| `Microsoft.CodeAnalysis.Analyzers` | 3.11.0 | MIT | Infrastructure |
| `Microsoft.CodeAnalysis.Common` | 5.0.0 | MIT | Infrastructure |
| `Microsoft.CodeAnalysis.CSharp` | 5.0.0 | MIT | Infrastructure |
| `Microsoft.CodeAnalysis.CSharp.Workspaces` | 5.0.0 | MIT | Infrastructure |
| `Microsoft.CodeAnalysis.Workspaces.Common` | 5.0.0 | MIT | Infrastructure |
| `Microsoft.CodeAnalysis.Workspaces.MSBuild` | 5.0.0 | MIT | Infrastructure |
| `Microsoft.CodeCoverage` | 18.13.0 | MIT | UnitTests, IntegrationTests |
| `Microsoft.Data.Sqlite.Core` | 10.0.16 | MIT | Infrastructure, Api, IntegrationTests |
| `Microsoft.EntityFrameworkCore` | 10.0.16 | MIT | Infrastructure, Api, IntegrationTests |
| `Microsoft.EntityFrameworkCore.Abstractions` | 10.0.16 | MIT | Infrastructure, Api, IntegrationTests |
| `Microsoft.EntityFrameworkCore.Analyzers` | 10.0.16 | MIT | Infrastructure, Api, IntegrationTests |
| `Microsoft.EntityFrameworkCore.Relational` | 10.0.16 | MIT | Infrastructure, Api, IntegrationTests |
| `Microsoft.EntityFrameworkCore.Sqlite.Core` | 10.0.16 | MIT | Infrastructure, Api, IntegrationTests |
| `Microsoft.Extensions.ApiDescription.Server` | 10.0.0 | MIT | Api |
| `Microsoft.Extensions.Caching.Abstractions` | 10.0.16 | MIT | Infrastructure, IntegrationTests |
| `Microsoft.Extensions.Caching.Memory` | 10.0.16 | MIT | Infrastructure, IntegrationTests |
| `Microsoft.Extensions.Configuration.Abstractions` | 10.0.16 | MIT | Infrastructure, IntegrationTests |
| `Microsoft.Extensions.DependencyInjection` | 10.0.16 | MIT | Infrastructure, IntegrationTests |
| `Microsoft.Extensions.DependencyInjection.Abstractions` | 10.0.16 | MIT | Infrastructure, IntegrationTests |
| `Microsoft.Extensions.DependencyModel` | 10.0.16 | MIT | Infrastructure, Api, IntegrationTests |
| `Microsoft.Extensions.Logging` | 10.0.16 | MIT | Infrastructure, IntegrationTests |
| `Microsoft.Extensions.Logging.Abstractions` | 10.0.16 | MIT | Infrastructure, IntegrationTests |
| `Microsoft.Extensions.Options` | 10.0.16 | MIT | Infrastructure, IntegrationTests |
| `Microsoft.Extensions.Primitives` | 10.0.16 | MIT | Infrastructure, IntegrationTests |
| `Microsoft.OpenApi` | 3.11.0 | MIT | Api |
| `Microsoft.TestPlatform.ObjectModel` | 18.13.0 | MIT | UnitTests, IntegrationTests |
| `Microsoft.TestPlatform.TestHost` | 18.13.0 | MIT | UnitTests, IntegrationTests |
| `Microsoft.VisualStudio.SolutionPersistence` | 1.0.52 | MIT | Infrastructure |
| `Mono.TextTemplating` | 3.0.0 | MIT | Infrastructure |
| `Newtonsoft.Json` | 13.0.4 | MIT | Infrastructure |
| `Serilog` | 4.4.2 | Apache-2.0 | Api |
| `Serilog.Extensions.Hosting` | 10.0.0 | Apache-2.0 | Api |
| `Serilog.Extensions.Logging` | 10.0.0 | Apache-2.0 | Api |
| `Serilog.Formatting.Compact` | 3.0.0 | Apache-2.0 | Api |
| `Serilog.Settings.Configuration` | 10.0.0 | Apache-2.0 | Api |
| `Serilog.Sinks.Debug` | 3.0.0 | Apache-2.0 | Api |
| `SkiaSharp` | 3.119.4 | MIT | Desktop |
| `SkiaSharp.NativeAssets.Linux` | 3.119.4 | MIT | Desktop |
| `SkiaSharp.NativeAssets.macOS` | 3.119.4 | MIT | Desktop |
| `SkiaSharp.NativeAssets.WebAssembly` | 3.119.4 | MIT | Desktop |
| `SkiaSharp.NativeAssets.Win32` | 3.119.4 | MIT | Desktop |
| `SQLitePCLRaw.bundle_e_sqlite3` | 2.1.14 | Apache-2.0 | Infrastructure, Api, IntegrationTests |
| `SQLitePCLRaw.core` | 2.1.14 | Apache-2.0 | Infrastructure, Api, IntegrationTests |
| `SQLitePCLRaw.lib.e_sqlite3` | 2.1.14 | Apache-2.0 | Infrastructure, Api, IntegrationTests |
| `SQLitePCLRaw.provider.e_sqlite3` | 2.1.14 | Apache-2.0 | Infrastructure, Api, IntegrationTests |
| `Swashbuckle.AspNetCore.Swagger` | 11.0.1 | MIT | Api |
| `Swashbuckle.AspNetCore.SwaggerGen` | 11.0.1 | MIT | Api |
| `Swashbuckle.AspNetCore.SwaggerUI` | 11.0.1 | MIT | Api |
| `System.CodeDom` | 6.0.0 | MIT | Infrastructure |
| `System.Composition` | 9.0.0 | MIT | Infrastructure |
| `System.Composition.AttributedModel` | 9.0.0 | MIT | Infrastructure |
| `System.Composition.Convention` | 9.0.0 | MIT | Infrastructure |
| `System.Composition.Hosting` | 9.0.0 | MIT | Infrastructure |
| `System.Composition.Runtime` | 9.0.0 | MIT | Infrastructure |
| `System.Composition.TypedParts` | 9.0.0 | MIT | Infrastructure |
| `Tmds.DBus.Protocol` | 0.94.1 | MIT | Desktop |
| `xunit.abstractions` | 2.0.3 | Apache-2.0 | UnitTests, IntegrationTests |
| `xunit.analyzers` | 1.18.0 | Apache-2.0 | UnitTests, IntegrationTests |
| `xunit.assert` | 2.9.3 | Apache-2.0 | UnitTests, IntegrationTests |
| `xunit.core` | 2.9.3 | Apache-2.0 | UnitTests, IntegrationTests |
| `xunit.extensibility.core` | 2.9.3 | Apache-2.0 | UnitTests, IntegrationTests |
| `xunit.extensibility.execution` | 2.9.3 | Apache-2.0 | UnitTests, IntegrationTests |

## Bundled fonts

The desktop embeds two variable fonts from the Google Noto project for Urdu/Sindhi rendering. Both are licensed under the SIL Open Font License 1.1 (OFL-1.1), a free/open-source licence permitting commercial use and redistribution when the licence text and reserved font-name terms are preserved. Their full licence texts are bundled beside the font assets in `src/KiryanaPOS.Desktop/Assets/Fonts`.

| Asset | Version/file | Licence | Source |
|---|---|---|---|
| `NotoNastaliqUrdu-Variable.ttf` | Google Noto Nastaliq Urdu variable font | SIL OFL 1.1 | Google Noto fonts project |
| `NotoNaskhArabic-Variable.ttf` | Google Noto Naskh Arabic variable font | SIL OFL 1.1 | Google Noto fonts project |

OFL-1.1 does not impose a fee or copyleft obligation on the application; it requires the copyright/licence notice to accompany the font files and restricts using Reserved Font Names for modified versions.

## Obligations and notes

- MIT, Apache-2.0, BSD-3-Clause and SIL OFL 1.1 all permit commercial use and redistribution without licence fees. MIT/Apache/BSD require preserving copyright/licence notices in distributions; Apache-2.0 also includes a patent grant and notice requirements; OFL requires preserving the bundled font licence notices. This document is an engineering inventory, not legal advice.
- When producing an installer or self-contained publish output, include the licence texts and third-party notices supplied by these packages. A generated `THIRD-PARTY-NOTICES` file should be added to the packaging step in a later milestone.
- The build does not use Avalonia Plus/Pro/Enterprise, commercial UI controls, paid SDKs, paid APIs, cloud hosting or mandatory subscriptions. VS Code extension recommendation is limited to `AvaloniaTeam.vscode-avalonia`; C# Dev Kit was intentionally removed from recommendations.
- NuGet package versions are centrally pinned in `Directory.Packages.props`; any new package must pass this licence gate before being merged (MIT/Apache-2.0/BSD-style permissive licences only, or explicit owner approval with documented cost if a requirement genuinely needs a paid tool).
- Development tools not redistributed with the app: .NET SDK (`10.0.401`, MIT), `dotnet-ef` (`10.0.16`, MIT), Git (GPLv2, used only as a development tool and not linked or distributed with the application), and Visual Studio Code (proprietary free IDE, optional; the Avalonia extension is MIT).
