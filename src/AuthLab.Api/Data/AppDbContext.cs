using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace AuthLab.Api.Data;

/// <summary>
/// الـ EF Core DbContext بتاع المشروع. بيورّث من <c>IdentityDbContext&lt;AppUser&gt;</c> اللي بيعرّف
/// جداول Identity السبعة (AspNetUsers, AspNetRoles, AspNetUserRoles, AspNetUserClaims,
/// AspNetRoleClaims, AspNetUserLogins, AspNetUserTokens) علشان مانكتبهمش بإيدينا.
/// </summary>
/// <param name="options">إعدادات الـ provider (SQL Server) والـ connection string، بتتحقن من <c>Program.cs</c>.</param>
public class AppDbContext(DbContextOptions<AppDbContext> options)
    : IdentityDbContext<AppUser>(options)
{
    /// <summary>
    /// بيعدّل شكل الجداول. لازم ننادي <c>base.OnModelCreating</c> الأول، وإلا جداول Identity
    /// ماتتعملش صح (الـ keys والـ indexes بتتعرّف جواه).
    /// </summary>
    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<AppUser>(user =>
        {
            // nvarchar(100) بدل nvarchar(max): بيحدد الحجم وبيسمح بـ index لو احتجنا.
            user.Property(u => u.DisplayName).HasMaxLength(100);

            // الـ database هي اللي بتملّي الوقت، فالكود مالوش دعوة بالـ clock بتاع السيرفر.
            // الصفوف القديمة بتاخد وقت تطبيق الـ migration مش وقت إنشائها الحقيقي.
            user.Property(u => u.CreatedAtUtc).HasDefaultValueSql("SYSUTCDATETIME()");
        });
    }
}
