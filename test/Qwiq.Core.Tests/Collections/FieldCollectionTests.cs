using System;
using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using Qwiq.Exceptions;
using Qwiq.Mocks;
using Qwiq.Tests.Common;
using Shouldly;

namespace Qwiq.Collections
{
    /// <summary>
    /// Tests for FieldCollection methods using MockFieldCollection.
    /// </summary>
    [TestClass]
    public class Given_FieldCollection_with_fields : ContextSpecification
    {
        private MockFieldCollection _fieldCollection = null!;
        private MockWorkItem _workItem = null!;
        private IFieldDefinitionCollection _definitions = null!;

        public override void Given()
        {
            var wit = new MockWorkItemType("Bug");
            _workItem = new MockWorkItem(wit, new Dictionary<string, object?>
            {
                { "Id", 1 },
                { "Title", "Test Bug" },
                { "State", "New" }
            });
            _definitions = wit.FieldDefinitions;
            _fieldCollection = new MockFieldCollection(_workItem, _definitions);
        }

        [TestMethod]
        public void Then_Count_returns_definition_count()
        {
            _fieldCollection.Count.ShouldBe(_definitions.Count);
        }

        [TestMethod]
        public void Then_indexer_by_name_returns_field()
        {
            var field = _fieldCollection["Title"];
            field.ShouldNotBeNull();
            field.Name.ShouldBe("Title");
        }

        [TestMethod]
        public void Then_Contains_by_name_returns_true_for_existing_field()
        {
            _fieldCollection.Contains("Title").ShouldBeTrue();
        }

        [TestMethod]
        public void Then_Contains_by_name_returns_false_for_non_existing_field()
        {
            _fieldCollection.Contains("NonExistent").ShouldBeFalse();
        }

        [TestMethod]
        public void Then_TryGetByName_returns_true_for_existing_field()
        {
            _fieldCollection.TryGetByName("Title", out IField? field).ShouldBeTrue();
            field.ShouldNotBeNull();
        }

        [TestMethod]
        public void Then_TryGetByName_returns_false_for_non_existing_field()
        {
            _fieldCollection.TryGetByName("NonExistent", out IField? field).ShouldBeFalse();
            field.ShouldBeNull();
        }

        [TestMethod]
        public void Then_TryGetByName_with_null_returns_false()
        {
            _fieldCollection.TryGetByName(null!, out IField? field).ShouldBeFalse();
        }

        [TestMethod]
        public void Then_Contains_by_id_returns_true_for_existing_field()
        {
            var idField = _definitions["System.Id"];
            _fieldCollection.Contains(idField.Id).ShouldBeTrue();
        }

        [TestMethod]
        public void Then_Contains_by_id_returns_false_for_non_existing_id()
        {
            _fieldCollection.Contains(-999).ShouldBeFalse();
        }
    }

    [TestClass]
    public class Given_FieldCollection_indexer_by_index : ContextSpecification
    {
        private MockFieldCollection _fieldCollection = null!;
        private MockWorkItem _workItem = null!;
        private IFieldDefinitionCollection _definitions = null!;

        public override void Given()
        {
            var wit = new MockWorkItemType("Bug");
            _workItem = new MockWorkItem(wit, new Dictionary<string, object?>
            {
                { "Id", 1 },
                { "Title", "Test Bug" }
            });
            _definitions = wit.FieldDefinitions;
            _fieldCollection = new MockFieldCollection(_workItem, _definitions);
        }

        [TestMethod]
        public void Then_indexer_by_index_returns_field()
        {
            var field = _fieldCollection[0];
            field.ShouldNotBeNull();
        }

        [TestMethod]
        [ExpectedException(typeof(ArgumentOutOfRangeException))]
        public void Then_indexer_with_negative_index_throws()
        {
            var _ = _fieldCollection[-1];
        }

        [TestMethod]
        [ExpectedException(typeof(ArgumentOutOfRangeException))]
        public void Then_indexer_with_index_beyond_count_throws()
        {
            var _ = _fieldCollection[_definitions.Count + 1];
        }
    }

    [TestClass]
    public class Given_FieldCollection_indexer_by_name_with_null : ContextSpecification
    {
        private MockFieldCollection _fieldCollection = null!;
        private MockWorkItem _workItem = null!;

