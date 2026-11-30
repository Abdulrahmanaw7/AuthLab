using System.Security.Claims;
using System.Text;
using AuthLab.Api.Data;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace AuthLab.Api.Auth;

/// <summary>
/// بيصدر الـ JWT بعد ما اليوزر يعدّي الـ login. مسؤول عن حاجة واحدة: يبني token موقّع.
/// الـ validation مكانه تاني (<c>AddJwtBearer</c> في <c>Program.cs</c>).
/// </summary>
public sealed class JwtTokenService
{
    private readonly JwtSettings _settings;
    private readonly SigningCredentials _credentials;

    public JwtTokenService(JwtSettings settings)
    {
        _settings = settings;

        // HS256: HMAC-SHA256 بسر واحد. بنبني الـ credentials مرة واحدة ونستخدمها لكل token.
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(settings.Key));
        _credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
    }

    /// <summary>عدد الثواني اللي الـ token صالح فيها (بيتبعت للـ client كـ <c>expiresIn</c>).</summary>
    public int ExpiresInSeconds => _settings.ExpiresMinutes * 60;

    /// <summary>
    /// بيبني الـ JWT. الـ payload مقروء لأي حد معاه الـ token (التوقيع مش تشفير)،
    /// فمفيهوش باسورد ولا hash ولا أي حاجة سرية، والـ claims دي لقطة وقت الإصدار.
    /// </summary>
    public string CreateToken(AppUser user)
    {
        var now = DateTime.UtcNow;

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id),                      // مين اليوزر
            new(JwtRegisteredClaimNames.Email, user.Email!),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),    // id فريد للـ token (هنحتاجه للـ revocation بعدين)
        };

        // اليوزرز القدام ممكن DisplayName بتاعهم NULL، فمنحطش claim فاضي.
        if (!string.IsNullOrEmpty(user.DisplayName))
            claims.Add(new Claim(JwtRegisteredClaimNames.Name, user.DisplayName));

        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = _settings.Issuer,                                      // iss
            Audience = _settings.Audience,                                  // aud
            Subject = new ClaimsIdentity(claims),
            NotBefore = now,                                                // nbf
            IssuedAt = now,                                                 // iat
            Expires = now.AddMinutes(_settings.ExpiresMinutes),             // exp
            SigningCredentials = _credentials,
        };

        return new JsonWebTokenHandler().CreateToken(descriptor);
    }
}
