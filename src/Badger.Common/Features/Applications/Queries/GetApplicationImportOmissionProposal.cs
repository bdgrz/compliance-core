using Cntryl.Portia;
using Badger.Features.Applications.Contracts;
using Badger.Features.Applications.Models;
using Badger.Features.Workforce.Models;
namespace Badger.Features.Applications.Queries;

/// <summary>Reads only the still-current durable proposal; no unrestricted historical read is implied.</summary>
[Discriminator("bdgrz.application_import.omission.get", 1)]
public sealed record GetApplicationImportOmissionProposal(Uuid TenantId, Uuid BatchId)
    : IReadOnlyRequest, IRequest<ApplicationImportOmissionProposalView>, IApplicationInventoryRequest, ICallable;
