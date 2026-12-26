using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shouldly;

namespace Qwiq.WireMock
{
    using Should = Shouldly.Should;

    public abstract class RestChangeContextSpecification : WireMockRestContextSpecification
    {
        internal AzureDevOpsServerStub Stub { get; private set; } = null!;

        protected IWorkItem Item { get; private set; } = null!;

        public override void Given()
        {
            base.Given();
            Stub = new AzureDevOpsServerStub(Server);
        }

        public override void When()
        {
            Item = Store!.Query(5)!;
        }
    }

    [TestClass]
    [TestCategory("WireMock")]
    public class Given_a_REST_WorkItem_When_fields_change : RestChangeContextSpecification
    {
        [TestMethod]
        public void A_work_item_from_a_query_is_not_dirty()
        {
            Item.IsDirty.ShouldBeFalse();
            Item.IsValid().ShouldBeTrue();
            Item.Validate().ShouldBeEmpty();
            Stub.Changes.ShouldBeEmpty();
        }

        [TestMethod]
        public void A_changed_field_keeps_its_original_value()
        {
            Item.Title = "Changed";

            var field = Item.Fields[CoreFieldRefNames.Title];
            Item.Title.ShouldBe("Changed");
            Item.IsDirty.ShouldBeTrue();
            field.IsDirty.ShouldBeTrue();
            field.IsChangedByUser.ShouldBeTrue();
            field.OriginalValue.ShouldBe("First");
            Item.Fields[CoreFieldRefNames.State].IsDirty.ShouldBeFalse();
        }

        [TestMethod]
        public void A_field_that_gets_its_original_value_back_is_not_dirty()
        {
            Item.Title = "Changed";
            Item.Title = "First";

            Item.IsDirty.ShouldBeFalse();
        }

        [TestMethod]
        public void The_friendly_name_changes_the_same_field()
        {
            // The type stub gives the field the name "Title"
            Item["Title"] = "Changed";
            Item.Save();

            Stub.Saves.Single().Operations.ShouldBe(["test /rev 3", "add /fields/System.Title \"Changed\""]);
        }

        [TestMethod]
        public void Reset_discards_all_changes()
        {
            Item.Title = "Changed";
            Item.Links.Clear();
            Item.Attachments.Single().Comment = "Changed";

            Item.Reset();

            Item.IsDirty.ShouldBeFalse();
            Item.Title.ShouldBe("First");
            Item.Links.Count.ShouldBe(5);
            Item.Attachments.Single().Comment.ShouldBeEmpty();
        }

        [TestMethod]
        public void Close_discards_all_changes()
        {
            Item.Title = "Changed";
            Item.Close();
            Item.Title.ShouldBe("First");
        }

        [TestMethod]
        public void Open_reads_the_latest_revision()
        {
            Stub.Latest(Stub.ItemJson(9, "Closed"));
            Item.Open();
            Item.Rev.ShouldBe(9);
            Item.State.ShouldBe("Closed");
        }

        [TestMethod]
        [DataRow(CoreFieldRefNames.Id)]
        [DataRow(CoreFieldRefNames.WorkItemType)]
        [DataRow(CoreFieldRefNames.CreatedDate)]
        public void A_read_only_field_rejects_a_change(string name)
        {
            Item.Fields[name].IsEditable.ShouldBeFalse();
            Should.Throw<InvalidOperationException>(() => Item[name] = name == CoreFieldRefNames.CreatedDate ? DateTime.UtcNow : "9");
            Item.IsDirty.ShouldBeFalse();
        }

        [TestMethod]
        public void Text_becomes_the_type_of_the_field()
        {
            Item["Microsoft.VSTS.Common.Priority"] = "1";
            Item["Microsoft.VSTS.Common.Priority"].ShouldBe(1);
        }

        [TestMethod]
        public void Text_that_is_not_a_number_is_not_valid()
        {
            Item["Microsoft.VSTS.Common.Priority"] = "high";

            Item.IsValid().ShouldBeFalse();
            Item.Validate().Single().ValidationState.ShouldBe(ValidationState.InvalidType);
            Stub.Changes.ShouldBeEmpty();
        }

        [TestMethod]
        public void The_area_ID_follows_the_area_path()
        {
            Item.AreaPath = @"WIT\Web";
            Item.AreaId.ShouldBe(13);
            Item.Fields[CoreFieldRefNames.AreaId].IsDirty.ShouldBeTrue();

            Item.AreaId = 12;
            Item.IsDirty.ShouldBeFalse();
        }

        [TestMethod]
        public void The_area_of_the_project_itself_has_an_ID_and_a_path()
        {
            Stub.Latest(Stub.ItemJson(3, "Active", areaId: 13, areaPath: @"WIT\\Web"));
            Stub.BatchOf(Stub.ItemJson(3, "Active", areaId: 13, areaPath: @"WIT\\Web"));
            var item = Store!.Query(5)!;
            item.AreaId.ShouldBe(13);

            item.AreaPath = "WIT";
            item.AreaId.ShouldBe(12);

            item.Reset();
            item.AreaId = 12;
            item.AreaPath.ShouldBe("WIT");

            Store!.Projects["WIT"].AreaRootNodes.Select(n => n.Name).ShouldBe([@"WIT\Web"]);
        }

