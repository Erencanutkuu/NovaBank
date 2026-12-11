# NovaBank

.NET 8 ASP.NET Core Web API için katmanlı proje iskeleti.

| Proje | Sorumluluk |
| --- | --- |
| NovaBank.Api | HTTP istekleri ve controller'lar. |
| NovaBank.Domain | İş varlıkları ve iş kuralları. Başka projeye bağımlı değildir. |
| NovaBank.Application | Kullanım senaryoları, servis arayüzleri ve DTO'lar. Domain'e bağımlıdır. |
| NovaBank.Infrastructure | Veritabanı erişimi ve dış servis entegrasyonları. Application ve Domain'e bağımlıdır. |

API, Application ve Infrastructure projelerine referans verir. PostgreSQL erişimi EF Core ile Infrastructure katmanında yapılandırılmıştır. Giriş/kayıt, müşteri, hesap, para yatırma/çekme ve havale endpoint'leri vardır; tüm iş endpoint'leri cookie oturumu ve rol/sahiplik kontrolü ile korunur.

> **Uyarı:** HTTPS, secret yönetimi, `AllowedHosts` ve dağıtım (proxy/Data Protection) yapılandırması henüz kurulmadığı için API doğrudan internete açılmamalıdır.

## EF Core ve migration nedir?

**Entity Framework Core (EF Core)**, C# nesneleri üzerinden veritabanına erişmeyi sağlayan ORM kütüphanesidir. `NovaBankDbContext`, uygulamanın veritabanı oturumudur. PostgreSQL için Npgsql sağlayıcısı kullanılır; Domain katmanı EF Core'a bağımlı değildir.

**Migration**, C# modelindeki şema değişikliklerini veritabanına uygulayan sürümlü bir dosyadır. `Up` değişikliği uygular, `Down` geri alır. Migration oluşturmak dosya üretir; `database update` bu dosyaları veritabanında çalıştırır.

İlk migration `InitialCreate`, `src/NovaBank.Infrastructure/Persistence/Migrations` altındadır. O sırada entity olmadığı için `Up` ve `Down` boştur. `AddCustomersAndAccounts` (`customers`, `accounts`), `AddAccountTransactions` (`account_transactions`), `AddAccountBalanceLimit` (bakiye üst sınırı), `AddTransfersAndIdempotency` (havale alanları ve `idempotency_keys`), `AddUsers` (`users` tablosu), `AddUserSecurityStamp` (`security_stamp` sütunu), `AddIdempotencyKeyCreatedAtIndex` (`created_at` indeksi) ve `AddAccountDailyOutgoingLimit` (`daily_outgoing_limit` sütunu) sırayla eklenmiştir.

## Yerel kurulum

.NET 8 SDK ve çalışan Docker Desktop gerekir. Komutları repository kökünde çalıştır:

```sh
dotnet tool restore
dotnet restore NovaBank.sln
docker compose up -d --wait

export ASPNETCORE_ENVIRONMENT=Development
dotnet ef database update --project src/NovaBank.Infrastructure --startup-project src/NovaBank.Api

dotnet build NovaBank.sln
dotnet run --project src/NovaBank.Api
```

Docker Compose, PostgreSQL 16'yı `localhost:5433` üzerinde başlatır. Veriler `postgres_data` volume'unda saklanır. `appsettings.Development.json` içindeki `novabank` kullanıcısı ve `novabank_dev` parolası yalnızca yerel geliştirme içindir. Başka bir PostgreSQL kullanıyorsan bağlantıyı ortam değişkeniyle değiştirebilirsin:

```sh
export ConnectionStrings__NovaBank='Host=localhost;Port=5433;Database=novabank;Username=YOUR_USER;Password=YOUR_PASSWORD'
```

Development dışındaki ortamlarda `ConnectionStrings__NovaBank` veya eşdeğer bir güvenli yapılandırma sağlanmalıdır. API başlatılırken migration otomatik uygulanmaz; yukarıdaki `database update` komutuyla açıkça uygulanır.

## Ekran (frontend)

`frontend/` klasöründe React + TypeScript + Vite uygulaması vardır. Node.js 22.12 veya üstü gerekir. API çalışırken ikinci bir terminalde:

```sh
cd frontend
npm ci        # yalnızca ilk seferde
npm run dev
```

Ekran `http://localhost:5173` adresinde açılır. Vite, `/api` isteklerini `http://localhost:5080` adresindeki API'ye iletir; başka bir adres için `NOVABANK_API` ortam değişkenini ayarla. Frontend'in yayınlanma düzeni henüz kurulmamıştır.

Tutarlar Türkçe yazılır (`1.250,50`). Para hareketi isteklerinde `Idempotency-Key` gönderilir; cevap belirsiz kalırsa ekran aynı anahtarla güvenli **Tekrar dene** seçeneği sunar.

Yerel geliştirmede (`Development`) hiç personel yoksa `appsettings.Development.json` içindeki `admin@novabank.local` / `NovaBank-Dev-2026!` bilgileriyle başlangıç personeli otomatik oluşturulur. Müşteriler `/kayit` ekranından kendi kayıt olabilir.

