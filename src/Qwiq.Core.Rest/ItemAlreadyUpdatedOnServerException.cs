using System;
using System.Collections.Generic;

namespace Qwiq.Client.Rest
{
    /// <summary>
    /// Raised when the work item changed on the server after it was read, and the changes could not be merged.
    /// </summary>
    internal class ItemAlreadyUpdatedOnServerException : InvalidOperationException
    {
        internal ItemAlreadyUpdatedOnServerException(
            string message,
            IReadOnlyList<IFieldConflict> fieldConflicts,
            Exception innerException)
            : base(message, innerException)
        {
            FieldConflicts = fieldConflicts;
        }

        public IEnumerable<IFieldConflict> FieldConflicts { get; }
    }
}
