# Step 2 (2a) — `step-2-jwt`: JWT بخوارزمية HS256

> الهدف: نبطّل نعتمد على الـ token الجاهز (opaque) ونصدر **JWT** بإيدينا، ونفهم كل قاعدة بتتفحص وقت التحقق،
> ونجرّب الفخاخ بدل ما نصدّقها. اللي مكتوب "اتجرّب" اتشغّل فعلاً على الكود ده. اللي مكتوب "من معرفتي" افتراض.
> مفيش refresh tokens هنا (Step 3)، ومفيش RS256 لسه (2b).

---

## 1) إيه اللي اتغيّر عن Step 1

| | Step 1 (`step-1-identity-api`) | Step 2a (`step-2-jwt`) |
|---|---|---|
| تسجيل Identity | `AddIdentityApiEndpoints` | `AddIdentityCore` + `AddRoles` + `AddSignInManager` |
| endpoints | `/identity/*` من `MapIdentityApi` | `POST /auth/register` و `POST /auth/login` بتوعنا |
| الـ token | opaque، متشفّر بالـ Data Protection | **JWT** موقّع بـ HS256 |
| التحقق | cookie/bearer scheme الجاهز | `AddJwtBearer` + `TokenValidationParameters` |
| refresh | موجود (جاهز) | **مفيش** لسه، اليوزر يعمل login تاني بعد 15 دقيقة |

`/identity/*` اتشالت: اتجرّب `POST /identity/login` رجّع `404`. الـ `/auth/register` فضل زي ما هو لأنه فوق `UserManager`.

## 2) الملفات

| الملف | بيعمل إيه |
|---|---|
| `Auth/JwtSettings.cs` | `Issuer` و`Audience` و`ExpiresMinutes` و`Key` |
| `Auth/JwtTokenService.cs` | بيبني JWT ويوقّعه بـ HS256 |
| `Auth/AuthEndpoints.cs` | `POST /auth/login` (جديد) + `register` |
| `Program.cs` | `AddIdentityCore` + `AddJwtBearer` + `TokenValidationParameters` |
| `appsettings.json` | `Jwt:Issuer` = `authlab-api` · `Jwt:Audience` = `authlab-clients` · `Jwt:ExpiresMinutes` = 15 |
| **user-secrets** | `Jwt:Key` (السر). **مش في الـ repo.** |

## 3) الـ flows

```mermaid
sequenceDiagram
    autonumber
    participant C as Client
    participant L as POST /auth/login
    participant S as SignInManager
    participant T as JwtTokenService
    participant M as GET /me (JwtBearer)

    C->>L: {email, password}
    L->>S: CheckPasswordSignInAsync(lockoutOnFailure: true)
    alt يوزر مش موجود / باسورد غلط / مقفول
        L-->>C: 401 (نفس الرد دايماً، body فاضي)
    else
        L->>T: CreateToken(user)
        T-->>L: header.payload.signature (HS256)
        L-->>C: 200 {accessToken, tokenType: Bearer, expiresIn: 900}
    end

    C->>M: Authorization: Bearer <token>
    Note over M: مفيش DB. التحقق من الـ token نفسه بس
    M->>M: signature + alg + iss + aud + exp/nbf
    M-->>C: 200 + claims (أو 401 لو أي قاعدة فشلت)
```

### شكل الـ JWT اللي اتصدر فعلاً (اتفك محلياً)

```mermaid
flowchart LR
    H["header<br/>{alg: HS256, typ: JWT}"] --- P["payload (مقروء لأي حد)<br/>iss, aud, sub, email, name, jti<br/>iat, nbf, exp = iat + 900"] --- S["signature<br/>HMAC-SHA256(header.payload, Key)"]
```

- الـ token حوالي 392 حرف، 3 أجزاء، بيبدأ بـ `eyJ`. **ده الفرق** عن token Step 1 (opaque، 710 حرف، من غير نقط، بيبدأ بـ `CfDJ8`).
- `exp - iat = 900` ثانية (15 دقيقة).
- الـ payload **مقروء**: فمفيهوش باسورد ولا hash (اتفحص: مفيش كلمة password في رد `/me`).
- `jti` = id فريد لكل token. مش بنستخدمه لسه، هنحتاجه للـ revocation.

## 4) اللي اتجرّب (HTTP حقيقي)

### التحقق من الـ token

| التجربة | النتيجة |
|---|---|
| token حقيقي | `200` |
| تعديل حرف في الـ payload وإبقاء التوقيع القديم | `401` |
| تعديل الـ `name` بـ `Admin` وإبقاء التوقيع القديم | `401` |
| حذف التوقيع | `401` |
| `alg: none` من غير توقيع | `401` |
| token بتوقيع صح (مزوّر بنفس السر) و`iss` و`aud` صح | `200` |
| نفس الحاجة بـ `aud` غلط | `401` |
| نفس الحاجة بـ `iss` غلط | `401` |
| `exp` من 10 دقايق | `401` |
| `exp` من 10 و20 ثانية (جوه الـ ClockSkew = 30s) | `200` |
| `exp` من 60 ثانية (برّه الـ ClockSkew) | `401` |
| توقيع بـ **HS512** بنفس السر | `401` (`ValidAlgorithms` بتقبل HS256 بس) |
| توقيع بسر غلط | `401` |
| `not.a.jwt` | `401` |

### الـ login

