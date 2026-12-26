using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.TeamFoundation.Core.WebApi;
using Microsoft.TeamFoundation.WorkItemTracking.WebApi.Models;

namespace Qwiq.Client.Rest
{
    internal class Project : Qwiq.Project
    {
        private readonly Lazy<WorkItemClassificationNode> _areaRoot;
        private readonly Lazy<WorkItemClassificationNode> _iterationRoot;

        internal Project(TeamProjectReference project, WorkItemStore store)
            : base(
                project.Id,
                project.Name,
                new Uri(project.Url),
                new Lazy<IWorkItemTypeCollection>(
                    () =>
                        {
                            var wits = store.NativeWorkItemStore!
                                            .Value
                                            .GetWorkItemTypesAsync(project.Name)
                                            .GetAwaiter()
                                            .GetResult();

                            var wits2 = new List<IWorkItemType>(wits.Count);
                            for (var i = 0; i < wits.Count; i++)
                            {
                                var wit = wits[i];
                                wits2.Add(new WorkItemType(wit, store, project.Name));
                            }

                            return store.CreateWorkItemTypeCollection(wits2);
                        }),
                new Lazy<IWorkItemClassificationNodeCollection<int>>(() => WorkItemClassificationNodeCollectionBuilder.BuildAsync(store.NativeWorkItemStore!.Value.GetClassificationNodeAsync(project.Name, TreeStructureGroup.Areas, null, int.MaxValue)).GetAwaiter().GetResult()),
                new Lazy<IWorkItemClassificationNodeCollection<int>>(() => WorkItemClassificationNodeCollectionBuilder.BuildAsync(store.NativeWorkItemStore!.Value.GetClassificationNodeAsync(project.Name, TreeStructureGroup.Iterations, null, int.MaxValue)).GetAwaiter().GetResult()),
                new Lazy<IQueryFolderCollection>(() =>
                {
                    return new QueryFolderCollection(() =>
                    {
                        var queryHierarchyItemRepo = new QueryHiearchyItemRepository(store.NativeWorkItemStore!, project.Id);
                        return queryHierarchyItemRepo.Get().Where(qf => qf != null).Select(qf => new QueryFolder(qf, queryHierarchyItemRepo));
                    });
                })
            )
        {
            _areaRoot = new Lazy<WorkItemClassificationNode>(() => ReadRoot(TreeStructureGroup.Areas));
            _iterationRoot = new Lazy<WorkItemClassificationNode>(() => ReadRoot(TreeStructureGroup.Iterations));

            WorkItemClassificationNode ReadRoot(TreeStructureGroup group)
            {
                return store.NativeWorkItemStore!.Value.GetClassificationNodeAsync(project.Name, group).GetAwaiter().GetResult();
            }
        }

        /// <summary>
        /// Gets the node of the project itself. The public node collections do not have this node, the same as in the SOAP client.
        /// </summary>
        internal WorkItemClassificationNode GetRootNode(bool isArea) => (isArea ? _areaRoot : _iterationRoot).Value;
    }
}
