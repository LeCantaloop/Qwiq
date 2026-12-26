using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq.Expressions;

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shouldly;
using Qwiq.Linq.Visitors;

namespace Qwiq.Linq
{
    [TestClass]
    public class Given_an_expression_without_a_query_type
    {
        [TestMethod]
        [DataRow(typeof(Version), typeof(Version), DisplayName = "Not a sequence")]
        [DataRow(typeof(Version[]), typeof(Version), DisplayName = "Array")]
        [DataRow(typeof(List<Version>), typeof(Version), DisplayName = "Generic argument is the element")]
        [DataRow(typeof(Dictionary<int, Version>), typeof(KeyValuePair<int, Version>), DisplayName = "Element comes from an interface")]
        [DataRow(typeof(VersionList), typeof(Version), DisplayName = "Non-generic type with a generic interface")]
        [DataRow(typeof(ArrayList), typeof(ArrayList), DisplayName = "Only non-generic interfaces")]
        public void The_underlying_type_is_the_element_type(Type expressionType, Type expected)
        {
            var query = new WiqlQueryBuilder().BuildQuery(Expression.Constant(null, expressionType));

            query.UnderlyingQueryType.ShouldBe(expected);
        }

        private class VersionList : List<Version>
        {
        }
    }
}
