# Third-Party Dependencies and Licenses

PDFPageForge uses the following open-source libraries, all verified for .NET 10 compatibility and permissive open-source licensing:

| Package | Version | Purpose | License |
| --- | --- | --- | --- |
| [CommunityToolkit.Mvvm](https://github.com/CommunityToolkit/dotnet) | 8.4.2 | MVVM source generators, `ObservableObject`, and `RelayCommand` | MIT License |
| [Microsoft.Extensions.DependencyInjection](https://github.com/dotnet/runtime) | 10.0.0 | Lightweight dependency injection container | MIT License |
| [PDFsharp](https://github.com/empira/PDFsharp) | 6.2.2 | PDF import, page assembly, rotation, and image embedding | MIT License |
| [Docnet.Core](https://github.com/GowenGit/docnet) | 2.6.0 | Managed PDFium wrapper for local PDF thumbnail rendering | MIT License (bundles PDFium under BSD-3-Clause / Apache-2.0) |
| [xUnit](https://github.com/xunit/xunit) | 2.9.3 | Automated unit and integration testing framework (test project only) | Apache-2.0 License |
| [Microsoft.NET.Test.Sdk](https://github.com/microsoft/vstest) | 17.14.1 | .NET test host and runner integration (test project only) | MIT License |

All processing occurs 100% locally on your machine. None of these dependencies transmit telemetry or document data externally.
