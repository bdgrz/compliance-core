using Cntryl.Portia;
using Badger.Features.AccessControl.Events;
using Badger.Features.Work.Commands;
namespace Badger.Features.Operations.Models;

/// <summary>An explicit reassignment of open work when ownership changed.</summary>
public sealed record OccurrenceReassignmentView(Uuid OccurrenceId, OperatingHolder? From,
    OperatingHolder To, Uuid PlanVersionId);
