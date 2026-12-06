# Giriş, kayıt ve yetkilendirme — Tasarım

**Tarih:** 1 Aralık 2026
**Branch:** `feat/auth` (`feat/transfers` üstünde)
**Durum:** Kullanıcı tasarımı bölüm bölüm onayladı.

## 1. Amaç ve kapsam

- İki tür kullanıcı var: **müşteri** ve **personel**.
- Müşteri kendi kayıt olur (ad, soyad, e-posta, şifre) ve yalnız kendi verisini görür ve yönetir.
- Personel bugünkü ekranların tamamını kullanır.
- Oturum, cookie tabanlı ASP.NET Core authentication ile tutulur.

**Kapsam dışı:** e-posta doğrulama, şifre sıfırlama, şifre değiştirme, iki adımlı doğrulama, personelin açtığı müşteriye giriş bilgisi verme, personel yönetimi ekranı, oturumu sunucu tarafında iptal etme listesi.

## 2. Domain

### 2.1. `User` (`NovaBank.Domain.Users`)

| Alan | Tip | Kural |
| --- | --- | --- |
| `Id` | `Guid` | |
| `Email` | `string` | `Customer.NormalizeEmail` ile aynı normalize; benzersiz |
| `PasswordHash` | `string` | Boş olamaz |
| `Role` | `UserRole` (`Customer`, `Staff`) | |
| `CustomerId` | `Guid?` | `Customer` rolünde zorunlu ve benzersiz; `Staff` rolünde null |
| `FailedLoginCount` | `int` | |
| `LockedUntil` | `DateTimeOffset?` | |
| `CreatedAt` | `DateTimeOffset` | |

- `User.CreateCustomer(Guid customerId, string email, string passwordHash, DateTimeOffset now)` ve `User.CreateStaff(string email, string passwordHash, DateTimeOffset now)`.
- `MaxFailedLogins = 5`, `LockoutDuration = 15 dakika`.
- `bool IsLockedOut(DateTimeOffset now)`: `LockedUntil > now` ise kilitlidir.
- `void RecordFailedLogin(DateTimeOffset now)`:
  - Önceki kilidin süresi dolduysa sayaç sıfırdan başlar.
  - Sayaç artar; 5'e ulaşınca `LockedUntil = now + 15 dk` olur ve sayaç sıfırlanır.
- `void RecordSuccessfulLogin()`: sayacı ve kilidi sıfırlar.

## 3. Veritabanı (migration `AddUsers`)

`users` tablosu:
- `id uuid PK`
- `email varchar(254)`, unique `ix_users_email`
- `password_hash text`
- `role varchar(20)`
- `customer_id uuid NULL`, FK → `customers`, `Restrict`; unique `ix_users_customer_id`
- `failed_login_count int`
- `locked_until timestamptz NULL`
- `created_at timestamptz`
- CHECK `ck_users_role_customer`: `(role = 'Customer' AND customer_id IS NOT NULL) OR (role = 'Staff' AND customer_id IS NULL)`

`idempotency_keys.key` sütunu `varchar(140)` olur. Saklanan değer `{userId:N}:{istemci anahtarı}` (32 + 1 + 100 karakter).

## 4. Uygulama katmanı

### 4.1. Arayüzler

- `IPasswordHasher` (`string Hash(string password)`, `bool Verify(string hash, string password)`): Infrastructure'da `Microsoft.AspNetCore.Identity.PasswordHasher<object>` ile uygulanır (PBKDF2, paket `Microsoft.Extensions.Identity.Core` 8.x).
- `IUserRepository`: `FindByEmailAsync`, `FindAsync`, `Add`, `EmailExistsAsync`, `AnyStaffAsync`.
- `ICurrentUser` (`Guid UserId`, `UserRole Role`, `Guid? CustomerId`, `bool IsStaff`): API'de `HttpContext.User` claim'lerinden okunur. Oturum yoksa `UserId` erişimi `InvalidOperationException` fırlatır; oturumsuz adreslerde kullanılmaz.

### 4.2. `AccessPolicy` (Application)

- `void EnsureCanAccessCustomer(Guid customerId)`: personel her zaman geçer. Müşteri ise `customerId` kendi Id'si değilse `CustomerErrors.NotFound()` (404, `7232`) fırlatır.
- `void EnsureCanAccessAccount(Account account)`: müşteri, hesap kendisinin değilse `AccountErrors.NotFound()` (404, `7557`) alır.
- Hesap kilitlenmeden önce de sonra da (kilitli okumayla gelen hesapta) kontrol edilir; başkasının hesabı için hiçbir değişiklik yapılmaz.

Servislere eklenen kontroller:

| Servis metodu | Kontrol |
| --- | --- |
| `CustomerService.GetAsync` | `EnsureCanAccessCustomer` |
| `CustomerService.CreateAsync`, `ListAsync` | Yalnız personel (controller rolü) |
| `AccountService.OpenAsync`, `ListAsync` | `EnsureCanAccessCustomer` |
| `AccountService.GetAsync`, `CloseAsync` | `EnsureCanAccessAccount` |
| `TransactionService.ListAsync`, `WithdrawAsync` | `EnsureCanAccessAccount` |
| `TransactionService.DepositAsync` | Yalnız personel (controller rolü) |
| `TransferService.TransferAsync` | Gönderen hesapta `EnsureCanAccessAccount`; alıcı herhangi bir hesap olabilir |

