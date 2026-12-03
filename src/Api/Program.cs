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

builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<DomainExceptionHandler>();

var raw = builder.Configuration.GetConnectionString("AppDb") ?? "Data Source=data/app.db";

var csb = new SqliteConnectionStringBuilder(raw);

csb.DataSource = Path.GetFullPath(csb.DataSource, builder.Environment.ContentRootPath);

Directory.CreateDirectory(Path.GetDirectoryName(csb.DataSource)!);

csb.ForeignKeys = true;

builder.Services.AddDbContext<AppDbContext>(options => options.UseSqlite(csb.ConnectionString));

builder.Services.AddScoped<IOrderStore, EfOrderStore>();

builder.Services.AddScoped<IValidator<SaveOrderRequest>, SaveOrderRequestValidator>();

builder.Services.Configure<RouteHandlerOptions>(options =>
{
    options.ThrowOnBadRequest = false;
});

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();

    scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.Migrate();

    app.MapOpenApi();
    app.MapScalarApiReference();
}

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));

app.MapOrders();

app.Run();

public partial class Program { }