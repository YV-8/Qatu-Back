using qatu_Backend.Bussiness.Dtos;

namespace qatu_Backend.Bussiness.Interfaces;

public interface ICurrentUserService
{
    Task<CurrentUserProfileDto> GetProfileAsync(
        string externalIdentityId,
        string? email,
        CancellationToken cancellationToken = default);
}
