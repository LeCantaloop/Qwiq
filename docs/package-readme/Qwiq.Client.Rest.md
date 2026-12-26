# Qwiq.Client.Rest

Modern HTTP/JSON REST client for Azure DevOps Services and Server.

## Overview

Qwiq.Client.Rest is the recommended client implementation for modern Azure DevOps environments. It uses the Azure DevOps REST API for all operations, providing cross-platform compatibility and better performance than the legacy SOAP client.

## Key Features

- **Cross-platform**: Works on Windows, Linux, and macOS
- **Modern API**: Uses Azure DevOps REST API (HTTP/JSON)
- **Multi-targeting**: Supports .NET Framework 4.7.2, 4.8, 4.8.1, and .NET 10.0
- **Full feature support**: Same `IWorkItemStore` and `IWorkItem` features as the SOAP client

## Installation

```bash
dotnet add package Qwiq.Core
dotnet add package Qwiq.Client.Rest
```

## Quick Start

### Windows Authentication

```csharp
using Qwiq;
using Qwiq.Credentials;
using WorkItemStoreFactory = Qwiq.Client.Rest.WorkItemStoreFactory;

var uri = new Uri("https://dev.azure.com/yourorg");
var options = new AuthenticationOptions(uri, AuthenticationTypes.Windows);

IWorkItemStore store = WorkItemStoreFactory.Default.Create(options);
```

### Personal Access Token (PAT)

```csharp
var uri = new Uri("https://dev.azure.com/yourorg");
var token = Environment.GetEnvironmentVariable("AZURE_DEVOPS_PAT")
    ?? throw new InvalidOperationException("Set AZURE_DEVOPS_PAT first.");
var credentials = new Microsoft.VisualStudio.Services.Common.VssCredentials(
    new Microsoft.VisualStudio.Services.Common.VssBasicCredential(string.Empty, token));
var options = new AuthenticationOptions(uri, AuthenticationTypes.PersonalAccessToken, _ => new[] { credentials });

IWorkItemStore store = WorkItemStoreFactory.Default.Create(options);
```

### OAuth Token

```csharp
var uri = new Uri("https://dev.azure.com/yourorg");
var token = Environment.GetEnvironmentVariable("AZURE_DEVOPS_ACCESS_TOKEN")
    ?? throw new InvalidOperationException("Set AZURE_DEVOPS_ACCESS_TOKEN first.");
var credentials = new Microsoft.VisualStudio.Services.Common.VssCredentials(
    new Microsoft.VisualStudio.Services.OAuth.VssOAuthAccessTokenCredential(token));
var options = new AuthenticationOptions(uri, AuthenticationTypes.OpenAuthorization, _ => new[] { credentials });

IWorkItemStore store = WorkItemStoreFactory.Default.Create(options);
```

## Usage Examples

### Query Work Items

```csharp
var query = @"
    SELECT [System.Id], [System.Title], [System.State]
    FROM WorkItems
    WHERE [System.WorkItemType] = 'Bug'
      AND [System.State] = 'Active'
";

var workItems = store.Query(query);
foreach (var item in workItems)
{
    Console.WriteLine($"Bug {item.Id}: {item.Title}");
}
```

### Get Work Item by ID

```csharp
var workItem = store.Query(12345);
Console.WriteLine($"Title: {workItem.Title}");
Console.WriteLine($"State: {workItem.State}");
```

### Update Work Item

```csharp
var workItem = store.Query(12345);
workItem.Fields["System.State"].Value = "Resolved";
workItem.Save();
```

### Create, Validate, and Copy

```csharp
var project = store.Projects["MyProject"];
var bug = project.WorkItemTypes["Bug"].NewWorkItem();
bug.Title = "The page does not load";

foreach (var field in bug.Validate())
{
    Console.WriteLine($"{field.ReferenceName}: {field.ValidationState}");
}

if (bug.IsValid())
{
    bug.Save();
    var copy = bug.Copy();
}
```

## Differences from the SOAP Client

- The server evaluates the work item rules. `Validate()` and `IsValid()` send a request.
- When you read a field that depends on a changed field, the client asks the server for its new value. If the rules reject the change, the field keeps its old value. Call `ApplyRules()` to get all values that the rules set.
- The REST API does not give link type IDs. `LinkTypeId()` returns a hash of the name. Use `ImmutableName` to compare link types.

## Authentication Best Practices

### Secure Credential Storage

Never hardcode credentials in your application. Use secure storage:

```csharp
// Use environment variables
var pat = Environment.GetEnvironmentVariable("AZURE_DEVOPS_PAT");

// Or Azure Key Vault
var secretClient = new SecretClient(vaultUri, new DefaultAzureCredential());
var secret = await secretClient.GetSecretAsync("azure-devops-pat");
var pat = secret.Value.Value;
```

### Minimum Required Scopes

When creating a PAT, use the minimum required scopes:

- **Work Items (Read)**: For read-only operations
- **Work Items (Write)**: For creating/updating work items

## REST vs SOAP

Use Qwiq.Client.Rest when:

- ✅ Targeting Azure DevOps Services
- ✅ Need cross-platform support
- ✅ Want better performance
- ✅ Building new applications

Use Qwiq.Client.Soap when:

- Legacy TFS on-premises with SOAP-only access
- Existing applications with SOAP dependencies

## Related Packages

- **Qwiq.Core**: Core interfaces (required)
- **Qwiq.Linq**: LINQ query provider
- **Qwiq.Mapper**: Object mapping
- **Qwiq.Identity.Rest**: Identity management through the REST API

## Documentation

- [GitHub Repository](https://github.com/LeCantaloop/Qwiq)
- [Azure DevOps REST API](https://learn.microsoft.com/en-us/rest/api/azure/devops/)

## License

MIT License - see [LICENSE](https://github.com/LeCantaloop/Qwiq/blob/develop/LICENSE) for details.
