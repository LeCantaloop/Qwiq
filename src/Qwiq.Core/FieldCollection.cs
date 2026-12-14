using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;


namespace Qwiq
{
    public class FieldCollection : IFieldCollection
    {
        private readonly Dictionary<int, IField> _cache;

        private readonly IFieldDefinitionCollection _definitions;

        private readonly Func<IRevisionInternal, IFieldDefinition, IField> _fieldFactory;

        private readonly IRevisionInternal _revision;

        internal FieldCollection(
            IRevisionInternal revision,
            IFieldDefinitionCollection definitions,
            Func<IRevisionInternal, IFieldDefinition, IField> fieldFactory)
        {
            _revision = revision;
            _definitions = definitions;
            _fieldFactory = fieldFactory;
            _cache = new Dictionary<int, IField>();
        }

        public int Count => _definitions.Count;

        // Equality must not populate the cache exposed by GetEnumerator.
        internal IFieldDefinitionCollection Definitions => _definitions;

        internal IField GetFieldForComparison(IFieldDefinition definition)
        {
            return _cache.TryGetValue(definition.Id, out var field)
                ? field
                : _fieldFactory(_revision, definition);
        }

        public IField this[string name]
        {
            get
            {
                ArgumentNullException.ThrowIfNull(name);
                return GetById(_definitions[name].Id);
            }
        }

        public IField this[int index]
        {
            get
            {
                if (index < 0 || index >= _definitions.Count) throw new ArgumentOutOfRangeException(nameof(index));
                return GetItem(index);
            }
        }

        [DebuggerStepThrough]
        public bool Contains(int id)
        {
            return _definitions.Contains(id);
        }

        [DebuggerStepThrough]
        public bool Contains(IField value)
        {
            return IndexOf(value) != -1;
        }

        public bool Contains(string name)
        {
            try
            {
                return _definitions.Contains(name);
            }
            // REVIEW: Catch a more specific exception
            catch (WorkItemTypeDeniedOrNotExistException)
            {
                return false;
            }
        }

        [DebuggerStepThrough]
        public bool Equals(IReadOnlyObjectWithIdCollection<IField, int>? other)
        {
            return other != null && Comparer.FieldCollection.Equals(this, other);
        }

        public override bool Equals(object? obj)
        {
            return obj is IReadOnlyObjectWithIdCollection<IField, int> other && Equals(other);
        }

        public override int GetHashCode()
        {
            return Comparer.FieldCollection.GetHashCode(this);
        }

        public virtual IField GetById(int id)
        {
            if (!TryGetById(id, out IField? byId) || byId == null) throw new DeniedOrNotExistException();
            return byId;
        }

        [DebuggerStepThrough]
        public IEnumerator<IField> GetEnumerator()
        {
            return _cache.Values.GetEnumerator();
        }

        public IField GetItem(int index)
        {
            var def = _definitions[index];
            return GetById(def.Id);
        }

        public virtual int IndexOf(IField value)
        {
            for (var i = 0; i < Count; i++) if (GenericComparer<IField>.Default.Equals(this[i], value)) return i;

            return -1;
        }

        public bool TryGetById(int id, out IField? value)
        {
            if (_cache.TryGetValue(id, out value)) return true;
            try
            {
                if (_definitions.TryGetById(id, out IFieldDefinition? def) && def != null)
                {
                    value = _fieldFactory(_revision, def);
                    _cache[id] = value;
                    return true;
                }
            }
            catch (WorkItemTypeDeniedOrNotExistException)
            {
                // Swallow exception and return false - TryGetById pattern
            }
            return false;
        }

        public bool TryGetByName(string name, [System.Diagnostics.CodeAnalysis.MaybeNullWhen(false)] out IField value)
        {
            if (name == null)
            {
                value = null!;
                return false;
            }
            if (!_definitions.TryGetByName(name, out IFieldDefinition? def) || def == null)
            {
                value = null!;
                return false;
            }
            if (!TryGetById(def.Id, out IField? result) || result == null)
            {
                value = null!;
                return false;
            }
            value = result;
            return true;
        }

        [DebuggerStepThrough]
        IEnumerator IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }

        protected internal void SetField(IField field)
        {
            ArgumentNullException.ThrowIfNull(field);
            if (field.ReferenceName == null || !_definitions.Contains(field.ReferenceName)) throw new InvalidOperationException();

            _cache[field.FieldDefinition.Id] = field;
        }
    }
}