        public override void Given()
        {
            var wit = new MockWorkItemType("Bug");
            _workItem = new MockWorkItem(wit, new Dictionary<string, object?>
            {
                { "Id", 1 }
            });
            _fieldCollection = new MockFieldCollection(_workItem, wit.FieldDefinitions);
        }

        [TestMethod]
        [ExpectedException(typeof(ArgumentNullException))]
        public void Then_indexer_by_name_with_null_throws()
        {
            var _ = _fieldCollection[null!];
        }
    }

    [TestClass]
    public class Given_FieldCollection_GetById : ContextSpecification
    {
        private MockFieldCollection _fieldCollection = null!;
        private MockWorkItem _workItem = null!;
        private int _validId;

        public override void Given()
        {
            var wit = new MockWorkItemType("Bug");
            _workItem = new MockWorkItem(wit, new Dictionary<string, object?>
            {
                { "Id", 1 }
            });
            _fieldCollection = new MockFieldCollection(_workItem, wit.FieldDefinitions);
            _validId = wit.FieldDefinitions["System.Id"].Id;
        }

        [TestMethod]
        public void Then_GetById_returns_field_for_valid_id()
        {
            var field = _fieldCollection.GetById(_validId);
            field.ShouldNotBeNull();
        }

        [TestMethod]
        [ExpectedException(typeof(DeniedOrNotExistException))]
        public void Then_GetById_throws_for_invalid_id()
        {
            _fieldCollection.GetById(-999);
        }
    }

    [TestClass]
    public class Given_FieldCollection_TryGetById : ContextSpecification
    {
        private MockFieldCollection _fieldCollection = null!;
        private MockWorkItem _workItem = null!;
        private int _validId;

        public override void Given()
        {
            var wit = new MockWorkItemType("Bug");
            _workItem = new MockWorkItem(wit, new Dictionary<string, object?>
            {
                { "Id", 1 }
            });
            _fieldCollection = new MockFieldCollection(_workItem, wit.FieldDefinitions);
            _validId = wit.FieldDefinitions["System.Id"].Id;
        }

        [TestMethod]
        public void Then_TryGetById_returns_true_for_valid_id()
        {
            _fieldCollection.TryGetById(_validId, out IField? field).ShouldBeTrue();
            field.ShouldNotBeNull();
        }

        [TestMethod]
        public void Then_TryGetById_returns_false_for_invalid_id()
        {
            _fieldCollection.TryGetById(-999, out IField? field).ShouldBeFalse();
        }
    }

    [TestClass]
    public class Given_FieldCollection_SetField : ContextSpecification
    {
        private MockFieldCollection _fieldCollection = null!;
        private MockWorkItem _workItem = null!;
        private IFieldDefinition _fieldDef = null!;

        public override void Given()
        {
            var wit = new MockWorkItemType("Bug");
            _workItem = new MockWorkItem(wit, new Dictionary<string, object?>
            {
                { "Id", 1 },
                { "Title", "Test" }
            });
            _fieldCollection = new MockFieldCollection(_workItem, wit.FieldDefinitions);
            _fieldDef = wit.FieldDefinitions["Title"];
        }

        [TestMethod]
        public void Then_SetField_adds_field_to_cache()
        {
            var field = new MockField(_fieldDef, "New Title");
            _fieldCollection.SetField(field);
            _fieldCollection.GetById(_fieldDef.Id).ShouldNotBeNull();
        }

        [TestMethod]
        [ExpectedException(typeof(ArgumentNullException))]
        public void Then_SetField_with_null_throws()
        {
            _fieldCollection.SetField(null!);
        }
    }

    [TestClass]
    public class Given_FieldCollection_Contains_IField : ContextSpecification
    {
        private MockFieldCollection _fieldCollection = null!;
        private MockWorkItem _workItem = null!;
        private IFieldDefinition _fieldDef = null!;

        public override void Given()
        {
            var wit = new MockWorkItemType("Bug");
            _workItem = new MockWorkItem(wit, new Dictionary<string, object?>
            {
                { "Id", 1 },
                { "Title", "Test" }
            });
            _fieldCollection = new MockFieldCollection(_workItem, wit.FieldDefinitions);
            _fieldDef = wit.FieldDefinitions["Title"];
        }

