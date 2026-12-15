using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace Qwiq.Client.Rest
{
    [TestClass]
    public class MicrosoftAccountHandlerTests
    {
        private const string Header = "X-VSS-ForceMsaPassThrough";

        [DataTestMethod]
        [DataRow("https", "dev.azure.com", null, "true")]
        [DataRow("https", "example.visualstudio.com", null, "true")]
        [DataRow("https", "dev.azure.com", "false", "false")]
        [DataRow("https", "server.example.org", null, null)]
        [DataRow("https", "otherdev.azure.com", null, null)]
        [DataRow("https", "example.visualstudio.com.example.org", null, null)]
        [DataRow("http", "dev.azure.com", null, null)]
        public async Task Sends_account_header_only_to_hosted_services_Async(string scheme, string host, string? existing, string? expected)
        {
            using var reply = new HttpResponseMessage(HttpStatusCode.OK);
            using var handler = new TfsConnectionFactory.MicrosoftAccountHandler { InnerHandler = new ResponseHandler(reply) };
            using var client = new HttpClient(handler);
            using var request = new HttpRequestMessage(HttpMethod.Get, new UriBuilder(scheme, host).Uri);
            if (existing != null)
            {
                request.Headers.Add(Header, existing);
            }

            using var response = await client.SendAsync(request);

            Assert.AreSame(reply, response);
            Assert.AreEqual(expected, request.Headers.TryGetValues(Header, out var values) ? values.Single() : null);
        }

        private sealed class ResponseHandler : HttpMessageHandler
        {
            private readonly HttpResponseMessage _reply;

            public ResponseHandler(HttpResponseMessage reply)
            {
                _reply = reply;
            }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                return Task.FromResult(_reply);
            }
        }
    }
}
