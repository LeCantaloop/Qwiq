using System;

namespace Qwiq.Mapper.Attributes
{
    [AttributeUsage(AttributeTargets.Property)]
    public class FieldDefinitionAttribute : Attribute
    {
        /// <summary>Maps the property to the named field.</summary>
        /// <exception cref="ArgumentException">Value for <paramref name="name"/> cannot be null, empty, or only whitespace.</exception>
        public FieldDefinitionAttribute(string name)
            : this(name, false, null!)
        {
        }

        /// <summary>Maps the property to the named field and specifies whether conversion is required.</summary>
        /// <exception cref="ArgumentException">Value for <paramref name="name"/> cannot be null, empty, or only whitespace.</exception>
        public FieldDefinitionAttribute(string name, bool requireConversion)
            : this(name, requireConversion, null!)
        {
        }

        /// <summary>Maps the property to the named field and supplies a substitute for null values.</summary>
        /// <exception cref="ArgumentException">Value for <paramref name="name"/> cannot be null, empty, or only whitespace.</exception>
        public FieldDefinitionAttribute(string name, object? nullSubstitute)
            : this(name, false, nullSubstitute)
        {
        }

        /// <summary>Maps the property to the named field with conversion and null handling options.</summary>
        /// <exception cref="ArgumentException">Value for <paramref name="name"/> cannot be null, empty, or only whitespace.</exception>
        public FieldDefinitionAttribute(string name, bool requireConversion, object? nullSubstitute)
        {
            if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("Value cannot be null or whitespace.", nameof(name));
            FieldName = name;
            RequireConversion = requireConversion;
            NullSubstitute = nullSubstitute;
        }

        public string FieldName { get; }

        public object? NullSubstitute { get; }

        public bool RequireConversion { get; }
    }
}