# Havale (transfer) ve Idempotency-Key — Tasarım

**Tarih:** 30 Kasım 2026
**Branch:** `feat/transfers` (`fix/amount-boundaries` üstünde)
**Durum:** Kullanıcı tasarımı bölüm bölüm onayladı.

## 1. Amaç ve kapsam

- Bir hesaptan, alıcının **IBAN**'ı yazılarak herhangi bir NovaBank hesabına para gönderilebilir (başka müşterinin hesabı da olabilir).
- İki hesabın para birimi **aynı olmalıdır**; farklıysa havale reddedilir. Kur çevirisi yoktur.
- Havaleye isteğe bağlı **açıklama** yazılabilir (en çok 140 karakter).
- **Idempotency-Key** başlığı havale, para yatırma ve para çekmede **zorunludur**. Aynı istek tekrar gelirse işlem ikinci kez yapılmaz.
- Frontend'e havale dialogu, hareket listesinde havale satırları ve belirsiz hatalarda güvenli "Tekrar dene" eklenir.

**Kapsam dışı:** kimlik doğrulama/sahiplik kontrolü (login işi), kur çevirisi, başka bankaya havale, eski idempotency kayıtlarının temizlenmesi, havale iptali.

## 2. Domain

### 2.1. `AccountTransactionType`

`Deposit`, `Withdrawal`'a ek olarak `TransferOut` (giden) ve `TransferIn` (gelen).

### 2.2. `AccountTransaction` yeni alanları

| Alan | Tip | Açıklama |
| --- | --- | --- |
| `TransferId` | `Guid?` | Havalenin iki satırını bağlar. Yatırma/çekmede null. |
| `CounterpartyIban` | `Iban?` | Giden satırda alıcının, gelen satırda gönderenin IBAN'ı. Yatırma/çekmede null. |
| `Description` | `string?` | En çok 140 karakter; iki satıra da aynısı yazılır. Boş/yalnız boşluk ise null. |

### 2.3. `Account.TransferTo`

```csharp
public TransferResult TransferTo(Account to, decimal amount, string? description, DateTimeOffset now)
```

- Başarılıysa gönderenin bakiyesi düşer, alıcınınki artar; aynı `TransferId` ile `TransferOut` ve `TransferIn` satırları oluşur. Her satırın `BalanceAfter` değeri kendi hesabının yeni bakiyesidir.
- Reddedilirse **hiçbir bakiye değişmez** ve sonuç reddin nedenini taşır:
  - `InsufficientBalance`: tutar gönderenin bakiyesinden büyük.
  - `MaxBalanceExceeded`: alıcının bakiyesi `Account.MaxBalance`'ı aşar.
- `TransferResult`: durum (`Succeeded`, `InsufficientBalance`, `MaxBalanceExceeded`) ve başarılıysa `Outgoing` ile `Incoming` hareketleri.
- Şu durumlar programlama hatasıdır (servis önceden yakalar) ve exception fırlatır: hesaplardan biri kapalı, iki hesap aynı, para birimleri farklı, tutar geçersiz (`IsValidTransactionAmount`), açıklama 140 karakterden uzun.

## 3. Veritabanı (tek migration: `AddTransfersAndIdempotency`)

`account_transactions`:
- `transfer_id uuid NULL` + index `ix_account_transactions_transfer_id`.
- `counterparty_iban varchar(26) NULL`.
- `description varchar(140) NULL`.
- `type` sütunu `varchar(20)` kalır (`TransferOut` 11 karakter).

Yeni `idempotency_keys` tablosu:

| Sütun | Tip | Açıklama |
| --- | --- | --- |
| `key` | `varchar(100)` PK | İstemcinin gönderdiği anahtar. |
| `request_hash` | `varchar(64)` | İsteğin SHA-256 parmak izi (hex). |
| `response_json` | `text` NULL | Başarılı cevabın `TransactionDto` JSON'u. |
| `created_at` | `timestamptz` | Kayıt zamanı. |

Kayıtlar şimdilik silinmez; temizleme ayrı bir iştir.

## 4. Uygulama katmanı

### 4.1. Idempotency (`IIdempotencyStore`)

