# NEON / LINK — yoğunlaştırılmış parkurlar (2 Aralık 2026)

## Önce / sonra

Oyuncunun ilk başlatma sıçraması ve otomatik BouncePad hareketleri zorunlu sayılara
dahil değildir. Sayılar yalnız engel nesnesi adedi değildir: normal rotadaki her
planlı oyuncu girdisi ayrı bir negatif turda çıkarılarak tamamlanamadığı doğrulandı.

| Bölüm | Önceki kombinasyonlar → güncel kombinasyonlar | Zorunlu önce → sonra | Ped önce → sonra | Hız | Bitiş X önce → sonra | Önce yaklaşık süre* | Güncel ölçülen süre** |
| --- | --- | --- | --- | --- | --- | --- | --- |
| FIRST CONTACT | Spike Run + First Bounce → Spike Run + First Roof + Home Stretch | 2 → 5 | 1 → 1 | 1.03 | 42 → 56 | 14.9 sn | 18.6–20.0 sn |
| NEON STEPS | Trampoline Launch + Laser Crossing → Trampoline Launch + Laser Crossing + Roof Return | 3 → 6 | 1 → 1 | 1.08 | 49 → 66 | 16.2 sn | 20.4–22.0 sn |
| DOUBLE PULSE | Gate Rhythm + Crumble Bridge → Gate Rhythm + Crumble Bridge + Pulse Return | 2 → 6 | 0 → 0 | 1.13 | 44 → 68 | 14.2 sn | 20.2–21.6 sn |
| SKYLINE HOP | Falling Steps + Bounce Chain + Gap Crossing → Falling Steps + Bounce Chain + Broken Skyline | 2 → 7 | 2 → 2 | 1.18 | 58 → 81 | 17.2 sn | 22.0–24.0 sn |
| OVERDRIVE | Drone Tunnel + Long Crumble Bridge + Final Mix → aynı grupların daha yoğun düzeni | 4 → 9 | 1 → 1 | 1.23 | 84 → 98 | 23.0 sn | 25.3–27.4 sn |

\* Önceki süreler eski FinishX üzerinden `(FinishX + 8) / (3.25 × hız çarpanı)`
ile hesaplanan ideal yatay sürelerdir; eski sürüm yeniden çalıştırılıp ölçülmedi.
Sürtünme ve kamera hava hızı bu tahmine dahil değildir.

\** Yeni süreler gerçek Unity 2D fiziği ile dört giriş yolunda ölçülen tur saatidir;
3 saniyelik geri sayım, giriş ekranları ve ilk kamera/radar olayını bekleme hariçtir.
İnsan/kamera algılama gecikmesini ölçmez. Kamera yolu havada 1.2 çarpanını korur.

## Yerleşim ve korunan davranışlar

- İlk bölümde beş diken geçişi, tek ped ve kısa bir çatı var. İkinci bölümde
  çatı üstünde iki diken, iki lazer ve son platforma çıkış bulunuyor.
- Üçüncü bölümde iki kapı/testere grubu arasında üç parçalı çöken köprü var.
- Dördüncü bölümde alçalan platformlar, çöken ara parça, iki ped ve son boşluklar var.
  Zemine dönüşten sonraki engel, fizik testinde çok kısa kalan iniş alanı nedeniyle
  ileri taşındı. Ped zinciri sonrasında da yeni zıplama için açık alan bırakıldı.
- Beşinci bölümde drone/diken/testere, dört parçalı köprü ve son çatıdaki lazer,
  kapı, hareketli blok ve diken grupları birleştirildi.
- İkinci bölümün son platformu ve dördüncü bölümün ilk platformunun altında gerçek
  boşluk bırakıldı; platforma çıkışı atlayıp aşağıdan yürüyerek bitirme yolu kapandı.
- Zıplama hızı 11.5, hareket hızı 3.25, yerçekimi çarpanı 2.5, kamera hava çarpanı 1.2.
  Fizik/girdi kodu, kamera/radar, model, kalibrasyon, görseller ve oksuz harita değişmedi.
- İnişten sonra ek oyun kilidi yok. Minimum ölçülen zemin süresi 0.82 sn;
  bu bir yerleşim ölçümüdür, oyunun girdiyi bekleten kuralı değildir.
