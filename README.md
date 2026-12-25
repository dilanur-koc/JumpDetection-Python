# NEON / LINK — Kamera ve radar girdili 2D platform oyunu

Laptop kamerasıyla hareket ederek oynanan, neon şehir temalı bir Unity prototipi.
OpenCV görüntüyü alır, MediaPipe vücut noktalarını çıkarır, Python hareketi değerlendirir
ve Unity'ye zıplama isteği gönderir. LD2450 radar girdisi de deneysel demo olarak korunur.

![Neon şehir, saydam zemin ve zıplama efekti](docs/screenshots/neon-jump.png)

**Güncel sürüm:** CAMERA ve deneysel RADAR DEMO girdisi,
giderek zorlaşan beş bölüm, saydam zemin, neon kıvılcımları, oyun ses efektleri
ve engellere yaklaşırken yoğunlaşan 115 BPM synthwave müzik; engel geçiş bonusları,
x5'e kadar çarpan ve COMBO CLEAR geri bildirimi.

[Sunum rehberi ve hız/ivme açıklamaları](docs/2026-11-25-demo-guide.md) ·
[Unity kurulumu](unity/README.md) ·
[API / SQL kurulumu](backend/README.md) ·
[Ses ve müzik kurulumu](docs/audio-setup.md) ·
[Radar deney notları](docs/radar-experiments.md)

## Tek tıklamayla açma (Windows)

Depo kökündeki **`NEON_LINK_BASLAT.cmd`** dosyasına veya bu bilgisayarda oluşturulan
**NEON LINK Başlat** masaüstü kısayoluna çift tıklayın. Başlatıcı Unity projesini,
radar sayacını ve hesap API'sini açar; zaten çalışan uygulamaları tekrar açmaz.
Durum penceresi SQL/API bağlantısını ve radar USB adaptörünün bulunup bulunmadığını gösterir.
USB adaptörü takılıysa CH340'ın güncel COM numarası seçilir. Adaptör sonradan takılırsa
ve COM numarası COM5 değilse radar penceresini kapatıp **CHECK / OPEN AGAIN** seçin.
Birden fazla CH340 varsa
radar penceresini otomatik açmak yerine bağlantıları ayırt etmeniz istenir.

Unity yüklenince **Play → RADAR DEMO → START RUN** seçin. Radar penceresinde
**Başlat** düğmesine basıp **OYUN HAZIR** yazısını bekleyin. Başlatıcı kamerayı açmaz,
radar hassasiyetini değiştirmez ve kendiliğinden sayım başlatmaz. Pencereyi kapatmak
oyunu/API'yi/radarı kapatmaz. **CHECK / OPEN AGAIN**, kapatılmış uygulamaları yeniden açar.

Python 3.12 + PySerial/Tkinter, .NET 10 ve projenin `ProjectVersion.txt` dosyasındaki
Unity Editor sürümü önceden kurulu olmalıdır. SQL Server başlatılamazsa durum penceresi
uyarı verir; hesap gerektirmeyen Guest modu kullanılabilir. Başlatıcı SQL şeması oluşturmaz,
kullanıcı veya sonuç verisi silmez. Yerel uygulama günlükleri `tmp/launcher/` altındadır.
Kurulumu uygulamaları açmadan kontrol etmek için `python tools/project_launcher.py --check`
çalıştırılabilir. Unity farklı konumdaysa `NEON_UNITY_EDITOR` ortam değişkenine
`Unity.exe` dosyasının tam yolu verilebilir.

## Neler var?

- Baş ve iki omuzun birlikte yükselişinden kamera hareket girdisi.
- Kameraya uzaklık belirgin değiştiğinde otomatik yeniden kalibrasyon.
- İlk kabul edilen zıplamayla başlayan otomatik ilerleme ve RETRY ile yeni tur.
- Her bölümde üç kısa engel kombinasyonu; çatı geçişleri, çöken köprüler ve ped zincirleri.
- Mor piksel şehir, aynı temada giriş ekranı, saydam zemin ve neon engeller.
- Zıplamada kıvılcım ve ışık halkası, inişte daha hafif bir efekt.
- Gerçek oyun olaylarına bağlı on ses efekti, döngüde synthwave müzik ve dinamik gerilim eşliği.
- Ayrı ana ses, müzik ve efekt seviyeleri; kaydedilen ses ayarları ve sessize alma.
- ASP.NET Core / SQL Server ile hesaplar ve desteklenen kaynaklar için kayıtlı sonuçlar.

