"""python -m radar --port COM5 --seconds 30 --label normal-jump"""

import argparse
import csv
from datetime import datetime, timezone
import json
from pathlib import Path
import time

from .protocol import FrameParser, decode_frame


def positive(value):
    # Komut satırındaki süreyi doğrular; sıfır, negatif ve sonsuz süreyi reddeder.
    number = float(value)
    if not 0 < number < float("inf"):
        raise argparse.ArgumentTypeError("Sure pozitif ve sonlu olmali")
    return number


def udp_port(value):
    number = int(value)
    if not 1 <= number <= 65535:
        raise argparse.ArgumentTypeError("Oyun portu 1-65535 arasinda olmali")
    return number


def live_chunks(port, baud, seconds):
    # PySerial yalnızca canlı okumada yüklenir; kayıt tekrarı donanım istemez.
    try:
        import serial
    except ImportError as exc:
        raise RuntimeError("PySerial gerekli: requirements-radar.txt dosyasina bakin") from exc
    # 8N1: 8 veri biti, eşlik biti yok, 1 dur biti; baud aktarım hızıdır.
    # Kısa okuma zaman aşımı, veri gelmese de süre kontrolüne dönmemizi sağlar.
    connection = serial.Serial(port=None, baudrate=baud, timeout=0.25,
                               bytesize=8, parity="N", stopbits=1,
                               xonxoff=False, rtscts=False, dsrdtr=False)
    connection.port = port
    # Kontrol hatlarını kapalı tutarız; bu okuyucu radara ayar komutu göndermez.
    connection.dtr = False
    connection.rts = False
    try:
        connection.open()
        # Monoton saat geçen süre içindir; bilgisayar saati değişse de geriye gitmez.
        # UTC ise kaydın gerçek dünyada ne zaman alındığını belirtir.
        start = time.monotonic()
        while time.monotonic() - start < seconds:
            # Bir okuma parçası tek paket değildir: paketi bölebilir veya birkaçını içerebilir.
            # Baytları olduğu gibi döndürürüz; paket sınırlarını FrameParser bulur.
            chunk = connection.read(min(max(connection.in_waiting, 1), 4096))
            if chunk:
                yield {"elapsed_s": time.monotonic() - start,
                       "utc": datetime.now(timezone.utc).isoformat(),
                       "hex": chunk.hex()}
    finally:
        # Normal bitişte ve hata durumunda seri portu serbest bırakırız.
        connection.close()


def replay_chunks(path):
    # Önceki ham JSONL kaydı aynı çözümleme yoluna verilir; radara erişilmez.
    # Orijinal zamanlar korunur, ancak burada gerçek zamanlı bekleme yapılmaz.
    with path.open(encoding="utf-8") as stream:
        for line in stream:
            yield json.loads(line)


def diagnose_connection(port, seconds=2.0):
    """Desteklenen hızlarda yalnızca dinle; radara komut/ayar gönderme."""
    results = []
    for baud in (256000, 9600, 19200, 38400, 57600, 115200, 230400, 460800):
        parser = FrameParser()
        row = {"baud": baud, "rx_bytes": 0, "valid_frames": 0, "sample_hex": ""}
        source = live_chunks(port, baud, seconds)
        try:
            for record in source:
                data = bytes.fromhex(record["hex"])
                row["rx_bytes"] += len(data)
                row["sample_hex"] = (row["sample_hex"] + data.hex())[:64]
                row["valid_frames"] += len(parser.feed(data))
        except (OSError, ValueError, RuntimeError) as exc:
            row["error"] = str(exc)
        finally:
            source.close()
        row["discarded_bytes"] = parser.discarded_bytes
        row["trailing_bytes"] = len(parser.buffer)
        results.append(row)
        print(f"{port} | {baud} 8N1 | RX {row['rx_bytes']} bayt | "
              f"Gecerli paket {row['valid_frames']}" +
              (f" | Hata: {row['error']}" if "error" in row else ""), flush=True)
        # Kullanımdaki veya açılamayan bir portu sekiz kez tekrar açmaya çalışma.
        if row.get("error") or row["valid_frames"]:
            break
    status = ("port_error" if any("error" in row for row in results) else
              "valid_frames" if any(row["valid_frames"] for row in results) else
              "bytes_without_frames" if any(row["rx_bytes"] for row in results) else
              "no_serial_data")
    return {"port": port, "mode": "passive_serial_scan", "seconds_per_baud": seconds,
            "commands_sent": 0, "status": status, "results": results}


