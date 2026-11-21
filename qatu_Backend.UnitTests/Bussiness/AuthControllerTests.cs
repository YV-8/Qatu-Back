using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using qatu_Backend.Api.Controllers;
using qatu_Backend.Bussiness.Dtos;
using qatu_Backend.Bussiness.Interfaces;
using qatu_Backend.DataAccess.Repositories;
using qatu_Backend.Domain.Entities;
using qatu_Backend.Domain.Enums;

namespace qatu_Backend.UnitTests.Controllers;

public sealed class AuthControllerTests
{
    [Fact]
    public async Task Login_WithValidCredentials_ReturnsTokenAndProvisionsUser()
    {
        await using var database = CreateDatabase();
        var supabase = new FakeSupabaseAuthClient
        {
            Grant = new SupabasePasswordGrant(
                AccessToken: "test-access-token",
                UserId: "supabase-sub-1",
                Email: "ana@qatu.example.com",
                Name: "Ana Torres")
        };
        var controller = CreateController(database, supabase);

        var result = await controller.Login(
            new LoginRequestDto { Email = "ana@qatu.example.com", Password = "secreto123" },
            CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        var response = Assert.IsType<LoginResponseDto>(ok.Value);
        Assert.Equal("test-access-token", response.Token);
        Assert.Equal("ana@qatu.example.com", response.User.Email);
        Assert.Equal("buyer", response.User.Role);
        Assert.Equal("Ana Torres", response.User.Name);

        var provisioned = Assert.Single(
            database.Users,
            user => user.ExternalIdentityId == "supabase-sub-1");
        Assert.Equal(UserRole.Buyer, provisioned.Role);
        Assert.Equal("Ana Torres", provisioned.DisplayName);
        Assert.Equal("ana@qatu.example.com", supabase.ReceivedEmail);
    }

    [Fact]
    public async Task Login_WithInvalidCredentials_ReturnsUnauthorized()
    {
        await using var database = CreateDatabase();
        var supabase = new FakeSupabaseAuthClient { ThrowInvalidCredentials = true };
        var controller = CreateController(database, supabase);

        var result = await controller.Login(
            new LoginRequestDto { Email = "ana@qatu.example.com", Password = "wrong" },
            CancellationToken.None);

        var unauthorized = Assert.IsType<UnauthorizedObjectResult>(result);
        var error = Assert.IsType<ApiErrorDto>(unauthorized.Value);
        Assert.Equal("INVALID_CREDENTIALS", error.Code);
        Assert.Empty(database.Users);
    }

    [Fact]
    public async Task Login_WhenCallerAlreadyExists_ReusesExistingRowAndKeepsRole()
    {
        await using var database = CreateDatabase();
        database.Users.Add(new User
        {
            UserId = Guid.NewGuid(),
            ExternalIdentityId = "supabase-sub-1",
            DisplayName = "Existing Admin",
            Role = UserRole.Admin,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        });
        await database.SaveChangesAsync();

        var supabase = new FakeSupabaseAuthClient
        {
            Grant = new SupabasePasswordGrant(
                AccessToken: "test-access-token",
                UserId: "supabase-sub-1",
                Email: "admin@qatu.example.com",
                Name: null)
        };
        var controller = CreateController(database, supabase);

        var result = await controller.Login(
            new LoginRequestDto { Email = "admin@qatu.example.com", Password = "secreto123" },
            CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        var response = Assert.IsType<LoginResponseDto>(ok.Value);
        Assert.Equal("admin", response.User.Role);
        Assert.Equal("Existing Admin", response.User.Name);
        Assert.Single(database.Users);
    }

    [Fact]
    public async Task Register_WhenEmailConfirmationRequired_Returns201WithoutToken()
    {
        await using var database = CreateDatabase();
        var supabase = new FakeSupabaseAuthClient
        {
            SignUp = new SupabaseSignUpResult(
                AccessToken: null,
                UserId: "supabase-sub-9",
                Email: "nuevo@qatu.example.com",
                Name: "Nuevo Usuario")
        };
        var controller = CreateController(database, supabase);

        var result = await controller.Register(
            new RegisterRequestDto
            {
                Email = "nuevo@qatu.example.com",
                Password = "secreto123",
                Name = "Nuevo Usuario"
            },
            CancellationToken.None);

        var created = Assert.IsType<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status201Created, created.StatusCode);
        var response = Assert.IsType<RegisterResponseDto>(created.Value);
        Assert.True(response.RequiresEmailConfirmation);
        Assert.Null(response.Token);
        Assert.Null(response.User);
        Assert.Empty(database.Users);
    }

    [Fact]
    public async Task Register_WhenSupabaseReturnsToken_ProvisionsUserAndReturnsIt()
    {
        await using var database = CreateDatabase();
        var supabase = new FakeSupabaseAuthClient
        {
            SignUp = new SupabaseSignUpResult(
                AccessToken: "register-access-token",
                UserId: "supabase-sub-9",
                Email: "nuevo@qatu.example.com",
                Name: "Nuevo Usuario")
        };
        var controller = CreateController(database, supabase);

        var result = await controller.Register(
            new RegisterRequestDto
            {
                Email = "nuevo@qatu.example.com",
                Password = "secreto123",
                Name = "Nuevo Usuario"
            },
            CancellationToken.None);

        var created = Assert.IsType<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status201Created, created.StatusCode);
        var response = Assert.IsType<RegisterResponseDto>(created.Value);
        Assert.False(response.RequiresEmailConfirmation);
        Assert.Equal("register-access-token", response.Token);
        Assert.Equal("buyer", response.User!.Role);
        Assert.Equal("Nuevo Usuario", response.User.Name);

        var provisioned = Assert.Single(
            database.Users,
            user => user.ExternalIdentityId == "supabase-sub-9");
        Assert.Equal(UserRole.Buyer, provisioned.Role);
    }