- SQL/API değiştirilmedi; hesaplar, skorlar ve ilerleme silinmedi. Mevcut
  LEGACY BEST / NEW COURSE BEST ayrımı ve CourseVersion=2 korundu.
  NEW COURSE BEST önceki v2 yerleşimindeki skorları da korur; ayrı yeni skor dönemi açılmadı.

## Doğrulama

Unity 6000.6.7f1, ayrı `unity-jump-smoke` projesi, D3D11 ve gerçek Physics2D.
Komutun giriş noktası: `-batchmode -executeMethod PrototypeLevelChecks.Run`.

- 5 bölüm × 4 giriş yolu: **20 tamamlanan tur**. Klavye isteği doğrudan çağrıldı;
  simülatör/radar/kamera yolları yerel soketten şemaya uygun sentetik UDP aldı.
- 33 planlı zıplama × klavye ve kamera yolu: **66 eksik-girdi turu**.
  Her eksiklik çarpışma, düşme veya rotada takılma üretti; bölüm tamamlanmadı.
  Bu kontrol normal rotadaki girdilerin gerekliliğini gösterir, bütün olası
  alternatif hareket dizileri için küresel minimum zıplama kanıtı değildir.
- Her platform ve çöken parçada temas; tüm pedlerin ayrı sayılması doğrulandı.
- Dört kaynakta iniş sonrası iki anlık tekrar: **8 geçiş**; ped inişinden sonra
  anlık tekrar: **4 geçiş**. Havada gelen ek olay çift zıplama üretmedi.
- Pedin START öncesi, geri sayımda ve ilk olay beklenirken çalışmaması doğrulandı.
- Kapının açık/kapalı pencereleri, çöken parçanın temasla başlayan süresi,
  titreşim/sıkışma görseli ve Retry sıfırlaması kontrol edildi.
- RETRY/NEXT, bölüm kilitleri, 1280×720 ve 1920×1080 oksuz harita,
  tur kökü/iz birikmemesi ve sahte hesap API'sindeki sonuç JSON'u kontrol edildi.
- Gerçek hesap/SQL'e test yazılmadı. Donanım kamera/radar testi ve sürekli
  `game_bridge simulate --interval 1.0` denemesi bu yerleşimde çalıştırılmadı.
- Derlemede **0 C# derleme hatası**, test sonunda `LEVEL CHECKS ALL PASSED`.
  Test projesinin açılışında Unity SearchDatabase indeksleme kaynaklı mevcut
  `ArgumentOutOfRangeException` kaydı görüldü; oyun testlerinde bu hata oluşmadı.
- Ana Unity oturumunun eski günlük kaydında `NeonStage.LateUpdate:517`
  `NullReferenceException` görüldü. Temiz başlayan test sahnesinde tekrarlanmadı.
  Ana editörde Play yeniden açıldı; başlangıç ekranı ve misafir haritası gözlemlendi.
  Yeni Play sahnesi yüklenmesinden sonraki günlükte yeni istisna yoktu.
  Console geçmişindeki eski hata kayıtları temizlenmedi; gerçek kamera/radarla
  yeni parkur oynanışı bu gözlemin kapsamına dahil değildir.
- Korunan 27 Python/kaynak/görsel dosyasının SHA-256 karşılaştırmasında değişiklik yok.

Yerel kanıt günlüğü:
`C:/Users/Dila/Documents/Codex/2026-11-06/files-pasted-by-the-user-bal/work/dense-course-3.log`.

## Dosyalar

- `unity/RadarPlatformGame/Assets/Scripts/PrototypeLevels.cs`: yeni koordinatlar,
  üçer kombinasyon, zorunlu zıplama sayıları ve İngilizce bölüm ipuçları.
- `unity/RadarPlatformGame/Assets/Editor/PrototypeLevelChecks.cs`: yeni kalkışlar,
  eksik-girdi turları, dinamik ilk ped konumu ve güncel iniş alanı ölçümü.
- `README.md`, `unity/README.md`: güncel sayılar ve doğrulama rehberi bağlantıları.
- Bu belge: önce/sonra karşılaştırması, sürelerin yöntemi ve test sınırları.

![NEON STEPS çatı geçişi](screenshots/dense-neon-steps.png)
