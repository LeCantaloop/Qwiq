# Qwiq.Client.Soap

Client for Team Foundation Server on-premises, and for existing code that uses the `Qwiq.Client.Soap` API.

## Overview

The package has the same public API on both target frameworks. The protocol is different.

| Target framework | Protocol | Platform |
| --- | --- | --- |
| `net472` | SOAP, through the Microsoft TFS client | Windows |
| `net10.0` | REST, through [Qwiq.Client.Rest](https://www.nuget.org/packages/Qwiq.Client.Rest/) | Windows, Linux, macOS |

Microsoft publishes the TFS SOAP client only for .NET Framework, and it does not run on modern .NET. The `net10.0` build lets you move an application to .NET 10 before you change its code.

**A server without the REST API works only with the `net472` build.**

This package is in maintenance mode and only receives bug fixes. Use [Qwiq.Client.Rest](https://www.nuget.org/packages/Qwiq.Client.Rest/) in new applications.

## Installation

```bash
dotnet add package Qwiq.Client.Soap
```

## Quick Start

```csharp
using Qwiq;
using Qwiq.Credentials;
using WorkItemStoreFactory = Qwiq.Client.Soap.WorkItemStoreFactory;

var uri = new Uri("http://tfs.contoso.com:8080/tfs/DefaultCollection");
var options = new AuthenticationOptions(uri, AuthenticationTypes.Windows);

IWorkItemStore store = WorkItemStoreFactory.Default.Create(options);

var workItem = store.Query(1);
```

## Differences on `net10.0`

- The server evaluates the work item rules. `Validate()` and `IsValid()` send a request.
- When you read a field that depends on a changed field, the client asks the server for its new value. If the rules reject the change, the field keeps its old value. Call `ApplyRules()` to get all values that the rules set.
- The REST API does not give link type IDs. Only the `Hierarchy`, `Dependency`, and `Related` link types keep their IDs. For all other types, which include `Duplicate` and `TestedBy`, `WorkItemLinkTypeEnd.Id`, `WorkItemLinkInfo.Id`, and `LinkTypeId()` throw `NotSupportedException`. Use `ImmutableName` to compare link types.

## Migrate to Qwiq.Client.Rest

Both clients implement `IWorkItemStore`, so change only the factory.

```csharp
// Before
using WorkItemStoreFactory = Qwiq.Client.Soap.WorkItemStoreFactory;

// After
using WorkItemStoreFactory = Qwiq.Client.Rest.WorkItemStoreFactory;
```

## Related Packages

- **Qwiq.Core**: Core interfaces
- **Qwiq.Client.Rest**: REST client, recommended for new applications
- **Qwiq.Identity.Soap**: Identity services for this client

## Documentation

- [GitHub Repository](https://github.com/LeCantaloop/Qwiq)

## License

MIT License - see [LICENSE](https://github.com/LeCantaloop/Qwiq/blob/develop/LICENSE) for details.
