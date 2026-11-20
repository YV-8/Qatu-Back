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

        return request is null ? null : Map(request, request.User.DisplayName);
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

        EnsureRequestCanBeCreated(previousRequest);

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

        return Map(sellerRequest, userName);
    }

    private static void EnsureRequestCanBeCreated(SellerRequest? previousRequest)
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

        var rejectedAt = previousRequest.ReviewedAt ?? previousRequest.CreatedAt;
        var nextAllowedAt = rejectedAt.AddMonths(2);
        if (DateTime.UtcNow < nextAllowedAt)
        {
            throw new SellerRequestConflictException(
                "SELLER_REQUEST_COOLDOWN",
                $"A new request can be submitted after {nextAllowedAt:O}.");
        }
    }

    private static SellerRequestDto Map(SellerRequest request, string userName) => new()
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
        Status = request.Status.ToString().ToUpperInvariant()
    };
}
