using Qwiq.Credentials;
using Microsoft.VisualStudio.Services.Client;
using Microsoft.VisualStudio.Services.Common;
using Microsoft.VisualStudio.Services.OAuth;
using System;
using System.Collections.Generic;

namespace Qwiq
{
    /// <exclude />
    public static class IntegrationSettings
    {
        /// <exclude />
        public static Func<AuthenticationTypes, IEnumerable<VssCredentials>> Credentials { get; set; } = UnitTestCredentialsFactory;

        /// <exclude />
        public static string[] Domains { get; set; } = { "msn.com" };

        /// <exclude />
        public static Guid ProjectGuid { get; set; } = Guid.Parse("0a4c0240-1a67-45de-93db-fc1de9f54ffb");

        /// <exclude />
        public static string TenantId { get; set; } = "72F988BF-86F1-41AF-91AB-2D7CD011DB47";

        private static readonly Uri Uri = new Uri("https://qwiq-sandbox.visualstudio.com/");

        /// <exclude />
        public static AuthenticationOptions AuthenticationOptions { get; } = new AuthenticationOptions(Uri, AuthenticationTypes.Windows, Credentials);

        /// <exclude />
        public static Func<IWorkItemStore> CreateRestStore { get; } = () =>
                                                                          {
                                                                              var options = AuthenticationOptions;
                                                                              var wis = Client.Rest.WorkItemStoreFactory.Default.Create(options);
                                                                              Configure(wis);
                                                                              return wis;
                                                                          };

        private static void Configure(IWorkItemStore wis)
        {
            wis.Configuration.PageSize = 200;
            wis.Configuration.LazyLoadingEnabled = true;
            wis.Configuration.ProxyCreationEnabled = true;
        }

        /// <exclude />
        public static Func<IWorkItemStore> CreateSoapStore { get; } = () =>
                                                                          {
                                                                              var options = AuthenticationOptions;
                                                                              var wis = Client.Soap.WorkItemStoreFactory.Default.Create(options);
                                                                              Configure(wis);
                                                                              return wis;
                                                                          };

        /// <exclude />
        public static bool IsContiniousIntegrationEnvironment { get; } =
            Comparer.OrdinalIgnoreCase.Equals("True", Environment.GetEnvironmentVariable("CI"))
            || Comparer.OrdinalIgnoreCase.Equals("True", Environment.GetEnvironmentVariable("APPVEYOR"))
            || Comparer.OrdinalIgnoreCase.Equals("True", Environment.GetEnvironmentVariable("GITHUB_ACTIONS"))
            || Comparer.OrdinalIgnoreCase.Equals("True", Environment.GetEnvironmentVariable("TF_BUILD"))
            || Comparer.OrdinalIgnoreCase.Equals("True", Environment.GetEnvironmentVariable("TRAVIS"))
            || Comparer.OrdinalIgnoreCase.Equals("True", Environment.GetEnvironmentVariable("CIRCLECI"));

        private static IEnumerable<VssCredentials> UnitTestCredentialsFactory(AuthenticationTypes types)
        {
            // Windows credentials are not available on other operating systems
            var token = Environment.GetEnvironmentVariable("QWIQ_ACCESS_TOKEN");
            if (!string.IsNullOrEmpty(token))
            {
                yield return new VssOAuthAccessTokenCredential(token);
                yield break;
            }

            if (types.HasFlag(AuthenticationTypes.Windows))
            {
#if NETFRAMEWORK
                // User did not specify a username or a password, so use the process identity
                yield return new VssClientCredentials(new WindowsCredential(false)) { Storage = new VssClientCredentialStorage(), PromptType = CredentialPromptType.DoNotPrompt };

                if (IsContiniousIntegrationEnvironment) yield break;

                // Use the Windows identity of the logged on user
                yield return new VssClientCredentials(true) { Storage = new VssClientCredentialStorage(), PromptType = CredentialPromptType.PromptIfNeeded };
#else
                // User did not specify a username or a password, so use the process identity
                yield return new VssClientCredentials(new WindowsCredential(false)) { PromptType = CredentialPromptType.DoNotPrompt };

                if (IsContiniousIntegrationEnvironment) yield break;

                // Use the Windows identity of the logged on user
                yield return new VssClientCredentials(true) { PromptType = CredentialPromptType.PromptIfNeeded };
#endif
            }
        }
    }
}