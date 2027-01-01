using Badger.Features.AttestRecords.Commands;
using Badger.Features.Evidence.Models;
using Badger.Features.UserIdentities.Commands;
namespace Badger.Features.AccessControl.Models;

/// <summary>Professional-duty designations ordered by designation id; each carries its own owner revision.</summary>
public sealed record FirmProfessionalDutyCatalogView(IReadOnlyList<FirmProfessionalDutyDesignationView> Designations);
