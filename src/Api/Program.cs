using System.Text.Json.Serialization;
using Api.Contracts;
using Api.Endpoints;
using Api.Errors;
using Api.Validation;
using Core.Abstractions;
using FluentValidation;
using Infrastructure;
using Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

var origin = builder.Configuration["Cors:WebOrigin"] ?? throw new InvalidOperationException("Cors:WebOrigin");
builder.Services.AddCors(options => options.AddPolicy("web", policy =>
    policy.WithOrigins(origin).AllowAnyHeader().AllowAnyMethod()));
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<DomainExceptionHandler>();
builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = false);
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.NumberHandling = JsonNumberHandling.Strict);
builder.Services.AddDbContext<AppDbContext>((services, options) =>
{
    var configuration = services.GetRequiredService<IConfiguration>();
    var environment = services.GetRequiredService<IHostEnvironment>();
    var connectionString = configuration.GetConnectionString("AppDb")
        ?? throw new InvalidOperationException("Потрібно налаштувати ConnectionStrings:AppDb.");
    var sqlite = new SqliteConnectionStringBuilder(connectionString) { ForeignKeys = true };
    sqlite.DataSource = Path.GetFullPath(sqlite.DataSource, environment.ContentRootPath);
    Directory.CreateDirectory(Path.GetDirectoryName(sqlite.DataSource)!);
    options.UseSqlite(sqlite.ConnectionString);
});
builder.Services.AddScoped<EfCatalogStore>();
builder.Services.AddScoped<ICatalogStore>(services => services.GetRequiredService<EfCatalogStore>());
builder.Services.AddScoped<IAsyncCatalogStore>(services => services.GetRequiredService<EfCatalogStore>());
builder.Services.AddSingleton<IValidator<SaveProductRequest>, SaveProductRequestValidator>();

if (builder.Environment.IsDevelopment())
{
    builder.Services.AddOpenApi(options => options.AddDocumentTransformer((document, _, _) =>
    {
        document.Info.Title = "CrossApp Warehouse API";
        return Task.CompletedTask;
    }));
}

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseCors("web");

if (app.Environment.IsDevelopment())
{
    await using (var scope = app.Services.CreateAsyncScope())
    {
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.MigrateAsync();
    }

    app.MapOpenApi();
    app.MapScalarApiReference(options => options
        .WithTitle("CrossApp Warehouse API")
        .ExpandAllTags()
        .DisableAgent());
}

app.MapProducts();
app.MapGet("/health", () => TypedResults.Ok(new { status = "ok" })).WithTags("Health");
app.Run();

public partial class Program;
