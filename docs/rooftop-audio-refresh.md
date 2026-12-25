# Menü müziği, engel sesleri ve çıkış çatıları

Kamera (`main.py`, `jump_detection/`), radar (`radar/`) ve olay köprüsü (`game_bridge/`)
9be4ab1 kontrol noktasıyla karşılaştırıldı; içerikleri değişmedi. Çalışan algılama
ayarları, UDP doğrulaması ve zıplama fiziği korunuyor.

## Menü ve oyun müziği

Giriş ve bölüm haritasına ayrı `NeonMenu.wav` eklendi. Tur açılıp geri sayım
başlayınca yaklaşık 0,33 saniyede eski oyun müziğine çapraz geçiş yapılır.
Menüye dönünce menü parçası geri gelir. Aktif turdaki master × music kazancı,
115 BPM `NeonMusic.wav` ve gerilim katmanı `NeonTension.wav` aynı kaldı.
İki eski WAV kontrol noktasıyla birebir aynı; geçiş ve kazanç Unity'de doğrulandı.
MUSIC ve MUTE, menü kaynağını da kontrol eder. Toplam beş kaynak vardır:
menü, oyun, gerilim ve en fazla iki eşzamanlı efekt.

`NeonMenu.wav` (20 sn), `Pass.wav` (0,4 sn) ve `Combo.wav` (0,7 sn), Sound ile bu
proje için özgün üretildi. Menü kısa bir neon/ambient synthwave döngüsü; Pass için
whoosh/kristal bip, Combo için yükselen cam tınıları istendi. Bilinen bir müzik,
harici ses paketi veya kullanıcının kaydı yeniden oluşturulmadı.

Özgün WAV ve eşleşen devam dosyaları yerel Codex `work/sound-originals/` klasöründe
saklanır; devam dosyaları/signed bağlantılar depoya eklenmez. Oyun kopyaları
`tools/prepare_neon_sound.py` ile PCM16/44,1 kHz'e dönüştürüldü. Efektler mono,
menü stereo. Çok kısa uç zarfları ve tepe/RMS sınırı uygulandı. Eski Pass/Combo
Unity GUID'leri korundu. `generate_neon_sfx.py`, artık bu iki Sound dosyasını ezmez.

| Dosya | Süre | Tepe | RMS |
| --- | --- | --- | --- |
| NeonMenu.wav | 20,00 sn | 0,620 | 0,111 |
| Pass.wav | 0,40 sn | 0,480 | 0,078 |
| Combo.wav | 0,70 sn | 0,480 | 0,105 |

Seslerin süre, kanal, kod çözme ve seviye kontrolleri yapıldı. Bu oturumda model
ses dinleyemedi; müzikal kaliteye ilişkin dinleme onayı verilmedi.

## Daha dolu parkurlar

Her bölümün mevcut üçüncü kombinasyonu uzatıldı: yüksek bir çıkış çatısı,
üzerinde bir engel, ardından alçak platform ve zemine dönüş. Çatı altındaki gerçek
boşluk, platformun altından yürüyerek geçilmesini önler. İki yeni oyuncu zıplaması
gerekir; otomatik zıplama veya iniş beklemesi eklenmedi.

| Bölüm | Son çatı engeli | Oyuncu zıplaması önce → sonra | Kalıcı platform önce → sonra | Ped | Bitiş X | Yaklaşık süre |
| --- | --- | --- | --- | --- | --- | --- |
| FIRST CONTACT | Diken | 5 → 7 | 1 → 3 | 1 | 74 | 24–26 sn |
| NEON STEPS | Lazer | 6 → 8 | 2 → 4 | 1 | 88 | 27–29 sn |
| DOUBLE PULSE | Testere | 6 → 8 | 0 → 2 | 0 | 88 | 26–28 sn |
| SKYLINE HOP | Diken | 7 → 9 | 2 → 4 | 2 | 102 | 28–30 sn |
| OVERDRIVE | Hareketli blok | 9 → 11 | 1 → 3 | 1 | 120 | 31–34 sn |

Platform sayısı kalıcı çatı collider'larıdır; çöken köprü parçaları ve ana zemin
bu sayıya dahil değildir. Başlatma zıplaması ve pedler zorunlu sayıya dahil değildir.
Hızlar 1.03 / 1.08 / 1.13 / 1.18 / 1.23; temel hız, zıplama, yerçekimi ve kamera
hava hızı değişmez. Üç kombinasyonlu yapı ve mevcut görsel palet korunur.

Bonus puanlama hâlâ sürüm 3'tür; API/SQL şeması bu düzenlemede değiştirilmedi.
Eski skorlar silinmez. Uzayan rotada daha fazla engel olduğu için yeni tam-tur
skorları 5000 / 5500 / 8000 / 7500 / 10000 olabilir; daha yüksek kişisel rekor
elde edilene kadar önceki bonus rekoru korunur. Sürüm 1/2 rekorları ayrı kalır.

![İki yeni çıkış platformu](screenshots/bonus/exit-roofs.png)

Görüntü kontrollü Unity önizlemesidir; fiziksel kamera/radar denemesi değildir.

## Doğrulama

- 136 Python testi başarılı.
- Unity 6000.6.7f1: 5 bölüm × 4 girdi yolu = 20 fizik turu başarılı; her kalıcı
  platforma iniş, bütün puan veren engeller ve doğru Applied/ped ayrımı kontrol edildi.
- 86 negatif turda zorunlu zıplama tek tek çıkarıldı; rota tamamlanamadı.
- 33 ses ve 18 geçiş/havuz kontrolü başarılı. Menü/oyun çapraz geçişi, eski aktif
  oyun kazancı, pitch sınırı ve mute kontrolleri dahil.
- Gerçek Python CLI/UDP ile kontrollü Unity fiziğinde beş bölüm de tamamlandı.
  Bu test fizik saatini gönderici beklenirken durdurur; gerçek zamanlı sensör testi değildir.
- Yeni çatı önizlemesi Unity'den alındı. C# derleme hatası görülmedi. İzole testte
  bilinen Unity Editor SearchDatabase başlangıç istisnası kaydı var; testler tamamlandı.
- Yeni fiziksel kamera veya radar testi yapılmadı; ilgili kaynaklar korunuyor.

Günlükler yerel Codex çalışma klasöründe: `work/roofs-variety-unity.log`,
`work/roofs-variety-cli.log`, `work/roofs-menu-python.log`, `work/roofs-preview.log`.

## Kod haritası

- `NeonAudio.cs`: ayrı menü kaynağı, çapraz geçiş, mevcut oyun kazancı, yeni efekt kazançları.
- `JumpPrototype.cs`: müziğe turun açılıp açılmadığını bildirir; hareket/girdi kararı aynı kalır.
- `PrototypeLevels.cs` / `ExitRoof`: iki yeni platform ve bölüme uygun son çatı engeli.
- `PrototypeLevelChecks.cs`: yeni kalkış noktaları, beş kaynak sınırı ve yeni bitişe göre yaklaşma kontrolü.
- `NeonAudioChecks.cs`: menü geçişi ve değişmeyen aktif oyun seviyesi kontrolleri.
- `ObstaclePassChecks.cs`: uzatılan son kombinasyonun erken tamamlanmaması.
- `BonusFeedbackPreviews.cs`: yeni çatıların kontrollü görüntüsü.
- `prepare_neon_sound.py`: özgün kaydı bozmadan WAV oyun kopyalarını hazırlar.
