using AuthLab.Api.Auth;
using AuthLab.Api.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("Default")));

// Step 1: Microsoft's ready-made Identity endpoints (opaque bearer tokens, not JWT).
builder.Services.AddAuthorization();
builder.Services
    .AddIdentityApiEndpoints<AppUser>(options =>
    {
        // Lab only: make lockout easy to observe.
        options.Lockout.MaxFailedAccessAttempts = 3;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
    })
    .AddEntityFrameworkStores<AppDbContext>();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();

app.MapGroup("/identity").MapIdentityApi<AppUser>();
app.MapAuthEndpoints();

app.MapGet("/me", (System.Security.Claims.ClaimsPrincipal user) => new
{
    Name = user.Identity?.Name,
    Claims = user.Claims.Select(c => new { c.Type, c.Value })
}).RequireAuthorization();

app.Run();
