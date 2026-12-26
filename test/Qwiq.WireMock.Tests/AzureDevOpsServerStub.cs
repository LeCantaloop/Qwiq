using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;
using WireMock.Util;

namespace Qwiq.WireMock
{
    /// <summary>
    /// Answers the requests that change work items. The payloads have the shape that Azure DevOps returned on 2026-12-25.
    /// </summary>
    /// <remarks>
    /// The stub does not store changes. Each test gives the answers that it needs, then checks the requests in <see cref="Changes"/>.
    /// </remarks>
    internal sealed class AzureDevOpsServerStub
    {
        internal const string ProjectId = "0a4c0240-1a67-45de-93db-fc1de9f54ffb";
        internal const string AreaRootId = "e9438593-79aa-4d86-a77f-82c3df3b1756";
        internal const string AreaChildId = "11111111-79aa-4d86-a77f-82c3df3b1756";
        internal const string IterationRootId = "22222222-79aa-4d86-a77f-82c3df3b1756";
        internal const string IterationChildId = "d2b4c5f7-20af-4264-bbfa-8f7a4fb7ed47";
        internal const string CreatedNodeId = "33333333-79aa-4d86-a77f-82c3df3b1756";

        private readonly Queue<Func<string, (int Status, string Body)>> _answers = new Queue<Func<string, (int Status, string Body)>>();
        private readonly WireMockServer _server;

