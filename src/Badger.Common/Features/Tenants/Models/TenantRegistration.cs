using Cntryl.Portia;
namespace Badger.Features.Tenants.Models;

public sealed record TenantRegistration(Uuid TenantId, string Slug);