| الحالة | النتيجة |
|---|---|
| تسجيل ثم login سليم | `200` `{accessToken, tokenType: "Bearer", expiresIn: 900}` |
| باسورد غلط / يوزر مش موجود | `401`، body فاضي في الاتنين |
| إيميل أو باسورد ناقص | `400` |
| 3 محاولات غلط ثم الباسورد الصح | `401` (مقفول: `LockoutEnd` اتسجّل في الـ DB) |
| تشغيل التطبيق بسر قصير (`Jwt__Key=too-short`) | **بيفشل وقت التشغيل** برسالة واضحة، ومبيسمعش على البورت |

## 5) الفخاخ والدروس

1. **الـ claim mapping (اتجرّب):** الـ default حوّل `sub` لـ `.../nameidentifier` و`email` لـ `.../emailaddress`، لكن `name` فضل `name`،
   فـ `User.Identity.Name` رجّع **`null`**. الحل: `MapInboundClaims = false` + `NameClaimType = "name"` و`RoleClaimType = "role"`.
   بعد الإصلاح `Identity.Name = Ahmed` وأسماء الـ claims بقت زي اللي في الـ token بالظبط.
2. **`ValidAlgorithms`:** الـ token بيقول لنفسه أنهي خوارزمية استخدم (`alg` في الـ header). من غير ما نحدد المقبول، ده بيفتح باب algorithm confusion.
   اتجرّب إن `none` و`HS512` بيترفضوا.
3. **الـ ClockSkew:** الـ default حسب معرفتي 5 دقايق **(من معرفتي، متجرّبتش)**، وده بيمدّد عمر الـ token الفعلي. نزّلناه لـ 30 ثانية واتجرّب الحد بالظبط.
4. **HS256 = كل اللي بيتحقق يقدر يزوّر:** اتجرّب فعلاً. بنينا token مزوّر في PowerShell بنفس السر فاتقبل. أي service هتتحقق لازم تاخد السر، فتقدر تصدر tokens. ده سبب 2b (RS256 + JWKS).
5. **الـ token مش مربوط بالـ DB:** token لـ `sub` مش موجود في الـ DB اتقبل (`200`). يعني يوزر اتمسح أو اتقفل يفضل token بتاعه شغّال لحد `exp`. لازم نتعامل معاه (revocation) لاحقاً.
6. **الـ lockout بقى غير مرئي للـ client:** الرد `401` موحّد حتى لو الحساب مقفول، عشان ما نكشفش الإيميلات. المقابل: اليوزر مش بيعرف إنه اتقفل.
7. **فرق التوقيت (اتقاس):** يوزر مش موجود ~**2.4 ms** مقابل باسورد غلط ~**45.8 ms** (عينة صغيرة: 10 و5 طلبات، على جهازك). الفرق ده بيكشف وجود الإيميل حتى مع الرد الموحد. بيتعالج في Step 7.
8. **السر:** `Jwt:Key` في **user-secrets** مش في `appsettings.json`. على جهاز تاني أو في الـ CI لازم تعمله بإيدك. في Production الـ user-secrets مش بتتحمّل؛ لازم secret store أو environment variable (Step 7).

## 6) إزاي تشغّله وتجرّبه

السر مش في الـ repo، فلأول مرة (أو على جهاز جديد) اعمل:

```powershell
cd D:\Learning\AuthLab\src\AuthLab.Api
dotnet user-secrets set "Jwt:Key" "<48 بايت عشوائي بصيغة base64>"
```

ولو عايز تولّد قيمة:

```powershell
$b = New-Object byte[] 48; [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($b); [Convert]::ToBase64String($b)
```

بعدها شغّل:

```powershell
cd D:\Learning\AuthLab
dotnet run --project src/AuthLab.Api --launch-profile http
```

وفي Apidog: **Import ← Postman ← `docs/AuthLab-step2.postman_collection.json`** (19 request في 6 folders، الـ tests جواهم).
أو **Import ← OpenAPI ← `docs/AuthLab.openapi.json`** للـ endpoints والـ schemas.
شغّل الـ folders بالترتيب (الـ tokens بتتحفظ في متغيّرات الـ collection).

**جرّب بنفسك فك الـ token محلياً** (من غير ما ترفعه على أي موقع خارجي): الجزء التاني بين النقطتين هو base64url لـ JSON.

## 7) غير مؤكد / لسه ما اتعملش

- الـ **حد الأدنى لطول سر HS256**: حطّينا قاعدة 32 بايت (256 bit) من معرفتي بالـ RFC 7518، **ماراجعتهاش** من المصدر، ومش عارف الحد اللي الـ library نفسها بتفرضه.
- الـ **default بتاع الـ ClockSkew** (5 دقايق) من معرفتي.
- الـ **test scripts** اللي في الـ collection ماتشغّلتش في أي runner، وما جرّبتش الاستيراد في Apidog. الحالات اليدوية (التعديل، وحذف التوقيع، و`alg:none`) اتجرّبت بنفس الشكل بـ PowerShell.
- الـ `IsActive` لسه مفيش حاجة بتستخدمه: يوزر `IsActive = false` يقدر يعمل login (Step 4).
- مفيش **refresh** ولا **revocation** (Step 3)، ومفيش **roles** في الـ token لسه (Step 4).
- docs الـ Step 1 والـ collection بتاعته بتوصف `/identity/*` اللي اتشالت على الـ branch ده؛ بتنطبق على `step-1-identity-api`.

## 8) اللي بعد كده

**2b:** RS256 مع JWKS: المفتاح الخاص عندنا، والعام بيتوزّع من `/.well-known/jwks.json`، و`ValidAlgorithms = RS256`.
وبعدها Step 3: refresh tokens بتتخزّن كـ hash، مع rotation وreuse detection.