        [TestMethod]
        public void The_node_name_and_the_levels_follow_the_area()
        {
            Item.AreaPath = @"WIT\Web";
            Item[CoreFieldRefNames.NodeName].ShouldBe("Web");
            Item["System.AreaLevel1"].ShouldBe("WIT");
            Item["System.AreaLevel2"].ShouldBe("Web");
            Item["System.AreaLevel3"].ShouldBe(string.Empty);

            Item.Reset();
            Item.AreaId = 13;
            Item[CoreFieldRefNames.NodeName].ShouldBe("Web");
            Stub.Changes.ShouldBeEmpty();
        }

        [TestMethod]
        public void An_area_that_does_not_exist_does_not_change_the_area_ID()
        {
            Item.AreaPath = @"WIT\Nope";
            Item.AreaPath.ShouldBe(@"WIT\Nope");
            Item.AreaId.ShouldBe(12);
        }

        [TestMethod]
        public void An_area_ID_that_does_not_exist_is_rejected()
        {
            Should.Throw<Client.Rest.ValidationException>(() => Item.AreaId = 99999);
            Should.Throw<Client.Rest.ValidationException>(() => Item.AreaId = null);
            Item.AreaId.ShouldBe(12);
            Item.IsDirty.ShouldBeFalse();
        }

        [TestMethod]
        public void A_value_gets_the_type_of_the_field_and_no_spaces_around_it()
        {
            Item.Title = "  First ";
            Item.IsDirty.ShouldBeFalse();

            Item.Title = "   ";
            Item[CoreFieldRefNames.Title].ShouldBe(string.Empty);

            Item[CoreFieldRefNames.Title] = 7;
            Item[CoreFieldRefNames.Title].ShouldBe("7");

            Item["Microsoft.VSTS.Common.Priority"] = 3L;
            Item["Microsoft.VSTS.Common.Priority"].ShouldBeOfType<int>().ShouldBe(3);
        }

        [TestMethod]
        public void An_empty_text_is_not_a_number()
        {
            Item["Microsoft.VSTS.Common.Priority"] = string.Empty;
            Item.Validate().Single().ValidationState.ShouldBe(ValidationState.InvalidType);
        }

        [TestMethod]
        [DataRow(0x0001)]
        [DataRow(0xD800)]
        public void A_title_with_a_character_that_is_not_permitted_is_not_valid(int character)
        {
            Item.Title = "a" + (char)character + "b";
            Item.Validate().Single().ValidationState.ShouldBe(ValidationState.InvalidCharacters);
            Stub.Changes.ShouldBeEmpty();
        }

