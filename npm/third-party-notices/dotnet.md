# .NET

dydo ships these parts of [.NET](https://github.com/dotnet/dotnet):

- **System.CommandLine** 2.0.2 and **System.IO.Hashing**, as assemblies in the NuGet packages that run on the
  installed .NET, and compiled into every native program;
- **the .NET 10 runtime and base libraries**, compiled into the native programs only: those in the release archives and
  in the NuGet packages for Linux and macOS;
- pieces of the base libraries that Markdig and CsToml took into their own code.

.NET builds on third-party code of its own. Its notices for that code are beside this file as
`dotnet-third-party-notices.txt`, in each NuGet package and release archive. The build copies them there
from the .NET package it ships; dydo's repository does not hold them.

This is the runtime's `LICENSE.TXT`. System.CommandLine's is the same, with a © for the (c).

The MIT License (MIT)

Copyright (c) .NET Foundation and Contributors

All rights reserved.

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
