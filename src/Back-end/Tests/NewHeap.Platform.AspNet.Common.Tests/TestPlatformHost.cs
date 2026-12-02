using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NewHeap.Platform.AspNet.Common.Authentication;
using NewHeap.Platform.AspNet.Common.DAL;
using NewHeap.Platform.AspNet.Common.DAL.Entities;
using NewHeap.Platform.AspNet.Common.Extensions;
using NewHeap.Platform.AspNet.Common.Models.Mutate;
using NewHeap.Platform.AspNet.Common.Models.Options;
using NewHeap.Platform.AspNet.Common.Services;

namespace NewHeap.Platform.AspNet.Common.Tests;

/// <summary>
/// The platform registration of a test host composed as a consumer composes it, without a database:
/// requests that reach no stored data run against it.
/// </summary>
internal static class TestPlatformHost
{
    public const string Issuer = "https://platform-host.example.test";
    public const string Key = "platform-host-tests-signing-key-of-sufficient-length";

    public static Dictionary<string, string?> Settings()
    {
        return new Dictionary<string, string?>
        {
            [$"{NewHeapAspNetCommonOptions.DefaultSettingsPrefix}:Authorization:JWT:Token:Issuer"] = Issuer,
            [$"{NewHeapAspNetCommonOptions.DefaultSettingsPrefix}:Authorization:JWT:Token:ValidAudience"] = Issuer,
            [NhJwtSigningKey.ConfigurationKey] = Key
        };
    }

    public static IServiceCollection AddTestPlatform(this IServiceCollection services, NewHeapAspNetCommonOptionsBuilder options)
    {
        services
            .AddNewHeapPlatformAspNetCommon<
                NhUser,
                NhUserRole,
                NhDivision,
                NhDivisionUser,
                NhDivisionRole,
                NhDivisionUserRole,
                NhDivisionRoleClaim,
                NhLog,
                NhLogMessageArgument,
                NhLogFile,
                NhLogMessageTranslated,
                NhDbLogService,
                TestPlatformDbContext,
                NhUserManager,
                NhDivisionService,
                NhDivisionMutateModel,
                NhDivisionUserService,
                NhDivisionUserMutateModel>(options.Build())
            .WithIdentity();

        // The test hosts store no users; the session check is not under test.
        services.AddScoped<INhAuthenticationSessionValidator, AcceptingSessionValidator>();
        return services;
    }

    private sealed class AcceptingSessionValidator : INhAuthenticationSessionValidator
    {
        public Task<bool> ValidateAsync(ClaimsPrincipal principal, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(true);
        }
    }
}

internal sealed class TestPlatformDbContext(DbContextOptions<TestPlatformDbContext> options)
    : NhIdentityDbContext(options);
