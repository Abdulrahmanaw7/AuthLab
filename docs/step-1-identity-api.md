# Step 1 — `step-1-identity-api`

> **ملحوظة:** الملف ده بيوصف Step 1. على branch `step-2-jwt` الـ `/identity/*` اتشالت وبقت `/auth/login` بتصدر JWT (راجع `step-2-jwt.md`)،
> و`docs/AuthLab.openapi.json` هناك بيوصف النسخة الجديدة. الـ collection الخاصة بـ Step 1 هي `AuthLab-step1.postman_collection.json`.

> الهدف: نشغّل Authentication كامل (register / login / refresh / lockout) **من غير ما نكتب سطر auth واحد**،
> باستخدام `AddIdentityApiEndpoints` و `MapIdentityApi`، ونلاحظ بعنينا حدودها.
> كل رقم أو سلوك هنا متجرّب على الكود ده، إلا اللي متعلّم بـ **(افتراض)**.

---

## 1) الصورة الكبيرة

```mermaid
flowchart LR
    C["Client<br/>(Apidog / SPA / Mobile)"] -->|HTTP JSON| API

    subgraph API["AuthLab.Api (ASP.NET Core)"]
        direction TB
        EP["MapIdentityApi<br/>/identity/register, /login, /refresh, /manage/*"]
        ME["GET /me<br/>RequireAuthorization()"]
        AUTH["Bearer scheme<br/>(opaque token)"]
        DP["Data Protection<br/>(بيشفّر ويفك التشفير)"]
        UM["UserManager / SignInManager"]
        EP --> UM
        ME --> AUTH --> DP
        EP --> DP
    end

    UM --> DB[("SQL Server Express<br/>AspNetUsers + 6 جداول")]
```

**اللي بيحصل فعلاً:** مفيش كود login بتاعنا. `MapIdentityApi` بيطلّع الـ endpoints،
و`UserManager`/`SignInManager` بيتعاملوا مع الـ DB، و**الـ token نفسه مش في الـ DB**
— هو ticket متشفّر بالـ Data Protection والـ client بيحتفظ بيه.

---

## 2) الملفات في المشروع

| الملف | بيعمل إيه |
|---|---|
| `src/AuthLab.Api/Program.cs` | تسجيل Identity والـ endpoints و `/me` وإعداد الـ lockout (3 محاولات، 5 دقايق) |
| `src/AuthLab.Api/Data/AppUser.cs` | `class AppUser : IdentityUser` — فاضي دلوقتي، مكانه لو أضفنا fields |
| `src/AuthLab.Api/Data/AppDbContext.cs` | `IdentityDbContext<AppUser>` — بيعمل جداول `AspNet*` |
| `src/AuthLab.Api/Migrations/*` | migration `InitialIdentity` |
| `appsettings.Development.json` | connection string لـ `.\SQLEXPRESS` |

---

## 3) الـ flows

### Register + Login

```mermaid
sequenceDiagram
    autonumber
    participant C as Client
    participant A as /identity/*
    participant U as UserManager
    participant D as SQL Server
    participant P as Data Protection

    C->>A: POST /register {email, password}
    A->>U: CreateAsync (validators + PBKDF2 hash)
    U->>D: INSERT AspNetUsers
    A-->>C: 200

    C->>A: POST /login {email, password}
    A->>U: CheckPassword + Lockout
    U->>D: SELECT / UPDATE AccessFailedCount
    A->>P: Protect(AuthenticationTicket)
    P-->>A: opaque string (CfDJ8...)
    A-->>C: 200 {tokenType, accessToken, expiresIn, refreshToken}
```

### استخدام الـ token وبعدها Refresh

```mermaid
sequenceDiagram
    autonumber
    participant C as Client
    participant M as GET /me
    participant R as POST /refresh
    participant P as Data Protection
    participant D as SQL Server

    C->>M: Authorization: Bearer accessToken
    M->>P: Unprotect(ticket)
    Note over M,P: مفيش DB lookup في كل request
    M-->>C: 200 + claims

    C->>R: {refreshToken}
    R->>P: Unprotect(refresh ticket)
    R->>D: قارن SecurityStamp في الـ ticket بالـ DB
    alt stamp متطابق
        R-->>C: 200 + access/refresh جداد
    else stamp اتغيّر
        R-->>C: 401
    end
```

### ليه الـ revocation خشن

