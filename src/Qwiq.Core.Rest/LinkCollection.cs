using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

using Microsoft.TeamFoundation.WorkItemTracking.WebApi.Models;

namespace Qwiq.Client.Rest
{
    /// <summary>
    /// The links of a work item. The collection records the links that a caller adds and removes.
    /// </summary>
    internal class LinkCollection : ICollection<ILink>
    {
        private readonly Action? _changed;
        private readonly List<Entry> _entries;
        private readonly Func<string, string?, IHyperlink>? _hyperlinkFunc;
        private readonly Func<string, IWorkItemLinkType> _linkFunc;
        private readonly Func<int>? _ownerId;
        private readonly List<Entry> _removed = new List<Entry>();

        /// <param name="relations">The relations that the server returned.</param>
        /// <param name="linkFunc">Finds a link type by its reference name.</param>
        /// <param name="ownerId">Returns the ID of the work item that has these links.</param>
        /// <param name="changed">The action to run after a link is added or removed.</param>
        /// <param name="hyperlinkFunc">Creates a hyperlink from a location and a comment.</param>
        internal LinkCollection(
            IList<WorkItemRelation>? relations,
            Func<string, IWorkItemLinkType> linkFunc,
            Func<int>? ownerId = null,
            Action? changed = null,
            Func<string, string?, IHyperlink>? hyperlinkFunc = null)
        {
            ArgumentNullException.ThrowIfNull(linkFunc);

            _entries = ReadEntries(relations, linkFunc, hyperlinkFunc);
            _linkFunc = linkFunc;
            _hyperlinkFunc = hyperlinkFunc;
            _ownerId = ownerId;
            _changed = changed;
        }

        public int Count => _entries.Count;

        public bool IsReadOnly => false;

        internal bool IsDirty => _removed.Count > 0 || _entries.Any(e => !e.IsSaved);

        /// <summary>Gets the links that are not saved.</summary>
        internal IEnumerable<ILink> Added => _entries.Where(e => !e.IsSaved).Select(e => e.Link);

        /// <summary>Gets the saved links that the caller removed.</summary>
        internal IEnumerable<ILink> Removed => _removed.Select(e => e.Link);

        /// <summary>Gets the server positions of the links that the caller removed.</summary>
        internal IEnumerable<int> RemovedIndexes => _removed.Select(e => e.Index);

        public void Add(ILink item)
        {
            ArgumentNullException.ThrowIfNull(item);
            if (item.BaseType == BaseLinkType.None) throw new ArgumentException("Unknown link type", nameof(item));

            var id = _ownerId?.Invoke() ?? 0;
            if (id != 0 && item is IRelatedLink related && related.RelatedWorkItemId == id)
            {
                throw new ValidationException("A work item cannot have a link to itself.");
            }

            if (Contains(item)) throw new ValidationException("The work item already has this link.");

            // To put back a link that was removed but not saved is not a change.
            var removed = _removed.Find(e => AreEquivalent(e.Link, item));
            if (removed != null)
            {
                _removed.Remove(removed);
                _entries.Add(removed);
            }
            else
            {
                _entries.Add(new Entry(item, -1));
            }

            _changed?.Invoke();
        }

        public void Clear()
        {
            if (_entries.Count == 0) return;

            _removed.AddRange(_entries.Where(e => e.IsSaved));
            _entries.Clear();
            _changed?.Invoke();
        }

        public bool Contains(ILink item)
        {
            ArgumentNullException.ThrowIfNull(item);
            return _entries.Exists(e => AreEquivalent(e.Link, item));
        }

        public void CopyTo(ILink[] array, int arrayIndex)
        {
            ArgumentNullException.ThrowIfNull(array);
            ArgumentOutOfRangeException.ThrowIfNegative(arrayIndex);
            if (array.Length - arrayIndex < Count) throw new ArgumentException("Destination array is not long enough.", nameof(array));

            foreach (var entry in _entries) array[arrayIndex++] = entry.Link;
        }

        public IEnumerator<ILink> GetEnumerator() => _entries.Select(e => e.Link).ToList().GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

        public bool Remove(ILink item)
        {
            ArgumentNullException.ThrowIfNull(item);

            var entry = _entries.Find(e => AreEquivalent(e.Link, item));
            if (entry == null) return false;

            _entries.Remove(entry);
            if (entry.IsSaved) _removed.Add(entry);
            _changed?.Invoke();
            return true;
        }

        /// <summary>
        /// Discards the local changes and shows the relations of the server. A caller can keep the collection after a save.
        /// </summary>
        internal void Refresh(IList<WorkItemRelation>? relations)
        {
            _removed.Clear();
            _entries.Clear();
            _entries.AddRange(ReadEntries(relations, _linkFunc, _hyperlinkFunc));
        }

        internal static IReadOnlyList<ILink> ReadLinks(
            IList<WorkItemRelation>? relations,
            Func<string, IWorkItemLinkType> linkFunc,
            Func<string, string?, IHyperlink>? hyperlinkFunc = null)
        {
            return ReadEntries(relations, linkFunc, hyperlinkFunc).ConvertAll(e => e.Link);
        }

