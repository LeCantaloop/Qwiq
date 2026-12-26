using Microsoft.VisualStudio.Services.Common;
using Microsoft.VisualStudio.Services.WebApi;
using System;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace Qwiq.Client.Rest
{
    public class TfsConnectionFactory : TfsConnectionFactory<ITeamProjectCollection>
    {
        public static readonly ITfsConnectionFactory Default = Nested.Instance;

        private TfsConnectionFactory()
        {
        }

        protected override ITeamProjectCollection ConnectToTfsCollection(Uri endpoint, VssCredentials credentials)
        {
            return Connect(endpoint, credentials);
        }

        internal static ITeamProjectCollection Connect(Uri endpoint, VssCredentials credentials)
        {
            var transport = new VssHttpMessageHandler(credentials, VssClientHttpRequestSettings.Default.Clone());
            var tfsServer = new VssConnection(endpoint, transport, new[] { new MicrosoftAccountHandler() });

            tfsServer.Settings.BypassProxyOnLocal = true;
            tfsServer.Settings.CompressionEnabled = true;

            tfsServer.ConnectAsync(VssConnectMode.Automatic).GetAwaiter().GetResult();
            if (!tfsServer.HasAuthenticated) throw new InvalidOperationException("Could not connect.");
            return tfsServer.AsProxy() ?? throw new InvalidOperationException("Failed to create proxy for TFS connection.");
        }

        // Azure DevOps Services can resolve a personal Microsoft account as a different
        // identity without the same pass-through header used by the Azure DevOps CLI.
        internal sealed class MicrosoftAccountHandler : DelegatingHandler
        {
            private const string Header = "X-VSS-ForceMsaPassThrough";

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                if (IsHostedService(request.RequestUri) && !request.Headers.Contains(Header))
                {
                    request.Headers.Add(Header, "true");
                }

                return base.SendAsync(request, cancellationToken);
            }

            private static bool IsHostedService(Uri? uri)
            {
                return uri != null && uri.Scheme == Uri.UriSchemeHttps &&
                    (uri.Host.Equals("dev.azure.com", StringComparison.OrdinalIgnoreCase) ||
                     uri.Host.EndsWith(".visualstudio.com", StringComparison.OrdinalIgnoreCase));
            }
        }

        // ReSharper disable ClassNeverInstantiated.Local
        private class Nested
        // ReSharper restore ClassNeverInstantiated.Local
        {
            // ReSharper disable MemberHidesStaticFromOuterClass
            internal static readonly TfsConnectionFactory Instance = new TfsConnectionFactory();

            // ReSharper restore MemberHidesStaticFromOuterClass

            // Explicit static constructor to tell C# compiler
            // not to mark type as beforefieldinit
            static Nested()
            {
            }
        }
    }
}