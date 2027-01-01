using Badger.Features.AccessControl.Services;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Providers.History;
using Badger.Features.Responsibilities.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
namespace Badger.Features.AccessControl.Models;

/// <summary>A service record and its classification under one exact independence rule-set version.</summary>
public sealed record IndependenceServiceAssessment(NonattestServiceRecord Service,
    IndependenceServiceClassification? Classification);
