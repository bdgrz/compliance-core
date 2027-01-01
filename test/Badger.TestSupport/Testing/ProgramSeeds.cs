using System.Globalization;
using System.Security.Claims;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.Content.Contracts;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Aggregates;
using Badger.Features.Programs.Commands;
using Badger.Features.Programs.Contracts;
using Badger.Features.Programs.Events;
using Badger.Features.Programs.History;
using Badger.Features.Programs.Models;
using Badger.Features.Programs.Readers;
using Badger.Features.Programs.Rules;
using Badger.Features.Programs.Services;
using Badger.Features.Proofs.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests;
using Badger.Tests.Features.AccessControl.Tests;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
namespace Badger.Tests.Testing;

static class ProgramSeeds
{
    public static Task<DomainEvent> CreatedAsync(IImmutableContentStore content, Uuid tenantId, Uuid programId,
        string name, ProgramPlan plan, Uuid member, string display, DateTimeOffset at) =>
        FreezeAsync(content, tenantId, programId, new ProgramRuleChange(nameof(CreateProgram), 1,
            new ProgramContent(name, plan), null, ActorReference.ForMember(member, display), at), 1);

    public static ProgramOperations Operations(IAggregateReader reader, IAggregateWriter writer, IDomainEventReader events,
        IImmutableContentStore content, TimeProvider? clock = null, ICriteriaPublicationAuthority? publication = null)
    {
        var verified = new ProgramAggregateReader(reader, events);
        var executor = new AggregateExecutor(verified, writer);
        return new ProgramOperations(new NativeOperationExecutor(verified, executor, content),
            content, clock ?? TimeProvider.System, publication ?? new FixturePublicationAuthority(), new FixtureAdmissionAuthority(clock ?? TimeProvider.System),
            verified, executor);
    }

    public static async Task<ComplianceProgram> OwnerAsync(IImmutableContentStore content, ProgramRules rules)
    {
        var owner = new ComplianceProgram(rules.TenantId, rules.Id);
        new AggregateScenario<ComplianceProgram>(owner).Given((await FactsAsync(content, rules)).ToArray());
        return owner;
    }

    public static Task WriteAsync(IAggregateReader reader, IAggregateWriter writer, IDomainEventReader events,
        IImmutableContentStore content, ProgramRules rules) => SaveAsync(reader, writer, events, content, rules, false);

    public static Task AppendAsync(IAggregateReader reader, IAggregateWriter writer, IDomainEventReader events,
        IImmutableContentStore content, ProgramRules rules) => SaveAsync(reader, writer, events, content, rules, true);

    static async Task SaveAsync(IAggregateReader reader, IAggregateWriter writer, IDomainEventReader events,
        IImmutableContentStore content, ProgramRules rules, bool append)
    {
        foreach (var change in (append ? rules.PendingChanges : rules.AppliedChanges).ToArray())
        {
            var logical = change.Kind == nameof(CreateProgram) ? rules.Id : Uuid.CreateVersion4();
            var owner = await reader.HydrateAsync(new ComplianceProgram(rules.TenantId, rules.Id, logical));
            _ = await ProgramHistory.ReadAsync(events, owner);
            var frozen = await FreezeAsync(content, rules.TenantId, rules.Id, change, owner.NativeSequence + 1,
                owner.CurrentContent, logical);
            if (events is not IDomainEventWriter source)
                throw new InvalidOperationException("Historical program fixtures require a writable event source.");
            frozen.AttachMetadata(new DomainEventMetadata(Uuid.CreateVersion4(), owner.Id, owner.Version + 1,
                change.ChangedAt));
            await source.AppendAsync(owner.Stream, owner.CommittedStreamPosition, [frozen]);
        }
        rules.ClearPendingChanges();
    }

    public static async Task<IReadOnlyList<DomainEvent>> FactsAsync(IImmutableContentStore content, ProgramRules rules)
    {
        var result = new List<DomainEvent>();
        Badger.Features.Proofs.Models.ImmutableContentRef? current = null;
        foreach (var change in rules.AppliedChanges)
        {
            var fact = await FreezeAsync(content, rules.TenantId, rules.Id, change, (ulong)result.Count + 1, current);
            current = ((IProgramFact)fact).Content;
            result.Add(fact);
        }
        return result;
    }