```mermaid
flowchart TD
    A["حد سرق access + refresh"] --> B{"تعمل إيه؟"}
    B -->|"تغيّر الباسورد / SecurityStamp"| C["refresh القديم بيتحرق 401"]
    C --> D["لكن access القديم يفضل شغّال لحد expiry"]
    B -->|"تلغي token واحد بس"| E["غير ممكن هنا<br/>مفيش جدول tokens"]
    C --> F["وكمان بيقتل كل أجهزة اليوزر"]
```

---

## 4) الـ endpoints اللي بنجرّبها

| Method | Path | ملاحظة |
|---|---|---|
| POST | `/identity/register` | `{email, password}` |
| POST | `/identity/login` | بيرجّع bearer token (من غير `useCookies`) |
| POST | `/identity/refresh` | `{refreshToken}` |
| POST | `/identity/manage/info` | محمي. بنستخدمه لتغيير الباسورد (`oldPassword`/`newPassword`) |
| GET | `/me` | endpoint بتاعنا، بيرجّع الـ claims |
| POST | `/auth/register` | register بتاعنا: `{email, password, displayName}` (قسم 9) |

فيه endpoints تانية (`confirmEmail`, `forgotPassword`, `resetPassword`, `manage/2fa`…) — مش بنجرّبها هنا.
الـ email sender مش متسجّل، فالـ endpoints المرتبطة بالإيميل مش هتشتغل **(افتراض، متجرّبتش)**.

---

## 5) اللي هنتعلمه (وإزاي بنشوفه)

| # | الدرس | إزاي تشوفه | النتيجة المتوقعة |
|---|---|---|---|
| 1 | الـ token مش JWT | `1.2 Login` | مفيش نقط، بيبدأ بـ `CfDJ8` بدل `eyJ` |
| 2 | الـ access token فيه الـ claims و `SecurityStamp` | `2.2 /me` | الـ claims راجعة من فك التشفير، مش من الـ DB |
| 3 | الـ refresh مش متخزّن | استعلم `SELECT COUNT(*) FROM AspNetUserTokens` | `0` |
| 4 | مفيش rotation ولا reuse detection | `3.2` | الـ refresh القديم لسه `200` |
| 5 | الـ revocation بيحصل بتغيير الـ stamp | folder 4 | refresh القديم `401`، access القديم `200` |
| 6 | الـ login مش بيسرّب وجود اليوزر | `5.1` و `5.2` | نفس الـ body بالظبط |
| 7 | الـ register **بيسرّب** وجود الإيميل | `5.3` | `400 DuplicateUserName` |
| 8 | الـ lockout بيرفض حتى الباسورد الصح | folder 6 | `LockedOut` بعد المحاولة التالتة |

### القالب (ليه / إمتى / إزاي / مميزات / عيوب / إيه اللي ظهر بعده)

- **ليه:** نوفّر endpoints جاهزة بدل ما كل فريق يكتب login/register من الأول.
- **إمتى:** .NET 8.
- **إزاي:** فوق `UserManager` + bearer scheme بيحمي الـ ticket بالـ Data Protection.
- **مميزات:** سريع جداً، email confirmation و reset و MFA جاهزين، صفر كود auth.
- **عيوب:** token مش JWT (microservices محتاجة نفس الـ keys)، مفيش revocation لـ token واحد،
  مفيش تحكم في الـ claims، مفيش reuse detection، الـ register بيسرّب الإيميلات.
- **اللي ظهر بعده:** JWT بتحكم كامل (Step 2) ثم refresh tokens بتتخزّن عندنا (Step 3).

---

## 6) إزاي تشغّله وتجرّبه بنفسك

### تشغيل السيرفر

```powershell
cd D:\Learning\AuthLab
dotnet run --project src/AuthLab.Api --launch-profile http
```

بيسمع على `http://localhost:5092`. الـ OpenAPI spec على `/openapi/v1.json`.
الـ DB: `Server=.\SQLEXPRESS;Database=AuthLab`، والـ migration اتطبّقت قبل كده.
لو الـ DB مش موجودة: `dotnet ef database update --project src/AuthLab.Api`.

### Apidog

الملف: `docs/AuthLab-step1.postman_collection.json` (Postman Collection v2.1 — فيه 7 folders و27 request
وـ tests جاهزة).

1. افتح Apidog، واعمل project جديد (أو افتح project موجود).
2. **Import** (من إعدادات المشروع / Import Data) واختر **Postman**، وبعدين اختار الملف.
   *(أسماء القوائم بتختلف بين إصدارات Apidog، لو مش لاقيها دوّر على "Import".)*