        [TestMethod]
        public void A_date_that_the_server_cannot_store_is_not_valid()
        {
            Item["Microsoft.VSTS.Common.ClosedDate"] = new DateTime(1700, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            Item.Validate().Single().ValidationState.ShouldBe(ValidationState.InvalidDate);

            Item["Microsoft.VSTS.Common.ClosedDate"] = "not a date";
            Item.Validate().Single().ValidationState.ShouldBe(ValidationState.InvalidType);
            Stub.Changes.ShouldBeEmpty();
        }

        [TestMethod]
        public void A_text_field_without_a_value_is_an_empty_text()
        {
            Item["Microsoft.VSTS.TCM.ReproSteps"].ShouldBe(string.Empty);
            Item["Microsoft.VSTS.Common.ClosedDate"].ShouldBeNull();

            Item["Microsoft.VSTS.Common.Severity"] = null;
            Item["Microsoft.VSTS.Common.Severity"].ShouldBe(string.Empty);
            Item["Microsoft.VSTS.Common.Priority"] = null;
            Item["Microsoft.VSTS.Common.Priority"].ShouldBeNull();
        }

        [TestMethod]
        public void Required_fields_come_from_the_work_item_type()
        {
            Item.Fields[CoreFieldRefNames.Title].IsRequired.ShouldBeTrue();
            Item.Fields[CoreFieldRefNames.Description].IsRequired.ShouldBeFalse();
        }

        [TestMethod]
        public void The_fields_enumerate_without_a_read_first()
        {
            Item.Fields.ToList().Count.ShouldBe(Item.Fields.Count);
            Item.Fields.Select(f => f.ReferenceName).ShouldContain(CoreFieldRefNames.Title);
        }

        [TestMethod]
        public void The_server_validates_the_changes()
        {
            Stub.AnswerNextWithRuleErrors((CoreFieldRefNames.Title, "required, invalidEmpty"), (CoreFieldRefNames.State, "required, hasValues, limitedToValues, invalidListValue"));
            Item.Title = string.Empty;
            Item.State = "NoSuchState";

            Item.IsValid().ShouldBeFalse();
            Item.Validate().ToDictionary(f => f.ReferenceName!, f => f.ValidationState).ShouldBe(
                new Dictionary<string, ValidationState>
                {
                    [CoreFieldRefNames.Title] = ValidationState.InvalidEmpty,
                    [CoreFieldRefNames.State] = ValidationState.InvalidListValue
                },
                ignoreOrder: true);
            Item.Fields[CoreFieldRefNames.Title].IsValid.ShouldBeFalse();
            Item.Fields[CoreFieldRefNames.AreaPath].IsValid.ShouldBeTrue();

            // One request answers all of these questions, and it does not save
            Stub.Changes.Single().IsValidation.ShouldBeTrue();
            Stub.Saves.ShouldBeEmpty();
        }

        [TestMethod]
        [DataRow("WorkItemFieldInvalidException", "TF401326: Invalid field status 'InvalidType' for field 'System.Title'.", CoreFieldRefNames.Title, ValidationState.InvalidType)]
        [DataRow("WorkItemFieldInvalidTreeNameException", "TF401347: Invalid tree name given for work item 5, field 'System.AreaPath'.", CoreFieldRefNames.AreaPath, ValidationState.InvalidPath)]
        public void An_error_that_the_server_finds_before_the_rules_belongs_to_a_field(string type, string message, string field, ValidationState state)
        {
            Stub.AnswerNextWithError(400, type, message);
            Item.Title = "Changed";
            Item.AreaPath = @"WIT\Nope";

            var invalid = Item.Validate().Single();
            invalid.ReferenceName.ShouldBe(field);
            invalid.ValidationState.ShouldBe(state);
        }

        [TestMethod]
        public void ApplyRules_shows_the_values_that_the_server_sets()
        {
            Stub.AnswerNext(200, Stub.ItemJson(3, "Resolved", reason: "Fixed"));
            Item.State = "Resolved";
            Item.ApplyRules();

            var reason = Item.Fields[CoreFieldRefNames.Reason];
            reason.Value.ShouldBe("Fixed");
            reason.IsDirty.ShouldBeTrue();
            reason.IsChangedByUser.ShouldBeFalse();
            Stub.Saves.ShouldBeEmpty();
        }

        [TestMethod]
        public void A_dependent_field_shows_the_value_that_the_rules_set()
        {
            Stub.AnswerNext(200, Stub.ItemJson(3, "Resolved", reason: "Fixed"));
            Item.State = "Resolved";
            Stub.Changes.ShouldBeEmpty();

            Item.Title.ShouldBe("First");
            Stub.Changes.ShouldBeEmpty();

            Item[CoreFieldRefNames.Reason].ShouldBe("Fixed");
            Item.Fields[CoreFieldRefNames.Reason].IsDirty.ShouldBeTrue();
            Item.Fields[CoreFieldRefNames.Reason].IsChangedByUser.ShouldBeFalse();
            Stub.Changes.Count.ShouldBe(1);
            Stub.Saves.ShouldBeEmpty();
        }

        [TestMethod]
        public void A_field_that_a_rule_clears_has_no_value()
        {
            // The response does not have a field without a value
            Stub.AnswerNext(200, Stub.ItemJson(3, "Resolved", severity: null));
            Item["Microsoft.VSTS.Common.Severity"].ShouldBe("3 - Medium");
            Item.State = "Resolved";
            Item.ApplyRules();

            Item["Microsoft.VSTS.Common.Severity"].ShouldBe(string.Empty);
            Item.Fields["Microsoft.VSTS.Common.Severity"].IsDirty.ShouldBeTrue();
            Item.Fields["Microsoft.VSTS.Common.Severity"].IsChangedByUser.ShouldBeFalse();
            Item[CoreFieldRefNames.ChangedDate].ShouldNotBeNull();
        }

        [TestMethod]
        public void A_date_that_the_server_sets_on_save_has_no_value_before()
        {
            const string Priority = "\"Microsoft.VSTS.Common.Priority\":2";
            var response = Stub.ItemJson(3, "Closed", reason: "Fixed");
            Stub.AnswerNext(200, response.Replace(Priority, Priority + ",\"Microsoft.VSTS.Common.ClosedDate\":\"1753-01-01T00:00:00Z\"", StringComparison.Ordinal));
            Item.State = "Closed";

            Item["Microsoft.VSTS.Common.ClosedDate"].ShouldBeNull();
            Item[CoreFieldRefNames.Reason].ShouldBe("Fixed");
        }

        [TestMethod]
        public void A_dependent_field_keeps_its_value_when_the_rules_reject_the_change()
        {
            Stub.AnswerNextWithRuleErrors((CoreFieldRefNames.State, "invalidListValue"));
            Item.State = "NoSuchState";

            Item[CoreFieldRefNames.Reason].ShouldBe("New");
            Item[CoreFieldRefNames.Reason].ShouldBe("New");
            Stub.Changes.Count.ShouldBe(1);
            Item.IsValid().ShouldBeFalse();
        }

        [TestMethod]
        public void A_dependent_field_that_the_caller_sets_is_saved_even_with_its_original_value()
        {
            Item.State = "Resolved";
            Item[CoreFieldRefNames.Reason] = "New";
            Item.Save();

            Stub.Changes.Count.ShouldBe(1);
            Stub.Saves.Single().Operations.ShouldBe(["test /rev 3", "add /fields/System.State \"Resolved\"", "add /fields/System.Reason \"New\""]);
        }

        [TestMethod]
        public void Dates_are_in_local_time()
        {
            var created = new DateTime(2025, 12, 4, 22, 0, 16, 113, DateTimeKind.Utc);

            Item.CreatedDate.ShouldBe(created.ToLocalTime());
            Item.CreatedDate.Kind.ShouldBe(DateTimeKind.Local);
            ((DateTime)Item.Revisions.First()[CoreFieldRefNames.CreatedDate]!).Kind.ShouldBe(DateTimeKind.Local);
        }

        [TestMethod]
        public void A_changed_date_is_local_and_is_saved_in_UTC()
        {
            var date = new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Local);
            Item["Microsoft.VSTS.Common.ClosedDate"] = date;

            Item["Microsoft.VSTS.Common.ClosedDate"].ShouldBe(date);
            Item.Save();
            Stub.Saves.Single().Operations[1].ShouldBe($"add /fields/Microsoft.VSTS.Common.ClosedDate \"{date.ToUniversalTime():yyyy-MM-ddTHH:mm:ssZ}\"");
        }