Parmak izi = SHA-256(`işlem adı` + `hesap id` + istek gövdesinin normalize edilmiş hali). İşlem adları: `deposit`, `withdraw`, `transfer`. Tutar `0.00` biçiminde (2 ondalık, invariant), IBAN boşluksuz büyük harf, açıklama kırpılmış haliyle hash'e girer. Böylece `100` ile `100.00` aynı istek sayılır.

Akış, para işleminin **aynı veritabanı işlemi** içinde çalışır:

1. İşlem açılır.
2. `INSERT INTO idempotency_keys (key, request_hash, created_at) ... ON CONFLICT (key) DO NOTHING` çalıştırılır.
   - Aynı anahtarla eşzamanlı bir istek henüz bitmediyse PostgreSQL bu satırda bekletir.
3. Satır eklendiyse (anahtar yeni): para işlemi yapılır, `response_json` yazılır, commit edilir.
   - Para işlemi iş hatasıyla reddedilirse işlem geri alınır; anahtar da silinmiş olur ve aynı anahtarla tekrar denenebilir.
4. Satır eklenmediyse (anahtar var): kayıt okunur.
   - `request_hash` farklıysa → `422`, `7563`.
   - Aynıysa → kayıtlı `TransactionDto` döner; işlem tekrarlanmaz. Sonuç "tekrar" olarak işaretlenir.

Servisler sonucu `IdempotentResult<TransactionDto>` (değer + `Replayed`) olarak döner.

### 4.2. `TransferService.TransferAsync(fromAccountId, idempotencyKey, TransferRequest)`

1. İşlem açılır; idempotency adımı (4.1).
2. Gönderen hesap yoksa `404/7557`. Alıcı IBAN ile bulunur; yoksa `404/7560`.
3. Aynı hesapsa `400/7561`.
4. İki hesap **Id'ye göre artan sırayla** `FOR UPDATE` ile kilitlenir (A→B ve B→A eşzamanlı havalelerinde deadlock olmaması için). Kilitten sonra durumlar yeniden okunur.
5. Gönderen kapalıysa `409/7556 "Hesap kapalı."`; alıcı kapalıysa `409/7556 "Alıcı hesap kapalı."`.
6. Para birimleri farklıysa `409/7562`.
7. `TransferTo` çağrılır; `InsufficientBalance` → `409/7555`, `MaxBalanceExceeded` → `409/7559 "Alıcı hesap bakiyesi üst sınırı aşılır."`.
8. İki hareket ve idempotency cevabı yazılır, commit edilir. Gönderenin `TransactionDto`'su döner.

`TransactionService` (yatırma/çekme) da aynı idempotency adımını kullanır.

### 4.3. `TransferRequest` ve validator

`TransferRequest(string ToIban, decimal Amount, string? Description)`

- `ToIban`: boşluklar atılıp büyük harfe çevrildikten sonra `Iban` geçerliliği.
- `Amount`: mevcut `Account.IsValidTransactionAmount` kuralı.
- `Description`: kırpıldıktan sonra en çok 140 karakter.

### 4.4. `TransactionDto`

`TransferId`, `CounterpartyIban`, `Description` alanları eklenir (yatırma/çekmede null).

## 5. API

`POST /api/accounts/{accountId}/transfers`

- Başlık: `Idempotency-Key` (zorunlu).
- Gövde: `{ "toIban": "TR...", "amount": 150.00, "description": "Kira" }`.
- Başarı: `200`, `ApiResponse<TransactionDto>`, mesaj `"Havale yapıldı."`.
- Tekrarlanan istekte cevap aynıdır, ek olarak `Idempotent-Replayed: true` başlığı döner.

`Idempotency-Key` başlığı yatırma (`/deposit`) ve çekme (`/withdraw`) için de zorunlu olur. Başlık yok, boş, 100 karakterden uzun veya yazdırılabilir ASCII dışı karakter içeriyorsa `400/7000`, alan hatası anahtarı `Idempotency-Key`.

### 5.1. Hata tablosu