3. تأكد إن متغيّر `baseUrl` = `http://localhost:5092` (متضبوط افتراضياً في الـ collection).
4. شغّل الـ requests **بالترتيب** واحد واحد (عشان تشوف كل رد)، أو شغّل الـ folder كله.
5. بص على تبويب **Test results** (أو Post-processors) لكل request.

> كل test اسمه بيقول النتيجة **المتوقعة**. وجود `EXPECTED:` معناه إن السلوك ده هو بالظبط
> العيب اللي بنتعلمه (مش bug في الـ collection). مثال: `3.2` لازم يرجّع `200`.

### ملاحظات

- الـ requests بتحفظ الـ tokens في collection variables، فالترتيب مهم.
- `1.1 Register` بيعمل إيميل جديد كل مرة، فالـ collection ينفع تتشغّل أكتر من مرة.
- folder 4 بيغيّر الباسورد وبيرجّعه تاني في `4.5`.
- الـ `/identity/login` من غير `useCookies=true` بيرجّع token، ولو ضفتها المفروض يرجّع cookie **(افتراض، متجرّبتش)**.
- شغّل `SELECT COUNT(*) FROM AspNetUserTokens` بنفسك في SSMS لتجربة رقم 3 (مش HTTP).

---

## 7) حاجات مش متأكد منها / لازم تتراجع

- **مدة الـ access والـ refresh tokens الافتراضية:** الـ response بيرجّع `expiresIn: 3600`، لكن الـ default الرسمي في
  `BearerTokenOptions` بيتغيّر بين الإصدارات — راجعه من الـ docs الرسمية قبل ما تعتمد عليه.
- **الـ endpoints المرتبطة بالإيميل** (`confirmEmail`, `forgotPassword`…) لسه متجرّبتش.
- **استيراد الـ collection في Apidog:** لسه محتاج يتجرّب. الملف JSON صالح، والـ flows اللي بيمثّلها اتجرّبت بـ HTTP مباشر.
- الإعدادات (`MaxFailedAccessAttempts = 3`) خاصة بالـ lab، مش defaults.

## 8) إضافة fields على جدول الـ user

الـ `AppUser` بقى فيه 3 fields زيادة:

| Field | النوع | ملاحظة |
|---|---|---|
| `DisplayName` | `string?` (حد أقصى 100) | nullable |
| `CreatedAtUtc` | `DateTime` | الـ DB بيملّيه (`SYSUTCDATETIME()`) |
| `IsActive` | `bool` | default = `true` |

```mermaid
flowchart LR
    R["POST /identity/register<br/>{email, password, displayName, isActive:false}"] --> DTO["RegisterRequest<br/>(Email + Password بس)"]
    DTO -->|"باقي الـ JSON بيتجاهل"| U["new AppUser()<br/>DisplayName = null, IsActive = true"]
    U --> DB[("AspNetUsers<br/>CreatedAtUtc = default من الـ DB")]
```

**اللي اتجرّب:**
- التسجيل بـ `displayName` و`isActive:false` رجّع `200` من غير أي error، لكن في الـ DB فضل `DisplayName = NULL` و`IsActive = 1`. يعني الـ endpoint **بيتجاهل** الـ fields الزيادة بصمت، مش بيرفضها.
- الـ `/me` مفيهوش claims للـ fields الجديدة، و`/identity/manage/info` بيرجّع `email` و`isEmailConfirmed` بس.
- تجاهل الـ field سببه إن الـ request DTO بتاع `MapIdentityApi` ملوش غير Email وPassword، **مش** إن الـ column nullable. الـ nullable/default بيحلّوا مشكلة تانية: الصفوف الموجودة وقت الـ migration.

**مصيدة في الـ migration:** EF ولّد `IsActive` بـ `defaultValue: false`، يعني اليوزرز القدام كانوا هيتحوّلوا لـ inactive. اتعدّل يدوياً لـ `true` قبل التطبيق. دايماً اقرا الـ migration قبل `database update`.
وكمان `CreatedAtUtc` للصفوف القديمة هو وقت الـ migration مش وقت إنشائهم الحقيقي.

**الحل الحقيقي لملء الـ fields:** endpoint register بتاعنا فوق `UserManager`، وده القسم الجاي.

## 9) Register بتاعنا: `POST /auth/register`

الكود في `src/AuthLab.Api/Auth/AuthEndpoints.cs`، وبيتنادى بسطر واحد في `Program.cs`. مش محتاج `AddIdentityCore`:
`AddIdentityApiEndpoints` أصلاً بيسجّل `UserManager<AppUser>`.