        [TestMethod]
        public void Counts_come_from_the_relations()
        {
            Item.AttachedFileCount.ShouldBe(1);
            Item.ExternalLinkCount.ShouldBe(1);
            Item.HyperlinkCount.ShouldBe(1);
            Item.RelatedLinkCount.ShouldBe(3);
            Item.IsDirty.ShouldBeFalse();
        }
    }

    [TestClass]
    [TestCategory("WireMock")]
    public class Given_a_REST_WorkItem_When_it_is_saved : RestChangeContextSpecification
    {
        [TestMethod]
        public void Save_sends_nothing_without_a_change()
        {
            Item.Save();
            Stub.Changes.ShouldBeEmpty();
        }

        [TestMethod]
        public void Save_sends_only_the_changes_and_shows_the_saved_revision()
        {
            Stub.AnswerNext(200, Stub.ItemJson(4, "Active", title: "Changed"));
            Item.Title = "Changed";
            Item["Microsoft.VSTS.Common.Severity"] = null;
            Item.History = "A comment";

            Item.Save();

            var save = Stub.Saves.Single();
            save.Method.ShouldBe("PATCH");
            save.Operations.ShouldBe([
                "test /rev 3",
                "add /fields/System.Title \"Changed\"",
                "add /fields/Microsoft.VSTS.Common.Severity \"\"",
                "add /fields/System.History \"A comment\""
]);
            Item.IsDirty.ShouldBeFalse();
            Item.Rev.ShouldBe(4);
            Item.Title.ShouldBe("Changed");
        }

        [TestMethod]
        public void Save_sends_link_and_attachment_changes()
        {
            Item.Links.Remove(Item.CreateRelatedLink(4)).ShouldBeTrue();
            Item.Links.Remove(Item.Links.OfType<IExternalLink>().Single()).ShouldBeTrue();
            Item.Links.Add(Item.CreateHyperlink("https://example.com/new"));
            Item.Links.Add(Item.CreateRelatedLink(6));
            Item.Links.Add(Item.CreateRelatedLink(8, Store!.WorkItemLinkTypes[CoreLinkTypeReferenceNames.Hierarchy].ForwardEnd));
            Item.Attachments.Single().Comment = "A cat";
            Item.IsDirty.ShouldBeTrue();

            Item.Save();

            Stub.Saves.Single().Operations.ShouldBe(new[]
            {
                "test /rev 3",
                "add /relations/2/attributes/comment \"A cat\"",
                "remove /relations/3",
                "remove /relations/0",
                "add /relations/- {\"rel\":\"Hyperlink\",\"url\":\"https://example.com/new\",\"attributes\":{}}",
                $"add /relations/- {{\"rel\":\"System.LinkTypes.Related\",\"url\":\"{BaseUrl}/_apis/wit/workItems/6\",\"attributes\":{{}}}}",
                $"add /relations/- {{\"rel\":\"System.LinkTypes.Hierarchy-Forward\",\"url\":\"{BaseUrl}/_apis/wit/workItems/8\",\"attributes\":{{}}}}"
            });
        }

        [TestMethod]
        public void A_caller_can_keep_the_links_and_attachments_after_a_save()
        {
            var links = Item.Links;
            var attachment = Item.Attachments.Single();
            links.Add(Item.CreateHyperlink("https://example.com/first"));
            attachment.Comment = "First";
            Item.Save();
            Item.IsDirty.ShouldBeFalse();

            links.Add(Item.CreateHyperlink("https://example.com/second"));
            attachment.Comment = "Second";
            Item.IsDirty.ShouldBeTrue();
            Item.Save();

            Stub.Saves.Count.ShouldBe(2);
            Stub.Saves[1].Operations.ShouldBe(
            [
                "test /rev 4",
                "add /relations/2/attributes/comment \"Second\"",
                "add /relations/- {\"rel\":\"Hyperlink\",\"url\":\"https://example.com/second\",\"attributes\":{}}"
            ]);
        }

        [TestMethod]
        public void A_caller_can_keep_the_links_and_attachments_after_a_reset()
        {
            var links = Item.Links;
            var attachment = Item.Attachments.Single();
            links.Clear();
            attachment.Comment = "First";

            Item.Reset();
            links.Count.ShouldBe(5);
            attachment.Comment.ShouldBeEmpty();

            attachment.Comment = "Second";
            Item.IsDirty.ShouldBeTrue();
        }

