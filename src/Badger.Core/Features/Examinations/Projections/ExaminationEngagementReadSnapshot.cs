using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.Examinations.Rules;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Examinations.Models;
namespace Badger.Features.Examinations.Projections;

/// <summary>Explicit verified read/rules composition, outside Aggregate command authority.</summary>
public sealed record ExaminationEngagementReadSnapshot(ExaminationEngagement Owner,
    ExaminationEngagementView? View, TypeIBaselineView? Baseline, ExaminationEngagementHistorySnapshot History,
    ExaminationEngagementRules Rules);
