using Microsoft.TeamFoundation.WorkItemTracking.WebApi.Models;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics.Contracts;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Qwiq.Client.Rest
{
    internal class Query : IQuery
    {
        private static readonly Regex AsOfRegex = new Regex(
                                                            @"(?<operand>asof\s)\'(?<date>.*)\'",
                                                            RegexOptions.IgnoreCase | RegexOptions.Singleline);

        private static readonly List<IWorkItem> EmptyWorkItems = new List<IWorkItem>(0);

        private readonly DateTime? _asOf;

        private readonly Wiql _query;

        private readonly bool _dayPrecision;
        private readonly WorkItemStore _workItemStore;
        private WorkItemExpand _expand;

        private HashSet<int>? _ids;

        private string[]? _requestedFields;

        internal Query(IEnumerable<int> ids, Wiql query, WorkItemStore workItemStore)
            : this(query, false, workItemStore)
        {
            ArgumentNullException.ThrowIfNull(ids);
            Contract.Requires(workItemStore != null);

            _ids = new HashSet<int>(ids);
        }

        internal Query(Wiql query, bool dayPrecision, WorkItemStore workItemStore)

        {
            Contract.Requires(workItemStore != null);

            _workItemStore = workItemStore ?? throw new ArgumentNullException(nameof(workItemStore));
            _dayPrecision = dayPrecision;
            _query = query;
            _asOf = ExtractAsOf(query.Query);
        }

        public IWorkItemLinkTypeEndCollection GetLinkTypes()
        {
            //TODO: Verify this is a links query
            // if (!IsLinkQuery) return null;

            var wit = _workItemStore.WorkItemLinkTypes;

            // TODO: Limit IWorkItemLinkTypeEnds to the links contained in WIQL

            return wit.LinkTypeEnds;
        }
        public IEnumerable<IWorkItemLinkInfo> RunLinkQuery()
        {
            // REVIEW: Create an IWorkItemLinkInfo like IWorkItemLinkTypeEndCollection and IWorkItemCollection
            return _workItemStore.Configuration.LazyLoadingEnabled ? RunkLinkQueryImplLazy() : RunkLinkQueryImpl();
        }

        public IWorkItemCollection RunQuery()
        {
            if (_ids == null && _query == null) throw new InvalidOperationException();

            // Allocate for method iterator and WorkItemCollection object
            return new WorkItemCollection(_workItemStore.Configuration.LazyLoadingEnabled ? RunQueryImplLazy() : RunQueryImpl());
        }

        private static DateTime? ExtractAsOf(string wiql)
        {
            var m = AsOfRegex.Match(wiql);
            if (!m.Success) return null;

            if (!DateTime.TryParse(m.Groups["date"].Value, out DateTime retval)) throw new FormatException($"Unable to parse ASOF date: {m.Groups["date"].Value}");

            return retval;
        }

        private WorkItem CreateItemEager(Microsoft.TeamFoundation.WorkItemTracking.WebApi.Models.WorkItem workItem)
        {
            return SetLoadedParts(
                new WorkItem(
                    workItem,
                    LookUpWorkItemType(workItem),
                    // REVIEW: Delegate allocation from method group
                    LinkFunc,
                    _workItemStore));
        }

        private WorkItem CreateItemLazy(Microsoft.TeamFoundation.WorkItemTracking.WebApi.Models.WorkItem workItem)
        {
            IWorkItemType WorkItemTypeFactory()
            {
                return LookUpWorkItemType(workItem);
            }

            return SetLoadedParts(new WorkItem(workItem, new Lazy<IWorkItemType>(WorkItemTypeFactory), LinkFunc, _workItemStore));
        }

        private List<Microsoft.TeamFoundation.WorkItemTracking.WebApi.Models.WorkItem>[] FetchResults()
        {
            var t = new CancellationToken();
            var ts =
                    new List<Task<List<Microsoft.TeamFoundation.WorkItemTracking.WebApi.Models.WorkItem>>>(
                                                                                                 _ids!.Count
                                                                                                 % _workItemStore.Configuration.PageSize
                                                                                                 + 1);
            var qry = _ids.Partition(_workItemStore.Configuration.PageSize);

            var c = _workItemStore.NativeWorkItemStore!.Value;
            var o = _workItemStore.Configuration;

            var e = (Microsoft.TeamFoundation.WorkItemTracking.WebApi.Models.WorkItemExpand)o.WorkItemExpand;
            var p = (Microsoft.TeamFoundation.WorkItemTracking.WebApi.Models.WorkItemErrorPolicy)o.WorkItemErrorPolicy;
            var f = o.WorkItemExpand == WorkItemExpand.None ? o.DefaultFields?.ToArray() : null;

            // The type of a work item comes from these fields. The configuration of the SOAP package does not add them.
            if (f?.Length > 0) f = f.Union(WorkItemStoreConfiguration.MandatoryFields, StringComparer.OrdinalIgnoreCase).ToArray();

            // The caller can change the configuration before a lazy query returns its first work item
            _expand = o.WorkItemExpand;
            _requestedFields = f;

            foreach (var s in qry) ts.Add(c.GetWorkItemsAsync(s, f, _asOf, e, p, null, t));
            // This is done in parallel so keep performance similar to the SOAP client
            var results = Task.WhenAll(ts.ToArray()).ConfigureAwait(false).GetAwaiter().GetResult();

            // With WorkItemErrorPolicy.Omit the server returns null for a work item that it cannot find
            foreach (var result in results) result.RemoveAll(item => item == null);
            return results;
        }

        private IWorkItemLinkType LinkFunc(string s)
        {
            return _workItemStore.WorkItemLinkTypes[s];
        }

        /// <summary>
        /// Records which parts of the work item the query returned, so that the work item can read the other parts when a caller needs them.
        /// </summary>
        private WorkItem SetLoadedParts(WorkItem item)
        {
            var expand = _expand;
            item.LoadedFields = expand == WorkItemExpand.None ? _requestedFields : null;
            item.RelationsLoaded = expand == WorkItemExpand.All || expand == WorkItemExpand.Relations;
            return item;
        }

        private List<IWorkItem> LoadWorkItemsEagerly(List<Microsoft.TeamFoundation.WorkItemTracking.WebApi.Models.WorkItem>[] results)
        {
            var retval = new List<IWorkItem>(_ids!.Count);

            // This is done in parallel so keep performance similar to the SOAP client
            for (var i = 0; i < results.Length; i++)
            {
                var workItemsPartition = results[i];
                // REIVEW: Allocate for workItem variable
                for (var j = 0; j < workItemsPartition.Count; j++)
                {
                    var workItem = workItemsPartition[j];

                    var wi = CreateItemEager(workItem);

                    retval.Add(_workItemStore.Configuration.ProxyCreationEnabled ? wi.AsProxy() : wi);
                }
            }

            return retval;
        }

        private IWorkItemType LookUpWorkItemType(Microsoft.TeamFoundation.WorkItemTracking.WebApi.Models.WorkItem workItem)
        {
            if (!workItem.Fields.TryGetValue(CoreFieldRefNames.TeamProject, out object? tp))
            {
                throw new InvalidOperationException($"Field '{CoreFieldRefNames.TeamProject}' is required.");
            }
            if (!workItem.Fields.TryGetValue(CoreFieldRefNames.WorkItemType, out object? wit))
            {
                throw new InvalidOperationException($"Field '{CoreFieldRefNames.WorkItemType}' is required.");
            }

            var tps = tp as string;
            var wits = wit as string;

            if (string.IsNullOrWhiteSpace(tps))
            {
                throw new InvalidOperationException(
                    $"Value for field '{CoreFieldRefNames.TeamProject}' cannot be null or empty.");
            }
            if (string.IsNullOrWhiteSpace(wits))
            {
                throw new InvalidOperationException(
                    $"Value for field '{CoreFieldRefNames.WorkItemType}' cannot be null or empty.");
            }

            if (!_workItemStore.Projects.Contains(tps!))
            {
                throw new InvalidOperationException($"No project for specified value '{tps}'.");
            }
            var proj = _workItemStore.Projects[tps!];
            if (!proj.WorkItemTypes.Contains(wits!))
            {
                throw new InvalidOperationException($"No work item type for specified value '{wits}'.");
            }
            return proj.WorkItemTypes[wits!];
        }

        /// <remarks>
        /// A link type without a direction has one name in the query result, for example "System.LinkTypes.Related".
        /// The collection has the name of the forward end, "System.LinkTypes.Related-Forward".
        /// </remarks>
        private static IWorkItemLinkTypeEnd? FindLinkTypeEnd(IWorkItemLinkTypeEndCollection ends, string? relation)
        {
            // The source of a tree query has no link
            if (relation == null || relation.Length == 0) return null;
            if (ends.TryGetByName(relation, out IWorkItemLinkTypeEnd? end)) return end;
            return ends.TryGetByName(relation + "-Forward", out end) ? end : null;
        }

        private ReadOnlyCollection<IWorkItemLinkInfo> RunkLinkQueryImpl()
        {
            // Eager loading for the link type ID (which is not returned by the REST API) causes ~250ms delay
            var result = _workItemStore.NativeWorkItemStore!.Value.QueryByWiqlAsync(_query, timePrecision: !_dayPrecision).GetAwaiter().GetResult();

            // To avoid an enumerator allocation we are forcing the cast
            var result2 = (List<WorkItemLink>)result.WorkItemRelations;
            var retval = new List<IWorkItemLinkInfo>(result2.Count + 1);
            var ends = GetLinkTypes();

            for (var index = 0; index < result2.Count; index++)
            {
                var end = FindLinkTypeEnd(ends, result2[index].Rel);
                // end can be null if the link type is not found - WorkItemLinkInfo constructor accepts nullable
                retval.Add(_workItemStore.CreateLinkInfo(result2[index].Source?.Id ?? 0, result2[index].Target?.Id ?? 0, new Lazy<IWorkItemLinkTypeEnd?>(() => end)));
            }

            return retval.AsReadOnly();
        }

        private IEnumerable<IWorkItemLinkInfo> RunkLinkQueryImplLazy()
        {
            // Eager loading for the link type ID (which is not returned by the REST API) causes ~250ms delay

            // REVIEW: Closure variable "ends" allocates, preventing local cache
            // REVIEW: Delegate for ctor of Lazy also allocates
            var ends = new Lazy<WorkItemLinkTypeEndCollection>(WorkItemLinkTypeEndValueFactory);
            var result = _workItemStore.NativeWorkItemStore!.Value.QueryByWiqlAsync(_query, timePrecision: !_dayPrecision).GetAwaiter().GetResult();

            // To avoid an enumerator allocation we are forcing the cast
            var result2 = (List<WorkItemLink>)result.WorkItemRelations;

            for (var i = 0; i < result2.Count; i++)
            {
                WorkItemLink t = result2[i];

                // REVIEW: Closure allocation: workItemLink + ends outer closure
                IWorkItemLinkTypeEnd? EndValueFactory()
                {
                    return FindLinkTypeEnd(ends.Value, t.Rel);
                }

                var ltEnd = new Lazy<IWorkItemLinkTypeEnd?>(EndValueFactory);

                yield return _workItemStore.CreateLinkInfo(t.Source?.Id ?? 0, t.Target?.Id ?? 0, ltEnd);
            }
        }
        private List<IWorkItem> RunQueryImpl()
        {
            Contract.Ensures(Contract.Result<List<IWorkItem>>() != null);

            if (_ids == null && _query != null)
            {
                var result = _workItemStore.NativeWorkItemStore!.Value.QueryByWiqlAsync(_query, timePrecision: !_dayPrecision).GetAwaiter().GetResult();
                if (!result.WorkItems.Any()) return EmptyWorkItems;
                _ids = new HashSet<int>();
                var items = (List<WorkItemReference>)result.WorkItems;
                for (var i = 0; i < items.Count; i++)
                {
                    var wir = items[i];
                    _ids.Add(wir.Id);
                }
            }

            if (_ids == null) return EmptyWorkItems;

            var results = FetchResults();

            return LoadWorkItemsEagerly(results);
        }
        private IEnumerable<IWorkItem> RunQueryImplLazy()
        {
            Contract.Ensures(Contract.Result<IEnumerable<IWorkItem>>() != null);

            if (_ids == null && _query != null)
            {
                var result = _workItemStore.NativeWorkItemStore!.Value.QueryByWiqlAsync(_query, timePrecision: !_dayPrecision).GetAwaiter().GetResult();
                if (!result.WorkItems.Any()) yield break;
                _ids = new HashSet<int>();
                var items = (List<WorkItemReference>)result.WorkItems;
                for (var i = 0; i < items.Count; i++)
                {
                    var wir = items[i];
                    _ids.Add(wir.Id);
                }
            }

            if (_ids == null) yield break;

            var results = FetchResults();

            // This is not encapsulated in own method to avoid allocation of iterator
            for (var i = 0; i < results.Length; i++)
            {
                var workItemsPartition = results[i];

                for (var j = 0; j < workItemsPartition.Count; j++)
                {
                    var workItem = workItemsPartition[j];

                    var wi = _workItemStore.Configuration.LazyLoadingEnabled ? CreateItemLazy(workItem) : CreateItemEager(workItem);

                    yield return _workItemStore.Configuration.ProxyCreationEnabled ? wi.AsProxy() : wi;
                }
            }
        }

        private WorkItemLinkTypeEndCollection WorkItemLinkTypeEndValueFactory()
        {
            return (WorkItemLinkTypeEndCollection)GetLinkTypes();
        }
    }
}