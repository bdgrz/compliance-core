using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.Examinations.Aggregates;
namespace Badger.Features.AccessControl.Models;

/// <summary>
///     The source revisions an admission pins into its durable intent after the source preflight passed against
///     the hydrated owners and current guard state.
/// </summary>
public sealed record AdministratorSourceBinding(ulong MemberRevision, ulong? AssignmentGeneration,
    ulong? ExpectedAssignmentRevision, string? Reason);
