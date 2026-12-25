# Engel geçişi, bonus puanı ve geri bildirim

Bu belge ilk bonus sürümünün doğrulama kaydıdır. Daha uzun çıkış çatılarının güncel
sayıları ve menü/efekt sesleri: [çatı ve ses güncellemesi](rooftop-audio-refresh.md).

Seçilen seçenek **B**: sürüm 3 skoru `Round(Progress × 1000) + BonusScore`.
Başlatma zıplaması ve otomatik ped puan vermez. İlk engel +100, sonraki hatasız
geçişler x2/x3/x4/x5 olur; x5 üst sınırdır. Tamamlanan her kombinasyon ayrıca +500
verir. Çarpışma çarpanı sıfırlar, turda kazanılmış bonusu silmez. RETRY yeni tur
başlatır; bonusu, geçiş kayıtlarını, çarpanı, efektleri ve ses yuvalarını sıfırlar.

## Tek olay kaynağı

`ObstaclePassTracker`, bölümdeki engellerle aynı sırada geçiş durumunu tutar.
Önce ölüm/çarpışma denetlenir. Oyuncunun sol kenarı engelin sağ kenarını geçtiğinde
bir kez bildirim çıkar. Aynı konumda beklemek veya geri dönmek yeni puan üretmez.
Gap ve CrumbleTile için güvenli zemin teması da gerekir; bir sonraki çöken parçaya
basmak güvenli köprü çıkışı sayılmaz. Bitiş kaydı son geçiş kontrolünden sonra alınır.
Bir kombinasyonun bütün puan veren engelleri geçilince tek COMBO CLEAR çıkar.

Bu olay zıplama isteği üretmez. Kamera/radar, UDP sözleşmesi ve Received/Accepted/Applied
sayaçlarının akışı korunur. Bölüm yerleşimleri, yatay/dikey hız ve yerçekimi değişmez.

## Efektler

| Efekt | Tetikleyici | Ses |
| --- | --- | --- |
| Cyan +100 / +200 x2 vb.; 0,6 sn süzülme/büyüme/solma | Tek engel geçişi | Pass.wav, x1–x5 arasında 1,00–1,30 pitch |
| Engel üzerinde 10 kıvılcım, 0,3 sn | Aynı geçiş bildirimi | Aynı Pass sesi |
| Biraz uzun/parlak iz | Çarpan ≥x3 | Geçiş sesi; ayrı sürekli ses yok |
| COMBO CLEAR +500, kenar parlaması, 0,14 sn küçük kamera sarsıntısı | Kombinasyonun son geçişi | Combo.wav |
| Kısa kırmızı flaş; çarpan ≥x2 ise COMBO LOST | Kaybedilen tur | Mevcut Hit.wav |
| Küçük yeşil ped halkası/kıvılcımı | Uygulanan otomatik ped sıçraması | Mevcut Bounce.wav; puan yok |

Yazılar 12 yuvalı veri havuzunda, halkalar mevcut sekiz nesnelik havuzda tutulur.
Parçacık sistemi yeniden kullanılır. Geçiş başına yeni GameObject oluşturulmaz.
Efektler en fazla iki ses kaynağını paylaşır; düşük öncelikli geçiş bipleri yoğunlukta
atlanabilir. Müzik ve gerilim kaynaklarının temposu/pitch'i değişmez. İki efekt
kaynağı da MASTER/EFFECTS/MUTE ayarlarına uyar.

Pass ve Combo, mevcut `tools/generate_neon_sfx.py` akışıyla özgün olarak üretildi.
Eski WAV dosyaları yeniden üretildiğinde Git farkı oluşmadı; .meta GUID'leri korundu.

## Skorların korunması

| Sürüm | SQL alanı | API ilerleme alanı | Harita etiketi |
| --- | --- | --- | --- |
| 1 | BestScore | legacyBestScore | LEGACY BEST |
| 2 | NewCourseBestScore | bestScore | COURSE 2 BEST |
| 3 | BonusCourseBestScore | bonusBestScore | BONUS COURSE BEST |

