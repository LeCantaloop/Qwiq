using System;
using System.Collections.Generic;
using System.Linq;

namespace Qwiq
{
    public class RegisteredLinkTypeCollection : ReadOnlyObjectWithNameCollection<IRegisteredLinkType>, IRegisteredLinkTypeCollection
    {
        internal RegisteredLinkTypeCollection(List<IRegisteredLinkType> linkTypes)
            : base(linkTypes, type => type.Name!)
        {
        }

        public bool Equals(IRegisteredLinkTypeCollection? other)
        {
            if (ReferenceEquals(this, other))
            {
                return true;
            }
            if (other == null || Count != other.Count)
            {
                return false;
            }

            return Names(this).SequenceEqual(Names(other), StringComparer.OrdinalIgnoreCase);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as IRegisteredLinkTypeCollection);
        }

        public override int GetHashCode()
        {
            var hash = 17;
            foreach (var name in Names(this))
            {
                hash = unchecked(hash * 31 + StringComparer.OrdinalIgnoreCase.GetHashCode(name));
            }

            return hash;
        }

        private static IEnumerable<string> Names(IRegisteredLinkTypeCollection types)
        {
            return types.Select(type => type.Name!).OrderBy(name => name, StringComparer.OrdinalIgnoreCase);
        }
    }
}