Beş bölüm oynanabilir: FIRST CONTACT, NEON STEPS, DOUBLE PULSE, SKYLINE HOP ve OVERDRIVE.
Bağlantılı ROOFTOP MAP üzerinde ilk bölüm açıktır; tamamlanan bölüm bir sonrakini açar.
NEXT haritaya dönüp yeni düğümü seçer. Yol oksuz, düz bir sırada 01 → 05 ilerler; kilitli bağlantılar kesiklidir.
Hız çarpanı 1.03 → 1.08 → 1.13 → 1.18 → 1.23 artar. Her bölüm üç kombinasyon içerir.
Yoğunlaştırılan parkurlarda sırasıyla 7 / 8 / 8 / 9 / 11 oyuncu zıplaması gerekir;
başlatma hareketi ve otomatik pedler bu sayılara dahil değildir.
Blok, diken, lazer, periyodik kapı, gerçek çukur, hareketli blok, drone, testere,
zıplatma pedi ve çöken platform olmak üzere on tür bulunur.
[Güncel parkurlar, önce/sonra tablosu ve doğrulama](docs/2026-12-02-dense-courses.md).
Oyun arayüzü İngilizce, açıklayıcı kaynak yorumları Türkçedir.

## Ses ve müzik

Oyunda 115 BPM, yaklaşık 33 saniyelik özgün synthwave döngüsü bulunur.
Giriş ve bölüm haritasında ayrı 20 saniyelik neon menü müziği çalar; tur açılınca
oyun müziğine yumuşak geçiş yapılır. Oyun müziğinin ve gerilim eşliğinin dosyaları,
aktif turdaki seviyesi ve temposu korunur. Engel/kombo sesleri daha dolgun Sound kayıtlarıdır.
Davul, synth bas, akor ve stereo arpejler ana ritmi oluşturur. Engellere yaklaşık
2,4 saniye kala ayrı bir gerilim katmanı yükselmeye başlar; hızlı arpej ve bas
nabzı yaklaşma hissini güçlendirir. Ana müziğin temposu ve ses perdesi değişmez.
Engel arkada kalınca katman yumuşakça azalır; RETRY ve tur bitişinde sıfırlanır.
Otomatik pedler tek başına gerilim üretmez.

Zıplama, iniş, otomatik ped, çarpışma/başarısız tur, bölüm bitişi, menü tıklaması,
geri sayım ve başlangıç için ayrı efektler vardır. Zıplama sesi yalnız kareye
gerçekten zıplama uygulandığında çalar; ham kamera/radar olayları tek başına ses çıkarmaz.

**SETTINGS → MASTER / MUSIC / EFFECTS** ile seviyeleri ayarlayın.
**MUTE AUDIO** tüm oyun seslerini kapatır; **TEST EFFECT** zıplama sesini dinletir.
Ayarlar yerel olarak saklanır. Müzik ve gerilim katmanı aynı MUSIC kontrolüne bağlıdır.

Müzikler `Assets/Resources/Audio/Music/`, efektler `Assets/Resources/Audio/Effects/`
altındadır (Unity proje köküne göre). Sesler bu proje için sentezlenmiştir.
Suno parçanızı Play kapalıyken **Jump Prototype → Background Music** alanına atayabilirsiniz;
bu durumda mevcut parçaya özel gerilim eşliği kapanır.
[Dosya adları, alternatif kurulum ve üretim araçları](docs/audio-setup.md).
Bu ses güncellemesinde kamera/radar algılama kodları ve hareket fiziği değiştirilmedi.

## Beş bölüm

| Bölüm | Parkur | Oyuncu zıplaması | Otomatik ped | Hız çarpanı | Yaklaşık tur süresi |
| --- | --- | --- | --- | --- | --- |
| 01 / FIRST CONTACT | Diken ritmi → pedle çatı → yeni dikenli çıkış çatısı ve alçak platform | 7 | 1 | 1.03 | 24–26 sn |
| 02 / NEON STEPS | Çatı üstü dikenler → lazerler → yeni lazerli çıkış çatısı | 8 | 1 | 1.08 | 27–29 sn |
| 03 / DOUBLE PULSE | Kapı/testere → çöken köprü → yeni testereli çıkış çatısı | 8 | 0 | 1.13 | 26–28 sn |
| 04 / SKYLINE HOP | Alçalan platformlar → iki ped → kesintili yol ve yeni çıkış çatısı | 9 | 2 | 1.18 | 28–30 sn |
| 05 / OVERDRIVE | Drone → uzun köprü → yoğun final ve hareketli engelli çıkış çatısı | 11 | 1 | 1.23 | 31–34 sn |

