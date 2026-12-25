# NEON / LINK ses sistemi

`NeonAudio.cs`, beş ayrı 2D AudioSource kullanır: menü müziği, oyun müziği, gerilim ve en fazla iki
eşzamanlı efekt sesi. Zıplama yalnız
fizikte uygulanınca ses çıkarır; ham kamera/radar paketinin gelmesi ses üretmez.
İniş, ped sıçraması, başarısız tur, bölüm bitişi, menü tıklaması ve geri sayımın
ayrı efektleri vardır. Ses kaynakları tur/bölüm değişiminde tekrar oluşturulmaz.

115 BPM, 16 ölçülük özgün synthwave müzik döngüsü `NeonMusic.wav` olarak eklidir.
Davul, synth bas, akorlar ve stereo arpejlerden oluşur; söz veya dış kayıt içermez.
Suno parçan hazır olduğunda aynı dosyayı değiştirebilirsin. Yeniden üretmek için
NumPy kurulu proje ortamında `python tools/generate_neon_music.py` çalıştırılır.

`NeonMenu.wav`, Sound ile bu proje için üretilen ayrı 20 saniyelik giriş/harita
müziğidir. Tur açılıp geri sayım başlayınca yaklaşık 0,33 saniyede oyun müziğine
çapraz geçiş yapılır; menüye dönünce geri gelir. İki müzik de MUSIC/MUTE ayarına uyar.
Oyun içi eski müzik/gerilim dosyaları ve aktif tur kazancı değiştirilmedi.

`NeonTension.wav` aynı tempo, akor ve döngü saatinde ilerleyen ayrı bir katmandır.
Engelin yatay uzaklığı mevcut koşu hızına bölünür; yaklaşık 2,4 saniye kala katman
yükselmeye başlar, 0,25 saniye kala en yoğun hâle gelir. Hızlı arpej ve bas nabzı
duyulur; ana parçanın temposu ve ses perdesi değişmez. Engel arkada kalınca yoğunluk
yumuşakça azalır. Pedler tek başına gerilim üretmez; açık, uyarısız kapılar atlanır.
Menüde ve ilk girdiyi beklerken katman söner; Retry ve tur bitişinde hemen sıfırlanır.
MUSIC ve MUTE kontrolleri her iki müzik katmanını birlikte yönetir.

**SETTINGS** ekranındaki MASTER, MUSIC ve EFFECTS kaydırıcıları ile MUTE AUDIO
kontrolü yerel olarak kaydedilir. TEST EFFECT, fizik veya zıplama sayacını
değiştirmeden zıplama sesini dinletir. Varsayılan seviyeler %75 / %40 / %70'tir.

## Suno müziğini ekleme

1. İndirdiğin WAV, OGG veya MP3 dosyasını Unity'de
   `Assets/Resources/Audio/Music/` klasörüne koy.
2. Dosyanın adını uzantısı korunarak **NeonMusic** yap. Örneğin `NeonMusic.wav`.
   Bu isimde yalnız bir müzik dosyası bulunsun.
3. Unity içe aktarmayı bitirince Play'i kapatıp yeniden başlat. Müzik döngüde çalar;
   SETTINGS ekranında MUSIC TRACK / READY görünür.

Alternatif: Play kapalıyken Prototype nesnesinin Jump Prototype bileşenindeki
**Background Music** alanına müzik dosyasını sürükle. Bu atama Resources dosyasından
önceliklidir. Uzun müziklerde Audio Import Settings → Load Type → Streaming seçilebilir.
Inspector'dan farklı müzik atanınca gerilim eşliği kapatılır. Resources parçası
değiştirilince de örnek sayısı veya örnekleme hızı farklıysa eşlik kullanılmaz;
Suno için yeni eşlik hazırlanana kadar `NeonTension.wav` dosyasını kaldırabilirsiniz.
Döngünün uçlarını müzikte uygun noktadan kesmek geçişi yumuşatır; kod otomatik bir
müzikal düzenleme yapmaz. Henüz müzik eklenmediyse efektler tek başına çalışır.

## Efektler ve kaynaklar

`Assets/Resources/Audio/Effects/`: Jump, Land, Bounce, Hit, Finish, Click, Tick, Go, Pass, Combo.
Pass perdesi geçiş çarpanıyla artar; Combo ayrı kısa arpejdir. Aynı ses yuvası
farklı pitch ile yeniden kullanılırken diğer efektin veya müziğin perdesi değişmez.
[Bonuslu puanlama, efektler ve güncel kontroller](obstacle-bonus-feedback.md).
İlk sekiz efekt `tools/generate_neon_sfx.py` ile sentezlendi. Güncel Pass/Combo,
Sound ile proje için özgün olarak üretildi; dış ses paketi veya bilinen bir eserin
kaydı kullanılmadı. Mono, 44.1 kHz, 16-bit PCM WAV dosyalarıdır.
Uçlarda yumuşak ses zarfı ve tepe sınırlaması kullanılır. Yeniden üretmek için:

```powershell
python tools/generate_neon_sfx.py
```

Bu komut güncel Sound Pass/Combo dosyalarını ezmez. `tools/prepare_neon_sound.py`,
Sound WAV kopyalarında örnekleme, kısa uç zarfları ve tepe/RMS dengesi uygular;
özgün WAV/.dat dosyaları yerel çalışma klasöründe korunur. Yeniden üretme ayrıntıları
ve yeni parkur testleri [güncel notlarda](rooftop-audio-refresh.md).

`JumpPrototype.cs` ses olaylarını fizik sonucuna bağlar. `PrototypeInterface.cs`
ayarları ve menü tıklamalarını yönetir. Kamera/radar algılama kodları ve oyun
fiziğinin sayısal değerleri bu ses çalışmasında değiştirilmez.

## Doğrulama

- 136 Python birim testi başarılı.
- Unity 6000.6.7f1 ile ana projede C# derleme hatası görülmedi. Açık Play sırasında
  kod yenilemesi görsel katmandaki geçici nesnelerde NeonStage.LateUpdate hatası
  oluşturdu; Play oturumu yeniden başlatıldı. Kod/müzik değişikliğini Play kapalıyken yapın.
- Gerilimli sürümde ayrı Unity projesinde 25 ses kontrolü ve gerçek engel konumlarıyla
  beş yaklaşma/geçme kontrolü başarılı; ana müzik dosyası bit düzeyinde aynı kaldı.
  Günlük: `work/tension-unity-checks.log` (Codex çalışma klasörü).
- Mevcut beş bölüm × dört girdi kaynağı
  fizik kontrolleri, zorunlu girdisiz negatif turlar ve yeniden deneme kontrolleri başarılı.
- SETTINGS yerleşimi ve TEST EFFECT düğmesi ana oyunda açılıp kontrol edildi.
- Test projesinin ilk kurulumu sırasında Audio modülü eksikti; yalnız test manifestine
  eklendikten sonra derleme ve bütün kontroller geçti. Ana projede bu modül zaten vardı.
- İzole projede Unity Editor'ün SearchDatabase başlangıç indekslemesinden bir
  ArgumentOutOfRangeException kaydı geldi; testler tamamlandı. Ana proje günlüğünde
  bu hata görülmedi.
- Yeni fiziksel kamera/radar denemesi yapılmadı; ilgili kaynaklarda fark yok.
- Gerilim güncellemesinden sonra ana oyunda Play yeniden açıldı; yeni günlük
  bölümünde C# derleme hatası veya çalışma zamanı istisnası görülmedi. Mevcut
  Editor denetim dosyasındaki UAC0005 uyarısı devam ediyor.
