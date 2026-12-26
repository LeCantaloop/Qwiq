using Microsoft.TeamFoundation.Core.WebApi;
using Microsoft.TeamFoundation.WorkItemTracking.WebApi;
using Microsoft.TeamFoundation.WorkItemTracking.WebApi.Models;
using Microsoft.VisualStudio.Services.Common;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Qwiq.Client.Rest
{
    internal class WorkItemStore : IWorkItemStore
    {

        private static readonly Regex ImmutableLinkTypeNameRegex =
                new Regex("(?<LinkTypeReferenceName>.*)-(?<Direction>.*)", RegexOptions.Singleline | RegexOptions.Compiled);

        private readonly Lazy<IReadOnlyDictionary<string, WorkItemField>> _fields;

        private readonly Lazy<IQueryFactory> _queryFactory;

        private readonly Lazy<IRegisteredLinkTypeCollection> _registeredLinkTypes;

        private readonly Lazy<IInternalTeamProjectCollection> _tfs;

        private IFieldDefinitionCollection? _fieldDefinitions;

        private IWorkItemLinkTypeCollection? _linkTypes;

        private readonly HashSet<string> _oneToManyLinkTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private IProjectCollection? _projects;

        internal WorkItemStore(Func<IInternalTeamProjectCollection> tpcFactory, Func<WorkItemStore, IQueryFactory> queryFactory)
            : this(tpcFactory, () => tpcFactory()?.GetClient<WorkItemTrackingHttpClient>()!, queryFactory)
        {
        }

        internal WorkItemStore(
            Func<IInternalTeamProjectCollection> tpcFactory,
            Func<WorkItemTrackingHttpClient> wisFactory,
            Func<WorkItemStore, IQueryFactory> queryFactory,
            Qwiq.WorkItemStoreConfiguration? configuration = null)
        {
            ArgumentNullException.ThrowIfNull(tpcFactory);
            ArgumentNullException.ThrowIfNull(wisFactory);
            ArgumentNullException.ThrowIfNull(queryFactory);
            _tfs = new Lazy<IInternalTeamProjectCollection>(tpcFactory);
            NativeWorkItemStore = new Lazy<WorkItemTrackingHttpClient>(wisFactory);
            _queryFactory = new Lazy<IQueryFactory>(() => queryFactory(this));
            Configuration = configuration ?? new WorkItemStoreConfiguration();
            _fields = new Lazy<IReadOnlyDictionary<string, WorkItemField>>(ReadFields);
            _registeredLinkTypes = new Lazy<IRegisteredLinkTypeCollection>(ReadRegisteredLinkTypes);
        }

        public VssCredentials AuthorizedCredentials => TeamProjectCollection.AuthorizedCredentials;

        public ITeamFoundationIdentity AuthorizedIdentity => TeamProjectCollection.AuthorizedIdentity;

        /// <inheritdoc />
        public Qwiq.WorkItemStoreConfiguration Configuration { get; }

        public IFieldDefinitionCollection FieldDefinitions => _fieldDefinitions
                                                              ?? (_fieldDefinitions = new FieldDefinitionCollection(this));

        public IProjectCollection Projects => _projects ?? (_projects = ProjectCollectionFactory());

        public IRegisteredLinkTypeCollection? RegisteredLinkTypes => _registeredLinkTypes.Value;

        public ITeamProjectCollection TeamProjectCollection => _tfs.Value;

        public TimeZone TimeZone => TeamProjectCollection?.TimeZone ?? TimeZone.CurrentTimeZone;

        public IWorkItemLinkTypeCollection WorkItemLinkTypes => _linkTypes ?? (_linkTypes = WorkItemLinkTypeCollectionFactory());

        internal Lazy<WorkItemTrackingHttpClient>? NativeWorkItemStore { get; private set; }

        /// <summary>Gets the fields of the collection by reference name, with the type of each field.</summary>
        internal IReadOnlyDictionary<string, WorkItemField> Fields => _fields.Value;

        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        public IWorkItemCollection Query(string wiql, bool dayPrecision = false)
        {
            // REVIEW: SOAP client catches a ValidationException here
            var query = _queryFactory.Value.Create(wiql, dayPrecision);
            return query.RunQuery();
        }

        public IWorkItemCollection Query(IEnumerable<int> ids, DateTime? asOf = null)
        {
            // Same behavior as SOAP version
            ArgumentNullException.ThrowIfNull(ids);
            var ids2 = (int[])ids.ToArray().Clone();
            if (ids2.Length == 0) return Enumerable.Empty<IWorkItem>().ToWorkItemCollection();

            var query = _queryFactory.Value.Create(ids2, asOf);
            return query.RunQuery();
        }

        public IWorkItem? Query(int id, DateTime? asOf = null)
        {
            return Query(new[] { id }, asOf).SingleOrDefault();
        }

        public IEnumerable<IWorkItemLinkInfo> QueryLinks(string wiql, bool dayPrecision = false)
        {
            // REVIEW: SOAP client catches a ValidationException here
            var query = _queryFactory.Value.Create(wiql, dayPrecision);
            return query.RunLinkQuery();
        }

        /// <summary>Creates a work item that is not saved. The server gives the default values of the type.</summary>
        internal WorkItem CreateWorkItem(IWorkItemType type, string projectName)
        {
            var item = NativeWorkItemStore!.Value.GetWorkItemTemplateAsync(projectName, type.Name).GetAwaiter().GetResult();
            item.Id = null;
            item.Rev = null;
            item.Url = null;
            item.Fields[CoreFieldRefNames.TeamProject] = projectName;
            item.Fields[CoreFieldRefNames.WorkItemType] = type.Name;

            var emptyDates = item.Fields.Where(f => RelationTypes.IsEmptyDate(f.Value)).Select(f => f.Key).ToList();
            foreach (var name in emptyDates) item.Fields.Remove(name);

            return new WorkItem(item, type, name => WorkItemLinkTypes[name], this);
        }

        internal virtual IHyperlink CreateHyperlink(string location, string? comment) => new Hyperlink(location, comment);

        internal virtual IWorkItemLinkInfo CreateLinkInfo(int sourceId, int targetId, Lazy<IWorkItemLinkTypeEnd?> linkTypeEnd)
        {
            return new WorkItemLinkInfo(sourceId, targetId, linkTypeEnd);
        }

        internal virtual IWorkItemTypeCollection CreateWorkItemTypeCollection(List<IWorkItemType> types) => new WorkItemTypeCollection(types);

        /// <summary>Returns a value that indicates if a work item can be the target of only one link of this type, as with a parent.</summary>
        internal bool IsOneToMany(string linkTypeReferenceName)
        {
            // Read the link types first. That fills the set.
            _ = WorkItemLinkTypes;
            return _oneToManyLinkTypes.Contains(linkTypeReferenceName);
        }

        protected virtual Qwiq.WorkItemLinkType CreateLinkType(string referenceName) => new Qwiq.WorkItemLinkType(referenceName);

        /// <param name="immutableName">The reference name of the link type end.</param>
        /// <param name="name">The friendly name of the link type end.</param>
        /// <param name="id">The ID that the SOAP client uses, or <see langword="null"/> when it is not known.</param>
        protected virtual Qwiq.WorkItemLinkTypeEnd CreateLinkTypeEnd(string immutableName, string name, int? id)
        {
            return new WorkItemLinkTypeEnd(immutableName, name) { Id = id };
        }

        /// <summary>
        /// Gets the ID that the SOAP client uses for a link type end. The REST API does not return IDs,
        /// so only the link types with a fixed ID have one.
        /// </summary>
        private static int? GetCoreLinkTypeId(string linkTypeReferenceName, bool isForwardLink)
        {
            // The constants in CoreLinkTypes describe the link from the other side, so the sign is reversed
            if (CoreLinkTypeReferenceNames.Hierarchy.Equals(linkTypeReferenceName, StringComparison.OrdinalIgnoreCase))
            {
                return -(isForwardLink ? CoreLinkTypes.Child : CoreLinkTypes.Parent);
            }

            if (CoreLinkTypeReferenceNames.Dependency.Equals(linkTypeReferenceName, StringComparison.OrdinalIgnoreCase))
            {
                return -(isForwardLink ? CoreLinkTypes.Successor : CoreLinkTypes.Predecessor);
            }

            if (CoreLinkTypeReferenceNames.Related.Equals(linkTypeReferenceName, StringComparison.OrdinalIgnoreCase)) return CoreLinkTypes.Related;

            return null;
        }

        private WorkItemLinkTypeCollection GetLinks(WorkItemTrackingHttpClient workItemStore)
        {
            var types = workItemStore.GetRelationTypesAsync().GetAwaiter().GetResult();
            var endsByType = new Dictionary<string, List<WorkItemRelationType>>(StringComparer.OrdinalIgnoreCase);

            foreach (var type in types.Where(p => (string)p.Attributes["usage"] == "workItemLink"))
            {
                var m = ImmutableLinkTypeNameRegex.Match(type.ReferenceName);
                var linkRef = m.Groups["LinkTypeReferenceName"].Value;

                if (string.IsNullOrWhiteSpace(linkRef)) linkRef = type.ReferenceName;
                if (!endsByType.TryGetValue(linkRef, out var typeEnds)) endsByType[linkRef] = typeEnds = new List<WorkItemRelationType>();
                typeEnds.Add(type);
            }

            var linkTypes = new List<IWorkItemLinkType>(endsByType.Count);
            foreach (var kvp in endsByType)
            {
                var ends = kvp.Value;
                var type = CreateLinkType(kvp.Key);
                type.IsDirectional = ends.TrueForAll(p => (bool)p.Attributes["directional"]);
                type.IsActive = ends.TrueForAll(p => (bool)p.Attributes["enabled"]);

                if (ends.TrueForAll(p => p.Attributes.TryGetValue("topology", out var topology) && "tree".Equals(topology as string, StringComparison.OrdinalIgnoreCase)))
                {
                    _oneToManyLinkTypes.Add(kvp.Key);
                }

                var forwardEnd = (ends.Count == 1 && !type.IsDirectional
                                      ? ends[0]
                                      : ends.SingleOrDefault(p => p.ReferenceName.EndsWith("Forward", StringComparison.Ordinal)))
                                 ?? throw new InvalidOperationException($"Could not find forward link type end for '{kvp.Key}'.");

                // The REST API gives a link type without a direction one name with no suffix. The SOAP client shows "-Forward".
                var forwardName = forwardEnd.ReferenceName.EndsWith("Forward", StringComparison.Ordinal)
                                      ? forwardEnd.ReferenceName
                                      : forwardEnd.ReferenceName + "-Forward";
                type.SetForwardEnd(CreateEnd(type, forwardName, forwardEnd.Name, isForwardLink: true));

                if (!type.IsDirectional) type.SetReverseEnd(type.ForwardEnd);
                else
                {
                    var reverseEnd = ends.SingleOrDefault(p => p.ReferenceName.EndsWith("Reverse", StringComparison.Ordinal))
                                     ?? throw new InvalidOperationException($"Could not find reverse link type end for '{kvp.Key}'.");
                    type.SetReverseEnd(CreateEnd(type, reverseEnd.ReferenceName, reverseEnd.Name, isForwardLink: false));
                }

                linkTypes.Add(type);
            }

            return new WorkItemLinkTypeCollection(linkTypes);

            Qwiq.WorkItemLinkTypeEnd CreateEnd(Qwiq.WorkItemLinkType type, string immutableName, string name, bool isForwardLink)
            {
                var end = CreateLinkTypeEnd(immutableName, name, GetCoreLinkTypeId(type.ReferenceName, isForwardLink));
                end.IsForwardLink = isForwardLink;
                end.LinkType = type;
                return end;
            }
        }

        private Dictionary<string, WorkItemField> ReadFields()
        {
            return NativeWorkItemStore!.Value
                                       .GetFieldsAsync()
                                       .GetAwaiter()
                                       .GetResult()
                                       .ToDictionary(field => field.ReferenceName, StringComparer.OrdinalIgnoreCase);
        }

        private RegisteredLinkTypeCollection ReadRegisteredLinkTypes()
        {
            var names = NativeWorkItemStore!.Value
                                            .GetWorkArtifactLinkTypesAsync()
                                            .GetAwaiter()
                                            .GetResult()
                                            .Select(link => link.LinkType)
                                            .Distinct(StringComparer.OrdinalIgnoreCase);
            return new RegisteredLinkTypeCollection(names.Select(name => (IRegisteredLinkType)new RegisteredLinkType(name)).ToList());
        }

        private void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (NativeWorkItemStore != null && NativeWorkItemStore.IsValueCreated)
                {
                    NativeWorkItemStore?.Value?.Dispose();
                    NativeWorkItemStore = null;
                }
            }
        }

        private IProjectCollection ProjectCollectionFactory()
        {
            const string continuationHeader = "x-ms-continuationtoken";

            // See https://www.visualstudio.com/en-us/docs/integrate/api/tfs/projects
            const ProjectState defaultStateFilter = ProjectState.WellFormed;
            const int defaultNumberOfTeamProjects = 100;

            // Use the page size configured by the client if it is higher than the default
            // Otherwise, with a default of 50, we would need to make multiple trips to load all the data
            var pageSize = Math.Max(defaultNumberOfTeamProjects, Configuration.PageSize);

            // The connection shares this client, so do not dispose it here
            var projectHttpClient = _tfs.Value.GetClient<ProjectHttpClient>();
            var projects = new List<TeamProjectReference>(pageSize);

            var projectReferences = projectHttpClient.GetProjects(defaultStateFilter, pageSize).GetAwaiter().GetResult();
            projects.AddRange(projectReferences);
            while (projectHttpClient.LastResponseContext.Headers.Contains(continuationHeader))
            {
                projectReferences = projectHttpClient.GetProjects(defaultStateFilter, pageSize, projects.Count).GetAwaiter().GetResult();
                projects.AddRange(projectReferences);
            }

            var projects2 = new List<IProject>(projects.Count + 1);

            for (var i = 0; i < projects.Count; i++)
            {
                var project = projects[i];
                var p = new Project(project, this);
                projects2.Add(p);
            }

            return new ProjectCollection(projects2);
        }

        private WorkItemLinkTypeCollection WorkItemLinkTypeCollectionFactory()
        {
            return GetLinks(NativeWorkItemStore!.Value);
        }
    }
}