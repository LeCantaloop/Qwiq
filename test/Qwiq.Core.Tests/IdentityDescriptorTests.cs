using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Qwiq
{
    [TestClass]
    [System.CLSCompliant(false)]
    public class IdentityDescriptorTests
    {
        [DataTestMethod]
        [DataRow(3, "System.Security.Principal.WindowsIdentity")]
        [DataRow(4, "Microsoft.TeamFoundation.Identity")]
        [DataRow(5, "Microsoft.IdentityModel.Claims.ClaimsIdentity")]
        [DataRow(6, "Microsoft.TeamFoundation.BindPendingIdentity")]
        [DataRow(7, "Microsoft.TeamFoundation.UnauthenticatedIdentity")]
        [DataRow(8, "Microsoft.TeamFoundation.ServiceIdentity")]
        [DataRow(9, "Microsoft.TeamFoundation.AggregateIdentity")]
        [DataRow(10, "Microsoft.TeamFoundation.ImportedIdentity")]
        [DataRow(100, "Microsoft.VisualStudio.Services.Identity.ServerTestIdentity")]
        [DataRow(252, "System:Scope")]
        [DataRow(253, "System:License")]
        [DataRow(254, "System:ServicePrincipal")]
        [DataRow(255, "Microsoft.VisualStudio.Services.Identity.UnknownIdentity")]
        public void Preserves_legacy_id_and_canonical_name(int id, string name)
        {
            var descriptor = new IdentityDescriptor(name.ToLowerInvariant(), "account");

            Assert.AreEqual((byte)id, descriptor.IdentityTypeId);
            Assert.AreEqual(name, descriptor.IdentityType);
            Assert.AreEqual(name + ";account", descriptor.ToString());
        }

        [TestMethod]
        public void Unknown_types_keep_the_legacy_fallback_and_sort_after_known_types()
        {
            var first = new IdentityDescriptor("unknown.one", "account");
            var second = new IdentityDescriptor("unknown.two", "ACCOUNT");
            var known = new IdentityDescriptor("System:ServicePrincipal", "account");

            Assert.AreEqual(byte.MaxValue, first.IdentityTypeId);
            Assert.AreEqual("Microsoft.VisualStudio.Services.Identity.UnknownIdentity", first.IdentityType);
            Assert.AreEqual(first, second);
            Assert.AreEqual(first.GetHashCode(), second.GetHashCode());
            Assert.IsTrue(known.CompareTo(first) < 0);
        }
    }
}