        /// <summary>Creates the relation that saves a link.</summary>
        internal static WorkItemRelation ToRelation(ILink link, Uri collectionUri)
        {
            var attributes = new Dictionary<string, object>();
            if (!string.IsNullOrEmpty(link.Comment)) attributes[RelationTypes.CommentAttribute] = link.Comment!;

            switch (link.BaseType)
            {
                case BaseLinkType.RelatedLink:
                    var relatedLink = (IRelatedLink)link;
                    var id = relatedLink.RelatedWorkItemId.ToString(CultureInfo.InvariantCulture);
                    return new WorkItemRelation
                    {
                        Rel = GetRelationName(relatedLink.LinkTypeEnd),
                        Url = $"{collectionUri.AbsoluteUri.TrimEnd('/')}/_apis/wit/workItems/{id}",
                        Attributes = attributes
                    };

                case BaseLinkType.Hyperlink:
                    return new WorkItemRelation
                    {
                        Rel = RelationTypes.Hyperlink,
                        Url = ((IHyperlink)link).Location,
                        Attributes = attributes
                    };

                case BaseLinkType.ExternalLink:
                    var externalLink = (IExternalLink)link;
                    attributes[RelationTypes.NameAttribute] = externalLink.ArtifactLinkTypeName;
                    return new WorkItemRelation
                    {
                        Rel = RelationTypes.ArtifactLink,
                        Url = externalLink.LinkedArtifactUri,
                        Attributes = attributes
                    };

                default:
                    throw new ArgumentException("Unknown link type", nameof(link));
            }
        }

        private static bool AreEquivalent(ILink left, ILink right)
        {
            if (left.BaseType != right.BaseType) return false;

            switch (left.BaseType)
            {
                case BaseLinkType.RelatedLink:
                    var x = (IRelatedLink)left;
                    var y = (IRelatedLink)right;
                    return x.RelatedWorkItemId == y.RelatedWorkItemId
                           && string.Equals(GetRelationName(x.LinkTypeEnd), GetRelationName(y.LinkTypeEnd), StringComparison.OrdinalIgnoreCase);

                case BaseLinkType.Hyperlink:
                    return string.Equals(((IHyperlink)left).Location, ((IHyperlink)right).Location, StringComparison.Ordinal);

                case BaseLinkType.ExternalLink:
                    var a = (IExternalLink)left;
                    var b = (IExternalLink)right;
                    return string.Equals(a.LinkedArtifactUri, b.LinkedArtifactUri, StringComparison.OrdinalIgnoreCase)
                           && string.Equals(a.ArtifactLinkTypeName, b.ArtifactLinkTypeName, StringComparison.OrdinalIgnoreCase);

                default:
                    return false;
            }
        }

        private static int ExtractId(string uri)
        {
            return Convert.ToInt32(uri.Substring(uri.LastIndexOf('/') + 1), CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Gets the relation name of a link type end. A link type without a direction has one relation and no suffix.
        /// </summary>
        private static string GetRelationName(IWorkItemLinkTypeEnd? end)
        {
            if (end == null) return CoreLinkTypeReferenceNames.Related;
            return end.LinkType != null && !end.LinkType.IsDirectional ? end.LinkType.ReferenceName : end.ImmutableName;
        }

        private static List<Entry> ReadEntries(
            IList<WorkItemRelation>? relations,
            Func<string, IWorkItemLinkType> linkFunc,
            Func<string, string?, IHyperlink>? hyperlinkFunc)
        {
            var entries = new List<Entry>(relations?.Count ?? 0);
            if (relations == null) return entries;

            for (var i = 0; i < relations.Count; i++)
            {
                var link = ReadLink(relations[i], linkFunc, hyperlinkFunc);
                if (link != null) entries.Add(new Entry(link, i));
            }

            return entries;
        }

        private static ILink? ReadLink(
            WorkItemRelation relation,
            Func<string, IWorkItemLinkType> linkFunc,
            Func<string, string?, IHyperlink>? hyperlinkFunc)
        {
            var rel = string.Intern(relation.Rel);
            var comment = RelationTypes.GetString(relation.Attributes, RelationTypes.CommentAttribute);

            // The work item exposes attached files through IWorkItem.Attachments
            if (RelationTypes.Is(rel, RelationTypes.AttachedFile)) return null;
            if (RelationTypes.Is(rel, RelationTypes.Hyperlink)) return hyperlinkFunc?.Invoke(relation.Url, comment) ?? new Hyperlink(relation.Url, comment);
            if (RelationTypes.Is(rel, RelationTypes.ArtifactLink))
            {
                return new ExternalLink(
                    relation.Url,
                    RelationTypes.GetString(relation.Attributes, RelationTypes.NameAttribute) ?? string.Empty,
                    comment);
            }

            if (RelationTypes.Is(rel, CoreLinkTypeReferenceNames.Related))
            {
                return new RelatedLink(ExtractId(relation.Url), linkFunc(rel).ForwardEnd, comment);
            }

            var separator = rel.LastIndexOf('-');
            if (separator < 0) throw new NotSupportedException($"{rel} is not supported.");

            var linkType = linkFunc(rel.Substring(0, separator));
            var end = rel.Equals(linkType.ForwardEnd.ImmutableName, StringComparison.OrdinalIgnoreCase)
                          ? linkType.ForwardEnd
                          : linkType.ReverseEnd;
            return new RelatedLink(ExtractId(relation.Url), end, comment);
        }

        private sealed class Entry
        {
            internal Entry(ILink link, int index)
            {
                Link = link;
                Index = index;
            }

            /// <summary>Gets the position of the relation on the server, or -1 when the link is not saved.</summary>
            internal int Index { get; }

            internal bool IsSaved => Index >= 0;

            internal ILink Link { get; }
        }
    }
}
