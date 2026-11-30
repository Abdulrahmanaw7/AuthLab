using Microsoft.AspNetCore.Identity;

namespace AuthLab.Api.Data;

/// <summary>
/// اليوزر بتاعنا. بيورّث من <see cref="IdentityUser"/> فياخد كل الأعمدة الجاهزة
/// (Id, UserName, Email, PasswordHash, SecurityStamp, LockoutEnd...) وإحنا بنزوّد عليها.
/// كل property هنا بتتحوّل لعمود في جدول <c>AspNetUsers</c> عن طريق migration.
/// ملاحظة: الأعمدة الزيادة دي مش بتنزل في الـ token لوحدها؛ الـ token فيه الـ claims اللي بنحطها بإيدينا بس.
/// </summary>
public class AppUser : IdentityUser
{
    /// <summary>
    /// الاسم اللي بيتعرض. nullable عشان اليوزرز اللي كانوا موجودين قبل الـ migration (قيمتهم NULL).
    /// الحد الأقصى 100 حرف متحدد في <see cref="AppDbContext"/>.
    /// </summary>
    public string? DisplayName { get; set; }

    /// <summary>
    /// وقت إنشاء الحساب بالـ UTC. ما بنملّيهوش في الكود: الـ database هي اللي بتملّيه
    /// بـ <c>SYSUTCDATETIME()</c> (راجع <see cref="AppDbContext"/>)، فهنا قيمته الافتراضية بس لحد ما EF يقراه بعد الـ insert.
    /// </summary>
    public DateTime CreatedAtUtc { get; set; }

    /// <summary>
    /// حالة الحساب. الافتراضي <c>true</c>.
    /// تنبيه: مفيش أي كود لسه بيقرا الـ field ده؛ يوزر <c>IsActive = false</c> لسه يقدر يعمل login.
    /// وكمان مفيش endpoint بيعرضه أو بيعدّله.
    /// </summary>
    public bool IsActive { get; set; } = true;
}
