using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Xml;

using Microsoft.TeamFoundation.Core.WebApi;
using Microsoft.TeamFoundation.WorkItemTracking.WebApi;
using Microsoft.TeamFoundation.WorkItemTracking.WebApi.Models;

namespace Qwiq.Client.Rest
{
    /// <summary>
    /// Reads and writes the areas and iterations of a project through the classification node API.
    /// </summary>
    /// <remarks>
    /// The SOAP service names a node by its URI. The REST API names a node by its project, type, and path,
    /// so this class finds the node in the trees of the projects first.
    /// </remarks>
    internal class CommonStructureService : ICommonStructureService
    {
        private const string FinishDate = "finishDate";
        private const string NodeUriPrefix = "vstfs:///Classification/Node/";
        private const int ProjectPageSize = 100;
        private const string ProjectUriPrefix = "vstfs:///Classification/TeamProject/";
        private const string StartDate = "startDate";

        private readonly Lazy<ProjectHttpClient> _projectClient;
        // One connection shares this service, so concurrent calls can read and write the map
        private readonly ConcurrentDictionary<Guid, Guid> _projectOfNode = new ConcurrentDictionary<Guid, Guid>();
        private readonly Lazy<WorkItemTrackingHttpClient> _workItemClient;

        internal CommonStructureService(
            Func<ProjectHttpClient> projectClientFactory,
            Func<WorkItemTrackingHttpClient> workItemClientFactory)
        {
            ArgumentNullException.ThrowIfNull(projectClientFactory);
            ArgumentNullException.ThrowIfNull(workItemClientFactory);

            _projectClient = new Lazy<ProjectHttpClient>(projectClientFactory);
            _workItemClient = new Lazy<WorkItemTrackingHttpClient>(workItemClientFactory);
        }

        public string CreateNode(string nodeName, string parentNodeUri, DateTime? startDate, DateTime? finishDate)
        {
            if (string.IsNullOrWhiteSpace(nodeName)) throw new ArgumentException("Value cannot be null or whitespace.", nameof(nodeName));

            var parent = FindNode(ParseUri(parentNodeUri, NodeUriPrefix, nameof(parentNodeUri)));
            var node = new WorkItemClassificationNode { Name = nodeName };
            if (startDate.HasValue || finishDate.HasValue)
            {
                RequireIteration(parent, nameof(parentNodeUri));
                node.Attributes = CreateDates(startDate, finishDate);
            }

            var created = _workItemClient.Value
                                         .CreateOrUpdateClassificationNodeAsync(node, parent.ProjectId, parent.Group, parent.RelativePath)
                                         .GetAwaiter()
                                         .GetResult();
            _projectOfNode[created.Identifier] = parent.ProjectId;
            return ToNodeUri(created.Identifier);
        }

        public XmlElement GetNodesXml(string[] nodeUris, bool childNodes)
        {
            ArgumentNullException.ThrowIfNull(nodeUris);

            var document = new XmlDocument();
            var root = document.CreateElement("Nodes");
            document.AppendChild(root);

            foreach (var uri in nodeUris)
            {
                root.AppendChild(ToXml(document, FindNode(ParseUri(uri, NodeUriPrefix, nameof(nodeUris))), childNodes));
            }

            return root;
        }

        public IProjectInfo GetProjectFromName(string projectName)
        {
            if (string.IsNullOrWhiteSpace(projectName)) throw new ArgumentException("Value cannot be null or whitespace.", nameof(projectName));

            var project = _projectClient.Value.GetProject(projectName).GetAwaiter().GetResult();
            return new ProjectInfo(ToProjectUri(project.Id));
        }

        public IEnumerable<IProjectInfo> ListAllProjects()
        {
            return ReadProjectIds().Select(id => (IProjectInfo)new ProjectInfo(ToProjectUri(id))).ToList();
        }

        public IEnumerable<INodeInfo> ListStructures(string projectUri)
        {
            var projectId = ParseUri(projectUri, ProjectUriPrefix, nameof(projectUri));
            return ReadRoots(projectId).Select(root => (INodeInfo)new NodeInfo(ToNodeUri(root.Node.Identifier))).ToList();
        }

        public void SetIterationDates(string nodeUri, DateTime? startDate, DateTime? finishDate)
        {
            var iteration = FindNode(ParseUri(nodeUri, NodeUriPrefix, nameof(nodeUri)));
            RequireIteration(iteration, nameof(nodeUri));

            _workItemClient.Value
                           .UpdateClassificationNodeAsync(
                               new WorkItemClassificationNode { Attributes = CreateDates(startDate, finishDate) },
                               iteration.ProjectId,
                               iteration.Group,
                               iteration.RelativePath)
                           .GetAwaiter()
                           .GetResult();
        }

        private static Dictionary<string, object> CreateDates(DateTime? startDate, DateTime? finishDate)
        {
            // A null value removes the date
            return new Dictionary<string, object> { [StartDate] = startDate!, [FinishDate] = finishDate! };
        }

        private static Guid ParseUri(string uri, string prefix, string parameterName)
        {
            if (string.IsNullOrWhiteSpace(uri)) throw new ArgumentException("Value cannot be null or whitespace.", parameterName);

            if (!uri.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) || !Guid.TryParse(uri.Remove(0, prefix.Length), out var id))
            {
                throw new ArgumentException($"'{uri}' is not a URI that starts with '{prefix}' and ends with a GUID.", parameterName);
            }