        internal AzureDevOpsServerStub(WireMockServer server)
        {
            _server = server;
            var baseUrl = server.Url!;

            Get("/_apis/wit/fields", List(
                FieldJson("System.Id", "integer", readOnly: true),
                FieldJson("System.Title", "string"),
                FieldJson("System.State", "string"),
                FieldJson("System.Reason", "string"),
                FieldJson("System.AreaPath", "treePath"),
                FieldJson("System.AreaId", "integer"),
                FieldJson("System.History", "history"),
                FieldJson("System.CreatedDate", "dateTime", readOnly: true),
                FieldJson("System.ChangedBy", "string"),
                FieldJson("System.BoardColumn", "string", readOnly: true),
                FieldJson("Microsoft.VSTS.Common.Priority", "integer"),
                FieldJson("Microsoft.VSTS.Common.Severity", "string"),
                FieldJson("Microsoft.VSTS.Common.ClosedDate", "dateTime"),
                FieldJson("Microsoft.VSTS.TCM.ReproSteps", "html")));

            Get("/_apis/wit/workItemRelationTypes", List(
                RelationTypeJson("System.LinkTypes.Hierarchy-Forward", "Child", directional: true, "tree"),
                RelationTypeJson("System.LinkTypes.Hierarchy-Reverse", "Parent", directional: true, "tree"),
                RelationTypeJson("System.LinkTypes.Related", "Related", directional: false, "network"),
                "{\"referenceName\":\"AttachedFile\",\"name\":\"Attached File\",\"attributes\":{\"editable\":false,\"enabled\":true,\"usage\":\"resourceLink\"}}",
                "{\"referenceName\":\"Hyperlink\",\"name\":\"Hyperlink\",\"attributes\":{\"editable\":false,\"enabled\":true,\"usage\":\"resourceLink\"}}"));

            Get("/_apis/wit/artifactLinkTypes", List(
                "{\"artifactType\":\"Branch\",\"linkType\":\"Branch\",\"toolType\":\"Git\"}",
                "{\"artifactType\":\"Build\",\"linkType\":\"Build\",\"toolType\":\"Build\"}",
                "{\"artifactType\":\"Build\",\"linkType\":\"Build\",\"toolType\":\"Pipelines\"}"));

            Get("/WIT/_apis/wit/workItems/\\$Bug", $$$"""
                {"fields":{"System.AreaPath":"WIT","System.TeamProject":"WIT","System.IterationPath":"WIT","System.WorkItemType":"Bug",
                "System.State":"New","System.Reason":"New","Microsoft.VSTS.Common.StateChangeDate":"1753-01-01T00:00:00Z",
                "Microsoft.VSTS.Common.Priority":2,"Microsoft.VSTS.Common.Severity":"3 - Medium"},"url":"{{{baseUrl}}}/WIT/_apis/wit/workItems/$Bug"}
                """);

            Get("/_apis/wit/workItemTypes/Bug/fields", List(
                "{\"referenceName\":\"System.State\",\"name\":\"State\",\"dependentFields\":[{\"referenceName\":\"System.State\"},{\"referenceName\":\"System.Reason\"},{\"referenceName\":\"Microsoft.VSTS.Common.ClosedDate\"}]}",
                "{\"referenceName\":\"System.Title\",\"name\":\"Title\",\"dependentFields\":[]}"));

            Get("/_apis/wit/workItems/5/revisions", List(ItemJson(1, "New"), ItemJson(2, "New", title: "Second"), ItemJson(3, "Active", title: "Second")));
            Get("/_apis/wit/workItems/5/revisions/\\d+", ItemJson(3, "Active"));
            Latest(ItemJson(3, "Active"));
            BatchOf(ItemJson(3, "Active"));

            Get($"/{ProjectId}/_apis/wit/classificationNodes/Areas", $$"""
                {"id":12,"identifier":"{{AreaRootId}}","name":"WIT","structureType":"area","hasChildren":true,"path":"\\WIT\\Area",
                "url":"{{baseUrl}}/{{ProjectId}}/_apis/wit/classificationNodes/Areas",
                "children":[{"id":13,"identifier":"{{AreaChildId}}","name":"Web","structureType":"area","hasChildren":false,"path":"\\WIT\\Area\\Web",
                "url":"{{baseUrl}}/{{ProjectId}}/_apis/wit/classificationNodes/Areas/Web"}]}
                """);
            Get("/WIT/_apis/wit/classificationNodes/Areas", $$"""
                {"id":12,"identifier":"{{AreaRootId}}","name":"WIT","structureType":"area","hasChildren":true,"path":"\\WIT\\Area",
                "url":"{{baseUrl}}/{{ProjectId}}/_apis/wit/classificationNodes/Areas",
                "children":[{"id":13,"identifier":"{{AreaChildId}}","name":"Web","structureType":"area","hasChildren":false,"path":"\\WIT\\Area\\Web",
                "url":"{{baseUrl}}/{{ProjectId}}/_apis/wit/classificationNodes/Areas/Web"}]}
                """);
            Get($"/{ProjectId}/_apis/wit/classificationNodes/Iterations", $$"""
                {"id":8,"identifier":"{{IterationRootId}}","name":"WIT","structureType":"iteration","hasChildren":true,"path":"\\WIT\\Iteration",
                "url":"{{baseUrl}}/{{ProjectId}}/_apis/wit/classificationNodes/Iterations",
                "children":[{"id":9,"identifier":"{{IterationChildId}}","name":"Iteration 1","structureType":"iteration","hasChildren":false,
                "attributes":{"startDate":"2026-01-05T00:00:00Z","finishDate":"2026-01-16T00:00:00Z"},"path":"\\WIT\\Iteration\\Iteration 1",
                "url":"{{baseUrl}}/{{ProjectId}}/_apis/wit/classificationNodes/Iterations/Iteration%201"}]}
                """);

            _server.Given(Request.Create().WithPath(p => p.Contains("/_apis/wit/classificationNodes/", StringComparison.OrdinalIgnoreCase)).UsingMethod("POST", "PATCH"))
                   .AtPriority(-10)
                   .RespondWith(Json($$"""
                       {"id":14,"identifier":"{{CreatedNodeId}}","name":"New","structureType":"iteration","hasChildren":false}
                       """));

            _server.Given(Request.Create().WithPath(p => p.Contains("/_apis/wit/workItems/", StringComparison.OrdinalIgnoreCase)).UsingMethod("POST", "PATCH"))
                   .AtPriority(-10)
                   .RespondWith(Response.Create().WithCallback(request =>
                   {
                       var isValidation = request.Url.Contains("validateOnly=true", StringComparison.OrdinalIgnoreCase);
                       lock (_answers)
                       {
                           var (status, body) = _answers.Count > 0 ? _answers.Dequeue()(request.Url) : (200, ItemJson(isValidation ? 3 : 4, "Active"));
                           return new global::WireMock.ResponseMessage
                           {
                               StatusCode = status,
                               Headers = new Dictionary<string, global::WireMock.Types.WireMockList<string>> { ["Content-Type"] = new("application/json; charset=utf-8; api-version=5.1") },
                               BodyData = new BodyData { DetectedBodyType = global::WireMock.Types.BodyType.String, BodyAsString = body }
                           };
                       }
                   }));
        }

        /// <summary>Gets the requests that change data, in order.</summary>
        internal IReadOnlyList<ChangeRequest> Changes => _server.LogEntries
                                                                .Where(e => e.RequestMessage.Method is "POST" or "PATCH")
                                                                .Select(e => new ChangeRequest(e.RequestMessage.Method, e.RequestMessage.Url, e.RequestMessage.Body ?? string.Empty))
                                                                .ToList();

        /// <summary>Gets the saves, without the requests that only validate.</summary>
        internal IReadOnlyList<ChangeRequest> Saves => Changes.Where(c => !c.IsValidation).ToList();

