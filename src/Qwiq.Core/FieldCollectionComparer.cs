using System.Collections.Generic;
using Castle.DynamicProxy;
using Fields = Qwiq.IReadOnlyObjectWithIdCollection<Qwiq.IField, int>;

namespace Qwiq
{
    internal sealed class FieldCollectionComparer : IEqualityComparer<Fields>
    {
        bool IEqualityComparer<Fields>.Equals(Fields? x, Fields? y)
        {
            if (ReferenceEquals(x, y))
            {
                return true;
            }
            if (x == null || y == null)
            {
                return false;
            }

            x = Unwrap(x);
            y = Unwrap(y);
            if (ReferenceEquals(x, y))
            {
                return true;
            }
            return x.Count == y.Count && HaveSameFields(x, y);
        }

        private static bool HaveSameFields(Fields x, Fields y)
        {
            // Snapshot lookup keys can differ from the field IDs. Match actual IDs on both sides.
            var remaining = new Dictionary<int, IField>(x.Count);
            for (var i = 0; i < x.Count; i++)
            {
                var field = GetField(x, i);
                if (remaining.ContainsKey(field.Id))
                {
                    return false;
                }
                remaining.Add(field.Id, field);
            }

            for (var i = 0; i < y.Count; i++)
            {
                var field = GetField(y, i);
                if (!remaining.TryGetValue(field.Id, out var other) ||
                    !GenericComparer<IField>.Default.Equals(other, field))
                {
                    return false;
                }

                remaining.Remove(field.Id);
            }

            return remaining.Count == 0;
        }

        int IEqualityComparer<Fields>.GetHashCode(Fields obj)
        {
            if (obj == null)
            {
                return 0;
            }

            // Field IDs are stable across lookup order and fresh SOAP wrappers.
            obj = Unwrap(obj);
            var hash = obj.Count;
            for (var i = 0; i < obj.Count; i++)
            {
                hash ^= GetField(obj, i).Id;
            }

            return hash;
        }

        private static IField GetField(Fields fields, int index)
        {
            return fields is FieldCollection live
                ? live.GetFieldForComparison(live.Definitions[index])
                : fields[index];
        }

        // A SOAP call can compare the target with its own interface proxy.
        private static Fields Unwrap(Fields fields)
        {
            return ProxyUtil.GetUnproxiedInstance(fields) as Fields ?? fields;
        }
    }
}
