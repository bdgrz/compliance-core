using Bdgrz.Compliance.Features.Applications.Queries;
using Cntryl.Portia;
using Microsoft.AspNetCore.Mvc.ApiExplorer;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.AspNetCore.Routing.Patterns;
using Microsoft.OpenApi;

namespace Bdgrz.Compliance.Hosting.OpenApi;

/// <summary>Separates shared GET endpoints while their Portia contracts are generated.</summary>
public sealed class SharedQueryApiDescriptionProvider : IApiDescriptionProvider
{
    public int Order => int.MaxValue;

    public void OnProvidersExecuting(ApiDescriptionProviderContext context)
    {
        foreach (var description in context.Results)
        {
            var requestType = description.ActionDescriptor.EndpointMetadata?
                .OfType<PortiaOpenApiOperation>().SingleOrDefault()?.RequestType;
            var variant = SharedQueryOpenApi.Variants.FirstOrDefault(item => item.RequestType == requestType);
            if (variant is not null && description.HttpMethod == "GET")
            {
                description.RelativePath = variant.SyntheticPath.TrimStart('/');
                description.RoutePattern = RoutePatternFactory.Parse(variant.SyntheticPath);
            }
        }
    }

    public void OnProvidersExecuted(ApiDescriptionProviderContext context) { }
}

/// <summary>Merges independently generated contracts into one operation per public path.</summary>
public sealed class SharedQueryOpenApi : IOpenApiDocumentTransformer
{
    internal sealed record Variant(Type RequestType, string PublicPath, string Key)
    {
        public string SyntheticPath => $"{PublicPath}/__openapi_variant/{Key}";
    }

    internal static readonly Variant[] Variants =
    [
        new(typeof(ListDirectedApplicationRelationships), "/v1/application-relationships", "directed"),
        new(typeof(ListSystemInstanceBoundaryReferences), "/v1/application-boundary-references", "instance"),
        new(typeof(PreviewApplicationImport), "/v1/application-import-rows", "preview"),
        new(typeof(PreviewMissingApplicationImportRows), "/v1/application-import-rows", "missing"),
        new(typeof(PreviewApplicationImportOmissionProposal), "/v1/application-imports/{batch_id}/omission-proposal", "preview"),
    ];

    public Task TransformAsync(OpenApiDocument document, OpenApiDocumentTransformerContext context,
        CancellationToken cancellationToken)
    {
        foreach (var group in Variants.GroupBy(item => item.PublicPath, StringComparer.Ordinal))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!document.Paths.TryGetValue(group.Key, out var primaryPath) ||
                primaryPath.Operations is null || !primaryPath.Operations.TryGetValue(HttpMethod.Get, out var primary))
                continue;

            var variants = new List<OpenApiOperation> { primary };
            foreach (var variant in group)
            {
                if (!document.Paths.TryGetValue(variant.SyntheticPath, out var path) ||
                    path.Operations is null || !path.Operations.TryGetValue(HttpMethod.Get, out var operation))
                    throw new InvalidOperationException($"Missing OpenAPI contract for {variant.RequestType.Name}.");
                variants.Add(operation);
                document.Paths.Remove(variant.SyntheticPath);
            }

            MergeParameters(primary, variants);
            MergeResponses(primary, variants);
            var selector = group.Key switch
            {
                "/v1/application-import-rows" => ("state", "Omit for imported rows, or use preview or missing."),
                "/v1/application-imports/{batch_id}/omission-proposal" => ("view", "Omit for the frozen proposal, or use preview."),
                _ => default,
            };
            if (selector.Item1 is not null)
            {
                primary.Parameters ??= [];
                primary.Parameters.Add(new OpenApiParameter
                {
                    Name = selector.Item1,
                    In = ParameterLocation.Query,
                    Required = false,
                    Description = selector.Item2,
                    Schema = new OpenApiSchema { Type = JsonSchemaType.String },
                });
            }
            primary.Description = string.Join("\n\n", new[] { primary.Description, group.Key switch
            {
                "/v1/application-relationships" => "Omit direction for the relationship snapshot; supply incoming or outgoing for directed relationships.",
                "/v1/application-boundary-references" => "Supply system_instance_id to list references for one system instance; omit it to list references for the application.",
                "/v1/application-import-rows" => "The state query parameter selects the returned row representation.",
                _ => "The view query parameter selects the returned proposal representation.",
            }}.Where(value => !string.IsNullOrWhiteSpace(value)));
        }
        return Task.CompletedTask;
    }

    static void MergeParameters(OpenApiOperation primary, List<OpenApiOperation> variants)
    {
        var parameters = variants.SelectMany(operation => operation.Parameters ?? [])
            .GroupBy(parameter => (parameter.Name, parameter.In)).ToArray();
        primary.Parameters = parameters.Select(group =>
        {
            var parameter = group.First() as OpenApiParameter ??
                throw new InvalidOperationException("A shared query parameter must be an inline OpenAPI parameter.");
            parameter.Required = group.Count() == variants.Count && group.All(item => item.Required);
            return (IOpenApiParameter)parameter;
        }).ToList();
    }

    static void MergeResponses(OpenApiOperation primary, List<OpenApiOperation> variants)
    {
        if (primary.Responses is null)
            return;
        var schemas = variants.Select(SuccessSchema)
            .Where(schema => schema is not null).Cast<IOpenApiSchema>().ToArray();
        if (schemas.Length > 1 && primary.Responses.TryGetValue("200", out var response) &&
            response.Content is not null && response.Content.TryGetValue("application/json", out var value) &&
            value is OpenApiMediaType media)
            media.Schema = new OpenApiSchema { AnyOf = schemas.ToList() };
    }

    static IOpenApiSchema? SuccessSchema(OpenApiOperation operation) =>
        operation.Responses is not null && operation.Responses.TryGetValue("200", out var response) &&
        response.Content is not null && response.Content.TryGetValue("application/json", out var media)
            ? media.Schema : null;
}
