using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Contracts;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Services;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AccessControl.Queries;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.AccessControl.Authorizers;

/// <summary>Operators may relay verified issuer assertions but cannot create or confer professional duty.</summary>
sealed class ProfessionalDutyAdministrationAuthorizer(IPlatformOperatorAccess operators,
    IFirmProfessionalDutyAssertionVerifier assertions)
    : IRequestAuthorizer<IProfessionalDutyAdministrationRequest>
{
    public async ValueTask<Result> AuthorizeAsync(IRequestContext<IProfessionalDutyAdministrationRequest> context,
        CancellationToken ct)
    {
        if (context.Invocation is not HttpInvocation || RequestActor.IsSystem(context.Actor))
            return Deny(RequestErrorKind.Forbidden,
                "Professional-duty evidence requires a personal HTTP request.");
        if (!UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out var userId))
            return Deny(RequestErrorKind.Unauthorized,
                "Professional-duty evidence requires a canonical signed-in operator.");
        if (!await operators.IsOperatorAsync(userId, ct).ConfigureAwait(false))
            return Deny(RequestErrorKind.Forbidden,
                "Only a current platform operator may relay signed professional-duty evidence.");

        return context.Request switch
        {
            GetFirmProfessionalDutyCatalog => Result.Success,
            RecordFirmProfessionalDutyDesignation request when assertions.TryVerifyBinding(request.SignedAssertion, out var assertion) && assertion.Status == "active" &&
                assertion.DesignationId == request.DesignationId &&
                assertion.AssertionId == request.AssertionId => Result.Success,
            RevokeFirmProfessionalDutyDesignation request when assertions.TryVerifyBinding(request.SignedAssertion, out var assertion) && assertion.Status == "revoked" &&
                assertion.DesignationId == request.DesignationId &&
                assertion.AssertionId == request.AssertionId => Result.Success,
            _ => Deny(RequestErrorKind.Forbidden,
                "Duty changes require a cryptographically verified assertion from the configured firm-authority issuer.")
        };
    }

    static Result Deny(RequestErrorKind kind, string message) =>
        Result.Failure(new RequestError(kind, message));
}
