using Microsoft.AspNetCore.Identity;

namespace AuthLab.Api.Data;

public class AppUser : IdentityUser
{
    public string? DisplayName { get; set; }

    // Filled by the database default (SYSUTCDATETIME), see AppDbContext.
    public DateTime CreatedAtUtc { get; set; }

    public bool IsActive { get; set; } = true;
}
