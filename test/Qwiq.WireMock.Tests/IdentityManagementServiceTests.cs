using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.Services.Common;
using Microsoft.VisualStudio.Services.WebApi;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Qwiq.Identity;
using Shouldly;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;

namespace Qwiq.WireMock
{
    using Should = Shouldly.Should;

    /// <summary>
    /// The payloads have the shape that Azure DevOps returned on 2026-12-25.
    /// </summary>
    [TestClass]
    [TestCategory("WireMock")]
    public class Given_a_REST_connection_When_identities_are_read : WireMockRestContextSpecification
    {
        private const string ClaimsIdentity = "Microsoft.IdentityModel.Claims.ClaimsIdentity";

        protected IIdentityManagementService Service { get; private set; } = null!;

        public override void Given()
        {
            base.Given();

            Server.Given(Request.Create().WithPath("/_apis/").UsingMethod("OPTIONS"))
                  .AtPriority(-10)
                  .RespondWith(Json("""
                      {"count":2,"value":[
                      {"id":"28010c54-d0c0-4c89-a5b0-1c9e188b9fb7","area":"IMS","resourceName":"Identities","routeTemplate":"_apis/{resource}/{identityId}",
                      "resourceVersion":1,"minVersion":"1.0","maxVersion":"7.2","releasedVersion":"7.1"},
                      {"id":"299e50df-fe45-4d3a-8b5b-a5836fac74dc","area":"IMS","resourceName":"IdentityBatch","routeTemplate":"_apis/{resource}",
                      "resourceVersion":1,"minVersion":"1.0","maxVersion":"7.2","releasedVersion":"7.1"}]}
                      """));

            Answer("ann@example.com", IdentityJson("Ann"));
            Answer("nobody");
            Answer("Sam", IdentityJson("Sam", active: false), IdentityJson("Sam"));
            Answer("Kim", IdentityJson("Kim"), IdentityJson("Kim"));
        }

        public override void When()
        {
            Service = GetService();
        }

        protected virtual IIdentityManagementService GetService()
        {
            return Identity.Rest.Extensions.GetIdentityManagementService(new LocalConnection(new Uri(BaseUrl)));
        }

        [TestMethod]
        public void Each_search_value_gets_one_result_in_order()
        {
            var result = Service.ReadIdentities(IdentitySearchFactor.General, ["nobody", "ann@example.com"]).ToList();

            result.Select(pair => pair.Key).ShouldBe(["nobody", "ann@example.com"]);
            result[0].Value.ShouldBeEmpty();
            result[1].Value.Single().DisplayName.ShouldBe("Ann");
        }

        [TestMethod]
        [DataRow(IdentitySearchFactor.AccountName, "AccountName")]
        [DataRow(IdentitySearchFactor.DisplayName, "DisplayName")]
        [DataRow(IdentitySearchFactor.AdministratorsGroup, "AdministratorsGroup")]
        [DataRow(IdentitySearchFactor.Identifier, "Identifier")]
        [DataRow(IdentitySearchFactor.MailAddress, "MailAddress")]
        [DataRow(IdentitySearchFactor.General, "General")]
        [DataRow(IdentitySearchFactor.Alias, "Alias")]
        public void The_request_has_the_search_factor(IdentitySearchFactor factor, string filter)
        {
            Service.ReadIdentity(factor, "ann@example.com");

            LastQuery("searchFilter").ShouldBe(filter);
            LastQuery("queryMembership").ShouldBe("None");
        }

        [TestMethod]
        [DataRow(MembershipQuery.None, "None")]
        [DataRow(MembershipQuery.Direct, "Direct")]
        [DataRow(MembershipQuery.Expanded, "Expanded")]
        [DataRow(MembershipQuery.ExpandedUp, "ExpandedUp")]
        [DataRow(MembershipQuery.ExpandedDown, "ExpandedDown")]
        public void The_request_has_the_membership_query(MembershipQuery query, string expected)
        {
            var identity = Service.ReadIdentity(IdentitySearchFactor.General, "ann@example.com", query)!;

            LastQuery("queryMembership").ShouldBe(expected);
            identity.MemberOf.Single().Identifier.ShouldBe("S-1-9-1");
        }

        [TestMethod]
        public void An_identity_has_its_properties()
        {
            var identity = Service.ReadIdentity(IdentitySearchFactor.General, "ann@example.com")!;

            identity.UniqueName.ShouldBe(@"Example\ann@example.com");
            identity.GetAttribute("Mail", null).ShouldBe("ann@example.com");
            identity.GetAttribute("NoSuchAttribute", "default").ShouldBe("default");
            identity.Descriptor.IdentityType.ShouldBe(ClaimsIdentity);
            identity.IsActive.ShouldBeTrue();
            identity.IsContainer.ShouldBeFalse();
        }

        [TestMethod]
        public void A_value_without_a_match_returns_null()
        {
            Service.ReadIdentity(IdentitySearchFactor.General, "nobody").ShouldBeNull();
        }

        [TestMethod]
        public void The_only_active_identity_wins()
        {
            Service.ReadIdentity(IdentitySearchFactor.DisplayName, "Sam")!.IsActive.ShouldBeTrue();
        }

        [TestMethod]
        public void Two_active_identities_are_an_error()
        {
            Should.Throw<MultipleIdentitiesFoundException>(() => Service.ReadIdentity(IdentitySearchFactor.DisplayName, "Kim"));
        }

