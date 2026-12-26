using Qwiq.Mapper.Attributes;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace Qwiq.Mapper
{
    public class AnnotatedPropertyValidator : IAnnotatedPropertyValidator
    {
        private static readonly Type AttributeType = typeof(FieldDefinitionAttribute);
        private static readonly ConcurrentDictionary<Tuple<string?, RuntimeTypeHandle>, Dictionary<PropertyInfo, FieldDefinitionAttribute>> PropertiesThatExistOnWorkItem = new ConcurrentDictionary<Tuple<string?, RuntimeTypeHandle>, Dictionary<PropertyInfo, FieldDefinitionAttribute>>();
        private static readonly ConcurrentDictionary<PropertyInfo, FieldDefinitionAttribute?> PropertyInfoFields = new ConcurrentDictionary<PropertyInfo, FieldDefinitionAttribute?>();
        private readonly IPropertyInspector _inspector;
        private Func<IWorkItem, PropertyInfo, bool> _propertyInfoValidator = null!;

        public AnnotatedPropertyValidator(IPropertyInspector inspector)
        {
            _inspector = inspector ?? throw new ArgumentNullException(nameof(inspector));
            PropertyInfoValidator = (item, info) =>
            {
                var name = GetFieldDefinition(info)?.FieldName;
                var validName = !string.IsNullOrWhiteSpace(name);
                return validName && item.Fields.Contains(name!);
            };
        }

        public Func<IWorkItem, PropertyInfo, bool> PropertyInfoValidator
        {
            get => _propertyInfoValidator;
            set
            {
                _propertyInfoValidator = value;
                PropertiesThatExistOnWorkItem.Clear();
            }
        }

        public FieldDefinitionAttribute? GetFieldDefinition(PropertyInfo property)
        {
            ArgumentNullException.ThrowIfNull(property);
            return PropertyInfoFields.GetOrAdd(
                property,
                info => _inspector.GetAttribute<FieldDefinitionAttribute>(property));
        }

        /// <summary>
        /// Gets the properties of <paramref name="targetType"/> that have a <see cref="FieldDefinitionAttribute"/> and pass <see cref="PropertyInfoValidator"/> for <paramref name="workItem"/>.
        /// </summary>
        /// <param name="workItem">The work item to validate the properties against.</param>
        /// <param name="targetType">The type whose annotated properties are inspected.</param>
        /// <returns>The valid properties, each paired with its field definition. Results are cached by work item type and target type.</returns>
        /// <exception cref="InvalidOperationException"><see cref="PropertyInfoValidator"/> is null.</exception>
        public IEnumerable<KeyValuePair<PropertyInfo, FieldDefinitionAttribute>> GetValidAnnotatedProperties(IWorkItem workItem, Type targetType)
        {
            if (PropertyInfoValidator == null)
                throw new InvalidOperationException($"{nameof(PropertyInfoValidator)} cannot be null.");

            var workItemTypeName = workItem.WorkItemType;
            var key = new Tuple<string?, RuntimeTypeHandle>(workItemTypeName, targetType.TypeHandle);

            Dictionary<PropertyInfo, FieldDefinitionAttribute> ValueFactory(Tuple<string?, RuntimeTypeHandle> tuple)
            {
                var props = _inspector.GetAnnotatedProperties(targetType, AttributeType);
                var retval = new Dictionary<PropertyInfo, FieldDefinitionAttribute>();
                foreach (var prop in props.Where(p => p != null))
                {
                    var attribute = GetFieldDefinition(prop);
                    if (attribute == null) continue;

                    if (PropertyInfoValidator(workItem, prop))
                    {
                        retval.Add(prop, attribute);
                    }
                }

                return retval;
            }

            return PropertiesThatExistOnWorkItem.GetOrAdd(
                key,
                ValueFactory
            );
        }
    }
}