| Durum | HTTP | Kod | Mesaj |
| --- | --- | --- | --- |
| Başlık eksik/geçersiz, gövde geçersiz | 400 | 7000 | Alan hataları |
| Gönderen hesap yok | 404 | 7557 | Hesap bulunamadı. |
| Alıcı IBAN bulunamadı | 404 | **7560** | Alıcı hesap bulunamadı. |
| Aynı hesaba havale | 400 | **7561** | Aynı hesaba havale yapılamaz. |
| Gönderen kapalı | 409 | 7556 | Hesap kapalı. |
| Alıcı kapalı | 409 | 7556 | Alıcı hesap kapalı. |
| Para birimleri farklı | 409 | **7562** | Hesapların para birimi farklı. |
| Bakiye yetersiz | 409 | 7555 | Bakiye yetersiz. |
| Alıcının bakiye sınırı aşılır | 409 | 7559 | Alıcı hesap bakiyesi üst sınırı aşılır. |
| Anahtar farklı istekle kullanılmış | 422 | **7563** | Bu Idempotency-Key farklı bir istekte kullanılmış. |

`GlobalExceptionHandler`: `7560` → 404, `7562` → 409, `7563` → 422; `7561` genel 400 koluna düşer.

**Bilinen risk:** Login olmadığı için var olan IBAN'lar 404/200 farkından anlaşılabilir. Sahiplik ve hız sınırı login işinde ele alınacak.

## 6. Frontend

- `client.ts`: `request` `idempotencyKey` seçeneği alır ve `Idempotency-Key` başlığını gönderir.
- `deposit`, `withdraw`, yeni `transfer` fonksiyonları anahtar alır.
- Anahtar, dialogdaki form değerlerine bağlıdır: değerler değişince `crypto.randomUUID()` ile yenilenir; aynı değerlerle tekrar gönderimde aynı anahtar kullanılır.
- Belirsiz hatada (zaman aşımı/5xx) dialogda **"Tekrar dene"** butonu çıkar ve aynı anahtarla gönderir. "Hareketleri kontrol et" seçeneği kalır.
- Hesap detayına **"Havale"** butonu: hesap kapalıysa veya bakiye 0 ise devre dışı.
- `TransferDialog`: alıcı IBAN (boşluklu yazılabilir), tutar (hızlı tutarlar ve önizleme), açıklama (karakter sayacı). Sunucu alan hataları ilgili alanın altında gösterilir.
- `TransactionList`: `TransferOut` → "Giden havale", `TransferIn` → "Gelen havale"; altında karşı IBAN ve varsa açıklama; işaret ve renk yöne göre.
- `types.ts`: `Transaction.type` yeni değerleri ve yeni alanları içerir.

## 7. Testler (xUnit, TDD)

- **Domain:** başarılı havale (iki bakiye, iki satır, ortak `TransferId`, `BalanceAfter`), yetersiz bakiye, alıcının üst sınırı, reddedildiğinde bakiyelerin değişmemesi, kapalı hesap, aynı hesap, farklı para birimi, geçersiz tutar, uzun açıklama.
- **Validator:** IBAN (boşluklu, küçük harfli, geçersiz), tutar sınırları, açıklama 140/141 karakter.
- **Integration (gerçek PostgreSQL):**
  - Hata tablosundaki her satır.
  - Başarılı havalede iki bakiye ve iki hareketin birlikte yazılması; iki hesabın hareket listesinde görünmesi.
  - Idempotency: ilk istek, aynı istek tekrarı (bakiye bir kez değişir, `Idempotent-Replayed`), farklı gövde (`422`), başlık yok/boş/uzun (`400`), hata alan isteğin aynı anahtarla tekrar denenebilmesi.
  - Yatırma ve çekmenin de başlık istemesi ve tekrarı.
  - Eşzamanlılık: aynı anahtarla paralel iki istek tek işlem üretir; A→B ve B→A paralel havaleleri deadlock olmadan biter ve toplam bakiye korunur.
- **E2E (Playwright for .NET):** iki müşteri arasında havale ve iki tarafın listesinde görünmesi, açıklamanın görünmesi, yetersiz bakiye ve bilinmeyen IBAN mesajları.
- Mevcut yatırma/çekme testleri `Idempotency-Key` gönderecek şekilde güncellenir.

## 8. Kabul ölçütleri

- Tüm backend ve E2E testleri yeşil.
- Hiçbir reddedilen havalede bakiye veya hareket değişmez.
- Aynı `Idempotency-Key` ile tekrarlanan istek ikinci para hareketi oluşturmaz.
- Migration `Up`/`Down` incelenmiş; `has-pending-model-changes` temiz.
