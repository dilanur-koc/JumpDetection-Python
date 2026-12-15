"""Kamera kullanmadan baslatilan, sure sonunda duran deney penceresi."""

import math
from pathlib import Path
import time
import tkinter as tk
from tkinter import messagebox, ttk

from .counter import CounterSettings, ExperimentalCounter
from .protocol import FrameParser, decode_frame
from .serial_source import ThreadedSerialSource
from .trial import TrialClock, TrialRecorder


# Bunlar seçilebilir deney adları, kayıt etiketleri ve kullanıcı yönergeleridir.
# Ayrı hareket tanıyıcıları değildir; bütün seçeneklerde aynı deneysel sayaç çalışır.
EXPERIMENTS = {
    "Normal zıplama": ("normal-jump", "Kendi ritminde tam 5 kez zıpla, sonra dur."),
    "Hafif zıplama": ("light-jump", "Kendi ritminde tam 5 hafif zıplama yap, sonra dur."),
    "Yürüme": ("walking", "Zıplamadan yürü; sayaç artıyor mu kontrol edeceğiz."),
    "Parmak ucuna yükselme": ("tiptoe", "Zıplamadan, aralarda bekleyerek parmak ucuna yüksel."),
    "Çömelme": ("squat", "Zıplamadan, aralarda bekleyerek çömelip doğrul."),
    "Sabit duruş": ("standing", "Deneme boyunca hareketsiz dur."),
}

DEFAULT_DEMO_RANGE_MM = 1800


