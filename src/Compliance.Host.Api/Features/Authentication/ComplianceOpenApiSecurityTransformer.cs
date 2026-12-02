using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;
using Cntryl.Portia;
using Bdgrz.Compliance.Features.AccessControl.Models;
using Bdgrz.Compliance.Features.AccessControl.Processes;
using Bdgrz.Compliance.Features.Applications.Models;
using Bdgrz.Compliance.Features.AuditPackages.Rules;
using Bdgrz.Compliance.Features.AuditorRequests.Models;
using Bdgrz.Compliance.Features.Evaluations.Rules;
using Bdgrz.Compliance.Features.Evidence.Models;
using Bdgrz.Compliance.Features.NamedRecords.Contracts;
using Bdgrz.Compliance.Features.NamedRecords.Processes;
using Bdgrz.Compliance.Features.Processes.Processes;
using Bdgrz.Compliance.Features.Programs.Readers;
using Bdgrz.Compliance.Features.Providers.History;
using Bdgrz.Compliance.Features.SourceFacts.Models;
using Bdgrz.Compliance.Features.SourceFacts.Rules;
using Bdgrz.Compliance.Features.Tenants.Models;
using Bdgrz.Compliance.Features.Tenants.Processes;
using Bdgrz.Compliance.Features.UserIdentities.Models;
using Bdgrz.Compliance.Features.AccessControl.Aggregates;
using Bdgrz.Compliance.Features.Policies.Aggregates;
using Bdgrz.Compliance.Features.Tenants.Authorizers;
namespace Bdgrz.Compliance.Features.Authentication;

/// <summary>Describes the existing API-user authentication contract without changing runtime policy.</summary>
public sealed class ComplianceOpenApiSecurityTransformer : IOpenApiDocumentTransformer, IOpenApiOperationTransformer
{
    const string CookieScheme = "BdgrzSessionCookie";
    const string BearerScheme = "BdgrzBearer";

    /// <summary>Describes named policies before Portia generates each operation.</summary>
    public static void ConfigurePortia(PortiaHttpOptions options)
    {
        var security = options.OpenApi;
        security.SecuritySchemes[CookieScheme] = Cookie();
        security.SecuritySchemes[BearerScheme] = Bearer();
        var cookie = new Dictionary<string, string[]> { [CookieScheme] = [] };
        var bearer = new Dictionary<string, string[]> { [BearerScheme] = [] };
        security.SecurityPolicy(ComplianceAuthorizationPolicies.ApiUser, cookie, bearer);
        security.SecurityPolicy(ComplianceAuthorizationPolicies.Session, cookie, bearer);
        security.SecurityPolicy(ComplianceAuthorizationPolicies.OidcContinuation, cookie, bearer);
        security.SecurityPolicy(ComplianceAuthorizationPolicies.IdentityLink,
            new Dictionary<string, string[]> { [CookieScheme] = [], [BearerScheme] = [] });
    }

    public Task TransformAsync(OpenApiDocument document, OpenApiDocumentTransformerContext context,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        document.Components ??= new OpenApiComponents();
        document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
        document.Components.SecuritySchemes[CookieScheme] = Cookie();
        document.Components.SecuritySchemes[BearerScheme] = Bearer();
        return Task.CompletedTask;
    }

    static OpenApiSecurityScheme Cookie() => new()
    {
        Type = SecuritySchemeType.ApiKey,
        In = ParameterLocation.Cookie,
        Name = BdgrzSessionTokens.CookieName,
        Description = "Bdgrz browser session. Actor, tenant membership and operation permissions are checked separately.",
    };

    static OpenApiSecurityScheme Bearer() => new()
    {
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        Description = "A Bdgrz session JWT or access token validated by this deployment's configured issuer and audience. Actor and operation permissions are checked separately.",
    };

    public Task TransformAsync(OpenApiOperation operation, OpenApiOperationTransformerContext context,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var metadata = context.Description.ActionDescriptor.EndpointMetadata;
        if (metadata is null || metadata.OfType<IAllowAnonymous>().Any() ||
            !metadata.OfType<IAuthorizeData>().Any(value => value.Policy == ComplianceAuthorizationPolicies.ApiUser) ||
            operation.Security is { Count: > 0 })
            return Task.CompletedTask;
        operation.Security =
        [
            new OpenApiSecurityRequirement { [new OpenApiSecuritySchemeReference(CookieScheme, context.Document)] = [] },
            new OpenApiSecurityRequirement { [new OpenApiSecuritySchemeReference(BearerScheme, context.Document)] = [] },
        ];
        return Task.CompletedTask;
    }
}
