using System.ComponentModel.DataAnnotations;
using AuthLab.Api.Data;
using Microsoft.AspNetCore.Identity;

namespace AuthLab.Api.Auth;

/// <summary>
/// الـ body بتاع <c>POST /auth/register</c>. فيه 3 fields بس بقصد: أي حاجة تانية الـ client يبعتها
/// (زي <c>isActive</c> أو <c>emailConfirmed</c>) بتتجاهل. ده بيمنع الـ mass assignment
/// (لو الـ endpoint كان بيستقبل <see cref="AppUser"/> نفسه كان أي client يقدر يحدد حالته).
/// الاسم مش <c>RegisterRequest</c> عشان الفريمورك عنده schema بنفس الاسم، والـ OpenAPI كان هيدمجهم
/// ويخفي <c>displayName</c>.
/// </summary>
/// <param name="Email">بيتستخدم كـ UserName وكـ Email.</param>
/// <param name="Password">بيتعدّي على password validators بتاعة Identity وبعدين بيتعمله hash.</param>
/// <param name="DisplayName">مطلوب، وأقصاه 100 حرف.</param>
public record RegisterAccountRequest(string? Email, string? Password, string? DisplayName);

/// <summary>
/// رد التسجيل الناجح (<c>201</c>). مفيهوش الباسورد ولا الـ hash ولا <c>IsActive</c>.
/// </summary>
/// <param name="Id">الـ GUID اللي Identity ولّده لليوزر.</param>
/// <param name="Email">الإيميل بعد الـ Trim.</param>
/// <param name="DisplayName">الاسم بعد الـ Trim.</param>
/// <param name="CreatedAtUtc">الوقت اللي الـ database ملّته.</param>
public record RegisterAccountResponse(string Id, string? Email, string? DisplayName, DateTime CreatedAtUtc);

/// <summary>
/// الـ endpoints اللي كتبناها بإيدينا فوق <see cref="UserManager{TUser}"/> (مش من <c>MapIdentityApi</c>).
/// </summary>
public static class AuthEndpoints
{
    /// <summary>
    /// بيسجّل <c>POST /auth/register</c>. الـ <c>Produces</c> بتوصف الردود في الـ OpenAPI spec
    /// (علشان Apidog يعرض <c>201</c> و<c>400</c> صح).
    /// </summary>
    public static void MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGroup("/auth").MapPost("/register", Register)
            .Produces<RegisterAccountResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem();
    }

    /// <summary>
    /// الـ flow: نظّف الـ input (Trim)، وتحقق منه (بنرجّع <c>400</c> قبل ما نلمس الـ DB)،
    /// وبعدين <c>UserManager.CreateAsync</c> اللي بيعمل الباقي.
    /// </summary>
    /// <remarks>
    /// ليه <c>UserManager</c> مش <c>DbContext</c> مباشرة؟ هو اللي بيعمل: hashing للباسورد، وpassword validators،
    /// وملء <c>NormalizedUserName</c> و<c>NormalizedEmail</c> (اللي الـ login بيدوّر بيهم)، وتوليد
    /// <c>SecurityStamp</c> و<c>ConcurrencyStamp</c>، وفحص تكرار اليوزر.
    /// تنبيه: الإيميل المكرر بيرجّع <c>DuplicateUserName</c>، يعني بيكشف إن الإيميل موجود (user enumeration).
    /// </remarks>
    static async Task<IResult> Register(RegisterAccountRequest request, UserManager<AppUser> users)
    {
        var email = request.Email?.Trim();
        var displayName = request.DisplayName?.Trim();
        var errors = new Dictionary<string, string[]>();

        // Validation على حدود الـ trust: أي حاجة جاية من برّه مش موثوقة.
        // الـ keys هنا بأسماء أكواد زي أكواد Identity علشان شكل الأخطاء يبقى واحد.
        if (string.IsNullOrEmpty(email) || !new EmailAddressAttribute().IsValid(email))
            errors["InvalidEmail"] = ["A valid email is required."];
        if (string.IsNullOrEmpty(request.Password))
            errors["PasswordRequired"] = ["Password is required."];
        // لو عدّى 100 حرف EF كان هيرمي exception؛ بنرد 400 قبلها.
        if (string.IsNullOrEmpty(displayName) || displayName.Length > 100)
            errors["InvalidDisplayName"] = ["DisplayName is required (max 100 characters)."];
        if (errors.Count > 0)
            return Results.ValidationProblem(errors);

        // UserName = Email: كده الـ uniqueness check بتاع Identity (على UserName) بيمنع تكرار الإيميل.
        var user = new AppUser { UserName = email, Email = email, DisplayName = displayName };
        var result = await users.CreateAsync(user, request.Password!);

        // نفس شكل أخطاء MapIdentityApi: { errors: { Code: [descriptions] } }.
        if (!result.Succeeded)
            return Results.ValidationProblem(result.Errors
                .GroupBy(e => e.Code)
                .ToDictionary(g => g.Key, g => g.Select(e => e.Description).ToArray()));

        return Results.Json(new RegisterAccountResponse(user.Id, user.Email, user.DisplayName, user.CreatedAtUtc), statusCode: 201);
    }
}