Idempotency: `IdempotencyGuard` saklama anahtarını `{currentUser.UserId:N}:{key}` yapar. Farklı kullanıcıların aynı anahtarı birbirini etkilemez.

### 4.3. `AuthService`

- `RegisterAsync(RegisterRequest)`:
  - Tek işlemde `Customer` ve `User` oluşturur.
  - E-posta `customers` veya `users` tablosunda varsa 409, `7233`.
  - Eşzamanlı aynı e-posta isteğini unique index'ler yakalar; o da `7233` olur.
- `LoginAsync(LoginRequest)`:
  - E-posta normalize edilir, kullanıcı aranır.
  - Kullanıcı yoksa sahte bir hash doğrulanır (süre farkı olmasın) ve `InvalidCredentials` fırlatılır.
  - Kilitliyse şifreye bakılmadan `InvalidCredentials` fırlatılır.
  - Şifre yanlışsa `RecordFailedLogin` ile kaydedilir, sonra `InvalidCredentials` fırlatılır.
  - Doğruysa `RecordSuccessfulLogin` çağrılır ve `MeDto` döner.
  - Satır `FOR UPDATE` ile okunur; eşzamanlı yanlış denemeler sayacı kaçırmaz.
- `GetMeAsync()`: `MeDto(Id, Email, Role, CustomerId, FirstName?, LastName?)`; ad ve soyad yalnız müşteride dolu.
- `EnsureBootstrapStaffAsync(email, password)`: hiç personel yoksa oluşturur. Ayar yoksa hiçbir şey yapmaz.

### 4.4. Validator'lar

- `RegisterRequest(FirstName, LastName, Email, Password)`:
  - Ad, soyad ve e-posta için `CreateCustomerRequestValidator` ile aynı kurallar ve mesajlar.
  - Şifre:
    - Boşsa "Şifre zorunludur."
    - 12 karakterden kısaysa "Şifre en az 12 karakter olmalıdır."
    - 128 karakterden uzunsa "Şifre en çok 128 karakter olabilir."
    - Normalize e-postayla aynıysa (büyük/küçük harf farkı gözetilmez) "Şifre e-posta adresiyle aynı olamaz."
- `LoginRequest(Email, Password)`: boş alan için "E-posta zorunludur." / "Şifre zorunludur." Biçim kontrolü yapılmaz, hatalı bilgiler `7234` döner.

## 5. API

### 5.1. Adresler

| Adres | Oturum | Başarılı cevap |
| --- | --- | --- |
| `POST /api/auth/register` | Gerekmez | 201, `MeDto`, mesaj "Kayıt tamamlandı." Cookie yazılır. |
| `POST /api/auth/login` | Gerekmez | 200, `MeDto`, mesaj "Giriş yapıldı." Cookie yazılır. |
| `POST /api/auth/logout` | Gerekmez (oturum yoksa da 204) | 204. Cookie silinir. |
| `GET /api/auth/me` | Gerekir | 200, `MeDto` |
| `/health` | Gerekmez | Değişmez |
| Diğer tüm `/api` adresleri | Gerekir | Aşağıdaki yetki tablosu |

### 5.2. Cookie

- Ad: `novabank.session`.
- `HttpOnly`, `SameSite=Strict`, `Path=/`.
- `SecurePolicy`: Development ve test ortamında `SameAsRequest`, diğer ortamlarda `Always`.
- `ExpireTimeSpan` 30 dakika, `SlidingExpiration = true`.
- Claim'ler: `sub` (user id), `role`, `customer_id` (müşteride).
- Yönlendirme yerine `ProblemDetails` döner:
  - 401, `7236`, "Oturum açmanız gerekiyor."
  - 403, `7237`, "Bu işlem için yetkiniz yok."

### 5.3. CSRF