        internal int CountGets(string pathEnd)
        {
            return _server.LogEntries.Count(e => e.RequestMessage.Method == "GET" && e.RequestMessage.Path.EndsWith(pathEnd, StringComparison.OrdinalIgnoreCase));
        }

        internal void AnswerNext(int status, string body) => _answers.Enqueue(_ => (status, body));

        internal void AnswerNextWithConflict() => AnswerNext(412, """
            {"$id":"1","innerException":null,"message":"VS403351: Test Operation for path /rev failed, value 5 was not equal to test value 3.",
            "typeName":"Microsoft.VisualStudio.Services.WebApi.Patch.TestPatchOperationFailedException, Microsoft.VisualStudio.Services.WebApi",
            "typeKey":"TestPatchOperationFailedException","errorCode":0,"eventId":3000}
            """);

        internal void AnswerNextWithRuleErrors(params (string Field, string Flags)[] errors)
        {
            var details = string.Join(",", errors.Select(e => $$"""
                {"fieldReferenceName":"{{e.Field}}","fieldStatusFlags":"{{e.Flags}}","errorMessage":"TF401320: Rule Error for field {{e.Field}}.","fieldStatusCode":0,"ruleValidationErrors":null}
                """));
            AnswerNext(400, $$"""
                {"$id":"1","customProperties":{"FieldReferenceName":null,"FieldStatusFlags":"none","ErrorMessage":"TF401320: Rule Error.","FieldStatusCode":0,
                "RuleValidationErrors":[{{details}}]},"innerException":null,"message":"TF401320: Rule Error.",
                "typeName":"Microsoft.TeamFoundation.WorkItemTracking.Server.RuleValidationException, Microsoft.TeamFoundation.WorkItemTracking.Server",
                "typeKey":"RuleValidationException","errorCode":0,"eventId":3200}
                """);
        }

        internal void AnswerNextWithError(int status, string typeKey, string message) => AnswerNext(status, $$"""
            {"$id":"1","innerException":null,"message":{{JsonSerializer.Serialize(message)}},
            "typeName":"Microsoft.TeamFoundation.WorkItemTracking.Server.{{typeKey}}, Microsoft.TeamFoundation.WorkItemTracking.Server",
            "typeKey":"{{typeKey}}","errorCode":600171,"eventId":3200}
            """);

        internal void AnswerLinkQuery(params (int Source, int Target, string? Relation)[] links)
        {
            var relations = string.Join(",", links.Select(l => l.Relation == null
                ? $$$"""{"rel":null,"source":null,"target":{"id":{{{l.Target}}},"url":"{{{_server.Url}}}/_apis/wit/workItems/{{{l.Target}}}"}}"""
                : $$$"""{"rel":"{{{l.Relation}}}","source":{"id":{{{l.Source}}},"url":"{{{_server.Url}}}/_apis/wit/workItems/{{{l.Source}}}"},"target":{"id":{{{l.Target}}},"url":"{{{_server.Url}}}/_apis/wit/workItems/{{{l.Target}}}"}}"""));
            _server.Given(Request.Create().WithPath(p => p.EndsWith("/_apis/wit/wiql", StringComparison.OrdinalIgnoreCase)).UsingPost())
                   .AtPriority(-20)
                   .RespondWith(Json($$$"""
                       {"queryType":"oneHop","queryResultType":"workItemLink","asOf":"2026-12-25T00:00:00Z","columns":[],"workItemRelations":[{{{relations}}}]}
                       """));
        }

        internal void Latest(string item) => Get("/_apis/wit/workItems/5", item);

        internal void BatchOf(params string[] items) => Get("/_apis/wit/workItems", List(items));