        [TestMethod]
        [DataRow(2, "GET")]
        [DataRow(8, "POST")]
        public void A_descriptor_without_a_match_is_not_in_the_result(int count, string method)
        {
            Server.Given(Request.Create().WithPath("/_apis/Identities").WithParam("descriptors").UsingGet())
                  .AtPriority(-20)
                  .RespondWith(Json(List(IdentityJson("Ann"), "null")));
            Server.Given(Request.Create().WithPath("/_apis/IdentityBatch").UsingPost())
                  .AtPriority(-20)
                  .RespondWith(Json(List(IdentityJson("Ann"), "null")));
            var descriptors = Enumerable.Range(0, count).Select(i => Service.CreateIdentityDescriptor(ClaimsIdentity, $"{i}@example.com"));

            Service.ReadIdentities(descriptors).Single().DisplayName.ShouldBe("Ann");
            Server.LogEntries[^1].RequestMessage.Method.ShouldBe(method);
        }

        [TestMethod]
        public void An_empty_list_does_not_send_a_request()
        {
            var requests = Server.LogEntries.Count;

            Service.ReadIdentities([]).ShouldBeEmpty();
            Service.ReadIdentities(IdentitySearchFactor.General, []).ShouldBeEmpty();
            Server.LogEntries.Count.ShouldBe(requests);
        }

        [TestMethod]
        public void Bad_arguments_are_errors()
        {
            Should.Throw<ArgumentNullException>(() => Service.ReadIdentities(null!));
            Should.Throw<ArgumentNullException>(() => Service.ReadIdentities(IdentitySearchFactor.General, null!));
            Should.Throw<ArgumentException>(() => Service.ReadIdentities(IdentitySearchFactor.General, [""]));
            Should.Throw<ArgumentException>(() => Service.ReadIdentity(IdentitySearchFactor.General, ""));
            Should.Throw<ArgumentNullException>(() => Service.CreateIdentityDescriptor(null!, "id"));
            Should.Throw<ArgumentNullException>(() => Identity.Rest.Extensions.GetIdentityManagementService((IWorkItemStore)null!));
            Should.Throw<ArgumentNullException>(() => Identity.Rest.Extensions.GetIdentityManagementService((ITeamProjectCollection)null!));
            Should.Throw<ArgumentException>(() => Identity.Rest.Extensions.GetIdentityManagementService(new OtherConnection(new Uri(BaseUrl))));
        }

        private static string IdentityJson(string name, bool active = true)
        {
            var account = $"{name.ToLowerInvariant()}@example.com";
            return $$$"""
                {"id":"{{{Guid.NewGuid()}}}","descriptor":"{{{ClaimsIdentity}}};{{{account}}}","providerDisplayName":"{{{name}}}","isActive":{{{(active ? "true" : "false")}}},
                "members":[],"memberOf":["Microsoft.TeamFoundation.Identity;S-1-9-1"],"memberIds":[],
                "properties":{"SchemaClassName":{"$type":"System.String","$value":"User"},"Domain":{"$type":"System.String","$value":"Example"},
                "Account":{"$type":"System.String","$value":"{{{account}}}"},"Mail":{"$type":"System.String","$value":"{{{account}}}"}},"resourceVersion":2,"metaTypeId":0}
                """;
        }

        private static IResponseBuilder Json(string body)
        {
            return Response.Create().WithStatusCode(200).WithHeader("Content-Type", "application/json; charset=utf-8; api-version=5.1").WithBody(body);
        }

        private static string List(params string[] items) => $"{{\"count\":{items.Length},\"value\":[{string.Join(",", items)}]}}";

        private void Answer(string value, params string[] identities)
        {
            Server.Given(Request.Create().WithPath("/_apis/Identities").WithParam("filterValue", value).UsingGet())
                  .AtPriority(-10)
                  .RespondWith(Json(List(identities)));
        }

        private string LastQuery(string name) => Server.LogEntries[^1].RequestMessage.Query![name].Single();
    }

    /// <summary>
    /// Runs the same checks through the public API of the SOAP packages, which use the REST client on modern .NET.
    /// </summary>
    [TestClass]
    [TestCategory("WireMock")]
    public class Given_a_SOAP_connection_on_modern_NET_When_identities_are_read : Given_a_REST_connection_When_identities_are_read
    {
        protected override IIdentityManagementService GetService()
        {
            return Identity.Soap.Extensions.GetIdentityManagementService(new LocalConnection(new Uri(BaseUrl)));
        }
    }

    internal class OtherConnection(Uri uri) : ITeamProjectCollection
    {
        public VssCredentials AuthorizedCredentials { get; } = new VssCredentials();

        public ITeamFoundationIdentity AuthorizedIdentity => throw new NotSupportedException();

        public ICommonStructureService CommonStructureService => throw new NotSupportedException();

        public bool HasAuthenticated => true;

        public TimeZone TimeZone => TimeZone.CurrentTimeZone;

        public Uri Uri { get; } = uri;

        public void Dispose()
        {
        }
    }

    /// <summary>
    /// Creates clients that send each request to the specified server. A <see cref="VssConnection"/> finds the identity
    /// service through a second host, which these tests do not have.
    /// </summary>
    internal sealed class LocalConnection(Uri uri) : OtherConnection(uri), Client.Rest.IInternalTeamProjectCollection
    {
        public T GetClient<T>()
            where T : VssHttpClientBase => (T)Activator.CreateInstance(typeof(T), Uri, AuthorizedCredentials)!;

        public T GetService<T>()
            where T : IVssClientService => throw new NotSupportedException();
    }
}
