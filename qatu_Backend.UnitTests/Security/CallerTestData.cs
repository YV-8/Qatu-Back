using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using qatu_Backend.Api.Security;
using qatu_Backend.DataAccess.Repositories;
using qatu_Backend.Domain.Entities;
using qatu_Backend.Domain.Enums;

namespace qatu_Backend.UnitTests.Security;

internal static class CallerTestData
{
    public const string ApprovedSellerSubject = "seed-seller-approved";
    public const string BuyerSubject = "seed-buyer";
    public const string InactiveUserSubject = "seed-inactive";
    public const string SuspendedSellerSubject = "seed-seller-suspended";
    public const string PendingSellerSubject = "seed-seller-pending";
    public const string AdminSubject = "seed-admin";

    public static readonly Guid ApprovedSellerId =
        Guid.Parse("20000000-0000-0000-0000-0000000000aa");

    public static async Task<ApplicationDbContext> CreateDatabaseAsync()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase($"callers-{Guid.NewGuid()}")
            .Options;

        var database = new ApplicationDbContext(options);

        AddUser(
            database,
            ApprovedSellerSubject,
            "Approved Seller",
            isActive: true,
            SellerStatus.Approved,
            ApprovedSellerId);

        AddUser(database, BuyerSubject, "Buyer", isActive: true);
        AddUser(database, InactiveUserSubject, "Inactive", isActive: false);
        AddUser(
            database,
            SuspendedSellerSubject,
            "Suspended Seller",
            isActive: true,
            SellerStatus.Suspended);
        AddUser(
            database,
            PendingSellerSubject,
            "Pending Seller",
            isActive: true,
            SellerStatus.Pending);
        AddUser(
            database,
            AdminSubject,
            "Admin",
            isActive: true,
            role: UserRole.Admin);

        await database.SaveChangesAsync();
        return database;
    }

    public static CallerResolver CreateResolver(
        ApplicationDbContext database,
        HttpContext httpContext) =>
        new(
            new HttpContextAccessor { HttpContext = httpContext },
            new UserRepository(database));

    public static DefaultHttpContext CreateHttpContext(string? subject)
    {
        var context = new DefaultHttpContext();

        if (subject is not null)
        {
            var identity = new ClaimsIdentity("Test");
            identity.AddClaim(new Claim("sub", subject));
            context.User = new ClaimsPrincipal(identity);
        }

        return context;
    }

    private static void AddUser(
        ApplicationDbContext database,
        string externalIdentityId,
        string displayName,
        bool isActive,
        SellerStatus? sellerStatus = null,
        Guid? sellerId = null,
        UserRole role = UserRole.Buyer)
    {
        var user = new User
        {
            UserId = Guid.NewGuid(),
            ExternalIdentityId = externalIdentityId,
            DisplayName = displayName,
            IsActive = isActive,
            Role = role
        };

        if (sellerStatus is not null)
        {
            user.SellerProfile = new SellerProfile
            {
                SellerId = sellerId ?? Guid.NewGuid(),
                UserId = user.UserId,
                Status = sellerStatus.Value
            };
        }

        database.Users.Add(user);
    }
}
