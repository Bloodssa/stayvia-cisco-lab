using System.Net;
using System.Security.Claims;
using System.Text.Encodings.Web;
using db1.Entities.Enums;
using db1.Services.Interfaces;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Stayvia.IntegrationTests.Fixtures;

namespace Stayvia.IntegrationTests.Web;

public sealed class StayviaWebAppFactory : WebApplicationFactory<Program>, IDisposable
{
    private readonly SqlServerTestDatabaseFixture _db;
    private readonly string _tempImagesDir = Path.Combine(Path.GetTempPath(), $"stayvia-test-imgs-{Guid.NewGuid():N}");

    public StayviaWebAppFactory(SqlServerTestDatabaseFixture db)
    {
        _db = db;
        Directory.CreateDirectory(_tempImagesDir);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Default"] = _db.ConnectionString,
                ["RoomImages:Folder"] = _tempImagesDir,
                ["Authentication:Google:ClientId"] = "",
                ["Authentication:Google:ClientSecret"] = ""
            });
        });

        builder.ConfigureServices(services =>
        {
            services.AddAuthentication()
                .AddScheme<AuthenticationSchemeOptions, HeaderTestAuthHandler>("TestHeader", _ => { });

            services.PostConfigure<AuthenticationOptions>(opts =>
            {
                opts.DefaultAuthenticateScheme = "TestOrCookie";
            });

            services.AddAuthentication()
                .AddPolicyScheme("TestOrCookie", "TestOrCookie", opts =>
                {
                    opts.ForwardDefaultSelector = ctx =>
                        ctx.Request.Headers.ContainsKey(HeaderTestAuthHandler.RoleHeader)
                            ? "TestHeader"
                            : CookieAuthenticationDefaults.AuthenticationScheme;
                });
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing && Directory.Exists(_tempImagesDir))
        {
            try { Directory.Delete(_tempImagesDir, recursive: true); } catch { }
        }
    }
}

internal sealed class HeaderTestAuthHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string RoleHeader = "X-Test-Role";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue(RoleHeader, out var roleValues))
            return Task.FromResult(AuthenticateResult.NoResult());

        var role = roleValues.ToString();
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, "1"),
            new Claim(ClaimTypes.Name, "testuser"),
            new Claim("full_name", "Test User"),
            new Claim(ClaimTypes.Email, "test@stayvia.test"),
            new Claim(ClaimTypes.Role, role),
            new Claim("profile_complete", "true")
        };

        var identity = new ClaimsIdentity(claims, "TestHeader");
        var principal = new ClaimsPrincipal(identity);
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, "TestHeader")));
    }
}

[Collection("Database")]
public sealed class WebApplicationFactoryIntegrationTests : IAsyncLifetime
{
    private readonly SqlServerTestDatabaseFixture _db;
    private StayviaWebAppFactory _factory = null!;
    private HttpClient _client = null!;

    public WebApplicationFactoryIntegrationTests(SqlServerTestDatabaseFixture db)
    {
        _db = db;
    }

    public async Task InitializeAsync()
    {
        await _db.ResetDataAsync();
        _factory = new StayviaWebAppFactory(_db);
        _client = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });
    }

    public Task DisposeAsync()
    {
        _client.Dispose();
        _factory.Dispose();
        return Task.CompletedTask;
    }

    [Fact]
    public void ServiceProvider_ResolvesRegisteredApplicationServices()
    {
        // Arrange
        using var scope = _factory.Services.CreateScope();

        // Act & Assert
        Assert.NotNull(scope.ServiceProvider.GetService<IAuthService>());
        Assert.NotNull(scope.ServiceProvider.GetService<IStayService>());
        Assert.NotNull(scope.ServiceProvider.GetService<IPaymentService>());
        Assert.NotNull(scope.ServiceProvider.GetService<IPricingService>());
        Assert.NotNull(scope.ServiceProvider.GetService<IRoomService>());
    }

    [Fact]
    public async Task GetHome_Unauthenticated_ReturnsOk()
    {
        // Act
        var response = await _client.GetAsync("/");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("Stayvia", html, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task GetLogin_Unauthenticated_ReturnsOk()
    {
        // Act
        var response = await _client.GetAsync("/login");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task GetGoogleAuth_WhenDisabledInConfig_RedirectsToLoginWithError()
    {
        // Act
        var response = await _client.GetAsync("/auth/google");

        // Assert
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/login?error=google", response.Headers.Location?.ToString());
    }

    [Fact]
    public async Task GetAdminRevenueDownload_Unauthenticated_RedirectsToLogin()
    {
        // Act
        var response = await _client.GetAsync("/admin/reports/revenue/download?format=csv");

        // Assert
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/login", response.Headers.Location?.ToString());
    }

    [Fact]
    public async Task GetAdminRevenueDownload_AsGuest_RedirectsToAccessDeniedPath()
    {
        // Arrange
        var req = new HttpRequestMessage(HttpMethod.Get, "/admin/reports/revenue/download?format=csv");
        req.Headers.Add(HeaderTestAuthHandler.RoleHeader, UserRoles.Guest);

        // Act
        var response = await _client.SendAsync(req);

        // Assert (Cookie auth AccessDeniedPath is "/" in Program.cs)
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/", response.Headers.Location?.ToString());
    }

    [Fact]
    public async Task GetAdminRevenueDownload_AsAdmin_ReturnsCsvFile()
    {
        // Arrange
        var req = new HttpRequestMessage(HttpMethod.Get, "/admin/reports/revenue/download?format=csv");
        req.Headers.Add(HeaderTestAuthHandler.RoleHeader, UserRoles.Admin);

        // Act
        var response = await _client.SendAsync(req);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/csv", response.Content.Headers.ContentType?.MediaType);
        var csv = await response.Content.ReadAsStringAsync();
        Assert.Contains("Room Type", csv);
    }

    [Fact]
    public async Task PostLogout_RedirectsToLogin()
    {
        // Act
        var response = await _client.PostAsync("/auth/logout", null);

        // Assert
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/login", response.Headers.Location?.ToString());
    }
}

