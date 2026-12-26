using System;
using System.Diagnostics;
using System.Reflection;

namespace Qwiq.Mapper
{
    [DebuggerDisplay("{SourceField} -> {DestinationProperty.Name}")]
    public struct PropertyMap
    {
        public PropertyMap(PropertyInfo destinationProperty, string sourceField)
        {
            DestinationProperty = destinationProperty;
            SourceField = sourceField;
        }

        public PropertyInfo DestinationProperty { get; }
        public string SourceField { get; }
    }

    [DebuggerDisplay("{Source.WorkItemType} -> {Destination.Name}")]
    public struct TypePair
    {
        public TypePair(IWorkItem source, Type destination)
        {
            Source = source;
            Destination = destination;
        }

        public Type Destination { get; }
        public IWorkItem Source { get; }
    }

    public class AttributeMapException : ApplicationException
    {
        private readonly string? _message;

        public AttributeMapException()
        {
        }

        public AttributeMapException(string message)
            : base(message) => _message = message;

        public AttributeMapException(string message, Exception innerException)
            : base(message, innerException) => _message = message;

        public AttributeMapException(string message, Exception innerException, TypePair typePair, PropertyMap properties)

            : this(message, innerException)
        {
            Types = typePair;
            PropertyMap = properties;
        }

        public override string Message
        {
            get
            {
                var message = _message ?? string.Empty;
                var newLine = Environment.NewLine;

                // The default structs hold only nulls, so a missing value adds no section.
                var types = Types.GetValueOrDefault();
                var propertyMap = PropertyMap.GetValueOrDefault();

                if (types.Source != null && types.Destination != null)
                {
                    message = $"{message}{newLine}{newLine}Mapping types:";
                    message += $"{newLine}{types.Source.WorkItemType} -> {types.Destination.FullName}";
                }

                if (propertyMap.DestinationProperty != null && !string.IsNullOrEmpty(propertyMap.SourceField))
                {
                    message = $"{message}{newLine}{newLine}Property:";
                    message += $"{newLine}{propertyMap.SourceField} -> {propertyMap.DestinationProperty.Name}";
                }

                return message;
            }
        }

        public PropertyMap? PropertyMap { get; set; }
        public TypePair? Types { get; set; }
    }
}