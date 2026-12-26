using System;
using Qwiq.Client.Rest;
using Qwiq.Credentials;
using Qwiq.Exceptions;

namespace Qwiq.Client.Soap
{
    public class WorkItemStoreFactory : Qwiq.WorkItemStoreFactory
    {
        public static readonly IWorkItemStoreFactory Default = new WorkItemStoreFactory();

        private WorkItemStoreFactory()
        {
        }

        public override IWorkItemStore Create(AuthenticationOptions options)
        {
            return Create(options, TfsConnectionFactory.Default);
        }

        internal IWorkItemStore Create(AuthenticationOptions options, ITfsConnectionFactory connectionFactory)
        {
            ArgumentNullException.ThrowIfNull(options);
            ArgumentNullException.ThrowIfNull(connectionFactory);

            var tfsProxy = (IInternalTeamProjectCollection)connectionFactory.Create(options);
            return ExceptionHandlingDynamicProxyFactory.Create<IWorkItemStore>(new WorkItemStore(tfsProxy));
        }
    }
}
