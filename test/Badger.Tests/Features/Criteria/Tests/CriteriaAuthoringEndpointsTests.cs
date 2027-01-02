using System.Text.Json;
using Badger.Features.Criteria;
using Badger.Features.Criteria.Commands;
using Badger.Features.Criteria.Models;
using Badger.Features.Criteria.Queries;
using Cntryl.Portia;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace Badger.Tests.Features.Criteria.Tests;

public sealed class CriteriaAuthoringEndpointsTests
{
    [Fact]
    public async Task ShouldMapDistinctAuthenticatedOperatorRoutesGivenOptIn()
    {
        // Arrange
        var builder = WebApplication.CreateSlimBuilder();
        builder.Services.AddPortia().AddHttp();
        await using var app = builder.Build();
        (string Method, string Path, Type Request)[] expected =
        [
            ("PUT", "/v1/system/criteria-editions/{edition_id}/draft-operations/{operation_id}", typeof(DraftCriteriaEdition)),
            ("PUT", "/v1/system/criteria-editions/{edition_id}/initial-label-operations/{operation_id}", typeof(ChooseInitialEditionLabel)),
            ("PUT", "/v1/system/criteria-editions/{edition_id}/draft-cancellations/{operation_id}", typeof(CancelCriteriaEditionDraftRequest)),
            ("PUT", "/v1/system/criteria-editions/{edition_id}/rename-operations/{operation_id}", typeof(BeginCriteriaEditionRename)),
            ("PUT", "/v1/system/criteria-editions/{edition_id}/rename-cancellations/{operation_id}", typeof(CancelCriteriaEditionRename)),
            ("PUT", "/v1/system/criteria-editions/{edition_id}/abandon-operations/{operation_id}", typeof(AbandonCriteriaEditionDraft)),
            ("PUT", "/v1/system/criteria-editions/{edition_id}/publication-attempts/{attempt_id}", typeof(BeginCriteriaPublication)),
            ("PUT", "/v1/system/criteria-change-operations/{operation_id}", typeof(ProposeCriterionChange)),
            ("PUT", "/v1/system/criteria-summary-corrections/{operation_id}", typeof(CorrectCriterionSummary)),
            ("PUT", "/v1/system/criteria-editions/{edition_id}/fields/{field}/operations/{operation_id}", typeof(SetCriteriaEditionField)),
            ("PUT", "/v1/system/criteria-disclosure-operations/{operation_id}", typeof(SetCriteriaEditionDisclosure)),
            ("GET", "/v1/system/criteria-editions/{edition_id}/draft", typeof(GetCriteriaEditionDraft)),
            ("GET", "/v1/system/criteria-editions/{edition_id}/operations/{operation_id}", typeof(GetCriteriaOperation)),
            ("GET", "/v1/system/criteria-editions/{edition_id}/value-operations/{operation_id}", typeof(GetCriteriaEditionValueOperation)),
        ];

        // Act
        app.MapCriteriaAuthoringEndpoints();
        var routes = ((IEndpointRouteBuilder)app).DataSources.SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>().ToArray();

        // Assert
        Assert.Equal(expected.Length, routes.Length);
        foreach (var (method, path, request) in expected)
        {
            var route = Assert.Single(routes, candidate => candidate.RoutePattern.RawText == path &&
                candidate.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods.Contains(method) == true);
            var operation = Assert.IsType<PortiaOpenApiOperation>(route.Metadata.GetMetadata<PortiaOpenApiOperation>());
            Assert.Equal(request, operation.RequestType);
            Assert.Contains(route.Metadata.GetOrderedMetadata<IAuthorizeData>(),
                authorization => authorization.Policy == "BdgrzApiUser");
        }
    }

    [Fact]
    public async Task ShouldBindExactClientIdentityAndValueTargetGivenAuthoringRoutes()
    {
        // Arrange
        var builder = WebApplication.CreateSlimBuilder();
        builder.Services.AddPortia().AddHttp();
        await using var app = builder.Build();
        app.MapCriteriaAuthoringEndpoints();
        var operations = ((IEndpointRouteBuilder)app).DataSources.SelectMany(source => source.Endpoints)
            .Select(endpoint => endpoint.Metadata.GetMetadata<PortiaOpenApiOperation>()).OfType<PortiaOpenApiOperation>().ToArray();

        // Act
        var publication = Assert.Single(operations, operation => operation.RequestType == typeof(BeginCriteriaPublication));
        var entry = Assert.Single(operations, operation => operation.RequestType == typeof(ProposeCriterionChange));
        var valueRead = Assert.Single(operations, operation => operation.RequestType == typeof(GetCriteriaEditionValueOperation));
        var receipt = Assert.Single(operations, operation => operation.RequestType == typeof(GetCriteriaOperation));

        // Assert
        AssertBinding(publication, "AttemptId", "route", "attempt_id");
        AssertBinding(entry, "EditionId", "body", "edition_id");
        AssertBinding(entry, "Identifier", "body", "identifier");
        AssertBinding(entry, "OperationId", "route", "operation_id");
        AssertBinding(valueRead, "OperationId", "route", "operation_id");
        AssertBinding(valueRead, "TargetKind", "query", "target_kind");
        AssertBinding(valueRead, "Field", "query", "field");
        AssertBinding(valueRead, "Category", "query", "category");
        AssertBinding(valueRead, "Code", "query", "code");
        AssertBinding(receipt, "Identifier", "query", "identifier");
        Assert.Equal(typeof(CriteriaOperationReceipt), receipt.ResultType);
    }

    static void AssertBinding(PortiaOpenApiOperation operation, string name, string source, string wireName)
    {
        var parameter = Assert.Single(operation.Parameters, candidate => candidate.ClrName == name);
        Assert.Equal(source, parameter.Source);
        Assert.Equal(wireName, parameter.WireName ?? JsonNamingPolicy.SnakeCaseLower.ConvertName(parameter.ClrName));
    }
}
