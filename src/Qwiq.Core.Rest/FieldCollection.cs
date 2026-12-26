using System;
using System.Collections;
using System.Collections.Generic;

namespace Qwiq.Client.Rest
{
    /// <summary>
    /// The fields of a work item or of one of its revisions.
    /// </summary>
    /// <remarks>
    /// The base collection enumerates only the fields that a caller already read.
    /// This collection enumerates every field of the work item type, as the SOAP client does.
    /// </remarks>
    internal class FieldCollection : Qwiq.FieldCollection, IFieldCollection
    {
        internal FieldCollection(
            IRevisionInternal revision,
            IFieldDefinitionCollection definitions,
            Func<IRevisionInternal, IFieldDefinition, IField> fieldFactory)
            : base(revision, definitions, fieldFactory)
        {
        }

        IEnumerator<IField> IEnumerable<IField>.GetEnumerator() => Enumerate();

        IEnumerator IEnumerable.GetEnumerator() => Enumerate();

        private IEnumerator<IField> Enumerate()
        {
            for (var i = 0; i < Count; i++)
            {
                yield return this[i];
            }
        }
    }
}
