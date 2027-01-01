using Badger.Features.Work.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Workforce.Models;

public sealed record PersonPrepared(ulong Version, ulong Position, string PrefixSha256, string MetadataSha256,
    PersonHeader? Before, ImmutableContentRef? BeforeContent, PersonView? BeforeView, PersonView View, ImmutableContentRef Content,
    PersonChangeContent Mutation, ImmutableContentRef Change, bool Changed,
    FirstResponseDescriptor Response, ImmutableContentRef Result);
