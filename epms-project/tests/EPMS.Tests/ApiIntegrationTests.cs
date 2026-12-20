using System.Net;
using System.Security.Claims;
using System.Text.Encodings.Web;
using EPMS.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Xunit;

namespace EPMS.Tests;

public sealed class EpmsWebFactory : WebApplicationFactory<Program>
{
    private readonly string _dbName = "epms-int-" + Guid.NewGuid();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureAppConfiguration((_, cfg) =>
        {
            cfg.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Epms:AutoCreateDatabase"] = "false",
                ["Epms:OpenApiEnabled"] = "true"
            });
        });

        builder.ConfigureServices(services =>
        {
            services.RemoveAll(typeof(DbContextOptions<EpmsDbContext>));
            services.AddDbContext<EpmsDbContext>(o => o
                .UseInMemoryDatabase(_dbName)
                .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning)));
        });
    }
}

public sealed class ApiIntegrationTests : IClassFixture<EpmsWebFactory>
{
    private readonly EpmsWebFactory _factory;

    public ApiIntegrationTests(EpmsWebFactory factory) => _factory = factory;

    [Fact]
    public async Task HealthEndpoint_ReturnsOk()
    {
        using var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var resp = await client.GetAsync("/health");
        Assert.True(resp.StatusCode == HttpStatusCode.OK || resp.StatusCode == HttpStatusCode.ServiceUnavailable);
    }

    [Fact]
    public async Task UnauthenticatedProtectedApi_ReturnsRedirectOrUnauthorized()
    {
        using var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var resp = await client.GetAsync("/api/v1/dashboards/executive/summary");
        Assert.True(resp.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Redirect);
    }

    [Fact]
    public async Task AuthenticatedAdmin_CanReadExecutiveSummaryAndRiskMatrix()
    {
        using var authedFactory = _factory.WithWebHostBuilder(b =>
        {
            b.ConfigureServices(services =>
            {
                services.AddAuthentication("Test")
                    .AddScheme<AuthenticationSchemeOptions, TestAdminAuthHandler>("Test", _ => { });
            });
        });
        using var client = authedFactory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var summary = await client.GetAsync("/api/v1/dashboards/executive/summary");
        Assert.Equal(HttpStatusCode.OK, summary.StatusCode);

        var riskMatrix = await client.GetAsync("/api/v1/risks/matrix");
        Assert.Equal(HttpStatusCode.OK, riskMatrix.StatusCode);
    }
}

internal sealed class TestAdminAuthHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, "test-admin"),
            new Claim(ClaimTypes.Name, "admin@epss.local"),
            new Claim(ClaimTypes.Role, "SystemAdmin")
        };
        var identity = new ClaimsIdentity(claims, "Test");
        var ticket = new AuthenticationTicket(new ClaimsPrincipal(identity), "Test");
        return Task.FromResult(AuthenticateResult.Success(ticket));
    }
}
