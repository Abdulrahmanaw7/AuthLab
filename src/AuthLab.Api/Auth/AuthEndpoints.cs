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

/// <summary>الـ body بتاع <c>POST /auth/login</c>.</summary>
public record LoginAccountRequest(string? Email, string? Password);

/// <summary>
/// رد الـ login الناجح (<c>200</c>).
/// </summary>
/// <param name="AccessToken">الـ JWT (header.payload.signature).</param>
/// <param name="TokenType">دايماً <c>Bearer</c>: الـ client يبعته في header <c>Authorization: Bearer ...</c>.</param>
/// <param name="ExpiresIn">عمر الـ token بالثواني. مفيش refresh token لسه (Step 3).</param>
public record LoginAccountResponse(string AccessToken, string TokenType, int ExpiresIn);

/// <summary>
/// الـ endpoints اللي كتبناها بإيدينا فوق <see cref="UserManager{TUser}"/> (مش من <c>MapIdentityApi</c>).
/// </summary>
public static class AuthEndpoints
{
    /// <summary>
    /// بيسجّل <c>POST /auth/register</c> و<c>POST /auth/login</c>. الـ <c>Produces</c> بتوصف الردود في الـ OpenAPI spec
    /// (علشان Apidog يعرض الأكواد صح).
    /// </summary>
    public static void MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/auth");

        group.MapPost("/register", Register)
            .Produces<RegisterAccountResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem();

        group.MapPost("/login", Login)
            .Produces<LoginAccountResponse>(StatusCodes.Status200OK)
            .ProducesValidationProblem()
            .Produces(StatusCodes.Status401Unauthorized);
    }

    /// <summary>
    /// الـ login: بيتأكد من الباسورد وبيصدر JWT. الـ flow:
    /// input ناقص → <c>400</c>؛ يوزر مش موجود أو باسورد غلط أو حساب مقفول → نفس الـ <c>401</c> بالظبط.
    /// </summary>
    /// <remarks>
    /// <c>CheckPasswordSignInAsync</c> مش <c>PasswordSignInAsync</c>: التاني بيعمل cookie، وإحنا API بنصدر token.
    /// <c>lockoutOnFailure: true</c> ضروري، من غيره الـ lockout مش بيتحسب خالص.
    /// الرد الموحد (حتى لو الحساب مقفول) بيمنع الكشف عن وجود الإيميل، لكن بيخسّر اليوزر رسالة "الحساب مقفول".
    /// تنبيه: لو اليوزر مش موجود بنرجّع فوراً من غير hashing، فالرد أسرع من حالة الباسورد الغلط. اتقاس محلياً:
    /// حوالي 2 ms مقابل 46 ms (عينة صغيرة)، وده فرق توقيت يكشف الإيميلات الموجودة. بيتعالج في Step 7.
    /// </remarks>
    static async Task<IResult> Login(
        LoginAccountRequest request,
        UserManager<AppUser> users,
        SignInManager<AppUser> signInManager,
        JwtTokenService tokens)
    {
        var email = request.Email?.Trim();
        if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(request.Password))
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["InvalidCredentials"] = ["Email and password are required."],
            });

        var user = await users.FindByEmailAsync(email);
        if (user is null)
            return Results.Unauthorized();

        var result = await signInManager.CheckPasswordSignInAsync(user, request.Password, lockoutOnFailure: true);
        if (!result.Succeeded)
            return Results.Unauthorized();

        return Results.Ok(new LoginAccountResponse(tokens.CreateToken(user), "Bearer", tokens.ExpiresInSeconds));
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