class RadarWindow:
    def __init__(self, root, port="COM5", baud=256000, duration=20, output=Path("recordings/radar"), game_port=None, max_distance_mm=None, demo_game=False, instant_game=False):
        self.root, self.port, self.baud = root, port, baud
        self.duration, self.output = duration, output
        self.connection = None
        self.closing_connection = None
        self.close_after_id = None
        self.recorder = None
        # Varsayılan deney yalnızca kaydeder. Oyun gönderimi komutla ayrıca açılır.
        self.game_port = game_port
        self.instant_game = instant_game
        self.game_publisher = None
        # İşleri ayır: clock süreyi, counter aday sayımını, parser paketleri yönetir.
        self.clock = TrialClock(duration=duration)
        self.counter = ExperimentalCounter()
        self.parser = FrameParser()
        self.after_id = None
        self.last_frame = None
        self.bytes_received = 0
        self.frames_received = 0
        self.reported_error = None
        # Burada pencereyi oluşturuyoruz. Seri port Başlat'a basılana kadar açılmaz.
        root.title("Radar — Anlık oyun" if instant_game else "Radar — DEMO hareket kontrolü" if demo_game else "Radar — Sürekli oyun" if game_port is not None else "Radar denemesi — deneysel sayaç")
        root.geometry("740x810")
        root.minsize(650, 800)
        root.protocol("WM_DELETE_WINDOW", self.close)
        body = ttk.Frame(root, padding=22)
        body.pack(fill="both", expand=True)
        ttk.Label(body, text="Yalnızca radar · Kamera kullanılmıyor", font=("Segoe UI", 15, "bold")).pack()
        if instant_game:
            ttk.Label(body, text="Anlık oyun · sabit bekleme yok · hareket başlangıcında gönderim").pack()
        self.banner = tk.Label(body, text="HAZIR — Başlat düğmesine bas", font=("Segoe UI", 20, "bold"), fg="#174566")
        self.banner.pack(pady=(18, 6))
        self.timer = ttk.Label(body, text="5 sn hazırlık + sürekli oyun" if game_port is not None else f"5 sn hazırlık + {duration:g} sn deneme", font=("Segoe UI", 15))
        self.timer.pack()
        self.count_label = ttk.Label(body, text="0", font=("Segoe UI", 66, "bold"))
        self.count_label.pack()
        ttk.Label(body, text="Zıplama adayı · deneysel hareket sayımı", font=("Segoe UI", 12)).pack()
        ttk.Label(body, text="Bu sayı henüz doğrulanmış zıplama sayısı değildir.").pack(pady=(3, 12))
        self.mode = tk.StringVar(value="Normal zıplama")
        self.mode_box = ttk.Combobox(body, textvariable=self.mode, values=list(EXPERIMENTS), state="readonly", width=30)
        self.mode_box.pack()
        ttk.Label(body, text="Oyun alanı (mm) · örnek: 800-2500 · boş/Tümü: sınır yok").pack(pady=(8, 0))
        if max_distance_mm is None and demo_game:
            max_distance_mm = DEFAULT_DEMO_RANGE_MM
        self.range_mm = tk.StringVar(value="Tümü" if max_distance_mm is None else f"{max_distance_mm:g}")
        self.range_box = ttk.Combobox(body, textvariable=self.range_mm,
                                      values=["Tümü", "800-2500", "1200", "1500", "1800", "2000", "2500", "3000"], width=30)
        self.range_box.pack()
        self.continuous = tk.BooleanVar(value=game_port is not None)
        self.continuous_box = ttk.Checkbutton(body, text="Sürekli oyun — yalnız Durdur ile biter",
                                             variable=self.continuous)
        self.continuous_box.pack()
        self.session_continuous = False
        self.demo_game = tk.BooleanVar(value=demo_game)
        self.demo_box = ttk.Checkbutton(body, text="DEMO · Kolay hareket tetikleme (oturmak da tetikleyebilir)",
                                       variable=self.demo_game)
        self.demo_box.pack()
        if instant_game:
            self.demo_box.config(state="disabled")
        self.instruction = ttk.Label(body, text="Radarı sabitle. Anten yüzü sana baksın; karşısında tek kişi olsun.", wraplength=650, justify="center")
        self.instruction.pack(pady=10)
        self.telemetry = ttk.Label(body, text=f"{port} · Başlatılmadı", wraplength=650)
        self.telemetry.pack(pady=5)
        self.link_status = ttk.Label(body, text=self.link_text(), wraplength=650)
        self.link_status.pack()
        self.status = ttk.Label(body, text="Önce varsa kamera penceresini Q ile kapat.", wraplength=650)
        self.status.pack()
        self.game_status = ttk.Label(body, text=(f"Oyun: 127.0.0.1:{game_port} · deneysel radar girdisi"
                                               if game_port is not None else "Oyun gönderimi kapalı"), wraplength=650)
        self.game_status.pack()
        buttons = ttk.Frame(body)
        buttons.pack(pady=12)
        self.start_button = ttk.Button(buttons, text="Başlat", command=self.start)
        self.start_button.pack(side="left", padx=8)
        self.stop_button = ttk.Button(buttons, text="Durdur", command=lambda: self.finish("stopped"), state="disabled")
        self.stop_button.pack(side="left", padx=8)
        # Gerçek sayı kullanıcı tarafından girilir; otomatik olarak 5 kabul edilmez.
        actual = ttk.Frame(body)
        actual.pack()
        ttk.Label(actual, text="Gerçekte kaç kez zıpladın?").pack(side="left")
        self.actual = ttk.Entry(actual, width=5)
        self.actual.pack(side="left", padx=8)
        self.save_button = ttk.Button(actual, text="Sonucu kaydet", command=self.save_actual, state="disabled")
        self.save_button.pack(side="left")
        self.saved = ttk.Label(body, text="Kayıtlar: recordings/radar", wraplength=650, justify="center")
        self.saved.pack(pady=12)

    def start(self):
        if getattr(self, "closing_connection", None) is not None:
            self.check_serial_close()
            if self.closing_connection is not None:
                return
        # Önceki denemenin sayısını ve hata bilgisini yeni denemeye taşıma.
        self.recorder = None
        self.reported_error = None
        # Port açılması başarısız olsa bile eski oturum ölçümleri yeni sonuca kalmasın.
        self.bytes_received = 0
        self.frames_received = 0
        self.last_frame = None
        self.link_status.config(text=self.link_text())
        try:
            text = self.range_mm.get().strip()
            minimum, maximum = 0.0, None
            if text not in ("", "Tümü"):
                lower, separator, upper = text.partition("-")
                minimum = float(lower) if separator else 0.0
                maximum = float(upper if separator else lower)
            settings = (CounterSettings.for_game(maximum, min_distance_mm=minimum) if self.instant_game else
                        CounterSettings.for_demo(maximum, min_distance_mm=minimum) if self.demo_game.get()
                        else CounterSettings(max_distance_mm=maximum, min_distance_mm=minimum))
            self.counter = ExperimentalCounter(settings)
            self.session_continuous = self.continuous.get()
            session_duration = None if self.session_continuous else self.duration
            # timeout=0 okumayı bekletmez; pencerenin düğmeleri ve saati çalışır.
            # Baud ve 8N1 ayarları radarın veri çıkışıyla eşleşmelidir.
            self.connection = ThreadedSerialSource(port=None, baudrate=self.baud, timeout=0,
                                            bytesize=8, parity="N", stopbits=1,
                                            xonxoff=False, rtscts=False, dsrdtr=False)
            self.connection.port = self.port
            self.connection.dtr = False
            self.connection.rts = False
            self.started_at = time.monotonic()
            self.connection.open()
            self.parser = FrameParser()
            # Seçim, kaydın hangi deney türüne ait olduğunu belirtir.
            label, instruction = EXPERIMENTS[self.mode.get()]
            self.recorder = TrialRecorder(self.output, label, self.counter.settings,
                                          self.port, self.baud, session_duration)
            if self.game_port is not None:
                from game_bridge import GameEventPublisher
                self.game_publisher = GameEventPublisher("radar", port=self.game_port)
                self.recorder.summary["game_bridge"] = {
                    "destination": f"127.0.0.1:{self.game_port}",
                    "events_sent": 0,
                    "delivery": "UDP send only; no game acknowledgement",
                }
                self.game_status.config(text=f"Oyun: 127.0.0.1:{self.game_port} · deneysel radar girdisi")
            if self.session_continuous and (settings.demo_mode or settings.trigger_onset):
                self.clock = TrialClock(duration=None, preparation_limit=None)
            else:
                self.clock = TrialClock(duration=session_duration)
            self.clock.start(self.started_at)
            self.reported_error = None
            self.active_announced = False
            self.actual.delete(0, "end")
            self.count_label.config(text="0")
            self.instruction.config(text="Şimdi sabit dur. BAŞLA yazısını bekle.\n" + instruction)
            # Deney sürerken yeniden Başlat'a basılmasını ve deney türünün
            # değiştirilmesini engelle; Durdur düğmesi kullanılabilir kalsın.
            self.start_button.config(state="disabled")
            self.mode_box.config(state="disabled")
            self.range_box.config(state="disabled")
            self.continuous_box.config(state="disabled")
            self.demo_box.config(state="disabled")
            self.stop_button.config(state="normal")
            self.save_button.config(state="disabled")
            self.saved.config(text="Ham veri, ölçümler ve sayaç olayları kaydediliyor.")
            self.poll()
        except (ImportError, OSError, ValueError) as exc:
            self.reported_error = str(exc)
            self.finish("error")
            self.status.config(text=f"Port açılamadı: {exc}")

    def poll(self):
        # Tkinter bu kısa kontrolü yaklaşık her 15 ms'de tekrar çağırır.
        # Yalnız ek yazılım gecikmesini azaltır; algılama eşikleri ve yeniden
        # hazır olma koşulları değişmez. Sensörün örnekleme hızını artırmaz.
        # Uzun bir while döngüsü kullanmadığımız için pencere donmadan güncellenir.
        self.after_id = None
        try:
            now = time.monotonic()
            # Eski referansla denemeyi başlatma. Veri yok bilgisini ancak seri
            # tamponu okuduktan sonra ver ki ilk geçerli kareyle aynı zamana yazılmasın.
            fresh_frame = self.last_frame is not None and now - self.last_frame <= 0.4
            previous_phase = self.clock.phase
            phase = self.clock.advance(now, fresh_frame and self.counter.ready)
            if phase in ("done", "no_baseline"):
                self.finish(phase)
                return
            if phase == "active" and previous_phase != "active":
                # Hazırlıkta görülen hareketler aktif deneyin sayımına eklenmesin.
                self.counter.begin_trial()
                self.recorder.summary["active_started_elapsed_s"] = now - self.started_at
            waiting = self.connection.in_waiting
            # timeout=0 olduğu için tampon boş görünse de bir bayt istemek bekletmez.
            # Tampon sorgusu ile okuma arasında gelen baytı bir sonraki tura erteleme.
            data = self.connection.read(min(max(waiting, 1), 4096))
            if data:
                received_at = getattr(self.connection, "received_at", None)
                if not isinstance(received_at, (int, float)):
                    received_at = now
                # Her okumada sınırlı veri al. Bir okumada eksik veya birden çok
                # paket olabilir; parser bunları ayırıp tamamlanmış paketleri verir.
                self.bytes_received += len(data)
                # Kuyruk gecikmesi ölçüm zamanı sayılmaz; işçinin alım zamanını koru.
                elapsed = received_at - self.started_at
                record = self.recorder.chunk(elapsed, data, phase)
                for frame in self.parser.feed(data):
                    self.frames_received += 1
                    targets = decode_frame(frame)
                    self.last_frame = received_at
                    detected = self.counter.update(elapsed, targets)
                    # Ham ölçümleri hazırlıkta da saklarız; aday olayları ve görünen
                    # sayaç yalnızca aktif deney aşamasında kayda/geçerli sayıya girer.
                    if phase == "active" and detected:
                        details = dict(getattr(self.counter, "last_event", None) or {})
                        game_event = self.publish_game_event()
                        if game_event is not None:
                            details["game_event"] = game_event
                        self.recorder.event(record, self.counter.count, details)
                    self.recorder.frame(record, targets, self.counter.count if phase == "active" else 0, self.counter.status)
                    readings = []
                    minimum = self.counter.settings.min_distance_mm
                    maximum = self.counter.settings.max_distance_mm
                    for target in targets:
                        if not target.present:
                            continue
                        distance = math.hypot(target.x_mm, target.y_mm)
                        outside = " (alan dışında)" if distance < minimum or (maximum is not None and distance > maximum) else ""
                        readings.append(f"#{target.slot}: {distance:.0f} mm{outside} · X {target.x_mm} · Y {target.y_mm} · {target.speed_cm_s} cm/sn")
                    if minimum and maximum is not None:
                        limit = f"Alan: {minimum:g}-{maximum:g} mm · "
                    elif minimum:
                        limit = f"Alan: {minimum:g} mm ve üzeri · "
                    else:
                        limit = f"Alan: {maximum:g} mm · " if maximum is not None else ""
                    self.telemetry.config(text=limit + (" | ".join(readings) or "Hedef yok"))
            if self.last_frame is None or now - self.last_frame > 0.4:
                self.counter.update(now - self.started_at, [])
                self.telemetry.config(text=(
                    "Seri veri gelmiyor — hedef ve kalibrasyon henüz değerlendirilemiyor."
                    if not self.bytes_received else
                    "Bayt geliyor, geçerli LD2450 paketi yok — baud/veri biçimini kontrol et."
                    if not self.frames_received else
                    "Radar paketleri kesildi — yeni ölçüm bekleniyor."))
            self.link_status.config(text=self.link_text())
            self.count_label.config(text=str(self.counter.count) if phase == "active" else "0")
            # Hazırlık ve aktif deney için kullanıcıya farklı renk/yönerge göster.
            if phase == "prepare":
                remaining = math.ceil(self.clock.remaining(now))
                self.banner.config(text="SABİT DUR — Hazırlanıyor", fg="#996000")
                if remaining:
                    hint = f"Başlamadan önce: {remaining} sn"
                elif self.last_frame is None or now - self.last_frame > 0.4:
                    hint = "Radar paketi bekleniyor — COM bağlantısını kontrol et"
                else:
                    hint = {
                        "Hedef yok": "Radar seni görmüyor — antenin önünde dur",
                        "Oyun alaninda hedef yok": "Hedef alan dışında — mesafe aralığını kontrol et",
                        "Birden fazla hedef": "Birden fazla hedef var — alan içinde tek kişi kalsın",
                    }.get(self.counter.status, "Tek, sabit hedef bekleniyor…")
                self.timer.config(text=hint)
            else:
                if not getattr(self, "active_announced", False):
                    self.beep()
                    self.active_announced = True
                if self.counter.settings.trigger_onset:
                    ready = self.counter.ready
                    # Aktif tur, hedef kaybolduğunda hâlâ zıplayabilirmiş gibi görünmesin.
                    self.banner.config(text="OYUN HAZIR — Zıpla" if ready else "TAKİP BEKLİYOR — Sabit dur",
                                       fg="#06703d" if ready else "#996000")
                elif self.counter.settings.demo_mode:
                    ready = self.counter.ready
                    self.banner.config(text="DEMO HAZIR — Hareket bekleniyor" if ready else "DEMO BEKLİYOR — Sabit dur",
                                       fg="#06703d" if ready else "#996000")
                else:
                    self.banner.config(text="BAŞLA — Deneme sürüyor", fg="#06703d")
                self.timer.config(text="Sürekli oyun açık · Durdur ile biter" if getattr(self, "session_continuous", False)
                                  else f"Kalan süre: {math.ceil(self.clock.remaining(now))} sn")
                self.instruction.config(text="Oyun modunda istediğin zaman hareket et.\nTakip kesilirse sabit durarak yeniden kalibrasyonu bekle."
                                        if getattr(self, "session_continuous", False) else EXPERIMENTS[self.mode.get()][1])
            self.status.config(text=(f"{self.counter.status} · Y, dikey zıplama yüksekliği değildir."
                                     if self.last_frame is not None and now - self.last_frame <= 0.4 else
                                     "Geçerli seri akış bekleniyor; zıplamana gerek yok."))
            self.after_id = self.root.after(15, self.poll)
        except (OSError, ValueError) as exc:
            self.reported_error = str(exc)
            self.finish("error")
            self.status.config(text=f"Okuma hatası: {exc}")

    def link_text(self):
        return (f"{self.port} · {self.baud} 8N1 · RX {self.bytes_received} bayt · "
                f"Geçerli paket {self.frames_received}")

    def publish_game_event(self):
        # Yalnız sayılan aktif aday buraya gelir; her radar paketi zıplama isteği değildir.
        # UDP gönderimi oyunun olayı aldığı anlamına gelmez. Kayıt bu ayrımı korur.
        if self.game_publisher is None:
            return None
        try:
            event = self.game_publisher.send_jump()
        except OSError as exc:
            self.recorder.summary["game_bridge"]["error"] = str(exc)
            self.game_status.config(text=f"Oyun gönderimi durdu: {exc}. Radar kaydı sürüyor.")
            publisher = self.game_publisher
            self.game_publisher = None
            try:
                publisher.close()
            except OSError as close_error:
                self.recorder.summary["game_bridge"]["close_error"] = str(close_error)
            return None
        self.recorder.summary["game_bridge"]["events_sent"] += 1
        # Sayaç artıp oyun tepki vermediğinde gönderim aşaması hemen görülebilsin.
        # Bu yalnız send başarısıdır; Unity'den alındı onayı gelmez.
        sent = self.recorder.summary["game_bridge"]["events_sent"]
        self.game_status.config(text=f"Oyun: 127.0.0.1:{self.game_port} · Gönderilen: {sent} · UDP, alıcı onayı yok")
        return event

    def finish(self, reason):
        # Düğme, süre sonu, hata veya pencerenin kapanması bu ortak temizliği kullanır.
        # Sıfır seri baytı, radarda hedef yokmuş veya kullanıcı sabit durmamış gibi sunma.
        if reason == "no_baseline":
            if not self.bytes_received:
                reason = "no_serial_data"
            elif not self.frames_received:
                reason = "no_valid_frames"
            elif self.last_frame is None or time.monotonic() - self.last_frame > 0.4:
                reason = "serial_stalled"
        cleanup_errors = []
        if self.game_publisher is not None:
            publisher = self.game_publisher
            self.game_publisher = None
            try:
                publisher.close()
            except OSError as exc:
                cleanup_errors.append(f"Oyun portu kapatma: {exc}")
            self.game_status.config(text="Oyun gönderimi durdu")
        if self.after_id is not None:
            try:
                self.root.after_cancel(self.after_id)
            except tk.TclError as exc:
                cleanup_errors.append(str(exc))
            self.after_id = None
        if self.connection is not None:
            # Seri portu bırak; sonraki deney veya başka uygulama yeniden açabilsin.
            try:
                self.connection.close()
                if getattr(self.connection, "is_closed", True) is False:
                    self.closing_connection = self.connection
            except OSError as exc:
                cleanup_errors.append(f"Port kapatma: {exc}")
            finally:
                self.connection = None
        if self.clock.active_at is None:
            # Deney başlayamadıysa hazırlıktaki olası adayları sonuç diye gösterme.
            self.counter.count = 0
        self.clock.phase = reason
        self.active_announced = False
        if self.recorder is not None and self.recorder.summary["finish_reason"] == "in_progress":
            self.recorder.summary["serial_link"] = {
                "port": self.port, "baud": self.baud, "rx_bytes": self.bytes_received,
                "valid_frames": self.frames_received,
                "format": "8N1", "flow_control": "none",
            }
            self.recorder.summary["active_duration_s"] = (max(0.0, time.monotonic() - self.clock.active_at)
                                                          if self.clock.active_at is not None else 0.0)
            if self.reported_error:
                self.recorder.summary["error"] = self.reported_error
            try:
                # Bir kaydetme hatası olsa da düğmeleri tekrar kullanılabilir yap.
                self.recorder.finish(reason, self.counter.count, self.parser.discarded_bytes, len(self.parser.buffer))
            except OSError as exc:
                cleanup_errors.append(f"Kayıt tamamlanamadı: {exc}")
                self.saved.config(text="Kayıt hatası — dosyalar eksik olabilir.")
            else:
                self.save_button.config(state="normal")
                self.saved.config(text=f"Kayıt: {self.recorder.summary_path}")
        titles = {"done": "BİTTİ — DUR", "stopped": "DURDURULDU",
                  "no_baseline": "BAŞLAMADI — Sabit hedef bulunamadı",
                  "no_serial_data": "BAŞLAMADI — Seri veri gelmedi",
                  "no_valid_frames": "BAŞLAMADI — Geçerli paket yok",
                  "serial_stalled": "BAŞLAMADI — Veri akışı kesildi",
                  "error": "DENEME BAŞARISIZ"}
        self.banner.config(text=titles.get(reason, "DURDURULDU"), fg="#a52020")
        self.timer.config(text="Sayım durdu. Sonuç aşağıda sabit kalır.")
        link_errors = {"no_serial_data", "no_valid_frames", "serial_stalled"}
        if reason in link_errors:
            self.status.config(text=self.link_text())
        elif reason == "no_baseline":
            self.status.config(text=f"Son radar durumu: {self.counter.status}")
        elif self.recorder is not None:
            frames = self.recorder.summary["active_frames"]
            tracked = self.recorder.summary["single_target_active_frames"]
            self.status.config(text=f"Tek hedef görülen ölçüm: {tracked}/{frames}. Yalnızca aday sayımıdır.")
        if cleanup_errors:
            self.status.config(text=" | ".join(cleanup_errors))
        if reason in link_errors:
            self.instruction.config(text="Zıplama gerekmiyor. Önce seri akışı doğrula; --diagnose yalnız dinleyerek bağlantıyı kontrol eder.")
        elif reason == "no_baseline":
            self.instruction.config(text="Alan içinde tek kişi olsun. Üstteki mesafeye göre oyun alanını ayarla ve Başlat'a bas.")
        else:
            self.instruction.config(text="Artık zıplama. Gerçek zıplama sayını yazıp Sonucu kaydet düğmesine bas.")
        # Sonuç penceresi açık kalır ama yeni okumalar planlanmadığı için sayı donar.
        self.count_label.config(text=str(self.counter.count))
        self.start_button.config(state="normal")
        self.mode_box.config(state="readonly")
        self.range_box.config(state="normal")
        self.continuous_box.config(state="normal")
        self.demo_box.config(state="disabled" if self.instant_game else "normal")
        self.stop_button.config(state="disabled")
        if getattr(self, "closing_connection", None) is not None:
            self.check_serial_close()
        self.beep()

    def check_serial_close(self):
        # Eski işçi bitmeden yeni kayıt açıp COM erişim hatası üretme.
        pending = getattr(self, "closing_connection", None)
        if pending is None:
            return
        if pending.is_closed:
            self.closing_connection = None
            self.close_after_id = None
            self.start_button.config(state="normal")
            self.status.config(text=(f"Port kapatma hatası: {pending.close_error}"
                                     if pending.close_error else "Seri port kapandı; ölçüm kaydı korundu."))
            return
        self.start_button.config(state="disabled")
        self.status.config(text="Kayıt durdu; seri sürücünün kapanması bekleniyor. Uzarsa USB bağlantısını yenile.")
        if getattr(self, "close_after_id", None) is None:
            self.close_after_id = self.root.after(100, self.serial_close_tick)

    def serial_close_tick(self):
        self.close_after_id = None
        self.check_serial_close()

    def save_actual(self):
        # Kullanıcının saydığı gerçek adet ile radarın aday adedini ayrı kaydet.
        try:
            self.recorder.report_actual(int(self.actual.get()))
        except (ValueError, OSError) as exc:
            messagebox.showerror("Sonuç kaydedilemedi", str(exc), parent=self.root)
            return
        self.status.config(text=f"Gerçek sayı: {self.actual.get()} · Radar adayı: {self.counter.count} · Kaydedildi")

    def beep(self):
        self.root.bell()

    def close(self):
        # Sağ üstteki X'e basılması da portu ve varsa devam eden kaydı kapatır.
        try:
            if self.connection is not None:
                self.finish("window_closed")
        finally:
            if getattr(self, "close_after_id", None) is not None:
                self.root.after_cancel(self.close_after_id)
                self.close_after_id = None
            self.root.destroy()


def main(port="COM5", baud=256000, duration=20, output=Path("recordings/radar"), game_port=None, max_distance_mm=None, demo_game=False, standing_check=False, instant_game=False):
    # mainloop pencere olaylarını işler; RadarWindow yalnızca radar kullanır.
    root = tk.Tk()
    window = RadarWindow(root, port, baud, duration, output, game_port=game_port, max_distance_mm=max_distance_mm, demo_game=demo_game, instant_game=instant_game)
    if standing_check:
        # Bu açık CLI seçimi, fare/klavye kullanmadan sabit duruş kaydı başlatır.
        window.mode.set("Sabit duruş")
        root.after(300, window.start)
    root.mainloop()
    return 0
