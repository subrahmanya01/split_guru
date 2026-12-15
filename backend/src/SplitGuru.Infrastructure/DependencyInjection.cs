using Microsoft.Azure.Cosmos;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SplitGuru.Application.Interfaces;
using SplitGuru.Application.Services;
using SplitGuru.Domain.Services;
using SplitGuru.Infrastructure.Configuration;
using SplitGuru.Infrastructure.Cosmos;
using SplitGuru.Infrastructure.InMemory;
using SplitGuru.Infrastructure.Security;

namespace SplitGuru.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddSplitGuruServices(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<CosmosDbOptions>(configuration.GetSection(CosmosDbOptions.SectionName));
        services.Configure<JwtOptions>(configuration.GetSection(JwtOptions.SectionName));

        // Pure domain engines
        services.AddSingleton<SplitCalculator>();
        services.AddSingleton<BalanceEngine>();

        // Security services
        services.AddSingleton<IPasswordHasherService, AspNetPasswordHasherService>();
        services.AddSingleton<ITokenService, JwtTokenService>();

        // Persistence provider selection: Cosmos DB vs In-Memory Cosmos-compatible store
        var cosmosOptions = configuration.GetSection(CosmosDbOptions.SectionName).Get<CosmosDbOptions>() ?? new CosmosDbOptions();
        var useCosmos = string.Equals(cosmosOptions.Provider, "Cosmos", StringComparison.OrdinalIgnoreCase) &&
                        (!string.IsNullOrWhiteSpace(cosmosOptions.ConnectionString) ||
                         (!string.IsNullOrWhiteSpace(cosmosOptions.AccountEndpoint) && !string.IsNullOrWhiteSpace(cosmosOptions.AccountKey)));

        if (useCosmos)
        {
            services.AddSingleton(sp =>
            {
                var clientOptions = new CosmosClientOptions
                {
                    ApplicationName = "SplitGuru.Api"
                };

                return !string.IsNullOrWhiteSpace(cosmosOptions.ConnectionString)
                    ? new CosmosClient(cosmosOptions.ConnectionString, clientOptions)
                    : new CosmosClient(cosmosOptions.AccountEndpoint, cosmosOptions.AccountKey, clientOptions);
            });

            services.AddSingleton(sp => new CosmosDbInitializer(sp.GetRequiredService<CosmosClient>(), cosmosOptions.DatabaseName));
            services.AddSingleton<IUserRepository>(sp => new CosmosUserRepository(sp.GetRequiredService<CosmosClient>(), cosmosOptions.DatabaseName));
            services.AddSingleton<IFriendshipRepository>(sp => new CosmosFriendshipRepository(sp.GetRequiredService<CosmosClient>(), cosmosOptions.DatabaseName));
            services.AddSingleton<IGroupRepository>(sp => new CosmosGroupRepository(sp.GetRequiredService<CosmosClient>(), cosmosOptions.DatabaseName));
            services.AddSingleton<IExpenseRepository>(sp => new CosmosExpenseRepository(sp.GetRequiredService<CosmosClient>(), cosmosOptions.DatabaseName));
            services.AddSingleton<ISettlementRepository>(sp => new CosmosSettlementRepository(sp.GetRequiredService<CosmosClient>(), cosmosOptions.DatabaseName));
            services.AddSingleton<IIdempotencyRepository>(sp => new CosmosIdempotencyRepository(sp.GetRequiredService<CosmosClient>(), cosmosOptions.DatabaseName));
            services.AddSingleton<IAuditRepository>(sp => new CosmosAuditRepository(sp.GetRequiredService<CosmosClient>(), cosmosOptions.DatabaseName));
            services.AddSingleton<IUserBalanceViewRepository>(sp => new CosmosUserBalanceViewRepository(sp.GetRequiredService<CosmosClient>(), cosmosOptions.DatabaseName));
        }
        else
        {
            services.AddSingleton<InMemoryCosmosStore>();
            services.AddSingleton<IUserRepository, InMemoryUserRepository>();
            services.AddSingleton<IFriendshipRepository, InMemoryFriendshipRepository>();
            services.AddSingleton<IGroupRepository, InMemoryGroupRepository>();
            services.AddSingleton<IExpenseRepository, InMemoryExpenseRepository>();
            services.AddSingleton<ISettlementRepository, InMemorySettlementRepository>();
            services.AddSingleton<IIdempotencyRepository, InMemoryIdempotencyRepository>();
            services.AddSingleton<IAuditRepository, InMemoryAuditRepository>();
            services.AddSingleton<IUserBalanceViewRepository, InMemoryUserBalanceViewRepository>();
        }

        // Application services
        services.AddScoped<AuthService>();
        services.AddScoped<FriendService>();
        services.AddScoped<GroupService>();
        services.AddScoped<BalanceProjectionService>();
        services.AddScoped<ExpenseService>();
        services.AddScoped<SettlementService>();
        services.AddScoped<BalanceQueryService>();
        services.AddScoped<ReportAndDashboardService>();
        services.AddScoped<AdminService>();

        return services;
    }
}
