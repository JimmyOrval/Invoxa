using Application.Abstractions;
using Application.Behaviors;
using FluentValidation;
using Hangfire;
using Hangfire.PostgreSql;
using Infrastructure.Jobs;
using Infrastructure.Persistence;
using Infrastructure.Repositories;
using Infrastructure.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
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
        services.AddHangfireServer();

        services.AddScoped<IExtractionJobScheduler, HangfireExtractionJobScheduler>();
        services.AddScoped<IExtractionJob, LoggingExtractionJob>();

        return services;
    }
}