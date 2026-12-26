using System;
using System.Collections.Generic;
using System.Diagnostics.Contracts;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

using Microsoft.TeamFoundation.WorkItemTracking.WebApi;
using Microsoft.TeamFoundation.WorkItemTracking.WebApi.Models;
using Microsoft.VisualStudio.Services.Common;
using Microsoft.VisualStudio.Services.WebApi;
using Microsoft.VisualStudio.Services.WebApi.Patch;
using Microsoft.VisualStudio.Services.WebApi.Patch.Json;

using ServerWorkItem = Microsoft.TeamFoundation.WorkItemTracking.WebApi.Models.WorkItem;
using ServerWorkItemExpand = Microsoft.TeamFoundation.WorkItemTracking.WebApi.Models.WorkItemExpand;

namespace Qwiq.Client.Rest
{
    /// <summary>
    /// A work item that reads and writes through the REST API.
    /// </summary>
    /// <remarks>
    /// The work item keeps the server values and the local changes apart, so it can report what changed,
    /// discard the changes, and send only the changes. The server evaluates the rules of the work item type.
    /// </remarks>
    internal class WorkItem : Qwiq.WorkItem, IWorkItem
    {
        private const string InvalidTreeNameCode = "TF401347";
        private const int MaximumMergeAttempts = 5;
        private const int MaximumStringLength = 255;
        private const int RevisionPageSize = 200;

        /// <remarks>
        /// TF401326: Invalid field status 'InvalidType' for field 'Contoso.Effort'.
        /// TF401347: Invalid tree name given for work item 5, field 'System.AreaPath'.
        /// </remarks>
        private static readonly Regex InvalidFieldRegex = new Regex(
            "(?<code>TF401326|TF401347):[^']*('(?<status>\\w+)'[^']*)?'(?<field>[\\w.]+)'",
            RegexOptions.Compiled | RegexOptions.CultureInvariant,
            TimeSpan.FromSeconds(1));

        private static readonly Regex NodeLevelRegex = new Regex(
            "^System\\.(NodeName|(?<tree>Area|Iteration)Level(?<level>[1-7]))$",
            RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase,
            TimeSpan.FromSeconds(1));

        /// <summary>Fields that the server calculates. The SOAP client also rejects changes to these fields.</summary>
        private static readonly HashSet<string> ComputedFields = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            CoreFieldRefNames.AttachedFileCount,
            CoreFieldRefNames.AuthorizedAs,
            CoreFieldRefNames.AuthorizedDate,
            CoreFieldRefNames.ExternalLinkCount,
            CoreFieldRefNames.HyperlinkCount,
            CoreFieldRefNames.Id,
            CoreFieldRefNames.NodeName,
            CoreFieldRefNames.RelatedLinkCount,
            CoreFieldRefNames.Rev,
            CoreFieldRefNames.RevisedDate,
            CoreFieldRefNames.TeamProject,
            CoreFieldRefNames.Watermark,
            CoreFieldRefNames.WorkItemType
        };

