using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Responsibilities.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.MethodologyTemplates.Aggregates;
using Badger.Features.MethodologyTemplates.Models;
namespace Badger.Features.MethodologyTemplates.Projections;

/// <summary>Compact publication authority and the exact selected immutable published version.</summary>
public sealed record MethodologyTemplatePublicationSnapshot(MethodologyTemplate Owner,
    MethodologyTemplateVersionView? Version);
