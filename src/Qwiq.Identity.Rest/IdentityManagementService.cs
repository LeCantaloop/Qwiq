using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.Services.Identity;
using Microsoft.VisualStudio.Services.Identity.Client;
using Qwiq.Client.Rest;
using Qwiq.Exceptions;
using VssIdentity = Microsoft.VisualStudio.Services.Identity.Identity;
using VssIdentityDescriptor = Microsoft.VisualStudio.Services.Identity.IdentityDescriptor;

namespace Qwiq.Identity.Rest
{
    internal sealed class IdentityManagementService : IIdentityManagementService
    {
        private readonly IdentityHttpClient _client;

        internal IdentityManagementService(IdentityHttpClient client)
        {
            _client = client ?? throw new ArgumentNullException(nameof(client));
        }

        public IIdentityDescriptor CreateIdentityDescriptor(string identityType, string identifier)
        {
            ArgumentNullException.ThrowIfNull(identityType);
            ArgumentNullException.ThrowIfNull(identifier);
            return new VssIdentityDescriptor(identityType, identifier).AsProxy()!;
        }

        public IEnumerable<ITeamFoundationIdentity> ReadIdentities(IEnumerable<IIdentityDescriptor> descriptors)
        {
            return ReadIdentities(descriptors, MembershipQuery.None);
        }

        public IEnumerable<ITeamFoundationIdentity> ReadIdentities(
            IEnumerable<IIdentityDescriptor> descriptors,
            MembershipQuery queryMembership)
        {
            ArgumentNullException.ThrowIfNull(descriptors);

            var values = descriptors.Select(descriptor => new VssIdentityDescriptor(descriptor.IdentityType, descriptor.Identifier)).ToList();

            // The REST client rejects an empty list. The SOAP service returns an empty result.
            if (values.Count == 0) return Array.Empty<ITeamFoundationIdentity>();

            return AsProxies(_client.ReadIdentitiesAsync(values, ToQueryMembership(queryMembership)).GetAwaiter().GetResult());
        }

        public IEnumerable<KeyValuePair<string, IEnumerable<ITeamFoundationIdentity>>> ReadIdentities(
            IdentitySearchFactor searchFactor,
            IEnumerable<string> searchFactorValues)
        {
            return ReadIdentities(searchFactor, searchFactorValues, MembershipQuery.None);
        }

        public IEnumerable<KeyValuePair<string, IEnumerable<ITeamFoundationIdentity>>> ReadIdentities(
            IdentitySearchFactor searchFactor,
            IEnumerable<string> searchFactorValues,
            MembershipQuery queryMembership)
        {
            ArgumentNullException.ThrowIfNull(searchFactorValues);

            var values = searchFactorValues.ToArray();
            if (Array.Exists(values, string.IsNullOrEmpty))
            {
                throw new ArgumentException("A search value cannot be null or empty.", nameof(searchFactorValues));
            }

            // The REST API takes one search value for each request.
            return Array.ConvertAll(
                values,
                value => new KeyValuePair<string, IEnumerable<ITeamFoundationIdentity>>(value, Search(searchFactor, value, queryMembership)));
        }

        public ITeamFoundationIdentity? ReadIdentity(IdentitySearchFactor searchFactor, string searchFactorValue)
        {
            return ReadIdentity(searchFactor, searchFactorValue, MembershipQuery.None);
        }

        public ITeamFoundationIdentity? ReadIdentity(
            IdentitySearchFactor searchFactor,
            string searchFactorValue,
            MembershipQuery queryMembership)
        {
            if (string.IsNullOrEmpty(searchFactorValue)) throw new ArgumentException("Value cannot be null or empty.", nameof(searchFactorValue));

            var identities = Search(searchFactor, searchFactorValue, queryMembership);
            if (identities.Count <= 1) return identities.SingleOrDefault();

            // The SOAP client applies the same rule: one active identity wins over the inactive ones.
            var active = identities.Where(identity => identity.IsActive).ToList();
            if (active.Count == 1) return active[0];

            throw new MultipleIdentitiesFoundException(searchFactorValue, identities.Select(identity => identity.UniqueName));
        }

        private static List<ITeamFoundationIdentity> AsProxies(IEnumerable<VssIdentity?>? identities)
        {
            // The server returns null for a descriptor that it cannot find.
            return (identities ?? Enumerable.Empty<VssIdentity?>())
                   .OfType<VssIdentity>()
                   .Select(identity => ExceptionHandlingDynamicProxyFactory.Create<ITeamFoundationIdentity>(new Client.Rest.TeamFoundationIdentity(identity)))
                   .ToList();
        }

        private static QueryMembership ToQueryMembership(MembershipQuery value)
        {
            return value switch
            {
                MembershipQuery.None => QueryMembership.None,
                MembershipQuery.Direct => QueryMembership.Direct,
                MembershipQuery.Expanded => QueryMembership.Expanded,
                MembershipQuery.ExpandedUp => QueryMembership.ExpandedUp,
                MembershipQuery.ExpandedDown => QueryMembership.ExpandedDown,
                _ => throw new ArgumentOutOfRangeException(nameof(value), value, "The membership query is not known."),
            };
        }

        private static IdentitySearchFilter ToSearchFilter(IdentitySearchFactor value)
        {
            return value switch
            {
                IdentitySearchFactor.AccountName => IdentitySearchFilter.AccountName,
                IdentitySearchFactor.DisplayName => IdentitySearchFilter.DisplayName,
                IdentitySearchFactor.AdministratorsGroup => IdentitySearchFilter.AdministratorsGroup,
                IdentitySearchFactor.Identifier => IdentitySearchFilter.Identifier,
                IdentitySearchFactor.MailAddress => IdentitySearchFilter.MailAddress,
                IdentitySearchFactor.General => IdentitySearchFilter.General,
                IdentitySearchFactor.Alias => IdentitySearchFilter.Alias,
                _ => throw new ArgumentOutOfRangeException(nameof(value), value, "The search factor is not known."),
            };
        }

        private List<ITeamFoundationIdentity> Search(IdentitySearchFactor searchFactor, string value, MembershipQuery queryMembership)
        {
            return AsProxies(
                _client.ReadIdentitiesAsync(ToSearchFilter(searchFactor), value, ToQueryMembership(queryMembership)).GetAwaiter().GetResult());
        }
    }
}
