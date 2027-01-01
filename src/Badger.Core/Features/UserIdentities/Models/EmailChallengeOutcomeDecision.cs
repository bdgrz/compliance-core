using Badger.Features.AccessControl.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Readiness.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Work.Models;
namespace Badger.Features.UserIdentities.Models;

/// <summary>An outcome kind with the record it leaves behind.</summary>
public sealed record EmailChallengeOutcomeDecision(EmailChallengeOutcomeKind Kind, EmailChallengeDeliveryRecord Record);
