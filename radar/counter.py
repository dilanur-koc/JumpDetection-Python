"""Deneysel hareket adayi sayaci; dikey ziplama siniflandiricisi degildir.

LD2450'nin radar duzlemindeki konumu ve sensor hizi kullanilir. Yurumek,
comelmek veya baska bir hareket de kosullari saglayabilir. Esikler ilk
deneme icindir; fiziksel dogrulama olmadan ziplama basarimi ifade etmez.
"""

from dataclasses import dataclass
from math import hypot, isfinite
from statistics import median


# Kayıtlar, eski ve yeni kurallarla alınan sonuçları ayırt edebilsin.
COUNTER_VERSION = "burst-quiet-v8-game-onset"


@dataclass(frozen=True)
class CounterSettings:
    # Bunlar üreticinin zıplama kuralları değil, ilk deneme için seçtiğimiz eşiklerdir.
    # Birimler alan adlarında belirtilir: cm_s = cm/s, mm = milimetre, seconds = saniye.
    # Daha küçük hareketleri denemek için 16 -> 12 cm/sn indirildi.
    # Yürüyüş/küçük sallanma da daha kolay sayılabilir; fiziksel test gerekir.
    motion_speed_cm_s: float = 12.0
    quiet_speed_cm_s: float = 8.0
    # Tek bir hız sıçramasının sayılmaması için iki ardışık, yeni ölçüm aranır.
    motion_samples: int = 2
    # Arka arkaya hareketlerde uzun bir sabit duruş istemeyiz. Yine de tek bir
    # düşük hız örneğiyle yeni harekete geçmemek için iki taze örnek gerekir.
    quiet_seconds: float = 0.1
    quiet_samples: int = 2
    # Radar düzlemindeki yer değiştirmedir; dikey zıplama yüksekliği değildir.
    # 60 -> 30 mm: bu değer gerçek zıplama yüksekliği değildir.
    displacement_mm: float = 30.0
    # Başlangıç referansı, tek hedefin yeterince uzun süre sabit görünmesiyle bulunur.
    baseline_seconds: float = 1.0
    baseline_samples: int = 5
    baseline_radius_mm: float = 50.0
    # 2 saniye zıplamalar arası bekleme değildir; tek adayın zaman aşımıdır.
    # Yeni sayımdan önce kısa süre beklenir; veri aralığı ve
    # büyük konum sıçraması ise önceki hedefe güvenmeyi bırakmamıza neden olur.
    max_burst_seconds: float = 2.0
    cooldown_seconds: float = 0.25
    max_gap_seconds: float = 0.4
    max_step_mm: float = 500.0
    # None tüm alanı korur. Seçilen yarıçap dışındaki hedefler sayaca katılmaz.
    max_distance_mm: float | None = None
    # Yalnız açıkça seçilen sunum modu: doğrulanmış zıplama sınıflandırıcısı değildir.
    demo_mode: bool = False
    min_distance_mm: float = 0.0
    # Açık oyun seçimi: normal eşiklerle hareket başlangıcında gönder; sabit bekleme yok.
    trigger_onset: bool = False

    @classmethod
    def for_game(cls, max_distance_mm=None, *, min_distance_mm=0.0):
        return cls(trigger_onset=True, cooldown_seconds=0.0,
                   max_distance_mm=max_distance_mm, min_distance_mm=min_distance_mm)

    @classmethod
    def for_demo(cls, max_distance_mm=None, *, min_distance_mm=0.0):
        return cls(demo_mode=True, max_distance_mm=max_distance_mm,
                   min_distance_mm=min_distance_mm,
                   displacement_mm=15.0, cooldown_seconds=0.8)

    def __post_init__(self):
        if not isinstance(self.demo_mode, bool):
            raise ValueError("demo_mode bool olmali")
        if not isinstance(self.trigger_onset, bool):
            raise ValueError("trigger_onset bool olmali")
        if self.max_distance_mm is not None and (
                not isfinite(self.max_distance_mm) or self.max_distance_mm <= 0):
            raise ValueError("max_distance_mm pozitif ve sonlu olmali")
        if not isfinite(self.min_distance_mm) or self.min_distance_mm < 0:
            raise ValueError("En yakin mesafe sifir veya pozitif olmali")
        if self.max_distance_mm is not None and self.min_distance_mm >= self.max_distance_mm:
            raise ValueError("En yakin mesafe en uzak mesafeden kucuk olmali")
        # Ayarlar oluşturulurken anlamsız değerleri reddet; hatayı deneyde bekletme.
        for name in (
            "motion_speed_cm_s", "quiet_seconds", "displacement_mm",
            "baseline_seconds", "baseline_radius_mm", "max_burst_seconds",
            "max_gap_seconds", "max_step_mm",
        ):
            value = getattr(self, name)
            if not isfinite(value) or value <= 0:
                raise ValueError(f"{name} pozitif ve sonlu olmali")
        if (not isfinite(self.quiet_speed_cm_s) or self.quiet_speed_cm_s < 0
                or self.quiet_speed_cm_s >= self.motion_speed_cm_s):
            raise ValueError("Sessizlik esigi hareket esiginden kucuk olmali")
        if not isfinite(self.cooldown_seconds) or self.cooldown_seconds < 0:
            raise ValueError("Bekleme suresi negatif olmamali")
        if self.max_burst_seconds <= self.quiet_seconds:
            raise ValueError("Hareket penceresi sessizlik suresinden uzun olmali")
        for name in ("motion_samples", "baseline_samples", "quiet_samples"):
            value = getattr(self, name)
            if not isinstance(value, int) or isinstance(value, bool) or value < 2:
                raise ValueError(f"{name} en az iki taze ornek olmali")


