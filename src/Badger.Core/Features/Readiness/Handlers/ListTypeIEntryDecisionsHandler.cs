using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.Content.Services;
using Badger.Features.Controls.Services;
using Badger.Features.Programs.Readers;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Queries;
using Badger.Features.Readiness.Readers;
namespace Badger.Features.Readiness.Handlers;

/// <summary>Lists the program's Type I entry decisions from the program readiness owner, newest first.</summary>
public sealed class ListTypeIEntryDecisionsHandler(ReadinessReader readiness)
    : IRequestHandler<ListTypeIEntryDecisions, Page<TypeIEntryDecisionView>>
{
    public async ValueTask<Result<Page<TypeIEntryDecisionView>>> HandleAsync(
        IRequestContext<ListTypeIEntryDecisions> context, CancellationToken ct)
    {
        var request = context.Request;
        try
        {
            var program = await readiness.ReadProgramAsync(request.TenantId, request.ProgramId, ct).ConfigureAwait(false);
            var decisions = await readiness.ReadEntryDecisionsAsync(request.TenantId, program, ct).ConfigureAwait(false);
            return ControlActivationSource.Paginate(decisions, request.Limit, request.Cursor, "Type I entry decisions");
        }
        catch (ImmutableContentIntegrityException exception)
        {
            return Result<Page<TypeIEntryDecisionView>>.Failure(GetReadinessAssessmentHandler.Unverified(exception));
        }
    }
}
