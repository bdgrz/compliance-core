using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
namespace Badger.Features.Processes.Processes;

/// <summary>Atomic publish point for the verified chunks of one mutable process record.</summary>
sealed record ProcessRecordManifest(int Bytes, int Chunks, string Sha256);