class ExperimentalCounter:
    """Tek hedefin hizli hareket + yer degistirme + durulma dongusunu sayar.

    Normal deney hareket sonunda, açık anlık oyun seçimi başlangıçta sayar.
    Eslik eden hedef degisimi,
    veri kaybi ve buyuk konum sicramasi bekleyen adayi iptal eder. Tek basina
    yuva numarasi kisi kimligi degildir; bu arac tek kisilik deney icindir.
    """

    def __init__(self, settings=None):
        self.settings = settings or CounterSettings()
        self.reset()

    def reset(self):
        # Tam sıfırlama: hem toplam aday sayısını hem de takip geçmişini temizler.
        self.count = 0
        self.last_event = None
        self._last_time = None
        self._last_count_time = float("-inf")
        self._invalidate("Kalibrasyon: sabit durun")

    def begin_trial(self):
        """Hazirlik sayimini/pending hareketini temizle; hazirsa referansi koru.

        True aktif denemenin hazir referansla baslayabilecegini belirtir.
        Hareket sirasinda cagirilirsa eski aday iptal edilir ve False doner;
        yeni bir kararli kalibrasyon gereklidir.
        """
        self.count = 0
        self.last_event = None
        self._last_count_time = float("-inf")
        if not self.ready or self._mode != "ready":
            self._invalidate("Kalibrasyon: sabit durun")
            return False
        self._quiet_points = []
        self._burst_started = None
        self._motion_streak = 0
        self._enough_motion = False
        self._peak_speed = 0.0
        self._peak_displacement = 0.0
        self.status = "Hazir"
        return True

    def _invalidate(self, status):
        # Takip güvenilir değilse bekleyen hareketi iptal et ve referansı yeniden bul.
        # Önceden sayılan adaylar korunur; reset() ve begin_trial() toplamı sıfırlar.
        self.ready = False
        self.status = status
        self._mode = "baseline"
        self._slot = None
        self._last_point = None
        self._baseline_points = []
        self._baseline = None
        self._quiet_points = []
        self._burst_started = None
        self._motion_streak = 0
        self._enough_motion = False
        self._peak_speed = 0.0
        self._peak_displacement = 0.0

    @staticmethod
    def _center(points):
        # Medyan, az sayıdaki uç konum değerinin referansı fazla kaydırmasını azaltır.
        return (median(p[1][0] for p in points),
                median(p[1][1] for p in points))

    @staticmethod
    def _distance(a, b):
        # X ve Y farklarından iki nokta arasındaki düzlemsel mesafeyi hesapla.
        return hypot(a[0] - b[0], a[1] - b[1])

    def _quiet(self, now, point, speed):
        """Sessizlik sadece taze ve konumu kararli orneklerle ilerler."""
        if speed > self.settings.quiet_speed_cm_s:
            self._quiet_points = []
            return False
        # İlk durulma noktasından 50 mm'den fazla uzaklaşılırsa süreyi baştan başlat.
        if (self._quiet_points and self._distance(
                point, self._quiet_points[0][1]) > self.settings.baseline_radius_mm):
            self._quiet_points = []
        self._quiet_points.append((now, point))
        return (len(self._quiet_points) >= self.settings.quiet_samples
                and now - self._quiet_points[0][0] >= self.settings.quiet_seconds)

    def update(self, now, targets):
        """Yeni paketi isle; yalniz sayac arttiginda True dondur.

        Ayni okuma parcasindaki paketlerin zamanlari esit olabilir: bunlar
        sureyi/ardisik-ornek sayisini ilerletmez. Geriye giden zaman ise
        izlemeyi yeniden baslatir. Onceki sayimlar yeniden izlemede korunur.
        """
        if not isfinite(now):
            self._invalidate("Gecersiz zaman; yeniden kalibrasyon")
            self._last_time = None
            return False
        same_time = self._last_time is not None and now == self._last_time
        invalidated_reason = None
        if self._last_time is not None:
            if now < self._last_time:
                invalidated_reason = "Zaman geri gitti; yeniden kalibrasyon"
                self._invalidate(invalidated_reason)
            elif now - self._last_time > self.settings.max_gap_seconds:
                invalidated_reason = "Veri araligi; yeniden kalibrasyon"
                self._invalidate(invalidated_reason)
        self._last_time = now
        active = [target for target in targets if target.present]
        minimum, maximum = self.settings.min_distance_mm, self.settings.max_distance_mm
        if minimum or maximum is not None:
            # Önce ham ölçümleri doğrula; bozuk bir hedefi alan dışında diye gizleme.
            if any(not all(isfinite(v) for v in (t.x_mm, t.y_mm, t.speed_cm_s))
                   for t in active):
                self._invalidate("Gecersiz hedef verisi")
                return False
            had_targets = bool(active)
            upper = float("inf") if maximum is None else maximum
            active = [t for t in active if minimum <= hypot(t.x_mm, t.y_mm) <= upper]
            if had_targets and not active:
                self._invalidate("Oyun alaninda hedef yok")
                return False
        # Bu deney tek kişiliktir. Birden fazla hedefin verisini aynı kişiye bağlama.
        if len(active) != 1:
            self._invalidate("Hedef yok" if not active else "Birden fazla hedef")
            return False
        target = active[0]
        point = (target.x_mm, target.y_mm)
        # Hareket yönünü değil hızın büyüklüğünü kullanıyoruz. Bu yüzden yürüyüş
        # de koşulları sağlayabilir; aday sayısı doğrulanmış zıplama sayısı değildir.
        speed = abs(target.speed_cm_s)
        if not all(isfinite(value) for value in (*point, speed)):
            self._invalidate("Gecersiz hedef verisi")
            return False
        if self._slot is not None and self._slot != target.slot:
            invalidated_reason = "Hedef yuvasi degisti; yeniden kalibrasyon"
            self._invalidate(invalidated_reason)
        if (self._last_point is not None and self._distance(
                point, self._last_point) > self.settings.max_step_mm):
            invalidated_reason = "Konum sicramasi; yeniden kalibrasyon"
            self._invalidate(invalidated_reason)
        self._slot = target.slot
        self._last_point = point
        # Aynı okuma birden çok paket taşıyabilir. Her paketin takip güvenliğini
        # denetle; ancak ortak bilgisayar zamanı süre/örnek sayısını ilerletmesin.
        if same_time:
            return False

        # Durum akışı: baseline (referans bul) -> ready (hazır) -> burst (hareket)
        # -> cooldown (sayım sonrası bekle) -> ready. Uzayan aday recover'a,
        # gerçek takip bozulması ise baseline'a döner.
        if self._mode == "baseline":
            # Hatanın görüldüğü ilk geçerli paketi kalibrasyona katarken nedeni
            # CSV/arayüzde koru. Sonraki normal paket genel hazırlık durumuna döner.
            self.status = invalidated_reason or "Kalibrasyon: sabit durun"
            if speed > self.settings.quiet_speed_cm_s:
                self._baseline_points = []
                return False
            if (self._baseline_points and self._distance(
                    point, self._baseline_points[0][1]) > self.settings.baseline_radius_mm):
                self._baseline_points = []
            self._baseline_points.append((now, point))
            # Hem örnek sayısı hem geçen süre yeterliyse kararlı konumu referans al.
            if (len(self._baseline_points) >= self.settings.baseline_samples
                    and now - self._baseline_points[0][0] >= self.settings.baseline_seconds):
                self._baseline = self._center(self._baseline_points)
                self._mode = "ready"
                self.ready = True
                self.status = "Hazir"
            return False

        if self._mode in ("cooldown", "recover"):
            self.status = ("Bekleme: kisa durulma" if self._mode == "cooldown"
                           else "Uzun aday iptal; kisa durulma bekleniyor")
            # Tam bir saniyelik başlangıç kalibrasyonunu her harekette tekrarlama.
            # Süre tek başına yeni sayım oluşturmaz: kısa durulma da görülmelidir.
            if (self._quiet(now, point, speed)
                    and now - self._last_count_time >= self.settings.cooldown_seconds):
                self._baseline = self._center(self._quiet_points)
                self._mode = "ready"
                self.ready = True
                self.status = "Hazir"
            return False

        if self._mode == "ready" and speed <= self.settings.quiet_speed_cm_s:
            # Sayılacak yer değiştirme eski kalibrasyondan biriken sürüklenme
            # değildir. Yeni hareketin referansı son taze, sakin ölçüm olsun;
            # hareket başlayınca bu referans durulma sonuna kadar sabit kalır.
            self._baseline = point

        if (self.settings.demo_mode or self.settings.trigger_onset) and self._mode == "ready":
            displacement = self._distance(point, self._baseline)
            self.status = ("DEMO hazir: hareket bekleniyor" if self.settings.demo_mode
                           else "Oyun hazir: hareket baslangici bekleniyor")
            if speed < self.settings.motion_speed_cm_s:
                self._motion_streak = 0
                return False
            self._motion_streak += 1
            if (self._motion_streak < self.settings.motion_samples
                    or displacement < self.settings.displacement_mm):
                return False
            # Tek ölçümlük hız sıçramasını reddet ve hareketin bitmesini bekleme.
            self.count += 1
            self._last_count_time = now
            self.last_event = {"started_at_s": now, "ended_at_s": now,
                               "peak_speed_cm_s": speed, "displacement_mm": displacement,
                               "demo_mode": self.settings.demo_mode,
                               "trigger": "radar_motion_onset"}
            self.ready = False
            self._mode = "cooldown"
            self._motion_streak = 0
            self._quiet_points = []
            self.status = ("DEMO hareketi gonderildi; yeniden kurma icin kisa durulma"
                           if self.settings.demo_mode else
                           "Oyun hareketi gonderildi; yeni hareket icin kisa durulma")
            return True

        if self._mode == "ready":
            if speed <= self.settings.quiet_speed_cm_s:
                return False
            # Hareket başlayınca sayacı hemen artırma; hız, mesafe ve durulmayı izle.
            self.ready = False
            self._mode = "burst"
            self._burst_started = now
            self._motion_streak = 0
            self._enough_motion = False
            self._peak_speed = 0.0
            self._peak_displacement = 0.0
            self._quiet_points = []

        self.status = "Hareket adayi; durulma bekleniyor"
        # Uzayan adayı saymadan bırak, fakat kesintisiz izlenen hedefi unutma.
        # Kısa bir durulmayla toparlan; tekrar başlangıç kalibrasyonuna kilitlenme.
        if now - self._burst_started > self.settings.max_burst_seconds:
            self._mode = "recover"
            self.ready = False
            self._quiet_points = []
            self._burst_started = None
            self._motion_streak = 0
            self._enough_motion = False
            self._peak_speed = 0.0
            self._peak_displacement = 0.0
            self.status = "Uzun aday iptal; kisa durulma bekleniyor"
            return False
        self._motion_streak = (self._motion_streak + 1
                               if speed >= self.settings.motion_speed_cm_s else 0)
        # Yeterli ardışık hız ölçümü görüldüyse bu bilgiyi hareket bitene kadar koru.
        self._enough_motion |= self._motion_streak >= self.settings.motion_samples
        self._peak_speed = max(self._peak_speed, speed)
        self._peak_displacement = max(
            self._peak_displacement, self._distance(point, self._baseline))
        if not self._quiet(now, point, speed):
            return False

        # Ancak hareket durulduğunda bütün koşulları birlikte değerlendir.
        qualified = (self._enough_motion
                     and self._peak_displacement >= self.settings.displacement_mm
                     and now - self._last_count_time >= self.settings.cooldown_seconds)
        if qualified:
            # Bir aday için yalnızca bir kez say; olayın zamanını ve tepe değerlerini
            # sonradan kayıt üzerinde inceleyebilmek için ayrıca sakla.
            self.count += 1
            self._last_count_time = now
            self.last_event = {
                "started_at_s": self._burst_started,
                "ended_at_s": now,
                "peak_speed_cm_s": self._peak_speed,
                "displacement_mm": self._peak_displacement,
            }
            self._mode = "cooldown"
            # Yeni hazır oluş, bu hareketi bitiren eski durulma örneklerini
            # kullanamaz; sayımdan sonra yeniden taze ve kararlı örnekler gerekir.
            self._quiet_points = []
            self.status = "Aday sayildi; bekleme"
            return True
        # Durulan hareket koşulları sağlamadıysa sayma; yeni konumdan devam et.
        reasons = []
        if not self._enough_motion:
            reasons.append(f"{self.settings.motion_samples} ardisik hiz olcumu yok (tepe {self._peak_speed:g} cm/sn)")
        if self._peak_displacement < self.settings.displacement_mm:
            reasons.append(f"yer degistirme {self._peak_displacement:.0f}/{self.settings.displacement_mm:g} mm")
        if now - self._last_count_time < self.settings.cooldown_seconds:
            reasons.append("sayim sonrasi bekleme")
        self._baseline = self._center(self._quiet_points)
        self._mode = "ready"
        self.ready = True
        self.status = "Son hareket sayilmadi: " + "; ".join(reasons)
        return False