        /// <summary>Creates work item 5. By default it has a related link, a hyperlink, an attachment, an artifact link, a parent, and a child.</summary>
        internal string ItemJson(int rev, string state, string title = "First", string? severity = "3 - Medium", string? relations = null, string reason = "New", int areaId = 12, string areaPath = "WIT")
        {
            var baseUrl = _server.Url!;
            relations ??= $$$"""
                {"rel":"System.LinkTypes.Related","url":"{{{baseUrl}}}/_apis/wit/workItems/4","attributes":{"isLocked":false,"name":"Related"}},
                {"rel":"Hyperlink","url":"https://example.com/WIT","attributes":{"authorizedDate":"2025-12-04T22:51:06.92Z","comment":"For testing","id":1,"resourceCreatedDate":"2025-12-04T22:51:06.92Z","resourceModifiedDate":"2025-12-04T22:51:06.92Z","revisedDate":"9999-01-01T00:00:00Z"}},
                {"rel":"AttachedFile","url":"{{{baseUrl}}}/_apis/wit/attachments/26c3ffa2-f7d9-4b53-971d-28cf15d4b1ab","attributes":{"authorizedDate":"2025-12-05T01:50:27.873Z","id":2,"name":"cat.jpg","resourceCreatedDate":"2025-12-05T01:50:26.427Z","resourceModifiedDate":"2025-12-05T01:50:26.427Z","resourceSize":71195,"revisedDate":"9999-01-01T00:00:00Z"}},
                {"rel":"ArtifactLink","url":"vstfs:///Git/Ref/abc","attributes":{"authorizedDate":"2025-12-04T22:53:26.32Z","comment":"main branch","id":3,"name":"Branch"}},
                {"rel":"System.LinkTypes.Hierarchy-Reverse","url":"{{{baseUrl}}}/_apis/wit/workItems/3","attributes":{"isLocked":false,"name":"Parent"}},
                {"rel":"System.LinkTypes.Hierarchy-Forward","url":"{{{baseUrl}}}/_apis/wit/workItems/7","attributes":{"isLocked":false,"name":"Child"}}
                """;
            var severityJson = severity == null ? string.Empty : $"\"Microsoft.VSTS.Common.Severity\":\"{severity}\",";
            const string Person = """{"displayName":"Ada Example","uniqueName":"ada@example.com","id":"9d6ac35f-9834-46a4-aa39-f786fef3a204"}""";
            return $$$"""
                {"id":5,"rev":{{{rev}}},"fields":{"System.Id":5,"System.Rev":{{{rev}}},"System.TeamProject":"WIT","System.WorkItemType":"Bug","System.AreaId":{{{areaId}}},"System.AreaPath":"{{{areaPath}}}",
                "System.IterationPath":"WIT","System.State":"{{{state}}}","System.Reason":"{{{reason}}}","System.Title":"{{{title}}}","System.CreatedDate":"2025-12-04T22:00:16.113Z",
                "System.ChangedDate":"2025-12-05T01:5{{{rev}}}:27.873Z","System.PersonId":{{{100 + rev}}},{{{severityJson}}}"Microsoft.VSTS.Common.Priority":2,
                "System.ChangedBy":{{{Person}}},"System.AuthorizedAs":{{{Person}}},"System.CreatedBy":{{{Person}}}
                },
                "relations":[{{{relations}}}],"url":"{{{baseUrl}}}/_apis/wit/workItems/5"}
                """;
        }

        private static string FieldJson(string referenceName, string type, bool readOnly = false)
        {
            var name = referenceName.Substring(referenceName.LastIndexOf('.') + 1);
            return $"{{\"name\":\"{name}\",\"referenceName\":\"{referenceName}\",\"type\":\"{type}\",\"usage\":\"workItem\",\"readOnly\":{(readOnly ? "true" : "false")}}}";
        }

        private static IResponseBuilder Json(string body)
        {
            return Response.Create()
                           .WithStatusCode(200)
                           .WithHeader("Content-Type", "application/json; charset=utf-8; api-version=5.1")
                           .WithBody(body);
        }

        private static string List(params string[] items) => $"{{\"count\":{items.Length},\"value\":[{string.Join(",", items)}]}}";

        private static string RelationTypeJson(string referenceName, string name, bool directional, string topology)
        {
            return $$$"""
                {"referenceName":"{{{referenceName}}}","name":"{{{name}}}","attributes":{"acyclic":{{{(directional ? "true" : "false")}}},"directional":{{{(directional ? "true" : "false")}}},
                "editable":false,"enabled":true,"remote":false,"topology":"{{{topology}}}","usage":"workItemLink"}}
                """;
        }

        private void Get(string pathPattern, string body)
        {
            _server.Given(Request.Create().WithPath(new global::WireMock.Matchers.RegexMatcher($"^(/{ProjectId}|/WIT)?{pathPattern}$", ignoreCase: true)).UsingGet())
                   .AtPriority(-10)
                   .RespondWith(Json(body));
        }

        internal sealed record ChangeRequest(string Method, string Url, string Body)
        {
            internal bool IsValidation => Url.Contains("validateOnly=true", StringComparison.OrdinalIgnoreCase);

            /// <summary>Gets the operations of a JSON patch as "operation path value".</summary>
            internal IReadOnlyList<string> Operations => JsonNode.Parse(Body)!
                                                                 .AsArray()
                                                                 .Select(o => $"{o!["op"]} {o["path"]} {o["value"]?.ToJsonString()}".TrimEnd())
                                                                 .ToList();
        }
    }
}
