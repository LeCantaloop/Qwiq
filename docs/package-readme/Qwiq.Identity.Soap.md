# Qwiq.Identity.Soap

Identity services for [Qwiq.Client.Soap](https://www.nuget.org/packages/Qwiq.Client.Soap/).

## Overview

This package gives you the `IIdentityManagementService` of [Qwiq.Identity](https://www.nuget.org/packages/Qwiq.Identity/). It has the same public API on both target frameworks. The protocol is different.

| Target framework | Protocol | Platform |
| --- | --- | --- |
| `net472` | SOAP, through the Microsoft TFS client | Windows |
| `net10.0` | REST, through [Qwiq.Identity.Rest](https://www.nuget.org/packages/Qwiq.Identity.Rest/) | Windows, Linux, macOS |

**A server without the REST API works only with the `net472` build.**

## Installation

```bash
dotnet add package Qwiq.Identity.Soap
```

## Quick Start

```csharp
using Qwiq;
using Qwiq.Credentials;
using Qwiq.Identity;
using Qwiq.Identity.Soap;

var options = new AuthenticationOptions(new Uri("https://tfs.company.com/tfs/DefaultCollection"), AuthenticationTypes.Windows);
using var store = Qwiq.Client.Soap.WorkItemStoreFactory.Default.Create(options);

var identities = store.GetIdentityManagementService();
var user = identities.ReadIdentity(IdentitySearchFactor.Alias, "username");
Console.WriteLine(user?.DisplayName ?? "Not found");
```

## Migrate to REST

Use the REST packages for the store and the identity service.

```csharp
using Qwiq.Identity.Rest;

using var store = Qwiq.Client.Rest.WorkItemStoreFactory.Default.Create(options);
var identities = store.GetIdentityManagementService();
```

## Related Packages

- **[Qwiq.Identity](https://www.nuget.org/packages/Qwiq.Identity/)**: Identity interfaces and converters
- **[Qwiq.Identity.Rest](https://www.nuget.org/packages/Qwiq.Identity.Rest/)**: Identity services for the REST client
- **[Qwiq.Client.Soap](https://www.nuget.org/packages/Qwiq.Client.Soap/)**: SOAP work item client

## Documentation

- [Repository](https://github.com/LeCantaloop/Qwiq)

## License

[MIT License](https://github.com/LeCantaloop/Qwiq/blob/develop/LICENSE)