def main(argv=None):
    # Kullanıcı portu, kayıt süresini, deney etiketini ve çıktı klasörünü seçer.
    parser = argparse.ArgumentParser(description="LD2450 konum/hiz izleme ve kayit (ziplama karari vermez)")
    parser.add_argument("--port", default="COM5")
    parser.add_argument("--baud", type=int, default=256000)
    parser.add_argument("--seconds", type=positive, default=30)
    parser.add_argument("--label", default="unlabelled")
    parser.add_argument("--output", type=Path, default=Path("recordings/radar"))
    parser.add_argument("--replay", type=Path, help="Ham JSONL kaydini donanimsiz yeniden cozumle")
    parser.add_argument("--counter-window", action="store_true", help="Deneysel aday sayaci ve sureli deney penceresi")
    parser.add_argument("--game-events", action="store_true", help="Aktif deneydeki adaylari yerel Unity prototipine gonder")
    parser.add_argument("--game-port", type=udp_port, default=5065, help="Yerel oyun UDP portu (varsayilan: 5065)")
    parser.add_argument("--max-distance-mm", type=positive, help="Oyun alani yaricapi; demosuz varsayilan sinirsiz")
    parser.add_argument("--demo-game", action="store_true", help="Acikca secilen kolay radar hareket tetikleme; ziplama siniflandiricisi degildir")
    parser.add_argument("--instant-game", action="store_true", help="Normal esiklerle hareket baslangicinda oyun olayi; sabit bekleme yok")
    parser.add_argument("--diagnose", action="store_true", help="8 desteklenen hizda 2'ser saniye yalniz dinle; ayar/komut gondermez")
    parser.add_argument("--standing-check", action="store_true", help="Sayac penceresinde sabit durus kontrolunu kendiliginden baslat; oyun olayi gondermez")
    args = parser.parse_args(argv)
    if args.diagnose:
        if args.counter_window or args.replay or args.game_events or args.demo_game or args.instant_game or args.standing_check or args.max_distance_mm is not None:
            parser.error("--diagnose yalniz seri baglanti kontroludur; pencere/oyun/kayit-tekrari secenekleriyle birlesmez")
        report = diagnose_connection(args.port)
        args.output.mkdir(parents=True, exist_ok=True)
        path = args.output / (datetime.now().strftime("%Y%m%d_%H%M%S_%f") + "_connection.json")
        path.write_text(json.dumps(report, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
        print(f"Tani: {report['status']} | Rapor: {path}")
        return 0 if report["status"] == "valid_frames" else 1 if report["status"] == "port_error" else 2
    if args.standing_check and (not args.counter_window or args.game_events or args.demo_game):
        parser.error("--standing-check icin --counter-window gerekli; oyun gonderimi/demo kapali olmali")
    if args.demo_game and not (args.counter_window and args.game_events):
        parser.error("--demo-game icin --counter-window ve --game-events gerekli")
    if args.instant_game and (not (args.counter_window and args.game_events) or args.demo_game or args.standing_check):
        parser.error("--instant-game icin --counter-window --game-events gerekli; demo/sabit durus ile birlesmez")
    if args.max_distance_mm is not None and not args.counter_window:
        parser.error("--max-distance-mm yalnizca --counter-window ile kullanilabilir")
    if args.game_events and not args.counter_window:
        parser.error("--game-events yalnizca --counter-window ile kullanilabilir")
    if args.counter_window:
        # İsteğe bağlı pencere, yalnız radar kullanan süreli sayaç denemesini açar.
        # Tk arayüzünü bu dalda yüklemek, normal terminal kullanımını bağımsız tutar.
        if args.replay:
            parser.error("Pencere canli deney icindir; --replay ile birlikte kullanilamaz")
        from .window import main as window_main
        options = {}
        if args.game_events:
            options["game_port"] = args.game_port
        if args.demo_game:
            options["demo_game"] = True
        if args.instant_game:
            options["instant_game"] = True
        if args.max_distance_mm is not None:
            options["max_distance_mm"] = args.max_distance_mm
        if args.standing_check:
            options["standing_check"] = True
        return window_main(args.port, args.baud, args.seconds, args.output, **options)
    args.output.mkdir(parents=True, exist_ok=True)
    stamp = datetime.now().strftime("%Y%m%d_%H%M%S_%f")
    # Ham JSONL özgün baytları, CSV ise çözümlenmiş ölçümleri saklar.
    # Böylece çözümleme değişse bile eski ham veriyi yeniden inceleyebiliriz.
    csv_path = args.output / (stamp + ".csv")
    raw_path = args.output / (stamp + ".jsonl")
    frame_parser = FrameParser()
    count = 0
    received = 0
    last_display = -1.0
    print(f"Etiket: {args.label} | {args.replay or args.port} | Sure: {args.seconds}s", flush=True)
    print("X/Y: radar duzleminde mm; hiz: cm/s. Y ziplama yuksekligi degildir.", flush=True)
    print(f"CSV: {csv_path}\nHam kayit: {raw_path}", flush=True)
    source = replay_chunks(args.replay) if args.replay else live_chunks(args.port, args.baud, args.seconds)
    try:
        with csv_path.open("x", newline="", encoding="utf-8") as csv_file, raw_path.open("x", encoding="utf-8") as raw_file:
            writer = csv.writer(csv_file)
            writer.writerow(["utc", "elapsed_s", "label", "frame", "slot", "present", "x_mm", "y_mm", "speed_cm_s", "resolution_mm"])
            for record in source:
                received += len(bytes.fromhex(record["hex"]))
                raw_file.write(json.dumps({**record, "label": args.label, "port": args.port, "baud": args.baud}) + "\n")
                # Çerçevenin zamanı son parçasının bilgisayarda okunma zamanıdır.
                # CSV boş yuvaları da yazar; hedef kaybolması kayıtta görünür kalır.
                for frame in frame_parser.feed(bytes.fromhex(record["hex"])):
                    count += 1
                    targets = decode_frame(frame)
                    for t in targets:
                        writer.writerow([record["utc"], record["elapsed_s"], args.label, count,
                                         t.slot, int(t.present), t.x_mm, t.y_mm, t.speed_cm_s, t.resolution_mm])
                    # Ekranı yarım saniyede bir yenileriz; kayıt tüm paketleri içerir.
                    if record["elapsed_s"] - last_display >= 0.5:
                        active = [f"#{t.slot} X={t.x_mm} Y={t.y_mm} hiz={t.speed_cm_s}" for t in targets if t.present]
                        print(f"{record['elapsed_s']:6.1f}s | " + (" | ".join(active) or "Hedef yok"), flush=True)
                        last_display = record["elapsed_s"]
    # Ctrl+C ölçümü bitirir; port/dosya hataları başarısız çıkış koduyla bildirilir.
    except KeyboardInterrupt:
        print("\nOlcum durduruldu; alinan kayitlar korundu.")
    except (OSError, ValueError, RuntimeError) as exc:
        print(f"Radar okunamadi: {exc}")
        return 1
    finally:
        source.close()
    print(f"Alinan bayt: {received} | Paket: {count} | Atilan bayt: {frame_parser.discarded_bytes} | Eksik kalan bayt: {len(frame_parser.buffer)}")
    if not count:
        # Portun açılması tek başına başarı değildir; geçerli paket de alınmalıdır.
        print("Seri veri gelmedi; hedef ve kalibrasyon degerlendirilemez." if not received else
              "Bayt geldi fakat gecerli LD2450 paketi yok; baud ve veri bicimini kontrol edin.")
        return 2
    return 0


if __name__ == "__main__":
    # Modülü içe aktarmak ölçümü başlatmaz; yalnız doğrudan çalıştırmada başlar.
    raise SystemExit(main())
