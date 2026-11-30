using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Microsoft.Extensions.DependencyInjection;
using NewHeap.Platform.AI.Chat.Persistence;
using Npgsql.EntityFrameworkCore.PostgreSQL.Migrations;

namespace NewHeap.Platform.AI.Chat;

/// <summary>
/// Registers PostgreSQL storage for the assistant.
/// </summary>
public static class NhAssistantPostgreSqlBuilderExtensions
{
    public const string ProviderName = "postgresql";

    /// <summary>
    /// Stores conversations, approvals and durable ledgers in PostgreSQL.
    /// </summary>
    public static NhAssistantBuilder UsePostgreSql(
        this NhAssistantBuilder builder,
        string connectionString,
        Action<NhAssistantDbContextOptions>? configure = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        return builder.UsePostgreSql(_ => connectionString, configure);
    }

    /// <summary>
    /// Stores conversations, approvals and durable ledgers in PostgreSQL with a connection string
    /// resolved from the application services, for example from configuration.
    /// </summary>
    public static NhAssistantBuilder UsePostgreSql(
        this NhAssistantBuilder builder,
        Func<IServiceProvider, string> connectionStringFactory,
        Action<NhAssistantDbContextOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(connectionStringFactory);
        return builder.UseStorage(NhAssistantPostgreSqlStorage.CreateRegistration(
            connectionStringFactory,
            configure));
    }
}

internal static class NhAssistantPostgreSqlStorage
{
    public static NhAssistantStorageRegistration CreateRegistration(
        Func<IServiceProvider, string> connectionStringFactory,
        Action<NhAssistantDbContextOptions>? configure)
    {
        var options = new NhAssistantDbContextOptions();
        configure?.Invoke(options);
        NhAssistantStorage.ValidateSchema(options.Schema);
        return new NhAssistantStorageRegistration(
            NhAssistantPostgreSqlBuilderExtensions.ProviderName,
            options,
            (services, builder) =>
            {
                builder.ReplaceService<IMigrationsSqlGenerator, NhAssistantPostgreSqlMigrationsSqlGenerator>();
                builder.UseNpgsql(connectionStringFactory(services), postgreSql =>
                {
                    postgreSql.MigrationsAssembly(typeof(NhAssistantPostgreSqlStorage).Assembly.FullName);
                    postgreSql.MigrationsHistoryTable("__EFMigrationsHistory", options.Schema);
                });
            },
            new NhAssistantPostgreSqlTransactionLocks());
    }
}

internal sealed class NhAssistantPostgreSqlMigrationsSqlGenerator(
    MigrationsSqlGeneratorDependencies dependencies,
    IServiceProvider services)
    : IMigrationsSqlGenerator
{
    // Let DI resolve the installed provider's constructor, which differs between Npgsql 10 and 11.
    private readonly IMigrationsSqlGenerator _generator = ActivatorUtilities.CreateInstance<NpgsqlMigrationsSqlGenerator>(services);

    public IReadOnlyList<MigrationCommand> Generate(
        IReadOnlyList<MigrationOperation> operations,
        IModel? model = null,
        MigrationsSqlGenerationOptions options = MigrationsSqlGenerationOptions.Default)
    {
        // Checked-in migrations target the default schema; route them without rewriting history.
        var schema = NhAssistantMigrationSchema.GetConfiguredSchema(dependencies.CurrentContext.Context);
        NhAssistantMigrationSchema.Apply(operations, schema);
        NhAssistantMigrationSchema.ApplyToSql(operations, dependencies.SqlGenerationHelper.DelimitIdentifier(schema));
        return _generator.Generate(operations, model, options);
    }
}

/// <summary>
/// The context the EF tools create to add migrations and to write scripts. It generates SQL as a host
/// does, with the schema routing of <see cref="NhAssistantPostgreSqlMigrationsSqlGenerator"/>, so a script
/// carries no schema placeholder; <c>-- --schema &lt;name&gt;</c> writes a script for another schema
/// (<see cref="NhAssistantStorage.DesignTimeOptions"/>).
/// </summary>
internal sealed class NhAssistantPostgreSqlDesignTimeDbContextFactory :
    IDesignTimeDbContextFactory<NhAssistantDbContext>
{
    public NhAssistantDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("NH_ASSISTANT_POSTGRESQL_CONNECTION")
            ?? "Host=localhost;Database=nh_assistant;Username=postgres;Password=postgres";
        var storageOptions = NhAssistantStorage.DesignTimeOptions(args);
        var options = new DbContextOptionsBuilder<NhAssistantDbContext>()
            .ReplaceService<IMigrationsSqlGenerator, NhAssistantPostgreSqlMigrationsSqlGenerator>()
            .UseNpgsql(connectionString, postgreSql =>
            {
                postgreSql.MigrationsAssembly(typeof(NhAssistantPostgreSqlDesignTimeDbContextFactory).Assembly.FullName);
                postgreSql.MigrationsHistoryTable("__EFMigrationsHistory", storageOptions.Schema);
            })
            .Options;
        return new NhAssistantDbContext(options, storageOptions);
    }
}
