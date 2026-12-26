using System;
using System.Collections.Generic;
using System.IO;

using Microsoft.TeamFoundation.WorkItemTracking.WebApi.Models;

namespace Qwiq.Client.Rest
{
    internal class Attachment : IAttachment
    {
        private const int MaximumCommentLength = 255;

        private readonly Action? _changed;
        private readonly bool _isReadOnly;
        private string _comment;
        private bool _isDetached;
        private string _originalComment;
        private WorkItemRelation _relation;

        /// <param name="relation">The relation that describes the attached file.</param>
        /// <param name="index">The position of the relation on the server, or -1 when it is not saved.</param>
        /// <param name="changed">The action to run when the comment changes. An attachment without one is read-only.</param>
        internal Attachment(WorkItemRelation relation, int index, Action? changed)
        {
            _relation = relation ?? throw new ArgumentNullException(nameof(relation));
            Index = index;
            _changed = changed;
            _isReadOnly = changed == null;
            _originalComment = RelationTypes.GetString(relation.Attributes, RelationTypes.CommentAttribute) ?? string.Empty;
            _comment = _originalComment;
        }

        public DateTime AttachedTime => RelationTypes.GetUtcDateTime(_relation.Attributes, "authorizedDate");

        public string Comment
        {
            get => _comment;
            set
            {
                if (_isReadOnly) throw new InvalidOperationException("The history of a work item cannot be changed.");

                if (_isDetached) throw new InvalidOperationException("The work item does not have this attachment any more.");

                var comment = value ?? string.Empty;
                if (comment.Length > MaximumCommentLength)
                {
                    throw new ArgumentException($"An attachment comment cannot be longer than {MaximumCommentLength} characters.", nameof(value));
                }

                _comment = comment;
                _changed!();
            }
        }

        public DateTime CreationTime => RelationTypes.GetUtcDateTime(_relation.Attributes, "resourceCreatedDate");

        public string Extension => Path.GetExtension(Name);

        public bool IsSaved => Index >= 0;

        public DateTime LastWriteTime => RelationTypes.GetUtcDateTime(_relation.Attributes, "resourceModifiedDate");

        public long Length => RelationTypes.GetInt64(_relation.Attributes, "resourceSize");

        public string Name => RelationTypes.GetString(_relation.Attributes, RelationTypes.NameAttribute) ?? string.Empty;

        public Uri Uri => new Uri(_relation.Url, UriKind.Absolute);

        internal int Index { get; private set; }

        internal WorkItemRelation Relation => _relation;

        internal bool IsCommentDirty => !string.Equals(_comment, _originalComment, StringComparison.Ordinal);

        /// <summary>Marks an attachment that the work item lost, so that a later change is not lost without an error.</summary>
        internal void Detach() => _isDetached = true;

        /// <summary>Shows the relation of the server and discards the changed comment.</summary>
        internal void Refresh(WorkItemRelation relation, int index)
        {
            _relation = relation;
            Index = index;
            _originalComment = RelationTypes.GetString(relation.Attributes, RelationTypes.CommentAttribute) ?? string.Empty;
            _comment = _originalComment;
            _isDetached = false;
        }

        internal void RestoreComment(string comment)
        {
            _comment = comment;
            _isDetached = false;
        }

        /// <summary>Creates a relation that attaches the same file to another work item.</summary>
        internal WorkItemRelation ToNewRelation()
        {
            return new WorkItemRelation
            {
                Rel = RelationTypes.AttachedFile,
                Url = _relation.Url,
                Attributes = new Dictionary<string, object>
                {
                    [RelationTypes.NameAttribute] = Name,
                    [RelationTypes.CommentAttribute] = Comment
                }
            };
        }
    }
}
