using AuthLab.Api.Auth;
using AuthLab.Api.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

// Program.cs فيه top-level statements، فمفيش مكان لـ XML comments؛ بنستخدم // عادي.

// ===== 1) تسجيل الـ services (DI container) =====
var builder = WebApplication.CreateBuilder(args);

// بيولّد OpenAPI spec على /openapi/v1.json (بنستورده في Apidog).
builder.Services.AddOpenApi();

// الـ DbContext + SQL Server. الـ connection string جاي من appsettings.Development.json (اسمه "Default").
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("Default")));

// Step 1: الـ endpoints الجاهزة من مايكروسوفت. بتطلّع opaque bearer token (مش JWT)
// متشفّر بالـ Data Protection، والـ refresh token مش متخزّن في الـ DB.
// في Step 2 هنبدّلها بـ AddIdentityCore ونصدر JWT بإيدينا.
builder.Services.AddAuthorization();
builder.Services
    .AddIdentityApiEndpoints<AppUser>(options =>
    {
        // Lab only: make lockout easy to observe.
        // بعد 3 محاولات غلط اليوزر بيتقفل 5 دقايق. الـ defaults الرسمية راجعها من الـ docs.
        options.Lockout.MaxFailedAccessAttempts = 3;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
    })
    // بيربط Identity بالـ EF Core: UserManager بيقرا ويكتب جداول AspNet* عن طريق AppDbContext.
    .AddEntityFrameworkStores<AppDbContext>();

// ===== 2) بناء الـ app وترتيب الـ middleware (الترتيب مهم) =====
var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

// الترتيب ده لازم يفضل: Authentication الأول (بيحدد إنت مين من الـ token)،
// وبعدها Authorization (بيقرر مسموحلك ولا لأ بناءً على الهوية دي).
app.UseAuthentication();
app.UseAuthorization();

// ===== 3) الـ endpoints =====

// جاهزة من الفريمورك: /identity/register, /login, /refresh, /manage/info ...
app.MapGroup("/identity").MapIdentityApi<AppUser>();

// بتاعتنا: POST /auth/register (راجع Auth/AuthEndpoints.cs).
app.MapAuthEndpoints();

// بيرجّع الـ claims اللي الـ token فيه (للتعلّم). RequireAuthorization = من غير token صالح بيرجّع 401.
app.MapGet("/me", (System.Security.Claims.ClaimsPrincipal user) => new
{
    Name = user.Identity?.Name,
    Claims = user.Claims.Select(c => new { c.Type, c.Value })
}).RequireAuthorization();

app.Run();