## Adresler

| Adres | Açıklama |
| --- | --- |
| `/health`, `/health/live` | API ayakta mı? Veritabanını kontrol etmez. |
| `/health/ready` | PostgreSQL'e erişilebiliyor mu? Erişilemezse `503`. |
| `/swagger/index.html` | Yalnızca Development ortamında. |
| `POST /api/auth/register` | Yeni müşteri kaydı oluşturur ve oturum açar (`firstName`, `lastName`, `email`, `password`). |
| `POST /api/auth/login` | E-posta ve şifreyle cookie oturumu açar (`novabank.session`). |
| `POST /api/auth/logout` | Oturumu kapatır ve sunucudaki `security_stamp`'i yenileyerek eski cookie'leri geçersiz kılar (`204`). |
| `POST /api/auth/change-password` | Şifreyi günceller (`currentPassword`, `newPassword`), diğer oturumları düşürür ve mevcut oturumu yeniler. |
| `GET /api/auth/me` | Oturumdaki kullanıcı bilgilerini döner. |
| `POST /api/customers` | Müşteri oluşturur (`Staff`): `firstName`, `lastName`, `email`. |
| `GET /api/customers` | Müşterileri en yeniden eskiye listeler (`Staff`): `page`, `pageSize`, isteğe bağlı `q` (ad, soyad veya e-posta araması). |
| `GET /api/customers/{id}` | Müşteriyi getirir (müşteri yalnızca kendini görebilir). |
| `PUT /api/customers/{id}` | Müşteri bilgilerini günceller (`Staff`): `firstName`, `lastName`, `email` (bağlı kullanıcı varsa giriş e-postası da güncellenir). |
| `POST /api/customers/{customerId}/accounts` | Hesap açar: `currency` = `TRY`, `USD` veya `EUR`. |
| `GET /api/customers/{customerId}/accounts` | Müşterinin hesaplarını listeler. |
| `GET /api/customers/{customerId}/summary` | Müşterinin açık/kapalı hesap sayısını ve para birimine göre toplam bakiyelerini döner. |
| `GET /api/accounts/{id}` | Hesabı getirir. |
| `POST /api/accounts/{id}/close` | Hesabı kapatır; bakiye 0 olmalıdır, geri açılamaz. |
| `POST /api/accounts/{id}/freeze` | Hesabı geçici olarak dondurur (para hareketleri ve limit değişimi engellenir). |
| `POST /api/accounts/{id}/unfreeze` | Dondurulmuş hesabın kilidini açar (`Staff`). |
| `PUT /api/accounts/{id}/daily-limit` | Hesabın günlük (UTC) para çekme + giden havale üst sınırını günceller (`dailyOutgoingLimit`, en çok 1.000.000). |
| `POST /api/accounts/{id}/deposit` | Para yatırır (`Staff`, zorunlu `Idempotency-Key`): `amount` (0'dan büyük, en çok 1.000.000, en çok 2 ondalık). |
| `POST /api/accounts/{id}/withdraw` | Para çeker (zorunlu `Idempotency-Key`): `amount`. |
| `POST /api/accounts/{id}/transfers` | Aynı para biriminde IBAN'a havale yapar (zorunlu `Idempotency-Key`): `toIban`, `amount`, isteğe bağlı `description` (en çok 140 karakter). |
| `GET /api/accounts/{id}/transactions` | Hareketleri en yeniden eskiye listeler: `page` (1), `pageSize` (20, en çok 100), isteğe bağlı `type` (`Deposit`/`Withdrawal`/`TransferOut`/`TransferIn`), `from`, `to`. |
| `GET /api/accounts/{id}/transactions/export` | Hesap hareketlerini UTF-8 BOM'lu CSV ekstresi olarak indirir (aynı `type`, `from`, `to` filtrelerini destekler; en çok 10.000 satır). |

`GET`, `HEAD` ve `OPTIONS` dışındaki tüm isteklerde CSRF koruması için `X-NovaBank-Csrf: 1` başlığı zorunludur.

## Cevap ve hata biçimi

- Başarı: `{ data, message?, traceId }`. Controller'lar `ApiControllerBase` yardımcılarını kullanır.
- Hata: `ProblemDetails` + `errorCode` + `traceId`.
- Doğrulama hatası: `400`, `errorCode: "7000"` ve `errors: { "alan": ["mesaj"] }`. Bozuk JSON ve yanlış tipli alanlar da aynı gövdeyle döner.

| Kod | HTTP | Anlamı |
| --- | --- | --- |
| `7000` | 400 | Doğrulama hatası |
| `7232` | 404 | Müşteri bulunamadı |
| `7233` | 409 | E-posta kayıtlı |
| `7234` | 401 | E-posta veya şifre hatalı |
| `7235` | 429 | Çok fazla deneme (rate limit) |
| `7236` | 401 | Oturum açmanız gerekiyor |
| `7237` | 403 | Bu işlem için yetkiniz yok |
| `7238` | 403 | CSRF doğrulaması başarısız |
| `7239` | 400 | Mevcut şifre hatalı |
| `7555` | 409 | Bakiye yetersiz |
| `7556` | 409 | Hesap kapalı |
| `7557` | 404 | Hesap bulunamadı |
| `7558` | 409 | Bakiyesi olan hesap kapatılamaz |
| `7559` | 409 | Hesap bakiyesi üst sınırı aşılır |
| `7560` | 404 | Alıcı hesap bulunamadı |
| `7561` | 400 | Aynı hesaba havale yapılamaz |
| `7562` | 409 | Hesapların para birimi farklı |
| `7563` | 422 | `Idempotency-Key` farklı bir istekte kullanılmış |
| `7564` | 409 | Günlük işlem limiti aşıldı |
| `7565` | 409 | Hesap dondurulmuş |
| `9000` | 500 | Beklenmeyen hata |

IBAN'lar kurgusal `99999` banka koduyla üretilir; gerçek bir bankaya ait değildir.

Yeni validator'ı Application'a `AbstractValidator<T>` olarak ekle; `AddApplication` otomatik kaydeder. Action içinde iş işleminden önce çağır:

```csharp
await validator.ValidateAndThrowAsync(request, cancellationToken);
```

## Para hareketleri

Hesabın bakiyesi ve hareket kaydı tek veritabanı işleminde yazılır. Hesabı değiştiren her işlem `IUnitOfWork.BeginAsync` ile başlar ve hesabı `FindForUpdateAsync` ile kilitleyerek okur; aynı hesaba aynı anda gelen istekler sırayla çalışır. `account_transactions` satırları değiştirilemez ve silinemez (veritabanı tetikleyicisi).

Tekrar isteği koruması `Idempotency-Key` başlığıyla sağlanır (yatırma, çekme ve havalede zorunludur). Aynı anahtar ve aynı gövdeyle gelen tekrar isteklerde işlem ikinci kez yapılmaz, kayıtlı cevap `Idempotent-Replayed: true` başlığıyla döner. Anahtarlar kullanıcı bazında ayrılır. Süresi dolan kayıtlar `IdempotencyCleanupService` tarafından arka planda silinir (`Idempotency:RetentionHours` varsayılan 24 saat, `Idempotency:CleanupIntervalMinutes` varsayılan 60 dakika).

## Loglama

Serilog ayarları `appsettings.json` içindeki `Serilog` bölümündedir. Her istek için method, path, status ve süre yazılır; `RequestId`, cevaptaki `traceId` ile aynıdır. Sorgu dizesi, gövde ve header'lar loglanmaz. Beklenmeyen hatayı `GlobalExceptionHandler` bir kez Error olarak loglar; iş ve doğrulama hataları stack trace olmadan Information seviyesindedir.

## Testler

```sh
dotnet test NovaBank.sln
```

Docker çalışmalıdır: PostgreSQL testleri geçici bir container açar, geliştirme veritabanına dokunmaz.

Ekran testleri (xUnit + Playwright) ayrı çalışır; Docker ve Node.js ister. Chromium ilk çalıştırmada indirilir. API'yi, frontend'i ve veritabanını kendisi geçici olarak başlatır:

```sh
npm ci --prefix frontend
dotnet test tests/NovaBank.E2E.Tests
```

Safari motoru için `NOVABANK_BROWSER=webkit`, Firefox için `NOVABANK_BROWSER=firefox` ortam değişkenini ayarla.

## Production ortamında çalıştırma

```sh
export ASPNETCORE_ENVIRONMENT=Production
export ConnectionStrings__NovaBank='Host=...;Database=...;Username=...;Password=...'
dotnet run --project src/NovaBank.Api --no-launch-profile
```

Bağlantı ayarı yoksa veya boşsa uygulama başlamaz. Reverse proxy arkasında güvenilen proxy IP/CIDR listesi `Networking:KnownProxies` ve `Networking:KnownNetworks` ile, oturum anahtarlarının kalıcı saklanacağı dizin `Auth:DataProtection:KeysDirectory` ile ayarlanabilir. HTTPS, secret yönetimi, `AllowedHosts` ve frontend yayınlama düzeni henüz kurulmamıştır.

## Model değiştirince

Entity sınıflarını Domain'e, `IEntityTypeConfiguration<T>` eşlemelerini Infrastructure'a ekle. Context bu eşlemeleri assembly üzerinden otomatik yükler. Ardından anlamlı bir adla yeni migration oluştur ve uygula:

```sh
export ASPNETCORE_ENVIRONMENT=Development
dotnet ef migrations add AddAccounts --project src/NovaBank.Infrastructure --startup-project src/NovaBank.Api --output-dir Persistence/Migrations
dotnet ef database update --project src/NovaBank.Infrastructure --startup-project src/NovaBank.Api
```

Oluşturulan migration dosyalarını inceleyip kaynak kontrolüne dahil et. Model ile son migration'ın uyumunu veritabanına bağlanmadan kontrol etmek için:

```sh
dotnet ef migrations has-pending-model-changes --project src/NovaBank.Infrastructure --startup-project src/NovaBank.Api -- --environment Development
```