        /// <summary>Fields that the server can set for each revision, also when only a link changed.</summary>
        private static readonly HashSet<string> RevisionFields = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            CoreFieldRefNames.ChangedBy,
            CoreFieldRefNames.ChangedDate,
            "System.PersonId"
        };

        /// <summary>Fields that <see cref="Copy()"/> does not copy. The list matches the SOAP client.</summary>
        private static readonly HashSet<string> NotCloneableFields = new HashSet<string>(ComputedFields, StringComparer.OrdinalIgnoreCase)
        {
            CoreFieldRefNames.AreaId,
            CoreFieldRefNames.ChangedBy,
            CoreFieldRefNames.ChangedDate,
            CoreFieldRefNames.CreatedBy,
            CoreFieldRefNames.CreatedDate,
            CoreFieldRefNames.History,
            CoreFieldRefNames.IterationId,
            CoreFieldRefNames.Reason,
            CoreFieldRefNames.State
        };

        /// <summary>Pairs of fields that hold the path and the ID of the same node.</summary>
        private static readonly Dictionary<string, string> NodeFieldPairs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            [CoreFieldRefNames.AreaId] = CoreFieldRefNames.AreaPath,
            [CoreFieldRefNames.AreaPath] = CoreFieldRefNames.AreaId,
            [CoreFieldRefNames.IterationId] = CoreFieldRefNames.IterationPath,
            [CoreFieldRefNames.IterationPath] = CoreFieldRefNames.IterationId
        };

        private readonly Dictionary<string, object?> _changes = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        private readonly Func<string, IWorkItemLinkType> _linkFunc;
        private readonly Dictionary<string, object?> _ruleValues = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        private readonly WorkItemStore? _store;
        private List<Attachment>? _attachments;
        private IFieldCollection? _fields;
        private Dictionary<string, ValidationState>? _invalidFields;
        private bool _isOpen;
        private ServerWorkItem _item;
        private LinkCollection? _links;
        private HashSet<string>? _loadedFields;
        private bool _relationsLoaded = true;
        private bool _rulesApplied;
        private IReadOnlyList<IRevision>? _revisions;
        private string? _url;

        public WorkItem(
            ServerWorkItem item,
            IWorkItemType wit,
            Func<string, IWorkItemLinkType> linkFunc,
            WorkItemStore? store = null)
            : base(wit)
        {
            Contract.Requires(item != null);
            Contract.Requires(wit != null);
            Contract.Requires(linkFunc != null);

            _item = item ?? throw new ArgumentNullException(nameof(item));
            _linkFunc = linkFunc ?? throw new ArgumentNullException(nameof(linkFunc));
            _store = store;
            _url = _item.Url;

            // A work item that is not saved has no URL
            if (_item.Id.GetValueOrDefault() != 0) _ = new Uri(_item.Url, UriKind.Absolute);
        }

        public WorkItem(
            ServerWorkItem item,
            Lazy<IWorkItemType> wit,
            Func<string, IWorkItemLinkType> linkFunc,
            WorkItemStore? store = null)
            : base(wit)
        {
            Contract.Requires(item != null);
            Contract.Requires(wit != null);
            Contract.Requires(linkFunc != null);

            _item = item ?? throw new ArgumentNullException(nameof(item));
            _linkFunc = linkFunc ?? throw new ArgumentNullException(nameof(linkFunc));
            _store = store;
            _url = _item.Url;
        }

        public override int AttachedFileCount => GetRelationCount(CoreFieldRefNames.AttachedFileCount);

        public override IEnumerable<IAttachment> Attachments => AttachmentList;

        public override int ExternalLinkCount => GetRelationCount(CoreFieldRefNames.ExternalLinkCount);

        public override IFieldCollection Fields => _fields ??= new FieldCollection(
                                                       this,
                                                       Type.FieldDefinitions,
                                                       (r, d) => new Field(this, d));

        public override int HyperlinkCount => GetRelationCount(CoreFieldRefNames.HyperlinkCount);

        public override int Id => _item.Id.GetValueOrDefault(0);

        public override bool IsDirty => IsNew
                                        || _changes.Count > 0
                                        || _ruleValues.Count > 0
                                        || (_links?.IsDirty ?? false)
                                        || (_attachments?.Exists(a => !a.IsSaved || a.IsCommentDirty) ?? false);

        public override ICollection<ILink> Links => LinkList;

        public override int RelatedLinkCount => GetRelationCount(CoreFieldRefNames.RelatedLinkCount);

        public override int Rev => _item.Rev.GetValueOrDefault(0);

        public override IEnumerable<IRevision> Revisions => _revisions ??= ReadRevisions();

        public override string Url => _url!;

        /// <summary>
        /// Gets or sets the fields that the server returned. It is <see langword="null"/> when the server returned all fields.
        /// </summary>
        internal IEnumerable<string>? LoadedFields
        {
            get => _loadedFields;
            set => _loadedFields = value == null ? null : new HashSet<string>(value, StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Gets or sets a value that indicates if the server returned the relations of the work item.
        /// </summary>
        internal bool RelationsLoaded
        {
            get => _relationsLoaded;
            set => _relationsLoaded = value;
        }

        private List<Attachment> AttachmentList
        {
            get
            {
                if (_attachments == null)
                {
                    EnsureRelations();
                    _attachments = ReadAttachments(_item.Relations, ClearValidation);
                }

                return _attachments;
            }
        }

        internal Func<string, string?, IHyperlink>? HyperlinkFunc => _store == null ? null : _store.CreateHyperlink;

        private bool IsNew => Id == 0;

        private LinkCollection LinkList
        {
            get
            {
                if (_links == null)
                {
                    EnsureRelations();
                    _links = new LinkCollection(
                        _item.Relations,
                        _linkFunc,
                        () => Id,
                        ClearValidation,
                        HyperlinkFunc);
                }

                return _links;
            }
        }

        private string ProjectName => ReadValue(_item, CoreFieldRefNames.TeamProject)?.ToString()
                                      ?? throw new InvalidOperationException($"Field '{CoreFieldRefNames.TeamProject}' is required.");

        private WorkItemStore Store => _store ?? throw new InvalidOperationException("The work item is not connected to a work item store.");

        public override object? this[string name]
        {
            get => base[name];
            set
            {
                ArgumentNullException.ThrowIfNull(name);

                // The base class writes the value twice. The second time it uses the name as given,
                // which can be the friendly name. That would record a change to a field that does not exist.
                try
                {
                    Fields[name].Value = value;
                }
                catch (NotSupportedException)
                {
                    SetValue(name, value);
                }
            }
        }

        /// <summary>
        /// Asks the server to apply the rules of the work item type to the local changes, and shows the values that the rules set.
        /// </summary>
        /// <param name="doNotUpdateChangedBy">
        /// <see langword="true"/> to keep the current value of <see cref="IWorkItemCommon.ChangedBy"/>.
        /// </param>
        public override void ApplyRules(bool doNotUpdateChangedBy = false)
        {
            if (!IsDirty) return;

            _ruleValues.Clear();
            _rulesApplied = true;
            var result = RunServerValidation();
            if (result == null) return;

            // The response does not have a field that a rule cleared, so compare the fields of both
            EnsureAllFields();
            foreach (var name in result.Fields.Keys.Union(_item.Fields.Keys, StringComparer.OrdinalIgnoreCase).ToList())
            {
                var isChangedBy = string.Equals(name, CoreFieldRefNames.ChangedBy, StringComparison.OrdinalIgnoreCase);
                if (isChangedBy ? doNotUpdateChangedBy : IsReadOnlyField(name) && !DependsOnChange(name)) continue;
                if (_changes.ContainsKey(name) || IsHistory(name)) continue;

                // The server sets these dates when it saves. Until then a field keeps its value, as with the SOAP client.
                if (string.Equals(name, CoreFieldRefNames.ChangedDate, StringComparison.OrdinalIgnoreCase)) continue;
                if (result.Fields.TryGetValue(name, out var serverValue) && RelationTypes.IsEmptyDate(serverValue)) continue;

                var value = ReadValue(result, name);
                if (!AreEqual(value, GetOriginalValue(name))) _ruleValues[name] = value;
            }
        }

        public override void Close()
        {
            if (IsNew) return;

            DiscardChanges();
            _revisions = null;
            _isOpen = false;
        }

        public override IWorkItem Copy() => Copy(Type);

        public IWorkItem Copy(IWorkItemType targetType) => Copy(targetType, WorkItemCopyFlags.CopyLinks);

        public IWorkItem Copy(IWorkItemType targetType, WorkItemCopyFlags flags)
        {
            ArgumentNullException.ThrowIfNull(targetType);

            var projectName = (targetType as WorkItemType)?.ProjectName ?? ProjectName;
            var copy = Store.CreateWorkItem(targetType, projectName);
            var isSameProject = string.Equals(projectName, ProjectName, StringComparison.OrdinalIgnoreCase);

            foreach (var name in targetType.FieldDefinitions.Select(d => d.ReferenceName).Where(CanCopy))
            {
                var value = GetValue(name);
                if (!IsEmpty(value)) copy.SetValue(name, value);
            }

            bool CanCopy(string name)
            {
                return !NotCloneableFields.Contains(name)
                       && !IsReadOnlyField(name)
                       && (isSameProject || !NodeFieldPairs.ContainsKey(name))
                       && Type.FieldDefinitions.Contains(name);
            }

            copy.SetValue(
                CoreFieldRefNames.History,
                IsNew
                    ? "Copied from new work item"
                    : string.Format(
                        CultureInfo.InvariantCulture,
                        "Copied from <a href='x-mvwit:workitem/{0}'>{1} {0}</a>.",
                        Id,
                        Type.Name));

            if ((flags & WorkItemCopyFlags.CopyFiles) != 0)
            {
                copy.AttachmentList.AddRange(AttachmentList.Select(a => new Attachment(a.ToNewRelation(), -1, copy.ClearValidation)));
            }

            if ((flags & WorkItemCopyFlags.CopyLinks) != 0)
            {
                // A work item can have only one parent, so the copy cannot take the children
                foreach (var link in LinkList.Where(link => !IsLinkToChild(link))) copy.LinkList.Add(link);
            }

            if (!IsNew)
            {
                var source = new RelatedLink(Id);
                if (!copy.LinkList.Contains(source)) copy.LinkList.Add(source);
            }

            copy.RemoveRejectedCopies();
            return Store.Configuration.ProxyCreationEnabled ? copy.AsProxy() : copy;
        }

        public override IHyperlink CreateHyperlink(string location)
        {
            return _store?.CreateHyperlink(location, null) ?? new Hyperlink(location);
        }

        public override IRelatedLink CreateRelatedLink(int relatedWorkItemId, IWorkItemLinkTypeEnd? linkTypeEnd = null)
        {
            return new RelatedLink(relatedWorkItemId, linkTypeEnd ?? _linkFunc(CoreLinkTypeReferenceNames.Related).ForwardEnd);
        }

        public override bool IsValid() => GetInvalidFields().Count == 0;

        /// <summary>
        /// Reads the latest revision from the server, unless the work item is new, open, or has local changes.
        /// </summary>
        public override void Open()
        {
            if (IsNew || _isOpen) return;

            if (!IsDirty) TakeServerItem(ReadLatest());
            _isOpen = true;
        }

        /// <summary>
        /// Reads the fields that the query did not return.
        /// </summary>
        public override void PartialOpen()
        {
            if (IsNew || _isOpen) return;
            EnsureAllFields();
        }

        public override void Reset() => DiscardChanges();

        public override void Save() => Save(SaveFlags.None);

        public override void Save(SaveFlags saveFlags)
        {
            if (!IsDirty) return;

            for (var attempt = 1; ; attempt++)
            {
                try
                {
                    TakeServerItem(SendChanges(validateOnly: false));
                    _isOpen = true;
                    return;
                }
                catch (VssServiceException ex) when (IsRevisionConflict(ex))
                {
                    if (saveFlags == SaveFlags.None || attempt == MaximumMergeAttempts)
                    {
                        throw new ItemAlreadyUpdatedOnServerException(ConflictMessage(), Array.Empty<IFieldConflict>(), ex);
                    }

                    MergeLatest(saveFlags, ex);

                    // Another user already made the same changes
                    if (!IsDirty) return;
                }
                catch (VssServiceException ex) when (TryReadFieldErrors(ex, out var errors))
                {
                    _invalidFields = errors;

                    // The SOAP client reports the conflict when it cannot save the merged work item
                    if (attempt > 1) throw new ItemAlreadyUpdatedOnServerException(ConflictMessage(), Array.Empty<IFieldConflict>(), ex);
                    throw new ValidationException(ex.Message, ex);
                }
                catch (VssServiceException ex) when (IsRejection(ex))
                {
                    if (attempt > 1) throw new ItemAlreadyUpdatedOnServerException(ConflictMessage(), Array.Empty<IFieldConflict>(), ex);
                    throw new ServerRejectedChangesException(ex);
                }
            }
        }

        public override IEnumerable<IField> Validate()
        {
            return GetInvalidFields()
                   .Keys
                   .Where(name => Type.FieldDefinitions.Contains(name))
                   .Select(name => Fields[name])
                   .ToList();
        }

        internal static List<Attachment> ReadAttachments(IList<WorkItemRelation>? relations, Action? changed)
        {
            var attachments = new List<Attachment>();
            if (relations == null) return attachments;

            for (var i = 0; i < relations.Count; i++)
            {
                if (RelationTypes.Is(relations[i].Rel, RelationTypes.AttachedFile))
                {
                    attachments.Add(new Attachment(relations[i], i, changed));
                }
            }

            return attachments;
        }

        /// <summary>Reads a field value in the form that Qwiq shows. Identities become "Name &lt;account&gt;".</summary>
        internal static object? ReadValue(ServerWorkItem item, string name)
        {
            item.Fields.TryGetValue(name, out object? value);
            return value switch
            {
                IdentityRef identityRef => FormatIdentityRef(identityRef),
                DateTime dateTime => RelationTypes.ToLocal(dateTime),
                _ => value,
            };
        }

        internal ValidationState GetFieldState(string name)
        {
            // A value that came from the server is valid
            if (!IsDirty) return ValidationState.Valid;
            return GetInvalidFields().TryGetValue(name, out var state) ? state : ValidationState.Valid;
        }

        internal object? GetOriginalValue(string name)
        {
            EnsureField(name);
            return ToFieldValue(name, ReadValue(_item, name));
        }

        /// <summary>Shows an empty text for a text field without a value, as the SOAP client does. Other fields have no value.</summary>
        internal object? ToFieldValue(string name, object? value) => value ?? (IsTextField(name) ? string.Empty : null);

        internal bool IsFieldChangedByUser(string name) => _changes.ContainsKey(name);

        internal bool IsFieldDirty(string name)
        {
            UpdateDependentField(name);
            return HasUpdate(name) || (NodeFieldPairs.TryGetValue(name, out var pair) && HasUpdate(pair));

            bool HasUpdate(string field) => _changes.ContainsKey(field) || _ruleValues.ContainsKey(field);
        }

        internal bool IsFieldEditable(string name) => !IsReadOnlyField(name);

        internal bool IsFieldRequired(string name) => (Type as WorkItemType)?.IsRequired(name) ?? false;

        protected override object? GetValue(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;

            if (_changes.TryGetValue(name, out var value)) return ToFieldValue(name, value is DateTime dateTime ? RelationTypes.ToLocal(dateTime) : value);
            if (TryGetNodeNameAtLevel(name, out var nodeName)) return nodeName;
            UpdateDependentField(name);
            if (_ruleValues.TryGetValue(name, out value)) return ToFieldValue(name, value);
            if (NodeFieldPairs.TryGetValue(name, out var pair) && _changes.TryGetValue(pair, out var pairValue))
            {
                // The SOAP client keeps the last value when the node does not exist
                return FindNodeValue(name, pairValue) ?? GetOriginalValue(name);
            }

            value = GetOriginalValue(name);

            // The REST API does not return the counts
            return value ?? (IsRelationCount(name) && _relationsLoaded ? CountRelations(name) : null);
        }

        protected override void SetValue(string name, object? value)
        {
            if (string.IsNullOrEmpty(name)) return;

            value = ConvertValue(name, value);

            // A rule can set this field on the server, so send the value even when it is the original one
            var dependsOnChange = !_changes.ContainsKey(name) && DependsOnChange(name);
            var hasWrongType = HasWrongType(name, value);
            if (!dependsOnChange && !hasWrongType && !IsHistory(name) && AreEqual(value, GetValue(name))) return;
            if (IsReadOnlyField(name)) throw new ValidationException($"The field '{name}' is read-only.");

            // The SOAP client also rejects an ID without a node here. It reports a path without a node when it validates.
            if (_store != null && IsNodeId(name) && (value == null || !IsNumber(value) || FindNodeValue(NodeFieldPairs[name], value) == null))
            {
                throw new ValidationException($"The field '{name}' does not accept the ID '{value}'. The project does not have this node.");
            }

            // The path and the ID name the same node, so the last one that the caller sets wins
            if (NodeFieldPairs.TryGetValue(name, out var pair)) _changes.Remove(pair);

            if (!dependsOnChange && !hasWrongType && (IsHistory(name) ? IsEmpty(value) : AreEqual(value, GetOriginalValue(name)))) _changes.Remove(name);
            else _changes[name] = value;

            // The rules can give other results for the new value
            _ruleValues.Clear();
            _rulesApplied = false;
            ClearValidation();
        }

        private static bool AreEqual(object? left, object? right)
        {
            if (IsEmpty(left) || IsEmpty(right)) return IsEmpty(left) && IsEmpty(right);
            if (IsNumber(left!) && IsNumber(right!))
            {
                return Convert.ToDouble(left, CultureInfo.InvariantCulture).Equals(Convert.ToDouble(right, CultureInfo.InvariantCulture));
            }

            if (left is DateTime x && right is DateTime y) return ToUtc(x) == ToUtc(y);
            return Equals(left, right);
        }

        private static string? FormatIdentityRef(IdentityRef identityRef)
        {
            var displayName = identityRef.DisplayName;
            var uniqueName = identityRef.UniqueName;

            if (string.IsNullOrEmpty(displayName)) return uniqueName;

            if (string.IsNullOrEmpty(uniqueName) || displayName.Equals(uniqueName, StringComparison.OrdinalIgnoreCase))
            {
                return displayName;
            }

            return $"{displayName} <{uniqueName}>";
        }

        private static Type? GetSystemType(FieldType? type)
        {
            switch (type)
            {
                case FieldType.Integer:
                case FieldType.PicklistInteger:
                    return typeof(int);

                case FieldType.Double:
                case FieldType.PicklistDouble:
                    return typeof(double);

                case FieldType.DateTime:
                    return typeof(DateTime);

                case FieldType.Boolean:
                    return typeof(bool);

                case FieldType.String:
                case FieldType.PlainText:
                case FieldType.Html:
                case FieldType.History:
                case FieldType.TreePath:
                case FieldType.PicklistString:
                    return typeof(string);

                default:
                    return null;
            }
        }

        /// <summary>Applies the character rule of the SOAP client: no broken surrogate pairs, and no control characters in a short text.</summary>
        private static bool HasValidCharacters(string text, bool isLongText)
        {
            for (var i = 0; i < text.Length; i++)
            {
                if (char.IsSurrogatePair(text, i)) i++;
                else if (char.IsSurrogate(text[i])) return false;
                else if (!isLongText && char.IsControl(text[i]) && text[i] is not ('\r' or '\n' or '\t')) return false;
            }

            return true;
        }

        private static bool IsEmpty(object? value) => value == null || (value is string text && text.Length == 0);

        private static bool IsHistory(string name) => string.Equals(name, CoreFieldRefNames.History, StringComparison.OrdinalIgnoreCase);

        private static bool IsNodeId(string name)
        {
            return string.Equals(name, CoreFieldRefNames.AreaId, StringComparison.OrdinalIgnoreCase)
                   || string.Equals(name, CoreFieldRefNames.IterationId, StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsNumber(object value)
        {
            return value is int || value is long || value is double || value is float || value is decimal || value is short || value is byte;
        }

        private static bool IsRejection(VssServiceException exception)
        {
            // A server failure is not a rejection. The caller can send the same changes again.
            return !(exception is VssServiceResponseException response) || (int)response.HttpStatusCode < 500;
        }

        private static bool IsRelationCount(string name)
        {
            return string.Equals(name, CoreFieldRefNames.AttachedFileCount, StringComparison.OrdinalIgnoreCase)
                   || string.Equals(name, CoreFieldRefNames.ExternalLinkCount, StringComparison.OrdinalIgnoreCase)
                   || string.Equals(name, CoreFieldRefNames.HyperlinkCount, StringComparison.OrdinalIgnoreCase)
                   || string.Equals(name, CoreFieldRefNames.RelatedLinkCount, StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsRevisionConflict(VssServiceException exception)
        {
            // TF26071: This work item has been changed by someone else since you opened it.
            return exception is TestPatchOperationFailedException
                   || Regex.IsMatch(exception.Message, "TF26071", RegexOptions.CultureInvariant);
        }

        private static ValidationState ToValidationState(FieldStatusFlags flags)
        {
            if ((flags & FieldStatusFlags.InvalidEmpty) != 0) return ValidationState.InvalidEmpty;
            if ((flags & FieldStatusFlags.InvalidNotEmpty) != 0) return ValidationState.InvalidNotEmpty;
            if ((flags & FieldStatusFlags.InvalidFormat) != 0) return ValidationState.InvalidFormat;
            if ((flags & FieldStatusFlags.InvalidListValue) != 0) return ValidationState.InvalidListValue;
            if ((flags & FieldStatusFlags.InvalidOldValue) != 0) return ValidationState.InvalidOldValue;
            if ((flags & FieldStatusFlags.InvalidNotOldValue) != 0) return ValidationState.InvalidNotOldValue;
            if ((flags & FieldStatusFlags.InvalidEmptyOrOldValue) != 0) return ValidationState.InvalidEmptyOrOldValue;
            if ((flags & FieldStatusFlags.InvalidNotEmptyOrOldValue) != 0) return ValidationState.InvalidNotEmptyOrOldValue;
            if ((flags & FieldStatusFlags.InvalidValueInOtherField) != 0) return ValidationState.InvalidValueInOtherField;
            if ((flags & FieldStatusFlags.InvalidValueNotInOtherField) != 0) return ValidationState.InvalidValueNotInOtherField;
            if ((flags & FieldStatusFlags.InvalidDate) != 0) return ValidationState.InvalidDate;
            if ((flags & FieldStatusFlags.InvalidTooLong) != 0) return ValidationState.InvalidTooLong;
            if ((flags & FieldStatusFlags.InvalidType) != 0) return ValidationState.InvalidType;
            if ((flags & FieldStatusFlags.InvalidComputedField) != 0) return ValidationState.InvalidComputedField;
            if ((flags & (FieldStatusFlags.InvalidPath | FieldStatusFlags.InvalidID)) != 0) return ValidationState.InvalidPath;
            if ((flags & FieldStatusFlags.InvalidSpecialChars) != 0) return ValidationState.InvalidCharacters;
            return ValidationState.InvalidUnknown;
        }

        private static DateTime ToUtc(DateTime value)
        {
            return value.Kind == DateTimeKind.Unspecified ? DateTime.SpecifyKind(value, DateTimeKind.Local).ToUniversalTime() : value.ToUniversalTime();
        }

        /// <summary>Reads the fields that the server rejected.</summary>
        private static bool TryReadFieldErrors(VssServiceException exception, out Dictionary<string, ValidationState> errors)
        {
            errors = new Dictionary<string, ValidationState>(StringComparer.OrdinalIgnoreCase);

            if (exception is RuleValidationException ruleException)
            {
                var details = ruleException.RuleValidationErrors?.ToList();
                if (details == null || details.Count == 0) details = new List<RuleValidationException> { ruleException };

                foreach (var error in details)
                {
                    // The server can report a rule that has no field. Keep it, so the work item is not valid.
                    errors[error.FieldReferenceName ?? string.Empty] = ToValidationState(error.FieldStatusFlags);
                }

                return true;
            }

            // The server checks the type of a value and the path of a node before it applies the rules.
            // It reports these errors one at a time, and only the message has the field name.
            var match = InvalidFieldRegex.Match(exception.Message);
            if (!match.Success) return false;

            var state = match.Groups["code"].Value == InvalidTreeNameCode
                            ? ValidationState.InvalidPath
                            : Enum.TryParse(match.Groups["status"].Value, true, out FieldStatusFlags flags)
                                ? ToValidationState(flags)
                                : ValidationState.InvalidUnknown;
            errors[match.Groups["field"].Value] = state;
            return true;
        }

        private JsonPatchDocument BuildPatch(bool validateOnly)
        {
            var patch = new JsonPatchDocument();

            // Reject the save when another user changed the work item. Validation does not need this check.
            if (!IsNew && !validateOnly) Append(Operation.Test, "/rev", Rev);

            foreach (var change in _changes)
            {
                var path = "/fields/" + change.Key;

                // An empty text clears the field. Without it, the server gives a new work item the default value.
                Append(Operation.Add, path, IsEmpty(change.Value) ? string.Empty : change.Value);
            }

            // The server rejects an empty patch, so send a default value for a new work item without changes
            if (IsNew && patch.Count == 0) Append(Operation.Add, "/fields/" + CoreFieldRefNames.AreaPath, ReadValue(_item, CoreFieldRefNames.AreaPath) ?? ProjectName);

            if (_attachments != null)
            {
                foreach (var attachment in _attachments)
                {
                    if (!attachment.IsSaved) Append(Operation.Add, "/relations/-", attachment.ToNewRelation());
                    else if (attachment.IsCommentDirty)
                    {
                        Append(
                            Operation.Add,
                            string.Format(CultureInfo.InvariantCulture, "/relations/{0}/attributes/{1}", attachment.Index, RelationTypes.CommentAttribute),
                            attachment.Comment);
                    }
                }
            }

            if (_links != null)
            {
                // Remove from the end, so that a removal does not move the relations that follow in the patch
                foreach (var index in _links.RemovedIndexes.OrderByDescending(i => i))
                {
                    Append(Operation.Remove, string.Format(CultureInfo.InvariantCulture, "/relations/{0}", index), null);
                }

                foreach (var link in _links.Added)
                {
                    Append(Operation.Add, "/relations/-", LinkCollection.ToRelation(link, Store.TeamProjectCollection.Uri));
                }
            }

            return patch;

            void Append(Operation operation, string path, object? value)
            {
                patch.Add(new JsonPatchOperation { Operation = operation, Path = path, Value = value });
            }
        }

        private void ClearValidation() => _invalidFields = null;

        private string ConflictMessage()
        {
            return string.Format(CultureInfo.InvariantCulture, "Work item {0} was changed on the server after it was read. The changes were not saved.", Id);
        }

        /// <summary>Converts a value to the type of the field. A value that cannot be converted stays as it is and is not valid.</summary>
        /// <remarks>The SOAP client also removes the spaces around a text, and shows a text that has only spaces as empty.</remarks>
        private object? ConvertValue(string name, object? value)
        {
            if (value == null) return null;

            var type = GetSystemType(FindField(name)?.Type);
            if (type != null && value.GetType() != type)
            {
                try
                {
                    value = Convert.ChangeType(value, type, CultureInfo.CurrentCulture);
                }
                catch (Exception ex) when (ex is FormatException || ex is OverflowException || ex is InvalidCastException)
                {
                    return value;
                }
            }

            if (value is DateTime date) return ToUtc(date);
            if (!(value is string text)) return value;

            text = text.Trim();
            return text.Length == 0 ? null : text;
        }

        private int CountRelations(string name)
        {
            if (string.Equals(name, CoreFieldRefNames.AttachedFileCount, StringComparison.OrdinalIgnoreCase)) return AttachmentList.Count;

            var type = string.Equals(name, CoreFieldRefNames.ExternalLinkCount, StringComparison.OrdinalIgnoreCase)
                           ? BaseLinkType.ExternalLink
                           : string.Equals(name, CoreFieldRefNames.HyperlinkCount, StringComparison.OrdinalIgnoreCase)
                               ? BaseLinkType.Hyperlink
                               : BaseLinkType.RelatedLink;
            return LinkList.Count(link => link.BaseType == type);
        }

        private bool DependsOnChange(string name)
        {
            return _changes.Count > 0
                   && _store != null
                   && Type is WorkItemType type
                   && _changes.Keys.Any(changed => !string.Equals(changed, name, StringComparison.OrdinalIgnoreCase) && type.GetDependentFields(changed).Contains(name, StringComparer.OrdinalIgnoreCase));
        }

        private void ClearFieldChanges()
        {
            _changes.Clear();
            _ruleValues.Clear();
            _rulesApplied = false;
            ClearValidation();
        }

        private void DiscardChanges()
        {
            ClearFieldChanges();
            RefreshRelations();
        }

        private void EnsureAllFields()
        {
            if (_loadedFields != null) LoadRevision();
        }

        /// <summary>
        /// Reads the full work item when a caller needs a field that the query did not return.
        /// </summary>
        private void EnsureField(string name)
        {
            if (_loadedFields != null && _store != null && !_loadedFields.Contains(name) && !_item.Fields.ContainsKey(name)) LoadRevision();
        }

        private void EnsureRelations()
        {
            if (!_relationsLoaded && _store != null && !IsNew) LoadRevision();
        }

        private WorkItemField? FindField(string name)
        {
            return _store != null && _store.Fields.TryGetValue(name, out var field) ? field : null;
        }

        private object? FindNodeValue(string name, object? pairValue)
        {
            if (_store == null || IsEmpty(pairValue)) return null;

            var isArea = string.Equals(name, CoreFieldRefNames.AreaId, StringComparison.OrdinalIgnoreCase)
                         || string.Equals(name, CoreFieldRefNames.AreaPath, StringComparison.OrdinalIgnoreCase);
            var project = _store.Projects[ProjectName];
            var nodes = isArea ? project.AreaRootNodes : project.IterationRootNodes;

            // The collections do not have the node of the project itself
            if (pairValue is string path)
            {
                var byPath = nodes.FirstOrDefault(n => string.Equals(n.Name, path, StringComparison.OrdinalIgnoreCase));
                if (byPath != null) return byPath.Id;
                return string.Equals(path, ProjectName, StringComparison.OrdinalIgnoreCase) ? (project as Project)?.GetRootNode(isArea).Id : null;
            }

            var id = Convert.ToInt32(pairValue, CultureInfo.InvariantCulture);
            var byId = nodes.FirstOrDefault(n => n.Id == id);
            if (byId != null) return byId.Name;
            return (project as Project)?.GetRootNode(isArea) is { } root && root.Id == id ? root.Name : null;
        }

        private Dictionary<string, ValidationState> GetInvalidFields()
        {
            if (_invalidFields != null) return _invalidFields;
            if (!IsDirty) return _invalidFields = new Dictionary<string, ValidationState>();

            // Do not send values that the server cannot read
            var errors = GetLocalErrors();
            if (errors.Count > 0) return _invalidFields = errors;

            RunServerValidation();
            return _invalidFields!;
        }

        private Dictionary<string, ValidationState> GetLocalErrors()
        {
            var errors = new Dictionary<string, ValidationState>(StringComparer.OrdinalIgnoreCase);
            foreach (var change in _changes)
            {
                var type = FindField(change.Key)?.Type;

                if (HasWrongType(change.Key, change.Value)) errors[change.Key] = ValidationState.InvalidType;
                else if (change.Value is DateTime date && date.Year < RelationTypes.MinimumSqlYear) errors[change.Key] = ValidationState.InvalidDate;
                else if (change.Value is string text)
                {
                    var isLongText = type is FieldType.PlainText or FieldType.Html or FieldType.History;
                    if (!HasValidCharacters(text, isLongText)) errors[change.Key] = ValidationState.InvalidCharacters;
                    else if (type == FieldType.String && text.Length > MaximumStringLength) errors[change.Key] = ValidationState.InvalidTooLong;
                }
            }

            return errors;
        }

        private int GetRelationCount(string name)
        {
            var value = GetOriginalValue(name);
            var hasLocalChanges = _links?.IsDirty == true || _attachments?.Exists(a => !a.IsSaved) == true;
            return value != null && !hasLocalChanges ? Convert.ToInt32(value, CultureInfo.InvariantCulture) : CountRelations(name);
        }

        private bool IsLinkToChild(ILink link)
        {
            return link is IRelatedLink related
                   && related.LinkTypeEnd is { IsForwardLink: true, LinkType: { } linkType }
                   && Store.IsOneToMany(linkType.ReferenceName);
        }

        private bool HasWrongType(string name, object? value)
        {
            var type = GetSystemType(FindField(name)?.Type);
            return value != null && type != null && value.GetType() != type;
        }

        private bool IsTextField(string name) => GetSystemType(FindField(name)?.Type) == typeof(string);

        private bool IsReadOnlyField(string name) => ComputedFields.Contains(name) || (FindField(name)?.ReadOnly ?? false);

        /// <summary>
        /// Reads all fields and relations of the revision that this work item already shows.
        /// </summary>
        private void LoadRevision()
        {
            var client = Store.NativeWorkItemStore!.Value;
            _item = client.GetRevisionAsync(Id, Rev, ServerWorkItemExpand.All).GetAwaiter().GetResult();
            _loadedFields = null;
            _relationsLoaded = true;
        }

        private void MergeLatest(SaveFlags saveFlags, Exception conflict)
        {
            EnsureAllFields();
            var baseline = _item;
            var latest = ReadLatest();

            if ((saveFlags & SaveFlags.MergeAll) == 0 && HasFieldChanges(baseline, latest))
            {
                throw new ItemAlreadyUpdatedOnServerException(ConflictMessage(), Array.Empty<IFieldConflict>(), conflict);
            }

            var conflicts = new List<IFieldConflict>();

            // A comment is added to the history. It does not replace a value.
            foreach (var change in _changes.Where(c => !IsHistory(c.Key)).ToList())
            {
                var serverValue = ReadValue(latest, change.Key);
                var baselineValue = ReadValue(baseline, change.Key);
                if (AreEqual(change.Value, serverValue)) _changes.Remove(change.Key);
                else if (!AreEqual(baselineValue, serverValue))
                {
                    conflicts.Add(new FieldConflict(change.Key, baselineValue, change.Value, serverValue));
                }
            }

            // Copy the changes first, because the collections show the latest revision after SetServerItem
            var removedLinks = _links?.Removed.ToList();
            var addedLinks = _links?.Added.ToList();
            var attachments = _attachments?.Where(a => !a.IsSaved || a.IsCommentDirty).Select(a => (Attachment: a, a.Comment)).ToList();
            _ruleValues.Clear();
            _rulesApplied = false;
            ClearValidation();
            SetServerItem(latest);
            RebaseLinks(removedLinks, addedLinks);
            RebaseAttachments(attachments);

            if (conflicts.Count > 0) throw new ItemAlreadyUpdatedOnServerException(ConflictMessage(), conflicts, conflict);
        }

        private bool HasFieldChanges(ServerWorkItem before, ServerWorkItem after)
        {
            return before.Fields.Keys.Union(after.Fields.Keys, StringComparer.OrdinalIgnoreCase)
                         .Any(name => !IsReadOnlyField(name)
                                      && !IsHistory(name)
                                      && !RevisionFields.Contains(name)
                                      && !AreEqual(ReadValue(before, name), ReadValue(after, name)));
        }

        private ServerWorkItem ReadLatest()
        {
            return Store.NativeWorkItemStore!.Value.GetWorkItemAsync(Id, expand: ServerWorkItemExpand.All).GetAwaiter().GetResult();
        }

        private IReadOnlyList<IRevision> ReadRevisions()
        {
            var revisions = new List<IRevision>();
            if (IsNew) return revisions;

            var client = Store.NativeWorkItemStore!.Value;
            Revision? previous = null;
            List<ServerWorkItem> page;
            do
            {
                page = client.GetRevisionsAsync(Id, RevisionPageSize, revisions.Count, ServerWorkItemExpand.All).GetAwaiter().GetResult();
                foreach (var item in page)
                {
                    previous = new Revision(this, item, revisions.Count, previous, _linkFunc);
                    revisions.Add(previous);
                }
            }
            while (page.Count == RevisionPageSize);

            return revisions;
        }

        /// <remarks>
        /// The SOAP client also writes a changed comment over the comment of another user, and ignores it when the attachment is gone.
        /// </remarks>
        private void RebaseAttachments(List<(Attachment Attachment, string Comment)>? changed)
        {
            if (changed == null) return;

            foreach (var (attachment, comment) in changed)
            {
                if (!attachment.IsSaved) AttachmentList.Add(attachment);
                else if (!AttachmentList.Contains(attachment)) continue;

                attachment.RestoreComment(comment);
            }
        }

        private void RebaseLinks(List<ILink>? removed, List<ILink>? added)
        {
            if (removed == null || added == null) return;

            foreach (var link in removed) LinkList.Remove(link);
            foreach (var link in added.Where(link => !LinkList.Contains(link))) LinkList.Add(link);
        }

        /// <summary>
        /// Gets the value of a field that comes from a changed area or iteration, for example the node name or the second level of the area.
        /// </summary>
        /// <remarks>The server calculates these fields when it saves. The SOAP client shows them immediately.</remarks>
        private bool TryGetNodeNameAtLevel(string name, out string nodeName)
        {
            nodeName = string.Empty;
            var match = NodeLevelRegex.Match(name);
            if (!match.Success) return false;

            var idField = match.Groups["tree"].Value.Equals("Iteration", StringComparison.OrdinalIgnoreCase) ? CoreFieldRefNames.IterationId : CoreFieldRefNames.AreaId;
            var pathField = NodeFieldPairs[idField];
            var path = _changes.TryGetValue(pathField, out var changedPath) && FindNodeValue(idField, changedPath) != null
                           ? changedPath as string
                           : _changes.TryGetValue(idField, out var changedId) ? FindNodeValue(pathField, changedId) as string : null;
            if (string.IsNullOrEmpty(path)) return false;

            var names = path!.Split('\\');
            if (!match.Groups["level"].Success) nodeName = names[names.Length - 1];
            else
            {
                var level = int.Parse(match.Groups["level"].Value, CultureInfo.InvariantCulture);
                if (level <= names.Length) nodeName = names[level - 1];
            }

            return true;
        }

        /// <summary>
        /// Updates the links and attachments in place, because a caller can keep them after a save, as with the SOAP client.
        /// </summary>
        private void RefreshRelations()
        {
            _links?.Refresh(_item.Relations);
            if (_attachments == null) return;

            var previous = _attachments.ToList();
            _attachments.Clear();
            foreach (var latest in ReadAttachments(_item.Relations, ClearValidation))
            {
                var known = previous.Find(a => a.Uri == latest.Uri);
                if (known == null)
                {
                    _attachments.Add(latest);
                    continue;
                }

                previous.Remove(known);
                known.Refresh(latest.Relation, latest.Index);
                _attachments.Add(known);
            }

            foreach (var attachment in previous) attachment.Detach();
        }

        /// <summary>
        /// Removes the copied values that the rules do not allow in a new work item, for example the date when it was closed.
        /// </summary>
        /// <remarks>The SOAP client gets the same result because it applies the rules to the copy.</remarks>
        private void RemoveRejectedCopies()
        {
            const int MaximumPasses = 3;
            for (var pass = 0; pass < MaximumPasses; pass++)
            {
                var rejected = GetInvalidFields()
                               .Where(e => e.Value != ValidationState.InvalidEmpty && _changes.ContainsKey(e.Key))
                               .Select(e => e.Key)
                               .ToList();
                if (rejected.Count == 0) return;

                foreach (var name in rejected) _changes.Remove(name);
                ClearValidation();
            }
        }

        /// <returns>The work item after the server applied its rules, or <see langword="null"/> when a rule rejected the changes.</returns>
        private ServerWorkItem? RunServerValidation()
        {
            try
            {
                var result = SendChanges(validateOnly: true);
                _invalidFields = new Dictionary<string, ValidationState>();
                return result;
            }
            catch (VssServiceException ex) when (TryReadFieldErrors(ex, out var errors))
            {
                _invalidFields = errors;
                return null;
            }
        }

        private ServerWorkItem SendChanges(bool validateOnly)
        {
            var client = Store.NativeWorkItemStore!.Value;
            var patch = BuildPatch(validateOnly);
            var task = IsNew
                           ? client.CreateWorkItemAsync(patch, ProjectName, Type.Name, validateOnly, expand: ServerWorkItemExpand.All)
                           : client.UpdateWorkItemAsync(patch, Id, validateOnly, expand: ServerWorkItemExpand.All);
            return task.GetAwaiter().GetResult();
        }

        private void SetServerItem(ServerWorkItem item)
        {
            _item = item;
            _url = item.Url;
            _loadedFields = null;
            _relationsLoaded = true;
            _revisions = null;
            RefreshRelations();
        }

        private void TakeServerItem(ServerWorkItem item)
        {
            ClearFieldChanges();
            SetServerItem(item);
        }

        /// <summary>
        /// Gets the value that the rules give to a field after another field changed. The SOAP client applies the rules in its own process.
        /// </summary>
        private void UpdateDependentField(string name)
        {
            // The path and the ID of a node come from the project, which does not need the rules
            if (_rulesApplied || NodeFieldPairs.ContainsKey(name) || !DependsOnChange(name)) return;

            ApplyRules(doNotUpdateChangedBy: true);
        }

        [ContractInvariantMethod]
        private void ObjectInvariant()
        {
            Contract.Invariant(_item != null);
        }
    }
}
