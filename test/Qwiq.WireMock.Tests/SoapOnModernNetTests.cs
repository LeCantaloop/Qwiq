using System;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shouldly;

namespace Qwiq.WireMock
{
    using Should = Shouldly.Should;

    // Each class below runs all checks of its base class through the factory of the SOAP package,
    // which uses the REST client on modern .NET.

    [TestClass]
    [TestCategory("WireMock")]
    public class Given_a_SOAP_WorkItem_on_modern_NET_When_fields_change : Given_a_REST_WorkItem_When_fields_change
    {
        protected override IWorkItemStore CreateStore(WireMockRestStoreContext context) => context.CreateSoapWorkItemStore();
    }

    [TestClass]
    [TestCategory("WireMock")]
    public class Given_a_SOAP_WorkItem_on_modern_NET_When_it_is_saved : Given_a_REST_WorkItem_When_it_is_saved
    {
        protected override IWorkItemStore CreateStore(WireMockRestStoreContext context) => context.CreateSoapWorkItemStore();
    }

    [TestClass]
    [TestCategory("WireMock")]
    public class Given_a_SOAP_WorkItemType_on_modern_NET_When_a_work_item_is_created : Given_a_REST_WorkItemType_When_a_work_item_is_created
    {
        protected override IWorkItemStore CreateStore(WireMockRestStoreContext context) => context.CreateSoapWorkItemStore();
    }

    [TestClass]
    [TestCategory("WireMock")]
    public class Given_a_SOAP_WorkItem_on_modern_NET_When_its_history_is_read : Given_a_REST_WorkItem_When_its_history_is_read
    {
        protected override IWorkItemStore CreateStore(WireMockRestStoreContext context) => context.CreateSoapWorkItemStore();
    }

    [TestClass]
    [TestCategory("WireMock")]
    public class Given_a_SOAP_query_on_modern_NET_that_returns_some_fields : Given_a_REST_query_that_returns_some_fields
    {
        protected override IWorkItemStore CreateStore(WireMockRestStoreContext context) => context.CreateSoapWorkItemStore();
    }

    [TestClass]
    [TestCategory("WireMock")]
    public class Given_a_SOAP_store_on_modern_NET_When_shared_data_is_read : Given_a_REST_store_When_shared_data_is_read
    {
        protected override IWorkItemStore CreateStore(WireMockRestStoreContext context) => context.CreateSoapWorkItemStore();
    }

    [TestClass]
    [TestCategory("WireMock")]
    public class Given_a_SOAP_store_on_modern_NET : RestChangeContextSpecification
    {
        protected override IWorkItemStore CreateStore(WireMockRestStoreContext context) => context.CreateSoapWorkItemStore();

        [TestMethod]
        public void The_configuration_has_the_SOAP_defaults()
        {
            var configuration = Store!.Configuration.ShouldBeOfType<Client.Soap.WorkItemStoreConfiguration>();

            configuration.WorkItemExpand.ShouldBe(WorkItemExpand.All);
            configuration.WorkItemErrorPolicy.ShouldBe(WorkItemErrorPolicy.Omit);
            configuration.DefaultFields.ShouldBe(CoreFieldRefNames.All);
        }

        [TestMethod]
        public void The_store_returns_the_public_types_of_the_SOAP_package()
        {
            var linkType = Store!.WorkItemLinkTypes[CoreLinkTypeReferenceNames.Hierarchy];

            linkType.ShouldBeOfType<Client.Soap.WorkItemLinkType>();
            linkType.ForwardEnd.ShouldBeOfType<Client.Soap.WorkItemLinkTypeEnd>().Id.ShouldBe(2);
            linkType.ReverseEnd.ShouldBeOfType<Client.Soap.WorkItemLinkTypeEnd>().Id.ShouldBe(-2);
            Store.Projects["WIT"].WorkItemTypes.ShouldBeOfType<Client.Soap.WorkItemTypeCollection>();
            Item.CreateHyperlink("https://example.com").ShouldBeOfType<Client.Soap.Hyperlink>();
            Item.Links.OfType<IHyperlink>().ShouldAllBe(link => link is Client.Soap.Hyperlink);
        }

        [TestMethod]
        public void A_link_type_without_a_known_ID_says_so()
        {
            var end = new Client.Soap.WorkItemLinkTypeEnd("Custom.Link-Forward", "Custom", null);

            Should.Throw<NotSupportedException>(() => end.Id).Message.ShouldContain("Custom.Link-Forward");
        }

        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public void A_related_link_from_a_query_has_the_ID_of_its_type(bool lazy)
        {
            Store!.Configuration.LazyLoadingEnabled = lazy;
            Stub.AnswerLinkQuery((5, 4, "System.LinkTypes.Related"));

            Store!.QueryLinks("SELECT [System.Id] FROM WorkItemLinks").Single().ShouldBeOfType<Client.Soap.WorkItemLinkInfo>().Id.ShouldBe(1);
        }

        [TestMethod]
        public void A_link_has_the_ID_of_its_type()
        {
            var end = new Client.Soap.WorkItemLinkTypeEnd("System.LinkTypes.Hierarchy-Forward", "Child", 2);

            new Client.Soap.WorkItemLinkInfo(1, 2, new Lazy<IWorkItemLinkTypeEnd?>(end)).Id.ShouldBe(2);
            new Client.Soap.WorkItemLinkInfo(0, 1, new Lazy<IWorkItemLinkTypeEnd?>((IWorkItemLinkTypeEnd?)null)).Id.ShouldBe(0);
        }
    }

    [TestClass]
    [TestCategory("WireMock")]
    public class Given_a_query_for_a_work_item_that_does_not_exist : RestChangeContextSpecification
    {
        public override void When()
        {
            Stub.BatchOf("null", Stub.ItemJson(3, "Active"));
        }

        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public void The_result_has_only_the_items_that_exist(bool lazy)
        {
            Store!.Configuration.LazyLoadingEnabled = lazy;

            Store.Query([999999, 5]).Single().Id.ShouldBe(5);
        }
    }
}
