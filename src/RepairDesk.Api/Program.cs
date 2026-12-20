using Microsoft.AspNetCore.Identity;
using RepairDesk.Api.Data;
using RepairDesk.Api.Extensions;
using RepairDesk.Api.Models;
using RepairDesk.Api.Services;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddPostgreSqlDbContext(builder.Configuration);

builder.Services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();
builder.Services.AddScoped<DemoUserSeeder>();
builder.Services.AddScoped<TicketService>();
builder.Services.AddSingleton<JwtTokenService>();

builder.Services.AddControllers();
builder.Services.AddOpenApiConfiguration();

builder.Services.AddJwtAuthenticateConfiguration();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();

    await using var scope = app.Services.CreateAsyncScope();
    var seeder = scope.ServiceProvider.GetRequiredService<DemoUserSeeder>();
    await seeder.SeedAsync();
}

app.UseHttpsRedirection();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();
