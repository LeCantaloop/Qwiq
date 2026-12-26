using System;

using Microsoft.TeamFoundation.Core.WebApi;
using Microsoft.TeamFoundation.WorkItemTracking.WebApi;

using Microsoft.VisualStudio.Services.Common;
using Microsoft.VisualStudio.Services.WebApi;

using Qwiq.Exceptions;

namespace Qwiq.Client.Rest
{
    internal class VssConnectionAdapter : IInternalTeamProjectCollection
    {
        private readonly Lazy<ICommonStructureService> _commonStructureService;
        private readonly VssConnection _connection;

        internal VssConnectionAdapter(VssConnection connection)
        {
            _connection = connection ?? throw new ArgumentNullException(nameof(connection));
            AuthorizedCredentials = connection.Credentials;
            AuthorizedIdentity = new TeamFoundationIdentity(_connection.AuthorizedIdentity);
            HasAuthenticated = connection.HasAuthenticated;
            Uri = connection.Uri;
            TimeZone = TimeZone.CurrentTimeZone;
            _commonStructureService = new Lazy<ICommonStructureService>(
                () => ExceptionHandlingDynamicProxyFactory.Create<ICommonStructureService>(
                    new CommonStructureService(GetClient<ProjectHttpClient>, GetClient<WorkItemTrackingHttpClient>)));
        }

        public VssCredentials AuthorizedCredentials { get; }

        public ITeamFoundationIdentity AuthorizedIdentity { get; }

        /// <summary>
        /// Gets the common structure service. Not supported in REST API.
        /// </summary>
        /// <exception cref="NotSupportedException">REST API does not support CommonStructureService.</exception>
        public ICommonStructureService CommonStructureService =>
            _commonStructureService.Value;

        public bool HasAuthenticated { get; }

        public TimeZone TimeZone { get; }

        public Uri Uri { get; }

        public void Dispose()
        {
            Dispose(true);
        }

        public T GetClient<T>()
            where T : VssHttpClientBase
        {
            return _connection.GetClient<T>();
        }

        public T GetService<T>()
            where T : IVssClientService
        {
            return _connection.GetService<T>();
        }

        protected virtual void Dispose(bool disposing)
        {
            if (disposing) _connection.Disconnect();
        }
    }
}