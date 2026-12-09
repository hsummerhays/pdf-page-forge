# Third-Party Dependencies and Licenses

PDFPageForge uses the following open-source libraries, all verified for .NET 10 compatibility and permissive open-source licensing. All processing occurs 100% locally on your machine; none of these dependencies transmit telemetry or document data externally.

## NuGet Dependencies

| Package | Version | Purpose | License |
| --- | --- | --- | --- |
| [CommunityToolkit.Mvvm](https://github.com/CommunityToolkit/dotnet) | 8.4.2 | MVVM source generators, `ObservableObject`, and `RelayCommand` | MIT License |
| [Microsoft.Extensions.DependencyInjection](https://github.com/dotnet/runtime) | 10.0.0 | Lightweight dependency injection container | MIT License |
| [PDFsharp](https://github.com/empira/PDFsharp) | 6.2.2 | PDF import, page assembly, rotation, and image embedding | MIT License |
| [Docnet.Core](https://github.com/GowenGit/docnet) | 2.6.0 | Managed PDFium wrapper for local PDF thumbnail rendering | MIT License |
| [xUnit](https://github.com/xunit/xunit) | 2.9.3 | Automated unit and integration testing framework (test project only) | Apache-2.0 License |
| [Microsoft.NET.Test.Sdk](https://github.com/microsoft/vstest) | 17.14.1 | .NET test host and runner integration (test project only) | MIT License |

## Bundled Native Dependencies

### PDFium (via Docnet.Core)

`Docnet.Core` bundles the native **PDFium** library (`pdfium.dll`), which is included inside self-contained Windows x64 distributions. PDFium is licensed under the **BSD 3-Clause License** (along with its respective third-party components documented in `PDFium-LICENSE.txt` in binary releases):

```text
Copyright 2014 PDFium Authors. All rights reserved.

Redistribution and use in source and binary forms, with or without
modification, are permitted provided that the following conditions are
met:

   * Redistributions of source code must retain the above copyright
     notice, this list of conditions and the following disclaimer.
   * Redistributions in binary form must reproduce the above
     copyright notice, this list of conditions and the following disclaimer
     in the documentation and/or other materials provided with the
     distribution.
   * Neither the name of Google Inc. nor the names of its
     contributors may be used to endorse or promote products derived from
     this software without specific prior written permission.

THIS SOFTWARE IS PROVIDED BY THE COPYRIGHT HOLDERS AND CONTRIBUTORS
"AS IS" AND ANY EXPRESS OR IMPLIED WARRANTIES, INCLUDING, BUT NOT
LIMITED TO, THE IMPLIED WARRANTIES OF MERCHANTABILITY AND FITNESS FOR
A PARTICULAR PURPOSE ARE DISCLAIMED. IN NO EVENT SHALL THE COPYRIGHT
OWNER OR CONTRIBUTORS BE LIABLE FOR ANY DIRECT, INDIRECT, INCIDENTAL,
SPECIAL, EXEMPLARY, OR CONSEQUENTIAL DAMAGES (INCLUDING, BUT NOT
LIMITED TO, PROCUREMENT OF SUBSTITUTE GOODS OR SERVICES; LOSS OF USE,
DATA, OR PROFITS; OR BUSINESS INTERRUPTION) HOWEVER CAUSED AND ON ANY
THEORY OF LIABILITY, WHETHER IN CONTRACT, STRICT LIABILITY, OR TORT
(INCLUDING NEGLIGENCE OR OTHERWISE) ARISING IN ANY WAY OUT OF THE USE
OF THIS SOFTWARE, EVEN IF ADVISED OF THE POSSIBILITY OF SUCH DAMAGE.
```
