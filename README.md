# QWIQ

[![Build](https://github.com/LeCantaloop/Qwiq/actions/workflows/main.yml/badge.svg)](https://github.com/LeCantaloop/Qwiq/actions/workflows/main.yml)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](https://github.com/LeCantaloop/Qwiq/blob/develop/LICENSE)
[![NuGet](https://img.shields.io/nuget/v/Qwiq.Core.svg)](https://www.nuget.org/packages/Qwiq.Core/)

Qwiq lets .NET applications query and update work items in Azure DevOps and Team Foundation Server. Use WIQL directly or build queries with [Qwiq.Linq](docs/package-readme/Qwiq.Linq.md).

## Choose a client for v11

| Package | Target frameworks | Use |
| --- | --- | --- |
| [Qwiq.Client.Rest](docs/package-readme/Qwiq.Client.Rest.md) | .NET 10 and .NET Framework 4.7.2, 4.8, 4.8.1 | Azure DevOps Services or Server |
| [Qwiq.Client.Soap](docs/package-readme/Qwiq.Client.Soap.md) | .NET Framework 4.7.2 (SOAP) and .NET 10 (REST) | Legacy TFS on Windows, or existing code that uses this package |

Both clients depend on [Qwiq.Core](docs/package-readme/Qwiq.Core.md). Use [Qwiq.Mocks](docs/package-readme/Qwiq.Mocks.md) to test without a server.

## Install and query

Install the REST client from NuGet in your application directory.

```sh
dotnet add package Qwiq.Client.Rest
```

For an Azure DevOps Server collection that accepts Windows credentials, replace the example URL with your collection URL.

```csharp
using System;
using Qwiq.Client.Rest;
using Qwiq.Credentials;

var uri = new Uri("https://tfs.example.com/tfs/DefaultCollection");
var options = new AuthenticationOptions(uri, AuthenticationTypes.Windows);
using var store = WorkItemStoreFactory.Default.Create(options);
var items = store.Query(@"
    SELECT [System.Id], [System.Title]
    FROM WorkItems
    WHERE [System.WorkItemType] = 'Bug' AND [System.State] = 'Active'");

foreach (var item in items)
{
    Console.WriteLine($"{item.Id} {item.Title}");
}
```

## Debugging

Release assemblies include [embedded symbols](docs/architecture/adr-012-embedded-symbols.md). Enable Source Link in your debugger to retrieve the source files for the package commit.

## Contributing

See the [contribution guide](CONTRIBUTING.md) for build and test instructions. [Report an issue](https://github.com/LeCantaloop/Qwiq/issues) with the package version and steps to reproduce the problem.
