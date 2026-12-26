using System;
using System.Collections.Generic;
using System.Diagnostics.Contracts;
using System.Diagnostics;
using System.Linq;
using Microsoft.TeamFoundation.WorkItemTracking.WebApi.Models;
using Microsoft.VisualStudio.Services.WebApi;

namespace Qwiq.Client.Rest
{
    internal class WorkItemType : Qwiq.WorkItemType
    {
        private readonly Microsoft.TeamFoundation.WorkItemTracking.WebApi.Models.WorkItemType _type;
        private IFieldDefinitionCollection? _fdc;
        private readonly Lazy<Dictionary<string, HashSet<string>>> _dependentFields;
        private HashSet<string>? _requiredFields;

        internal WorkItemType(
            Microsoft.TeamFoundation.WorkItemTracking.WebApi.Models.WorkItemType type,
            WorkItemStore store,
            string projectName)
            : base(
                type.Name,
                type.Description,
                null!)
        {
            Contract.Requires(type != null);

            _type = type ?? throw new ArgumentNullException(nameof(type));
            ArgumentNullException.ThrowIfNull(store);
            ProjectName = projectName ?? throw new ArgumentNullException(nameof(projectName));

            _dependentFields = new Lazy<Dictionary<string, HashSet<string>>>(() => ReadDependentFields(store));

            WorkItemFactory = () =>
            {
                var item = store.CreateWorkItem(this, ProjectName);
                return store.Configuration.ProxyCreationEnabled ? item.AsProxy() : item;
            };
        }

        /// <inheritdoc />
        public override IFieldDefinitionCollection FieldDefinitions => _fdc ?? (_fdc = new FieldDefinitionCollection(_type.Fields));

        internal string ProjectName { get; }

        /// <summary>Gets the fields that the rules can change when the specified field changes.</summary>
        internal IReadOnlyCollection<string> GetDependentFields(string referenceName)
        {
            return _dependentFields.Value.TryGetValue(referenceName, out var fields) ? fields : Array.Empty<string>();
        }

        /// <summary>Returns a value that indicates if the field must have a value in every state.</summary>
        internal bool IsRequired(string referenceName)
        {
            _requiredFields ??= new HashSet<string>(
                _type.Fields.Where(f => f.AlwaysRequired).Select(f => f.ReferenceName),
                StringComparer.OrdinalIgnoreCase);
            return _requiredFields.Contains(referenceName);
        }

        private Dictionary<string, HashSet<string>> ReadDependentFields(WorkItemStore store)
        {
            var result = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
            List<WorkItemTypeFieldWithReferences> fields;
            try
            {
                fields = store.NativeWorkItemStore!.Value
                              .GetWorkItemTypeFieldsWithReferencesAsync(ProjectName, _type.Name, WorkItemTypeFieldsExpandLevel.DependentFields)
                              .GetAwaiter()
                              .GetResult();
            }
            catch (VssResourceNotFoundException ex)
            {
                // An older server does not have this resource. ApplyRules still shows the values that the rules set.
                Trace.TraceWarning($"The server does not give the dependent fields of '{_type.Name}': {ex.Message}");
                return result;
            }

            // The server lists each pair of fields in both directions
            foreach (var field in fields.Where(f => f.DependentFields != null))
            {
                result[field.ReferenceName] = new HashSet<string>(field.DependentFields.Select(f => f.ReferenceName), StringComparer.OrdinalIgnoreCase);
            }

            return result;
        }

        [ContractInvariantMethod]
        private void ObjectInvariant()
        {
            Contract.Invariant(_type != null);
        }
    }
}
