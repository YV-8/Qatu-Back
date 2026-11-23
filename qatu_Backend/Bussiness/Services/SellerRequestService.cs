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
    public const int MaxReapplicationsPerCycle = 3;
    public const int CooldownMonthsAfterCycle = 2;
    public const int MinReasonLength = 10;
    public const int MaxReasonLength = 500;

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

    public async Task<SellerRequestPageDto> ListAsync(
        string? status,
        int page,
        int limit,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(page, 1);
        limit = Math.Clamp(limit, 1, 100);

        IQueryable<SellerRequest> query = db.SellerRequests
            .AsNoTracking()
            .Include(existing => existing.User)
            .Include(existing => existing.SocialNetworks);

        if (!string.IsNullOrWhiteSpace(status))
        {
            if (!TryParseStatusFilter(status, out var parsedStatus))
            {
                throw new InvalidSellerRequestException(
                [
                    new ValidationErrorDetailDto(
                        "status",
                        "Status must be PENDING, APPROVED or DENIED.")
                ]);
            }

            query = query.Where(existing => existing.Status == parsedStatus);
        }

        var total = await query.CountAsync(cancellationToken);
        var rows = await query
            .OrderByDescending(existing => existing.CreatedAt)
            .Skip((page - 1) * limit)
            .Take(limit)
            .ToListAsync(cancellationToken);

        return new SellerRequestPageDto
        {
            Data = rows.Select(row => Map(row, row.User.DisplayName, 0)).ToList(),
            Meta = new PaginationMetaDto
            {
                Page = page,
                Limit = limit,
                Total = total
            }
        };
    }

    public async Task<SellerRequestDto?> GetByIdAsync(
        int sellerRequestId,
        CancellationToken cancellationToken = default)
    {
        var request = await db.SellerRequests
            .AsNoTracking()
            .Include(existing => existing.User)
            .Include(existing => existing.SocialNetworks)
            .FirstOrDefaultAsync(
                existing => existing.SellerRequestId == sellerRequestId,
                cancellationToken);

        if (request is null)
        {
            return null;
        }

        var rejectedCount = await db.SellerRequests
            .AsNoTracking()
            .CountAsync(
                existing => existing.UserId == request.UserId
                    && existing.Status == SellerRequestStatus.Rejected,
                cancellationToken);

        return Map(request, request.User.DisplayName, rejectedCount);
    }

    private static bool TryParseStatusFilter(string value, out SellerRequestStatus status)
    {
        if (string.Equals(value.Trim(), "DENIED", StringComparison.OrdinalIgnoreCase))
        {
            status = SellerRequestStatus.Rejected;
            return true;
        }

        return Enum.TryParse(value.Trim(), ignoreCase: true, out status);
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

    public async Task<SellerRequestDecisionDto> ApproveAsync(
        int sellerRequestId,
        Guid adminUserId,
        CancellationToken cancellationToken = default)
    {
        var request = await db.SellerRequests
            .Include(existing => existing.SocialNetworks)
            .FirstOrDefaultAsync(
                existing => existing.SellerRequestId == sellerRequestId,
                cancellationToken);

        if (request is null)
        {
            throw new SellerRequestNotFoundException(
                $"Seller request {sellerRequestId} was not found.");
        }

        if (request.Status != SellerRequestStatus.Pending)
        {
            throw new SellerRequestConflictException(
                "ALREADY_RESOLVED",
                "This seller request has already been resolved.");
        }

        var now = DateTime.UtcNow;
        var affected = await TryTransitionStatusAsync(
            sellerRequestId,
            SellerRequestStatus.Approved,
            adminUserId,
            reviewNote: null,
            now,
            cancellationToken);

        if (affected == 0)
        {
            throw new SellerRequestConflictException(
                "ALREADY_RESOLVED",
                "This seller request has already been resolved.");
        }

        var user = await db.Users
            .Include(existing => existing.SellerProfile)
                .ThenInclude(profile => profile!.SocialNetworks)
            .FirstAsync(existing => existing.UserId == request.UserId, cancellationToken);

        if (user.Role != UserRole.Admin)
        {
            user.Role = UserRole.Seller;
        }

        var storeTitle = string.IsNullOrWhiteSpace(request.Title)
            ? user.DisplayName
            : request.Title;

        var profile = user.SellerProfile;
        if (profile is null)
        {
            profile = new SellerProfile
            {
                SellerId = Guid.NewGuid(),
                UserId = user.UserId,
                Title = storeTitle,
                PhoneNumber = request.PhoneNumber,
                Description = request.Description,
                Status = SellerStatus.Approved,
                SocialNetworks = request.SocialNetworks
                    .Select(network => new SellerSocialNetwork
                    {
                        Name = network.Name,
                        Url = network.Url
                    })
                    .ToList()
            };
            db.SellerProfiles.Add(profile);
        }
        else
        {
            profile.Title = storeTitle;
            profile.PhoneNumber = request.PhoneNumber;
            profile.Description = request.Description;
            profile.Status = SellerStatus.Approved;
            profile.SocialNetworks.Clear();
            foreach (var network in request.SocialNetworks)
            {
                profile.SocialNetworks.Add(new SellerSocialNetwork
                {
                    Name = network.Name,
                    Url = network.Url
                });
            }
        }

        await db.SaveChangesAsync(cancellationToken);

        return new SellerRequestDecisionDto(
            sellerRequestId,
            "approved",
            adminUserId,
            now,
            new SellerRequestStoreSummaryDto(profile.SellerId, profile.Title));
    }

    public async Task<SellerRequestDecisionDto> RejectAsync(
        int sellerRequestId,
        Guid adminUserId,
        string? reason,
        CancellationToken cancellationToken = default)
    {
        var trimmedReason = (reason ?? string.Empty).Trim();
        if (trimmedReason.Length < MinReasonLength || trimmedReason.Length > MaxReasonLength)
        {
            throw new InvalidSellerRequestException(
            [
                new ValidationErrorDetailDto(
                    "reason",
                    $"Rejection reason must be between {MinReasonLength} and {MaxReasonLength} characters.")
            ]);
        }

        var request = await db.SellerRequests
            .AsNoTracking()
            .FirstOrDefaultAsync(
                existing => existing.SellerRequestId == sellerRequestId,
                cancellationToken);

        if (request is null)
        {
            throw new SellerRequestNotFoundException(
                $"Seller request {sellerRequestId} was not found.");
        }

        if (request.Status != SellerRequestStatus.Pending)
        {
            throw new SellerRequestConflictException(
                "ALREADY_RESOLVED",
                "This seller request has already been resolved.");
        }

        var now = DateTime.UtcNow;
        var affected = await TryTransitionStatusAsync(
            sellerRequestId,
            SellerRequestStatus.Rejected,
            adminUserId,
            trimmedReason,
            now,
            cancellationToken);

        if (affected == 0)
        {
            throw new SellerRequestConflictException(
                "ALREADY_RESOLVED",
                "This seller request has already been resolved.");
        }

        return new SellerRequestDecisionDto(
            sellerRequestId,
            "rejected",
            adminUserId,
            now);
    }

    private async Task<int> TryTransitionStatusAsync(
        int sellerRequestId,
        SellerRequestStatus targetStatus,
        Guid adminUserId,
        string? reviewNote,
        DateTime reviewedAt,
        CancellationToken cancellationToken)
    {
        if (db.Database.IsRelational())
        {
            return await db.SellerRequests
                .Where(existing => existing.SellerRequestId == sellerRequestId
                    && existing.Status == SellerRequestStatus.Pending)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(existing => existing.Status, targetStatus)
                    .SetProperty(existing => existing.ReviewNote, reviewNote)
                    .SetProperty(existing => existing.ReviewedByUserId, adminUserId)
                    .SetProperty(existing => existing.ReviewedAt, reviewedAt),
                    cancellationToken);
        }

        var tracked = await db.SellerRequests
            .FirstOrDefaultAsync(
                existing => existing.SellerRequestId == sellerRequestId
                    && existing.Status == SellerRequestStatus.Pending,
                cancellationToken);
        if (tracked is null)
        {
            return 0;
        }

        tracked.Status = targetStatus;
        tracked.ReviewNote = reviewNote;
        tracked.ReviewedByUserId = adminUserId;
        tracked.ReviewedAt = reviewedAt;
        await db.SaveChangesAsync(cancellationToken);
        return 1;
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
        {
            return;
        }

        if (rejectedCount > 0 && rejectedCount % MaxReapplicationsPerCycle == 0)
        {
            var rejectedAt = previousRequest.ReviewedAt ?? previousRequest.CreatedAt;
            var nextAllowedAt = rejectedAt.AddMonths(CooldownMonthsAfterCycle);
            if (DateTime.UtcNow < nextAllowedAt)
            {
                throw new SellerRequestConflictException(
                    "SELLER_REQUEST_COOLDOWN",
                    $"You have reached 3 rejections in this cycle. A new request can be submitted after {nextAllowedAt:O}.");
            }
        }
    }

    private static SellerRequestDto Map(
        SellerRequest request,
        string userName,
        int rejectedCount)
    {
        var remaining = CalculateRemainingReapplications(request, rejectedCount);
        return new SellerRequestDto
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
            Status = request.Status == SellerRequestStatus.Rejected
                ? "DENIED"
                : request.Status.ToString().ToUpperInvariant(),
            RejectionCount = rejectedCount,
            RemainingReapplications = remaining
        };
    }

    private static int CalculateRemainingReapplications(
        SellerRequest request,
        int rejectedCount)
    {
        if (rejectedCount == 0)
        {
            return MaxReapplicationsPerCycle;
        }

        if (rejectedCount % MaxReapplicationsPerCycle == 0
            && request.Status == SellerRequestStatus.Rejected)
        {
            var rejectedAt = request.ReviewedAt ?? request.CreatedAt;
            return DateTime.UtcNow >= rejectedAt.AddMonths(CooldownMonthsAfterCycle)
                ? MaxReapplicationsPerCycle
                : 0;
        }

        return MaxReapplicationsPerCycle - (rejectedCount % MaxReapplicationsPerCycle);
    }
}