`04_bonus_course_scores.sql`, kullanıcının onayıyla yerel RadarPlatformGameDb'ye
uygulandı. Önceki iki skor alanı, tamamlanma bilgisi ve tarih değerleri transaction
içinde önce/sonra karşılaştırıldı; kontrol geçti. İki kullanıcı ve altı ilerleme satırı
korunuyor. Son beş sonuç kuralı ve önceki bölüm kilitleri aynı kaldı. API sürüm 1–3
kabul ediyor; eski istemcinin `bestScore` alanı hâlâ sürüm 2 anlamına geliyor.

Yeni kurulum: 01 → 02 → 03 → 04 SQL dosyaları. Güncel API'yi eski şemayla açmayın.
SQLCMD'de `-b` kullanın; daha eski geçişi 04'ten sonra yeniden uygulamayın.

## Doğrulama

- .NET 10 derlemesi: 0 hata, 0 uyarı. Açık API önce dosyayı kilitledi; yalnız ilgili
  API işlemi kapatılıp tekrar derlendi, ardından API yeniden başlatıldı.
- API health: `status: ok`; OpenAPI courseVersion aralığı 1–3.
- Python: 136 test başarılı; kamera/radar/game_bridge dosyalarında fark yok.
- Unity 6000.6.7f1 ayrı test projesi: 20 fizik turu (5 bölüm × 4 kaynak), 66 zorunlu
  girdiyi çıkarma negatif turu, 30 ses kontrolü ve 17 geçiş/havuz kontrolü başarılı.
- Gerçek oyun akışında çarpışmanın geçişten önce gelmesi ve RETRY sıfırlaması da
  doğrulandı. Her turda Applied beklenen sayıda kaldı; bonus pedlerden gelmedi.
- Tam tur skorları: FIRST CONTACT 4000, NEON STEPS 4500, DOUBLE PULSE 7000,
  SKYLINE HOP 6500, OVERDRIVE 9000. Bunlar test rotalarının sonuçlarıdır.
- API'ye sürüm 3 ve yol+bonus skoru gönderimi sahte yerel HTTP sunucusuyla doğrulandı.
  Gerçek kullanıcının hesabına test sonucu yazılmadı.
- İzole Unity'nin başlangıcında bilinen SearchDatabase ArgumentOutOfRangeException
  kaydı var; oyun testleri tamamlandı. Yeni C# derleme hatası yok.
- Ana projede Play sırasında yeniden derleme sonrası mevcut NeonStage efekt
  havuzunda NullReferenceException görüldü. Play kapatılıp temiz oturum açıldı.
  Kod güncellemeleri sırasında Play'i kapalı tutun; mevcut UAC0005 Editor uyarısı sürer.
  Temiz Play oturumundan sonraki günlük bölümünde yeni hata yok. Önceki oturumun
  hata kayıtları silinmedi. API sağlıklı; oyun giriş ekranında açık bırakıldı.
- Kamera veya radar donanımıyla yeni canlı test yapılmadı. UDP olayları sentetiktir.
- Eski sabit 1 saniyelik CLI ritmi ilk dikende başarısız oldu. CLI kontrolü güncel
  test rotalarının kalkış noktalarına uyarlandı; gerçek Python CLI/UDP ve kontrollü
  Unity fiziğiyle beş bölüm geçti. Gönderici beklenirken yalnız testin fizik saati
  durur; gerçek zamanlı insan hareketi/algılama gecikmesi ölçümü değildir.

Unity günlükleri Codex çalışma klasöründeki `work/bonus-final-unity-checks.log`;
Python günlüğü `work/bonus-python-tests.log` içindedir. Yerel günlükler depoya eklenmez.
CLI günlüğü `work/bonus-simulator-course.log` içindedir.

## Efekt görüntüleri

