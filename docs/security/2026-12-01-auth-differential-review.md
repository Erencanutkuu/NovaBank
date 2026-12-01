# Differential Security Review — feat/auth

**Tarih:** 1 Aralık 2026
**Kapsam:** `feat/auth` çalışma ağacı (commit'lenmemiş), karşılaştırma `HEAD` = `c679c9a` (feat/transfers)
**Boyut:** 39 değişen + 39 yeni dosya (≈ 574+/72− değişen satır) → MEDIUM, FOCUSED strateji
**İnceleyen:** Proje geliştiricisi (bağımsız inceleme değil, kör noktalar olabilir)
**Yöntem:** Trail of Bits differential-review (triage → kod → test kapsamı → etki alanı → saldırgan modeli). Adversarial-modeler alt ajanı kullanılmadı; saldırgan modellemesi aynı oturumda yapıldı.

## 1. Özet

| Seviye | Adet |
| --- | --- |
| Critical | 0 |
| High | 0 |
| Medium | 4 |
| Low | 7 |

Yeni kimlik doğrulama ve sahiplik kontrolleri, spec §5.5'teki yetki tablosunun tamamını uyguluyor. Bu tablo `AuthorizationTests` ile uçtan uca test ediliyor: oturumsuz, sahibi olan müşteri, başka müşteri ve personel durumları; ret durumunda bakiyelerin değişmediği de kontrol ediliyor. Kalan bulgular tasarım tercihleri (enumeration ile lockout arasındaki denge) ve deployment yapılandırması (proxy, anahtar saklama) ile ilgili; bugünkü yerel kullanımda istismar edilebilir bir açık bulunmadı.

## 2. Risk sınıflandırması

| Dosya | Risk | Neden |
| --- | --- | --- |
| `Api/Auth/AuthExtensions.cs` | HIGH | Cookie, CSRF, rate limit, yetki politikası |
| `Api/Controllers/AuthController.cs` | HIGH | Giriş/kayıt/oturum |
| `Application/Auth/AuthService.cs` | HIGH | Şifre doğrulama, kilit, kayıt |
| `Application/Common/AccessPolicy.cs` + servisler | HIGH | Sahiplik (yatay yetki) |
| `Application/Common/IdempotencyGuard.cs` | HIGH | Para hareketi tekrar koruması, kullanıcı ayrımı |
| `Infrastructure/Security/PasswordHasher.cs` | HIGH | Kripto |
| `Infrastructure/.../AccountRepository.cs` (`AsNoTracking`) | MEDIUM | Eşzamanlılık davranışı |
| Migration `AddUsers` | MEDIUM | Şema, CHECK kuralı |
| Frontend `auth/*`, `pages/Login*`, `client.ts` | MEDIUM | Yönlendirme, CSRF başlığı |
| Testler, CSS | LOW | |

**Kaldırılan güvenlik kodu:** Yok. Silinen satırlar yalnızca `CreateCustomerRequestValidator`'daki kurallar; bunlar `CustomerFieldRules`'a taşındı ve aynı mesajlarla duruyor (mevcut `CustomerTests` yeşil).

## 3. Doğrulanan kontroller

- **Yatay yetki:** Tüm müşteri ve hesap adresleri, servis içinde `AccessPolicy` üzerinden geçiyor. Yetki kontrolü varlık kontrolünden önce yapılıyor, böylece başka bir kaydın var olduğu sızmıyor (`AccountService.EnsureCustomerExistsAsync`, `CustomerService.GetAsync`). Havalede gönderen hesap, alıcı veya aynı-hesap kontrolünden önce doğrulanıyor; başkasının hesabı için 7560 veya 7561 gibi bir ipucu dönmüyor.
- **Dikey yetki:** Müşteri listesi, müşteri açma ve para yatırma `[Authorize(Roles = "Staff")]` ile korunuyor; müşteri 403 alıyor (test var).
- **Rol yükseltme:** `RegisterRequest`'te rol alanı yok. Claim'ler Data Protection ile şifrelenmiş ve imzalanmış cookie'de duruyor; değiştirilemiyor.
- **Şifre saklama:** ASP.NET Identity v3 hash'i kullanılıyor (PBKDF2-HMAC-SHA512, salt, sürüm bilgili). Düz metin şifre saklanmıyor (test var).
- **Giriş hataları:** Olmayan e-posta, yanlış şifre ve kilitli hesap aynı kodu ve mesajı döndürüyor (test var). Kilit sayacı satır kilidiyle tutuluyor, eşzamanlı denemeler sayacı kaçırmıyor (test var).
- **CSRF:** `SameSite=Strict` ve özel başlık zorunlu (başlık yoksa veya yanlışsa 403, test var). Login CSRF de kapalı.
- **Cookie:** `HttpOnly`, `SameSite=Strict`; Development dışında `Secure`. `AllowInsecureHttp` varsayılan olarak kapalı.
- **Idempotency:** Anahtar `{userId}:{key}` olarak saklanıyor; kullanıcılar birbirinin cevabını göremiyor (test var). Tekrarlanan cevap aynı kullanıcıya ait olduğu için yeniden yetki kontrolü gerekmiyor.
- **Open redirect (frontend):** `safeNext` fonksiyonu `//`, `/\` ve mutlak URL'leri reddediyor (3 tarayıcıda E2E testi var).
- **Loglama:** İstek gövdesi loglanmıyor; başarısız girişte yalnız hata kodu yazılıyor, e-posta veya şifre yazılmıyor.

## 4. Bulgular

### M1 — Kayıt adresi e-postanın kayıtlı olup olmadığını söylüyor (Medium)

`POST /api/auth/register`, kayıtlı e-posta için 409 `7233` döndürüyor. Giriş ekranı bu bilgiyi bilerek gizliyor, ama kayıt ekranı aynı bilgiyi veriyor. Saldırgan dakikada 10 deneme ile (IP başına) bir e-postanın müşteri olup olmadığını öğrenebilir.
**Öneri:** E-posta doğrulama akışı gelince kayıt her durumda "e-postanı kontrol et" cevabını versin. O zamana kadar rate limit sınırlıyor. Spec'te bilinçli olarak kapsam dışı.

### M2 — Hesap kilidi hedefli hizmet engellemeye (DoS) açık (Medium)

Bir kurbanın e-postasını bilen saldırgan, 5 yanlış denemeyle hesabı 15 dakika kilitleyebilir ve bunu tekrarlayabilir. Bu, kilit mekanizmasının bilinen bir bedeli.
**Öneri:** İleride IP ile kullanıcı birlikte sayılabilir, kilit süresi kademeli artırılabilir veya CAPTCHA eklenebilir. Bugün kabul edilebilir.

### M3 — Rate limit, reverse proxy arkasında tek IP görür (Medium, deployment)

`RemoteIpAddress` ile bölümleniyor. Proxy veya load balancer arkasında tüm kullanıcılar tek IP'den gelir; dakikada 10 giriş/kayıt sınırı herkes için ortak olur ve servis fiilen kapanır. Proxy yoksa da IPv6 adresi değiştirerek sınır aşılabilir.
**Öneri:** Deployment işinde `ForwardedHeaders` (yalnız güvenilen proxy'lerden) eklenmeli; IPv6 için /64 ön ekiyle bölümleme yapılmalı.

### M4 — Çıkış, çalınmış cookie'yi sunucu tarafında geçersiz kılmıyor (Medium)

Cookie oturumu durumsuz (stateless): çıkış yalnız tarayıcıdaki cookie'yi siliyor. Ele geçirilmiş bir cookie, en fazla 30 dakika (kullanıldıkça uzayarak) geçerli kalır. `HttpOnly`, `Secure` ve `SameSite` çalınmayı zorlaştırıyor.
**Öneri:** `users` tablosuna `security_stamp` eklenip `OnValidatePrincipal` ile kontrol edilebilir. Spec'te kapsam dışı.

### L1 — Giriş isteğinde şifre uzunluğu sınırsız (Low)

`LoginRequestValidator` yalnız boşluğa bakıyor. Çok uzun bir şifre (Kestrel sınırı 30 MB) bir kez hash'lenir; PBKDF2'de HMAC anahtarı başta bir kez özetlendiği için maliyet 100.000 kat değil, tek seferliktir. Rate limit var.
**Öneri:** Giriş isteğinde de e-posta 254, şifre 128 karakter üst sınırı.

### L2 — Yanlış şifre ile olmayan e-posta arasında küçük süre farkı (Low)

Yanlış şifrede sayaç güncellendiği için ek bir veritabanı yazımı var (birkaç ms). PBKDF2 süresinin yanında gürültü içinde kalır, ama teorik bir zamanlama ipucudur.

### L3 — Data Protection anahtarları kalıcı ve paylaşımlı değil (Low, deployment)

Anahtar saklama yeri ayarlanmamış. Container yeniden başlayınca tüm oturumlar düşer; birden fazla sunucuda oturumlar çalışmaz.
**Öneri:** Deployment işinde `PersistKeysTo...` ve şifreleme ayarı.

### L4 — Geliştirme admin şifresi repoda (Low)

`appsettings.Development.json` içinde `admin@novabank.local` / `NovaBank-Dev-2026!` var. Bu bilgi yalnız Development ortamında okunuyor. Ama sunucu yanlışlıkla `ASPNETCORE_ENVIRONMENT=Development` ile çalıştırılırsa bilinen şifreli bir personel oluşur (Swagger da açılır).
**Öneri:** Development dışında bu şifreyle personel oluşturmayı reddetmek. Ayrıntı insecure-defaults raporunda.

### L5 — PBKDF2 tur sayısı OWASP önerisinin altında (Low)

.NET 8 Identity v3 varsayılanı 100.000 tur (SHA-512). OWASP 2023 önerisi 210.000.
**Öneri:** `PasswordHasherOptions.IterationCount = 210_000`. Eski hash'ler sürüm bilgisi sayesinde doğrulanmaya devam eder.

### L6 — `next` içinde kontrol karakteri (Low)

`"/\t/evil"` gibi bir değer `safeNext`'ten geçer; tarayıcı tab karakterini atınca `//evil` olur. `pushState` başka bir origin'e izin vermediği için yönlendirme olmaz, ama sayfa hata verebilir.
**Öneri:** Kontrol karakteri içeren `next` değerini reddetmek.

### L7 — Başarısız giriş denemeleri için iz kaydı yok (Low)

Loglarda yalnız `7234` kodu görünüyor; hangi hesaba saldırıldığı izlenemiyor.
**Öneri:** Kullanıcı Id'si (e-posta değil) ile güvenlik olayı logu.

## 5. Test kapsamı

- Yeni kod için Domain 9, Application 14 (validator ve AccessPolicy), Integration 26 (Auth, Authorization, Bootstrap) ve E2E 13 (×3 tarayıcı) test var.
- Testi olmayan kod yolları: L1 (uzun şifre), L6 (kontrol karakteri), Data Protection yapılandırması.

## 6. Etki alanı

- `AccountRepository.FindAsync` artık `AsNoTracking`: 3 çağıranın hepsi salt okuma. Bu değişiklik eşzamanlı havalelerde çıkan 500 hatasını düzeltti (mevcut eşzamanlılık testleri yakaladı).
- `IdempotencyGuard` saklama anahtarı değişti: eski kayıtlar artık eşleşmez. Bunlar yalnız tekrar korumasıydı; veri kaybı yok.
- `CustomerFieldRules` refactor'ü: `CreateCustomerRequestValidator` için mevcut testler yeşil.

## 7. Sonuç

Birleştirmeye engel bulgu yok. M1–M4 ve L3 deployment ya da ileriki özellik işleri; L1, L5 ve L6 küçük ve kolay iyileştirmeler.
