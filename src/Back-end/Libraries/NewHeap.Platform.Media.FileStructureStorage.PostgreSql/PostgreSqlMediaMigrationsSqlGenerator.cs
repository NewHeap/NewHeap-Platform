using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Microsoft.Extensions.DependencyInjection;
using Npgsql.EntityFrameworkCore.PostgreSQL.Migrations;

namespace NewHeap.Media.FileStructureStorage.PostgreSql;

internal sealed class PostgreSqlMediaMigrationsSqlGenerator(
    MigrationsSqlGeneratorDependencies dependencies,
    IServiceProvider services) : IMigrationsSqlGenerator
{
    // Let DI resolve the installed provider's constructor, which differs between Npgsql 10 and 11.
    private readonly IMigrationsSqlGenerator _generator = ActivatorUtilities.CreateInstance<NpgsqlMigrationsSqlGenerator>(services);

    public IReadOnlyList<MigrationCommand> Generate(
        IReadOnlyList<MigrationOperation> operations,
        IModel? model = null,
        MigrationsSqlGenerationOptions options = MigrationsSqlGenerationOptions.Default)
    {
        var schema = FileStructureModelCacheKeyFactory.GetSchema(dependencies.CurrentContext.Context);

        FileStructureMigrationSchema.Route(operations, schema, "\"nhmedia\"", dependencies.SqlGenerationHelper);

        return _generator.Generate(operations, model, options);
    }
}
