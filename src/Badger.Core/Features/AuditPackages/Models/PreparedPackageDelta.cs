using Badger.Features.AuditPackages.Services;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Operations.Rules;
using Badger.Features.Programs.Readers;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.AuditPackages.Models;

/// <summary>One unpublished candidate plus the local proofs its final atomic owner guard must bind.</summary>
sealed record PreparedPackageDelta(ImmutableContentRef Content, NativeFactReference? Build = null,
    NativeFactReference? Disclosure = null, IReadOnlyList<NativeFactReference>? Validations = null, AuditPackagePreparedProof? Proof = null);