        [TestMethod]
        public void Then_Contains_returns_true_for_field_in_collection()
        {
            // First access the field to add it to the cache
            var field = _fieldCollection["Title"];
            _fieldCollection.Contains(field).ShouldBeTrue();
        }

        [TestMethod]
        public void Then_Contains_returns_false_for_field_not_in_collection()
        {
            // Create a field with a different definition using static factory
            var otherDef = MockFieldDefinition.Create("Other.Field");
            var otherField = new MockField(otherDef, "value");
            _fieldCollection.Contains(otherField).ShouldBeFalse();
        }
    }

    [TestClass]
    public class Given_FieldCollection_Equals : ContextSpecification
    {
        private MockFieldCollection _fieldCollection1 = null!;
        private MockFieldCollection _fieldCollection2 = null!;

        public override void Given()
        {
            var wit = new MockWorkItemType("Bug");
            var workItem1 = new MockWorkItem(wit, new Dictionary<string, object?>
            {
                { "Id", 1 },
                { "Title", "Test" }
            });
            var workItem2 = new MockWorkItem(wit, new Dictionary<string, object?>
            {
                { "Id", 1 },
                { "Title", "Test" }
            });
            _fieldCollection1 = new MockFieldCollection(workItem1, wit.FieldDefinitions);
            _fieldCollection2 = new MockFieldCollection(workItem2, wit.FieldDefinitions);
        }

        [TestMethod]
        public void Then_Equals_with_null_returns_false()
        {
            _fieldCollection1.Equals(null).ShouldBeFalse();
        }

        [TestMethod]
        public void Then_Equals_same_reference_returns_true()
        {
            _fieldCollection1.Equals(_fieldCollection1).ShouldBeTrue();
        }

        [TestMethod]
        public void Then_object_and_typed_equality_agree_for_shared_fields()
        {
            for (var i = 0; i < _fieldCollection1.Count; i++)
            {
                _fieldCollection2.SetField(_fieldCollection1[i]);
            }

            _fieldCollection1.Equals(_fieldCollection2).ShouldBeTrue();
            object.Equals(_fieldCollection1, _fieldCollection2).ShouldBeTrue();
            object.Equals(_fieldCollection2, _fieldCollection1).ShouldBeTrue();
            _fieldCollection1.GetHashCode().ShouldBe(_fieldCollection2.GetHashCode());
        }

        [TestMethod]
        public void Then_a_field_lookup_does_not_change_equality_or_hashing()
        {
            _ = _fieldCollection1["Title"];
            _fieldCollection1.Equals(_fieldCollection2).ShouldBeFalse();
            var hash = _fieldCollection1.GetHashCode();
            _ = _fieldCollection1["Id"];
            _fieldCollection1.Equals(_fieldCollection2).ShouldBeFalse();
            _fieldCollection2.Equals(_fieldCollection1).ShouldBeFalse();
            _fieldCollection1.GetHashCode().ShouldBe(hash);
        }

        [TestMethod]
        public void Then_a_proxied_collection_equals_itself_even_with_fresh_field_wrappers()
        {
            var wit = new MockWorkItemType("Bug");
            var item = new MockWorkItem(wit, new Dictionary<string, object?> { { "Title", "Test" } });
            var fields = new FreshFieldCollection(item, wit.FieldDefinitions);
            var proxy = ExceptionHandlingDynamicProxyFactory.Create<IFieldCollection>(fields);

            proxy.Count.ShouldBeGreaterThan(0);
            proxy.Equals(proxy).ShouldBeTrue();
            proxy.Equals((object)proxy).ShouldBeTrue();
            fields.Equals(proxy).ShouldBeTrue();
            proxy.Equals(fields).ShouldBeTrue();
            proxy.GetHashCode().ShouldBe(fields.GetHashCode());
        }

        [TestMethod]
        public void Then_targetless_proxies_with_different_counts_are_not_equal()
        {
            var empty = new Mock<IFieldCollection>(MockBehavior.Loose);
            var single = new Mock<IFieldCollection>(MockBehavior.Loose);
            single.SetupGet(collection => collection.Count).Returns(1);
            Comparer.FieldCollection.Equals(empty.Object, single.Object).ShouldBeFalse();
        }