Başlatma zıplaması ve otomatik pedler oyuncu zıplaması sayısına dahil değildir.
Süreler yerel Unity fizik testinde ölçüldü; geri sayım ve ilk kamera/radar olayını
bekleme hariçtir. İnsan hareketi veya algılama gecikmesi ölçümü değildir.
İnişten sonra ek oyun beklemesi yoktur; havada gelen istek çift zıplama üretmez.
Her bölümün finaline iki platform, bir çatı üstü engel ve platform altı gerçek boşluk
eklendi. [Güncel rota, menü/efekt sesleri ve doğrulama](docs/rooftop-audio-refresh.md).

### Bölümlerden görüntüler

Aşağıdaki görseller güncel parkurların Unity sahne önizlemeleridir;
gerçek kamera/radar denemesi veya kullanıcı hesabı kaydı içermez.

| 01 / FIRST CONTACT | 02 / NEON STEPS |
| --- | --- |
| ![FIRST CONTACT — diken ritmi](docs/screenshots/level-01-first-contact.png) | ![NEON STEPS — çatı üstü engeller](docs/screenshots/level-02-neon-steps.png) |
| **03 / DOUBLE PULSE** | **04 / SKYLINE HOP** |
| ![DOUBLE PULSE — çöken köprü](docs/screenshots/level-03-double-pulse.png) | ![SKYLINE HOP — ped zinciri ve boşluklar](docs/screenshots/level-04-skyline-hop.png) |
| **05 / OVERDRIVE** | **ROOFTOP MAP / Örnek ilerleme** |
| ![OVERDRIVE — son çatı ve kapı](docs/screenshots/level-05-overdrive.png) | ![Oksuz bölüm haritası — test verileriyle örnek ilerleme](docs/screenshots/combo-map-1280x720.png) |

## Nasıl çalışıyor?

```text
Kamera → OpenCV → MediaPipe → Python hareket kararı
       → UDP 127.0.0.1:5065 → Unity kaynak/olay/zemin kontrolü → Zıplama + efekt

Unity → HTTP localhost:5269 → Hesap API'si → SQL Server
```

API hesap işlemlerini ve desteklenen tur sonuçlarını taşır; zıplama isteği UDP ile gider.
Giriş yapılan hesapta kamera dahil dört kaynağın sonuçları API'ye kaydedilir.
Misafir modunda ilerleme ve en iyi skor yalnız oturum belleğinde tutulur.
Bonuslu sürüm 3 skoru **BONUS COURSE BEST**, önceki kombinasyon parkuru **COURSE 2 BEST**,
ilk düzen **LEGACY BEST** olarak ayrı gösterilir. Yeni skor `yol puanı + bonus`tur:
ilk engel +100, devam eden seri x2–x5; tamamlanan her kombinasyon ayrıca +500 verir.
Pedler puan vermez. Gap/çöken köprü ödülleri güvenli inişte verilir. Çarpışma seriyi,
RETRY bütün bonusu sıfırlar. Eski skorlar ve açılmış bölümler korunur.
İnişten sonra ek bekleme yoktur; kare yere iner inmez yeni zıplama uygulanabilir. Ped sıçramaları ayrı sayılır.
Görüntü dosyası Unity'ye gönderilmez; yalnız zaman ve sıra bilgili olay iletilir.

## Gereksinimler

| Bileşen | Kullanılan ortam |
| --- | --- |
| İşletim sistemi | Windows; kamera uygulaması DirectShow kullanır |
| Oyun | Unity Editor **6000.6.7f1**, Unity Hub |
| Kamera girdisi | Python **3.12**, OpenCV, MediaPipe, web kamerası |
| Model | Proje kökünde `pose_landmarker_lite.task` |
| Hesap hizmeti | .NET **10**, SQL Server, `RadarPlatformGameDb` |
| İsteğe bağlı radar | LD2450, seri port ve PySerial |