        [TestMethod]
        public void An_attachment_that_the_work_item_lost_rejects_a_change()
        {
            var attachment = Item.Attachments.Single();
            Stub.AnswerNext(200, Stub.ItemJson(4, "Active", relations: string.Empty));
            Item.Title = "Changed";
            Item.Save();

            Item.Attachments.ShouldBeEmpty();
            Should.Throw<InvalidOperationException>(() => attachment.Comment = "Lost");
        }

        [TestMethod]
        public void A_link_cannot_be_added_two_times_or_to_the_same_work_item()
        {
            Should.Throw<InvalidOperationException>(() => Item.Links.Add(Item.CreateRelatedLink(4)));
            Should.Throw<InvalidOperationException>(() => Item.Links.Add(Item.CreateRelatedLink(5)));
            Item.IsDirty.ShouldBeFalse();
        }

        [TestMethod]
        public void A_removed_link_that_is_added_again_is_not_a_change()
        {
            var link = Item.Links.OfType<IHyperlink>().Single();
            Item.Links.Remove(link);
            Item.IsDirty.ShouldBeTrue();
            Item.Links.Add(link);
            Item.IsDirty.ShouldBeFalse();
        }

        [TestMethod]
        public void A_rule_error_stops_the_save_and_keeps_the_changes()
        {
            Stub.AnswerNextWithRuleErrors((CoreFieldRefNames.Title, "required, invalidEmpty"));
            Item.Title = string.Empty;

            Should.Throw<InvalidOperationException>(() => Item.Save()).Message.ShouldContain("TF401320");
            Item.IsDirty.ShouldBeTrue();
            Item.Fields[CoreFieldRefNames.Title].ValidationState.ShouldBe(ValidationState.InvalidEmpty);
        }

        [TestMethod]
        public void A_server_rejection_becomes_a_ServerRejectedChangesException()
        {
            Stub.AnswerNextWithError(400, "WorkItemLinkInvalidException", "TF201036: You cannot add a Child link.");
            Item.Links.Add(Item.CreateRelatedLink(6));
            Should.Throw<ServerRejectedChangesException>(() => Item.Save(SaveFlags.MergeAll));
        }

        [TestMethod]
        public void A_conflict_without_a_merge_flag_throws()
        {
            Stub.AnswerNextWithConflict();
            Item.Title = "Changed";

            Should.Throw<InvalidOperationException>(() => Item.Save()).GetType().Name.ShouldBe("ItemAlreadyUpdatedOnServerException");
            Item.Title.ShouldBe("Changed");
            Item.Rev.ShouldBe(3);
        }

        [TestMethod]
        public void MergeAll_saves_when_the_other_user_changed_another_field()
        {
            Stub.AnswerNextWithConflict();
            Stub.Latest(Stub.ItemJson(5, "Resolved"));
            Item.Title = "Changed";

            Item.Save(SaveFlags.MergeAll);

            Stub.Saves.Select(s => string.Join("|", s.Operations)).ShouldBe([
                "test /rev 3|add /fields/System.Title \"Changed\"",
                "test /rev 5|add /fields/System.Title \"Changed\""
]);
        }

        [TestMethod]
        public void MergeAll_reports_a_field_that_both_users_changed()
        {
            Stub.AnswerNextWithConflict();
            Stub.Latest(Stub.ItemJson(5, "Active", title: "Theirs"));
            Item.Title = "Mine";

            var exception = Should.Throw<InvalidOperationException>(() => Item.Save(SaveFlags.MergeAll));

            var conflict = ((Client.Rest.ItemAlreadyUpdatedOnServerException)exception).FieldConflicts.Single();
            conflict.FieldReferenceName.ShouldBe(CoreFieldRefNames.Title);
            conflict.BaselineValue.ShouldBe("First");
            conflict.LocalValue.ShouldBe("Mine");
            conflict.ServerValue.ShouldBe("Theirs");
            Stub.Saves.Count.ShouldBe(1);
        }

        [TestMethod]
        public void A_save_after_a_reported_conflict_keeps_the_local_value()
        {
            // The SOAP client also moves to the latest revision before it reports the conflict
            Stub.AnswerNextWithConflict();
            Stub.Latest(Stub.ItemJson(5, "Active", title: "Theirs"));
            Item.Title = "Mine";
            Should.Throw<InvalidOperationException>(() => Item.Save(SaveFlags.MergeAll));

            Item.Rev.ShouldBe(5);
            Item.Title.ShouldBe("Mine");
            Item.Fields[CoreFieldRefNames.Title].OriginalValue.ShouldBe("Theirs");

            Item.Save();
            Stub.Saves[1].Operations.ShouldBe(["test /rev 5", "add /fields/System.Title \"Mine\""]);
        }

        [TestMethod]
        public void MergeAll_keeps_link_and_attachment_changes()
        {
            var links = Item.Links;
            var attachment = Item.Attachments.Single();
            Stub.AnswerNextWithConflict();
            Stub.Latest(Stub.ItemJson(5, "Resolved"));
            links.Remove(Item.CreateRelatedLink(4)).ShouldBeTrue();
            links.Add(Item.CreateRelatedLink(6));
            attachment.Comment = "A cat";

            Item.Save(SaveFlags.MergeAll);

            Stub.Saves[1].Operations.ShouldBe(
            [
                "test /rev 5",
                "add /relations/2/attributes/comment \"A cat\"",
                "remove /relations/0",
                $"add /relations/- {{\"rel\":\"System.LinkTypes.Related\",\"url\":\"{BaseUrl}/_apis/wit/workItems/6\",\"attributes\":{{}}}}"
            ]);
        }

