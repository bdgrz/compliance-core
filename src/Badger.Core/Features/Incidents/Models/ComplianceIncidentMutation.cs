using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Incidents.Models;

/// <summary>One exact changed business component and the immutable before/after current-authority commitments.</summary>
public sealed record ComplianceIncidentMutation(string Kind, string? BeforeSha256, string AfterSha256, ImmutableContentRef Payload);
