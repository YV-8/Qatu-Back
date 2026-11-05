using qatu_Backend.Bussiness.Interfaces;
using qatu_Backend.DataAccess.Seeding;

namespace qatu_Backend.Api.Security;

// TEMPORAL: no hay login. Devuelve el vendedor del seed.
// TODO(auth): reemplazar por ClaimsSellerProvider (lee el sellerId del token) y borrar esta clase.
public sealed class SeededSellerProvider : ICurrentSellerProvider
{
    public Guid GetSellerId() => DatabaseSeeder.SellerProfileId;
}