        [TestMethod]
        public void MergeAll_reports_a_conflict_when_the_merged_work_item_breaks_a_rule()
        {
            Stub.AnswerNextWithConflict();
            Stub.AnswerNextWithRuleErrors((CoreFieldRefNames.Title, "invalidNotOldValue"));
            Stub.Latest(Stub.ItemJson(5, "Resolved"));
            Item.Title = "Changed";

            Should.Throw<InvalidOperationException>(() => Item.Save(SaveFlags.MergeAll)).GetType().Name.ShouldBe("ItemAlreadyUpdatedOnServerException");
            Item.IsValid().ShouldBeFalse();
        }

        [TestMethod]
        public void MergeAll_reports_a_conflict_when_the_server_rejects_the_merged_work_item()
        {
            Stub.AnswerNextWithConflict();
            Stub.AnswerNextWithError(400, "WorkItemLinkInvalidException", "TF201036: You cannot add a Child link.");
            Stub.Latest(Stub.ItemJson(5, "Resolved"));
            Item.Links.Add(Item.CreateRelatedLink(6));

            Should.Throw<InvalidOperationException>(() => Item.Save(SaveFlags.MergeAll)).GetType().Name.ShouldBe("ItemAlreadyUpdatedOnServerException");
        }

        [TestMethod]
        public void MergeLinks_saves_when_only_links_changed()
        {
            Stub.AnswerNextWithConflict();
            Stub.Latest(Stub.ItemJson(5, "Active", relations: string.Empty));
            Item.Links.Add(Item.CreateRelatedLink(6));

            Item.Save(SaveFlags.MergeLinks);

            Stub.Saves.Count.ShouldBe(2);
            Stub.Saves[1].Operations[0].ShouldBe("test /rev 5");
        }

        [TestMethod]
        public void MergeLinks_throws_when_a_field_changed()
        {
            Stub.AnswerNextWithConflict();
            Stub.Latest(Stub.ItemJson(5, "Resolved"));
            Item.Links.Add(Item.CreateRelatedLink(6));

            Should.Throw<InvalidOperationException>(() => Item.Save(SaveFlags.MergeLinks));
            Stub.Saves.Count.ShouldBe(1);
        }
    }

    [TestClass]
    [TestCategory("WireMock")]
    public class Given_a_REST_WorkItemType_When_a_work_item_is_created : RestChangeContextSpecification
    {
        private IWorkItem _new = null!;

        public override void When()
        {
            base.When();
            _new = Store!.Projects["WIT"].WorkItemTypes["Bug"].NewWorkItem();
        }

        [TestMethod]
        public void A_new_work_item_has_the_default_values()
        {
            _new.Id.ShouldBe(0);
            _new.State.ShouldBe("New");
            _new.AreaPath.ShouldBe("WIT");
            _new.Type.Name.ShouldBe("Bug");
            _new["Microsoft.VSTS.Common.StateChangeDate"].ShouldBeNull();
            _new.IsDirty.ShouldBeTrue();
            _new.Revisions.ShouldBeEmpty();
        }

        [TestMethod]
        public void A_new_work_item_can_be_validated_before_a_change()
        {
            Stub.AnswerNextWithRuleErrors((CoreFieldRefNames.Title, "required, invalidEmpty"));

            _new.Validate().Single().ReferenceName.ShouldBe(CoreFieldRefNames.Title);

            // The server rejects a patch that has no operation
            Stub.Changes.Single().Operations.ShouldBe(["add /fields/System.AreaPath \"WIT\""]);
        }

        [TestMethod]
        public void Save_creates_the_work_item()
        {
            _new.Title = "First";
            _new.Links.Add(_new.CreateHyperlink("https://example.com"));
            _new.Save();

            var save = Stub.Saves.Single();
            save.Method.ShouldBe("POST");
            save.Url.ShouldContain("/WIT/_apis/wit/workItems/$Bug");
            save.Operations.ShouldBe(
            [
                "add /fields/System.Title \"First\"",
                "add /relations/- {\"rel\":\"Hyperlink\",\"url\":\"https://example.com\",\"attributes\":{}}"
            ]);
            _new.Id.ShouldBe(5);
            _new.IsDirty.ShouldBeFalse();
        }

        [TestMethod]
        public void A_cleared_default_value_is_sent_when_the_work_item_is_created()
        {
            _new.Title = "First";
            _new["Microsoft.VSTS.Common.Priority"] = null;
            _new.IsValid().ShouldBeTrue();
            _new.Save();

            Stub.Changes.Count.ShouldBe(2);
            foreach (var change in Stub.Changes)
            {
                change.Operations.ShouldBe(["add /fields/System.Title \"First\"", "add /fields/Microsoft.VSTS.Common.Priority \"\""]);
            }
        }

