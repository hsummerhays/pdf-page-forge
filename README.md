# PDFPageForge

**Assemble. Arrange. Combine.**

*Your documents. Your order. Your computer.*

PDFPageForge is a lightweight, privacy-first, open-source Windows desktop application for selecting, arranging, and combining PDF pages and images into a single PDF.

Whether you're assembling scanned documents, organizing paperwork, combining reports, or preparing attachments, PDFPageForge puts you in control of every page.

No accounts. No subscriptions. No uploads. No unnecessary complexity.

## Quick Start

1. Open PDFPageForge.
2. Add or drag and drop PDF documents and image files.
3. Check the pages you want to include.
4. Rearrange or rotate pages as needed.
5. Click **Save as PDF** and choose a filename.

Your original documents remain unchanged.

## Screenshot

<!-- Replace this placeholder with an actual screenshot of the application window once captured, e.g.:
![PDFPageForge Main Window](docs/images/pdfpageforge-main-window.png)
-->
*Screenshot coming soon.*

## Installation

### Download from GitHub Releases (Recommended)

1. Go to the [Releases](../../releases) page.
2. Download the latest `PDFPageForge-v*-win-x64.zip` archive.
3. Extract the archive to a folder of your choice.
4. Run `PDFPageForge.exe` — no .NET runtime installation or setup wizard is required.

> **Note:** Verify the download integrity using the accompanying `.sha256` checksum file if desired.

## Privacy by Design

All document processing occurs locally on your computer.

- No internet connection required.
- No cloud processing or document uploads.
- No accounts or subscriptions.
- No telemetry or tracking.
- No modifications to original source files.

Your documents belong to you.

## Features

### Import Documents and Images

- Open multiple files using the file selection dialog.
- Drag and drop files directly from Windows File Explorer.
- Add additional files to an existing workspace.
- Supported formats:
  - PDF
  - PNG
  - JPG / JPEG
  - BMP
  - TIFF, including multi-page TIFFs.

### Individual Page Control

Every PDF page and TIFF frame is treated as an individually selectable item.

The visual workspace displays:

- Page thumbnails.
- Original filenames.
- Original page numbers.
- Current output positions.
- Page dimensions.

### Arrange Your Pages

- Check or uncheck individual pages for inclusion in the output PDF.
- Select or deselect all pages.
- Reorder pages using Move Up and Move Down controls or drag-and-drop.
- Rotate pages clockwise or counterclockwise in 90-degree increments.
- Remove pages from the workspace without deleting source files.
- Clear the workspace and start again.

### High-Fidelity PDF Assembly

- Combine selected pages into a single PDF.
- Preserve original PDF page dimensions, orientation, vector graphics, and selectable text without rasterizing existing PDF pages.
- Preserve image aspect ratios and determine page sizes using image DPI, with optional **Original**, **US Letter**, or **A4** output page sizing (automatic orientation and fit-to-page).
- Optionally reduce output file size for image-heavy or phone-scanned documents using **Quality** presets (**Original (Lossless)**, **High (200 DPI)**, **Medium (150 DPI)**, or **Compact (100 DPI)**).
- Save the assembled document under a new filename.
- Confirm before overwriting an existing file.
- Protect loaded source files from accidental overwriting.
- Write output to a temporary file before replacing the destination.
- Optionally open the generated PDF after saving.

## Keyboard Shortcuts

| Shortcut | Action |
| --- | --- |
| Ctrl+O | Add files |
| Ctrl+Shift+S | Save as PDF |
| Ctrl+A | Check all pages |
| Delete | Remove highlighted pages from the workspace |

**Highlighted vs. Checked Pages**

PDFPageForge distinguishes between highlighted rows and checked pages:

- **Highlighted rows** determine which pages are affected by workspace actions such as rotation, reordering, and removal.
- **Checked pages** determine which pages are included in the generated PDF.

## Technology Stack

- C#
- .NET 10
- Windows Presentation Foundation (WPF)
- Model-View-ViewModel (MVVM)
- Dependency injection
- xUnit automated testing

## Architecture

PDFPageForge follows a straightforward, maintainable architecture with a separation between document processing, user interface, and automated testing.

| Project | Responsibility |
| --- | --- |
| [PDFPageForge.Core](src/PDFPageForge.Core/PDFPageForge.Core.csproj) | Domain models, document import, PDF generation, and thumbnail services. |
| [PDFPageForge.App](src/PDFPageForge.App/PDFPageForge.App.csproj) | WPF views, view models, dialog services, and dependency injection. |
| [PDFPageForge.Tests](tests/PDFPageForge.Tests/PDFPageForge.Tests.csproj) | Automated xUnit tests using synthetic PDF documents and images. |

The architecture prioritizes readability, testability, and maintainability without introducing unnecessary complexity.

## Building from Source

### Prerequisites

- Windows 10 or Windows 11 (x64)
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)

### Build and Test

From the repository root:

```powershell
dotnet restore
dotnet build --configuration Release
dotnet test --configuration Release
```

### Run the Application

```powershell
dotnet run --project src/PDFPageForge.App/PDFPageForge.App.csproj
```

## Publishing a Standalone Executable

Publish a self-contained Windows x64 application that does not require .NET 10 to be installed on the target computer:

```powershell
dotnet publish src/PDFPageForge.App/PDFPageForge.App.csproj `
  --configuration Release `
  --runtime win-x64 `
  --self-contained true `
  -p:PublishSingleFile=true `
  -p:IncludeNativeLibrariesForSelfExtract=true `
  --output ./publish/win-x64
```

The executable will be generated at:

`publish/win-x64/PDFPageForge.exe`

## Design Principles

PDFPageForge is built around five principles:

- **Simplicity** — Do one thing and do it well.
- **Privacy** — Keep documents on the user's computer.
- **Control** — Let users decide exactly which pages appear and in what order.
- **Integrity** — Preserve original documents and their content.
- **Accessibility** — Keep the application free and open source.

## Contributions

Suggestions, bug reports, and pull requests are welcome.

Please use synthetic or non-sensitive documents when submitting examples or reporting issues.

## Third-Party Licenses

See [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) for information about open-source dependencies and their respective licenses.

## License

PDFPageForge is free and open-source software licensed under the [MIT License](LICENSE).

---

**PDFPageForge — Forge your PDFs, one page at a time.**