    public static async Task<DomainEvent> FreezeAsync(IImmutableContentStore content, Uuid tenantId, Uuid programId,
        ProgramRuleChange change, ulong sequence, Badger.Features.Proofs.Models.ImmutableContentRef? current = null,
        Uuid logicalId = default)
    {
        var logical = logicalId != Uuid.Empty ? logicalId : change.Kind == nameof(CreateProgram) ? programId : Uuid.CreateVersion4();
        object request = change.Kind switch
        {
            nameof(CreateProgram) => new CreateProgram(programId, tenantId, change.Content!.Name, change.Content.Plan),
            nameof(ReviseProgram) => new ReviseProgram(logical, tenantId, programId, change.Revision - 1, change.Content!.Name, change.Content.Plan),
            nameof(SelectProgramCriteriaEdition) => new SelectProgramCriteriaEdition(logical, tenantId, programId, change.Revision - 1, change.EditionId!.Value),
            _ => throw new InvalidOperationException("Another program fixture change."),
        };
        var owner = new ComplianceProgram(tenantId, programId);
        var operation = OwnerProvenance.For(owner, logical, change.Kind, change.Actor, RootOperation.InitialEpisode,
            change.Kind == nameof(CreateProgram) ? null : unchecked((ulong)(change.Revision - 1)), IntentDigest(request),
            change.ChangedAt) with
        { FirstOwner = owner.Stream };
        var authored = change.Content is { } value
            ? await NativeContent.WriteAsync(content, tenantId, ProgramContent.Schema, value) : current!;
        var response = change.Kind == nameof(CreateProgram)
            ? await NativeContent.FreezeAsync(content, tenantId, ProgramOperations.RegistrationSchema, new ProgramRegistration(programId))
            : await NativeContent.FreezeUnitAsync(content, tenantId);
        var first = await FirstResponses.FreezeAsync(content, tenantId.ToString(), response.Response);
        return change.Kind switch
        {
            nameof(CreateProgram) => new ProgramCreated(tenantId, programId, change.Revision, authored, change.ChangedAt, operation,
                first, response.Result, sequence, 1),
            nameof(ReviseProgram) => new ProgramRevised(tenantId, programId, change.Revision, authored, change.ChangedAt, operation,
                first, response.Result, sequence, 1),
            _ => new ProgramCriteriaEditionSelected(tenantId, programId, change.Revision, change.EditionId!.Value, authored,
                change.ChangedAt, operation, first, response.Result, sequence, 1),
        };
    }
    static string IntentDigest(object intent) => intent switch
    {
        CreateProgram value => AuthoredIntentDigest.Compute(value),
        ReviseProgram value => AuthoredIntentDigest.Compute(value),
        SelectProgramCriteriaEdition value => AuthoredIntentDigest.Compute(value),
        _ => throw new InvalidOperationException("Another program authored intent."),
    };

    // Explicitly synthetic test authorities: production admissions must use qualified source providers.
    public sealed class FixturePublicationAuthority(params Uuid[] published) : ICriteriaPublicationAuthority
    {
        public ValueTask<Result<CriteriaPublicationProof>> ReadPublishedAsync(Uuid editionId, CancellationToken ct = default) =>
            ValueTask.FromResult(published.Length == 0 || published.Contains(editionId)
                ? Result<CriteriaPublicationProof>.Success(new CriteriaPublicationProof(editionId, Uuid.CreateVersion4(), 0))
                : Result<CriteriaPublicationProof>.Failure(new RequestError(RequestErrorKind.NotFound, "Edition is not published.")));
    }

    public sealed class FixtureAdmissionAuthority(TimeProvider clock) : IAccessAdmissionAuthority
    {
        public ValueTask<AccessAdmissionEvidence?> AdmitCriteriaOperatorAsync(IRequestContext context, Uuid operationId,
            string target, string intentSha256, CancellationToken ct = default) => ValueTask.FromResult<AccessAdmissionEvidence?>(null);

        public ValueTask<AccessAdmissionEvidence?> AdmitProgramCreationAsync(IRequestContext context, Uuid tenantId,
            Uuid programId, string target, string intentSha256, CancellationToken ct = default) =>
            Admission(context.Actor, tenantId, programId, target, intentSha256);

        public ValueTask<AccessAdmissionEvidence?> AdmitProgramSelectionAsync(IRequestContext context, Uuid tenantId,
            Uuid programId, Uuid operationId, string target, string intentSha256, CancellationToken ct = default) =>
            Admission(context.Actor, tenantId, operationId, target, intentSha256);

        ValueTask<AccessAdmissionEvidence?> Admission(ClaimsPrincipal actor, Uuid tenantId, Uuid operationId,
            string target, string intentSha256)
        {
            var identity = actor.Identities.FirstOrDefault(candidate => candidate.IsAuthenticated &&
                candidate.FindFirst("iss")?.Value == "bdgrz");
            var subject = identity?.FindFirst("sub")?.Value;
            var issuer = identity?.FindFirst("iss")?.Value;
            if (!Uuid.TryParse(subject, CultureInfo.InvariantCulture, out var userId) || issuer is null)
                return ValueTask.FromResult<AccessAdmissionEvidence?>(null);
            static AccessAdmissionSourceVersion Source(string realm, string area, string resource) =>
                new(new EventStreamAddress(realm, area, resource).ToString(), "fixture", 1);
            return ValueTask.FromResult<AccessAdmissionEvidence?>(new AccessAdmissionEvidence(userId, subject!, issuer,
                operationId, target, intentSha256, clock.GetUtcNow(), "fixture",
                Source("bdgrz", "identities", userId.ToString()), Source("bdgrz", "policies", "current"))
            {
                FormatVersion = 1,
                PolicyContentSha256 = new string('a', 64),
                Tenant = Source("bdgrz", "tenants", tenantId.ToString()),
                Member = Source(tenantId.ToString(), "members", userId.ToString()),
                Primary = Source(tenantId.ToString(), "primary", "current"),
            });
        }
    }

}
