# Tek yönlü harita ve kombinasyon parkuru — sürüm 2

Bu belge önceki yerleşimin kaydıdır. Güncel bölüm sayıları, oksuz harita ve fizik
sonuçları için [yoğunlaştırılmış parkurlar](2026-12-02-dense-courses.md) belgesini kullan.

Görüntü işleme, radar ve game_bridge kaynakları değiştirilmedi: ilgili 15 izlenen
dosyanın SHA-256 değerleri başlangıçla aynı. moveSpeed=3.25, jumpSpeed=11.5,
gravityScale=2.5 ve CameraAirSpeedMultiplier=1.2 korunur.

## Bölümler

Zorunlu sayı, parkurun temiz geçişindeki oyuncu zıplamasıdır. Kamera/radar/simülatörde
oyunu başlatan ilk sıçrama ve otomatik ped sıçramaları bu sayıya dahil değildir.
Sürekli simülatör akışı güvenli düzlüklerde fazladan geçerli sıçramalar üretebilir.

| Bölüm | Kombinasyonlar | Hız | Zorunlu | Otomatik ped | Bitiş X |
| --- | --- | --- | --- | --- | --- |
| 01 FIRST CONTACT | Spike Run + First Bounce | 1.03 | 2 | 1 | 42 |
| 02 NEON STEPS | Trampoline Launch + Laser Crossing | 1.08 | 3 | 1 | 49 |
| 03 DOUBLE PULSE | Gate Rhythm + Crumble Bridge (3 parça) | 1.13 | 2 | 0 | 44 |
| 04 SKYLINE HOP | Falling Steps + Bounce Chain + Gap Crossing | 1.18 | 2 | 2 | 58 |
| 05 OVERDRIVE | Drone Tunnel + Long Crumble Bridge (4 parça) + Final Mix | 1.23 | 4 | 1 | 84 |

Her kombinasyonun başlangıç/bitişi, adı, türü, platformları, engelleri ve zorunlu
zıplama sayısı `PrototypeLevels.Combo` içindedir. Bölüm bunları birleştirir;
oyun kendiliğinden zorunlu zıplama üretmez. İlk karşılaşmalardan önce güvenli düzlükler bulunur.

## Güncel kontrol: serbest tekrar zıplama

Son kullanıcı isteğiyle oyun içindeki 1 saniyelik iniş beklemesi kaldırıldı.
Kare yere iner inmez yeni olayla zıplayabilir; havada çift zıplama yapılmaz.
Bu davranış otomatik pedden sonraki iniş için de geçerlidir. Görüntü işleme
dosyaları değiştirilmedi. Harita aynı hizada beş düğüm ve oksuz bağlantılarla sadeleştirildi.

Aşağıdaki süreler parkur yerleşiminin önceki doğrulama ölçümleridir; güncel oyunda
girdiyi engelleyen bir bekleme sınırı değildir. Önceki sürekli 1 saniyelik simülatör
sonuçları da bu değişiklikten önceki sürüme aittir.

## Önceki hazırlık süresi doğrulaması (tarihsel)

Bir oyuncu zıplamasından veya otomatik pedden sonra ayakların yeniden zemine
oturmasını izleyen **en az 1.0 saniye** gerekir. Bu süre boyunca yeni olay alınabilir
ve doğrulanabilir; fizik zıplamayı uygulamaz. Olay sonraya saklanmaz. İlk başlangıç
hareketinin öncesinde bir önceki sıçrama bulunmadığından bu hareket ayrı ele alınır.

Asgari planlama mesafesi `moveSpeed × SpeedMultiplier × 1.0 saniye`:

| Bölüm | Asgari zemin mesafesi (dünya birimi) | Fizik testindeki en kısa süre* | Ölçülen en kısa mesafe* |
| --- | --- | --- | --- |
| 01 | 3.3475 | 2.96 sn | 9.35 |
| 02 | 3.5100 | 1.20 sn | 3.99 |
| 03 | 3.6725 | 5.02 sn | 17.47 |
| 04 | 3.8350 | 1.18 sn | 4.31 |
| 05 | 3.9975 | 1.14 sn | 4.35 |

*Dört giriş akışının seçilen zorunlu geçişlerinden en küçüğü. Hava süresi bu
ölçümlere katılmaz. Zemin sürtünmesi nedeniyle gerçek mesafe ayrıca ölçülür;
test hem süreyi hem asgari mesafeyi denetler. Pedden sonraki ilk oyuncu sıçraması
da ölçüme dahildir. Bunlar fizik ölçümleridir; sensör algılama gecikmesi ölçümü değildir.

BouncePad START RUN öncesinde, geri sayımda veya ilk olay beklenirken çalışmaz.
Ped yalnız mevcut jumpSpeed ile sıçratır; Applied/Jumps artmaz, Pad Bounces artar.
İki ped arasındaki otomatik zincir oyuncudan yeni olay istemez.

