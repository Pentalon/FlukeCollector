# Third-party notices

FlukeCollector itself is released under the MIT License, see `LICENSE` (`LICENSE.txt` in the download).

The source code in this repository contains no third-party code. The program uses the components listed below,
and the downloadable program (`FlukeCollector.exe`, a self-contained single file) contains them in binary form.
Every component stays under its own license. The license texts are in the folder `licenses`.

| Component | Version | License | Text |
|---|---|---|---|
| .NET runtime (Microsoft.NETCore.App, win-x86) | 10.0.15 | Microsoft .NET Library License for the runtime as embedded in the exe, see below; source code: MIT | `licenses/dotnet-runtime-LICENSE.txt`, `licenses/dotnet-runtime-THIRD-PARTY-NOTICES.txt` |
| Windows Forms (Microsoft.WindowsDesktop.App) | 10.0.15 | MIT | `licenses/dotnet-winforms-LICENSE.txt`, `licenses/dotnet-winforms-THIRD-PARTY-NOTICES.txt` |
| ScottPlot, ScottPlot.WinForms | 5.1.59 | MIT | `licenses/ScottPlot-LICENSE.txt` |
| SkiaSharp, SkiaSharp.HarfBuzz, SkiaSharp.Views.WindowsForms, SkiaSharp.Views.Desktop.Common | 3.119.0 | MIT | `licenses/SkiaSharp-LICENSE.txt` |
| HarfBuzzSharp | 8.3.1.1 | MIT | `licenses/SkiaSharp-LICENSE.txt` (same project) |
| Skia, HarfBuzz and the other libraries built into `libSkiaSharp.dll` and `libHarfBuzzSharp.dll` | as built into the packages above | BSD 3-Clause (Skia), "Old MIT" (HarfBuzz) and others | `licenses/SkiaSharp-External-Dependency-Info.txt` |
| OpenTK, OpenTK.GLControl | 3.1.0 | MIT (Open Toolkit library license) | `licenses/OpenTK-License.txt` |

The versions are those found in `FlukeCollector.exe` 1.5.0. OpenTK comes with SkiaSharp.Views.WindowsForms;
FlukeCollector does not use it itself.

## .NET runtime in the exe

The exe is published self-contained as a single file, so it carries the .NET runtime with it.
According to Microsoft's license information for .NET on Windows
(<https://github.com/dotnet/core/blob/main/license-information-windows.md>), the .NET runtime inside a program
published as a single file is provided under the Microsoft .NET Library License
(<https://dotnet.microsoft.com/en/dotnet_library_license.htm>). All other files of .NET are under the MIT license.

The MIT license of FlukeCollector therefore does not cover these Microsoft binaries. They may be passed on as part
of the program, not on their own, and only under terms that protect them at least as much as the
Microsoft .NET Library License.

## Trademarks

Fluke is a trademark of Fluke Corporation. Microsoft, Windows and .NET are trademarks of the Microsoft group of
companies. FlukeCollector is an independent project and is not affiliated with, endorsed by or supported by any of them.
