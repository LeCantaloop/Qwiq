using System;
using System.Collections.Generic;

namespace Qwiq.Client.Rest
{
    /// <summary>
    /// A saved revision of a work item. A revision is read-only.
    /// </summary>
    internal class Revision : IRevision, IRevisionInternal
    {
        private readonly Microsoft.TeamFoundation.WorkItemTracking.WebApi.Models.WorkItem _item;
        private readonly Func<string, IWorkItemLinkType> _linkFunc;
        private readonly Revision? _previous;
        private readonly WorkItem _workItem;
        private IReadOnlyList<IAttachment>? _attachments;
        private IFieldCollection? _fields;
        private IReadOnlyList<ILink>? _links;

        internal Revision(
            WorkItem workItem,
            Microsoft.TeamFoundation.WorkItemTracking.WebApi.Models.WorkItem item,
            int index,
            Revision? previous,
            Func<string, IWorkItemLinkType> linkFunc)
        {
            _workItem = workItem ?? throw new ArgumentNullException(nameof(workItem));
            _item = item ?? throw new ArgumentNullException(nameof(item));
            _linkFunc = linkFunc ?? throw new ArgumentNullException(nameof(linkFunc));
            _previous = previous;
            Index = index;
        }

        public IEnumerable<IAttachment> Attachments => _attachments ??= WorkItem.ReadAttachments(_item.Relations, null);

        public IFieldCollection Fields => _fields ??= new FieldCollection(
                                              this,
                                              _workItem.Type.FieldDefinitions,
                                              (r, d) => new RevisionField(this, d));

        public int? Id => _workItem.Id;

        /// <summary>
        /// Gets the position of the revision in <see cref="IWorkItem.Revisions"/>. The first revision has index 0.
        /// </summary>
        public int Index { get; }

        public IEnumerable<ILink> Links => _links ??= LinkCollection.ReadLinks(_item.Relations, _linkFunc, _workItem.HyperlinkFunc);

        public int? Rev => Index;

        public string Url => _item.Url;

        IWorkItem IRevision.WorkItem => _workItem;

        public object? this[string name]
        {
            get
            {
                ArgumentNullException.ThrowIfNull(name);
                return Fields[name].Value;
            }
        }

        object? IWorkItemCore.this[string name]
        {
            get => this[name];
            set => throw new NotSupportedException();
        }

        public string GetTagLine()
        {
            var changedBy = GetText(CoreFieldRefNames.ChangedBy);
            var authorizedAs = GetText(CoreFieldRefNames.AuthorizedAs);
            if (authorizedAs.Length == 0) authorizedAs = "Unknown user";

            var user = changedBy.Length == 0 || string.Equals(changedBy, authorizedAs, StringComparison.OrdinalIgnoreCase)
                           ? authorizedAs
                           : $"{authorizedAs} on behalf of {changedBy}";

            if (_previous == null) return $"Created by {user}";

            var before = _previous.GetText(CoreFieldRefNames.State);
            var after = GetText(CoreFieldRefNames.State);
            return string.Equals(before, after, StringComparison.OrdinalIgnoreCase)
                       ? $"Edited by {user}"
                       : $"Edited ({before} to {after}) by {user}";
        }

        object? IRevisionInternal.GetCurrentFieldValue(IFieldDefinition fieldDefinition)
        {
            return GetValue(fieldDefinition.ReferenceName);
        }

        void IRevisionInternal.SetFieldValue(IFieldDefinition fieldDefinition, object? value)
        {
            throw new InvalidOperationException("The history of a work item cannot be changed.");
        }

        private string GetText(string referenceName) => GetValue(referenceName)?.ToString() ?? string.Empty;

        private object? GetValue(string referenceName) => _workItem.ToFieldValue(referenceName, WorkItem.ReadValue(_item, referenceName));

        private class RevisionField : Qwiq.Field
        {
            private readonly Revision _revision;

            internal RevisionField(Revision revision, IFieldDefinition fieldDefinition)
                : base(revision, fieldDefinition)
            {
                _revision = revision;
            }

            public override bool IsChangedByUser => false;

            public override bool IsDirty => false;

            public override bool IsEditable => false;

            public override bool IsRequired => false;

            public override object? OriginalValue => _revision._previous?.GetValue(FieldDefinition.ReferenceName);

            public override ValidationState ValidationState => ValidationState.Valid;
        }
    }
}
