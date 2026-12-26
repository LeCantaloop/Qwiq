using System;

namespace Qwiq.Client.Soap
{
    public class WorkItemLinkTypeEnd : Qwiq.WorkItemLinkTypeEnd, IIdentifiable<int>
    {
        private readonly int? _id;

        internal WorkItemLinkTypeEnd(string immutableName, string name, int? id)
            : base(immutableName)
        {
            _id = id;
            Name = name;
        }

        /// <summary>
        /// Gets the ID of the link type end.
        /// </summary>
        /// <exception cref="NotSupportedException">The REST API does not give the ID. Only the Hierarchy, Dependency, and Related types have one.</exception>
        public int Id => _id ?? throw new NotSupportedException(
                             $"The REST API does not give the ID of the link type '{ImmutableName}'. Use {nameof(ImmutableName)} instead.");
    }
}