        [TestMethod]
        public void A_copy_has_the_values_and_links_but_not_the_state_and_children()
        {
            var copy = Item.Copy();

            copy.Id.ShouldBe(0);
            copy.Title.ShouldBe("First");
            copy.State.ShouldBe("New");
            copy.History.ShouldBe("Copied from <a href='x-mvwit:workitem/5'>Bug 5</a>.");
            copy.Links.OfType<IRelatedLink>().Select(l => l.RelatedWorkItemId).ShouldBe([4, 3, 5]);
            copy.Links.OfType<IHyperlink>().Count().ShouldBe(1);
            copy.Links.OfType<IExternalLink>().Count().ShouldBe(1);
            copy.Attachments.ShouldBeEmpty();
            Item.IsDirty.ShouldBeFalse();
        }

        [TestMethod]
        public void A_copy_drops_a_value_that_the_rules_reject()
        {
            Item["Microsoft.VSTS.Common.ClosedDate"] = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            Stub.AnswerNextWithRuleErrors(("Microsoft.VSTS.Common.ClosedDate", "invalidNotEmpty"));

            var copy = Item.Copy();

            copy["Microsoft.VSTS.Common.ClosedDate"].ShouldBeNull();
            copy.Title.ShouldBe("First");
            Stub.Saves.ShouldBeEmpty();
        }
    }

    [TestClass]
    [TestCategory("WireMock")]
    public class Given_a_REST_WorkItem_When_its_history_is_read : RestChangeContextSpecification
    {
        [TestMethod]
        public void Revisions_have_an_index_and_values()
        {
            var revisions = Item.Revisions.ToList();

            revisions.Count.ShouldBe(3);
            revisions.Select(r => r.Index).ShouldBe([0, 1, 2]);
            revisions[0][CoreFieldRefNames.Title].ShouldBe("First");
            revisions[1].Fields[CoreFieldRefNames.Title].Value.ShouldBe("Second");
            revisions[1].Fields[CoreFieldRefNames.Title].OriginalValue.ShouldBe("First");
            revisions[2].WorkItem!.Id.ShouldBe(5);
            revisions[2].Links.Count().ShouldBe(5);
            revisions[2].Attachments.Single().Name.ShouldBe("cat.jpg");
        }

        [TestMethod]
        public void Tag_lines_describe_each_revision()
        {
            Item.Revisions.Select(r => r.GetTagLine()).ShouldBe([
                "Created by Ada Example <ada@example.com>",
                "Edited by Ada Example <ada@example.com>",
                "Edited (New to Active) by Ada Example <ada@example.com>"
]);
        }

        [TestMethod]
        public void A_revision_cannot_be_changed()
        {
            var revision = Item.Revisions.First();
            Should.Throw<InvalidOperationException>(() => revision.Fields[CoreFieldRefNames.Title].Value = "x");
            Should.Throw<InvalidOperationException>(() => revision.Attachments.Single().Comment = "x");
            revision.Fields[CoreFieldRefNames.Title].IsEditable.ShouldBeFalse();
        }

        [TestMethod]
        public void An_attachment_has_the_details_of_the_file()
        {
            var attachment = Item.Attachments.Single();
            attachment.Name.ShouldBe("cat.jpg");
            attachment.Extension.ShouldBe(".jpg");
            attachment.Length.ShouldBe(71195);
            attachment.IsSaved.ShouldBeTrue();
            attachment.AttachedTime.ShouldBe(new DateTime(2025, 12, 5, 1, 50, 27, 873, DateTimeKind.Utc));
            attachment.AttachedTime.Kind.ShouldBe(DateTimeKind.Utc);
            attachment.Uri.AbsolutePath.ShouldEndWith("26c3ffa2-f7d9-4b53-971d-28cf15d4b1ab");
        }
    }

    [TestClass]
    [TestCategory("WireMock")]
    public class Given_a_REST_query_that_returns_some_fields : RestChangeContextSpecification
    {
        public override void When()
        {
            Store!.Configuration.WorkItemExpand = WorkItemExpand.None;
            Store.Configuration.DefaultFields = new[] { CoreFieldRefNames.Id, "Custom.Empty" };
            Stub.BatchOf("{\"id\":5,\"rev\":3,\"fields\":{\"System.Id\":5,\"System.TeamProject\":\"WIT\",\"System.WorkItemType\":\"Bug\"},\"url\":\"" + BaseUrl + "/_apis/wit/workItems/5\"}");
            base.When();
        }

        [TestMethod]
        public void A_field_that_was_not_returned_loads_one_time()
        {
            Item.Title.ShouldBe("First");
            Item.State.ShouldBe("Active");
            Item.Links.Count.ShouldBe(5);
            Stub.CountGets("/revisions/3").ShouldBe(1);
        }

        [TestMethod]
        public void The_request_has_the_fields_that_give_the_type()
        {
            var fields = Server.LogEntries.Last(e => e.RequestMessage.Path.EndsWith("/_apis/wit/workItems", StringComparison.OrdinalIgnoreCase))
                               .RequestMessage.Query!["fields"].SelectMany(value => value.Split(','));

            fields.ShouldBe([CoreFieldRefNames.Id, "Custom.Empty", CoreFieldRefNames.TeamProject, CoreFieldRefNames.WorkItemType], ignoreOrder: true);
            Item.Type.Name.ShouldBe("Bug");
        }

