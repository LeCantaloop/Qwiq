using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Qwiq
{
    [TestClass]
    public class IdentityDescriptorTests
    {
        // Captured from the 15.112.1 SDK before the mapper was removed.
        private const byte WindowsIdentityId = 3;
        private const byte IdentityId = 4;
        private const byte ClaimsIdentityId = 5;
        private const byte BindPendingIdentityId = 6;
        private const byte UnauthenticatedIdentityId = 7;
        private const byte ServiceIdentityId = 8;
        private const byte AggregateIdentityId = 9;
        private const byte ImportedIdentityId = 10;
        private const byte ServerTestIdentityId = 100;
        private const byte ScopeId = 252;
        private const byte LicenseId = 253;
        private const byte ServicePrincipalId = 254;
        private const byte UnknownIdentityId = 255;

        [DataTestMethod]
        [DataRow(WindowsIdentityId, "System.Security.Principal.WindowsIdentity")]
        [DataRow(IdentityId, "Microsoft.TeamFoundation.Identity")]
        [DataRow(ClaimsIdentityId, "Microsoft.IdentityModel.Claims.ClaimsIdentity")]
        [DataRow(BindPendingIdentityId, "Microsoft.TeamFoundation.BindPendingIdentity")]
        [DataRow(UnauthenticatedIdentityId, "Microsoft.TeamFoundation.UnauthenticatedIdentity")]
        [DataRow(ServiceIdentityId, "Microsoft.TeamFoundation.ServiceIdentity")]
        [DataRow(AggregateIdentityId, "Microsoft.TeamFoundation.AggregateIdentity")]
        [DataRow(ImportedIdentityId, "Microsoft.TeamFoundation.ImportedIdentity")]
        [DataRow(ServerTestIdentityId, "Microsoft.VisualStudio.Services.Identity.ServerTestIdentity")]
        [DataRow(ScopeId, "System:Scope")]
        [DataRow(LicenseId, "System:License")]
        [DataRow(ServicePrincipalId, "System:ServicePrincipal")]
        [DataRow(UnknownIdentityId, "Microsoft.VisualStudio.Services.Identity.UnknownIdentity")]
        public void Preserves_legacy_id_and_canonical_name(byte id, string name)
        {
            var descriptor = new IdentityDescriptor(name.ToLowerInvariant(), "account");

            Assert.AreEqual(id, descriptor.IdentityTypeId);
            Assert.AreEqual(name, descriptor.IdentityType);
            Assert.AreEqual(name + ";account", descriptor.ToString());
        }

        [TestMethod]
        public void Unmapped_types_keep_their_names_for_lookup_and_sort_after_known_types()
        {
            var first = new IdentityDescriptor("unknown.one", "account");
            var second = new IdentityDescriptor("unknown.two", "ACCOUNT");
            var known = new IdentityDescriptor("System:ServicePrincipal", "account");

            Assert.AreEqual(byte.MaxValue, first.IdentityTypeId);
            Assert.AreEqual("unknown.one", first.IdentityType);
            Assert.AreEqual("unknown.two;ACCOUNT", second.ToString());
            Assert.AreNotEqual(first, second);
            Assert.IsTrue(first.CompareTo(second) < 0);
            Assert.IsTrue(second.CompareTo(first) > 0);
            Assert.IsTrue(known.CompareTo(first) < 0);
        }

        [TestMethod]
        public void Unmapped_type_and_identifier_use_case_insensitive_equality()
        {
            var first = new IdentityDescriptor("Custom.Type", "account");
            var second = new IdentityDescriptor("custom.type", "ACCOUNT");

            Assert.AreEqual(first, second);
            Assert.AreEqual(first.GetHashCode(), second.GetHashCode());
        }
    }
}