## Köprü ve animasyon

- CrumbleTile sayacı yaklaşırken değil, ayak hizasında gerçek temasla başlar.
- Çökme süresi parça genişliği ve karenin tamamının geçiş mesafesiyle belirlenir:
  `(width + 0.8) / 3.0 + 0.2`. En yavaş bölümdeki koşuş için de pay bırakır.
- Zemin hizasındaki köprü parçalarının yalnız taşıyıcı üst kenarı vardır; komşu
  kenarlar dikişlerde duvar gibi davranmaz. Sanal komşu noktalar ek zemin oluşturmaz.
  Parça çökünce taşıyıcı kenarı da kapanır ve alttaki gerçek boşluk açılır.
- Çökmeden önce yalnız görsel titrer; collider yerinde kalır.
- Ped etkinleşince 0.24 saniyelik kısa esneme gösterir; bu animasyon collider'ı değiştirmez.
- Retry; temas zamanını, çökme/ped durumunu, görsel konum/ölçeği ve tur saatini sıfırlar.

## Haritanın önce/sonra durumu

Önce tek numaralı düğümlere +44 piksel ekleniyor, yol zikzak oluyordu.
Bağlantılarda yön oku yoktu; alttaki engel ikonları ok gibi algılanabiliyordu.
Oyundaki genel iki yukarı ok ise platformlar arası gerçek geçişe bakmıyordu.

Şimdi 01 → 05 soldan sağa, her adımda yalnız 8 piksel yükselen tek yoldur.
Her bağlantının ortasında ileri bakan tek ok başı bulunur. Düğüm çevresindeki çizgi
kesilir; açık bağlantı parlak, kilitli bağlantı soluk ve kesiklidir. İkon/etiket
satırları bağlantıdan ayrıdır. Dönüş matrisi ekran ölçeğinden sonra yerel koordinatta
kurulduğu için 1920×1080'de de ok/ikonlar kaymaz.

Genel oyun içi yukarı okları kaldırıldı. Yalnız pedli yükselişte gerçekten
inilebilen platforma yönelen tek hedef işareti çizilir. Kilitli düğüm okunabilir,
ancak START devre dışıdır; UI çağrısı ve SelectLevel de başlatmayı reddeder.

![1280×720 güncel harita](screenshots/combo-map-1280x720.png)

[1920×1080 görüntü](screenshots/combo-map-1920x1080.png) ·
[Kilitli düğüm / kapalı START](screenshots/combo-map-locked-1920x1080.png)

Görüntüler izole test hesabı verisini gösterir; gerçek kullanıcı hesabına ait değildir.

## Eski ve yeni en iyi skorlar

Kullanıcının seçimiyle **LEGACY BEST** ve **NEW COURSE BEST** ayrı tutulur.
`dbo.UserProgress.BestScore` önceki düzenin skoru olarak korunur.
Yeni sürüm `courseVersion: 2` gönderir ve `NewCourseBestScore` alanını günceller.
İlerleme yanıtındaki `bestScore` yeni parkur, `legacyBestScore` eski parkurdur.
Geçmişteki sonuçlar `CourseVersion=1` kalır ve geçmiş ekranında LEGACY etiketi alır.
Tamamlanmış bölüm ilerlemesi korunur; yeni skor seçimi eski kilitleri sıfırlamaz.

`03_combo_course_scores.sql` mevcut veritabanına uygulandı. Eski BestScore değerlerinin
sıralı özetleri aynı işlemde önce/sonra karşılaştırıldı ve eşleşti. Gerçek hesapla
sonuç yazma veya silme testi yapılmadı. Son beş sonuç sınırı aynıdır; iki en iyi
skor alanı bu temizliğe dahil değildir. Yeni kurulum/önceki geçiş scriptleri de
sürüm 2 sözleşmesiyle uyumlu tutuldu.

## Doğrulama

1. Unity 6000.6.7f1: beş bölüm × dört giriş akışı, 20 fizik geçişi. Klavye yolu
   çağrısı ve testte üretilen simülatör/radar/kamera biçimli UDP olayları kullanılır.
2. Kombo sırası/sayısı, on mevcut tür, sabit fizik değerleri, yeni hızlar, zorunlu
   zıplama/ped sayaçları, platform ve köprü parçalarına iniş, süre/mesafe ve FinishX kontrol edilir.
3. Temassız döşeme çökmez; temasla sayaç başlar. Ped tur/geri sayım/ilk olay bekleme
   koşullarını atlayamaz. Titreme/esneme collider'ı değiştirmez; Retry hepsini geri getirir.
4. Harita 1280×720 ve 1920×1080 boyutlarında gerçek PNG olarak alınıp boyutları
   doğrulandı; ok/ikon çakışmaları görsel ve geometri kontrolünden geçirildi.
