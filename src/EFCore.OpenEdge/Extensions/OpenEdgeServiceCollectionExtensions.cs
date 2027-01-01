using EntityFrameworkCore.OpenEdge.Diagnostics.Internal;
using EntityFrameworkCore.OpenEdge.Infrastructure.Internal;
using EntityFrameworkCore.OpenEdge.Metadata.Conventions.Internal;
using EntityFrameworkCore.OpenEdge.Migrations.Internal;
using EntityFrameworkCore.OpenEdge.Query.ExpressionTranslators.Internal;
using EntityFrameworkCore.OpenEdge.Query.ExpressionVisitors.Internal;
using EntityFrameworkCore.OpenEdge.Query.Internal;
using EntityFrameworkCore.OpenEdge.Query.Sql.Internal;
using EntityFrameworkCore.OpenEdge.Storage;
using EntityFrameworkCore.OpenEdge.Storage.Internal;
using EntityFrameworkCore.OpenEdge.Storage.Internal.Mapping;
using EntityFrameworkCore.OpenEdge.Update;
using EntityFrameworkCore.OpenEdge.Update.Internal;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Conventions.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.EntityFrameworkCore.Update;
using Microsoft.Extensions.DependencyInjection;

namespace EntityFrameworkCore.OpenEdge.Extensions
{
    /// <summary>Registers the services used by the OpenEdge EF Core provider.</summary>
    public static class OpenEdgeServiceCollectionExtensions
    {
        /// <summary>Adds the OpenEdge services with the lifetimes defined by EF Core.</summary>
        public static IServiceCollection AddEntityFrameworkOpenEdge(this IServiceCollection serviceCollection)
        {
            new EntityFrameworkRelationalServicesBuilder(serviceCollection)
                .TryAdd<LoggingDefinitions, OpenEdgeLoggingDefinitions>()
                .TryAdd<IDatabaseProvider, DatabaseProvider<OpenEdgeOptionsExtension>>()
                .TryAdd<IDatabase, OpenEdgeDatabase>()
                .TryAdd<IRelationalTypeMappingSource, OpenEdgeTypeMappingSource>()
                .TryAdd<ISqlGenerationHelper, OpenEdgeSqlGenerationHelper>()
                .TryAdd<IRelationalCommandBuilderFactory, OpenEdgeRelationalCommandBuilderFactory>()
                .TryAdd<IProviderConventionSetBuilder, OpenEdgeRelationalConventionSetBuilder>()
                .TryAdd<IModelCustomizer, OpenEdgeModelCustomizer>()
                .TryAdd<IModelValidator, OpenEdgeModelValidator>()
                .TryAdd<IModelCacheKeyFactory, OpenEdgeModelCacheKeyFactory>()
                .TryAdd<IUpdateSqlGenerator, OpenEdgeUpdateSqlGenerator>()
                .TryAdd<IModificationCommandFactory, OpenEdgeModificationCommandFactory>()
                .TryAdd<IModificationCommandBatchFactory, OpenEdgeModificationCommandBatchFactory>()
                .TryAdd<IRelationalConnection>(p => p.GetRequiredService<IOpenEdgeRelationalConnection>())
                .TryAdd<IRelationalDatabaseCreator, OpenEdgeDatabaseCreator>()
                .TryAdd<IRelationalTransactionFactory, OpenEdgeTransactionFactory>()
                .TryAdd<IMigrationsSqlGenerator, OpenEdgeMigrationsSqlGenerator>()
                .TryAdd<IRelationalAnnotationProvider, OpenEdgeRelationalAnnotationProvider>()
                .TryAdd<IMigrationsAnnotationProvider, OpenEdgeMigrationsAnnotationProvider>()
                .TryAdd<IInterceptor, OpenEdgeMigrationCommentInterceptor>()
                .TryAdd<IHistoryRepository, OpenEdgeHistoryRepository>()

                .TryAdd<IQueryCompilationContextFactory, OpenEdgeQueryCompilationContextFactory>()
                .TryAdd<IQueryableMethodTranslatingExpressionVisitorFactory, OpenEdgeQueryableMethodTranslatingExpressionVisitorFactory>()
                .TryAdd<IRelationalParameterBasedSqlProcessorFactory, OpenEdgeParameterBasedSqlProcessorFactory>()
                .TryAdd<IRelationalSqlTranslatingExpressionVisitorFactory, OpenEdgeSqlTranslatingExpressionVisitorFactory>()
                .TryAdd<IQuerySqlGeneratorFactory, OpenEdgeSqlGeneratorFactory>()

                .TryAdd<IMethodCallTranslatorProvider, OpenEdgeMethodCallTranslatorProvider>()
                .TryAdd<IMemberTranslatorProvider, OpenEdgeMemberTranslatorProvider>()
                
                .TryAddProviderSpecificServices(b => b
                    .TryAddScoped<IOpenEdgeRelationalConnection, OpenEdgeRelationalConnection>()
                )
                .TryAddCoreServices();

            return serviceCollection;
        }
    }
}
