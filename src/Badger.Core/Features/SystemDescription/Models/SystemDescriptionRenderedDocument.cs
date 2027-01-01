using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.SystemDescription.Models;

public sealed record SystemDescriptionRenderedDocument(byte[] Bytes, string MediaType, string FileExtension);
