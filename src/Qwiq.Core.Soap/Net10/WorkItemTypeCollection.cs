using System.Collections.Generic;

namespace Qwiq.Client.Soap
{
    public class WorkItemTypeCollection : Qwiq.WorkItemTypeCollection
    {
        internal WorkItemTypeCollection(List<IWorkItemType> workItemTypes)
            : base(workItemTypes)
        {
        }

        public override int Count => base.Count;

        public override IWorkItemType this[string name] => base[name];

        public override IEnumerator<IWorkItemType> GetEnumerator() => base.GetEnumerator();
    }
}
