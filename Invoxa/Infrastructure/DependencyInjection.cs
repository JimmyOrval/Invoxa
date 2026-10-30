using Application.Abstractions;
using Application.Behaviors;
using FluentValidation;
using Hangfire;
using Hangfire.PostgreSql;
using Infrastructure.Ai;
using Infrastructure.Auth;
using Infrastructure.Jobs;
using Infrastructure.Persistence;
using Infrastructure.Queries;
using Infrastructure.Repositories;
using Infrastructure.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Minio;

namespace Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration config)
    {
        var connectionString = config.GetConnectionString("Postgres")
                               ?? throw new InvalidOperationException("Missing connection string 'Postgres'.");

        services.AddDbContext<InvoxaDbContext>(o =>
            o.UseNpgsql(connectionString).UseSnakeCaseNamingConvention());

        services.AddScoped<IDocumentRepository, DocumentRepository>();

        services.Configure<MinioOptions>(config.GetSection(MinioOptions.SectionName));
        services.AddSingleton<IMinioClient>(sp =>
        {
            var o = config.GetSection(MinioOptions.SectionName).Get<MinioOptions>() ?? new MinioOptions();
            return new MinioClient()
                .WithEndpoint(o.Endpoint)
                .WithCredentials(o.AccessKey, o.SecretKey)
                .WithSSL(o.UseSsl)
                .Build();
        });
        services.AddScoped<IDocumentStorage, MinioDocumentStorage>();

        services.AddHangfire(c => c
            .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
            .UseSimpleAssemblyNameTypeSerializer()
            .UseRecommendedSerializerSettings()
            .UsePostgreSqlStorage(o => o.UseNpgsqlConnection(connectionString)));

        services.AddOptions<GeminiOptions>()
            .Bind(config.GetSection(GeminiOptions.SectionName))
            .Validate(o => !string.IsNullOrWhiteSpace(o.ApiKey) && !string.IsNullOrWhiteSpace(o.Model),
                "Gemini:ApiKey and Gemini:Model must be configured.")
            .ValidateOnStart();            // missing config fails loudly at startup, not silently at 2 a.m.

        services.AddHttpClient<IDocumentExtractor, GeminiDocumentExtractor>((sp, client) =>
        {
            var o = sp.GetRequiredService<IOptions<GeminiOptions>>().Value;
            client.BaseAddress = new Uri(o.BaseUrl);
            // vision calls can be slow
            client.Timeout = TimeSpan.FromSeconds(120);
            // header, so it never lands in logged URLs
            client.DefaultRequestHeaders.Add("x-goog-api-key", o.ApiKey);
        });
        
        services.AddHttpClient<IDiscrepancyExplainer, GeminiDiscrepancyExplainer>((sp, client) =>
        {
            var o = sp.GetRequiredService<IOptions<GeminiOptions>>().Value;
            client.BaseAddress = new Uri(o.BaseUrl);
            client.Timeout = TimeSpan.FromSeconds(30); // a user is waiting on this request
            client.DefaultRequestHeaders.Add("x-goog-api-key", o.ApiKey);
        });

        services.AddScoped<IVendorRepository, VendorRepository>();
        services.AddScoped<IExtractionJobScheduler, HangfireExtractionJobScheduler>();
        // replaces LoggingExtractionJob
        services.AddScoped<IExtractionJob, ExtractionJob>();
        // one AI call at a time: paces free-tier quota
        services.AddHangfireServer(o => o.WorkerCount = 1);
        
        services.AddScoped<IDocumentQueries, DocumentQueries>();
        services.AddScoped<IReconciliationQueries, ReconciliationQueries>();
        services.AddScoped<IAuditLogQueries, AuditLogQueries>();
        services.AddScoped<IReportQueries, ReportQueries>();
        services.AddScoped<IVendorQueries, VendorQueries>();
        services.AddScoped<IDiscrepancyRepository, DiscrepancyRepository>();
        
        services.AddScoped<IAppUserRepository, AppUserRepository>();
        services.AddHostedService<AdminBootstrapper>();
        services.AddScoped<IAppUserQueries, AppUserQueries>();
        services.AddScoped<IAuditLogWriter, AuditLogWriter>();
        
        services.AddScoped<IReconciliationRepository, ReconciliationRepository>();
        services.AddScoped<IReconciliationJobScheduler, HangfireReconciliationJobScheduler>();
        services.AddScoped<IReconciliationJob, ReconciliationJob>();
        
        services.AddScoped<ILinkDecisionRepository, LinkDecisionRepository>();

        return services;
    }
}