- `GET`, `HEAD` ve `OPTIONS` dışındaki tüm isteklerde `X-NovaBank-Csrf: 1` başlığı zorunludur. Yoksa 403, `7238`, "İstek doğrulanamadı."
- Kontrol, authentication'dan önce bir middleware'de yapılır. Kayıt ve giriş de dahildir (login CSRF'e karşı).

### 5.4. Rate limit

- `register` ve `login` adreslerine IP başına sabit pencere uygulanır. Sınır ayardan okunur: `Auth:RateLimit:PermitPerMinute`, varsayılan 10.
- Aşılırsa 429, `7235`, "Çok fazla deneme yaptınız. Lütfen biraz sonra tekrar deneyin."

### 5.5. Yetki tablosu

| Adres | Oturumsuz | Müşteri | Personel |
| --- | --- | --- | --- |
| `GET /api/customers` | 401 | 403 | ✓ |
| `POST /api/customers` | 401 | 403 | ✓ |
| `GET /api/customers/{id}` | 401 | kendisi ✓, başkası 404 | ✓ |
| `GET/POST /api/customers/{id}/accounts` | 401 | kendisi ✓, başkası 404 | ✓ |
| `GET /api/accounts/{id}`, `/transactions` | 401 | kendi hesabı ✓, başkası 404 | ✓ |
| `POST /api/accounts/{id}/close` | 401 | kendi hesabı ✓, başkası 404 | ✓ |
| `POST /api/accounts/{id}/deposit` | 401 | 403 | ✓ |
| `POST /api/accounts/{id}/withdraw` | 401 | kendi hesabı ✓, başkası 404 | ✓ |
| `POST /api/accounts/{id}/transfers` | 401 | kendi hesabından ✓, başkasından 404 | ✓ |

### 5.6. Hata kodları

| Kod | HTTP | Mesaj |
| --- | --- | --- |
| `7234` | 401 | E-posta veya şifre hatalı. |
| `7235` | 429 | Çok fazla deneme yaptınız. Lütfen biraz sonra tekrar deneyin. |
| `7236` | 401 | Oturum açmanız gerekiyor. |
| `7237` | 403 | Bu işlem için yetkiniz yok. |
| `7238` | 403 | İstek doğrulanamadı. |

### 5.7. İlk personel

- `Auth:BootstrapStaff:Email` ve `Auth:BootstrapStaff:Password` ayarları doluysa, başlangıçta hiç personel yoksa bu bilgilerle personel oluşturulur.
- `appsettings.Development.json`: `admin@novabank.local` / `NovaBank-Dev-2026!` (yalnız yerel geliştirme).
- Production ayar dosyasında bu ayar yoktur.

## 6. Frontend

- `/giris` ve `/kayit` sayfaları (giriş yapmış kullanıcı bu sayfalara gelirse ana sayfaya yönlenir).
- `AuthProvider` ve `useAuth()`:
  - Açılışta `GET /api/auth/me` çağrılır. Beklerken iskelet gösterilir.
  - 401 gelirse kullanıcı `/giris?next=<gidilecek yol>` adresine yönlenir.
- `client.ts`:
  - Her POST'a `X-NovaBank-Csrf: 1` başlığı eklenir.
  - `/api/auth/*` dışındaki bir istek 401 alırsa "oturum düştü" olayı yayınlanır. `AuthProvider` girişe "Oturumun sona erdi, tekrar giriş yap." mesajıyla yönlendirir.
  - `next` yalnız `/` ile başlayan ve `//` ile başlamayan yolları kabul eder (open redirect yok).
- Personel: bugünkü ekranlar.
- Müşteri:
  - `/` adresi `/customers/{customerId}`'ye yönlenir.
  - "Müşteriler" bağlantısı ve "Yeni müşteri" yok.
  - "Para yatır" butonu görünmez.
  - Başka müşterinin sayfası 404 verdiği için "Müşteri bulunamadı" görünür.
- Üst bar: ad soyad (personelde e-posta), rol rozeti, "Çıkış yap".
- Kayıt formu: şifrede göster/gizle ve "En az 12 karakter" ipucu; sunucu alan hataları alanların altında gösterilir.

## 7. Testler

- **Domain:** `User` oluşturma kuralları, kilit sayacı (4 hata kilitlemez, 5. kilitler, süre dolunca sayaç sıfırlanır, başarılı giriş sıfırlar).
- **Application:**
  - `RegisterRequestValidator`: 11/12/128/129 karakter, e-postayla aynı şifre.
  - `AccessPolicy`: personel, kendisi, başkası.
- **Integration:**
  - Kayıt + me + çıkış; çıkıştan sonra eski cookie 401 alır.
  - Giriş başarı/hata; olmayan e-posta, yanlış şifre ve kilitli hesap aynı gövde ve kodu döner.
  - 5 yanlışta kilitlenme ve kilitliyken doğru şifrenin de reddedilmesi.
  - Rate limit 429 (düşük limitli ayrı fixture).
  - CSRF başlığı olmadan 403.
  - Cookie bayrakları (`httponly`, `samesite=strict`).
  - Yetki tablosunun tamamı.
  - Idempotency anahtarının kullanıcıya özel olması.
  - Bootstrap personelin bir kez oluşması.
- Mevcut testler personel olarak oturum açmış client ile çalışır.
- **E2E:**
  - Mevcut testler personel girişiyle başlar.
  - Yeni testler: kayıt → hesap aç → kendi ekranı; müşteride yatır butonu yok; başkasının sayfası bulunamadı; yanlış şifre mesajı; çıkış; oturum düşünce girişe dönüş.

## 8. Kabul ölçütleri

- Tüm backend ve E2E testleri yeşil.
- Oturumsuz hiçbir iş adresine erişilemiyor.
- Müşteri başka müşterinin verisini göremiyor ve değiştiremiyor.
- Güvenlik incelemesinde kritik veya önemli bulgu kalmıyor.