```mermaid
sequenceDiagram
    autonumber
    participant C as Client
    participant E as POST /auth/register
    participant U as UserManager
    participant D as SQL Server

    C->>E: {email, password, displayName, isActive:false}
    Note over E: الـ DTO فيه 3 fields بس، isActive بيتجاهل
    E->>E: trim + validate (email, password، displayName ≤ 100)
    alt validation فشل
        E-->>C: 400 {errors}
    else
        E->>U: CreateAsync(user, password)
        U->>U: password validators + PBKDF2 hash + uniqueness
        U->>D: INSERT AspNetUsers
        U-->>E: IdentityResult
        E-->>C: 201 {id, email, displayName, createdAtUtc} أو 400 {errors}
    end
```

**اللي اتجرّب (HTTP حقيقي):**

| الحالة | النتيجة |
|---|---|
| تسجيل سليم، بمسافات حوالين الإيميل والاسم و`isActive:false` | `201`، الاسم اتخزّن `Ahmed` (متقصوص)، و`IsActive=1` في الـ DB |
| login بنفس اليوزر من `/identity/login` | `200` (نفس الـ hash، نفس الـ `UserManager`) |
| إيميل مكرر | `400 DuplicateUserName` |
| باسورد ضعيف | `400` بأربع قواعد (`PasswordTooShort`…) |
| إيميل غلط | `400 InvalidEmail` |
| باسورد ناقص واسم فاضي | `400` بالـ error الاتنين |
| `DisplayName` أطول من 100 | `400 InvalidDisplayName`، قبل ما EF يرمي exception |
| JSON مكسور | `400` (في Development بيظهر stack trace لأن الـ developer exception page شغّالة؛ ده مش بيحصل في Production) |

**الدروس:**
- **Mass assignment:** الـ DTO فيه 3 fields بس. لو كان بيستقبل `AppUser` نفسه، أي client كان يقدر يبعت `isActive` أو `emailConfirmed`.
- **ليه `UserManager.CreateAsync` مش `DbContext`:** هو اللي بيعمل الـ hashing والـ validators والـ normalization (`NormalizedEmail`) والـ SecurityStamp.
- **شكل الأخطاء متطابق مع `MapIdentityApi`** (`errors: { Code: [..] }`)، عشان الـ client يتعامل مع الاتنين بنفس الطريقة.
- **الـ enumeration لسه موجود:** الإيميل المكرر بيرجّع `400 DuplicateUserName`. الحل الحقيقي (رد واحد دايماً + إيميل تأكيد) في Step 7، ومحتاج email sender.
- **مفيش حاجة هنا بتمنع التسجيل المتكرر** (rate limiting): Step 7.

## 10) الـ OpenAPI spec في Apidog

الملف `docs/AuthLab.openapi.json` متصدَّر من `/openapi/v1.json` بتاع التطبيق (OpenAPI 3.1). في Apidog: **Import ← OpenAPI/Swagger**.
بيدّيك الـ endpoints كلها مع الـ schemas، بدل requests بس زي الـ collection. الاتنين مكمّلين لبعض: الـ spec للتوثيق والـ schemas، والـ collection للـ flows والـ tests.

**الـ fields الجديدة بتظهر فين:**

| Field | الـ request (`/auth/register`) | الـ response (201) | ملاحظة |
|---|---|---|---|
| `displayName` | ✅ مطلوب | ✅ | |
| `createdAtUtc` | ❌ | ✅ | الـ DB بيملّيه |
| `isActive` | ❌ | ❌ | **مفيش endpoint بيعرضه أو بيعدّله لسه** |

**مصيدة اتصلّحت:** الـ record بتاعي كان اسمه `RegisterRequest`، نفس اسم الـ schema بتاع `MapIdentityApi`، فالـ OpenAPI دمجهم
في schema واحدة (`email` و`password` بس)، و`displayName` كان هيختفي من Apidog والرد كان بيتوصف `200 OK` بدل `201`.
اتغيّر الاسم لـ `RegisterAccountRequest`، وأضفنا `.Produces<RegisterAccountResponse>(201)` و`.ProducesValidationProblem()`.
**الدرس:** الـ spec اللي بيتولّد تلقائي لازم يتراجع، مش بيتصدّق.

لو عدّلت أي endpoint، شغّل التطبيق وصدّر الـ spec تاني.

## 11) اللي بعد كده

`step-2-jwt`: `AddIdentityCore` + `AddRoles` + login endpoint بيصدر JWT (HS256 ثم RS256).
