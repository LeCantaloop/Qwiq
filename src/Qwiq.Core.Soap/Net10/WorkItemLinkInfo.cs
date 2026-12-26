using System;

namespace Qwiq.Client.Soap
{
    public class WorkItemLinkInfo : Qwiq.WorkItemLinkInfo, IIdentifiable<int>
    {
        internal WorkItemLinkInfo(int sourceId, int targetId, Lazy<IWorkItemLinkTypeEnd?> linkTypeEnd)
            : base(sourceId, targetId, linkTypeEnd)
        {
        }

        /// <summary>
        /// Gets the ID of the link type, or 0 when the work item is not the target of a link.
        /// </summary>
        /// <exception cref="NotSupportedException">The REST API does not give the ID. Only the Hierarchy, Dependency, and Related types have one.</exception>
        public int Id => LinkType is IIdentifiable<int> end ? end.Id : 0;
    }
}
