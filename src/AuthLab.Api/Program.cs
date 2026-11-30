using System.Text;
using AuthLab.Api.Auth;
using AuthLab.Api.Data;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

// Program.cs فيه top-level statements، فمفيش مكان لـ XML comments؛ بنستخدم // عادي.

// ===== 1) تسجيل الـ services (DI container) =====
var builder = WebApplication.CreateBuilder(args);

// بيولّد OpenAPI spec على /openapi/v1.json (بنستورده في Apidog).
builder.Services.AddOpenApi();

// الـ DbContext + SQL Server. الـ connection string جاي من appsettings.Development.json (اسمه "Default").
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("Default")));

// ----- JWT settings -----
// Issuer/Audience/ExpiresMinutes من appsettings.json، والـ Key من user-secrets (مش في الـ repo).
// بنفشل بدري (وقت التشغيل) لو السر ناقص أو قصير، بدل ما نكتشف المشكلة وقت أول login.
var jwt = builder.Configuration.GetSection(JwtSettings.SectionName).Get<JwtSettings>()
    ?? throw new InvalidOperationException("Missing 'Jwt' configuration section.");
if (Encoding.UTF8.GetByteCount(jwt.Key) < 32)
    throw new InvalidOperationException(
        "Jwt:Key is missing or shorter than 32 bytes (HS256 needs at least 256 bits). " +
        "Set it with: dotnet user-secrets set \"Jwt:Key\" \"<random 48 bytes, base64>\"");
builder.Services.AddSingleton(jwt);
builder.Services.AddSingleton<JwtTokenService>();

// ----- Identity (Step 2): AddIdentityCore بدل AddIdentityApiEndpoints -----
// Core = UserManager + الـ validators + الـ hasher من غير cookie schemes ولا endpoints جاهزة.
// الـ endpoints (register/login) بتاعتنا، والـ token بنصدره إحنا (JWT).
builder.Services
    .AddIdentityCore<AppUser>(options =>
    {
        // Lab only: make lockout easy to observe.
        // بعد 3 محاولات غلط اليوزر بيتقفل 5 دقايق. الـ defaults الرسمية راجعها من الـ docs.
        options.Lockout.MaxFailedAccessAttempts = 3;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
    })
    .AddRoles<IdentityRole>()                       // جداول الـ roles (هنستخدمها في Step 4)
    .AddEntityFrameworkStores<AppDbContext>()       // UserManager بيقرا ويكتب جداول AspNet* عن طريق AppDbContext
    .AddSignInManager();                            // محتاجينه لـ CheckPasswordSignInAsync (الـ lockout بيتحسب منه)

// ----- Authentication: JWT Bearer -----
// الـ JwtBearer بيقرا header "Authorization: Bearer <token>" وبيتحقق منه بالقواعد دي. أي قاعدة تفشل = 401.
builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        // فخ الـ claim mapping: الـ handler بيغيّر أسماء بعض الـ claims الجاية (sub بقى .../nameidentifier،
        // و email بقى .../emailaddress) لكن "name" فضل "name"، فـ User.Identity.Name كان بيرجّع null (اتجرّب).
        // بنقفل الـ mapping عشان الأسماء في الكود هي نفسها اللي في الـ token، ونحدد صراحةً أنهي claim هو الاسم.
        options.MapInboundClaims = false;

        options.TokenValidationParameters = new TokenValidationParameters
        {
            NameClaimType = JwtRegisteredClaimNames.Name,   // User.Identity.Name بيقرا claim "name"
            RoleClaimType = "role",                         // User.IsInRole(...) بيقرا claim "role" (Step 4)
            ValidateIssuer = true,
            ValidIssuer = jwt.Issuer,                       // iss لازم يطابق
            ValidateAudience = true,
            ValidAudience = jwt.Audience,                   // aud لازم يطابق
            ValidateLifetime = true,                        // exp و nbf
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Key)),

            // بنحدد الخوارزمية المقبولة صراحةً. من غير كده الـ token بيقرر بنفسه (alg في الـ header)
            // وده أساس هجمات algorithm confusion.
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256],

            // الـ default خمس دقايق سماح فوق الـ exp. بنقلّله عشان الـ token القصير يفضل قصير فعلاً.
            ClockSkew = TimeSpan.FromSeconds(30),
        };
    });
builder.Services.AddAuthorization();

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

// بتاعتنا: POST /auth/register و POST /auth/login (راجع Auth/AuthEndpoints.cs).
app.MapAuthEndpoints();

// بيرجّع الـ claims اللي الـ token فيه (للتعلّم). RequireAuthorization = من غير token صالح بيرجّع 401.
app.MapGet("/me", (System.Security.Claims.ClaimsPrincipal user) => new
{
    Name = user.Identity?.Name,
    Claims = user.Claims.Select(c => new { c.Type, c.Value })
}).RequireAuthorization();

app.Run();
