using AwesomeAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NewHeap.Platform.AspNet.Common.DAL;
using NewHeap.Platform.AspNet.Common.DAL.Entities;
using NewHeap.Platform.AspNet.Common.Models.Options;
using NewHeap.Platform.AspNet.Common.Services;
using NewHeap.Platform.AspNet.Common.Services.BackgroundOperations;
using NewHeap.Platform.Common.Models;
using NewHeap.Platform.Tests.Relational;
using Xunit;

namespace NewHeap.Platform.AspNet.Common.Tests;

public sealed class NhBackgroundOperationDbLogProviderTests
{
    [Theory]
    [InlineData(RelationalTestProvider.SqlServer)]
    [InlineData(RelationalTestProvider.PostgreSql)]
    public async Task Exceptions_are_queryable_by_operation_and_attempt_and_do_not_change_outcomes(
        RelationalTestProvider provider)
    {
        await using var host = await BackgroundOperationProviderHost.CreateAsync(
            provider,
            operations => operations.Add<Request, Handler>("db-log-failure", operation => operation.WithRetry(0)),
            services =>
            {
                services.AddLocalization();
                services.AddHttpContextAccessor();
                services.AddSingleton<LogWriteState>();
                services.AddScoped<IRepository<NhLog>>(sp => new Repository<NhLog>(
                    sp.GetRequiredService<BackgroundOperationProviderDbContext>(), sp));
                services.AddScoped<INhDbLogService, TestDbLogService>();
                services.AddTransient<Handler>();
            });
        var owner = await host.CreateUserAsync();
        var divisionId = Guid.NewGuid();
        var otherDivisionId = Guid.NewGuid();
        await using (var scope = host.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<BackgroundOperationProviderDbContext>();
            db.Divisions.AddRange(
                new NhDivision { Id = divisionId, Name = "Operation division" },
                new NhDivision { Id = otherDivisionId, Name = "HTTP division" });
            await db.SaveChangesAsync();
        }

        // An ambient web request must not supply the division of a background diagnostic.
        var http = host.Services.GetRequiredService<IHttpContextAccessor>();
        http.HttpContext = new DefaultHttpContext();
        http.HttpContext.Request.Headers[Constants.HttpHeaderKeys.ActiveDivisionId] = otherDivisionId.ToString();
        var logger = new CapturingLogger<NhBackgroundOperationRunner>();
        try
        {
            foreach (var division in new Guid?[] { divisionId, null })
            {
                Guid operationId;
                await using (var scope = host.Services.CreateAsyncScope())
                {
                    var result = await scope.ServiceProvider.GetRequiredService<NhBackgroundOperationService>()
                        .EnqueueAsync(new Request(), new NhBackgroundOperationEnqueueOptions
                        {
                            OwnerUserId = owner,
                            DivisionId = division
                        });
                    result.Success.Should().BeTrue();
                    operationId = result.Data!.Id;
                }

                var generation = await host.DispatchAsync(operationId);
                await host.CreateRunner(logger).RunAsync(operationId, generation);
                var operation = await host.ReadOperationAsync(operationId);
                operation.Status.Should().Be(NhBackgroundOperationStatus.Failed);
                var attempt = operation.Attempts.Should().ContainSingle().Subject;

                await using (var scope = host.Services.CreateAsyncScope())
                {
                    var db = scope.ServiceProvider.GetRequiredService<BackgroundOperationProviderDbContext>();
                    var log = await db.Logs.AsNoTracking().SingleAsync(item =>
                        item.ObjectType == nameof(NhBackgroundOperation)
                        && item.ObjectId == operationId.ToString()
                        && item.Tag == attempt.Id.ToString());
                    log.Type.Should().Be(LogType.Error);
                    log.Source.Should().Be(LogSource.Internal);
                    log.DivisionId.Should().Be(division);
                    log.UserId.Should().Be(owner);
                    log.ObjectTypeFull.Should().Be(typeof(NhBackgroundOperation).FullName);
                    log.Message.Should().Contain(nameof(InvalidOperationException))
                        .And.Contain("The archive failed.")
                        .And.Contain(nameof(IOException))
                        .And.Contain("The connection was closed.")
                        .And.Contain(nameof(Handler.ExecuteAsync))
                        .And.Contain(attempt.DiagnosticCorrelationId!);
                    operation.FailureMessageKey.Should().Be("background-operation.failed");
                    operation.Events.Should().NotContain(item => item.MessageKey != null && item.MessageKey.Contains("archive"));
                    (await db.Divisions.AnyAsync(item => item.Name == "Unsaved handler change")).Should().BeFalse();

                    var operations = scope.ServiceProvider.GetRequiredService<NhBackgroundOperationService>();
                    var detail = await operations.GetAsync(operationId, owner);
                    detail!.FailureDetails.Should().Be(log.Message);
                    (await operations.GetAsync(operationId, Guid.NewGuid())).Should().BeNull();
                    var adminDetail = await ((INhBackgroundOperationAdministrationService)operations)
                        .GetAsync(operationId, division);
                    adminDetail!.FailureDetails.Should().Be(log.Message);

                    // The C# service carries diagnostics; both supported HTTP serializers omit them.
                    System.Text.Json.JsonSerializer.Serialize(detail).Should().NotContain("FailureDetails")
                        .And.NotContain("The archive failed.");
                    Newtonsoft.Json.JsonConvert.SerializeObject(adminDetail).Should().NotContain("FailureDetails")
                        .And.NotContain("The archive failed.");
                    // A consumer explicitly selects the field for its authorized endpoint.
                    System.Text.Json.JsonSerializer.Serialize(new { detail.FailureDetails })
                        .Should().Contain("The archive failed.");

                    var logService = scope.ServiceProvider.GetRequiredService<INhDbLogService>();
                    (await logService.GetLatestMessageAsync(nameof(NhBackgroundOperation),
                        operationId.ToString(), otherDivisionId, attempt.Id.ToString())).Should().BeNull();
                    (await logService.GetLatestMessageAsync(nameof(NhBackgroundOperation),
                        operationId.ToString(), division, Guid.NewGuid().ToString())).Should().BeNull();

                    var retried = await operations.RetryAsync(operationId, owner);
                    retried.Success.Should().BeTrue();
                    retried.Data!.FailureDetails.Should().BeNull();
                }

                generation = await host.DispatchAsync(operationId);
                await host.CreateRunner(logger).RunAsync(operationId, generation);
                (await host.ReadOperationAsync(operationId)).Status.Should().Be(NhBackgroundOperationStatus.Succeeded);
                await using var verification = host.Services.CreateAsyncScope();
                var logs = verification.ServiceProvider.GetRequiredService<BackgroundOperationProviderDbContext>().Logs;
                (await logs.CountAsync(item => item.ObjectId == operationId.ToString())).Should().Be(1);
                (await verification.ServiceProvider.GetRequiredService<NhBackgroundOperationService>()
                    .GetAsync(operationId, owner))!.FailureDetails.Should().BeNull();
            }

            // Expected failures and cancellation never become exception diagnostics.
            foreach (var mode in new[] { "expected", "cancel" })
            {
                var operationId = await host.EnqueueAsync(new Request(mode), owner);
                var generation = await host.DispatchAsync(operationId);
                await host.CreateRunner(logger).RunAsync(operationId, generation);
                await using var verification = host.Services.CreateAsyncScope();
                (await verification.ServiceProvider.GetRequiredService<BackgroundOperationProviderDbContext>()
                    .Logs.AnyAsync(item => item.ObjectId == operationId.ToString())).Should().BeFalse();
            }

            // A failed diagnostic write must not replace the handler error or leave its attempt running.
            host.Services.GetRequiredService<LogWriteState>().Fail = true;
            var failedId = await host.EnqueueAsync(new Request(), owner);
            await host.CreateRunner(logger).RunAsync(failedId, await host.DispatchAsync(failedId));
            var failed = await host.ReadOperationAsync(failedId);
            failed.Status.Should().Be(NhBackgroundOperationStatus.Failed);
            failed.FailureCode.Should().Be("handler-failed");
            logger.At(LogLevel.Error).Should().Contain(entry =>
                entry.Exception is DbUpdateException && entry.Message.Contains("Could not persist the diagnostic"));
            await using var missingLogScope = host.Services.CreateAsyncScope();
            (await missingLogScope.ServiceProvider.GetRequiredService<NhBackgroundOperationService>()
                .GetAsync(failedId, owner))!.FailureDetails.Should().BeNull();
        }
        finally
        {
            http.HttpContext = null;
        }
    }

