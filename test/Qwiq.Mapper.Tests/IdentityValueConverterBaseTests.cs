using System.Collections.Generic;

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Qwiq.Identity;
using Shouldly;

namespace Qwiq.Mapper
{
    [TestClass]
    public class Given_a_single_value_and_an_IdentityValueConverterBase
    {
        [TestMethod]
        public void A_mapped_value_is_returned()
        {
            MapWith(new Dictionary<string, object> { { "Jane Doe", "jdoe" } }).ShouldBe("jdoe");
        }

        [TestMethod]
        public void A_null_mapped_value_returns_the_input()
        {
            MapWith(new Dictionary<string, object> { { "Jane Doe", null! } }).ShouldBe("Jane Doe");
        }

        [TestMethod]
        public void An_empty_result_returns_the_input()
        {
            MapWith(new Dictionary<string, object>()).ShouldBe("Jane Doe");
        }

        [TestMethod]
        public void A_null_result_returns_the_input()
        {
            MapWith(null).ShouldBe("Jane Doe");
        }

        private static object MapWith(IReadOnlyDictionary<string, object>? result)
        {
            return new StubConverter(result).Map("Jane Doe");
        }

        private class StubConverter : IdentityValueConverterBase
        {
            private readonly IReadOnlyDictionary<string, object>? _result;

            public StubConverter(IReadOnlyDictionary<string, object>? result)
            {
                _result = result;
            }

            public override IReadOnlyDictionary<string, object> Map(IEnumerable<string> values)
            {
                return _result!;
            }
        }
    }
}