            return id;
        }

        private static void RequireIteration(LocatedNode node, string parameterName)
        {
            if (node.Group != TreeStructureGroup.Iterations)
            {
                throw new ArgumentException("Only an iteration can have a start date and a finish date.", parameterName);
            }
        }

        private static string ToNodeUri(Guid id) => NodeUriPrefix + id.ToString("D", CultureInfo.InvariantCulture);

        private static string ToProjectUri(Guid id) => ProjectUriPrefix + id.ToString("D", CultureInfo.InvariantCulture);

        private static XmlElement ToXml(XmlDocument document, LocatedNode node, bool childNodes)
        {
            var element = document.CreateElement("Node");
            element.SetAttribute("NodeID", ToNodeUri(node.Node.Identifier));
            element.SetAttribute("Name", node.IsRoot ? node.RootName : node.Node.Name);
            element.SetAttribute("ParentID", node.ParentId.HasValue ? ToNodeUri(node.ParentId.Value) : string.Empty);
            element.SetAttribute("Path", node.FullPath);
            element.SetAttribute("ProjectID", ToProjectUri(node.ProjectId));
            element.SetAttribute("StructureType", node.Group == TreeStructureGroup.Areas ? "ProjectModelHierarchy" : "ProjectLifecycle");
            SetDate("StartDate", StartDate);
            SetDate("FinishDate", FinishDate);

            if (childNodes && node.Node.Children?.Any() == true)
            {
                var children = document.CreateElement("Children");
                foreach (var child in node.Children) children.AppendChild(ToXml(document, child, childNodes));
                element.AppendChild(children);
            }

            return element;

            void SetDate(string attributeName, string key)
            {
                if (node.Node.Attributes == null || !node.Node.Attributes.TryGetValue(key, out var value) || value == null) return;
                element.SetAttribute(
                    attributeName,
                    RelationTypes.GetUtcDateTime(node.Node.Attributes, key).ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture));
            }
        }

        private LocatedNode FindNode(Guid id)
        {
            // Look first in the project that had this node before
            var projects = _projectOfNode.TryGetValue(id, out var known) ? new[] { known }.Concat(ReadProjectIds()) : ReadProjectIds();
            foreach (var root in projects.SelectMany(ReadRoots))
            {
                foreach (var node in root.SelfAndDescendants())
                {
                    _projectOfNode[node.Node.Identifier] = node.ProjectId;
                    if (node.Node.Identifier == id) return node;
                }
            }

            throw new ArgumentException($"There is no area or iteration with the URI '{ToNodeUri(id)}', or you do not have access to it.");
        }

        private IEnumerable<Guid> ReadProjectIds()
        {
            var skip = 0;
            while (true)
            {
                var page = _projectClient.Value.GetProjects(ProjectState.WellFormed, ProjectPageSize, skip).GetAwaiter().GetResult().ToList();
                foreach (var project in page) yield return project.Id;
                if (page.Count < ProjectPageSize) yield break;
                skip += page.Count;
            }
        }

        private IEnumerable<LocatedNode> ReadRoots(Guid projectId)
        {
            foreach (var group in new[] { TreeStructureGroup.Areas, TreeStructureGroup.Iterations })
            {
                var root = _workItemClient.Value.GetClassificationNodeAsync(projectId, group, null, int.MaxValue).GetAwaiter().GetResult();
                yield return new LocatedNode(projectId, group, root);
            }
        }

        private sealed class LocatedNode
        {
            private readonly LocatedNode? _parent;

            internal LocatedNode(Guid projectId, TreeStructureGroup group, WorkItemClassificationNode node, LocatedNode? parent = null)
            {
                ProjectId = projectId;
                Group = group;
                Node = node;
                _parent = parent;
            }

            internal IEnumerable<LocatedNode> Children
            {
                get
                {
                    return (Node.Children ?? Enumerable.Empty<WorkItemClassificationNode>())
                        .Select(child => new LocatedNode(ProjectId, Group, child, this));
                }
            }

            /// <summary>Gets the path in the form that the SOAP service uses, for example "\Project\Iteration\Sprint 1".</summary>
            internal string FullPath => IsRoot ? $@"\{Node.Name}\{RootName}" : $@"{_parent!.FullPath}\{Node.Name}";

            internal TreeStructureGroup Group { get; }

            internal bool IsRoot => _parent == null;

            internal WorkItemClassificationNode Node { get; }

            internal Guid? ParentId => _parent?.Node.Identifier;

            internal Guid ProjectId { get; }

            /// <summary>Gets the path from the root node, or <see langword="null"/> for the root node.</summary>
            internal string? RelativePath => IsRoot ? null : _parent!.IsRoot ? Node.Name : $"{_parent.RelativePath}/{Node.Name}";

            internal string RootName => Group == TreeStructureGroup.Areas ? "Area" : "Iteration";

            internal IEnumerable<LocatedNode> SelfAndDescendants()
            {
                var pending = new Queue<LocatedNode>();
                pending.Enqueue(this);
                while (pending.Count > 0)
                {
                    var node = pending.Dequeue();
                    yield return node;
                    foreach (var child in node.Children) pending.Enqueue(child);
                }
            }
        }
    }
}