5. Gerçek `game_bridge` CLI, değiştirilmeden `--interval 1.0` ile ayrı süreçte çalıştı.
   Unity gerçek zamanlı fizik ve gerçek UDP kullandı. İlk dört bölüm birlikte,
   son bölümün iniş alanı/son engeli düzenlendikten sonra son bölüm ayrıca doğrulandı:

| Bölüm | Gönderilen paket | Applied | Otomatik ped | En kısa iniş sonrası pay | Olay aralığı |
| --- | --- | --- | --- | --- | --- |
| 01 | 16 | 7 | 1 | 1.10 sn | 1000–1002 ms |
| 02 | 17 | 8 | 1 | 1.10 sn | 1000–1001 ms |
| 03 | 15 | 8 | 0 | 1.10 sn | 1000–1001 ms |
| 04 | 18 | 8 | 2 | 1.04 sn | 1000–1001 ms |
| 05 | 24 | 11 | 1 | 1.10 sn | 1000–1002 ms |

Applied, gerekli asgari zıplama sayısı değildir: sürekli akış güvenli düzlüklerde
de sıçratır. Havada veya durulma süresinde gelen geçerli paketler Applied'a eklenmez.
CLI testleri misafir hesabı ve 15066 portunu kullanır; kullanıcı oyununun 5065 portuna dokunmaz.

ASP.NET Core derlemesi 0 hata / 0 uyarı. DTO kontrollerinde dört kaynak, sürüm 1/2,
negatif skor/bilinmeyen kaynak reddi ve ayrı skor alanları kontrol edildi. Yerel
API/SQL sağlık kontrolü başarılı. Unity oyun C# derlemesinde hata/uyarı yok;
izole editörün açılışındaki mevcut `UnityEditor.Search.SearchDatabase` indeksleme
hatası ayrıca görülür ve oyun testlerinden ayrı raporlanır.

**Fiziksel radar veya kamera testi yapılmadı.** Üretilmiş olaylar donanım algılama
doğrulaması olarak sunulmaz. Görüntü işleme dosyaları değişmedi.

## Değişen dosyalar ve başlangıç satırları

| Dosya:satır | Sorumluluk |
| --- | --- |
| `unity/RadarPlatformGame/Assets/Scripts/PrototypeLevels.cs:8` | Combo/Segment, beş bölüm, hızlar, zorunlu sayılar ve hazırlanma mesafesi |
| `unity/RadarPlatformGame/Assets/Scripts/JumpPrototype.cs:293` | Köprü üst yüzeyleri; `:401` fizik ve bir saniyelik hazırlanma; `:513` Retry |
| `unity/RadarPlatformGame/Assets/Scripts/PrototypeCharacter.cs:57` | Ayak hizasındaki destek ve köprü dikişinde kesintisiz zemin teması |
| `unity/RadarPlatformGame/Assets/Scripts/NeonHazard.cs:26` | Temas sayacı, titreme, esneme ve tam durum sıfırlama |
| `unity/RadarPlatformGame/Assets/Scripts/NeonStage.cs:351` | Gerçek iniş platformunu gösteren tek ped yön işareti |
| `unity/RadarPlatformGame/Assets/Scripts/PrototypeInterface.cs:273` | Tek yönlü harita ve oklar; `:298` ölçekten bağımsız çizim |
| `unity/RadarPlatformGame/Assets/Scripts/GameAccountClient.cs:29` | Parkur sürümü ve ayrı skor verisi |
| `unity/RadarPlatformGame/Assets/Editor/PrototypeLevelChecks.cs:265` | Kombinasyon, hazırlanma, kilit, animasyon ve çözünürlük kontrolleri |
| `unity/RadarPlatformGame/Assets/Editor/ComboSimulatorChecks.cs:27` | Gerçek Python CLI ile gerçek zamanlı tur testi |
| `unity/RadarPlatformGame/Assets/Editor/ComboSimulatorChecks.cs.meta:1` | Yeni test bileşeni GUID'i |
| `backend/RadarPlatformGame.Api/Models/ApiModels.cs:29` | Sürüm 1/2 ve LegacyBestScore sözleşmesi |
| `backend/RadarPlatformGame.Api/Data/GameRepository.cs:115` | Yeni/eski skorları ayrı okuma ve sürümlü kayıt |
| `backend/database/01_create_database.sql:1`, `02_world_map.sql:1`, `03_combo_course_scores.sql:1` | Uyumlu şema/prosedür, eski skoru koruyan geçiş |
| `README.md:27`, `unity/README.md:26`, `backend/README.md:17` | Kullanım ve kurulum |
| `docs/2026-12-02-world-map.md:3` | İlk sürüm kaydından güncel belgeye bağlantı |
| `docs/screenshots/combo-map-1280x720.png`, `combo-map-1920x1080.png`, `combo-map-locked-1920x1080.png` | Güncel harita kanıtları |

Mevcut `.meta` GUID'leri, `_Recovery`, yerel ayarlar ve ilgisiz proje klasörleri korundu.
Commit, push ve merge yapılmadı.