Model Git dışında tutulur. Mevcut çalışan modelinizi veya
[Google Pose Landmarker Lite modelini](https://storage.googleapis.com/mediapipe-models/pose_landmarker/pose_landmarker_lite/float16/1/pose_landmarker_lite.task)
`main.py` ile aynı klasöre yerleştirin.

`requirements.txt` mevcut kamera ortamının sürüm listesidir; iki OpenCV dağıtımı içerir.
Temiz makinede kurulum ayrıca doğrulanmalıdır. Çalışan `.venv` ortamı varsa aşağıdaki
komutlar doğrudan o ortamı kullanır. Radar bağımlılığı ayrı `requirements-radar.txt` dosyasındadır.

## Kamera ile hızlı başlangıç

Aşağıdaki yollar mevcut çalışma klasörünü örnekler; başka konuma klonladıysanız kendi yolunuzu kullanın.

### 1. Hesap API'sini başlat

SQL Server hizmeti açık olsun. İlk kurulumda
[veritabanı şemasını](backend/database/01_create_database.sql) SSMS'te çalıştırın.
Veritabanı zaten varsa yeniden oluşturmayın; [API kurulumundaki](backend/README.md)
`02_world_map.sql`, `03_combo_course_scores.sql` ve `04_bonus_course_scores.sql`
geçişlerini bu sırayla uygulayın. Güncel API için son geçiş de gereklidir.
Misafir oturumu hesap API'si ve SQL gerektirmez; sonuçları yalnız oturum boyunca saklanır.
Hesapla oynamak için ayrı PowerShell'de:

```powershell
Set-Location 'C:\Users\Dila\Documents\JumpDetectionTest\backend\RadarPlatformGame.Api'
dotnet run --launch-profile http
```

Terminal açık kalsın. `http://localhost:5269/api/health` yanıtında `status: ok` beklenir.
Bağlantı ve SQL ayarları [API belgesindedir](backend/README.md).

### 2. Kamera girdisini başlat

İkinci PowerShell'de:

```powershell
Set-Location 'C:\Users\Dila\Documents\JumpDetectionTest'
& '.\.venv\Scripts\python.exe' main.py --game-events --upper-body
```

Baş ve iki omuz kadrajda olsun. Yaklaşık bir saniye sabit durup **READY - JUMP** mesajını bekleyin.
Mesafe değiştiğinde yeniden sabit duruşla referans alınır. Kamera penceresi tur boyunca açık kalır.

### 3. Unity'den turu aç

1. Unity Hub'da `unity/RadarPlatformGame` klasörünü **6000.6.7f1** ile açın.
2. `Assets/Scenes/Prototype.unity` sahnesini açıp Editor'da **Play**'e basın.
3. **PLAY → SIGN IN** veya **PLAY AS GUEST** ile haritayı açın.
4. Açık bölümü seçip **CAMERA → START RUN** seçin.
5. Geri sayım bittikten ve kamera hazır olduktan sonra zıplayın.
6. Kare zemindeyken veya platformdayken sonraki zıplama uygulanır. **RETRY** aynı bölümü sıfırlar;
   başarılı turdan sonra **NEXT / MAP** yeni açılan bölümü seçer.

İlk uygulanabilir olay hem kareyi zıplatır hem ilerlemeyi başlatır.
Havada gelen ek istek inişte kullanılmak üzere bekletilmez.

## Girdi seçenekleri ve kontroller

| Seçenek | Girdi / kullanım |
| --- | --- |
| CAMERA | Python kamera penceresinden gelen üst gövde hareketi |
| KEYBOARD | Space ile zıplama; Python gerekmez |
| SIMULATION | Space / SIM JUMP düğmesi veya Python simülatör olayları |
| RADAR DEMO | Gerçek radar ölçümünden deneysel hareket adayı; zıplama dışındaki hareketler de tetikleyebilir |
| Kamera penceresinde R / Q | Kalibrasyonu ve sayacı sıfırla / kamerayı kapat |
| Oyunda RETRY / MENU / DEBUG | Yeni tur / bölüm seçimi / bağlantı ve kabul durumları |

Klavye, simülasyon ve radar çalıştırma ayrıntıları [Unity belgesinde](unity/README.md#python-girdileri).
Radarın seri port, kayıt, oyun alanı ve demo kuralları [radar deney notlarında](docs/radar-experiments.md).

## Kodda neresi neyi ayarlıyor?

Unity dosyaları `unity/RadarPlatformGame/Assets/` altındadır.

| Konu | Dosya / metot |
| --- | --- |
| Yatay hız, ilk zıplama hızı, yerçekimi çarpanı | [JumpPrototype.cs](unity/RadarPlatformGame/Assets/Scripts/JumpPrototype.cs): `moveSpeed`, `jumpSpeed`, `gravityScale` |
| Zıplama uygulama ve UDP kabulü | `JumpPrototype.FixedUpdate`, `ReceiveEvents`, `RequestJump` |
| Beş bölümün platform/engel, hız ve bitiş verileri | [PrototypeLevels.cs](unity/RadarPlatformGame/Assets/Scripts/PrototypeLevels.cs); kurulumu `JumpPrototype.BuildCourse` |
| Arka plan resmi | [NeonCityBackdrop.png](unity/RadarPlatformGame/Assets/Resources/NeonCityBackdrop.png) |
| Saydam gökyüzü, şehir kayması, engel görünümü ve efektler | [NeonStage.cs](unity/RadarPlatformGame/Assets/Scripts/NeonStage.cs) |
| Saydam zemin yüzeyi ve yerel ışık | `JumpPrototype.CreateStageSurface`, [ScreenSpotlight2D.shader](unity/RadarPlatformGame/Assets/Resources/ScreenSpotlight2D.shader) |
| Karenin çizimi, dönüşü ve platform teması | [PrototypeCharacter.cs](unity/RadarPlatformGame/Assets/Scripts/PrototypeCharacter.cs) |
| Giriş, hesap formu, bölüm seçimi ve HUD | [PrototypeInterface.cs](unity/RadarPlatformGame/Assets/Scripts/PrototypeInterface.cs) |
| Ses çalma, müzik/gerilim karışımı ve ses seviyeleri | [NeonAudio.cs](unity/RadarPlatformGame/Assets/Scripts/NeonAudio.cs); engel yaklaşımı `JumpPrototype.MusicThreat`, ayarlar `PrototypeInterface.DrawSettings` |
| Özgün müzik ve efekt dosyalarını üretme | [generate_neon_music.py](tools/generate_neon_music.py) (NumPy), [generate_neon_sfx.py](tools/generate_neon_sfx.py) (Python standart kütüphanesi) |
| Unity ses kontrolleri | [NeonAudioChecks.cs](unity/RadarPlatformGame/Assets/Editor/NeonAudioChecks.cs), [PrototypeLevelChecks.cs](unity/RadarPlatformGame/Assets/Editor/PrototypeLevelChecks.cs) |
| Tek engel geçişi, çarpan ve kombinasyon bonusu | [ObstaclePassTracker.cs](unity/RadarPlatformGame/Assets/Scripts/ObstaclePassTracker.cs) |
| Havuzlu puan yazıları, COMBO CLEAR/LOST ve ekran geri bildirimi | [NeonRunFeedback.cs](unity/RadarPlatformGame/Assets/Scripts/NeonRunFeedback.cs) |
| Kameradan görüntü ve vücut noktalarını alma | [jump_detection/app.py](jump_detection/app.py) |
| Kalibrasyon ve hareket kararı | [jump_detection/game_detector.py](jump_detection/game_detector.py) |
| UDP olay gönderimi | [game_bridge/__init__.py](game_bridge/__init__.py) |
| Hesap / sonuç istemcisi ve sunucusu | [GameAccountClient.cs](unity/RadarPlatformGame/Assets/Scripts/GameAccountClient.cs), [backend/](backend/README.md) |

Varsayılan yatay hız **3.25 birim/s**, ilk yukarı hız **11.5 birim/s**, yerçekimi çarpanı **2.5**'tir.
Yatay ivmelenme eğrisi yoktur; hız doğrudan atanır. Dikey ivme yaklaşık **−24.53 birim/s²**'dir.
Bu değerler bölümün hız çarpanıyla ölçeklenir. Kamera modunda havadaki yatay hız
**3.9 × bölüm hız çarpanı**, yani yaklaşık **4.02–4.80 birim/s** olur.
[Sunum rehberi](docs/2026-11-25-demo-guide.md) bu farkları, parkur ölçülerini ve karar akışını ayrıntılı açıklar.

## Doğrulama ve mevcut sınırlar

```powershell
python -m compileall -q main.py jump_detection radar game_bridge tests
python -m unittest discover -s tests -v
dotnet build backend/RadarPlatformGame.Api/RadarPlatformGame.Api.csproj
```

- 25 Kasım yerel kontrolde **106 Python testi** ve API derlemesi geçti.
- 17 Aralık ses güncellemesinde **136 Python testi**, Unity'de **25 ses kontrolü**
  ve gerçek engel konumlarıyla **5 yaklaşma/geçme kontrolü** geçti. Beş bölüm × dört
  girdi yolu fizik kontrolleri, negatif turlar ve RETRY kontrolleri yeniden geçti.
  Ana oyunda Play yeniden açılınca yeni derleme hatası veya çalışma zamanı istisnası
  görülmedi; mevcut UAC0005 Editor uyarısı sürüyor. İzole testteki SearchDatabase
  başlangıç hatası ve önceki Play yenileme hatası [ses notlarında](docs/audio-setup.md#doğrulama)
  açıklanır. Bu çalışma için yeni fiziksel kamera/radar testi yapılmadı.
- [GitHub Actions](https://github.com/dilanur-koc/JumpDetection-Python/actions/workflows/python-checks.yml) Python sözdizimini, donanımsız testleri ve .NET derlemesini çalıştırır.
- 2 Aralık yerel Unity kontrolünde beş bölüm × dört giriş yolu tamamlandı (**20 tur**).
  Planlı zıplamaları tek tek çıkaran **66 negatif tur** tamamlanamadı; pedler ayrı sayıldı,
  iniş sonrası anlık tekrar, RETRY/NEXT ve bölüm kilitleri doğrulandı.
  Simülatör/radar/kamera olayları sentetik UDP idi; gerçek donanım testi yapılmadı.
  [Yöntem, günlükler ve bilinen Console kayıtları](docs/2026-12-02-dense-courses.md).
- Lisanslı Unity CI henüz yoktur; GitHub Actions Unity sahnesini veya kamera/radarı çalıştırmaz.
- Kamera girdisi kullanıcı denemesinde çalıştı; farklı ortamlar ve kişiler için nicel başarı oranı henüz ölçülmedi.
- Üst gövde modu ayak temasını görmez; birlikte yükselen baş/omuz hareketini değerlendirir. Parmak ucuna yükselme gibi hareketler yanlış olay üretebilir.
- LD2450 düzlemsel hedef konumu/hızı verir; radar Y koordinatı dikey zıplama yüksekliği değildir. Radar sayımı deneysel hareket adayıdır.
- UDP gönderimi, paketin kabulü ve oyunda uygulanan zıplama ayrı sayılardır. Debug ekranı bunları ayrı gösterir.

## Belgeler ve görsel kaynak

- [Ses efektleri, dinamik gerilim ve Suno müziği kurulumu](docs/audio-setup.md)
- [Engel bonusları, sürüm 3 skorları ve efekt doğrulaması](docs/obstacle-bonus-feedback.md)
- [Beş bölüm — yoğunluk, önce/sonra ve fizik doğrulaması](docs/2026-12-02-dense-courses.md)
- [Kombinasyon davranışlarının tarihli kaydı](docs/2026-12-02-combo-course.md)
- [25 Kasım sunum rehberi](docs/2026-11-25-demo-guide.md)
- [UDP olay sözleşmesi](docs/game-input-contract.md)
- [Geliştirme planı](docs/development-plan.md)
- [Önceki çalışma özeti — 5 Kasım](docs/2026-11-05-progress.md)
- [Antigravity çalışma notları](docs/antigravity-start.md)
- [Şehir görselinin üretim istemi](docs/art/neon-city-backdrop-prompt.txt)

Şehir panoraması, kullanıcı referanslarının renk ve piksel şehir havasından esinlenerek
yerleşik görsel üretme aracıyla hazırlanmıştır. Referans resimler oyuna kopyalanmamıştır.
Yerel kayıtlar, model, sanal ortam, Unity önbellekleri ve veritabanı dosyaları Git'e eklenmez.
