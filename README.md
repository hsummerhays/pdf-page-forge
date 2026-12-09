# PDFPageForge

**Assemble. Arrange. Combine.**  
*Your documents. Your order. Your computer.*

PDFPageForge is a lightweight, open-source Windows desktop application for combining selected pages from multiple PDF documents and image files into a single new PDF.

## Privacy Philosophy

All processing occurs **100% locally** on your computer. PDFPageForge does not require an internet connection, external services, accounts, telemetry, or subscriptions. Your original source files are never modified.

## Features

- **Multi-format Import:** Open or drag-and-drop PDF, PNG, JPG, JPEG, BMP, and TIFF files (including multi-page TIFFs).
- **Per-Page Control:** Every PDF page and TIFF frame is treated as an individually selectable item.
- **Visual Workspace:** View page thumbnails, original filenames, original page numbers, current output positions, and page dimensions.
- **Flexible Arrangement:**
  - Check or uncheck pages to include or exclude them from the output PDF.
  - Select All / Deselect All controls.
  - Reorder pages with **Move Up** / **Move Down** buttons or **drag-and-drop**.
  - Rotate highlighted pages clockwise or counterclockwise in 90-degree increments.
  - Remove highlighted pages or clear the workspace without touching files on disk.
- **Lossless PDF Assembly:**
  - Preserves original PDF page dimensions, orientation, vector graphics, and selectable text without rasterizing existing PDF pages.
  - Preserves image aspect ratios and calculates sensible page sizes using image DPI.
  - Writes to a temporary file before replacing the destination, confirms before overwriting existing files, and blocks overwriting any loaded source file.
  - Optionally opens the generated PDF after saving.

## Keyboard Shortcuts

| Shortcut | Action |
| --- | --- |
| `Ctrl+O` | Add files |
| `Ctrl+Shift+S` | Save as PDF |
| `Ctrl+A` | Select (check) all pages |
| `Delete` | Remove highlighted pages from workspace |

> **Note:** PDFPageForge distinguishes between **highlighted** rows (used for workspace actions such as Rotate, Move Up/Down, and Remove) and **checked** checkboxes (used to determine which pages are included in the generated PDF).

## Architecture

The solution follows a clean, maintainable MVVM architecture:

- [PDFPageForge.Core](src/PDFPageForge.Core/PDFPageForge.Core.csproj) — Domain models (`PageItem`, `SourceDocument`, `ImportResult`, `PdfExportResult`), service interfaces (`IDocumentImportService`, `IPdfExportService`, `IThumbnailService`), and implementations (`DocumentImportService`, `PdfExportService`, `ThumbnailService`).
- [PDFPageForge.App](src/PDFPageForge.App/PDFPageForge.App.csproj) — WPF views (`MainWindow`), view models (`MainWindowViewModel`, `PageItemViewModel`), dialog abstraction (`IDialogService` / `WpfDialogService`), and dependency injection setup (`App.xaml.cs`).
- [PDFPageForge.Tests](tests/PDFPageForge.Tests/PDFPageForge.Tests.csproj) — Automated xUnit tests using synthetic PDFs and images.

## Prerequisites & Building

- Windows 10 or Windows 11 (x64)
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)

Build and run tests from the repository root:

```powershell
dotnet restore
dotnet build --configuration Release
dotnet test --configuration Release
```

Run the desktop application:

```powershell
dotnet run --project src/PDFPageForge.App/PDFPageForge.App.csproj
```

## Publishing a Self-Contained Windows x64 Executable

To publish a standalone Windows x64 build that does not require .NET 10 to be pre-installed on the target machine:

```powershell
dotnet publish src/PDFPageForge.App/PDFPageForge.App.csproj `
  --configuration Release `
  --runtime win-x64 `
  --self-contained true `
  -p:PublishSingleFile=true `
  -p:IncludeNativeLibrariesForSelfExtract=true `
  --output ./publish/win-x64
```

The executable will be generated at `publish/win-x64/PDFPageForge.App.exe`.

## Third-Party Licenses

See [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) for the full list of open-source dependencies and licenses.

## License

PDFPageForge is licensed under the [MIT License](LICENSE).

---

**PDFPageForge — Forge your PDFs, one page at a time.**
