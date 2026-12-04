# MAUI Windows: Button.ImageSource from a stream or file scales up to fill the Button

On Windows, `ButtonExtensions.UpdateImageSource` caps a Button picture at its natural size only inside `BitmapImage.ImageOpened`. Stream, URI and local-file sources are already decoded with `SetSourceAsync` when the handler subscribes, so the event never reaches it and `MaxHeight` stays `Infinity`. A 32 px picture then stretches to the Button's width. This repro runs on Windows only.

## Reproduce locally (Windows x64)

Prerequisites: PowerShell 7 (`pwsh`), .NET SDK 11.0.100 (`global.json`) and the MAUI Windows workload (`dotnet workload install maui-windows`).

```powershell
./eng/repro.ps1 -Leg bug       # the bug
./eng/repro.ps1 -Leg control   # the control
./eng/repro.ps1 -Leg fix       # the fix, applied from user code
```

`repro.ps1` skips the publish when `out/app-<Configuration>` already holds the exe; delete `out/` after editing the app.

## Observed vs expected

A 32x32 PNG in a `VerticalStackLayout` with `WidthRequest="300"`. A subject counts as scaled up when it renders wider than 32 DIPs (its natural width is 32 / `RasterizationScale` DIPs, so 32 bounds it at any display scale):

| Subject | Observed on `bug` | Expected |
| --- | --- | --- |
| `Button` with `ImageSource.FromStream` | picture about as wide as the Button, `MaxHeight` = `Infinity` | natural size |
| `Button` with `ImageSource.FromFile` (absolute path) | same | natural size |
| `Button` with `ImageSource.FromFile("packaged_square.png")` (app resource) | natural size, `MaxHeight` finite | natural size |
| `Image` with `ImageSource.FromStream` | natural size | natural size |

## Versions

- Microsoft.Maui.Controls 11.0.10, `net11.0-windows10.0.19041.0`, unpackaged, self-contained, CoreCLR
- .NET SDK 11.0.100 (`global.json`)
- The resolved Windows App SDK and runner OS are written to `results/*/versions.txt` and the job summary (runner `windows-2025`)

## Legs

`.github/workflows/repro.yml` runs each leg in Debug and Release. The app tests itself at startup: it shows the subjects, waits until the WinUI `Image` holds a decoded `BitmapSource`, reads that image's `ActualWidth` and `MaxHeight` (for a Button, the `Image` inside it), writes `results.json` and exits. `eng/assert-results.ps1` compares it with `eng/expected.json`. A missing `results.json`, an app error, a subject without a decoded bitmap or without a rendered size fails the leg, so nothing passes vacuously. The job summary has a table of expected vs observed and the measured sizes.

| Leg | What changes | Expected |
| --- | --- | --- |
| `bug` | `Button` with a stream, a file and a packaged-resource picture | stream and file scaled up, `MaxHeight` infinite; packaged and `Image` unaffected |
| `control` | `Button` with a packaged-resource picture (`ms-appx`, which WinUI decodes itself and so raises `ImageOpened`), plus `Image` views with the stream and file sources (the path fixed for `Image` in dotnet/maui#39343) | natural size, `MaxHeight` finite for the Button |
| `fix` | user code sets the inner image's `MaxHeight` to `PixelHeight / RasterizationScale` once the bitmap is decoded | natural size, `MaxHeight` finite |

The control keeps the Button and changes only the source: a relative file name loads through `ms-appx:///`, which WinUI decodes itself. This is expected from the source and unconfirmed until the first CI run. Each job is green only when its leg matches, so the workflow is green only when the bug leg shows the bug and the control and fix legs are clean.

CI: (run link added after the first run)

Upstream issue: (to be filed)

## Root cause and recommended fix

Root cause: `src/Core/src/Platform/Windows/ButtonExtensions.cs` (`UpdateImageSource`) sets `MaxHeight` only in `OnImageOpened`, in 11.0.10 and on main. `StreamImageSourceService`, `UriImageSourceService` and `FileImageSourceService` (local path) decode with `SetSourceAsync`, which never raises it. `ImageHandler.Windows.cs` says so in a comment and was fixed for `Image` in dotnet/maui#39343. The Button's image is `Stretch.Uniform` with `Stretch` alignment (`MauiButton.cs`), so nothing else caps it.

Recommended fix: apply the #39343 pattern. After `nativeImage.Source` is set, if it is a `BitmapSource` with `PixelHeight > 0`, set `MaxHeight = GetImageSourceSize(platformButton).Height` at once; reset `MaxHeight` to `Infinity` for each new source. `SliderExtensions` has the same `ImageOpened`-only pattern for the thumb image.
