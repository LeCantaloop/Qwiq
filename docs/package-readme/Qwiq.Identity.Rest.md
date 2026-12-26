# Qwiq.Identity.Rest

Identity services for [Qwiq.Client.Rest](https://www.nuget.org/packages/Qwiq.Client.Rest/).

## Overview

This package gives you the `IIdentityManagementService` of [Qwiq.Identity](https://www.nuget.org/packages/Qwiq.Identity/) through the Azure DevOps REST API. It finds users and groups, and reads their memberships.

**Target Frameworks:** net472, net48, net481, net10.0

## Installation

```bash
dotnet add package Qwiq.Identity.Rest
```

## Quick Start

```csharp
using Qwiq;
using Qwiq.Credentials;
using Qwiq.Identity;
using Qwiq.Identity.Rest;

var options = new AuthenticationOptions(new Uri("https://dev.azure.com/yourorg"), AuthenticationTypes.Windows);
using var store = Qwiq.Client.Rest.WorkItemStoreFactory.Default.Create(options);

var identities = store.GetIdentityManagementService();
var user = identities.ReadIdentity(IdentitySearchFactor.MailAddress, "user@example.com");
Console.WriteLine(user?.DisplayName ?? "Not found");
```

## Behavior

- `ReadIdentity` returns `null` when no identity matches. It throws `MultipleIdentitiesFoundException` when more than one active identity matches.
- `ReadIdentities` with a search factor returns one result for each search value, in the same order. It sends one request for each value.
- `ReadIdentities` with descriptors does not return the identities that the server cannot find.

## Related Packages

- **[Qwiq.Identity](https://www.nuget.org/packages/Qwiq.Identity/)**: Identity interfaces and converters
- **[Qwiq.Client.Rest](https://www.nuget.org/packages/Qwiq.Client.Rest/)**: REST work item client

## Documentation

- [GitHub Repository](https://github.com/LeCantaloop/Qwiq)

## License

MIT License - see [LICENSE](https://github.com/LeCantaloop/Qwiq/blob/develop/LICENSE) for details.
