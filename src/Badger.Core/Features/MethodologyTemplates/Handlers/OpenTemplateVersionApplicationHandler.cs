using Cntryl.Portia;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Persistence;
using Badger.Features.MethodologyTemplates.Aggregates;
using Badger.Features.MethodologyTemplates.Commands;
using Badger.Features.MethodologyTemplates.Events;
using Badger.Features.MethodologyTemplates.Models;
using Badger.Features.MethodologyTemplates.Rules;
using Badger.Features.MethodologyTemplates.Readers;
using Badger.Features.SourceFacts.Contracts;
using Badger.Features.SourceFacts.Models;

namespace Badger.Features.MethodologyTemplates.Handlers;

/// <summary>Resolves the authoritative application and opens its per-version entry outcome record.</summary>
public sealed class OpenTemplateVersionApplicationHandler(IAggregateExecutor executor, ISourceFactResolver sources,
    IImmutableContentStore content) : IRequestHandler<OpenTemplateVersionApplication>
{
    public async ValueTask<Result> HandleAsync(IRequestContext<OpenTemplateVersionApplication> context, CancellationToken ct)
    {
        var request = context.Request;
        if (!RequestActor.IsSystem(context.Actor))
            return Result.Failure(new RequestError(RequestErrorKind.Forbidden, "Only an application reaction may open its entry outcomes."));
        if (request.TenantId == Uuid.Empty || request.ProgramId == Uuid.Empty || request.TemplateId == Uuid.Empty ||
            request.TemplateVersion <= 0 || request.Source is null || request.Source.EventId == Uuid.Empty ||
            request.CommandId != Uuid.CreateVersion5(request.Source.EventId, nameof(OpenTemplateVersionApplication)))
            return Invalid();
        var (_, source, _) = await SourceFactProofs.BuildAsync<MethodologyTemplateApplied>(sources, content,
            request.TenantId.ToString(), request.Source, request.SourcePosition, ct).ConfigureAwait(false);
        if (request.Source.Stream.Area != TemplateApplication.Area || source.TenantId != request.TenantId ||
            source.Header.TenantId != request.TenantId || source.Header.ProgramId != request.ProgramId ||
            source.Header.TemplateId != request.TemplateId || source.Header.TemplateVersionNumber != request.TemplateVersion ||
            source.SubjectId != source.Header.TemplateApplicationId || request.Source.Stream.Resource != source.SubjectId.ToString())
            return Invalid();
        var change = await content.ReadJsonAsync<TemplateApplicationMutationContent>(request.TenantId.ToString(),
            source.Content, ct).ConfigureAwait(false);
        if (change.Transition != "apply" || change.Application is not { } application)
            return Invalid();
        var rules = new TemplateApplicationRules(request.TenantId, request.ProgramId, source.SubjectId, application);
        if (!rules.HasValidCurrent || rules.Header() != source.Header)
            return Invalid();
        return await executor.ExecuteAsync(new TemplateVersionApplication(request.TenantId, request.ProgramId,
                request.TemplateId, request.TemplateVersion),
            owner => AggregateOutcome.CommitOnSuccess(owner.Open(request.Source.EventId,
                application.Drafts.Select(entry => entry.EntryKey).ToArray())), context, ct).ConfigureAwait(false);
    }

    static Result Invalid() => Result.Failure(new RequestError(RequestErrorKind.Validation,
        "Opening entry outcomes requires the exact committed application and its immutable entry set."));
}