        [TestMethod]
        public void A_requested_field_without_a_value_does_not_load_again()
        {
            ((Client.Rest.WorkItem)Unwrap(Item)).GetOriginalValue("Custom.Empty").ShouldBeNull();
            Stub.CountGets("/revisions/3").ShouldBe(0);
        }

        private static object Unwrap(object proxy) => proxy is Castle.DynamicProxy.IProxyTargetAccessor accessor ? accessor.DynProxyGetTarget()! : proxy;
    }

    [TestClass]
    [TestCategory("WireMock")]
    public class Given_a_REST_store_When_shared_data_is_read : RestChangeContextSpecification
    {
        [TestMethod]
        public void Registered_link_types_come_from_the_server()
        {
            Store!.RegisteredLinkTypes!.Select(t => t.Name).ShouldBe(["Branch", "Build"]);
        }

        [TestMethod]
        [DataRow(false, "timePrecision=true")]
        [DataRow(true, "timePrecision=false")]
        public void Day_precision_controls_the_time_part_of_a_date(bool dayPrecision, string expected)
        {
            _ = Store!.Query("SELECT [System.Id] FROM WorkItems WHERE [System.ChangedDate] > '2025-12-05'", dayPrecision).Count;
            Stub.Changes.Single().Url.ShouldContain(expected, Case.Insensitive);
        }

        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public void A_link_query_gives_the_type_of_each_link(bool lazy)
        {
            Store!.Configuration.LazyLoadingEnabled = lazy;
            Stub.AnswerLinkQuery((0, 5, null), (5, 4, "System.LinkTypes.Related"), (5, 7, "System.LinkTypes.Hierarchy-Forward"));

            var links = Store!.QueryLinks("SELECT [System.Id] FROM WorkItemLinks WHERE [Source].[System.Id] = 5 MODE (MustContain)").ToList();

            links.Select(l => l.LinkType?.ImmutableName).ShouldBe([null, "System.LinkTypes.Related-Forward", "System.LinkTypes.Hierarchy-Forward"]);
        }

        [TestMethod]
        public void The_structure_service_lists_projects_and_nodes()
        {
            // The store and the service use the same client
            Store!.Projects.Count.ShouldBeGreaterThan(0);

            var service = Store!.TeamProjectCollection.CommonStructureService!;
            const string ProjectUri = "vstfs:///Classification/TeamProject/" + AzureDevOpsServerStub.ProjectId;

            service.ListAllProjects().Select(p => p.Uri).ShouldContain(ProjectUri);
            service.ListStructures(ProjectUri).Select(n => n.Uri).ShouldBe([
                "vstfs:///Classification/Node/" + AzureDevOpsServerStub.AreaRootId,
                "vstfs:///Classification/Node/" + AzureDevOpsServerStub.IterationRootId
]);

            var xml = service.GetNodesXml(new[] { "vstfs:///Classification/Node/" + AzureDevOpsServerStub.IterationRootId }, true);
            var child = (System.Xml.XmlElement)xml.SelectSingleNode("/Nodes/Node[@Name='Iteration']/Children/Node")!;
            child.GetAttribute("Path").ShouldBe(@"\WIT\Iteration\Iteration 1");
            child.GetAttribute("StartDate").ShouldBe("2026-01-05T00:00:00Z");
            child.GetAttribute("ParentID").ShouldEndWith(AzureDevOpsServerStub.IterationRootId);
            child.GetAttribute("ProjectID").ShouldBe(ProjectUri);
        }

        [TestMethod]
        public void The_structure_service_creates_an_iteration()
        {
            var uri = Store!.TeamProjectCollection.CommonStructureService!.CreateNode(
                "New",
                "vstfs:///Classification/Node/" + AzureDevOpsServerStub.IterationChildId,
                new DateTime(2026, 2, 1, 0, 0, 0, DateTimeKind.Utc),
                null);

            uri.ShouldBe("vstfs:///Classification/Node/" + AzureDevOpsServerStub.CreatedNodeId);
            var change = Stub.Changes.Single();
            change.Method.ShouldBe("POST");
            Uri.UnescapeDataString(change.Url).ShouldContain("/classificationNodes/Iterations/Iteration 1", Case.Insensitive);
            change.Body.ShouldContain("\"startDate\":\"2026-02-01T00:00:00Z\"");
        }

        [TestMethod]
        public void The_structure_service_sets_iteration_dates_but_not_area_dates()
        {
            var service = Store!.TeamProjectCollection.CommonStructureService!;
            service.SetIterationDates("vstfs:///Classification/Node/" + AzureDevOpsServerStub.IterationChildId, new DateTime(2026, 2, 1, 0, 0, 0, DateTimeKind.Utc), null);
            Stub.Changes.Single().Method.ShouldBe("PATCH");

            Should.Throw<ArgumentException>(() => service.SetIterationDates("vstfs:///Classification/Node/" + AzureDevOpsServerStub.AreaChildId, null, null));
            Should.Throw<ArgumentException>(() => service.SetIterationDates("not a uri", null, null));
            Stub.Changes.Count.ShouldBe(1);
        }
    }
}