Görüntüler ayrı Unity sahnesinde kontrollü geri bildirim olaylarıyla hazırlanır;
gerçek kamera/radar ölçümü veya kullanıcı hesabı değildir.

## Dosya haritası

| Dosya:satır | Görev |
| --- | --- |
| [ObstaclePassTracker.cs:48](../unity/RadarPlatformGame/Assets/Scripts/ObstaclePassTracker.cs#L48) | Tek geçiş, güvenli iniş, çarpan ve combo |
| [NeonRunFeedback.cs:38](../unity/RadarPlatformGame/Assets/Scripts/NeonRunFeedback.cs#L38) | Puan yazısı, afiş, flaş ve kamera ofseti |
| [JumpPrototype.cs:536](../unity/RadarPlatformGame/Assets/Scripts/JumpPrototype.cs#L536) | Geçişi ses/görsele bağlama; yol+bonus skoru ve Retry |
| [NeonStage.cs:460](../unity/RadarPlatformGame/Assets/Scripts/NeonStage.cs#L460) | Havuzlu kıvılcım, küçük bounce ve seri izi |
| [NeonAudio.cs:74](../unity/RadarPlatformGame/Assets/Scripts/NeonAudio.cs#L74) | İki efekt yuvası, Pass/Combo ve pitch sınırı |
| [PrototypeInterface.cs:338](../unity/RadarPlatformGame/Assets/Scripts/PrototypeInterface.cs#L338) | Bonus/çarpan HUD ve üç ayrı en iyi skor |
| [PrototypeLevels.cs:9](../unity/RadarPlatformGame/Assets/Scripts/PrototypeLevels.cs#L9) | Puanlama sürümü 3; parkurlar aynı |
| [GameAccountClient.cs:174](../unity/RadarPlatformGame/Assets/Scripts/GameAccountClient.cs#L174) | Sürüm 3 gönderimi ve ayrı skor alanları |
| [ApiModels.cs:25](../backend/RadarPlatformGame.Api/Models/ApiModels.cs#L25) | Sürüm 1–3 doğrulaması ve bonusBestScore yanıtı |
| [GameRepository.cs:115](../backend/RadarPlatformGame.Api/Data/GameRepository.cs#L115) | Yeni bonus alanını SQL’den okuma |
| [04_bonus_course_scores.sql:1](../backend/database/04_bonus_course_scores.sql#L1) | Veri korumalı SQL geçişi ve sürümlü kayıt prosedürü |
| [generate_neon_sfx.py:48](../tools/generate_neon_sfx.py#L48) | Özgün Pass ve Combo WAV üretimi |
| [ObstaclePassChecks.cs:12](../unity/RadarPlatformGame/Assets/Editor/ObstaclePassChecks.cs#L12) | Tekil geçiş, güvenli köprü, çarpan, havuz, sıfırlama |
| [PrototypeLevelChecks.cs:531](../unity/RadarPlatformGame/Assets/Editor/PrototypeLevelChecks.cs#L531) | 20 fizik turunda bonus ve Applied; sahte API sürüm 3 |
| [ComboSimulatorChecks.cs:26](../unity/RadarPlatformGame/Assets/Editor/ComboSimulatorChecks.cs#L26) | Gerçek Python CLI ile kontrollü beş tur |
| [NeonAudioChecks.cs:15](../unity/RadarPlatformGame/Assets/Editor/NeonAudioChecks.cs#L15) | Pass/Combo içe aktarma, pitch, mute ve ses sınırı |
| [BonusFeedbackPreviews.cs:19](../unity/RadarPlatformGame/Assets/Editor/BonusFeedbackPreviews.cs#L19) | Beş kontrollü efekt ekran görüntüsü |

Yeni Pass.wav/Combo.wav ve yeni C# dosyalarının .meta dosyaları birlikte eklendi.
README, unity/README, backend/README ve ses kurulum belgesi güncellendi.
