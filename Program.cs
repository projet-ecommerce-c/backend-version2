using Ecommerce.Api.Services.AI;
using System.Text;
using System.Text.Json.Serialization;
using Ecommerce.Api.Data;
using Ecommerce.Api.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using Scalar.AspNetCore;
using Npgsql;
using Pgvector;
using Pgvector.EntityFrameworkCore;
using System.Security.Claims;
var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("Default")
    ?? throw new InvalidOperationException("ConnectionStrings:Default manquante (ylzem tkoun mawjouda fil user-secrets).");
var jwtKey = builder.Configuration["Jwt:Key"]
    ?? throw new InvalidOperationException("Jwt:Key manquante ( user-secrets, 32 caractères minimum).");






// --- Base de données (PostgreSQL) ---
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(connectionString, npgsql =>
    {
        npgsql.EnableRetryOnFailure();
        npgsql.UseVector();
    })
    .UseSnakeCaseNamingConvention());

// PostgreSQL + pgvector
// --- PostgreSQL + pgvector ---
var dataSourceBuilder = new NpgsqlDataSourceBuilder(connectionString);
dataSourceBuilder.UseVector();

var vectorDataSource = dataSourceBuilder.Build();

builder.Services.AddSingleton(vectorDataSource);

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(vectorDataSource, npgsql =>
    {
        npgsql.EnableRetryOnFailure();
        npgsql.UseVector();
    })
    .UseSnakeCaseNamingConvention());

// --- Services ---
builder.Services.AddScoped<JwtService>();
builder.Services.AddScoped<CategoryEmbeddingService>();
builder.Services.AddScoped<ProductEmbeddingService>();
builder.Services.AddScoped<ProductCategoryMatcher>();
builder.Services.AddScoped<ProductSearchQueryAnalyzer>();
builder.Services.AddScoped<ProductSemanticSearchService>();
builder.Services.AddProblemDetails();

builder.Services.AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

// --- Authentification JWT ---
var jwtIssuer = builder.Configuration["Jwt:Issuer"] ?? "EcommerceApi";
var jwtAudience = builder.Configuration["Jwt:Audience"] ?? "EcommerceClient";

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtIssuer,
            ValidAudience = jwtAudience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
            ClockSkew = TimeSpan.FromMinutes(1)
        };
        options.Events = new JwtBearerEvents
        {
            OnAuthenticationFailed = ctx =>
            {
                ctx.HttpContext.RequestServices.GetRequiredService<ILoggerFactory>()
                    .CreateLogger("JWT").LogWarning("Token rejeté : {Message}", ctx.Exception.Message);
                return Task.CompletedTask;
            }
        };
    });
    
builder.Services.AddAuthorization();

// --- CORS (frontend React) ---
var origins = builder.Configuration.GetSection("Cors:Origins").Get<string[]>() ?? ["http://localhost:5173"];
builder.Services.AddCors(o => o.AddPolicy("frontend", p =>
    p.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod()));

// --- Documentation OpenAPI (+ bouton d'authentification Bearer) ---
builder.Services.AddOpenApi(options =>
{
    options.AddDocumentTransformer((document, context, cancellationToken) =>
    {
        document.Components ??= new OpenApiComponents();
        document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
        document.Components.SecuritySchemes["Bearer"] = new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT"
        };
        document.Security ??= [];
        document.Security.Add(new OpenApiSecurityRequirement
        {
            [new OpenApiSecuritySchemeReference("Bearer", document)] = []
        });
        return Task.CompletedTask;
    });
});

builder.Services.AddHttpClient<OllamaClient>(client =>
{
    var baseUrl = builder.Configuration[
        "AI:Ollama:BaseUrl"
    ] ?? "http://localhost:11434";

    client.BaseAddress = new Uri(baseUrl);

    client.Timeout = TimeSpan.FromSeconds(
        builder.Configuration.GetValue<int>(
            "AI:Ollama:TimeoutSeconds", 120
        )
    );
});

var app = builder.Build();

// --- Création de l'admin initial (si aucun admin en base) ---
using (var scope = app.Services.CreateScope())
{
    try
    {
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await DbSeeder.SeedAdminAsync(db, app.Configuration, app.Logger);
    }
    catch (Exception ex)
    {
        app.Logger.LogError(ex, "Échec du seed de l'administrateur (base joignable ? script SQL exécuté ?)");
    }
}

app.UseExceptionHandler();
app.UseStaticFiles();   // sert wwwroot/images/...
app.UseCors("frontend");
app.UseAuthentication();
app.UseAuthorization();
app.MapGet("/api/test-db", async (AppDbContext db) =>
{
    var connected = await db.Database.CanConnectAsync();

    return Results.Ok(new
    {
        success = connected,
        database = "PostgreSQL Neon",
        message = "Database connection successful"
    });
});
app.MapControllers();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference(); // interface de test : /scalar
}

app.Run();

