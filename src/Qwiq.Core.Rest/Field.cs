using System;

namespace Qwiq.Client.Rest
{
    /// <summary>
    /// A field of the current revision of a work item. The work item tracks the changes.
    /// </summary>
    internal class Field : Qwiq.Field
    {
        private readonly WorkItem _workItem;

        internal Field(WorkItem workItem, IFieldDefinition fieldDefinition)
            : base(workItem, fieldDefinition)
        {
            _workItem = workItem ?? throw new ArgumentNullException(nameof(workItem));
        }

        public override bool IsChangedByUser => _workItem.IsFieldChangedByUser(FieldDefinition.ReferenceName);

        public override bool IsDirty => _workItem.IsFieldDirty(FieldDefinition.ReferenceName);

        public override bool IsEditable => _workItem.IsFieldEditable(FieldDefinition.ReferenceName);

        public override bool IsRequired => _workItem.IsFieldRequired(FieldDefinition.ReferenceName);

        public override object? OriginalValue => _workItem.GetOriginalValue(FieldDefinition.ReferenceName);

        public override ValidationState ValidationState => _workItem.GetFieldState(FieldDefinition.ReferenceName);
    }
}
