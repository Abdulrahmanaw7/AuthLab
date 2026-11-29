using System.ComponentModel.DataAnnotations;
using AuthLab.Api.Data;
using Microsoft.AspNetCore.Identity;

namespace AuthLab.Api.Auth;

// Only these three fields can come from the client: IsActive and friends are never bound (no mass assignment).
public record RegisterRequest(string? Email, string? Password, string? DisplayName);

public static class AuthEndpoints
{
    public static void MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGroup("/auth").MapPost("/register", Register);
    }

    static async Task<IResult> Register(RegisterRequest request, UserManager<AppUser> users)
    {
        var email = request.Email?.Trim();
        var displayName = request.DisplayName?.Trim();
        var errors = new Dictionary<string, string[]>();

        if (string.IsNullOrEmpty(email) || !new EmailAddressAttribute().IsValid(email))
            errors["InvalidEmail"] = ["A valid email is required."];
        if (string.IsNullOrEmpty(request.Password))
            errors["PasswordRequired"] = ["Password is required."];
        if (string.IsNullOrEmpty(displayName) || displayName.Length > 100)
            errors["InvalidDisplayName"] = ["DisplayName is required (max 100 characters)."];
        if (errors.Count > 0)
            return Results.ValidationProblem(errors);

        var user = new AppUser { UserName = email, Email = email, DisplayName = displayName };
        var result = await users.CreateAsync(user, request.Password!);

        // Same error shape as MapIdentityApi: { errors: { Code: [descriptions] } }.
        if (!result.Succeeded)
            return Results.ValidationProblem(result.Errors
                .GroupBy(e => e.Code)
                .ToDictionary(g => g.Key, g => g.Select(e => e.Description).ToArray()));

        return Results.Json(new { user.Id, user.Email, user.DisplayName, user.CreatedAtUtc }, statusCode: 201);
    }
}