        [TestMethod]
        public void Then_read_only_and_live_collections_with_the_same_fields_share_a_hash()
        {
            var fields = new List<IField>();
            for (var i = _fieldCollection1.Count - 1; i >= 0; i--)
            {
                fields.Add(_fieldCollection1[i]);
            }

            var snapshot = new FieldSnapshot(fields);
            object.Equals(snapshot, _fieldCollection1).ShouldBeTrue();
            object.Equals(_fieldCollection1, snapshot).ShouldBeTrue();
            snapshot.GetHashCode().ShouldBe(_fieldCollection1.GetHashCode());
        }

        [TestMethod]
        public void Then_hashing_and_comparing_preserve_the_cached_fields()
        {
            _ = _fieldCollection1["Title"];
            using var iterator = _fieldCollection1.GetEnumerator();
            iterator.MoveNext().ShouldBeTrue();
            _ = _fieldCollection1.GetHashCode();
            _ = _fieldCollection1.Equals(_fieldCollection2);
            iterator.MoveNext().ShouldBeFalse();
            using var other = _fieldCollection2.GetEnumerator();
            other.MoveNext().ShouldBeFalse();
        }

        [TestMethod]
        public void Then_custom_lookup_keys_do_not_change_field_equality()
        {
            var fields = new List<IField> { _fieldCollection1["Title"] };
            var first = new FieldSnapshot(fields);
            var second = new FieldSnapshot(fields, 1);

            first.Equals(second).ShouldBeTrue();
            second.Equals(first).ShouldBeTrue();
            new HashSet<FieldSnapshot> { first, second }.Count.ShouldBe(1);
            new HashSet<FieldSnapshot> { second, first }.Count.ShouldBe(1);
        }

        [TestMethod]
        public void Then_a_field_with_a_custom_id_hashes_the_same_in_a_snapshot()
        {
            _fieldCollection1.SetField(new CustomIdField(_fieldCollection1[0].FieldDefinition));
            var fields = new List<IField>();
            for (var i = 0; i < _fieldCollection1.Count; i++)
            {
                fields.Add(_fieldCollection1[i]);
            }

            var snapshot = new FieldSnapshot(fields);
            object.Equals(_fieldCollection1, snapshot).ShouldBeTrue();
            snapshot.GetHashCode().ShouldBe(_fieldCollection1.GetHashCode());
            new HashSet<object> { snapshot }.Contains(_fieldCollection1).ShouldBeTrue();
        }

        private sealed class CustomIdField : MockField
        {
            public CustomIdField(IFieldDefinition definition) : base(definition)
            {
            }

            public override int Id => int.MaxValue;
        }

        private sealed class FieldSnapshot : ReadOnlyObjectWithIdCollection<IField, int>
        {
            public FieldSnapshot(List<IField> fields, int offset = 0)
                : base(fields, field => field.ReferenceName!, field => field.Id + offset)
            {
            }
        }

        // The SOAP adapter creates a fresh wrapper on each indexed lookup.
        private sealed class FreshFieldCollection : MockFieldCollection
        {
            public FreshFieldCollection(WorkItemCore item, IFieldDefinitionCollection definitions)
                : base(item, definitions)
            {
            }

            public override IField GetById(int id) => new MockField(base.GetById(id).FieldDefinition);
        }
    }

    [TestClass]
    public class Given_FieldCollection_GetEnumerator : ContextSpecification
    {
        private MockFieldCollection _fieldCollection = null!;
        private MockWorkItem _workItem = null!;

        public override void Given()
        {
            var wit = new MockWorkItemType("Bug");
            _workItem = new MockWorkItem(wit, new Dictionary<string, object?>
            {
                { "Id", 1 },
                { "Title", "Test" }
            });
            _fieldCollection = new MockFieldCollection(_workItem, wit.FieldDefinitions);
            // Access a field to populate the cache
            var _ = _fieldCollection["Title"];
        }

        [TestMethod]
        public void Then_GetEnumerator_returns_cached_fields()
        {
            var count = 0;
            foreach (var field in _fieldCollection)
            {
                field.ShouldNotBeNull();
                count++;
            }
            count.ShouldBeGreaterThan(0);
        }
    }
}
