using System;
using Microsoft.VisualStudio.Services.Common;

namespace Qwiq.Client.Soap
{
    public class TfsConnectionFactory : TfsConnectionFactory<ITeamProjectCollection>
    {
        public static readonly ITfsConnectionFactory Default = new TfsConnectionFactory();

        private TfsConnectionFactory()
        {
        }

        /// <inheritdoc />
        protected override ITeamProjectCollection ConnectToTfsCollection(Uri endpoint, VssCredentials credentials)
        {
            return Rest.TfsConnectionFactory.Connect(endpoint, credentials);
        }
    }
}