    private sealed record Request(string Mode = "throw");

    private sealed class Handler(BackgroundOperationProviderDbContext db) : INhBackgroundOperationHandler<Request>
    {
        public async Task<TaskResult> ExecuteAsync(
            Request request, INhBackgroundOperationContext context, CancellationToken cancellationToken)
        {
            if (request.Mode == "expected")
            {
                return TaskResult.Failed("expected", "sample.expected");
            }
            if (request.Mode == "cancel")
            {
                throw new OperationCanceledException(cancellationToken);
            }
            if (context.AttemptNumber > 1)
            {
                return TaskResult.Succeeded();
            }

            await Task.Yield();
            db.Divisions.Add(new NhDivision { Name = "Unsaved handler change" });
            try
            {
                throw new IOException("The connection was closed.");
            }
            catch (IOException exception)
            {
                throw new InvalidOperationException("The archive failed.", exception);
            }
        }
    }

    private sealed class LogWriteState
    {
        public bool Fail { get; set; }
    }

    private sealed class TestDbLogService(
        IOptions<DbLogServiceSettings> logSettings,
        IRepository<NhLog> repository,
        IHttpContextAccessor http,
        IStringLocalizer<NhDbLogService> localizer,
        IOptions<NewHeapAspNetCommonSettings> settings,
        ILogger<NhDbLogService> logger,
        LogWriteState state) : NhDbLogService(logSettings, repository, http, localizer, settings, logger)
    {
        public override Task SaveChanges(DbContext targetDbContext, CancellationToken cancellationToken = default)
        {
            if (state.Fail)
            {
                throw new DbUpdateException("The database refused the diagnostic write.");
            }

            return base.SaveChanges(targetDbContext, cancellationToken);
        }
    }
}
