# Gişe — Tasarım Belgesi

> Durum: **Taslak** · Son güncelleme: 2026-10-17

Gişe; konser, tiyatro ve maç gibi etkinlikler için koltuklu bilet satan bir platformdur. Projenin teknik kalbi, satış anında binlerce kişinin aynı koltuklar için yarıştığı durumda **bir koltuğun yalnızca bir kişiye satılmasını** ve ödeme, bilet üretimi gibi adımlardan biri başarısız olduğunda **önceki adımların güvenle geri alınmasını** sağlamaktır.

---

## 1. Hedefler

**Öğrenme hedefleri**
- Saga deseni: orkestrasyon, telafi işlemleri, zaman aşımları
- Yüksek eşzamanlılıkta veri tutarlılığı: süreli koltuk kilidi, idempotency
- İki mesajlaşma modelinin farkı: **kuyruk** (RabbitMQ) ve **olay günlüğü** (Kafka)
- İlk günden test, CI/CD ve canlıya çıkış

**Kapsam dışı (şimdilik)**
- Gerçek ödeme sağlayıcısı (sahte bir sağlayıcı kullanılır)
- Çok dilli arayüz, mobil uygulama
- Etkinlik organizatörü için gelişmiş raporlama

---

## 2. Temel kararlar

| Konu | Karar | Gerekçe |
|---|---|---|
| Servis yapısı | Her servis kendi veritabanına sahip; 5 katman (Domain, Application, Persistence, Infrastructure, Api) | Telgraf'ta oturan yapı |
| Komutlar ve saga | **RabbitMQ + MassTransit** | Kuyruk, yeniden deneme, gecikmeli mesaj ve saga durum makinesi hazır |
| Olay akışı | **Kafka**, **KRaft** modunda (Zookeeper yok) | Olmuş bitmiş gerçekleri birden çok tüketiciye dağıtmak, geriye dönük okuma |
| Güvenilir mesajlaşma | **Kendi yazdığımız outbox ve inbox** (Kafka tarafı) | Desen üzerinde bilerek pratik yapmak; bkz. 2.2 |
| Ödeme | **Test sağlayıcı**; senaryolar test kart numaralarıyla seçilir | Gerçek sağlayıcı kapsam dışı; bkz. 3.2 |
| Gateway | **Apache APISIX** | Bilinen araç; istek sınırı ve route'lar kod olarak tutulur |
| Kimlik | **Keycloak**, SPA'da **PKCE'li authorization code** | Uygulama parolayı görmez (Telgraf'taki password grant dersinden) |
| Servisler arası senkron çağrı | **gRPC** (yalnızca gerektiği yerde) | Tip güvenli, hızlı; ör. Order → Catalog fiyat doğrulama |
| Veri | PostgreSQL (servis başına ayrı veritabanı), Redis, MinIO | |
| Gözlemlenebilirlik | **Elastic Stack** (loglar ve izler Elasticsearch'te, Kibana'da); altyapı panoları için **Prometheus + Grafana** | Telgraf'taki düzen; Grafana yalnızca gösterir, uyarı vermez (bkz. 3.13 ve 8) |
| Arayüz | React + Vite | |
| Test | xUnit, MassTransit test harness, **Testcontainers**, k6 | |
| CI/CD | GitHub Actions (ilk günden) | |

### 2.1 RabbitMQ mı, Kafka mı? Kural

İki altyapı bilerek birlikte kullanılıyor. Hangi mesajın nereden gideceği şu kurala göre belirlenir:

| | RabbitMQ (kuyruk) | Kafka (olay günlüğü) |
|---|---|---|
| Mesajın anlamı | **"Şunu yap"** (komut) ya da bir komutun cevabı | **"Şu oldu"** (gerçekleşmiş olay) |
| Kaç alıcı | Bir alıcı | Sıfır ya da çok alıcı; gönderen kimin dinlediğini bilmez |
| Saga'nın parçası mı | Evet | Hayır; saga'nın sonucunu dışarıya duyurur |
| Okunduktan sonra | Silinir | Saklanır; yeni bir tüketici geçmişi baştan okuyabilir |
| Örnek | `ReserveSeats`, `ProcessPayment`, `RefundPayment` | `OrderCompleted`, `TicketsIssued`, `EventPublished` |

**Kısaca:** Bir iş akışını yürüten mesajlar RabbitMQ'dan, sistemin geri kalanına "bu oldu" diyen mesajlar Kafka'dan gider. Bildirim, arama ve koltuk haritası saga'yı **yavaşlatmamalı ve bozmamalı**. Bu yüzden Kafka'yı dinlerler; e-posta gönderilemese bile satış tamamlanmış sayılır.

### 2.2 Outbox ve inbox

Desen bu projede **bilerek iki farklı şekilde** kullanılır:

| | Kafka olayları | RabbitMQ saga mesajları |
|---|---|---|
| Uygulama | **Kendimiz yazarız** | MassTransit'in hazır transactional outbox/inbox'ı |
| Neden | Deseni elle kurup her parçasını anlamak | Aynı desenin bir kütüphanede nasıl yapıldığını görüp karşılaştırmak |

**Outbox (gönderen taraf)**
- İş verisi ile olay **aynı transaction'da** `OutboxMessages` tablosuna yazılır. Olay ya veriyle birlikte kaydedilir ya hiç kaydedilmez.
- Bir arka plan işi bekleyen satırları `FOR UPDATE SKIP LOCKED` ile alır ve Kafka'ya gönderir. Böylece birden fazla kopya aynı satırı iki kez göndermez.
- Başarısız gönderim, artan bekleme süreleriyle yeniden denenir; sınır aşılınca dead-letter olarak işaretlenir ve sağlık kontrolü bunu bildirir.
- Her satır, isteğin trace bilgisini (`traceparent`) taşır; iz Kafka'nın öbür tarafında devam eder.
- İşlenmiş satırlar belli bir süre sonra temizlenir.

**Inbox (alan taraf)**
- Kafka'dan gelen mesaj önce `InboxMessages` tablosuna yazılır. `MessageId` üzerindeki **tekil indeks**, aynı mesaj iki kez gelirse ikincisinin kaydedilmesini engeller.
- Asıl iş (e-posta göndermek, koltuk stoğunu güncellemek) ayrı bir işlemci tarafından yapılır ve başarısız olursa yeniden denenir. Kafka'dan okuma ile işi yapma birbirinden ayrılır.
- Kafka offset'i, mesaj inbox'a yazıldıktan **sonra** onaylanır; arada çökme olursa mesaj yeniden gelir ve inbox tekrarı yakalar.
- **Tüketici gruptan düşerse kendini yeniden kurar** (Telgraf'ta yok, kullanıcı istedi). Kafka kısa süre yanıt vermeyince grup oturumu zaman aşımına uğrar, üye gruptan atılır ve kendiliğinden geri dönmeyebilir. 2026-11-28'de `notification-inbox-worker`'ın `ticket.events` tüketicisi böyle düştü: bir saat mesaj okumadı, bilet aktarım e-postası gitmedi, `/health/ready` yeşil kaldı (kontrol yalnızca inbox işleme döngüsünün canlılığına bakar). Her tüketici (`notification-inbox-worker`, `order-inbox-worker`, `reservation-inbox-worker`, `ticket-inbox-worker`, `audit-log-worker`) kendi bölüm atamasına bakar: `Kafka:RejoinTimeoutSeconds` (120 sn) boyunca hiçbir bölüme atanmazsa tüketiciyi bırakır ve yenisini kurar (`Kafka tüketicisi başladı` yeniden loglanır, öncesinde Warning düşer). Topic henüz yokken atama olmaması beklenen durumdur, süre sayılmaz. Sınır: bir worker'ın kopya sayısı topic bölüm sayısından (3) fazlaysa bölümsüz kalan kopya her 120 sn'de yeniden kurulur; bu projede worker'lar tek kopyadır.


**Mesajlaşma worker'larda (her servis için aynı kural, 2026-10-28)**
- API'ler (`*-api`) yalnızca HTTP'ye cevap verir ve göndereceği mesajı outbox'a yazar; hiçbir Kafka ya da RabbitMQ mesajını dinlemez.
- Mesajı göndermek ve dinlemek ayrı worker'lardadır (`src/Workers/`), her worker tek iş yapar. API çökse de mesaj akışı sürer; worker çökerse mesajlar outbox'ta ya da kuyrukta bekler, kaybolmaz.
- RabbitMQ tarafında API, MassTransit'in bus outbox'ını gönderimi kapalı olarak kullanır (`DisableDeliveryService`). RabbitMQ'ya yine bağlanır, çünkü outbox'a yazılan hedef adresleri RabbitMQ'nunkiler olmalı. Gönderimi ilgili worker yapar; API ayrı process olduğu için worker outbox'ı her `Outbox:QueryDelaySeconds` (1 sn) taramada okur.

| Servis | Worker | İşi |
|---|---|---|
| Catalog | `catalog-outbox-worker` | Kafka outbox'ını gönderir |
| Reservation | `reservation-inbox-worker` | Kafka'dan okur, inbox'a yazar ve işler (koltuk stoğu) |
| Reservation | `reservation-command-worker` | RabbitMQ: `ReserveSeats`, `ReleaseSeats`, `ConfirmSeats` |
| Order | `order-saga-worker` | Satın alma saga'sı, zaman aşımları (Quartz), Order outbox'ının gönderimi |
| Payment | `payment-command-worker` | RabbitMQ: `ProcessPayment`, `RefundPayment` (test sağlayıcısı) |
| Ticket | `ticket-command-worker` | RabbitMQ: `IssueTickets` (bilet, PDF, QR) |
| Ticket | `ticket-inbox-worker` | Kafka'dan okur, inbox'a yazar ve işler (iptal edilen etkinliğin biletleri) |
| Ticket | `ticket-outbox-worker` | Kafka outbox'ını gönderir (`TicketsIssued`) |
| Order | `order-inbox-worker` | Kafka'dan okur, inbox'a yazar ve işler (iptal edilen etkinliğin tamamlanmış siparişlerini iade eder) |
| Notification | `notification-inbox-worker` | Kafka'dan okur (`catalog.events`, `ticket.events`, `campaign.events`), inbox'a yazar ve işler (e-postalar); kampanya e-postalarını ayrı bir döngüde gönderir |
| Notification | `notification-outbox-worker` | Kafka outbox'ını gönderir (`CampaignCreated`) |
| Search | `search-sync-worker` | Arama dizinini Catalog'dan (etkinlikler) ve Reservation'dan (koltuk durumu) gRPC ile dakikada bir baştan kurar; Kafka dinlemez |
| Identity | `identity-audit-worker` | Keycloak'ın giriş ve hesap güvenliği olaylarını 30 sn'de bir okur, denetim loguna yazar; Kafka dinlemez |
| AuditLog | `audit-log-worker` | Kafka'dan okur (`logs.audit`, kim ne yaptı), denetim veritabanına (`gise_audit`) yazar; offset yazma onaylanınca ilerler, tekrar gelen satır ikinci kez yazılmaz |

Telgraf'tan farkı: orada Kafka tüketicisi API'nin içindeydi.

---

## 3. Servisler

| Servis | Sorumluluk | Veri | Dışarıya açtığı | Gönderdiği | Dinlediği |
|---|---|---|---|---|---|
| **Catalog** | Etkinlik, mekân, salon/koltuk planı, fiyat kategorisi, afiş | PostgreSQL + MinIO (afişler) | REST (okuma herkese; taslak organizatöre, yayın ve iptal admin'e), gRPC (koltuk ve fiyat) | Kafka: `EventPublished`, `EventUpdated`, `EventCancelled` | — |
| **Reservation** | Koltuk tutma (10 dk), kesinleştirme, bırakma; çift satışı önleme | PostgreSQL + Redis | REST (koltuk durumu) | RabbitMQ: `SeatsReserved`, `SeatReservationFailed`; Redis yayını: `SeatsChanged` (SeatMap) | RabbitMQ: `ReserveSeats`, `ConfirmSeats`, `ReleaseSeats`; Kafka: `EventPublished`, `EventUpdated`, `EventCancelled` |
| **Order** | Satın alma saga'sı (orkestratör) | PostgreSQL (saga durumu) | REST (sipariş oluştur/sorgula, öde) | RabbitMQ: komutlar | RabbitMQ: komut cevapları; Kafka: `EventCancelled` |
| **Payment** | Sahte ödeme sağlayıcısı; iade | PostgreSQL | — | RabbitMQ: `PaymentSucceeded`, `PaymentFailed` (iadenin cevabı beklenmez) | RabbitMQ: `ProcessPayment`, `RefundPayment` |
| **Ticket** | QR'lı PDF bilet üretimi; kapıda okutma | PostgreSQL + MinIO | REST (biletlerim, PDF indirme, kapı okutma) | RabbitMQ: `TicketsIssued`, `TicketIssueFailed`; Kafka (`ticket.events`): `TicketsIssued` | RabbitMQ: `IssueTickets`; Kafka: `EventCancelled` |
| **Notification** | E-posta ve kampanyalar | PostgreSQL (inbox, outbox, bilet sahipleri, gönderilenler, kampanyalar, aboneler) | REST (kampanyalar yalnızca admin; abonelik) | Kafka (`campaign.events`): `CampaignCreated` | Kafka: `TicketsIssued`, `EventCancelled`, `EventUpdated`, `CampaignCreated` |
| **Search** | Ana sayfadaki liste, Türkçe tam metin arama, yazarken öneri | Elasticsearch | REST (herkese açık) | — | — (Catalog'dan ve Reservation'dan gRPC ile dakikada bir alır) |
| **SeatMap** | Koltuk haritasında anlık güncelleme | — | SignalR (`/hubs/seatmap`) | — | Redis yayını: `SeatsChanged` (Reservation'dan) |
| **Audit** | Denetim kayıtları sayfası: kim, ne zaman, neyi yaptı (girişler, rol değişiklikleri, iş işlemleri) | — (kayıtlar Elasticsearch'te, `logs-gise.audit`) | REST (`/api/audit/records`, admin) | — | — |
| **HealthCheck** | Sağlık paneli: servislerin ve altyapının durumu, düşünce Slack uyarısı, admin sayfası | — (durum bellekte) | REST (`/api/system/health`, admin) | Slack webhook | — (servislerin `/health` ucunu, Kafka'nın broker, topic ve tüketici grubu durumunu ve log hattı test satırını yoklar) |
| **Identity** | Hesap hareketleri (giriş geçmişi, Keycloak olaylarının denetim loguna aktarılması) ve rol yönetimi (admin) | — (kullanıcılar ve olaylar Keycloak'ta) | REST (`/api/account/activity` giriş yapmış kullanıcı; `/api/users` admin) | — | — (Keycloak yönetim API'si) |

### 3.1 Mimari

```mermaid
flowchart LR
    SPA["React SPA"] -- "PKCE" --> KC["Keycloak"]
    SPA -- "REST" --> GW["APISIX"]
    SPA -. "SignalR" .-> SM["SeatMap"]

    GW --> CAT["Catalog"]
    GW --> RES["Reservation"]
    GW --> ORD["Order"]
    GW --> TIC["Ticket"]
    GW --> SRC["Search"]

    ORD -- "gRPC: fiyat" --> CAT
    SRC -- "gRPC: dakikada bir" --> CAT
    SRC -- "gRPC: koltuk durumu" --> RES

    ORD <==> MQ[["RabbitMQ"]]
    MQ <==> RES
    MQ <==> PAY["Payment"]
    MQ <==> TIC

    CAT & RES & ORD & TIC -- "olay" --> K{{"Kafka"}}
    K --> NOT["Notification"]
    RES -. "Redis yayını" .-> SM
```

### 3.2 Test ödeme sağlayıcısı

Payment servisi gerçek bir sağlayıcıya bağlanmaz. Sonuç, kart numarasının son dört hanesine göre belirlenir; böylece testlerde ve elle denemede her senaryo bilerek seçilebilir:

| Kart sonu | Sonuç |
|---|---|
| `0000` | Başarılı |
| `0002` | Reddedildi (yetersiz bakiye) |
| `0005` | Zaman aşımı: yanıt hiç gelmez, saga'nın zaman aşımı devreye girer |
| `0009` | İlk deneme hata verir, yeniden denemede başarılı olur |

Diğer sonlar başarılı sayılır. İade (`RefundPayment`) her zaman başarılıdır; telafi yolunun kendisini test etmek için ayrıca bir "iade başarısız" kartı eklenebilir.

`0009`'un "ilk deneme" bilgisi worker'ın belleğinde tutulur; yeniden deneme aynı process'te yapıldığı için (MassTransit retry, 1 sn sonra) yeterli.

### 3.3 Catalog: fiyatlar

Fiyat **bölüm başına** belirlenir: her bölümün bir etkinlikte tek fiyatı olur (A Blok 750 ₺, Balkon 400 ₺). Para birimi şimdilik TRY.

- `PUT /api/events/{id}/prices` listeyi bütün olarak ayarlar; listede olmayan bölümün fiyatı kalkar.
- Taslağın fiyatını sahibi olan organizatör ya da admin, yayındakinin fiyatını yalnızca admin belirler (bkz. 3.4).
- Bölüm, etkinliğin mekânına ait olmalıdır. Fiyat 0'dan büyük, en fazla 1.000.000 ₺ ve en fazla 2 ondalık basamaklı olur.
- Yayındaki etkinliğin fiyatı da değişebilir; yalnızca bundan sonraki satışları etkiler. Satılmış biletler için fark iadesi ya da ek ücret olmaz, çünkü Order fiyatı sipariş anında kendine kaydeder. Reservation fiyatları yayın anında gRPC ile alır; `EventUpdated` gelince yeniden okumalıdır.
- **Yayınlama** (`POST /api/events/{id}/publish`): yalnızca admin; taslak ya da onay bekleyen, henüz başlamamış etkinlik. Mekânın **her bölümünün** fiyatı girilmiş olmalıdır, yoksa satılamayan koltuk kalır (422, eksik bölümler `detail`'de). Yayındaki etkinlik tekrar yayınlanamaz (409).
- Yayındaki etkinlikte fiyat değişebilir ama listeden bölüm çıkarılamaz; her bölüm yine fiyatlı kalmalıdır.
- **Taslak görünürlüğü:** Taslak ve onay bekleyen etkinliğin detayını (`GET /api/events/{id}`) yalnızca sahibi olan organizatör ve admin görür; diğer herkes 404 alır. 403 dönülmez, çünkü etkinliğin var olduğunu ele verirdi. gRPC zaten yalnızca yayındaki etkinlikleri döndürür.
- Herkese açık etkinlik listesi Catalog'da değil, Search'tedir (bkz. 3.10); en düşük fiyat (`minPrice`) oraya Catalog'dan gRPC ile gelir.
- `GET /api/events/mine`: organizatörün kendi etkinlikleri, taslaklar dahil. Ön yüzde "Etkinliklerim" sayfası bunu kullanır; fiyat girme, onaya gönderme ve yayınlama etkinlik detay sayfasındadır.
- Yayınlanınca `EventPublished` olayı aynı transaction'da outbox'a yazılır (bkz. 3.5).

### 3.4 Catalog: mekân ve etkinlik yönetimi

**Mekân** (yalnızca admin; ön yüzde "Mekânlar" sayfası):

- `PUT /api/venues/{id}`: ad ve şehir her zaman değişir.
- **Şehir serbest metin değildir:** mekân formunda Türkiye'nin 81 ilinden biri açılır listeden seçilir (Türkçe alfabe sırasıyla); mekâna il adı yazılır. Liste değişmeyen referans verisi olduğu için **ön yüzde sabit** durur (`src/Client/src/lib/cities.ts`), sunucudan çekilmez; Redis ya da ayrı bir uç yoktur. Böylece "ankara", "Ankara " gibi yazım farkları Search'teki şehir filtresini ve önerilerini bölmez. Sunucu şehri yalnızca uzunluk açısından denetler (en fazla 100 karakter, mekân doğrulayıcılarında): API'yi doğrudan çağıran biri listede olmayan bir şehir yazabilir; mekân oluşturmak admin'e açık olduğu ve form listeyi zorunlu kıldığı için kabul edildi.
- `PUT /api/venues/{id}/layout`: mekân tipi ve bölüm düzeni yalnızca mekânda **hiç etkinlik yokken** (taslak dahil) değişir; varsa 422 `VENUE_HAS_EVENTS`. Fiyatlar ve Reservation'ın koltuk stoğu bölümlere bağlıdır.
- `DELETE /api/venues/{id}`: yalnızca etkinliği olmayan mekân silinir (aynı kural).
- **Mekân tipi ve bölüm yeri** (2026-12-13): her mekânın bir **tipi** (`Venue.Type`: `Hall` düz salon, `Theater` tiyatro, `ConcertHall` konser salonu, `Amphitheater` açık hava amfisi, `Arena` arena/stadyum) ve her bölümün bir **yönü** (`Section.Zone`: `Center`, `CenterLeft`, `CenterRight`, `Left`, `Right`, `BehindLeft`, `BehindRight`, `Behind`; seyircinin bakışından) ve **katı** (`Section.Level`: 0 zemin, en çok 2) vardır. Bunlar yalnızca 3D görünümü belirler (ön yüzde salonun sahnesi, katları, bölümlerin yeri); Reservation, Order ve Ticket bunları bilmez, koltuk stoğu ve fiyatlandırma değişmez. Veritabanında metin olarak durur (`venues.type`, `sections.zone`, `sections.level`; migration `AddVenueGeometry`); eski mekânlar varsayılanla (`Hall`, `Center`, 0) kalır, yani eskisi gibi düz bloklar görünür. İstek ve yanıtlarda enum'lar metindir (`"Theater"`); validator'da tip ve yön `IsInEnum`, kat 0-2 aralığıdır (düz sayı). Mekân detayı (`GET /api/venues/{id}`) `type` ile bölümlerde `zone` ve `level` döner, mekân listesi `type` döner (ikisi de Redis'te önbellekli, bkz. 3.12). Dağıtımdan sonra en çok 60 dakika (mekân önbelleğinin süresi) eski biçimli, tipi olmayan yanıt gelebilir; ön yüz öyle bir mekânı düz salon sayar (`src/Client/src/api/venues.ts`).

**Etkinlik:** organizatör taslak hazırlar ve onaya gönderir; yayınlama, yayındaki etkinliği değiştirme ve iptal admin'in işidir. Durumlar: **Taslak → Onay bekliyor → Yayında → İptal**.

```mermaid
stateDiagram-v2
    [*] --> Taslak: Organizatör ya da admin oluşturur
    Taslak --> OnayBekliyor: Organizatör onaya gönderir (submit)
    OnayBekliyor --> Taslak: Organizatör geri çeker (withdraw) / admin sebeple geri gönderir (return)
    OnayBekliyor --> Yayinda: Admin yayınlar
    Taslak --> Yayinda: Admin doğrudan yayınlar
    Taslak --> [*]: Silinir
    Yayinda --> Iptal: Admin iptal eder (sebep zorunlu)
```

| | Taslak | Onay bekliyor | Yayında | İptal |
|---|---|---|---|---|
| Ad, tarih, satış başlangıcı (`PUT /api/events/{id}`; bkz. 5.2) | Sahibi, admin | Kimse (422 `EVENT_IN_REVIEW`) | Yalnızca admin (organizatöre 403 `EVENT_ADMIN_ONLY`); `EventUpdated` gider | Kimse |
| Mekân | Sahibi, admin; fiyatlar silinir | Kimse | Kimse (422 `EVENT_VENUE_LOCKED`): koltuk stoğu mekâna bağlı | Kimse |
| Fiyat (`PUT .../prices`) | Sahibi, admin | Kimse | Yalnızca admin; `EventUpdated` gider | Kimse |
| Afiş (`PUT .../poster`) | Sahibi, admin | Kimse | Yalnızca admin | Kimse |
| Onaya gönder (`POST .../submit`) | Sahibi, admin; her bölüm fiyatlı olmalı | — | — | — |
| Geri çek (`POST .../withdraw`) | — | Sahibi, admin | — | — |
| Geri gönder (`POST .../return`, sebep zorunlu) | — | Yalnızca admin | — | — |
| Yayınla (`POST .../publish`) | Yalnızca admin | Yalnızca admin | 409 | — |
| Sil (`DELETE /api/events/{id}`) | Sahibi, admin | Önce geri çekilir | Silinmez; iptal edilir | Silinmez |
| İptal (`POST .../cancel`) | Edilmez, silinir | Edilmez | Yalnızca admin; `EventCancelled` gider | Tekrar edilmez |

- Başka organizatörün etkinliği 403 `EVENT_NOT_OWNER`.
- Admin'in geri gönderme sebebi taslakta organizatöre gösterilir; yeniden gönderince ya da yayınlanınca silinir.
- `GET /api/events/pending` (yalnızca admin): tüm organizatörlerin onay bekleyen etkinlikleri. Ön yüzde "Onay bekleyenler" sayfası.
- Onaya gönderme ve geri çekme olay üretmez; onay bekleyen etkinliği başka servis bilmez.
- Başlamış ya da geçmiş etkinlikte hiçbir değişiklik yapılmaz (422 `EVENT_ALREADY_STARTED`).
- İptal **geri alınamaz** ve sebep zorunludur (en fazla 500 karakter). İptal edilen etkinlik genel listeden kalkar; detay sayfası herkese açık kalır ve "iptal edildi" uyarısını tarih ve sebeple gösterir. Organizatörün "Etkinliklerim" sayfasında "İptal" rozetiyle görünür.
- Taslağı başka servis bilmediği için taslaktaki değişiklik ve silme olay üretmez.
- Ad ya da tarih aynı kalırsa (yalnızca kaydet'e basıldıysa) `EventUpdated` gönderilmez.
- Ön yüzde hepsi etkinlik detay sayfasının "Yönetim" bölümündedir; kullanıcı yalnızca rolüne ve duruma göre yapabildiklerini görür. Silme ve iptal tarayıcı onayı ister.

### 3.5 Catalog: olaylar ve gRPC

- **`EventPublished`** (`Gise.Contracts/Events`) küçük bir olaydır: etkinlik, mekân, başlık, tarih, satış başlangıcı, mekân adı, şehir ve en düşük fiyat. Koltuk listesi olayda **yoktur**; her servis kendi ihtiyacını Catalog'a sorar.
- **`EventUpdated`** aynı alanları ve `PreviousStartsAt`'i taşır; tarih değiştiyse bilet sahiplerine bildirim bununla gider.
- **`EventCancelled`**: etkinlik, sebep ve iptal zamanı. Reservation satışı durduracak, Order ve Payment iade başlatacak.
- Olayları `IOutboxMessageRepository.AddCatalogEventAsync` yazar: `Type` olayın sınıf adı, anahtar etkinlik ID'si.
- Olaylar `catalog.events` topic'ine gider. Anahtar etkinlik ID'sidir, böylece aynı etkinliğin olayları aynı bölüme düşer ve sırası korunur. Başlıklar: `type` (ör. `EventPublished`), `message-id` (alan tarafın inbox'ı tekrarı bununla yakalar), `traceparent`.
- **`catalog-outbox-worker`** (`src/Workers/Catalog/Gise.Catalog.OutboxWorker`), Telgraf'taki outbox worker'lar gibi catalog-api'den **ayrı bir process**: API çökse de bekleyen olaylar gönderilmeye devam eder. Kendi `OutboxWorkerDbContext`'i yalnızca outbox tablosunu görür; tabloyu catalog-api'nin migration'ları kurar. Birkaç saniyede bir bekleyen satırları `FOR UPDATE SKIP LOCKED` ile alıp gönderir; aynı anahtarın daha eski bir olayı beklerken yenisi onu geçmez. Gönderilemeyen satır artan aralıklarla (en fazla 5 dk) yeniden denenir; `MaxRetryCount` aşılınca dead-letter olur. Gönderilmiş satırlar `RetentionDays` sonra silinir. Ayarlar worker'ın appsettings'inde: `Kafka` ve `Outbox` bölümleri.
- Worker'ın `/health/ready` ucu: döngü dönüyor mu (heartbeat, `src/Shared/Gise.HealthChecks`), Postgres erişilebilir mi, dead-letter var mı (varsa "Degraded").
- Topic'i olayı yayan servis açılışta oluşturur; Kafka'da otomatik oluşturma kapalıdır.
- Kafka olayları varsayılanla **7 gün** tutar; daha eski olaylar topic'te yoktur. Sonradan eklenen bir dinleyici geçmişi topic'ten okuyamaz.
- **gRPC** (`Gise.Contracts/Protos/catalog.proto`): `GetEventSeats(event_id)` yayındaki etkinliğin koltuklarını bölüm, sıra, numara ve kuruş cinsinden fiyatla döndürür. Reservation, `EventPublished` gelince stoğu bununla kurar. `ListPublishedEvents(page, page_size)` yayındaki, henüz başlamamış etkinlikleri tarih ve ID sırasıyla sayfa sayfa döndürür (sayfa en fazla 500); Search dizini bununla düzenli olarak baştan kurar (bkz. 3.10). Catalog bunları yalnızca **8081** portunda (HTTP/2) sunar; bu port Docker ağının dışına ve gateway'e açık değildir. Hatalar gRPC durum koduna çevrilir: 404 → `NotFound`, iş kuralı → `FailedPrecondition`; `error-code` başlığı merkezi hata kodunu taşır.
- Servisler arası kimlik doğrulama: her RPC, çağıran servisin Keycloak servis token'ını ister ve yalnızca onu kullanan servise açıktır (`Gise.Catalog.Api/Authentication/GrpcPolicies.cs`; ayrıntı 6'da).
- Biçim kuralları (fiyat aralığı, ondalık, tekrar eden bölüm) validator'da; veritabanına bakan kurallar (sahiplik, iptal, bölümün mekâna ait olması) `SetEventPricesCommandHandler`'da.


### 3.6 Catalog: afişler

Telgraf'taki görsel yüklemeyle aynı akış. Dosya API'den geçmez; tarayıcı MinIO'ya doğrudan yükler.

```mermaid
sequenceDiagram
    participant B as Tarayıcı
    participant C as catalog-api
    participant M as MinIO
    B->>C: POST /api/media/upload-url (tür, boyut)
    C-->>B: imzalı PUT adresi + staging/ anahtarı (5 dk)
    B->>M: PUT staging/<id>.png
    B->>C: POST /api/media/commit (anahtar)
    C->>M: türü, boyutu, ilk baytları ve çözünürlüğü doğrula
    C->>M: 400/800/1200 genişlikte webp yaz (posters/yyyy/MM/<id>-800.webp), staging'i sil
    C-->>B: kalıcı anahtar
    B->>C: PUT /api/events/{id}/poster (anahtar)
```

- **Kurallar** (`Storage` bölümü, appsettings): JPEG, PNG, WebP, AVIF; en fazla 5 MB ve 40 megapiksel. Küçük bir dosyanın çok büyük bir görüntüye açılıp belleği doldurması bu sınırla önlenir. Tür beyana değil dosyanın ilk baytlarına göre doğrulanır; uymayan dosya silinir.
- Boyutlandırma **SkiaSharp** ile (MIT). Telgraf'taki ImageSharp'ın 4.1.2 öncesi sürümlerinde görsel çözmede bilinen açıklar var; sonraki sürümler lisans anahtarı istiyor.
- **Bucket** `gise-media`: yalnızca `posters/` herkese açık okunur (her görüntüleme için imzalı adres üretmek tarayıcı önbelleğini bozardı). `staging/` açık değildir ve 1 gün sonra silinir. Kurulum: `docker compose -f deploy/docker-compose.yml --profile setup up minio-init` (`deploy/minio/setup.sh`, tekrar çalıştırılabilir).
- MinIO'nun API portu (9000) yalnızca `127.0.0.1`'e açık; CORS yalnızca `http://localhost:8000`'e izin verir.
- Etkinlik yalnızca anahtarı tutar (`PosterKey`); yanıtlar `posterUrl` (800'lük boy) ve `posterSrcset` döndürür, tarayıcı ekrana uyan boyu seçer. Afiş yoksa ön yüz renkli yer tutucuyu çizer.
- Afiş bilgi ve fiyatla aynı yetki kurallarına tabidir (bkz. 3.4).
- **Kod:** diğer uçlar gibi MediatR üzerinden: `CreateUploadUrlCommand`, `CommitUploadCommand`, `GetMediaPolicyQuery`. Beyan edilen tür ve boyut ile anahtarın biçimi (`staging/<32 hane>.<uzantı>`) validator'da (400 `VALIDATION_FAILED`); depodaki gerçek dosyanın kontrolü (tür, boyut, ilk baytlar, çözünürlük) `S3StorageService.CommitAsync`'te (422 `MEDIA_*`). Telgraf'tan farkı: orada `MediaController` depolama servisini doğrudan çağırıyordu.
- **Henüz yok:**
  - Değiştirilen ya da kaldırılan afişin eski dosyaları silinmiyor.
  - Uygulama MinIO'ya kök kullanıcıyla bağlanıyor (Telgraf'taki gibi); canlıda yalnızca bu bucket'a yetkili ayrı bir kullanıcı olmalı.


### 3.7 Reservation: koltuk stoğu

Reservation, Catalog'un olaylarını Kafka'dan alır ve her yayındaki etkinlik için kendi koltuk stoğunu tutar. Koltuk haritası ve satış Catalog'a sormadan çalışır. Okuma ve işleme aynı worker'da (`src/Workers/Reservation/Gise.Reservation.InboxWorker`, compose'da `reservation-inbox-worker`), iki ayrı parça olarak çalışır:

- **Tüketici** (`CatalogEventsConsumer`): `catalog.events`'ten okur, mesajı `message-id` başlığıyla `inbox_messages`'a yazar (aynı mesaj ikinci kez yazılmaz), sonra offset'i onaylar. Yazamazsa okuma konumunu geri sarar; mesaj atlanmaz.
- **İşlemci** (`Worker`): inbox'ı işler:
  - Aynı etkinliğin olayları geldiği sırayla işlenir; birden çok kopya `FOR UPDATE SKIP LOCKED` ile çakışmaz.
  - Her mesaj kendi transaction'ında işlenir; hata olursa yarım değişiklik geri alınır, artan aralıklarla yeniden denenir, `MaxRetryCount` aşılınca dead-letter olur.
  - Sağlık: heartbeat, Postgres, dead-letter (`/health/ready`).

| Olay | Reservation'da |
|---|---|
| `EventPublished` | Koltuklar Catalog'dan gRPC ile alınır (`GetEventSeats`); stok kurulur: bölüm, sıra, numara ve fiyatın kopyası. Olay ikinci kez gelirse stok zaten vardır. Etkinlik bu arada iptal edildiyse stok iptal olarak açılır. |
| `EventUpdated` | Tarih güncellenir; olay yalnızca en düşük fiyatı taşıdığı için bölüm fiyatları Catalog'dan yeniden okunur. |
| `EventCancelled` | Satış kapanır (`CancelledAt`); tutulan koltuklar bırakılır. Satılmış koltukların iadesi Order'ın işi (bkz. 4.4). |

- `GET /api/reservation/events/{id}/seats` (herkese açık): bölümler, bölüm fiyatı, boş koltuk sayısı, her koltuğun durumu (`Available`, `Held` sepette, `Sold`) ve etkinliğin tükenip tükenmediği (`soldOut`: bütün koltuklar satılmış). Stok yoksa 404 `STOCK_NOT_FOUND` (etkinlik yayında değil ya da worker henüz kurmadı). `/api/events` Catalog'un olduğu için Reservation'ın uçları gateway'de `/api/reservation` altında.
- **gRPC** (`Gise.Contracts/Protos/reservation.proto`, Catalog'unki gibi yalnızca iç ağda 8081): `GetAvailability(event_ids)` etkinlik başına koltuk ve satılmamış koltuk sayısını döndürür (bir istekte en fazla 500); Search ana sayfadaki "Tükendi" ve "Son N bilet" bilgisini bununla kurar (bkz. 3.10).
- Koltuk haritasında "boş" = satılmamış ve şu an tutulmuyor (Redis'e bakılır, bkz. 5). Tutma, bırakma ve satış anında koltuk haritasına (SeatMap) yayın yapılır (bkz. 3.11).
- **Koltuk haritası önbelleği** (`SeatMapCache`, `Gise.Reservation.Infrastructure/Caching`; süreç içi, Redis değil: yanıt yarım MB'a varır, her kopya kendi sonucunu tutar). Önbelleksiz her istek bütün koltukları PostgreSQL'den okur ve Redis'e koltuk sayısı kadar anahtarlık bir `MGET` atar; yoğun anda servis yanıt veremez hâle gelir (5000 koltuklu etkinlikte 40 eşzamanlı istek: 120 istek 120 kez hesaplandı, ortanca süre tek istekteki 28 ms'den 869 ms'ye çıktı). Kural tek: bir istek, belli bir andan önce kurulmaya başlamış haritayı kabul etmez. Normal istek için o an "şimdi eksi TTL" (`Cache:SeatMapTtlSeconds`, varsayılan 1 sn; 0 ya da eksi önbelleği kapatır), `Cache-Control: no-cache` gönderen istek için "şimdi". Aynı etkinliğin haritası bir kopyada aynı anda en fazla bir kez kurulur: kabul edilebilir bir kurulum varsa (süren ya da TTL içinde bitmiş) istek ona katılır, yoksa yenisi başlar; taze istek süren kuruluma katılmaz, ondan sonra başlayana katılır. Sonuç: yoğun anda kurulum sayısı istek sayısına değil kurulumun süresine bağlıdır (aynı ölçümde 120 istek 3 kez, `no-cache` ile 6 kez hesaplandı; ortanca süre 869 → 95 ms) ve taze istek hiçbir zaman eski veri görmez, en kötü ihtimalle iki kurulum süresi kadar bekler (kötü niyetli biri her istekte `no-cache` gönderse de en fazla bir kurulum çalışır).
  - **Neden `no-cache`:** ön yüz canlı kanala abone olduktan sonra haritayı bir daha yükler (bkz. 3.11); abonelikten önceki değişiklikler kanaldan gelmez, haritada olmak zorundadır. İlk yükleme önbellekten gelebilir (en fazla ~1 sn eski), ardından gelen yenileme taze alınır. Yenilemenin yanıtı geldiyse ilk yüklemenin geç kalan yanıtı onu ezmez.
  - Kurulum, onu başlatan isteğin ömründen bağımsız kendi DI scope'unda çalışır (`EventSeatMapBuilder`); başlatan istek bağlantıyı koparsa bekleyenler yine yanıt alır. Başarısız kurulum (404 `STOCK_NOT_FOUND`, Redis ya da PostgreSQL hatası) saklanmaz. Birden çok kopyada TTL başına en fazla kopya sayısı kadar kurulum olur.
  - Kalan maliyet istek başınadır: yanıtı JSON'a çevirmek ve gateway'de sıkıştırmak (bkz. 7). Bunu da önlemek için sonuç JSON olarak saklanabilir; ölçerek karar verilecek.
- Satış (`ConfirmSeats`) ödeme alınınca yapılır (bkz. 4.5).
- **Kimlik:** `GetAvailability` yalnızca Search'ün servis token'ıyla çağrılır (`Gise.Reservation.Api/Authentication/GrpcPolicies.cs`; bkz. 6). Reservation.Api kullanıcı kimliği (`AddKeycloakAuthentication`) kurmaz: REST uçları herkese açık okuma; yalnızca servisler arası şema vardır.

### 3.8 Ticket: biletler ve kapı

Ödeme alınıp koltuklar satılınca saga `IssueTickets` gönderir; `ticket-command-worker` koltuk başına bir bilet çıkarır (bkz. 4.5).

- **Bilet:** etkinlik adı, tarihi, mekânı, koltuğu ve fiyatı siparişten kopyalanır; Biletlerim ve PDF Catalog'a sormadan hazırlanır. Durumu `Valid`, `Used` ya da `Cancelled`. Aynı etkinlikte aynı koltuğa iptal edilmemiş ikinci bilet çıkamaz (tekil indeks).
- **Kod (QR'ın içeriği):** 16 karakter Crockford base32, 80 bit rastgele; tahmin edilemez. Bilette `ABCD-EFGH-JKMN-PQRS` biçiminde yazılır. Elle girişte tire, boşluk, küçük harf ve karıştırılan harfler (O → 0, I ve L → 1) tolere edilir.
- **PDF:** A6, tek sayfa; SkiaSharp (MIT) ile çizilir, QR QRCoder (MIT) ile üretilip vektör olarak çizilir. Yazı tipi DejaVu Sans (konteynerde `fonts-dejavu-core`), saat `Europe/Istanbul`. Bilet çıkarken üretilir ve MinIO'da `gise-media/tickets/<etkinlik>/<bilet>.pdf` olarak saklanır; `tickets/` herkese açık değildir. İndirme 5 dakikalık imzalı adresle (`GET /api/tickets/{id}/download`, yalnızca sahibi ve admin); iptal edilen biletin PDF'i verilmez.
- **Uçlar** (gateway'de `/api/tickets`): `GET mine` (müşterinin biletleri, en yakın etkinlik önce; `?orderId=` ile yalnızca bir siparişinkiler), `GET {id}/download`, `GET gate/events`, `POST check-in`; aktarım için `POST {id}/transfer`, `POST {id}/transfer/cancel`, `GET transfers/incoming`, `POST transfers/{id}/accept`, `POST transfers/{id}/decline`.
- **Kapıda okutma** (`POST check-in`, `gate-staff` ve `admin`): geçerli bilet tek komutta `Used` olur, okutan ve zaman yazılır; aynı anda iki kapıda okutulursa yalnızca biri geçer.
  - **Etkinlik:** görevli önce kapıdaki etkinliği seçer (`GET gate/events`: girişi açık etkinlikler, bilet ve giriş sayılarıyla); okutma isteği etkinliği taşır. Bilet başka bir etkinliğinse 422 `TICKET_WRONG_EVENT`, açıklamada biletin asıl etkinliği yazar. Aynı saatte başka mekândaki etkinliğin bileti geçmez.
  - **Zaman penceresi:** okutma etkinlikten 4 saat önce açılır, başladıktan 2 saat sonra kapanır (`CheckIn:OpensHoursBefore`, `CheckIn:ClosesHoursAfter`; bitiş saati sistemde olmadığı için başlangıçtan sayılır). Önce 422 `TICKET_CHECKIN_NOT_OPEN`: erken okutulan bilet "kullanıldı" olup sahibi kapıda kalmaz. Sonra 422 `TICKET_CHECKIN_CLOSED`. Pencere biletteki etkinlik tarihinden hesaplanır; erteleme bileti güncellediği için kendiliğinden kayar.
  - Kullanılmışsa 409 `TICKET_ALREADY_USED` (ne zaman okutulduğuyla), iptal edilmişse 422 `TICKET_CANCELLED`, kod yoksa 404 `TICKET_NOT_FOUND`, biçim yanlışsa ya da etkinlik seçilmemişse 400.
  - Aktarım etkinlikten 2 saat öncesine kadar sürer, kapılar 4 saat önce açılır: aradaki 2 saatte aktarılan biletin eski QR'ı kapıda 404 alır, alıcının yeni QR'ı geçer.
- **Aktarım** (bileti başka birine verme):
  - Sahibi alıcının e-postasını yazar; bilet "aktarımda" olur, alıcıya e-posta gider (`TicketTransferOffered`). Alıcı o adresle giriş yapınca Biletlerim'in üstünde "Size gönderilen biletler"de görür, kabul ya da reddeder. Kabul edilene kadar gönderen geri alabilir. Alıcının hesabı yoksa aynı adresle kaydolur. Eşleşme token'daki doğrulanmış e-postayla (`email_verified`) yapılır; Keycloak'a sorgu yoktur.
  - **Kurallar:** yalnızca geçerli (okutulmamış, iptal edilmemiş) bilet; etkinlikten 2 saat öncesine kadar (`TicketTransfer:CutoffHours`), bekleyen aktarım da o saatte düşer; bir bilet yalnızca bir kez aktarılır (aktarımla gelen bilet yeniden aktarılamaz); bir biletin aynı anda tek bekleyen aktarımı olur; bilet kendine aktarılamaz. Son an saklanmaz, biletin güncel etkinlik tarihinden hesaplanır.
  - **Kabul:** bilet alıcıya geçer, **yeni kod ve yeni PDF** verilir (ticket-api çizer); gönderenin elindeki eski QR ya da ekran görüntüsü kapıda geçmez, eski PDF silinir. Aynı anda gelen kabul, kapıda okutma ve geri alma bilet ile aktarımın sürümüyle (xmin) korunur; yalnızca biri geçer, diğeri 409 `CONCURRENT_UPDATE` alır. `TicketTransferred` Notification'a gider. Gönderenin Biletlerim'inde ve sipariş sayfasında bilet "Aktarıldı" olarak kalır: kime ve ne zaman aktarıldığı yazar, kodu gösterilmez (kod artık alıcının), PDF indirilemez.
  - Aktarım ücretsizdir; platformda bilet satışı yok. Etkinlik iptal olursa para bileti satın alana iade edilir.
  - Hata kodları: `TICKET_NOT_TRANSFERABLE` (kullanılmış), `TICKET_ALREADY_TRANSFERRED`, `TICKET_TRANSFER_CLOSED` (süre doldu), `TICKET_TRANSFER_TO_SELF`, `TICKET_TRANSFER_PENDING` (409), `TICKET_TRANSFER_NOT_FOUND`, `TICKET_TRANSFER_NOT_RECIPIENT` (403), `TICKET_TRANSFER_NOT_PENDING` (409), `AUTH_EMAIL_NOT_VERIFIED` (403).
- **Etkinlik güncellemesi** (`EventUpdated`, `ticket-inbox-worker`): ad, tarih ya da mekân değiştiyse biletlerdeki kopya güncellenir ve geçerli biletlerin PDF'leri yeni bilgiyle yeniden çizilir (QR kodu aynı kalır). Yalnızca fiyat değiştiyse biletler etkilenmez.
- **Etkinlik iptali** (`EventCancelled`, `ticket-inbox-worker`; Reservation'ın inbox'ıyla aynı yapı): etkinlik `cancelled_events`'e yazılır, geçerli biletleri iptal olur; kullanılmışlara dokunulmaz. Ödemesi o sırada süren siparişin `IssueTickets`'ı bilet çıkarmaz (`TICKET_EVENT_CANCELLED`), sipariş iptal olur ve para iade edilir. İptalle aynı anda çıkan bir bilet geçerli kalmışsa kapıda yakalanır ve iptal edilir. Tamamlanmış siparişlerin iadesi Order'ın işi (bkz. 4.4).
- **Ön yüz:** Biletlerim (`/biletlerim`): etkinlik, koltuk, kod, durum, PDF indirme, aktarma ve geri alma. Okutulmadan kapısı kapanan (başlangıçtan `ClosesHoursAfter` saat sonra) geçerli bilet "Zamanı geçti" görünür (yanıtta `Expired`; kapıdaki kuralla aynı an); üstte kabul bekleyen gelen biletler. Tamamlanan sipariş sayfasında o siparişin biletleri. Kapı (`/kapi`, kapı görevlisi ve admin): önce etkinlik seçilir (cihazda hatırlanır; girişi açık tek etkinlik varsa kendiliğinden seçilir), giriş sayısı görünür; QR okuyucu klavye gibi yazar; sonuç büyük ve renkli (geçerli, daha önce okutuldu, iptal, bulunamadı, başka etkinliğin bileti, giriş başlamadı ya da bitti), alan her okutmadan sonra temizlenip odakta kalır.
- **Kafka:** biletler çıkınca `TicketsIssued` aynı transaction'da Ticket'ın outbox'ına yazılır, `ticket-outbox-worker` `ticket.events` topic'ine gönderir (Catalog'un outbox'ıyla aynı yapı; anahtar etkinliğin ID'si). Olay müşterinin e-postasını ve adını taşır; bunlar biletlerde saklanmaz.
- **Henüz yok:** `TicketCheckedIn` olayı, görevlinin etkinliğe ya da mekâna atanması (her görevli girişi açık her etkinliği seçebilir), tarayıcı kamerasıyla QR okuma.

### 3.9 Notification: e-postalar

`notification-inbox-worker` üç topic'i dinler (`catalog.events`, `ticket.events`, `campaign.events`), her biri kendi tüketicisi ve tüketici grubuyla (Telgraf'taki gibi). Olaylar önce inbox'a yazılır, sonra işlenir (Reservation'ınkiyle aynı yapı; aynı etkinliğin olayları iki topic'ten gelse de geldiği sırayla işlenir). notification-api kampanya uçlarını sunar ve migration'ları kurar.

| Olay | Ne olur |
|---|---|
| `TicketsIssued` | Bilet sahibi kaydedilir (`ticket_holders`, sipariş başına bir satır); müşteriye "Biletleriniz hazır": etkinlik, tarih, mekân, koltuklar ve Biletlerim bağlantısı. PDF eklenmez, Biletlerim'den indirilir. |
| `TicketTransferOffered` | Alıcının e-postasına "Size bilet gönderildi": kimden, etkinlik, koltuk, son an ve Biletlerim bağlantısı. |
| `TicketTransferred` | Alan kişi bilet sahiplerine eklenir (Id = biletin ID'si), satın alanın bilet sayısı bir azalır; iptal ve erteleme e-postaları bileti o an elinde tutana gider. Gönderene "Biletiniz aktarıldı". |
| `EventCancelled` | Etkinliğin bilet sahiplerine iptal sebebi ve iade bilgisi (müşteri başına tek e-posta; bütün biletlerini aktaran satın alana gitmez). |
| `EventUpdated` | Bilet sahiplerindeki etkinlik bilgisi güncellenir; tarih değiştiyse (`PreviousStartsAt` farklı) eski ve yeni tarih yazılır. Fiyat değişikliği bildirilmez. |

- **Alıcı:** servisler kullanıcıyı Keycloak kimliğiyle tanır; e-posta adresi ve ad olaylarla taşınır. Sipariş açılırken order-api token'daki `email` ve `name` claim'lerini siparişe yazar; saga `IssueTickets` ile Ticket'a, Ticket `TicketsIssued` ile Notification'a geçirir. Token'da e-posta yoksa sipariş yine açılır, bildirim atlanır. Adres loglanmaz; loglarda alıcının kimliği (`sub`) yazılır.
- **Gönderim:** Telgraf'taki gibi `System.Net.Mail` ile Gmail SMTP. Kullanıcı adı ve parola `deploy/.env`'deki `SMTP_USERNAME` ve `SMTP_PASSWORD` (Keycloak'ın kullandığı hesap), compose'dan ortam değişkeniyle gelir. E-postalar HTML; olaylardan gelen her değer HTML'e kodlanır. Saatler `Europe/Istanbul` ile yazılır.
- **Tekrar:** gönderilen her e-posta hemen `sent_notifications`'a yazılır; (referans, tip, alıcı) tekil olduğu için olay yeniden işlense de aynı kişiye ikinci kez gitmez. Referans: biletlerde sipariş, iptalde etkinlik, tarih değişikliğinde olayın mesaj kimliği (her erteleme ayrı bildirim). Gönderim yarıda hata verirse gönderilenlerin kaydı korunur, mesaj kalanlar için yeniden denenir; SMTP'ye ulaşılamazsa artan beklemeyle denenir, sınır aşılınca dead-letter.
- **Henüz yok:** sipariş iptali ya da iadesi e-postası, SMS.

**Kampanya e-postaları** (admin, `/kampanyalar`): başlık (tek satır, en fazla 150) ve açıklama (en fazla 5000) yazılır; gönderim geri alınamadığı için son 5 dakikada girilmiş 2FA kodu istenir.

- **Akış:** notification-api kampanyayı ve `CampaignCreated` olayını aynı transaction'da yazar; `notification-outbox-worker` olayı `campaign.events` topic'ine gönderir; `notification-inbox-worker` olayı inbox'a alır ve o anki abonelerden alıcı listesini çıkarır (`campaign_deliveries`). Gönderimi aynı worker'ın ayrı döngüsü (`CampaignSender`) yapar, büyük bir kampanya bilet e-postalarını bekletmez.
- **İzin:** yalnızca izin verenlere gider. Müşteri Profilim'den açar ya da kapatır (verildiği ve geri alındığı an saklanır), her e-postada girişsiz abonelikten çıkma bağlantısı (`/abonelik-iptali`) vardır. Sırası gelmeden çıkan atlanır.
- **Adres:** token'daki doğrulanmış e-posta. E-postasını değiştiren abonenin yeni adresi Profilim açılınca yazılır.
- **Günlük sınır:** `Campaign:DailyEmailLimit` (200, `Europe/Istanbul` günü); parola ve bilet e-postaları aynı Gmail hesabından gittiği için. Dolarsa kalanlar ertesi gün gider.
- **Hata:** gönderilemeyen e-posta dakikalardan 6 saate uzayan beklemeyle yeniden denenir, 10. denemeden sonra başarısız sayılır ve panelde görünür.
- **Henüz yok:** ayrı gönderim hesabı ya da servisi, İYS kaydı, `List-Unsubscribe` başlığı.

### 3.10 Search: arama

Ana sayfadaki liste, arama kutusu ve öneriler Search'ten gelir. Herkese açık etkinlik listesinin tek kaynağı burasıdır; Catalog'da ayrı bir liste ucu yoktur (eskiden `GET /api/events` vardı, kaldırıldı).

- **Dizin:** Elasticsearch 9. Belge başına etkinlik, mekân, başlık, tarih, mekân adı, şehir, en düşük fiyat ve afiş anahtarı. Yalnızca yayındaki, henüz başlamamış etkinlikler. Eşleme `dynamic: strict` (`Gise.Search.Infrastructure/Elasticsearch/events-index.json`).
- **Türkçe:** başlık, mekân ve şehir Türkçe analizörle dizinlenir: kesme işareti atılır (İstanbul'da → İstanbul), Türkçe küçük harf (I → ı, İ → i), Türkçe stop words, kök bulma, `asciifolding` (kadıköy = kadikoy). Küçük yazım hataları `fuzziness: AUTO` ile tolere edilir; yarım yazılan kelime edge n-gram alt alanlarıyla bulunur.
- **Sıralama:** metin yoksa tarihe göre; metin varsa uygunluk (başlık ×3, mekân ×2, şehir), eşitse tarih.
- **Uçlar** (gateway'de `/api/search`, herkese açık; öneri sık çağrıldığı için dakikada 600 istek):
  - `GET events?q=&city=&from=&to=&page=&pageSize=`: sonuçlar, toplam ve şehirler (sayılarıyla). Şehir sayıları seçili şehirden bağımsızdır (`post_filter`); şehir seçilince filtre listesi daralmaz. `from` verilmezse ya da geçmişse şu an. Sayfa en fazla 48.
  - `GET suggest?q=` (2–50 karakter): en fazla 5 etkinlik, 5 mekân, 5 şehir.
  - Afiş adresi (`posterUrl`, `posterSrcset`) Catalog'unkiyle aynı kuralla üretilir; `Posters` ayarı Catalog'un `Storage` ayarlarıyla aynı olmalı.
- **Güncel tutma** (`search-sync-worker`): Search Kafka dinlemez. Worker açılışta ve sonra **dakikada bir** (`Sync:IntervalSeconds`) yayındaki etkinlikleri Catalog'dan gRPC ile 200'erli sayfalarla alır (`ListPublishedEvents`, bkz. 3.5), her sayfanın koltuk durumunu Reservation'dan ekler (`GetAvailability`, bkz. 3.7) ve dizini baştan kurar:
  1. Yeni bir dizin açılır (`events-<zaman>`), bütün etkinlikler ona yazılır.
  2. `events` takma adı tek istekte yeni dizine geçer; search-api hep bu takma addan okur, hiçbir an boş ya da yarım dizin görmez.
  3. Eski dizin silinir. İptal edilen ya da başlamış etkinlik yeni dizinde olmadığı için kendiliğinden düşer.
- **Tükendi ve az kaldı:** belgede koltuk sayısı ve satılmamış koltuk sayısı durur. Bütün koltuklar satılmışsa arama yanıtında `soldOut`; kalan 20 ya da daha azsa (`Availability:FewLeftThreshold`) `remainingSeats`. Sepette tutulan koltuk satılmamış sayılır: 10 dakika içinde geri açılabilir, etkinlik kısa süreliğine yanlışlıkla tükenmiş görünmesin. Ana sayfada tükenen etkinlik tarih sırasındaki yerinde kalır; kartı soluk, fiyatın yerinde "Tükendi" yazar, öne çıkan etkinlik olarak seçilmez. Az kalanda "Son N bilet". Etkinlik sayfası koltuk haritasıyla birlikte anlık bilgiyi Reservation'dan alır, tükendiyse orada da yazar. Reservation'a ulaşılamazsa tur başarısız olur; arama son bilinen durumla sürer.
- **Gecikme:** yayın, değişiklik (ad, tarih, fiyat, afiş, mekân adı) ve iptal ana sayfaya ve aramaya en geç 1 dakikada yansır; etkinlik sayfası Catalog'dan okunduğu için hemen güncellenir. Yönetim ekranındaki mesajlar bunu söyler (yayın, iptal, bilgi, fiyat ve afiş değişikliği). İptal edilen etkinlik bu sürede listede görünebilir; detay sayfası "iptal edildi" uyarısını gösterir, satış Reservation'da zaten kapalıdır.
- **Hata:** Catalog ya da Elasticsearch'e ulaşılamazsa arama eski dizinle devam eder, worker 30 sn sonra (`Sync:RetryDelaySeconds`) tekrar dener. Yarıda kalan yeni dizin silinir; silinemezse bir sonraki başarılı yenileme siler.
- **Eşleme değişikliği** (`events-index.json`): ayrı bir adım gerekmez; bir sonraki yenileme yeni eşlemeyle kurulur.
- **Neden Kafka değil:** Search'ün yazdığı her şey Catalog'dan yeniden üretilebilir; düzenli tam yenileme inbox, sıra, tekrar ve Kafka'nın 7 günlük saklama süresi gibi dertlerin hiçbirini taşımaz. Bedeli dakikalarla ölçülen gecikme ve her turda bütün listenin çekilmesi; bu ölçekte (yüzlerce etkinlik) önemsiz. Etkinlik sayısı çok artarsa yalnızca değişenleri çekmek ya da olaylara dönmek düşünülür.
- **Veri:** veritabanı yok. Elasticsearch parolası `deploy/.env`'deki `ELASTIC_PASSWORD`, compose'dan ortam değişkeniyle gelir. Worker tek kopya çalışır; iki kopya aynı anda yenilerse biri ötekinin dizinini silebilir, o tur boşa gider.
- **Sağlık:** search-api `/health/ready`: Elasticsearch. Worker: heartbeat (eşik aralığın 2 katı) ve Elasticsearch.
- **Ön yüz:** ana sayfanın üstünde arama kutusu. Yazarken (200 ms bekleyip) öneriler gelir: etkinliğe tıklanınca sayfası açılır, mekâna tıklanınca o adla aranır, şehre tıklanınca şehir filtresi olur. Ok tuşları ve Enter ile seçilir, Esc kapatır. Filtreler: şehir (sonuçtaki şehirler) ve tarih (Bugün, Bu hafta sonu, Bu ay, Tarih seç). Filtreler adreste durur (`?q=&sehir=&tarih=&bas=&bit=`); paylaşılabilir, geri tuşu önceki aramaya döner. Sonuçlar 24'erli, "Daha fazla göster" ile.
- **Henüz yok:** sonuç cache'i (Redis; yük artınca ölçülüp karar verilecek), fiyat ve tür filtresi, arama istatistikleri.


### 3.11 SeatMap: anlık koltuk haritası

Aynı etkinliğin koltuk haritasına bakan herkes, bir koltuk sepete girdiğinde, satıldığında ya da geri açıldığında bunu sayfayı yenilemeden görür. Satış anında "koltuk artık müsait değil" hatası azalır.

```
reservation-command-worker (tutma / bırakma / satış, kayıttan sonra)
  → Redis yayını, kanal "seatmap:seats-changed": SeatsChanged {etkinlik, durum, koltuklar}
  → seatmap-api (her kopya kanala kendisi abone) → SignalR hub, "event:{id}" grubu
  → o etkinliğin haritasına bakan tarayıcılar
```

- **Durumlar:** `Available`, `Held` (sepette; 10 dakika içinde satılmazsa geri açılır), `Sold`. Haritada sepetteki koltuk çizgili, satılan dolu görünür. Reservation'ın koltuk yanıtı da her koltuğun durumunu (`state`) verir.
- **Yayın:** `HoldSeats` sonrası `Held`, `ReleaseHold` sonrası `Available`, `ConfirmHold` sonrası `Sold`. Kayıt başarılı olduktan sonra yapılır. Redis o an yoksa yayın loglanıp atlanır, iş bozulmaz.
- **Neden Kafka değil:** mesajlar kalıcı olması gerekmeyen anlık ipuçlarıdır; asıl durum Reservation'da. Redis yayını kalıcı değildir: Redis yoksa ya da tarayıcının bağlantısı koptuysa mesaj kaybolur. Tarayıcı izlemeye başlayınca ve yeniden bağlanınca haritayı Reservation'dan baştan yükleyerek bunu telafi eder; bu yükleme Reservation'ın kısa süreli önbelleğini atlatır (`Cache-Control: no-cache`, bkz. 3.7), yoksa abonelikten hemen önceki değişiklikler eksik kalırdı. Süresi dolan tutma için ayrı mesaj yoktur; saga'nın zaman aşımı aynı anda `ReleaseSeats` gönderir.
- **Mesajlaşma kuralının istisnası:** seatmap-api Redis kanalını kendisi dinler (`SeatUpdatesRelay`). Anlık iletim, WebSocket bağlantılarının durduğu process'te yapılmak zorunda; dinlenen şey de Kafka ya da RabbitMQ değil, kalıcı olmayan bir kanal.
- **Ölçek:** SignalR Redis backplane'i kullanılmaz. Her seatmap-api kopyası kanala abone olur ve mesajı yalnızca kendi bağlantılarına iletir. Kanal mesajı bütün kopyalara dağıtır; backplane eklenseydi her mesaj kopya sayısı kadar tekrarlanırdı.
- **Hub** (`/hubs/seatmap`, gateway'de WebSocket route'u, giriş gerekmez): `Watch(eventId)`, `Unwatch(eventId)`; bir bağlantı en fazla 3 etkinlik izler. Sunucudan `SeatsChanged` gelir. İstemci yalnızca WebSocket kullanır (`skipNegotiation`).
- **Ön yüz:** etkinlik sayfasının koltuk seçicisi değişiklikleri anında uygular; bölümlerin boş koltuk sayısı ve "tükendi" bilgisi yeniden hesaplanır. Seçtiğin koltuk başkasının sepetine girerse seçimden çıkarılır ve uyarı gösterilir. Bağlantı varken haritanın üstünde "Anlık güncelleniyor" yazar. Bağlantı kurulamazsa harita eskisi gibi yalnızca açılışta yüklenir.
- **Veri:** veritabanı yok. Redis parolası compose'dan ortam değişkeniyle gelir. Sağlık: Redis.
- **Henüz yok:** "şu an N kişi bakıyor" sayacı, etkinlik iptalinin haritaya anlık yansıması (sayfa yenilenince görünür).

### 3.12 Identity: hesap hareketleri ve roller

Kullanıcılar, parolalar ve oturumlar Keycloak'ta; Identity'nin kullanıcı tablosu yok. Kullanıcının kendi token'ıyla yapılamayan işleri sunucu tarafında, Keycloak'ın yönetim API'siyle yapar: olay kaydını okumak ve admin'in rol verme/alma işleri.

- **Servis hesabı:** `gise-identity` (gizli anahtarlı istemci, `deploy/.env` → `IDENTITY_CLIENT_SECRET`). Tek yetkisi olayları okumak (`realm-management: view-events`): anahtar sızsa bile kullanıcı açamaz, rol veremez, parola değiştiremez (denendi: olaylar 200, kullanıcı listesi ve `master` 403). Telgraf'tan farkı: orada master realm'in admin parolası kullanılıyordu. Token süresi bitmeden 30 sn önce yenilenir; yönetim API'si konteyner ağından çağrılır (`keycloak:8080/auth/admin`), gateway'den yayınlanmaz.
- **Olay kaydı** (realm ayarı): yalnızca 15 tür saklanır (`SecurityEventTypes` ile `gise-realm.json` → `enabledEventTypes` aynı olmalı): giriş, hatalı giriş, çıkış, kayıt, ad/soyad, e-posta değişikliği ve doğrulaması, parola sıfırlama isteği, parola ve iki aşamalı doğrulama değişikliği (`UPDATE_CREDENTIAL`/`REMOVE_CREDENTIAL`, `credential_type` ayırır; Keycloak'ın aynı anda yazdığı eski adlar saklanmaz), hesap silme, kilitlenme. Token yenileme ve kodun token'a çevrilmesi saklanmaz. **90 gün** tutulur (IP kişisel veri; KVKK gereği süresiz tutulmaz).
- **Sessiz girişler:** token yalnızca bellekte olduğundan sayfa her yenilendiğinde uygulama Keycloak'a sessizce yeniden girer ve Keycloak bunu da `LOGIN` yazar; parolayla girişten ayırt edilemez. Ayıran oturum kimliği: **oturumun ilk `LOGIN`'i asıl giriştir**, aynı oturumdaki sonrakiler sayılmaz (hem giriş geçmişinde hem denetim logunda).
- **`GET /api/account/activity`** (identity-api, giriş yapmış kullanıcı): kullanıcının son 200 olayı okunur, sessiz girişler elenir, en fazla 20'si döner (zaman, tür, başarısız mı, hata kodu, kimlik bilgisi türü, IP). Keycloak'a ulaşılamazsa 503.
- **Denetim logu** (`identity-audit-worker`, Telgraf'taki `KeycloakEventSync`): 30 sn'de bir (`EventSync:IntervalSeconds`) son okunan olaydan sonrakileri 100'erli sayfalarla okur (turda en fazla 1.000; fazlası uyarıyla atlanır) ve her olayı bir denetim satırı yapar (bkz. 8). İmleç bellekte: ilk tur o ana kurulur, worker kapalıyken olan olaylar denetim loguna girmez (Keycloak'ta 90 gün durur). Aynı milisaniyedeki olaylar kimlikleriyle ayrılır (örn. "diğer oturumları kapat" aynı anda birkaç `LOGOUT` yazar). Tek kopya çalışır.
- **Sağlık:** ikisinde de `/health/ready` servis hesabıyla token alabiliyor mu (Keycloak açık, anahtar doğru); worker'da ayrıca heartbeat.
- **Rol yönetimi** (admin; ön yüzde Yönetim → Kullanıcılar, `/kullanicilar`):
  - `GET /api/users?search=&page=&pageSize=`: sayfa açılınca bütün kullanıcılar (e-postaya göre), arama yazılınca e-posta, ad ya da soyadında geçenler (2-100 karakter, büyük/küçük harf fark etmez). **Sayfalı, sayfada 10 kullanıcı** (`pageSize` en fazla 50); yalnızca istenen sayfa ve toplam sayı (`/users/count`) Keycloak'tan çekilir, liste toplu alınmaz. Yanıt Telgraf'taki `PagedResult` şeklinde: `items`, `totalCount`, `page`, `pageSize`; ön yüzde `components/Pagination` ("11–20 / 21", önceki/sonraki, "Sayfa 2 / 3"). Keycloak'ın araması varsayılan olarak baştan eşleşir; `*…*` ile içinde geçen aranır. Servis hesapları ne listede ne sayımda. Uygulamadan yönetilen roller her kullanıcı için ayrı okunur (Keycloak listede rol vermez; sayfa başına en fazla 10 istek, birlikte).
  - `PUT /api/users/{id}/roles/{role}` ve `DELETE …`: rol verir/alır, ikisi de tekrar edilebilir (zaten varsa ya da yoksa 204). Roller: `organizer`, `gate-staff`, `admin` (`AssignableRoles`); `customer` herkesin varsayılan rolü, yönetilmez. Başka bir ad 400; kullanıcı yoksa 404 `USER_NOT_FOUND`.
  - **Admin kendi admin rolünü alamaz** (422 `USER_CANNOT_REVOKE_OWN_ADMIN`): işlemi yapan hep admin olduğundan sistem hiçbir an adminsiz kalmaz. Admin rolü vermek ve almak ön yüzde ayrıca onay ister.
  - **E-postasını doğrulamamış kullanıcıya rol verilmez** (422 `USER_EMAIL_NOT_VERIFIED`): doğrulanmamış adres başkasının olabilir, hesabın sahibi belli değil. Rol vermeden önce kullanıcı Keycloak'tan tek tek okunur (`emailVerified`). Daha önce verilmiş rol alınabilir. Ön yüzde bu kullanıcıda verilecek rollerin düğmeleri kapalı ve nedeni yazılı.
  - Değişiklik kullanıcının bir sonraki token'ında görünür (en geç 5 dk; API'ler rolü token'dan okur).
  - **Hesabı devre dışı bırakma** (2026-12-13; yönetici panelinde komple silme düğmesi bilerek yok: geri alınamaz, siparişler ve biletler kayıt olarak kalmalı): `POST /api/users/{id}/disable` ve `POST /api/users/{id}/enable`, ikisi de tekrar edilebilir (204). **Kapatırken sebep zorunlu:** gövdede `{ "reason": "…" }`, baştaki ve sondaki boşluklar atılınca **10-100 karakter** (sınırlar `DisableUserCommandValidator`'da FluentValidation kuralı olarak düz sayıdır; boş ya da sınır dışıysa 400). Sebep denetim satırına `event.reason` olarak yazılır (kim, kimi, neden kapattı; Elasticsearch'te 1 yıl, denetim veritabanında `payload` içinde 2 yıl); serbest metin olduğu için ekranda kişisel veri yazılmaması söylenir. Yeniden açarken sebep istenmez. Devre dışı hesap giriş yapamaz; açık oturumları da kapanır (Keycloak'ta `enabled=false` ve oturum kapatma) ve yenileme token'ı reddedilir. Hiçbir veri silinmez, sipariş ve biletler yerinde kalır, yeniden etkinleştirince kullanıcı her şeyi olduğu gibi bulur. Verilmiş access token'ı süresi dolana kadar (en geç 5 dk) çalışır. **Admin kendi hesabını devre dışı bırakamaz** (422 `USER_CANNOT_DISABLE_SELF`). Kullanıcı yoksa 404. Kapatırken Keycloak'taki kullanıcı kaydı olduğu gibi okunup yalnızca `enabled` değiştirilip geri yazılır (kısmi güncelleme profil alanlarını silebilir). Ön yüzde her satırda "Devre dışı bırak" / "Yeniden etkinleştir" düğmesi; "Devre dışı bırak" satırın altında sebep formunu açar (ortak `ReasonForm`: "n/100 karakter · en az 10" sayacı, 10 karakterden önce gönder düğmesi kapalı, "Vazgeç"); liste "Devre dışı" rozetini zaten gösteriyordu. Gateway'de `users-disable` ve `users-enable` rotaları (`seed.sh`).
  - Her işlem denetim satırı (bkz. 8): `GrantRole` / `RevokeRole` / `DisableUser` / `EnableUser`, kim (`actor.id`), kime (`target.user.id`), hangi rol (`target.role.name`), sonuç; reddedilenler hata kodu ve HTTP durumuyla.
  - **Ayrı servis hesabı** `gise-identity-roles` (`deploy/.env` → `IDENTITY_ROLES_CLIENT_SECRET`): `query-users`, `view-users`, `manage-users`. Audit worker bu anahtarı almaz, olay okuyan dar hesapta kalır. Keycloak bu hesaba kendi yönetici rollerini (realm-admin) verdirmez (denendi, 403); ama anahtar sızarsa kullanıcı düzenleyebilir, silebilir ve her realm rolünü verebilir. Yönetim API'si gateway'den yayınlanmaz, yalnızca konteyner ağından erişilir. Daha dar yetki için Keycloak'ın ince taneli yönetici izinleri (yalnızca belirli rolleri atama) canlıda düşünülebilir.

---

### 3.13 HealthCheck: sağlık paneli ve uyarılar

Telgraf'taki `HealthCheck.Api` düzeni: uyarılar **yalnızca buradan** çıkar (Grafana ya da Kibana kuralı değil: aynı arızanın iki sistemden haber vermesi karışıklık yaratıyor). Açık kaynak `AspNetCore.HealthChecks.UI` paketi kullanılır (pano, yoklama, düştü/düzeldi bildirimi). Ayrı konteyner (`healthcheck-api`): izlediği servisler çökünce kendisi de gitmesin; bu yüzden `depends_on` yok.

- **Yoklama:** 60 sn'de bir (`HealthChecksUI:EvaluationSeconds`, appsettings'te; ortama göre `HealthChecksUI__EvaluationSeconds` ortam değişkeniyle değiştirilir. 2026-12-26'da 30'dan 60'a çıkarıldı: düştü ve düzeldi bildirimi en geç yaklaşık bir dakika sonra gelir. Telgraf'ta 100 sn'ydi çünkü sağlık istekleri loga yazılıyordu, bizde `/health` istekleri loglanmaz). 26 kalem: 24 servis (10 API, 14 worker) kendi `/health`'iyle, artı `altyapi` ve `hata-orani`.
- **Sağlık uçları** (`Gise.HealthChecks.MapAppHealthChecks`, 25 process'te aynı): `/health/live` (süreç ayakta, kontrol çalıştırmaz), `/health/ready` (vazgeçilmez bağımlılıklar; compose ve orkestratör), `/health` (hepsi; panel bunu yoklar). `ready` ve `/health` panelin okuduğu JSON biçiminde; kontroller adıyla ve açıklamasıyla görünür. Sağlıksız 503, sağlıklı ve Degraded 200. Gateway'de rotaları yok; yalnızca Docker ağından erişilir (dışarıdan `/health` istemcinin `index.html`'ine düşer).
- **Altyapı** (`/health/infrastructure`, appsettings `Infrastructure:Targets`; hedefler ayarda, orkestratör değişince yalnızca ayar değişir): PostgreSQL, RabbitMQ, Redis (TCP bağlantısı); Kafka (üç derin denetim, aşağıda); MinIO, Keycloak (`:9000/health/ready`), APISIX (`/gateway-health`), etcd, istemci (HTTP); Elasticsearch (`_cluster/health`, yalnızca kırmızı sağlıksız: tek düğümde sarı normal). **Kimlik bilgisi gerekmez:** altyapı hesapları panele verilmez; Elasticsearch için salt okunur `health_reader` (`HEALTH_PASSWORD`, yalnızca API ve worker logları, denetim akışı yok). Vital olmayanlar (Logstash, Kibana, APM Server) düşünce Degraded: sistem çalışır, panelde sarı görünür, Slack'e yazılmaz.
- **Kafka: broker ve topic'ler** (`kafka`, `kafka-topics`; eski TCP kontrolünün yerine, aynı `Infrastructure:Targets` düzeninde yeni türler ve ortak bir yönetim istemcisi bağlantısı): TCP yalnızca portun açık olduğunu söylerdi, broker işlevsizken de yeşil kalırdı. Dışarıdan, tek yerden bakar; işçi kodlarına dokunmaz (dört inbox tüketicisinin okuma döngüsünde nabız yok: askıda kalan bir tüketici işçinin `/health`'inde görünmezdi). **`kafka`:** gerçek bir metadata isteği (Kafka'nın kendi hazırlık probu da broker API'sine soruyor) ve hiçbir bölümün liderinin eksik olmaması. **`kafka-topics`:** beklenen topic'ler var mı (`KAFKA_AUTO_CREATE_TOPICS_ENABLE=false`: eksik topic, yazan ve okuyan herkesin hatasıdır) ve **boyut eşiği**: topic'te tutulan mesaj sayısı (her bölümde en yeni offset - en eski offset; saklama süresi dolup silinenler sayılmaz). Eşik topic başına `MaxMessages`, yoksa hedefin `MaxMessages` değeri; aşılırsa sağlıksız (log seli ya da silinmeyen veri disk dolmadan görünür). Varsayılanlar: olay topic'leri 100.000, `logs.api` 1.000.000, `logs.workers` ve `logs.audit` 500.000 (log mesajı başına yaklaşık 1 KB ile kabaca 0,5-1 GB); ortama göre ayarlanır. Boyut **mesaj sayısıdır, bayt değil**: .NET Kafka istemcisi log dizini boyutunu (`DescribeLogDirs`) sunmuyor; bayt için brokerda `kafka-log-dirs.sh --describe`. Yeni topic eklenince ayara da yazılır: listede olmayan izlenmez.
- **Kafka: tüketici grupları** (`kafka-consumers`): sekiz grup (Order, Reservation ve Ticket inbox işçileri, Notification'ın üç grubu, denetim işçisi, Logstash); her grubun okuduğu topic'ler ayarda yazılı (`Groups:N:Topics`). Üç kural: (1) **gecikme** (grubun topic'lerinde en yeni offset - onaylı offset; onayı olmayan bölümde tutulan her mesaj bekliyor sayılır) `MaxLag` eşiğini aşarsa sağlıksız (varsayılan 1.000, `logstash-logs` 50.000; grupta ya da hedefte verilir); (2) grupta **üye yoksa** (`Empty` ya da `Dead`) kimse okumuyordur: süreç ölmüş ya da gruptan atılmıştır (denetim tüketicisindeki "boşta kalan tüketici" durumu), hata vermez ve `/health` yeşil kalır; (3) bekleyen mesaj var ama onaylı offset yoklamalar arasında hiç ilerlemiyorsa tüketici **takılmıştır**; düşük hacimli topic'te gecikme eşiğine hiç varmadan da olur. (2) ve (3) `StallSeconds` (180 sn) boyunca sürerse sağlıksız sayılır: bir işçinin yeniden başlaması ya da bir mesaj öbeğini işlemesi uyarı üretmesin; o zamana kadar açıklamada "Dikkat" olarak görünür. Kalemin ayrıntısında grup başına bir satır var (durum, üye sayısı, gecikme). Kafka grup offset sorgusunda çağrı başına tek grup kabul ettiği için gruplar paralel sorulur. Yeni tüketici grubu eklenince ayara da yazılır.
- **Hata oranı** (`/health/error-rate`, Telgraf'taki `ErrorRateHealthCheck`): Elasticsearch'te son 5 dakikada Error seviyesinde kaç API/worker logu var; 10'u aşarsa sağlıksız (`Alerting:ErrorRate`). API istek logunda 4xx de Error olduğu için 401, 403, 404, 409 gibi istemci hataları da sayılır; `healthcheck-api`'nin kendi logları ve APISIX'in kendi cevapları (502, 429, bilinmeyen adres) sayılmaz. Servis çalışıp sürekli hata veriyorsa `/health` yeşil kalır, bu yakalar. Sorgu yapılamazsa "hata yok" denmez, sağlıksız olur (uyarının kör kaldığı da bilinmeli). **Not:** bütün servisleri birlikte yeniden başlatmak (`compose up -d`) bağlantı hataları yüzünden kısa süre bu eşiği aşabilir; 5 dakika sonra yeşile döner.
- **Log hattı test satırı** (`log-hatti`, `hata-orani` kaleminin altında; `Alerting:LogPipeline`): hata oranı kontrolü yalnızca Elasticsearch'e **ulaşan** Error satırlarını sayar. Uygulama → Kafka → Logstash → Elasticsearch yolu takılırsa (Kafka ya da Logstash durursa; log yazıcısı Kafka kapalıyken olayları, istekleri yavaşlatmasın diye, sessizce düşürür) hata satırları da ulaşmaz, sayı 0 kalır ve hata uyarısı tam sorun varken susar. Bu yüzden `healthcheck-api` dakikada bir (`TestLineIntervalSeconds`) kendi loguna Information seviyesinde bir test satırı yazar (`LogPipelineTestLine`; hata oranına karışmaz, Kibana'da `log.logger` alanıyla ayrılır; günde 1.440 satır) ve kontrol son 5 dakikada (`MaxAgeSeconds`) en az bir test satırının Elasticsearch'e ulaştığını doğrular; ulaşmadıysa sağlıksız. Servis yeni başlamışsa ilk test satırına süre tanınır. Elasticsearch'e sorulamazsa "sorun yok" denmez. `MaxAgeSeconds` test satırı aralığından büyük olmalı; değilse servis açılmaz.
- **Takılan siparişler** (`takilan-siparisler`; `order-saga-worker`'ın `/health`'inde, panelde o kalemin altında; kurallar ve denemeler 4.3'te): servis ayakta ama sipariş ilerlemiyorsa (komutu yapacak worker kapalı ya da mesaj hata kuyruğuna düştü) `/health` yeşil kalırdı. Kontrol açık siparişlere bakar; ilerlemeyeni kategorisiyle ve nereye bakılacağıyla söyler, Slack mesajında bu cümle yazar. `ready` etiketi yok: worker'ı hazır-değil yapmaz, orkestratör yeniden başlatmaz (yeniden başlatmak takılan siparişi çözmez).
- **Slack** (`SlackHealthNotifier`): düştü ve düzeldi mesajları. Mesaj ortam adını (`ALERT_ENVIRONMENT`; aynı kanala birden çok ortam bağlanırsa karışmasın), neden satırlarını ("• *rabbitmq*: rabbitmq:5672 bağlantı kurulamadı") ve panel/Kibana bağlantısını taşır. Kütüphanenin kendi webhook bildirimcisi bırakıldı: onun `[[DESCRIPTIONS]]` yer tutucusu nedeni değil sabit bir İngilizce kalıp ("X healthcheck is failing") yazıyor ve nöbetçinin ihtiyacı olan neden mesajda olmuyordu. Düştü/düzeldi kararını kütüphane vermeye devam eder; yalnızca mesajı biz yazıp göndeririz (gövde uzunluğu belli gider: bazı webhook alıcıları parça parça gönderimi kabul etmez). Kütüphane Degraded'de de bildirim gönderir (işlenemeyen olay, RabbitMQ'ya bağlanamayan worker, kapalı Kibana: sistem çalışıyor ama bakılmalı); başlık seviyeyi ayırır: Unhealthy ":rotating_light: sağlıksız", Degraded ":warning: uyarı veriyor", düzelince ikisi için ":white_check_mark: düzeldi". Webhook adresi `HEALTH_WEBHOOK_URL` (`deploy/.env`, gizli bilgi, repoya girmez); boşsa uyarı gitmez (açılışta Warning yazılır), panel ve admin sayfası çalışır. Gönderim hatası yoklamayı bozmaz: uyarı loglanır. Bir arıza birden çok kalemi etkileyebilir (RabbitMQ düşünce dört worker ve `altyapi` birlikte, 5 mesaj). **Bilinen sınır (2026-12-26'da geçici panel örneğinde ve sahte alıcıyla gözlendi):** kütüphane varsayılanında sağlıksız kalem her yoklamada yeniden bildirilir, yalnızca geçişte değil: 10 sn yoklamada 35 sn süren bir arızada 3 ":rotating_light:" mesajı geldi, yani canlıdaki 60 sn'lik yoklamada arıza sürdükçe dakikada bir mesaj gelir. Kütüphane bunu tek sefere (`SetNotifyUnHealthyOneTimeUntilChange`) ya da en az aralığa (`SetMinimumSecondsBetweenFailureNotifications`) indirebiliyor; henüz seçilmedi.
- **Denendi** (sahte Slack alıcısıyla; gerçek Slack adresiyle denenmedi; yoklama o zaman 30 sn'ydi): her şey sağlıklıyken mesaj yok. `notification-api` durdurulunca birkaç saniyede ":rotating_light: sağlıksız" ("Connection refused (notification-api:8080)"), açılınca yaklaşık yarım dakikada ":white_check_mark: düzeldi". RabbitMQ durdurulunca `altyapi` sağlıksız ("rabbitmq:5672 bağlantı kurulamadı") ve dört worker `masstransit-bus` Degraded (toplam 5 mesaj). Vital olmayan Kibana durdurulunca ":warning: uyarı veriyor", docker sağlığı etkilenmedi.
- **Denendi: Kafka ve log hattı test satırı** (geçici bir `healthcheck-api` örneğiyle, Slack kapalı; broker durdurulmadı, worker'lara ve gerçek Slack adresine dokunulmadı; Kafka'da açılan iki deneme grubu sonra silindi): sağlıklıyken üç Kafka kalemi ilk yoklamada (soğuk başlangıç dahil) yaklaşık 15-85 ms'de yeşil, sayılar Kafka'nın CLI çıktısıyla birebir. Eşikler bilerek düşürülünce `kafka-topics` "logs.workers 243 mesaj (eşik 100); catalog.events 10 mesaj (eşik 5)" diye sağlıksız. Deneme gruplarıyla, StallSeconds 20 sn iken: üyesiz grup anında "gecikme 9 (eşik 5)", süre dolunca "üyesiz (Empty), 9 mesaj bekliyor, 21 sn'dir"; hiç oluşmamış grup "üyesiz (Dead)"; canlı üyesi olup hiç onaylamayan grup "10 mesaj bekliyor, ilerlemiyor, 22 sn'dir"; süre dolmadan hiçbiri işaretlenmedi. Kafka adresi olmayan bir adrese çevrilince üç kalem de zaman aşımı süresi içinde (3 sn) "Local: Broker transport failure" ile sağlıksız oldu ve konteyner çıktısına istemci gürültüsü düşmedi. Test satırı: ilk satır açılıştan yaklaşık 9 sn sonra Elasticsearch'te; hat "kör" gösterilince (kontrol test satırının bulunmadığı indekse baktırıldı) `log-hatti` sağlıksız oldu ve `/health/error-rate` 503 dönerken `hata-orani` "0 hata" diyerek yeşil kaldı: kapatılan kör nokta bu. Birim testleri çalıştırılmadı.
- **Panelin kendi arayüzü** `http://127.0.0.1:9095` (yalnızca bu makineden; Kibana gibi), gateway'de rotası yok. Geçmiş bellekte tutulur: panel yeniden başlayınca sıfırlanır (kalıcı geçmiş istenirse Postgres sağlayıcısına geçilir).
- **Panelin kendi logları sessiz** (healthcheck-api'nin `Serilog` ayarı): istek logu Warning'e indirildi, paneli açınca oluşan `GET /healthchecks-api` gibi satırlar yazılmaz (4xx ve 5xx istek satırları yine yazılır); kontrol düşünce çerçevenin yazdığı `DefaultHealthCheckService` satırları Fatal'e indirildi. Sebep: bu satırlar `logs-gise.api-*` akışının yaklaşık %37'sini oluşturuyordu ve işe yaramıyordu: hata oranı kontrolü `healthcheck-api`'yi zaten saymaz, düşen kontrolün nedeni panelde ve Slack'te var. Konteyner çıktısında da görünmezler (aynı ayar).
- **Admin sayfası** (Yönetim → Sistem durumu, `/sistem-durumu`): `GET /api/system/health` (gateway'de yalnızca admin: tokensız 401, müşteri 403). Her kalem yeşil/sarı/kırmızı, son kontrol zamanı ve (sorunluysa) nedeni; sorunlu kalemler açık gelir, sayfa 15 sn'de bir yenilenir. Telgraf'tan farkı: oradaki durum ucu kimliksizdi; servis adları, hata metinleri ve altyapı adresleri saldırgana keşif verdiği için burada yalnızca admin.
- **Bağımlılık notu:** `AspNetCore.HealthChecks.UI` Kubernetes servis keşfi için `KubernetesClient 15.0.1` getiriyor ve o sürümde CVE-2025-9708 (Kubernetes API sunucusunun sertifika zinciri doğrulanmıyor) var. Panel o istemciyi yalnızca Kubernetes keşfi açıksa kullanır (bizde kapalı); yine de tarayıcılar uyarmasın diye 17.0.14'e sabitlendi (`Directory.Packages.props`). Tek başına sabitleme paneli bozuyor (eski sürüme göre derlenmiş kod `IdentityModel`'i istiyor); `IdentityModel.OidcClient` de doğrudan eklenerek çözüldü. Paket yükseltilince bu iki satır gözden geçirilmeli.

---

### 3.14 Audit: denetim kayıtları sayfası

- **Ne:** admin için Yönetim → Denetim kayıtları (`/denetim-kayitlari`). Girişler, çıkışlar, parola/e-posta/iki aşamalı doğrulama değişiklikleri (Keycloak olayları), rol verme/alma ve iş işlemleri (etkinlik, sipariş, ödeme, bilet aktarma) yeniden eskiye, sayfada 20.
- **Kaynak:** Elasticsearch'in `logs-gise.audit-*` akışı (365 gün saklanır). Aynı kayıtlar `gise_audit` veritabanına da yazılır (`audit-log-worker`); sayfa Elasticsearch'ten okur (Elasticsearch kapalıyken sayfa 503 verir, servis ayakta kalır: sağlık Degraded).
- **Servis:** `audit-api` (`src/Services/Audit`, Application / Infrastructure / Presentation; Identity gibi veritabanı yok). Tek uç: `GET /api/audit/records?action&outcome&actorId&from&to&page&pageSize`. pageSize en fazla 100 (varsayılan 20); Elasticsearch'in sınırı yüzünden en fazla ilk 10.000 kayda ulaşılır, ötesi için tarihle daraltılır. Yanıt `PagedResult` (Kullanıcılar sayfasıyla aynı kalıp).
- **Yetki:** yalnızca admin (tokensız 401, müşteri 403); gateway'de ve serviste. Kayıtlar kişisel veri içerir (kimlik, IP).
- **Hesap:** `audit_reader` (`AUDIT_PASSWORD`): yalnızca `logs-gise.audit-*` okuyabilir, yazamaz (`deploy/elasticsearch/setup.sh`). `health_reader` denetim akışını bilerek göremez; iki hesap ayrı.
- **Alanlar:** zaman, işlem (`event.action`), sonuç (`event.outcome`), kaydı yazan servis, işlemi yapan (`actor.id`, rolleri), IP, yol, ileti, alanda değişenler ve hedef (`target.*`, düzleştirilmiş: `user.id`, `role.name`). Listedeki kullanıcı kimliğine tıklamak o kullanıcının kayıtlarına daraltır; kimlik e-postaya çevrilmez (Keycloak kimliği gösterilir).
- **Kapsam dışı:** uygulama logları (hatalar) bu sayfada yok; onlar Kibana'da.

### 3.15 Catalog: önbellek

- **Ne:** Catalog'un okuma ağırlıklı dört sorgusu Redis'te tutulur: etkinlik detayı (`GET /api/events/{id}`), mekân listesi (`GET /api/venues`), mekân detayı (`GET /api/venues/{id}`) ve Order'ın her siparişte sorduğu etkinlik özeti (gRPC `GetEventSummary`).
- **Süreler appsettings'te:** `Cache:TtlMinutes:<grup>` (dakika). Gruplar `Event` (etkinlik detayı) 5, `EventSummary` (gRPC özeti) 5, `Venue` (mekân listesi ve detayı) **60**; tanımsız grup `Default`'a (yoksa 5 dk'ya) düşer, `0` o grubun önbelleğini kapatır, sayı olmayan değer okumayı bozmaz. Local ve staging aynı dosyadan okur; ortam değişkeniyle ezilebilir (`Cache__TtlMinutes__Venue=15`). Mekân nadir değişir ve her değişiklik anahtarı siler, o yüzden uzun tutulur. Telgraf süreyi sorguda sabit tutar; burada ortama göre değişebilsin diye sorgu yalnızca grup adını söyler.
- **Yöntem (Telgraf'ınki):** sorgu `ICacheableQuery` ile anahtarını ve süresini söyler; MediatR `CachingBehavior` (Validation'dan sonra) önce Redis'e bakar, yoksa handler'ı çalıştırıp sonucu yazar. Hata veren sorgu (404, 422) yazılmaz. Komut handler'ları kaydettikten sonra ilgili anahtarı siler (`ICacheService.RemoveAsync`).
- **Redis düşerse:** `RedisCacheService` hata alınca devre kesiciyi açar ve `Redis:CircuitOpenSeconds` (10 sn) boyunca önbelleği atlar; istek veritabanından döner. Bağlantı yokken komut kuyruğa alınmaz (`BacklogPolicy.FailFast`; yoksa her komut 5 sn kuyrukta bekliyordu) ve komut zaman aşımı kısadır (`Redis:CommandTimeoutMilliseconds`, 500 ms). `catalog-api` açılırken Redis'i beklemez.
- **Anahtarlar:** `catalog:event:{id}`, `catalog:event-summary:{id}`, `catalog:venue:{id}`, `catalog:venues`. Koltuk kilitleriyle aynı Redis; `catalog:` öneki karışmayı önler. `maxmemory` ve çıkarma politikası verilmez: çıkarma, çift satışı önleyen koltuk kilitlerini de silerdi.
- **Taslak sızmaz:** etkinlik detayı izleyiciye göre değişir (taslağı yalnızca sahibi ve admin görür). `GetEventByIdResponse.CanBeCached` yalnızca `Published` ve `Cancelled` için true; taslak ve onay bekleyen hiç yazılmaz, her seferinde handler'dan gelir. Yazılan yanıt her izleyiciye aynıdır.
- **Silme noktaları:** `CreateEvent` dışındaki her etkinlik komutu o etkinliğin detay ve özet anahtarını siler (`CacheKeys.ForEvent`; birden çok anahtar tek Redis çağrısıyla). `UpdateEvent` taslağı başka mekâna taşıdıysa iki mekânın anahtarlarını da siler. `CreateEvent` ve `DeleteEvent` mekânın `HasEvents` bilgisini değiştirdiği için mekân anahtarlarını da siler. Mekân komutları mekân ve liste anahtarını siler; `UpdateVenue` ek olarak mekândaki etkinliklerin anahtarlarını siler (özet mekân adını ve şehri taşır). Mekânda etkinlik varken yerleşim değişmez ve mekân silinemez; o komutlarda silinecek etkinlik anahtarı yoktur.
- **"Başladı mı" önbellekte değil:** `GetEventSummary` önbellekten gelse de `CatalogGrpcService` etkinliğin başlayıp başlamadığına her çağrıda bakar.
- **Önbelleğe alınmayanlar:** `GetEventSeats` (Reservation'ın `EventUpdated` sonrası taze fiyat okuması gerekir), `ListPublishedEvents`, koltuk durumu, kullanıcıya özel listeler, Search.
- **Silme devre kesiciye bakmaz:** silinemeyen anahtar bayat veri demektir; Redis dönmüşse hemen denenir (bağlantı yokken `FailFast` olduğu için ucuzdur) ve başarısızlık günlüğe yazılır. Redis bağlantısı ilk istekte değil açılışta kurulur (`ConnectTimeout` 2 sn).
- **Bilinen sınır:** bir okuyucu eski değeri okuyup komutun silmesinden sonra yazarsa ya da silme Redis kesintisine denk gelip başarısız olursa kayıt TTL dolana kadar eski kalabilir (etkinlikte 5, mekânda 60 dakika; başarısız silme günlüğe yazılır). Mekân süresi uzun olduğu için bu sınır orada daha geniş; kabul edildi, gerekirse `Cache__TtlMinutes__Venue` düşürülür.
- **Telgraf'tan farklar:** süre sorguda değil appsettings'te (`CacheGroup`); `CanBeCached` (Telgraf her sorguyu saklar); `ICacheService`'te yalnızca oku/yaz/sil; devre durumu statik değil örneğe ait; zaman aşımı (`TimeoutException`, `RedisException`'dan türemez) da devreyi açar; `FailFast`.
- **Ölçüm** (yerel yığın, 20.000 istek, 50 paralel bağlantı, doğrudan `catalog-api`'ye, `ab`): etkinlik detayı 543 → 1670 istek/sn (p50 59 → 19 ms), mekân detayı 568 → 1697 (60 → 16 ms), mekân listesi 725 → 1590 (53 → 19 ms). Veri küçüktür (tek mekân, 75 koltuk); kazanç büyük mekânlarda ve gerçek yükte artar.

## 4. Satın alma saga'sı

Order servisi akışı **yöneten** taraftır (orkestrasyon). Diğer servisler yalnızca kendilerine gelen komutu yapar ve sonucu bildirir; birbirlerini tanımazlar.

### 4.1 Mutlu yol

```mermaid
sequenceDiagram
    autonumber
    actor U as Kullanıcı
    participant O as Order (saga)
    participant R as Reservation
    participant P as Payment
    participant T as Ticket
    participant K as Kafka

    U->>O: Sipariş oluştur (etkinlik, koltuklar)
    O->>R: ReserveSeats
    R-->>O: SeatsReserved (10 dk geçerli)
    O->>P: ProcessPayment (idempotency key = PaymentId, her deneme ayrı)
    P-->>O: PaymentSucceeded
    O->>R: ConfirmSeats
    O->>T: IssueTickets
    T-->>O: TicketsIssued
    O->>K: OrderCompleted
    T->>K: TicketsIssued (Notification e-postayı gönderir)
```

### 4.2 Durumlar ve telafi

```mermaid
stateDiagram-v2
    [*] --> KoltukBekleniyor: Sipariş oluşturuldu
    KoltukBekleniyor --> OdemeBekleniyor: SeatsReserved
    KoltukBekleniyor --> Iptal: SeatReservationFailed
    OdemeBekleniyor --> BiletBekleniyor: PaymentSucceeded
    OdemeBekleniyor --> Iptal: PaymentFailed / ReleaseSeats
    OdemeBekleniyor --> ZamanAsimi: 10 dk doldu / ReleaseSeats
    BiletBekleniyor --> Tamamlandi: TicketsIssued
    BiletBekleniyor --> IadeEdiliyor: TicketIssueFailed / RefundPayment
    IadeEdiliyor --> Iptal: PaymentRefunded / ReleaseSeats
    Tamamlandi --> [*]
    Iptal --> [*]
    ZamanAsimi --> [*]
```

| Başarısız adım | Telafi |
|---|---|
| Koltuk tutulamadı | Yok; sipariş iptal |
| Ödeme başarısız | Koltukları bırak |
| 10 dakikada ödeme gelmedi | Koltukları bırak; sipariş zaman aşımı |
| Bilet üretilemedi | Parayı iade et, ardından koltukları bırak |

**Kurallar**
- Her komut ve cevap **idempotent** işlenir: aynı mesaj iki kez gelirse ikinci kez etkisi olmaz (MassTransit inbox/outbox).
- Zaman aşımı saga'nın kendi zamanlayıcısıyla yönetilir (MassTransit + Quartz, bkz. 4.3). RabbitMQ'nun gecikmeli mesaj eklentisi kullanılmaz: arşivlendi ve RabbitMQ 4.3'te çalışmıyor (dayandığı Mnesia kaldırıldı).
- Bir telafi adımı da başarısız olabilir. Bu durumda mesaj yeniden denenir (1, 5, 15 sn), sınır aşılınca `_error` kuyruğuna düşer. Saga'da ayrı bir "elle müdahale gerekli" durumu yok. Saga açıkken ilerlemeyen sipariş **takılan sipariş denetimiyle** yakalanır (4.3, 3.13); saga kapandıktan sonra başarısız olan iade ya da koltuk bırakma yalnızca `_error` kuyruğunda görünür ve o kuyrukları izleyen uyarı henüz yok (bkz. 8).

### 4.3 Uygulama (Order + Reservation)

Saga'nın koltuk tutma kısmı. Ödeme ve bilet adımları 4.5'te.

- **MassTransit 8.5.x** (Apache-2.0). Saga durum makinesi `OrderStateMachine` (`Gise.Order.Application/Sagas`), `order-saga-worker`'da çalışır; durumu `order_sagas` tablosunda (sonraki adımların ihtiyaç duyduğu etkinlik ve müşteri bilgisiyle). order-api yalnızca sipariş açıp outbox'a yazar. Müşterinin gördüğü sipariş (`orders`) her adımda saga ile aynı transaction'da güncellenir.
- **Uçlar** (giriş yapmış müşteri; gateway'de `/api/orders`):
  - `POST` (etkinlik, koltuklar) → 202 ve siparişin ID'si; durum `Pending`. Koltuklar arkada tutulur, sonucu `GET {id}` gösterir.
  - Sipariş açılırken order-api etkinliğin özetini Catalog'a gRPC ile sorar (`GetEventSummary`); ad, tarih ve mekân siparişe kopyalanır, Siparişlerim Catalog'a sormadan listelenir. Etkinlik yoksa 404, yayında değilse, iptal edilmişse ya da başlamışsa 422 `STOCK_NOT_ON_SALE`; sipariş hiç açılmaz. Catalog'a ulaşılamazsa 503 `SERVICE_UNAVAILABLE`.
  - `GET {id}` (sahibi ve admin), `GET mine`.
  - `POST {id}/cancel`: yalnızca `AwaitingPayment` iken (değilse 422 `ORDER_NOT_CANCELLABLE`).
- **Akış:**
  - Sipariş açılınca `OrderSubmitted` siparişle aynı transaction'da outbox'a yazılır; saga `ReserveSeats` komutunu `reserve-seats` kuyruğuna gönderir.
  - Reservation `SeatsReserved` ile cevap verirse sipariş `AwaitingPayment` olur; koltuklar ve fiyatlar siparişe kopyalanır. Ödeme süresi tutmanın bitişine eşitlenir.
  - `SeatReservationFailed` gelirse sipariş sebebiyle `Cancelled` olur (koltuk dolu, etkinlik satışta değil, aynı etkinlikte ödemesi bekleyen başka sipariş var).
  - Müşteri vazgeçerse ya da süre dolarsa `ReleaseSeats` gönderilir; sipariş `Cancelled` ya da `Expired` olur.
  - Reservation hiç cevap vermezse sipariş açılışta kurulan zaman aşımıyla `Expired` olur ("Koltuklar zamanında tutulamadı"); saga yine de `ReleaseSeats` gönderir.
  - Kapanan saga'nın satırı silinir, sipariş geçmiş olarak kalır. Kapandıktan sonra gelen geç cevaplar yok sayılır.
- **Zaman aşımı:** MassTransit + Quartz; planlanan mesajlar Order veritabanındaki `qrtz_*` tablolarında (migration `AddQuartzTables`), worker yeniden başlasa da kaybolmaz. Kümelenme açık; her kopya kendi kimliğini alır.
- **Takılan sipariş denetimi** (2026-12-26): sipariş her adımda bir komutun cevabını bekler; komutu yapacak worker kapalıysa ya da mesaj `_error` kuyruğuna düştüyse cevap gelmez ve sipariş sessizce bekler (zaman aşımı yalnızca ödeme öncesinde ve ödeme sürerken var). `order-saga-worker`'ın `/health`'ine `takilan-siparisler` kontrolü eklendi (`StuckOrdersHealthCheck`); inbox worker'ındaki `dead-letters` kontrolüyle aynı düzen: worker kendi veritabanına bakar, panel yoklar, Slack'e haber verir. Yeni servis ya da konteyner yok, panel tarafında değişiklik yok. Saga satırı olan her sipariş (biten saga'nın satırı silinir) adımına göre değerlendirilir:
  - **Makine işi adımlar** (koltuk tutma `SeatsPending`, koltuk satışı `SeatsConfirming`, bilet çıkarma `TicketsIssuing`): siparişin son ilerlediği andan (`orders.updated_at`, hiç güncellenmediyse `created_at`) `StuckOrders:MaxStepMinutes` (5 dk) geçtiyse takılı. Para alınmış iki adım en ağır olanıdır (müşteri ödedi, bilet yok).
  - **Ödeme beklenirken ve ödeme sürerken** (`PaymentPending`, `PaymentProcessing`): müşteriye ve sağlayıcıya bağlı, uzun sürebilir; bekleme tek başına alarm değil, çünkü saga'nın zaman aşımı süre dolunca siparişi kapatır. Süre dolalı `StuckOrders:ExpiryGraceMinutes` (2 dk) geçtiyse zamanlayıcı çalışmamış demektir. Cevapsız ödeme (kart sonu `0005`) süre dolana kadar bekler ve alarm vermez.
  - **Saga'sı hiç başlamamış sipariş** (`Pending`, saga satırı yok): 5 dk'dan eskiyse takılı.
  - **Sonuç:** takılan varsa Unhealthy. Cümle kategoriyi, adedini, en eski yaşını ve nereye bakılacağını yazar (ör. "para alındı, bilet çıkmadı (ticket-command-worker): 2, en eskisi 12 dk"); Slack'e giren tek şey bu cümledir ve bildirici 300 karakterde keser: beş kategori birlikte olursa sondaki, en önemsiz olan kesilir. Hangi siparişler olduğu kontrolün `data`'sında (en eski 10 sipariş kimliği), panelde. Veritabanı sorgusu yapılamazsa kontrol "denetlenemedi" diye sağlıksız döner, sessizce yeşil kalmaz.
  - **Sınırlar:** (1) Sipariş satırı saga'nın her geçişinde değil yalnızca bazılarında güncellenir; para alındıktan sonraki iki adımda "son ilerleme" aslında "Öde"ye basılan andır. Test sağlayıcısında ödeme saniyeler sürdüğü için fark etmez; gerçek sağlayıcıda (3-D Secure dakikalar sürebilir) yanlış alarm verebilir, o zaman saga durumuna geçiş zamanı eklenmeli (migration gerekir). (2) Saga kapandıktan sonra başarısız olan iade ya da koltuk bırakma bu kontrole girmez (bkz. 8). (3) Worker hiç ayakta değilse kontrol de çalışmaz; onu panel zaten "bağlantı kurulamadı" diye yakalar. (4) Staging'e bir sonraki imaj ve elle dağıtımla gelir; ayar worker'ın appsettings'inde olduğu için k8s tarafında değişiklik gerekmez.
  - **Denendi** (yerelde, yalıtılmış düzenekte: geçici Postgres ve RabbitMQ, yeni imajdaki worker, geçici bir panel örneği ve sahte Slack alıcısı; gerçek yığındaki hiçbir worker durdurulmadı, gerçek Slack'e mesaj gitmedi): (a) 9 "takılmamış" sipariş (süresi dolmamış ödeme bekleyenler, süresi 30 sn önce dolmuş ama pay içinde olan, cevapsız ödeme ve 7 dk önce güncellenmiş ama süresi dolmamış, saniyelerdir ilerleyen koltuk satışı ve bilet adımı, yeni açılmış, kapanmış sipariş) takılı sayılmadı; 7 takılı sipariş 5 kategoride, doğru adet ve yaşla bulundu. (b) Gerçek durum makinesi RabbitMQ'ya gönderilen mesajlarla adım adım sürüldü: MassTransit'in `order_sagas`'a yazdığı durum adları kodla birebir aynı; her durumda taze sipariş yeşil, 20 dk önce açılmış gibi gösterilince doğru kategoride sağlıksız. (c) Deneme veritabanı durdurulunca kontrol "denetlenemedi" döndü (açıklamada istisna metni yok), veritabanı dönünce kendiliğinden yeşile döndü. (d) Panel örneği → sahte Slack: sağlıklıyken mesaj yok; takılı siparişler yazılınca ":rotating_light: *order-saga-worker* sağlıksız" ve neden satırı, silinince ":white_check_mark: düzeldi". (e) Gerçek yığında `order-saga-worker` yeni imajla yeniden oluşturuldu: sağlıklı, kalem yeşil ("açık sipariş: 0"), gerçek panelde 25 kalemin hepsi yeşil, başlangıç logunda tek Warning var: Quartz'ın "zamanlayıcı kimliği otomatik üretildi" uyarısı (`SchedulerId = "AUTO"` ayarı bilerek böyle, bu değişiklikle ilgisi yok). **Denenmedi:** gerçek yığında gerçekten takılmış sipariş (bunun için çalışan bir worker'ı durdurmak gerekirdi), gerçek Slack, staging, yük altında davranış.
- **Güvenilirlik:** iki tarafta da MassTransit'in EF Core inbox/outbox'ı. Tabloları `mt_` önekli (`mt_inbox_state`, `mt_outbox_message`, `mt_outbox_state`), Kafka tarafındaki kendi tablolarımızla (`inbox_messages`, Catalog'da `outbox_messages`) karışmasın. Kafka'ya henüz olay göndermeyen Order ve Reservation'da kendi outbox tablosu yok; olay gönderecekleri zaman eklenir. Geçici hatalar 1, 5, 15 sn aralıkla yeniden denenir, sonra `_error` kuyruğuna düşer.
- **Tekrar ve sıra:**
  - Redis kilidinin değeri siparişin ID'sidir: `ReserveSeats` yeniden gelirse Lua betiği kendi kilidini tanır, siparişin var olan tutması döner (`seat_holds.order_id` benzersiz).
  - `ReserveSeats` ve `ReleaseSeats` ayrı kuyruklarda olduğu için sıraları garanti değildir. "Bırak" önce gelirse sipariş için "bırakıldı" kaydı yazılır; sonradan gelen "tut" koltuk tutmaz (`HOLD_ORDER_CLOSED`).
- **Ayarlar:** `OrderRules` (ödeme süresi 10 dk), `RabbitMq`, `Catalog` (gRPC adresi). Siparişte en fazla 5 koltuk sınırı ayar değil, `CreateOrderCommandValidator`'da düz sayıdır. Hesap başına toplam sınır ve ödenmeyen bekletme kotası Reservation'dadır (bkz. 5.1).
- **Ön yüz:**
  - Yayındaki etkinliğin sayfası **3D salonla açılır** (2026-12-14): ekranın çoğunu sahne ve salon kaplar, etkinlik bilgisi (ad, tarih, saat, mekân, en düşük fiyat) sağdaki panelin başında yazar; 2D koltuk ızgarası yoktur. En fazla 5 koltuk seçilir; seçim yapıldıkça panelin altında toplam ve "Satın al" durur. Giriş yapılmamışsa önce girişe gider. Telefonda salon üstte, bilgi ve bölümler altında akar; "Satın al" çubuğu ekranın altında sabit kalır. Taslak, onay bekleyen ve iptal edilmiş etkinlikte salon yoktur (koltuk haritasını Reservation yayından sonra hazırlar): afişli üst bölüm ve yöneten kişiye bölüm/fiyat listesi gösterilir.
  - **3D salon:** solda mekânın tipine göre kurulmuş 3D salon, sağda etkinlik bilgisi, bölümler (tıklayınca kamera oraya uçar; fiyat, kat ve yön yazar), seçilenler ve satın alma. Koltuğun üstüne gelinince bölüm, sıra, numara, fiyat ve durum görünür; tıklayınca seçilir (aynı 5 koltuk sınırı, dolu ya da başkasının sepetindeki koltuk için kısa bir uyarı). "Koltuktan bak" kamerayı seçilen koltuğa oturtur: sahne oradan nasıl görünüyor. Renk bölümün **fiyat kademesini** gösterir (aynı fiyatlı bölümler aynı renkte); kehribar sepette, koyu dolu, beyaz seçili. Anlık güncellemeler (SeatMap) renkleri değiştirir. **Yedek liste:** tarayıcı WebGL açamazsa salonun yerinde sıra sıra düğmelerle koltuk listesi görünür ve satın alma yine mümkündür; WebGL açılan tarayıcıda 2D liste yoktur. Bilinen sınır: 3D salonda koltuk seçmek fare ya da dokunmatik ister; klavye ve ekran okuyucu için yalnızca bölüm ve seçim listeleri vardır.
  - **Teknik:** düz `three` (react-three-fiber yok), ayrı bir pakette (`VenueScene3D`, yaklaşık 150 KB gzip; ana paket etkilenmez); etkinlik sayfası açılırken, etkinlik ve mekân istekleriyle birlikte inmeye başlar, mekân düzenleyicisi ise önizlemeyi açarken indirir. `src/Client/src/venue3d/`: `layout.ts` saf geometri (mekân tipine göre koltuk, basamak ve bölüm yerleşimi; DOM ya da WebGL bilmez), `stages.ts` sahne ve salon kabuğu (perde, org, kubbe, LED duvar, ışık huzmeleri), `scene.ts` kamera, seçim ve çizim döngüsü, `VenueScene3D.tsx` React sarmalayıcı. Koltuklar tek `InstancedMesh`'tir (5000 koltuk tek çizim çağrısı); durum ve seçim yalnızca renk dizisini günceller, yerleşim yalnızca bölüm ya da koltuk sayısı değişince yeniden kurulur. Sekme görünmezken çizim durur. Tarayıcı WebGL açamazsa sahne `onUnsupported` ile haber verir ve yedek liste devreye girer. Üst çubuğun yüksekliği `--header-h` olarak ölçülür; etkinlik sayfasındaki sahne kalan yüksekliği doldurur. Sunucu sıra adlarını metin olarak sıralar (`"10"` `"2"`den önce gelir); ön yüz doğal sıraya (`2 < 10`, `A < B < AA`) çevirir (`lib/rows.ts`).
  - **Mekân düzenleyici** (admin): tip seçimi küçük çizimli kartlarla, bölümde yön ve kat seçilir (düz salonda yalnızca sol, orta ya da sağ blok sütunu; katsız), sıralar ızgara olarak girilir (sıra sayısı, ilk sıradaki koltuk, her sırada artış; düzensiz sıralar tek tek düzenlenir) ve sağda **canlı 3D önizleme** yazarken (280 ms bekleyip) yenilenir. Yeni mekân tipin örnek yerleşimiyle açılır.
  - Sipariş sayfası (`/siparis/:id`): koltuklar tutulurken saniyede bir yoklar; "ödeme bekleniyor"da geri sayım, koltuklar ve toplam, kart formu (4.5), "Siparişten vazgeç". Kapanan siparişte sebebi ve koltuk seçimine dönüş.
  - Siparişlerim (`/siparislerim`): en yenisi önce, etkinlik, durum, toplam.
- **Denendi:** başarılı sipariş, dolu koltuk, aynı etkinlikte ikinci sipariş, yetki, vazgeçme, ödeme süresinin dolması ve Reservation kapalıyken siparişin askıda kalmaması (süreler test için 1 dakikaya indirilerek).

### 4.4 Etkinlik iptal edilince ve tarihi değişince

Catalog `EventCancelled` ve `EventUpdated` olaylarını Kafka'ya gönderir (bkz. 3.5). Bilet sahiplerini ilgilendiren işler bu olayları dinleyen servislerde yapılır; bu servisler yazılırken uygulanacak.

**İptal (`EventCancelled`): tam iade, otomatik.** Kullanıcının bir şey yapması gerekmez.

1. **Reservation** satışı hemen durdurur: yeni `ReserveSeats` reddedilir, tutulan koltuklar bırakılır.
2. **Order** (`order-inbox-worker`, uygulandı):
   - tamamlanmış her siparişin parasını iade eder (`RefundPayment`, order-api gibi bus outbox'a yazılır, `order-saga-worker` gönderir); sipariş `Refunded` ("İade edildi") olur. Olay ikinci kez gelirse iade edilmiş sipariş artık tamamlanmış sayılmaz, ikinci iade gitmez;
   - ödemesi süren sipariş saga'nın kendi telafisiyle iade edilir: koltuk satışı (`ConfirmSeats`) ya da bilet adımı (`IssueTickets`) reddedilir;
   - bu etkinlik için yeni sipariş açılmaz: Catalog'un `GetEventSummary`'si iptal edilen etkinlik için 422 döner.
3. **Payment** kesintisiz tam iade yapar.
4. **Ticket** biletleri geçersiz yapar; kapıda okutulunca reddedilir (uygulandı, bkz. 3.8).
5. **Notification** her bilet sahibine iptal sebebi ve iade bilgisiyle e-posta gönderir (uygulandı, bkz. 3.9).

**Tarih değişikliği (`EventUpdated`, `PreviousStartsAt` farklıysa):**

- Biletler yeni tarih için geçerli kalır.
- Notification bilet sahiplerine eski ve yeni tarihi bildirir (uygulandı, bkz. 3.9).
- Yeni tarihe gelemeyecek bilet sahibi, **yeni tarihten önce iade talep edebilir**; iade tam yapılır. Talep Order üzerinden açılır, aynı iade akışı (`RefundPayment`) çalışır.

**Fiyat değişikliği:** yalnızca bundan sonraki satışları etkiler; satılmış biletlere fark iadesi ya da ek ücret yoktur.

### 4.5 Ödeme ve bilet adımları (Order + Payment + Reservation + Ticket)

```mermaid
stateDiagram-v2
    [*] --> SeatsPending: OrderSubmitted
    SeatsPending --> PaymentPending: SeatsReserved
    PaymentPending --> PaymentProcessing: Öde / ProcessPayment
    PaymentProcessing --> PaymentPending: PaymentFailed (kart reddedildi)
    PaymentProcessing --> SeatsConfirming: PaymentSucceeded / ConfirmSeats
    PaymentProcessing --> Expired: süre doldu / RefundPayment + ReleaseSeats
    SeatsConfirming --> TicketsIssuing: SeatsConfirmed / IssueTickets
    SeatsConfirming --> Cancelled: SeatConfirmationFailed / RefundPayment + ReleaseSeats
    TicketsIssuing --> Completed: TicketsIssued
    TicketsIssuing --> Cancelled: TicketIssueFailed / RefundPayment + ReleaseSeats (satış geri alınır)
```

- **Uç:** `POST /api/orders/{id}/pay` (yalnızca siparişin sahibi) → 202 ve denemenin kimliği (`paymentId`). Gövde: kart numarası (16 hane), son kullanma ayı ve yılı, güvenlik kodu (3 hane). Kart order-api'de yalnızca doğrulanır, hiçbir yere yazılmaz; saga'ya ve Payment'a **son dört hanesi** gider. Sipariş `AwaitingPayment` değilse ya da süresi geçtiyse 422 `ORDER_NOT_PAYABLE`.
- **Akış:**
  - order-api `OrderPaymentRequested` mesajını outbox'a yazar; saga siparişi `PaymentProcessing` yapar, denemeyi siparişe (`last_payment_id`) ve saga'ya yazar, `ProcessPayment` komutunu (`PaymentId`, tutar, son dört hane) `process-payment` kuyruğuna gönderir. Tutar, koltuklar tutulurken Reservation'ın bildirdiği toplamdır (saga'da `amount`).
  - **Reddedilirse** (`PaymentFailed`) sipariş sebebiyle yeniden `AwaitingPayment` olur; müşteri süre dolana kadar başka kartla dener. Ödeme sürerken vazgeçme ve ikinci "Öde" yok sayılır.
  - **Para alınırsa** (`PaymentSucceeded`) zaman aşımı iptal edilir, `ConfirmSeats` gönderilir. Reservation koltukları satar (`Sold`), tutmayı `Confirmed` yapar ve Redis kilitlerini kaldırır.
  - **Koltuklar satılınca** (`SeatsConfirmed`) saga `IssueTickets`'ı (etkinlik bilgisi ve koltuklar siparişten) `issue-tickets` kuyruğuna gönderir; `TicketsIssued` gelince sipariş `Completed`. Bu adım boyunca sipariş `PaymentProcessing` görünür.
  - **Bilet çıkarılamazsa** (`TicketIssueFailed`: etkinlik bu arada iptal edildi, koltuğun geçerli bileti var) para iade edilir ve `ReleaseSeats` gönderilir; Reservation satılmış koltukları yeniden `Available` yapar, tutmayı `Released`. Sipariş sebebiyle `Cancelled`.
  - **Koltuklar satılamazsa** (`SeatConfirmationFailed`: tutma bırakılmış, koltuk başka siparişe satılmış) para iade edilir, koltuklar bırakılır, sipariş sebebiyle `Cancelled`.
  - **Süre ödeme sürerken dolarsa** (sağlayıcı cevap vermedi, test kartı `0005`, ya da Payment kapalı) sipariş `Expired` olur; `RefundPayment` ve `ReleaseSeats` gönderilir.
- **Payment:**
  - `payments` her denemenin satırıdır; `id` = `PaymentId`. Aynı komut iki kez gelirse sağlayıcıya yeniden gidilmez, ilk sonuç döner. Bir siparişin parası en fazla bir kez çekilir: `order_id` üzerinde, yalnızca `Succeeded` ve `Refunded` satırları kapsayan tekil indeks.
  - `order_payments` sipariş başına tek satırdır (`id` = siparişin ID'si): hangi denemeyle ödendiği (`paid_payment_id`) ve siparişin kapanıp kapanmadığı (`closed_at`). Para çekilince ve `RefundPayment` gelince bu satır yazılır; ikisi aynı anda işlenirse biri çakışma alıp yeniden denenir, diğerinin sonucunu görür. Böylece sipariş kapandıktan sonra para çekilmez (deneme `Cancelled`), çekilen para da iadesiz kalmaz.
  - `RefundPayment`: siparişi kapatır, çekilmiş parayı iade eder (`Refunded`), cevabı gelmemiş denemeyi iptal eder. Cevap gönderilmez. Saga kapandıktan sonra gelen `PaymentSucceeded` yok sayılır; o paranın iadesini kapanış kaydı sağlar.
  - Test sağlayıcısı gerçek bir dış çağrı yapmadığı için "para çekildi" bilgisi veritabanı kaydıyla aynı transaction'dadır. Gerçek sağlayıcıda deneme önce kaydedilir, sonra sağlayıcıya `PaymentId` idempotency anahtarıyla gidilir ve cevapsız kalan deneme sağlayıcıya sorulur.
- **Reservation (`ConfirmSeats`):** tutma `Active` olmalı (değilse `HOLD_NOT_ACTIVE`) ve koltuklar satılmamış olmalı. Ödeme süre dolmadan alınmış ama komut süre dolduktan sonra gelmiş olabilir: kilit bu siparişteyse ya da süresi dolup kimse almadıysa satılır, koltuğu bu arada başka bir sipariş tuttuysa o kazanır (`HOLD_SEATS_UNAVAILABLE`). Aynı koltuğu aynı anda satan ikinci işlem koltuğun sürümünde (xmin) çakışma alır.
- **Ön yüz:** "ödeme bekleniyor"da kart formu ve test kartları (son dört hane `0000`, `0002`, `0005`, `0009`), formda "gerçek kart girmeyin" uyarısı. "Öde"den sonra "ödeme işleniyor" gösterilir; sayfa sipariş bu denemeyi (`lastPaymentId`) gösterene ya da sipariş kapanana kadar yoklar. Reddedilirse sebep ve form yeniden görünür. Tamamlanan siparişte "Siparişiniz tamamlandı".

---

## 5. Koltuk tutma ve çift satışı önleme

İki katmanlı yaklaşım:

1. **Redis: hızlı tutma.** Her koltuk için `hold:{etkinlikId}:{koltukId}` anahtarı, `SET NX` ve 10 dakika TTL ile tutulur. Birden fazla koltuk **ya hepsi ya hiçbiri** mantığıyla tek bir Lua betiğiyle tutulur; yarısı tutulmuş bir sepet oluşmaz.
2. **PostgreSQL: kalıcı gerçek.** Satılmış koltuklar Reservation veritabanında tutulur. `(EtkinlikId, KoltukId)` üzerinde, yalnızca satılmışları kapsayan **tekil indeks**, Redis'te bir hata olsa bile aynı koltuğun iki kez satılmasını veritabanı seviyesinde engeller.

**Kanıt:** k6 ile aynı koltuğa aynı anda 1.000 istek gönderilir; tam olarak bir tanesinin başarılı olması beklenir. Bu test CI'da çalışır.


### 5.1 Uygulama

- Koltukları müşteri doğrudan tutmaz; sipariş tutar (bkz. 4.3). Reservation'ın RabbitMQ tüketicileri (`ReserveSeatsConsumer`, `ReleaseSeatsConsumer`, `ConfirmSeatsConsumer`, `reservation-command-worker`'da) MediatR komutlarını (`HoldSeatsCommand`, `ReleaseHoldCommand`, `ConfirmHoldCommand`) çağırır. Ödeme alınınca koltuklar satılır (bkz. 4.5). Her tutma bir siparişe aittir (`order_id` zorunlu ve benzersiz); müşteri `customer_id`. Koltuklar tutulmadan "bırak" gelirse koltuksuz bir `Released` kaydı, siparişin etkinliği ve müşterisiyle yazılır.
- **Kurallar:** tutma süresi 10 dakika (`ReservationRules:HoldMinutes`, appsettings); bir seferde en fazla 5 koltuk (`HoldSeatsCommandValidator`'da düz sayı); aynı koltuk iki kez seçilemez.
  - Etkinlik satışta olmalı (iptal edilmemiş, başlamamış): değilse `STOCK_NOT_ON_SALE`.
  - Koltuklar o etkinliğe ait olmalı: değilse `HOLD_SEAT_NOT_IN_EVENT`.
  - Bir müşterinin aynı etkinlikte ödemesi bekleyen tek siparişi olur: `HOLD_ALREADY_ACTIVE`.
  - Koltuklardan biri satılmış ya da tutulmuşsa hiçbiri tutulmaz: `HOLD_SEATS_UNAVAILABLE`.
  - Kural ihlallerinde sipariş bu kod ve açıklamayla iptal olur (`SeatReservationFailed`).
- **Hesap başına sınırlar** (toplu alıma ve ödemeden koltuk bekletmeye karşı; `ReservationRules`, appsettings). İkisi de etkinlik başınadır; koltuk kilidi alındıktan sonra, tutma yazılmadan önce `seat_holds`'tan hesaplanır (müşterinin aynı etkinlikte tek tutması olabildiği için aynı anda gelen iki sipariş birlikte geçemez):
  - **Toplam bilet** `MaxSeatsPerCustomer` (5): satılmış ve süresi henüz dolmamış tutmalardaki koltuklar. Aşılırsa `HOLD_CUSTOMER_SEAT_LIMIT`. Parası iade edilen sipariş hakkı geri açar. Sayım satın alan hesaptadır: devredilen bilet devredenin hakkını geri açmaz, alıcının sayısına eklenmez.
  - **Ödenmeyen bekletme** `UnpaidHoldMinutesPerDay` (30): son 24 saatte açılıp satışa dönmeyen tutmaların (vazgeçilen, süresi dolan) koltuk beklettiği toplam süre. Yeni tutma 10 dakika daha ekleyeceği için 20 dakikadan fazlasını kullanmış hesap `HOLD_UNPAID_QUOTA` alır. Hemen vazgeçilen sipariş yalnızca beklettiği saniyeler kadar sayılır. Parası iade edilen tutma da buraya girer (bırakma sebebi saklanmıyor; en fazla bir tutma süresi).
  - Süresi dolan kayıt bırakma komutu gelene kadar `Active` kaldığı için satın alınmış sayılmaz; yoksa komut kaybolduğunda müşteri hiç almadığı biletler yüzünden kalıcı olarak reddedilirdi.
  - **Sınırı:** hesap başınadır, çok hesap açan aşar. Kayıtta CAPTCHA (5.3) ve satışta bekleme sırası (5.2) bunu zorlaştırır. Müşteri reddi koltuk seçerken değil, iptal olan sipariş sayfasında görür.
- **Redis:** koltuk başına `hold:{etkinlik}:{koltuk}`, müşteri başına `hold-user:{etkinlik}:{müşteri}`; değer siparişin ID'si, süre 10 dakika. Kontrol ve yazma tek Lua betiğinde; aynı koltuğa aynı anda gelen isteklerden yalnızca biri kazanır (60 eşzamanlı istekle denendi). Bırakırken yalnızca değeri bu siparişin ID'si olan anahtarlar silinir.
- **PostgreSQL:** `seat_holds` kimin hangi koltukları ne zamana kadar tuttuğunu saklar; kayıt yazılamazsa Redis kilidi geri bırakılır. Koltuğun kalıcı durumu yalnızca `Available` ya da `Sold`. Süre dolunca Redis anahtarı kendiliğinden silinir; tarama işi yok. Kayıt "Active" kalır ama bitiş zamanı geçtiği için dışarıya `Expired` görünür.
- Etkinlik iptal edilince açık tutmalar kayıtta bırakılmış sayılır; Redis'teki kilitler süre dolunca kalkar, o arada yeni tutma zaten açılamaz.

### 5.2 Satış saati ve bekleme sırası (2026-12-26)

Amaç: açılışta herkesin aynı anda yüklenmesini ve botların ilk saniyede koltukları toplamasını engellemek. 5.1'deki sınırlar tek hesabı, sıra ise hızı sınırlar.

- **Satış başlangıcı** (`events.sales_starts_at`, isteğe bağlı): organizatör etkinliği açarken ya da düzenlerken verir; gelecekte ve etkinlik tarihinden önce olmalıdır (dakikaya yuvarlanır). Boşsa satış yayınla açılır ve sıra yoktur. `EventPublished`/`EventUpdated` ile Reservation'a gider (`event_stocks.sales_starts_at`). Yayındaki etkinlikte satış açıldıktan sonra değiştirilemez (`EVENT_SALES_ALREADY_STARTED`); açılmadan önce değiştirilebilir ya da kaldırılabilir (kaldırılırsa satış hemen açılır).
- **Sıraya giriş** (Reservation, Redis sorted set `queue:{etkinlik}`): giriş yapan kullanıcı etkinlik sayfasını açınca sıraya girer (`POST /api/reservation/events/{id}/queue`; komut olduğu için denetime yazılır) ve durumunu `GET` ile yoklar. Satış açılmadan girenlerin puanı rastgeledir (**kura**): açılıştaki sıra sayfayı kimin önce açtığına bağlı değildir. Sonradan gelenler **geliş sırasıyla** sona eklenir. Kayıt etkinlik tarihinden bir gün sonra silinir.
- **İçeri alma:** arkada çalışan bir iş yoktur; içeri alınan sayısı her soruluşta `QueueAdmitPerMinute × (1 + açılıştan beri geçen dakika)` olarak hesaplanır (`ReservationRules:QueueAdmitPerMinute`, 100). Sırası bundan küçük olan koltuk tutabilir.
- **Denetim koltuk tutmadadır:** `HoldSeats`, satış açılmadıysa `STOCK_SALES_NOT_STARTED`, sıra gelmemişse (ya da sıraya girilmemişse) `HOLD_NOT_ADMITTED` ile reddeder; sipariş bu açıklamayla iptal olur. Arayüzdeki kilitli düğme yalnızca kolaylıktır.
- `QueueAdmitPerMinute`, reservation-api (durumu gösterir) ve reservation-command-worker (karar verir) ayarlarında **aynı olmalıdır**.
- **Sınırları:** her yoklama stoku veritabanından okur (çok büyük açılışta kısa bir önbellek gerekebilir); Redis verisi kaybolursa sıra sıfırlanır (açık sayfalar geliş sırasıyla yeniden girer); sıraya girip satın almayan da kontenjandan sayılır; kura hesap başınadır, çok hesap şansı artırır (bkz. 5.3).

### 5.3 Kayıtta CAPTCHA (2026-12-26)

- Keycloak'ın hazır kayıt akışındaki **reCAPTCHA** adımı kullanılır (v2, "Ben robot değilim" kutusu); kendi kodumuz ve özel akış yoktur.
- Anahtarlar `deploy/.env`'dedir (`RECAPTCHA_SITE_KEY`, `RECAPTCHA_SECRET_KEY`); ikisi boşsa CAPTCHA kapalıdır. Realm JSON'u yalnızca ilk kurulumda içe aktarıldığı için `./deploy/scripts/keycloak-recaptcha.sh` (Kubernetes: `./deploy/k8s/keycloak-recaptcha.sh`) çalıştırılır. Betik adımı açar ya da kapatır ve güvenlik başlığında `frame-src`'a `https://www.google.com` ekler.
- Kutunun sonucunu Keycloak sunucusu Google'a sorar; Keycloak'ın internete çıkabilmesi gerekir.
- **Kişisel veri:** reCAPTCHA, kayıt sayfasını açanın verisini (IP, tarayıcı bilgisi, çerez) Google'a gönderir; canlıya çıkmadan KVKK aydınlatma metnine yazılmalıdır.
- **Sınırı:** CAPTCHA çözdürme hizmetleriyle aşılabilir; toplu hesap açmayı pahalılaştırır, imkânsız yapmaz.

---

## 6. Kimlik ve yetki

| Rol | Yetki |
|---|---|
| `customer` | Etkinlik görme, satın alma, kendi biletleri |
| `organizer` | Kendi etkinliğini taslak olarak hazırlama, fiyatlandırma ve onaya gönderme; yayındakini değiştiremez |
| `gate-staff` | Kapıda bilet okutma |
| `admin` | Her şey; etkinliği yayınlama, yayındaki etkinliği değiştirme ve iptal yalnızca admin'in. 2FA zorunlu (aşağıda) |

- SPA, Keycloak'a **PKCE'li authorization code** ile bağlanır; parola uygulamadan geçmez.
- Token bellekte tutulur, `localStorage`'a yazılmaz.
- Sayfa yenilenince bellek sıfırlanır; açılışta **sessiz giriş** yapılır: gizli bir çerçevede Keycloak'a `prompt=none` ile "açık oturum var mı?" diye sorulur (`silent-renew.html`). Oturum varsa kullanıcı parolasız içeri alınır, yoksa misafir olarak devam eder. Canlıda Keycloak uygulamayla aynı site altında olmalıdır (ör. `giris.gise.com.tr`), yoksa tarayıcılar çerçevedeki çerezi engelleyebilir.
- Access token 5 dk yaşar; istemci bitmesine 60 sn kala refresh token'la kendiliğinden yeniler (refresh token ve Keycloak oturumu 30 dk boşta / en fazla 10 saat). Keycloak yenilemeyi "oturum yok" diye reddederse (`invalid_grant` ya da `login_required`: hesap devre dışı bırakıldı, oturum sonlandırıldı, süre doldu) istemci oturumu bellekten siler ve kullanıcı misafir olur (`SilentSignin.tsx`); ağ hatası gibi geçici hatalarda dokunmaz. Bu, yönetici hesabı kapattıktan en geç yaklaşık 4 dk sonra (yenileme anında) olur. Eldeki access token API'lerde ömrü bitene kadar (5 dk + 30 sn tolerans) geçerli kalır, çünkü API'ler token'ı Keycloak'a sormadan doğrular; istemci ise onu artık kullanmaz.
- Kimlik işlemlerinin hepsi Keycloak'ta; kullanıcı tablosu yok. Identity servisi Keycloak'ın yönetim API'siyle yalnızca kullanıcının kendi token'ıyla yapılamayanları yapar: olay kaydı (giriş geçmişi, denetim logu) ve rol yönetimi (bkz. 3.12). Servisler kullanıcıyı token'daki `sub` ile tanır (ör. `Event.OrganizerId`).
  - **Kayıt:** "Kayıt ol" düğmesi Keycloak'ın kayıt formunu açar (`prompt=create`). Form ad, soyad ve e-posta ister. E-posta doğrulama açık olduğu için parola, doğrulama bağlantısına tıklandıktan sonra belirlenir; ardından kullanıcı giriş yapmış olarak uygulamaya döner. Yeni kullanıcıya otomatik olarak `customer` rolü verilir.
  - **Parola kuralı:** En az 8 karakter; e-posta ya da kullanıcı adıyla aynı olamaz; en yaygın 10.000 parola (`123456`, `qwerty123`…) reddedilir (`passwordBlacklist`, liste `deploy/keycloak/password-blacklists/`, SecLists, MIT). Uzunluk NIST'in önerisi gibi 8'de kaldı: yaygın parola listesiyle birlikte yeterli. Keycloak kuralı realm geneline uygular, role göre ayrılamaz; ayrıcalıklı roller için asıl koruma iki aşamalı doğrulama olacak (canlıda). Hatalı girişte hesap kilitlenir (aşağıda).
  - **Deneme sınırı (hesap başına):** Keycloak'ın kaba kuvvet koruması. **5 hatalı denemede hesap 5 dakika kilitlenir** (`failureFactor: 5`, `waitIncrementSeconds` ve `maxFailureWaitSeconds: 300`); kilitliyken doğru parola ya da kod da kabul edilmez. Parola ve doğrulama kodu hataları aynı sayaçtan düşer. Sayaç yalnızca başarılı girişte ya da son hatadan 12 saat sonra sıfırlanır (`maxDeltaTimeSeconds`); kilit bitince sıfırlanmaz: başarılı girişe kadar **her yeni yanlış** hesabı yeniden 5 dakika kilitler. 1 saniye içinde iki hata (bot) ayrıca 1 dakika kilitler. Kalıcı kilit yok. Yönetici kilidi panelden ya da `kcadm.sh delete attack-detection/brute-force/users/<id>` ile kaldırır. Kilit olayı denetim loguna ve kullanıcının "Son hareketler"ine düşer. IP başına sınır ayrıca gateway'de (giriş formları dakikada 30, bkz. 7).
    - Kullanıcıya kilit açıkça söylenir ("Çok fazla hatalı deneme yapıldı… 5 dakika kilitlendi"). Keycloak'ın varsayılanı kilidi gizleyip "parola hatalı" der; o zaman doğru parolayı yazan kullanıcı parolasını unuttuğunu sanıyordu. Bedeli: kilit mesajı e-postanın kayıtlı olduğunu belli eder; kayıt formu bunu zaten söylüyor.
    - Bilinen risk: e-postayı bilen biri 5 dakikada bir 5 yanlış deneme yaparak hesabı kilitli tutabilir (gateway'in IP sınırı tek adresten yavaşlatır). Canlıya çıkmadan CAPTCHA ile birlikte ele alınacak.
  - **Şifremi unuttum** ve **beni hatırla** giriş sayfasında.
  - **Gişe teması** (`deploy/keycloak/themes/gise`, realm'de `loginTheme` ve `emailTheme`): Keycloak'ın bütün ekranları (giriş, kayıt, parola sıfırlama ve değiştirme, iki aşamalı doğrulama, e-posta değiştirme, hesap silme, bilgi ve hata sayfaları) uygulamanın görünümünde: aynı renkler, yazı tipleri (Google Fonts), bilet logosu ve sekme simgesi; açık/koyu görünüm sistem ayarını izler. Keycloak'ın modern temasından (`keycloak.v2`) türer ve yalnızca CSS ile metinleri değiştirir; şablon kopyalanmadığı için Keycloak yükseltilince tema bakımı gerekmez. Renkler `src/Client/src/index.css` ile aynı tutulmalı. Metinlerde "şifre" yerine "parola"; hesap silme ve doğrulayıcı kaldırma onayı kırmızı.
    - **Doğrulama kodu** (girişteki kod ekranı ve iki aşamalı doğrulama kurulumu): 6 kare, yalnızca rakam, en fazla 6 hane (`js/otp-boxes.js`). Gerçek alan tek bir `<input>` olarak kalır; yapıştırma (boşluk ve tire atılır), telefonun kod önerisi ve ekran okuyucu onunla çalışır, kareler üstüne çizilen görüntüdür. Hane sayısı realm'in `otpPolicyDigits` ayarıyla (6) aynı olmalı.
    - **Girişteki kod ekranı** (`login-otp.ftl`, temadaki tek şablon kopyası): parolayı geçen kullanıcı yalnızca kod kutularını, kalan süreyi ve "« Girişe dön" düğmesini görür (üstteki e-posta satırı gizli). **2 dakika** geri sayılır (`js/otp-timer.js`); bitince giriş baştan başlar ve giriş sayfasında "süre doldu" yazar. Yanlış kodla sayfa yenilense de süre baştan başlamaz (bitiş anı sekmenin giriş oturumuna göre `sessionStorage`'da). Süre yalnızca ekranda: kodu Keycloak doğrular (30 sn'lik pencere, aynı kod iki kez kullanılamaz); giriş oturumunun sunucudaki süresi realm'in giriş zaman aşımıdır (30 dk). Keycloak yükseltilince `login-otp.ftl` üst temadaki dosyayla karşılaştırılmalı. **Hesap kilitliyken** kutu yerine uyarı ve kalan süre görünür, yenilenen sayfada ve yeni pencerede de (`js/otp-lock.js`): Keycloak kilidi yalnızca kod gönderilince söylediği için tarayıcıda hatırlanır; aynı giriş denemesindeki 5. yanlış kodda ve kilitlenmiş hesabın sonraki ilk yanlışında Keycloak'ın söylemesi beklenmez. Gönderilen koda hata dönmezse giriş başarılı sayılır ve tarayıcı kilidi unutur. Sınırı: yanlışlar birkaç pencereye bölünmüşse ya da başka bir tarayıcıdaysa kilit sıradaki denemede öğrenilir. Başka tarayıcıdan başarılı giriş ya da yöneticinin kilidi elle kaldırması burada bilinmez; bu tarayıcı süre dolana kadar kutu göstermeyebilir ya da sonraki yanlışta kilitli sayabilir.
    - E-postalar (doğrulama, parola sıfırlama, e-posta değiştirme): logolu, tek düğmeli HTML düzen (`email/html/template.ftl`), Türkçe metinler. E-posta istemcileri harici CSS'i ve SVG'yi göstermediği için stiller satır içinde, logo şekil ve metin.
    - Kurulumda klasör Keycloak'a bağlanır (compose); `start-dev`'de tema önbelleği kapalı, CSS ve metin değişikliği sayfa yenilenince görünür. Keycloak'ın ayrı hesap sayfası (`/account`) hâlâ kendi temasında; kullanıcılar profil sayfasını kullanıyor.
  - **Profil sayfası** (`/profil`, sağ üstteki menüde "Profilim"): Ad ve soyad uygulamada değişir; istek Keycloak'ın hesap API'sine gider (`/auth/realms/gise/account`). Giriş token'ı bu API için de geçerli (`aud: account`; `manage-account` rolü varsayılan rollerde). E-posta ve doğrulanma durumu, roller ve iki aşamalı doğrulamanın açık olup olmadığı da burada görünür.
  - **Parola, e-posta, iki aşamalı doğrulama ve hesap silme Keycloak'ın kendi ekranında** (application-initiated action): profil sayfası giriş isteğine `kc_action` ekler (`UPDATE_PASSWORD`, `UPDATE_EMAIL`, `CONFIGURE_TOTP`, `delete_credential:<id>`, `delete_account`). Keycloak gerekirse parolayı yeniden sorar, işlem bitince `/profil`'e döner ve sonucu `kc_action_status` (`success`, `cancelled`, `error`) ile bildirir; sayfa bunu mesaj olarak gösterir. Uygulama parola ya da doğrulama kodu görmez.
    - E-posta değişikliği yeni adres doğrulanınca geçerli olur (`UPDATE_EMAIL` realm'de açık; Keycloak 26'da varsayılan kapalı). Gelen bilet aktarımları doğrulanmış adrese göre gösterildiği için bu önemli.
    - Hesap silinince Keycloak'ın "kullanıcı silindi" sayfası açılır; oradaki bağlantı ana sayfaya döner (istemcinin `baseUrl`'i). Sipariş ve biletler servislerde kalır, ama o hesapla bir daha giriş yapılamaz.
  - **Oturumlar** (profil sayfası): açık oturumlar Keycloak'ın hesap API'sinden (`/account/sessions/devices`): tarayıcı ve sistem (Keycloak'ın User-Agent tahmini), IP, giriş ve son etkinlik zamanı, "Bu cihaz". Başka bir oturum tek tek ya da topluca kapatılır (`DELETE /account/sessions[/{id}]`; Keycloak `Accept: application/json` olmadan 405 verir). Kapatılan cihazın elindeki erişim token'ı API'lerde süresi dolana kadar (en fazla 5 dk) geçerli kalır: API'ler token'ı Keycloak'a sormadan doğrular; yenileme ve sessiz giriş hemen reddedilir.
  - **Son hareketler** (profil sayfası): girişler, hatalı denemeler (yanlış parola ya da kod, kilitli hesap), çıkışlar, parola, e-posta ve iki aşamalı doğrulama değişiklikleri; identity-api'den (bkz. 3.12). Hatalı denemeler vurgulu.
  - Keycloak'ın ayrı hesap sayfası (`/auth/realms/gise/account`) da açık kalıyor.
  - **Rol verme:** admin, uygulamada Yönetim → Kullanıcılar sayfasından `organizer`, `gate-staff` ve `admin` rollerini verir/alır (identity-api, bkz. 3.12). Keycloak yönetim paneli de çalışır ama orada yapılan değişiklik denetim loguna uygulama satırı olarak girmez.
  - **Yöneticilerde 2FA (2026-12-27):** Keycloak'ın hazır adım yükseltme (step-up) özelliğiyle; kendi eklentimiz yok.
    - **Giriş:** `admin` rolündekinden paroladan sonra doğrulayıcı uygulamadaki kod istenir; kurulu değilse ilk girişte kurdurulur. Diğerlerine yalnızca kendi açtıysa sorulur. `admin` rolü verilince kişinin açık oturumları kapatılır.
    - **Kritik işlem:** yönetici yetkisine dayanan her değişiklik (rol verme/alma, hesap kapatma/açma, etkinlik yayınlama, geri gönderme ve iptal, mekân işlemleri, yayındaki ya da başkasının etkinliğini değiştirme, başkasının siparişinden vazgeçme) son 5 dakikada girilmiş kod ister. Ön yüz kodu küçük bir pencerede sorar (`acr_values=2`); pencerede yalnızca kod, "Doğrula" ve "Vazgeç" vardır, girişe ya da başa dönülmez (tema, `js/two-factor-window.js`; pencereyi `silent-renew.html` dönüş adresinden tanır). "Vazgeç" hata göstermeden, süre dolması uyarıyla kapatır. API token'daki `acr` ve `auth_time`'a bakar (`Gise.Authentication/TwoFactor.cs`), yoksa 403 `AUTH_TWO_FACTOR_REQUIRED`. Okumalar kod istemez.
    - **Parola sıfırlama:** yönetici mevcut kodunu girer. Keycloak'ın varsayılanı doğrulayıcıyı yeniden kurdurur; e-postayı ele geçiren 2FA'yı da ele geçirirdi. Diğer kullanıcılarda varsayılan duruyor.
    - **Kurulum:** akışlar realm JSON'unda (`gise-giris`, `gise-parola-sifirlama`); var olan kurulumda `./deploy/scripts/keycloak-2fa.sh` (staging'de `deploy.sh` çalıştırır). Telefonunu kaybeden yöneticinin doğrulayıcısı Keycloak yönetim konsolundan silinir.
    - **Sınır:** Keycloak'ın yönetim konsolundaki ana yönetici (master realm) bunun dışındadır; onda 2FA ayrıca açılır. Kod girildikten sonra 5 dakika yeniden sorulmaz; bu sürede ele geçen oturum kritik işlem yapabilir.
- Keycloak'ın mailleri (e-posta doğrulama, şifre sıfırlama) Telgraf'taki gibi **Gmail SMTP** ile gider (`smtp.gmail.com:587`, STARTTLS). Hesap ve uygulama şifresi `deploy/.env`'de: `SMTP_USERNAME`, `SMTP_PASSWORD`. Gönderen adresi Gmail hesabının kendisidir; Gmail başka adresle göndermeye izin vermez. Var olan kurulumda ayar `deploy/scripts/keycloak-smtp.sh` ile uygulanır.
- **API'lerde token doğrulaması** (`Gise.Authentication`): imza (realm anahtarları), `iss`, `aud` (`gise-api`) ve süre. Yalnızca RS256 kabul edilir; saat toleransı 30 sn (varsayılan 5 dk, süresi dolan token 5 dk daha geçerli sayılırdı).
- **Servisler arası (gRPC) kimlik:** Catalog ve Reservation'ın gRPC uçları (8081) çağıran servisin token'ını ister. Çağıran kendi Keycloak servis hesabıyla (`client_credentials`) token alır ve her çağrıya ekler; sunucu onu ayrı bir şemayla (`Internal`) doğrular. Kullanıcı token'ıyla aynı Keycloak, aynı imza, `iss` ve süre kuralları; fark kitle ve izin.
  - **Üç çağıran, üç hesap** (realm'de gizli anahtarlı, rolsüz istemciler; anahtarlar `deploy/.env` → `SVC_*_CLIENT_SECRET`): `gise-svc-order` (order-api), `gise-svc-reservation` (reservation-inbox-worker), `gise-svc-search` (search-sync-worker). Anahtarlar ayrı: biri sızarsa yalnızca o hesap yenilenir. Token'daki `azp` çağıranı söyler. Adlar `Gise.Authentication.InternalClients`'ta.
  - **Ayrı kitle:** servis token'ı `aud: gise-internal` taşır (hesapta sabit kitle eşleyicisi); kullanıcı token'ı `gise-api`. Şemalar ayrı olduğu için kullanıcı token'ı gRPC'yi, servis token'ı da REST uçlarını çağıramaz.
  - **RPC bazında izin listesi** (en az yetki, `GrpcPolicies`): `GetEventSeats` yalnızca reservation, `GetEventSummary` yalnızca order, `ListPublishedEvents` ve `GetAvailability` yalnızca search. Token yoksa ya da geçersizse `Unauthenticated` (HTTP 401), geçerli ama o RPC'ye yetkisiz hesapsa `PermissionDenied` (403). Denendi: gerçek middleware hattında token yok, kullanıcı kitlesi, süresi dolmuş, başka servisin hesabı ve yetkili servis (`GrpcAuthorizationTests`).
  - **İstemci** (`AddServiceToken`): her gRPC istemcisine `Authorization: Bearer` ekler; token süresi bitmeden 30 sn önce yenilenir, her çağrıda istenmez (Identity'deki `KeycloakServiceToken` ile aynı mantık). Sunucu 401 dönerse token atılır, sonraki çağrı yenisini alır. Token alınamazsa ya da sunucu reddederse çağrı başarısız olur (Order'da müşteriye 503). Ayar eksikse (`Keycloak:ServiceAuth:ClientSecret`) servis açılışta düşer: yanlış ayar ilk çağrıda değil hemen görünür.
  - **Var olan kurulumda** realm JSON'u yalnızca ilk kurulumda içe aktarıldığı için hesaplar `./deploy/scripts/keycloak-internal-clients.sh` ile (staging: `deploy/k8s/keycloak-internal-clients.sh`) eklenir; anahtarlar yoksa önce `deploy/.env` ya da `secrets.sh`. Hesap adı ve token adresi servislerin appsettings'inde (`Keycloak:ServiceAuth`), yalnızca anahtar ortam değişkeniyle gelir.
  - **Sınır:** token iç ağda şifresiz HTTP/2 ile gider (`http://…:8081`); ağı dinleyen biri onu görebilir (ömrü 5 dk, kitlesi yalnızca gRPC, salt okunur dört RPC). Taşıma şifrelemesi (TLS/mTLS) ve Kubernetes NetworkPolicy ayrı iş (bkz. `docs/threat-model.md`, T2 ve T7).
- **Keycloak gateway'in arkasında, `/auth` altında** (`KC_HTTP_RELATIVE_PATH`): tarayıcı onunla uygulamayla aynı adreste konuşur, CORS ve ayrı köken yok. Dışarıya verdiği adres sabit (`KC_HOSTNAME=http://localhost:8000/auth`): parola sıfırlama bağlantısı gibi adresler isteğin `Host` başlığından üretilmez (sahte `Host`'la denendi). API'ler anahtarları ve token ucunu konteyner ağından (`keycloak:8080/auth`) ister; `KC_HOSTNAME_BACKCHANNEL_DYNAMIC` bu isteklere kendi adresiyle yanıt verdirir. Keycloak gerçek istemci adresini ve şemayı APISIX'in `X-Forwarded-*` başlıklarından alır (`KC_PROXY_HEADERS`); APISIX bu yüzden konteyner içinde de 8000'de dinler, yoksa Keycloak tarayıcıya token adresi olarak iç portu (`localhost:9080`) veriyordu. **Yönetim konsolu ve `master` realm gateway'den yayınlanmaz;** yerelde yalnızca `http://localhost:8180/auth/admin` (`127.0.0.1`), canlıda bu port açılmaz. Canlıda `start` modu ve HTTPS gerekir.
- `deploy/keycloak/gise-realm.json` yalnızca ilk açılışta içe aktarılır. Var olan kurulumda realm ayarı değişirse aynı değişiklik yönetim paneli ya da `kcadm.sh` ile de uygulanmalıdır.

---

## 7. Gateway (APISIX)

- Dışarıya açık tek uygulama portu gateway'dir (`localhost:8000`). İstemci ve Keycloak (`/auth`) da gateway'in arkasından sunulur; tarayıcı tek bir adresle konuşur, CORS gerekmez.
- **Sistem durumu:** `GET /api/system/health` (healthcheck-api, JWT ister: yalnızca admin) ve gateway'in kendi sağlığı `GET /gateway-health` (APISIX'in yukarı akışsız "ok" yanıtı: docker sağlık kontrolü bunu kullanır, route'un etcd'den yüklendiğini de kanıtlar).
- **Keycloak rotaları:** yalnızca `gise` realm'i (`/auth/realms/gise/*`) ve tema dosyaları (`/auth/resources/*`) yayınlanır; `/auth` altındaki geri kalan her şey (yönetim konsolu, `master` realm) 404. Giriş, kayıt ve parola sıfırlama formlarının gönderildiği uç (`POST …/login-actions/*`) dakikada 30 ile sınırlı: Keycloak'ın brute-force koruması hesap başına, bu IP başına (çok hesaba deneme, kayıt botu, e-posta bombardımanı).
- **Tarayıcı güvenlik başlıkları** istemcinin nginx'inde (`src/Client/security-headers.conf`, bkz. `docs/threat-model.md` T5): Content-Security-Policy (betik ve stil yalnızca bu siteden, yazı tipleri Google Fonts'tan; Keycloak'a token istekleri ve sessiz giriş çerçevesi, MinIO'ya afiş okuma ve yükleme; websocket aynı adreste), `frame-ancestors 'self'` ve `X-Frame-Options: SAMEORIGIN` (başka siteler çerçeveye alamaz; sessiz giriş sayfası kendi sitemizde çerçevelenebilmeli, `'none'` onu bozar), `X-Content-Type-Options: nosniff`, `Referrer-Policy: strict-origin-when-cross-origin`, `Permissions-Policy` (kamera, mikrofon, konum kapalı). Keycloak aynı adreste (`/auth`, `'self'`); MinIO adresi `MINIO_ORIGIN` ortam değişkeninden gelir (varsayılan yerel), canlıda compose'dan verilir ve `Strict-Transport-Security` eklenir. `Server` başlığı sürüm göstermez (APISIX `enable_server_tokens: false`, nginx `server_tokens off`). API'lerin JSON yanıtlarına bu başlıklar eklenmez.
- APISIX **etcd ile** çalışır (`deploy/apisix/config.yaml`): route'lar, upstream'ler ve eklentiler etcd'de durur ve **dashboard**'dan yönetilir: `http://127.0.0.1:9180/ui/`. Dashboard ile yönetim API'si aynı porttadır. Port yalnızca makinenin `127.0.0.1`'ine açıktır ve `deploy/.env`'deki `APISIX_ADMIN_KEY` olmadan açılmaz.
- **Başlangıç route'ları** `deploy/apisix/seed.sh`'tadır; yeni kurulumda bir kez yüklenir: `docker compose -f deploy/docker-compose.yml --profile setup up apisix-init`. Script tekrar çalıştırılırsa aynı id'li route'lar script'teki hâline döner. Dashboard'dan yapılan değişiklik koda yansımaz; kalıcı olması istenen değişiklik script'e de yazılır.
- **Her API ucu ayrı bir route'tur**, yöntem ve yoluyla: ör. `POST /api/events/:id/publish` (46 uç). Yol parametreleri `:ad` biçimindedir (router `radixtree_uri_with_parameter`). Serviste yeni bir uç açılınca `seed.sh`'a da route eklenir; eklenmezse gateway 404 döner.
- **Tanımsız yol ya da yöntem** (`/api/*`, öncelik 1) istemciye (index.html) düşmez: 404 ProblemDetails, `ROUTE_NOT_FOUND`. İstemci route'u (`/*`) en düşük önceliktedir.
- **İstek sınırı** IP başına, dakikalıktır. Aynı gruptaki uçlar tek sayacı paylaşır (limit-count `group`); sınır kaynağın bütün uçları için toplamdır. Kötüye kullanıma açık uçların kendi sayacı ve daha dar sınırı vardır:

| Sayaç | Uçlar | Sınır |
|---|---|---|
| `events` | etkinliklerin 13 ucu | 300 |
| `venues` | mekânların 6 ucu | 300 |
| `media` | `POST /api/media/commit`, `GET /api/media/policy` | 300 |
| `reservation` | koltuk durumu | 300 |
| `queue` | bekleme sırası (durum ve sıraya giriş) | 600 |
| `orders` | siparişlerim, sipariş durumu, ödeme, vazgeçme | 300 |
| `tickets` | biletlerim, PDF, kapı etkinlikleri, kapıda okutma, aktarımı geri alma, kabul, ret | 300 |
| `search` | arama, yazarken öneri | 600 |
| `campaigns` | kampanya listesi, kampanya e-postası izni, abonelikten çıkma | 300 |
| kendi sayacı | `POST /api/campaigns` (bütün abonelere e-posta gönderir) | 5 |
| `seatmap` | `GET /hubs/seatmap` (koltuk haritası, WebSocket; her bağlantı kurulurken bir istek) | 120 |
| kendi sayacı | `POST /api/media/upload-url` (depoya dosya yükletir) | 20 |
| kendi sayacı | `POST /api/orders` (koltuk tutar) | 10 |
| kendi sayacı | `POST /api/tickets/:id/transfer` (alıcıya e-posta gönderir) | 10 |
| `auth` | Keycloak `gise` realm'i (giriş sayfaları, token, hesap API'si) | 300 |
| `auth-resources` | Keycloak tema dosyaları | 600 |
| kendi sayacı | `POST /auth/realms/gise/login-actions/*` (giriş, kayıt, parola sıfırlama formları) | 30 |

- Sınır aşılınca servislerin hata biçiminde 429 döner (ProblemDetails, `RATE_LIMIT_EXCEEDED`, `Retry-After: 60`); ön yüz mesajı gösterir. Gateway'in ürettiği kodlar da `ErrorCodes.General`'da yazılıdır.
- Sayaç APISIX'in belleğindedir (`policy: local`). Birden çok APISIX düğümüne çıkılırsa her düğüm kendi sayar ve sınır düğüm sayısı kadar gevşer; o zaman `redis` politikasına geçilir (Telgraf notu).
- etcd dışarıya açık değildir ve kimlik doğrulaması kapalıdır (yalnızca compose ağında). Canlıda etcd'de kimlik doğrulaması ve TLS açılmalı, yönetim API'sine erişim de daraltılmalı.
- Koltuk tutan sipariş açma ucu IP başına dakikada 10 ile sınırlıdır; kullanıcı bazlı istek sınırı yok (hesap başına bilet sınırı Reservation'dadır, bkz. 5.1).
- **Gerçek istemci adresi** (`deploy/apisix/config.yaml`, `real_ip_header: X-Forwarded-For`): başlığa yalnızca pod ağından (`10.42.0.0/16`, tls-proxy) gelen istekte güvenilir; doğrudan bağlanan istemcinin yazdığı başlık dikkate alınmaz. Ayar olmadan vekilin arkasındaki bütün kullanıcılar tek sayacı paylaşıyordu (k8s'teki vekil ayarıyla yerelde yeniden üretildi; ayarla her istemci kendi sayacını aldı). **Staging'de tek başına yetmez** (bkz. 14).
- **Yanıt sıkıştırma** (2026-12-13): `gzip` eklentisi genel kural olarak (`global_rules/gzip`, `deploy/apisix/seed.sh`) yalnızca `application/json` ve `application/problem+json` yanıtlara uygulanır; afiş, QR ve SPA dosyaları etkilenmez, `Vary: Accept-Encoding` eklenir, sıkıştırma istemeyen istemci düz yanıt alır. Seviye 1: en büyük yanıt olan koltuk haritası (5000 koltuk) 557 KB'tan yaklaşık 100 KB'a iner (ölçüm: 557.303 → 100.472 bayt, içerik birebir aynı), CPU bedeli yaklaşık 2-3 ms; seviye 5 yalnızca 10 KB daha kazandırıp CPU'yu ikiye katlar. `min_length` (1 KB) nginx'te yalnızca `Content-Length` olan yanıtlarda işler; .NET yanıtları `chunked` geldiği için küçük JSON'lar da sıkıştırılır, kabul edildi. Bu yalnızca ağ yükünü azaltır; haritayı kurmanın PostgreSQL ve Redis yükü için koltuk haritasının kısa süreli önbelleği vardır (bkz. 3.7).
- **Telgraf dersi:** APISIX'in DNS önbellek süresi kısa tutulur; aksi halde yeniden başlatılan bir konteynerin eski IP'sine gider.

---

## 8. Gözlemlenebilirlik

Telgraf'taki düzen: loglar Serilog'dan Kafka'ya, oradan Logstash'le Elasticsearch'e; izler Elastic APM'le Elasticsearch'e. İkisini Kibana gösterir. Altyapının (Kafka, RabbitMQ, Redis) zaman içindeki seyrini Prometheus ve Grafana gösterir (2026-12-19'da eklendi).

```
Bütün API ve worker'lar (Gise.Logging)
  ├─ loglar: Serilog, ECS JSON → bellekte kuyruk, toplu → Kafka → Logstash (alan temizliği) → Elasticsearch
  │     API'ler: istekler, uyarı ve hatalar       logs.api      → logs-gise.api-default     (7 gün)
  │     worker'lar: loglar ve sistem adımları      logs.workers  → logs-gise.workers-default (7 gün)
  │     insanların yaptığı işlemler (denetim)      logs.audit    → logs-gise.audit-default   (1 yıl)
  │                                                              → gise_audit.audit_records   (2 yıl, audit-log-worker)
  └─ izler:  Elastic APM .NET ajanı → APM Server → traces-apm*, metrics-apm*
                                                         ↓
                                          Kibana (127.0.0.1:5601): Discover, APM

Altyapı (Kafka, RabbitMQ, Redis)
  └─ ölçümler: KMinion (Kafka), RabbitMQ'nun kendi eklentisi, redis_exporter → Prometheus (15 sn'de bir, 7 gün)
                                                         ↓
                                          Grafana (127.0.0.1:3000): Kafka, RabbitMQ, Redis panoları
                                          ("Servis hataları" panosu logları Elasticsearch'ten okur)
```

- **`Gise.Logging`** (`src/Shared`, Telgraf'taki `Logging.Registration`): her process `Program.cs`'te `UseAppLogging("<servis>")` ve `UseAppApm("<servis>")` çağırır; servis adı compose'daki adla aynıdır.
- **Loglar:**
  - ECS biçiminde konsola ve Kafka'ya yazılır. Üç topic (Telgraf'ta tek topic vardı): API'ler `logs.api`'ye, worker'lar `logs.workers`'a (`Logging:Kafka:Topic`), kullanıcısı olan denetim satırları `logs.audit`'e (`AuditTopic`); konuyu log yazıcısı satır satır seçer.
  - **İstek logu** (`UseAppRequestLogging`, Serilog'un istek logu; Telgraf'ta yoktu): API'ye gelen her istek için tek satır: `GET /api/orders/{id} → 200 (12 ms)`, kim (`actor.*`), uç şablonu (`http.route`), `http.request.method`, `url.path`, `http.response.status_code`, süre (`event.duration`), `client.ip`, `trace.id`. **4xx ve 5xx Error** (401 ve 404 dahil; Telgraf'ta ve ilk kurulumda 4xx Warning'di, 2026-12-13'te kullanıcı kararıyla Error yapıldı, bkz. hata oranı kontrolü): her 4xx hata oranına girer, rutin 401/404 gürültüsü eşiği doldurursa `Alerting:ErrorRate:Threshold` yükseltilir. Adres sorgu dizesiz yazılır (koltuk haritası websocket'inde token sorgu dizesinde); `/health*` yazılmaz. ASP.NET Core'un kendi istek logları Warning'de kalır. APISIX'in kendisinin reddettiği istekler (429, bilinmeyen adres) bu loga girmez.
  - Her log `service.name`, `trace.id` ve `span.id` taşır; API'lerde `actor.id` (Keycloak `sub`), `actor.roles` ve `client.ip` de eklenir. Ad ve e-posta loga girmez.
  - Seviyeler appsettings'teki `Serilog` bölümünden, Kafka ayarları `Logging:Kafka`'dan okunur.
  - **Ne loglanır:** Information yalnızca iş olayları ve denetim satırları içindir; olağan dışı durumlar Warning, hatalar Error. Her mesajda ya da her turda tekrarlanan satırlar (inbox/outbox "olay işlendi", arama dizini turu) Debug'dır, akışları APM'de görünür. Açılış mesajları (`Microsoft.Hosting.Lifetime`) ve MassTransit yalnızca uyarı ve hatalarını yazar; MediatR lisans ve DataProtection uyarıları yalnızca hata olursa. MediatR'ın canlıda lisans anahtarı gerekir (Lucky Penny; küçük şirketlere ücretsiz Community lisansı var).
  - MassTransit'in kullanım verisi gönderimi (`UsageTracker`) kapalıdır (`DisableUsageTelemetry`).
- **Denetim kaydı (kim ne yaptı):** Telgraf'taki `CommandLoggingBehavior` ve `ChangeAuditInterceptor`; Catalog, Order, Payment, Reservation ve Ticket'ta. Identity'de (rol verme/alma) veritabanı olmadığı için yalnızca `CommandLoggingBehavior`.
  - Her command bitince tek satır: **kim** (`actor.id`, `actor.roles`), **ne** (`event.action`, ör. `PublishEvent`), **hangi kayıt** (command ve yanıttaki kimlikler: `target.event.id`, `target.order.id`, `target.seat.ids`…; etkinlik başlığı ve mekân adı), **ne değişti** (EF Core'un kayıttan önceki değerleri: `Değişenler: Event.Status: Draft → Published`; aynı değişiklik birden çok satırdaysa adediyle), **sonuç** (`event.outcome`), `client.ip`, `trace.id`. Query'ler yazılmaz.
  - Telgraf'tan farkı: başarısız denemeler de yazılır (Warning, `event.outcome: failure`, `error.code`, istemcinin aldığı `http.response.status_code`: `CheckInTicket başarısız: TICKET_CHECKIN_NOT_OPEN (422, 9 ms)`), doğrulamaya takılanlar dahil.
  - Kişisel ve gizli veri girmez: e-posta, kişi adı, kart ve bilet kodu command'dan hiç alınmaz; değişikliklerde e-posta, kişi adı, bilet kodu ve PDF anahtarı için yalnızca "değişti" yazılır.
  - `event.dataset: gise.audit` taşır; kullanıcısı olanlar `logs.audit` topic'ine gider ve **iki yere** yazılır (Telgraf'ta ayrı akış yoktu): **Elasticsearch**'e (Logstash, `logs-gise.audit-default`, 1 yıl; Kibana'da "Gişe denetim kayıtları", hızlı arama) ve **denetim veritabanına** (`audit-log-worker`, `gise_audit`, 2 yıl; kalıcı kayıt). İki tüketici aynı topic'i ayrı tüketici grubuyla okur, biri durunca öteki etkilenmez. Aynı aralıkta ikisinde de aynı olaylar bulunur (denendi: 27 olay, işlem ve sonuç kırılımı birebir aynı).
  - **Kayıpsız yol:** denetim satırları öteki loglardan ayrı gider (`AuditKafkaSink`): onaylı yazma (`acks=all`, idempotent üretici), Serilog'un 10.000'lik kuyruğundan geçmez (kuyruk dolunca olay düşerdi), iletim 2 dakika denenir; iletilemezse satır tam metniyle stderr'e yazılır (konteyner loglarından kurtarılır). İşlemi bekletmez. Topic'te 7 gün saklanır (öteki log topic'leri 24 saat): `audit-log-worker` günlerce kapalı kalsa da satır kaybolmaz. Kalan boşluk: satır Kafka'ya gitmeden process çökerse kaybolur (birkaç milisaniyelik aralık); Kafka'ya hiç ulaşılamazsa satır yalnızca konsol logunda kalır.
  - **Denetim veritabanı** (`audit_records`): kolonlar sorgu içindir (zaman, servis, `actor_id`, rol, işlem, sonuç, hata kodu, HTTP durumu, IP, `trace_id`, `target.*` alanları JSON olarak, özet mesaj: değişenler burada); satırın tamamı da ham `payload` (jsonb) olarak saklanır. Tekil kimlik Kafka konumu (topic, bölüm, offset): `event.id` satırlar arasında tekrar ediyor, kullanılmaz. Tablo yalnızca eklenir; tek silme saklama süresi dolanlardır (günde bir, 730 gün; IP ve kullanıcı kimliği kişisel veri, KVKK süresiz saklamaya izin vermez). Keycloak olaylarında zaman, olayın Keycloak'taki zamanıdır (`occurred_at`); satırın yazıldığı an `logged_at`. Şemayı worker kurar (açılışta migration; başka servis bu veritabanına dokunmaz).
  - **Güvence:** offset yalnızca satırlar veritabanına yazılıp transaction onaylandıktan sonra onaylanır; arada çökülürse mesajlar yeniden gelir, Kafka konumu tekil olduğu için ikinci kez yazılmaz (`ON CONFLICT DO NOTHING`). Yazılamayan parti geri sarılır ve yeniden denenir; bozuk JSON satırı bile ham metin olarak yazılır (hiçbir satır atılmaz, tüketici de tıkanmaz). Denendi: topic baştan oynatıldı (satır sayısı değişmedi), worker kapalıyken olan 4 işlem açılışta eksiksiz yazıldı, veritabanı erişilemezken olan işlemler bağlantı gelince eksiksiz ve bir kez yazıldı (bu sürede `/health/ready` 503, `/health/live` 200). Sağlık: heartbeat ve veritabanı.
  - **Kapsam dışı:** var olmayan hesapla denenen giriş (`user_not_found`) kullanıcısız olduğu için denetim akışına girmez (worker logunda kalır). Worker kurulmadan önce Kafka'dan silinmiş eski satırlar (24 saatlik eski saklama) veritabanına aktarılmadı; yalnızca Elasticsearch'te duruyorlar.
  - Worker'daki command'lar (koltuk tutma, ödeme alma, bilet üretme, iade…) insan işlemi değildir: aynı satır worker akışına `actor.id: system` ile düşer, denetim işareti kaldırılır.
  - Yetki katmanında reddedilen istekler (rol yetmiyor) command'a ulaşmadığı için yazılmaz.
  - **Keycloak olayları** (`identity-audit-worker`, bkz. 3.12): giriş, hatalı giriş, çıkış, parola ve e-posta değişikliği, iki aşamalı doğrulama, hesap silme, kilitlenme aynı biçimde satır olur: `event.provider: keycloak`, `event.action` (`Login`, `Logout`, `UpdateCredential`, `RemoveCredential`, `DeleteAccount`…), `event.outcome`, başarısızsa Keycloak'ın hata kodu (`error.code: invalid_user_credentials`), `actor.id`, `client.ip`, parola mı iki aşamalı doğrulama mı (`target.credential.type`) ve olayın Keycloak'taki zamanı (`event.start`; satırın zamanı worker'ın okuduğu an, en fazla 30 sn sonra). E-posta ve kullanıcı adı yazılmaz. Var olmayan hesapla denenen girişte kişi yok: satır worker akışına düşer (`user_not_found`, IP'siyle), kaba kuvvet denemesi orada görünür.
- **Kafka'ya yazma isteği bekletmez:** loglar bellekte kuyruğa alınıp 2 saniyede bir ya da 500'lük toplu olarak gönderilir (`acks=0`, lz4). Kuyruk (10.000) dolarsa yeni loglar düşürülür: log kaybı, isteklerin yavaşlamasından iyidir. Tek istisna denetim satırları (yukarıda). Sink hata fırlatmaz. Kafka, Logstash ya da Elasticsearch çökse de konsol çalışır (`docker compose logs`).
- **Log topic'leri** (`logs.api`, `logs.workers`, `logs.audit`): 3 bölüm; `logs.audit` 7 gün, ötekiler 24 saat saklanır (`AuditRetentionHours`; her process açılışta mevcut topic'in süresini ayarla uyumlu tutar). Kafka'da otomatik oluşturma kapalı olduğu için her process açılışta oluşturmayı dener, uygulamayı bekletmez.
- **Logstash** (`deploy/logstash`):
  - Üç topic'i okur, her birini kendi akışına yazar (topic → akış, yukarıdaki şema); servisler `service.name` alanıyla ayrılır.
  - ECS'nin ürettiği gereksiz alanlar (ham mesajın kopyası, şema sürümü, süreç ve makine ayrıntıları) ve geriye kalan boş nesneler atılır; `actor.*`, `client.*`, `target.*`, `event.*`, `error.*` ve `http.*` üst düzeye taşınır, istek logunun alanları ECS adlarına çevrilir.
  - Kendi hesabı (`logstash_writer`) yalnızca bu üç akışa yazabilir. Reddedilen belgeler ölü mektup kuyruğuna gider.
- **Saklama:** API ve worker logları **7 gün** (`logs-gise.api`, `logs-gise.workers` şablonları), denetim kayıtları Elasticsearch'te **1 yıl** (`logs-gise.audit`), veritabanında **2 yıl**; APM verisi Elasticsearch'ün APM varsayılanlarıyla.
- **İzler (Elastic APM):**
  - Ajan ASP.NET Core isteklerini, EF Core sorgularını, HttpClient ve gRPC çağrılarını kendiliğinden izler. MassTransit (RabbitMQ) ve Elasticsearch istemcisi ajanın OpenTelemetry köprüsüyle görünür.
  - Npgsql köprüden çıkarılmıştır (`OpenTelemetryBridgeDeniedActivitySources`): kendi izleri EF Core span'lerinin kopyasıydı, üst işlem olmayan her yoklama ve sağlık kontrolü sorgusu ayrı işlem açıyordu (APM verisinin %95'i). EF Core dışındaki sorgular (Quartz) izlerde görünmez.
  - Kafka kendiliğinden izlenmez: outbox gönderimi (`outbox.publish`) ve inbox işlemesi (`inbox.process`), mesajın taşıdığı `traceparent`'a bağlı bir span'le başlar (`AppTracing.StartLinked`). Böylece bir istek API'den Kafka'ya, oradan worker'a kadar tek iz olarak görünür. Arama dizininin her turu da tek işlemdir (`search.sync`).
  - RabbitMQ'da iz MassTransit'in kendi `traceparent` başlığıyla taşınır. Köprü Activity'lere "örneklendi" bayrağını koymadığı için saga'nın gönderdiği komutlar "örneklenmedi" (`…-00`) gidiyor, komut worker'ları APM'de görünmüyordu; `ApmExtensions` her MassTransit Activity'sini örneklenmiş işaretler. Ajan her işlemi örnekliyor (`TransactionSampleRate` 1); oran düşürülürse bu yeniden düşünülmeli.
  - Sağlık yoklamaları (`/health*`) kaydedilmez; Cookie, Authorization ve parola, anahtar, token benzeri alanlar maskelenir.
- **APM Server** (`deploy/apm-server`):
  - Ajanlar için kimlik doğrulaması kapalıdır, port compose ağının dışına açık değildir.
  - Kendi hesabı (`apm_writer`) yalnızca APM veri akışlarına yazar ve ajan ayarlarını okur. Telgraf'ta `elastic` süper kullanıcısıydı.
  - İndeks şablonlarını Elasticsearch'ün apm-data eklentisi kurar; Fleet gerekmez.
- **Kibana:** yalnızca `127.0.0.1:5601`'den erişilir; giriş `elastic` kullanıcısıyla (parola `deploy/.env`'deki `ELASTIC_PASSWORD`). Kendisi Elasticsearch'e `kibana_system` hesabıyla bağlanır. Veri görünümleri: "Gişe API logları" (varsayılan), "Gişe worker logları", "Gişe denetim kayıtları"; izler Observability → APM'dedir.
- **Prometheus ve Grafana** (2026-12-19; `deploy/prometheus`, `deploy/kminion`, `deploy/grafana`): altyapının zaman içindeki seyrini gösterir, **uyarı vermez**. Uyarılar yalnızca healthcheck-api'den çıkar (3.13); Grafana'nın kendi uyarı sistemi kapalıdır ve eşikler panolarda çizilmez. Yalnızca bu makineden erişilir: Grafana `127.0.0.1:3000` (kullanıcı `admin`, parola `deploy/.env`'deki `GRAFANA_ADMIN_PASSWORD`; kayıt olma kapalı), Prometheus `127.0.0.1:9090` (girişsiz; Status → Targets hedeflerin durumunu gösterir).
  - **Ölçüm kaynakları** (Prometheus 15 sn'de bir toplar, 7 gün ya da 1 GB saklar): Kafka için **KMinion** (tüketici grubu gecikmesi ve üye sayısı, topic'teki mesaj sayısı ve topic'in **diskteki bayt boyutu**: sağlık paneli boyutu Kafka istemcisiyle alamıyor, bu yalnızca burada görünür); RabbitMQ'nun kendi `rabbitmq_prometheus` eklentisi (kuyruk başına bekleyen ve onaylanmamış mesaj ile tüketici, bağlantı, kanal, mesaj hızları, bellek); Redis için **redis_exporter** (bellek, istemci, anahtar, komut, isabet ve ıska, çıkarılan anahtar). Servislerin kendisi metrik yayınlamaz: istek sayısı ve süresi zaten APM'de.
  - **Panolar** (`deploy/grafana/dashboards`, Grafana'da "Gişe" klasörü): Kafka, RabbitMQ, Redis, Servis hataları. Hepsi dosyadan yüklenir ve arayüzden değiştirilemez: değişiklik dosyada yapılır, 30 sn içinde yansır. Veri kaynakları da dosyadandır (`provisioning/datasources`). "Servis hataları" Elasticsearch'ten çizilir: son 5 dakikadaki ve seçili aralıktaki Error satırı, hata veren servis sayısı, servis başına ve yanıt koduna (4xx, 5xx) göre trend, en çok hata yazan servis ve kaynak, son hatalar. Her panelin açıklaması (i simgesi) neyi gösterdiğini söyler.
  - **Elasticsearch hesabı** `grafana_reader` (`GRAFANA_PASSWORD`; `setup.sh` açar): yalnızca `logs-gise.api-*` ve `logs-gise.workers-*` okuyabilir, yazamaz. Denetim kayıtlarını (`logs-gise.audit-*`, kişisel veri içerir) ve APM verisini **okuyamaz**. Kümede yalnızca `monitor` yetkisi var: Grafana'nın sağlık kontrolü `GET /` ister, yetkisiz 403 alır. Denendi: api ve worker logları okunuyor; denetim ve APM indeksi `security_exception`, belge yazma 403.
  - **Redis isabet oranı sunucu geneli:** Redis'in isabet ve ıska sayacı bütün komutları sayar (kilit denemeleri dahil), koltuk haritası önbelleğinin oranı değildir; yerelde ıska çok görünür (ölçümde isabet 62, ıska 10.852). Panelin açıklaması bunu söyler; oran tek başına arıza göstergesi sayılmaz.
  - **Denendi** (yerelde, gerçek veriyle; staging'de denenmedi): Prometheus'un beş hedefi ayakta; her panelin her sorgusu Grafana üzerinden veri döndürüyor; dört pano geçici bir anonim Grafana örneğinde tarayıcıyla açılıp görüldü (örnek sonra kaldırıldı); Kafka'daki topic mesaj sayıları sağlık panelindekilerle aynı. Grafana açılışında günlükte uyarı ve hata yok (boş `provisioning/alerting` ve `provisioning/plugins` klasörleri bunun için var: yoksa Grafana hata satırı yazar).
- **Kurulum:** hesaplar, saklama süresi ve veri görünümü `deploy/elasticsearch/setup.sh`'ta; yeni kurulumda bir kez `docker compose -f deploy/docker-compose.yml --profile setup up elastic-init`. Tekrar çalıştırılabilir. Parolalar `deploy/.env`'de (`KIBANA_PASSWORD`, `KIBANA_ENCRYPTION_KEY`, `LOGSTASH_PASSWORD`, `APM_PASSWORD`, `GRAFANA_PASSWORD`; Grafana'nın arayüz parolası `GRAFANA_ADMIN_PASSWORD`). `GRAFANA_PASSWORD` boşsa `grafana_reader` açılmaz; compose ise iki Grafana parolasını da zorunlu tutar.
- **Sağlık uçları:** `/health/live`, `/health/ready` (yalnızca vazgeçilmez bağımlılıklar), `/health` (hepsi); ortak eşleme `Gise.HealthChecks.MapAppHealthChecks`. Log ve iz altyapısı vazgeçilmez değildir: çökmesi hiçbir servisi "hazır değil" yapmaz. Bütün konteynerlerin (APISIX ve istemci dahil) compose sağlık kontrolü vardır; durumu toplu gösteren panel, Slack uyarıları ve admin sayfası için bkz. 3.13.
- **Çöken servisin yeniden başlaması:** compose'daki her .NET servisinde `init: true` vardır. .NET süreci konteynerin PID 1'i olunca yakalanmamış bir hatada kapanamıyor (çekirdek PID 1'e gelen SIGABRT'yi yok sayar), asılı kalıyor ve `restart` devreye girmiyordu: Docker yeniden başlayınca Postgres'ten önce açılan order-api migration'da hata alıp takılı kalmıştı. Init süreciyle çöken servis kapanır, Docker yeniden başlatır.
- **Henüz yok:** Grafana ve Prometheus staging'de (k3s) kurulu değil, healthcheck-api onları yoklamıyor; PostgreSQL ve APISIX ölçümü yok; `_error` kuyruğuna düşen mesaj uyarısı (açık siparişler artık izleniyor, bkz. 4.3; kapanmış siparişin başarısız iadesi hâlâ sessiz); canlıda APM Server için secret token ve TLS. (Hata oranı uyarısı artık var: bkz. 3.13.) RabbitMQ'yu dinleyen 4 worker'da (`order-saga`, `payment-command`, `reservation-command`, `ticket-command`) nabız yok; RabbitMQ düşünce MassTransit'in kendi `masstransit-bus` kontrolü `Degraded` olur (panelde sarı, Slack'te uyarı; denendi) ve `altyapi` içindeki `rabbitmq` sağlıksız olur. `/health/ready` ise 200 kalır (Degraded 200), yani docker sağlığı düşmez. Tüketicisi bağlantı kopmadan sessizce asılan bir worker yine yakalanmaz.

---

## 9. Test stratejisi

| Seviye | Ne | Araç |
|---|---|---|
| Birim | Domain kuralları, saga durum geçişleri | xUnit, MassTransit test harness |
| Entegrasyon | Her saga başarısızlık yolu, koltuk kilidi, idempotency | Testcontainers (PostgreSQL, Redis, RabbitMQ, Kafka) |
| Yük | Aynı koltuk için eşzamanlı istekler | k6 |
| Duman | Çekirdek stack ayağa kalkıyor, gateway yanıt veriyor | GitHub Actions + Docker Compose |

**Kural:** Saga'nın her adımının ve her geri alma yolunun testi yazılmadan bir sonraki adıma geçilmez.

---

## 10. Proje yapısı

```text
Gişe/
├── docs/                          # tasarım ve kararlar
├── deploy/
│   ├── docker-compose.yml         # name: gise
│   ├── apisix/                    # config.yaml (etcd, yönetim API'si), seed.sh (başlangıç route'ları)
│   ├── keycloak/                  # gise-realm.json
│   └── scripts/                   # dev-users.sh, keycloak-smtp.sh, keycloak-internal-clients.sh
├── src/
│   ├── Shared/
│   │   ├── Gise.Authentication/   # API'lerin ortak Keycloak JWT ayarı ve rol adları; policy'ler her API'de
│   │   ├── Gise.Contracts/        # yalnızca servisler arası sözleşmeler: Commands/, Events/, Protos/ (gRPC)
│   │   ├── Gise.Exceptions/       # merkezi hata türleri ve ErrorCodes; her servisin Application'ı kullanır
│   │   └── Gise.HealthChecks/     # worker'ların ortak sağlık kontrolleri (heartbeat)
│   ├── Workers/                   # servislerden ayrı process'ler, servise göre klasörlü (bkz. 2.2)
│   │   ├── Catalog/               # Gise.Catalog.OutboxWorker
│   │   ├── Reservation/           # Gise.Reservation.InboxWorker, Gise.Reservation.CommandWorker
│   │   ├── Order/                 # Gise.Order.SagaWorker, Gise.Order.InboxWorker
│   │   ├── Payment/               # Gise.Payment.CommandWorker
│   │   ├── Ticket/                # Gise.Ticket.CommandWorker, Gise.Ticket.InboxWorker, Gise.Ticket.OutboxWorker
│   │   ├── Notification/          # Gise.Notification.InboxWorker, Gise.Notification.OutboxWorker
│   │   ├── AuditLog/              # Gise.AuditLog.Worker (servisi yok; şemayı kendisi kurar)
│   │   ├── Search/                # Gise.Search.SyncWorker
│   │   └── Identity/              # Gise.Identity.AuditWorker
│   ├── Services/
│   │   ├── Catalog/  Reservation/  Order/  Payment/
│   │   ├── Ticket/   Notification/  Search/  SeatMap/  Identity/  HealthCheck/  Audit/
│   └── Client/                    # React + Vite + React Router (Telgraf gibi): api/, auth/, components/, lib/, pages/
├── tests/
│   ├── AuditLog/                  # Gise.AuditLog.UnitTests
│   ├── Catalog/                   # Gise.Catalog.UnitTests, Gise.Catalog.IntegrationTests
│   ├── HealthCheck/               # Gise.HealthCheck.UnitTests
│   └── Identity/                  # Gise.Identity.UnitTests
└── Gise.slnx · global.json · Directory.Build.props · Directory.Packages.props
```

Her servis aynı düzendedir:

```text
<Servis>/
├── Core/
│   ├── Gise.<Servis>.Domain/          Common/, Entities/, Enums/
│   └── Gise.<Servis>.Application/     Features/{Commands,Queries,Handlers}/<Varlık>/…,
│                                      Behaviors/, Validators/, Interfaces/, UnitOfWorks/
├── Infrastructure/
│   ├── Gise.<Servis>.Persistence/     Contexts/, Configurations/, Repositories/, UnitOfWorks/, Migrations/
│   └── Gise.<Servis>.Infrastructure/  servise özel: Messaging/, Caching/, Grpc/, Storage/ …
└── Presentation/
    └── Gise.<Servis>.Api/             Controllers/, Authentication/, ErrorHandling/
```

- Klasör ve proje yalnızca içinde kod varsa bulunur; boş yer tutucu (`.gitkeep`) tutulmaz, ihtiyaç olunca açılır. Veritabanı olmayan Search, SeatMap ve Identity'de Persistence; SeatMap ve Identity'de Domain yoktur.

- `Features` düzeni Telgraf'taki gibidir: `Commands/<Varlık>/Request|Response`, `Queries/<Varlık>/Request|Response`, `Handlers/<Varlık>/CommandHandlers|QueryHandlers`.
- Komut ve sorgular Telgraf'taki gibi MediatR (14.1.0) üzerinden gider: controller'lar yalnızca `_mediator.Send(...)` çağırır, handler'lar `IRequestHandler<,>` uygular. Kayıt Application'daki `ServiceRegistration` içindedir (`AddMediatR` + `RegisterServicesFromAssembly`).
- Girdi doğrulaması FluentValidation ile `Application/Behaviors/ValidationBehavior` (`IPipelineBehavior<,>`) içinde, handler'dan önce yapılır; hata `GlobalExceptionHandler`'da 400 ValidationProblemDetails'e çevrilir.
- Entity'ler Telgraf'taki gibi düz sınıflardır: `get; set;` özellikler, kural ve `throw` yok. **Doğrulama sınırları appsettings'te tutulmaz:** ad uzunlukları, koltuk ve fiyat üst sınırları, sebep uzunlukları doğrulayıcıda FluentValidation kuralı olarak düz sayıdır, mesajındaki sayıyla birlikte (Telgraf'taki gibi: `.MaximumLength(200).WithMessage("... en fazla 200 karakter ...")`). Doğrulayıcılar `IConfiguration` almaz. appsettings'te çalışma ayarı olan değerler kalır (ödeme ve tutma süreleri, önbellek süreleri, adresler). Sütun boyları EF yapılandırmasında sayı olarak yazılıdır (`HasMaxLength(200)`); doğrulayıcıdaki uzunluk sütun boyunu aşmamalıdır, aşarsa veritabanı kaydı reddeder.
- İş kuralları handler'larda uygulanır. Hatalar merkezidir (`src/Shared/Gise.Exceptions`): `AppException` tabanından türeyen `ValidationException` (400), `UnauthorizedException` (401), `ForbiddenException` (403), `NotFoundException` (404), `ConflictException` (409), `BusinessException` (422). Her hata bir `ErrorCode` taşır (`ErrorCodes`); hazır fabrika metotlarıyla atılır, ör. `throw NotFoundException.Event(id)`.
- `GlobalExceptionHandler` her `AppException`'ı aynı biçimde ProblemDetails'e çevirir: `title` = mesaj, `detail` = açıklama, `errorCode` = kod. Tanınmayan hata 500 olur ve loglanır.
- Hatalar RFC 7807 **ProblemDetails** biçiminde ve Türkçe döner.
- **Model bağlama aşamasındaki 400'ler** (istek bizim doğrulamamıza gelmeden: yanlış tip, bozuk JSON, boş gövde, boş olamayan alana `null`) da aynı biçimde: `ErrorHandling/ModelValidationResponses` (`AddControllers().AddTurkishModelValidation()`, Telgraf'taki `InvalidModelStateResponseFactory`). Başlık ve açıklama `ValidationException`'ınki, `errorCode: VALIDATION_FAILED`, `traceId`; alan mesajları Türkçe ("Bu alan zorunlu.", "Geçersiz değer.", "İstek gövdesi eksik ya da okunamadı."), alan adları FluentValidation'daki gibi (`sections[0].name`). JSON hatasının ayrıntısı (.NET tip adı, satır/sütun) yanıta yazılmaz. Telgraf gibi her API'de aynı kopya (Audit, Catalog, Identity, Notification, Order, Reservation, Search, Ticket); biri değişirse hepsi değişir. Önce ASP.NET varsayılanı dönüyordu: İngilizce başlık ve mesajlar, `errorCode` yok.
- Payment'ın dışarıya açık API'si yoktur. SeatMap controller yerine SignalR **hub**'ı (`Hubs/`) kullanır; veritabanı olmadığı için Persistence projesi yoktur.

Kodda ve konteyner adlarında ASCII **`gise`** kullanılır; klasör adındaki `ş` bazı araçlarda sorun çıkarabiliyor.

---

## 11. Telgraf'tan alınan dersler (baştan uygulanacak)

- Kafka, PostgreSQL ve Redis için kalıcı volume; Kafka'da replikasyon ayarı bilinçli seçilir.
- Dışarıya yalnızca gateway açılır; Keycloak da onun arkasında (`/auth`, bkz. 6). Veritabanı, Redis, RabbitMQ, Kafka portları ve Keycloak yönetim konsolu açılmaz.
- Parolalar repoda durmaz; `.env.example` yalnızca değişken adlarını içerir.
- Migration'lar servis açılırken uygulanır. Telgraf'ta birden fazla kopyanın aynı anda migration çalıştırması bir riskti; EF Core 9'dan beri migration sırasında veritabanında kilit alındığı için kopyalar sırayla bekler.
- Outbox okuyan worker'lar `FOR UPDATE SKIP LOCKED` ile birden fazla kopyada güvenle çalışır.
- Servislerin `Production` modu ilk günden denenir.

---

## 12. Aşamalar

| # | Aşama | Bitti sayılması için |
|---|---|---|
| 0 | **İskelet** | Solution, Catalog'dan tek uç nokta, APISIX, Keycloak (PKCE) ile giriş yapan boş React sayfası, GitHub Actions'ta build ve test |
| 1 | **Catalog** (+ Search) | Etkinlik oluşturma, listeleme, arama. **İlk outbox:** `EventPublished` outbox üzerinden Kafka'ya gider; Reservation onu **ilk inbox** ile alır. Search, Catalog'dan gRPC ile düzenli dolar |
| 2 | **Reservation** | Koltuk tutma ve bırakma; k6 yarış testi CI'da yeşil |
| 3 | **Order + Payment** | Saga'nın tüm yolları; her başarısızlık yolu için entegrasyon testi |
| 4 | **Ticket + Notification** | QR'lı PDF bilet, kapıda okutma, e-posta |
| 5 | **SeatMap + gözlemlenebilirlik** | Anlık koltuk haritası; uçtan uca tek trace |
| 6 | **Canlıya çıkış** | Sunucuda HTTPS ile çalışan sistem, otomatik dağıtım |

---

## 13. Açık sorular

Şu an açık soru yok.

**Karara bağlananlar (2026-12-26, bot koruması):** Bekleme sırasında satış açılmadan gelenler kurayla dizilir, sonrakiler geliş sırasıyla eklenir; satış saati verilen her etkinlikte açıktır (ayrı anahtar yok); sıra Reservation içinde, var olan Redis'tedir (yeni servis yok). CAPTCHA için Keycloak'ın hazır reCAPTCHA adımı kullanılır.

**Karara bağlananlar (2026-10-29, bildirim):** E-postalar Telgraf'taki gibi Gmail SMTP ile gönderilir. Alıcının adresi olaylarla taşınır (sipariş açılırken token'dan). Bilet e-postası PDF eki içermez, Biletlerim bağlantısı verir. Etkinlik iptalinde tamamlanmış siparişlerin iadesi bu adımda yapılır.

**Karara bağlananlar (2026-10-29, bilet):** Bilet üretimi saga adımıdır; çıkarılamazsa para iade edilir, satılan koltuklar geri açılır. PDF ve QR için SkiaSharp ve QRCoder (ikisi de MIT). PDF bilet çıkarken üretilip MinIO'da saklanır, indirme imzalı adresle. Etkinlik iptalinde biletler Ticket'ın kendi Kafka inbox'ıyla geçersiz yapılır.

**Karara bağlananlar (2026-10-29):** Kart Order'ın "Öde" ucundan girer, yalnızca son dört hanesi yol alır. Kart reddedilirse sipariş süre dolana kadar yeniden denenebilir. Payment, payment-api (migration, sağlık) ve payment-command-worker (komutlar) olarak ayrılır. Ödeme sürerken süre dolarsa sipariş düşer, çekilen para iade edilir.

**Karara bağlananlar (2026-10-28):** MassTransit 8.5.x (Apache-2.0) kullanılır; 9.x ticari lisanslı. Saga zaman aşımları için RabbitMQ'nun gecikmeli mesaj eklentisi yerine Quartz (Order veritabanında) kullanılır.

**Karara bağlananlar (2026-10-17):** Kafka olayları için kendi outbox/inbox'ımız yazılır ve entity'leri her servisin kendi içinde durur; Kafka KRaft modunda çalışır; ödeme test sağlayıcıyla yapılır (bkz. 3.2).

---

## 14. Kubernetes ve ortamlar

Demo için tek makineli k3s (Ubuntu Server; ev ağı). Tanım `deploy/k8s` (Kustomize: `base/` + `overlays/homelab/`, kurulum `deploy.sh`, ayrıntı `deploy/k8s/README.md`).

- **Ortamlar:** local = `deploy/docker-compose.yml` (`localhost`); staging = bu küme (`https://192.168.1.8:8443`). Staging'de `ASPNETCORE_ENVIRONMENT` ve `DOTNET_ENVIRONMENT` `Staging`; dış adresler (Keycloak yayın adresi, MinIO imzalı adres, e-posta bağlantısı, afiş adresi) ilgili projedeki `appsettings.Staging.json` dosyasında. IP değişirse o dosyalar güncellenir ve imajlar yeniden derlenir; client CSP'si, MinIO CORS'u ve Keycloak'ın yayın adresi ise `public.env`'den okunur (ikisi aynı IP'yi göstermeli).
- **İmajlar:** GitHub Actions (`.github/workflows/images.yml`), linux/amd64, `ghcr.io/ahmetguvendik/gise-<ad>`. MinIO'nun eski sürüm imajları Docker Hub'dan kaldırıldığı için `minio` ve `mc` aynı sürümlerle kaynaktan derlenir (`deploy/minio/Dockerfile.*`).
- **Veri:** PostgreSQL, Kafka, RabbitMQ, Redis, MinIO, Elasticsearch, etcd ve Keycloak PVC'li (local-path); makine yeniden başlayınca her şey kendiliğinden döner, veri durur (denendi: 37 pod, veritabanları, kullanıcılar, afiş aynı).
- **HTTPS:** tarayıcıda giriş (OIDC/PKCE) güvenli bağlam ister; `tls-proxy` (nginx) 8443 (uygulama → APISIX) ve 9000 (MinIO) portlarında TLS'i sonlandırır, küme içi trafik düz HTTP kalır. Sertifikayı yerel bir CA imzalar (`tls.sh`; CA cihaza bir kez kurulur). APISIX `trusted_addresses` ile proxy'nin `X-Forwarded-*` başlıklarına güvenir; yoksa Keycloak çerezleri `Secure` işaretlenmez.
- **Staging'de istemci adresi (açık iş):** `tls-public` Service'i `LoadBalancer` olduğu için trafik k3s ServiceLB'den geçer; ServiceLB bağlantının kaynağını değiştirir (klipper-lb kaynağından okundu, staging'de ölçülmedi). tls-proxy istemcinin değil küme içi bir adres gördüğünden gateway'in istek sınırı ve logları orada hâlâ tek istemci sayar. Çözüm tls-proxy'nin dışarı açılış biçimini değiştirmeyi gerektirir (ör. `hostPort`); karar bekliyor.
- **Ubuntu 26.04 notu:** varsayılan AppArmor profili Postgres (`gosu`) ve Elasticsearch'in (JVM ajanı) açılışını engelliyor; ikisi `appArmorProfile: Unconfined` ile çalışır.
- **Erişim:** yalnızca ev ağı. Keycloak yönetimi, Kibana, APISIX dashboard ve sağlık paneli `kubectl port-forward` ile.
