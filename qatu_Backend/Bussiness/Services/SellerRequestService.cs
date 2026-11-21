using Microsoft.EntityFrameworkCore;
using Npgsql;
using qatu_Backend.Bussiness.Dtos;
using qatu_Backend.Bussiness.Interfaces;
using qatu_Backend.Bussiness.Validators;
using qatu_Backend.DataAccess.Repositories;
using qatu_Backend.Domain.Entities;
using qatu_Backend.Domain.Enums;

namespace qatu_Backend.Bussiness.Services;

public sealed class SellerRequestService(ApplicationDbContext db)
    : ISellerRequestService
{
    public const int MaxReapplicationsAfterRejection = 3;

    public async Task<SellerRequestDto?> GetMineAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var request = await db.SellerRequests
            .AsNoTracking()
            .Include(existing => existing.User)
            .Include(existing => existing.SocialNetworks)
            .Where(existing => existing.UserId == userId)
            .OrderByDescending(existing => existing.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

        if (request is null)
        {
            return null;
        }

        var rejectedCount = await db.SellerRequests
            .AsNoTracking()
            .CountAsync(
                existing => existing.UserId == userId
                    && existing.Status == SellerRequestStatus.Rejected,
                cancellationToken);

        return Map(request, request.User.DisplayName, rejectedCount);
    }

    public async Task<SellerRequestDto> CreateAsync(
        Guid userId,
        string userName,
        string title,
        string phoneNumber,
        string description,
        IReadOnlyCollection<SellerSocialNetworkDto>? socialNetworks,
        CancellationToken cancellationToken = default)
    {
        var networks = SellerRequestValidator.Validate(
            title,
            phoneNumber,
            description,
            socialNetworks);
        var user = await db.Users
            .Include(existing => existing.SellerProfile)
            .FirstAsync(existing => existing.UserId == userId, cancellationToken);

        if (user.SellerProfile is not null)
        {
            throw new SellerRequestConflictException(
                "SELLER_REQUEST_NOT_ALLOWED",
                "The user already has a seller profile.");
        }

        var previousRequest = await db.SellerRequests
            .Where(existing => existing.UserId == userId)
            .OrderByDescending(existing => existing.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

        var rejectedCount = await db.SellerRequests
            .CountAsync(
                existing => existing.UserId == userId
                    && existing.Status == SellerRequestStatus.Rejected,
                cancellationToken);

        EnsureRequestCanBeCreated(previousRequest, rejectedCount);

        var sellerRequest = new SellerRequest
        {
            UserId = userId,
            Title = title.Trim(),
            PhoneNumber = phoneNumber.Trim(),
            Description = description.Trim(),
            Status = SellerRequestStatus.Pending,
            CreatedAt = DateTime.UtcNow,
            SocialNetworks = networks.Select(network => new SellerRequestSocialNetwork
            {
                Name = network.Name,
                Url = network.Url
            }).ToList()
        };

        db.SellerRequests.Add(sellerRequest);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex)
            when (ex.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation
            })
        {
            throw new SellerRequestConflictException(
                "SELLER_REQUEST_PENDING",
                "A seller request is already pending.");
        }

        return Map(sellerRequest, userName, rejectedCount);
    }

    private static void EnsureRequestCanBeCreated(
        SellerRequest? previousRequest,
        int rejectedCount)
    {
        if (previousRequest?.Status == SellerRequestStatus.Pending)
        {
            throw new SellerRequestConflictException(
                "SELLER_REQUEST_PENDING",
                "A seller request is already pending.");
        }

        if (previousRequest?.Status == SellerRequestStatus.Approved)
        {
            throw new SellerRequestConflictException(
                "SELLER_REQUEST_APPROVED",
                "The user already has an approved seller request.");
        }

        if (previousRequest?.Status != SellerRequestStatus.Rejected)
            return;

        if (rejectedCount > MaxReapplicationsAfterRejection)
        {
            throw new SellerRequestConflictException(
                "SELLER_REQUEST_LIMIT_REACHED",
                $"Maximum number of seller re-applications ({MaxReapplicationsAfterRejection}) reached after rejection.");
        }
    }

    private static SellerRequestDto Map(
        SellerRequest request,
        string userName,
        int rejectedCount) => new()
    {
        Id = request.SellerRequestId,
        UserId = request.UserId,
        UserName = userName,
        Title = request.Title,
        PhoneNumber = request.PhoneNumber,
        Description = request.Description,
        SocialNetworks = request.SocialNetworks.Select(network => new SellerSocialNetworkDto
        {
            Name = network.Name.ToString(),
            Url = network.Url
        }).ToList(),
        DateRequest = request.CreatedAt,
        Status = request.Status.ToString().ToUpperInvariant(),
        RejectionCount = rejectedCount,
        RemainingReapplications = Math.Max(
            0,
            MaxReapplicationsAfterRejection - Math.Max(0, rejectedCount - 1))
    };
}
