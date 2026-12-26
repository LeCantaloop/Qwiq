using System;
using Microsoft.VisualStudio.Services.Identity.Client;
using Qwiq.Client.Rest;
using Qwiq.Exceptions;

namespace Qwiq.Identity.Rest
{
    /// <summary>
    /// Gets the identity service from a connection that uses the REST client.
    /// </summary>
    public static class Extensions
    {
        /// <summary>
        /// Gets the identity service for the specified connection.
        /// </summary>
        /// <param name="teamProjectCollection">A connection from <see cref="TfsConnectionFactory"/>.</param>
        /// <returns>An <see cref="IIdentityManagementService"/> that uses the REST API.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="teamProjectCollection"/> is null.</exception>
        /// <exception cref="ArgumentException"><paramref name="teamProjectCollection"/> does not come from the REST client.</exception>
        public static IIdentityManagementService GetIdentityManagementService(this ITeamProjectCollection teamProjectCollection)
        {
            ArgumentNullException.ThrowIfNull(teamProjectCollection);
            if (teamProjectCollection is not IInternalTeamProjectCollection connection)
            {
                throw new ArgumentException("The connection must come from the REST client.", nameof(teamProjectCollection));
            }

            return ExceptionHandlingDynamicProxyFactory.Create<IIdentityManagementService>(
                new IdentityManagementService(connection.GetClient<IdentityHttpClient>()));
        }

        /// <summary>
        /// Gets the identity service for the connection of the specified work item store.
        /// </summary>
        /// <param name="workItemStore">A store from <see cref="Client.Rest.WorkItemStoreFactory"/>.</param>
        /// <returns>An <see cref="IIdentityManagementService"/> that uses the REST API.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="workItemStore"/> is null.</exception>
        /// <exception cref="ArgumentException"><paramref name="workItemStore"/> does not come from the REST client.</exception>
        public static IIdentityManagementService GetIdentityManagementService(this IWorkItemStore workItemStore)
        {
            ArgumentNullException.ThrowIfNull(workItemStore);
            return workItemStore.TeamProjectCollection.GetIdentityManagementService();
        }
    }
}