    [Fact]
    public async Task Register_WhenEmailAlreadyExists_ReturnsConflict()
    {
        await using var database = CreateDatabase();
        var supabase = new FakeSupabaseAuthClient
        {
            SignUpException = new SupabaseAuthException(
                "EMAIL_ALREADY_EXISTS",
                "An account with this email already exists.")
        };
        var controller = CreateController(database, supabase);

        var result = await controller.Register(
            new RegisterRequestDto
            {
                Email = "dup@qatu.example.com",
                Password = "secreto123"
            },
            CancellationToken.None);

        var conflict = Assert.IsType<ConflictObjectResult>(result);
        var error = Assert.IsType<ApiErrorDto>(conflict.Value);
        Assert.Equal("EMAIL_ALREADY_EXISTS", error.Code);
        Assert.Empty(database.Users);
    }

    private static ApplicationDbContext CreateDatabase()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase($"auth-{Guid.NewGuid()}")
            .Options;

        return new ApplicationDbContext(options);
    }

    private static AuthController CreateController(
        ApplicationDbContext database,
        ISupabaseAuthClient supabase) =>
        new(database, supabase)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext()
            }
        };

    private sealed class FakeSupabaseAuthClient : ISupabaseAuthClient
    {
        public SupabasePasswordGrant? Grant { get; init; }
        public SupabaseSignUpResult? SignUp { get; init; }
        public SupabaseAuthException? SignUpException { get; init; }
        public bool ThrowInvalidCredentials { get; init; }
        public string? ReceivedEmail { get; set; }

        public Task<SupabasePasswordGrant> RequestPasswordGrantAsync(
            string email,
            string password,
            CancellationToken cancellationToken = default)
        {
            ReceivedEmail = email;

            if (ThrowInvalidCredentials)
            {
                throw new SupabaseAuthException(
                    "INVALID_CREDENTIALS",
                    "Email or password is incorrect.");
            }

            return Task.FromResult(Grant!);
        }

        public Task<SupabaseSignUpResult> SignUpAsync(
            string email,
            string password,
            string? name,
            CancellationToken cancellationToken = default)
        {
            if (SignUpException is not null)
            {
                throw SignUpException;
            }

            return Task.FromResult(SignUp!);
        }
    }
}
