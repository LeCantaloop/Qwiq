using System;
using System.Collections.Generic;
using Microsoft.TeamFoundation.WorkItemTracking.WebApi;
using Qwiq.Client.Rest;

namespace Qwiq.Client.Soap
{
    /// <summary>
    /// The store that this package uses on modern .NET. The TFS SOAP client needs .NET Framework, so the store
    /// sends its requests through the REST API and returns the public types of this package.
    /// </summary>
    internal sealed class WorkItemStore : Rest.WorkItemStore
    {
        internal WorkItemStore(IInternalTeamProjectCollection tfs)
            : base(
                () => tfs,
                tfs.GetClient<WorkItemTrackingHttpClient>,
                QueryFactory.GetInstance,
                // The SOAP client does not return the work items that it cannot find.
                new WorkItemStoreConfiguration { WorkItemErrorPolicy = WorkItemErrorPolicy.Omit })
        {
        }

        internal override IHyperlink CreateHyperlink(string location, string? comment) => new Hyperlink(location, comment);

        internal override IWorkItemLinkInfo CreateLinkInfo(int sourceId, int targetId, Lazy<IWorkItemLinkTypeEnd?> linkTypeEnd)
        {
            return new WorkItemLinkInfo(sourceId, targetId, linkTypeEnd);
        }

        internal override IWorkItemTypeCollection CreateWorkItemTypeCollection(List<IWorkItemType> types)
        {
            return new WorkItemTypeCollection(types);
        }

        protected override Qwiq.WorkItemLinkType CreateLinkType(string referenceName) => new WorkItemLinkType(referenceName);

        protected override Qwiq.WorkItemLinkTypeEnd CreateLinkTypeEnd(string immutableName, string name, int? id)
        {
            return new WorkItemLinkTypeEnd(immutableName, name, id);
        }
    }
}
