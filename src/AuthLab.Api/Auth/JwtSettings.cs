namespace AuthLab.Api.Auth;

/// <summary>
/// إعدادات الـ JWT. بتتقرا من section اسمه <c>Jwt</c> في الـ configuration.
/// <c>Issuer</c> و<c>Audience</c> و<c>ExpiresMinutes</c> في <c>appsettings.json</c> (مش أسرار).
/// الـ <c>Key</c> سر: بييجي من <c>dotnet user-secrets</c> في الـ Development، ومن environment variable أو secret store في Production.
/// مينفعش يتحط في <c>appsettings.json</c> ولا يتعمله commit.
/// </summary>
public sealed class JwtSettings
{
    public const string SectionName = "Jwt";

    /// <summary>مين اللي أصدر الـ token (claim <c>iss</c>). الـ API بيرفض أي token بـ issuer تاني.</summary>
    public string Issuer { get; set; } = "";

    /// <summary>الـ token ده لمين (claim <c>aud</c>). الـ API بيرفض أي token لـ audience تاني.</summary>
    public string Audience { get; set; } = "";

    /// <summary>
    /// السر المشترك لـ HS256. اللي بيصدر واللي بيتحقق بيستخدموا نفس القيمة،
    /// فأي حد بيتحقق من الـ token يقدر كمان يزوّره (ده سبب الانتقال لـ RS256 في 2b).
    /// </summary>
    public string Key { get; set; } = "";

    /// <summary>عمر الـ access token بالدقايق (claim <c>exp</c>). قصير عن قصد لأن مفيش revocation قبل ما ينتهي.</summary>
    public int ExpiresMinutes { get; set; } = 15;
}
