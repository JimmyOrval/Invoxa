using System.Text.Json.Serialization;
using Application;
using Hangfire;
using Hangfire.Dashboard;
using Infrastructure;
using Microsoft.OpenApi.Models;
using Presentation.Auth;
using Presentation.Middleware;

var builder = WebApplication.CreateBuilder(args);


const string FrontendCorsPolicy = "Frontend";

var allowedOrigins = builder.Configuration
    .GetSection("Cors:AllowedOrigins")
    .Get<string[]>() ?? [];

builder.Services.AddCors(options =>
{
    options.AddPolicy(FrontendCorsPolicy, policy =>
    {
        policy
            .SetIsOriginAllowed(origin =>
            {
                if (Uri.TryCreate(origin, UriKind.Absolute, out var uri))
                {
                    // Allow localhost during development
                    if (uri.IsLoopback)
                        return true;

                    // Allow Cloudflare Tunnels
                    if (uri.Scheme == Uri.UriSchemeHttps &&
                        uri.Host.EndsWith(
                            ".trycloudflare.com",
                            StringComparison.OrdinalIgnoreCase))
                        return true;
                }

                // Allow explicitly configured origins
                return allowedOrigins.Contains(
                    origin,
                    StringComparer.OrdinalIgnoreCase);
            })
            .AllowAnyHeader()
            .AllowAnyMethod();
    });
});


builder.Services.AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(o =>
{
    o.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        Description = "Paste the Firebase ID token (without the 'Bearer ' prefix)."
    });
    o.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
            },
            Array.Empty<string>()
        }
    });
});
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();

builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddApplication();
builder.Services.AddInvoxaAuthentication(builder.Configuration);

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseExceptionHandler();

app.UseCors(FrontendCorsPolicy);

app.UseAuthentication();
app.UseAuthorization();


// Hangfire's default filter allows local requests only. Kept deliberately: a browser cannot
// send a bearer header to the dashboard, so a JWT-based guard would not work here.
app.UseHangfireDashboard("/hangfire");

app.MapControllers();

app.MapGet("/", () => Results.Redirect("/swagger/index.html")).AllowAnonymous();

app.Run();

public partial class Program;