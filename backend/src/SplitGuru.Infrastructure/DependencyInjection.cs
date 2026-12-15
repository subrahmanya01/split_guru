using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SplitGuru.Application.Interfaces;
using SplitGuru.Application.Services;
using SplitGuru.Domain.Services;
using SplitGuru.Infrastructure.AI;
using SplitGuru.Infrastructure.Configuration;
using SplitGuru.Infrastructure.InMemory;
using SplitGuru.Infrastructure.Postgres;
using SplitGuru.Infrastructure.Security;

namespace SplitGuru.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddSplitGuruServices(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<DatabaseOptions>(configuration.GetSection(DatabaseOptions.SectionName));
        services.Configure<JwtOptions>(configuration.GetSection(JwtOptions.SectionName));
        services.Configure<AzureFoundryOptions>(configuration.GetSection(AzureFoundryOptions.SectionName));

        // Pure domain engines
        services.AddSingleton<SplitCalculator>();
        services.AddSingleton<BalanceEngine>();

        // Security services
        services.AddSingleton<IPasswordHasherService, AspNetPasswordHasherService>();
        services.AddSingleton<ITokenService, JwtTokenService>();

        // Resolve Neon PostgreSQL connection string from Database:ConnectionString, ConnectionStrings:DefaultConnection, or DATABASE_URL
        var dbOptions = configuration.GetSection(DatabaseOptions.SectionName).Get<DatabaseOptions>() ?? new DatabaseOptions();
        var rawConnString = !string.IsNullOrWhiteSpace(dbOptions.ConnectionString)
            ? dbOptions.ConnectionString
            : configuration.GetConnectionString("DefaultConnection")
              ?? Environment.GetEnvironmentVariable("DATABASE_URL");

        var useInMemory = string.Equals(dbOptions.Provider, "InMemory", StringComparison.OrdinalIgnoreCase);

        if (!useInMemory)
        {
            if (string.IsNullOrWhiteSpace(rawConnString))
            {
                throw new InvalidOperationException(
                    "PostgreSQL connection string is missing. Configure Database:ConnectionString, ConnectionStrings:DefaultConnection, or DATABASE_URL, or set Database:Provider to 'InMemory'.");
            }

            var normalizedConn = PostgresConnectionStringHelper.Normalize(rawConnString);

            services.AddDbContext<SplitGuruDbContext>(options =>
            {
                options.UseNpgsql(normalizedConn, npgsql =>
                {
                    npgsql.EnableRetryOnFailure(
                        maxRetryCount: 5,
                        maxRetryDelay: TimeSpan.FromSeconds(10),
                        errorCodesToAdd: null);
                });
            });

            services.AddScoped<PostgresDbInitializer>();
            services.AddScoped<IUserRepository, PostgresUserRepository>();
            services.AddScoped<IFriendshipRepository, PostgresFriendshipRepository>();
            services.AddScoped<IGroupRepository, PostgresGroupRepository>();
            services.AddScoped<IExpenseRepository, PostgresExpenseRepository>();
            services.AddScoped<ISettlementRepository, PostgresSettlementRepository>();
            services.AddScoped<IIdempotencyRepository, PostgresIdempotencyRepository>();
            services.AddScoped<IAuditRepository, PostgresAuditRepository>();
            services.AddScoped<IUserBalanceViewRepository, PostgresUserBalanceViewRepository>();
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
        services.AddScoped<IAiExpenseAssistantService, AzureFoundryExpenseAgentService>();

        return services;
    }
}
