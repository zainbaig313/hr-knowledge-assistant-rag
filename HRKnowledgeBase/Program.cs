using System.Text;
using System.Threading.RateLimiting;
using Hangfire;
using Hangfire.Storage.SQLite;
using HRKnowledgeBase.Authorization;
using HRKnowledgeBase.Data;
using HRKnowledgeBase.Logging;
using HRKnowledgeBase.Middleware;
using HRKnowledgeBase.Models.Entities;
using HRKnowledgeBase.Models.Enums;
using HRKnowledgeBase.Options;
using HRKnowledgeBase.Services.Authentication;
using HRKnowledgeBase.Services.Chat;
using HRKnowledgeBase.Services.Documents;
using HRKnowledgeBase.Services.Embeddings;
using HRKnowledgeBase.Services.Evaluation;
using HRKnowledgeBase.Services.Retrieval;
using HRKnowledgeBase.Storage;
using HRKnowledgeBase.Validators;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;

namespace HRKnowledgeBase;

public class Program
{
    public static async Task Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        // Write structured logs to Logs/hrkb-YYYY-MM-DD.log as well as console
        var logDirectory = Path.Combine(builder.Environment.ContentRootPath, "Logs");
        builder.Logging.AddProvider(new FileLoggerProvider(logDirectory, LogLevel.Information));

        // Strongly-typed Options
        builder.Services.Configure<JwtOptions>(builder.Configuration.GetSection(JwtOptions.SectionName));
        builder.Services.Configure<OllamaOptions>(builder.Configuration.GetSection(OllamaOptions.SectionName));
        builder.Services.Configure<OpenRouterOptions>(builder.Configuration.GetSection(OpenRouterOptions.SectionName));
        builder.Services.Configure<DocumentUploadOptions>(builder.Configuration.GetSection(DocumentUploadOptions.SectionName));
        builder.Services.Configure<RagOptions>(builder.Configuration.GetSection(RagOptions.SectionName));

        // Database
        var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
            ?? "Data Source=hrkb.db";
        builder.Services.AddDbContext<ApplicationDbContext>(options =>
            options.UseSqlite(connectionString));

        // Hangfire background jobs (SQLite storage)
        var hangfireConnectionString = builder.Configuration.GetConnectionString("HangfireConnection")
            ?? "Data Source=hrkb-hangfire.db";
        builder.Services.AddHangfire(config =>
            config.UseSimpleAssemblyNameTypeSerializer()
                .UseRecommendedSerializerSettings()
                .UseSQLiteStorage(hangfireConnectionString));
        builder.Services.AddHangfireServer();

        // Document ingestion, embeddings, and hybrid retrieval
        builder.Services.AddSingleton<LocalPdfStorageService>();
        builder.Services.AddScoped<PdfFileValidator>();
        builder.Services.AddScoped<PdfTextExtractor>();
        builder.Services.AddScoped<TextChunker>();
        builder.Services.AddHttpClient<EmbeddingService>();
        builder.Services.AddScoped<SqliteVectorAndFtsStore>();
        builder.Services.AddScoped<HybridRetriever>();
        builder.Services.AddScoped<PdfIngestionJob>();
        builder.Services.AddScoped<DocumentService>();

        // OpenRouter LLM, RAG chat, and evaluation
        builder.Services.AddHttpClient<OpenRouterClient>();
        builder.Services.AddScoped<RagChatService>();
        builder.Services.AddScoped<EvaluationService>();

        // Rate limiting & CORS
        builder.Services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(httpContext =>
                RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    factory: _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 100,
                        Window = TimeSpan.FromMinutes(1),
                        QueueLimit = 0
                    }));
        });

        var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>();
        if (allowedOrigins is null || allowedOrigins.Length == 0)
            allowedOrigins = ["http://localhost:3000", "https://localhost:3000"];

        builder.Services.AddCors(options =>
        {
            options.AddDefaultPolicy(policy =>
                policy.WithOrigins(allowedOrigins)
                    .AllowAnyHeader()
                    .AllowAnyMethod()
                    .AllowCredentials());
        });

        // Tenant & HTTP context
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddScoped<ICurrentTenantService, CurrentTenantService>();

        // Authentication & Authorization
        builder.Services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();
        builder.Services.AddScoped<JwtTokenService>();
        builder.Services.AddScoped<AuthService>();

        builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer();

        builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>((options, jwtOpts) =>
            {
                var jwt = jwtOpts.Value;
                string signingKey = string.IsNullOrWhiteSpace(jwt.SigningKey)
                    ? "FALLBACK_DEV_KEY_ONLY_SET_JWT_SIGNINGKEY_ENV_VAR"
                    : jwt.SigningKey;

                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = jwt.Issuer,
                    ValidateAudience = true,
                    ValidAudience = jwt.Audience,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey)),
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.FromSeconds(30)
                };
            });

        builder.Services.AddAuthorization(options =>
        {
            options.AddPolicy(AuthorizationPolicies.CompanyAdminOnly, policy =>
                policy.RequireRole(nameof(UserRole.CompanyAdmin)));
            options.AddPolicy(AuthorizationPolicies.EmployeeOrAdmin, policy =>
                policy.RequireRole(nameof(UserRole.CompanyAdmin), nameof(UserRole.Employee)));
        });

        builder.Services.AddControllers();
        builder.Services.AddEndpointsApiExplorer();
        builder.Services.AddSwaggerGen(options =>
        {
            options.SwaggerDoc("v1", new OpenApiInfo
            {
                Title = "HR Knowledge Base API",
                Version = "v1",
                Description = "Multi-tenant AI-powered HR Knowledge Management System with RAG"
            });
            options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
            {
                Name = "Authorization",
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                In = ParameterLocation.Header,
                Description = "Enter JWT Bearer token"
            });
            options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference("Bearer", document)] = []
            });
        });

        var app = builder.Build();

        await DatabaseInitializer.InitializeAsync(app.Services);

        app.UseMiddleware<GlobalExceptionMiddleware>();

        if (app.Environment.IsDevelopment())
        {
            app.UseSwagger();
            app.UseSwaggerUI();
        }

        app.UseHttpsRedirection();
        app.UseCors();
        app.UseRateLimiter();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapControllers();

        await app.RunAsync();
    }
}
