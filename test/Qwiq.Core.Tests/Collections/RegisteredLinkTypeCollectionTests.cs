using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shouldly;

namespace Qwiq.Collections
{
    [TestClass]
    public class RegisteredLinkTypeCollectionTests
    {
        private static RegisteredLinkTypeCollection Create(params string[] names)
        {
            var types = new List<IRegisteredLinkType>();
            foreach (var name in names)
            {
                types.Add(new RegisteredLinkType(name));
            }

            return new RegisteredLinkTypeCollection(types);
        }

        [TestMethod]
        public void Equality_matches_names_without_case_or_order()
        {
            var first = Create("Hyperlink", "Attachment");
            var second = Create("attachment", "HYPERLINK");

            first.Equals(second).ShouldBeTrue();
            object.Equals(second, first).ShouldBeTrue();
            first.GetHashCode().ShouldBe(second.GetHashCode());
            new HashSet<RegisteredLinkTypeCollection> { first }.Contains(second).ShouldBeTrue();
        }

        [TestMethod]
        public void Equality_rejects_null_missing_or_different_names()
        {
            var types = Create("Hyperlink", "Attachment");
            types.Equals(null).ShouldBeFalse();
            types.Equals(Create("Hyperlink")).ShouldBeFalse();
            types.Equals(Create("Hyperlink", "Related")).ShouldBeFalse();
            types.Equals(types).ShouldBeTrue();
            Create().Equals(Create()).ShouldBeTrue();
        }
    }
}
