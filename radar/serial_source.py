"""Windows seri sürücüsünü Tk arayüzünden ayıran sınırlı veri kuyruğu."""

from collections import deque
from threading import Event, Lock, Thread
import time


class ThreadedSerialSource:
    # Kilitlenen bir sürücü kapanmadan aynı süreçte ikinci kez açılmasın.
    _owners = {}
    _owners_lock = Lock()
    MAX_BUFFER_BYTES = 256 * 1024

    def __init__(self, *, port=None, serial_factory=None, **options):
        self.port = port
        self.dtr = False
        self.rts = False
        self.received_at = None
        self.close_error = None
        self._options = options
        self._factory = serial_factory
        self._stop = Event()
        self._closed = Event()
        self._closed.set()
        self._lock = Lock()
        self._chunks = deque()
        self._buffered = 0
        self._error = None
        self._thread = None

    @property
    def is_closed(self):
        return self._closed.is_set()

    def open(self):
        if not self.port:
            raise ValueError("Seri port seçilmedi")
        if self._thread is not None:
            raise OSError("Seri okuyucu zaten başlatıldı")
        with self._owners_lock:
            if self.port in self._owners:
                raise OSError(f"{self.port} önceki bağlantının kapanmasını bekliyor")
            self._owners[self.port] = self
        self._closed.clear()
        self._thread = Thread(target=self._run, name=f"radar-{self.port}", daemon=True)
        try:
            self._thread.start()
        except Exception:
            self._release_port()
            raise

    def _release_port(self):
        with self._owners_lock:
            if self._owners.get(self.port) is self:
                del self._owners[self.port]
        self._closed.set()

    def _set_error(self, exc):
        with self._lock:
            if self._error is None:
                self._error = OSError(str(exc))

    def _run(self):
        connection = None
        try:
            factory = self._factory
            if factory is None:
                import serial
                factory = serial.Serial
            # Oluşturma, açma, tampon sorgusu, okuma ve kapatma yalnız bu işçide.
            connection = factory(port=None, **self._options)
            connection.port, connection.dtr, connection.rts = self.port, self.dtr, self.rts
            connection.open()
            while not self._stop.is_set():
                waiting = connection.in_waiting
                data = connection.read(min(max(waiting, 1), 4096))
                received_at = time.monotonic()
                if data and not self._stop.is_set():
                    with self._lock:
                        if self._buffered + len(data) > self.MAX_BUFFER_BYTES:
                            # Veri kaybını sessizce atlama; denemeyi hatayla durdur.
                            raise OSError("Seri veri kuyruğu doldu; ölçüm durduruldu")
                        self._chunks.append((received_at, bytes(data)))
                        self._buffered += len(data)
                self._stop.wait(0.01)
        except Exception as exc:
            self._set_error(exc)
        finally:
            try:
                if connection is not None:
                    connection.close()
            except Exception as exc:
                self.close_error = str(exc)
                self._set_error(exc)
            finally:
                self._release_port()

    @property
    def in_waiting(self):
        # Arayüz Windows sürücüsüne hiç çağrı yapmaz; sadece belleğe bakar.
        with self._lock:
            if self._chunks:
                return len(self._chunks[0][1])
            if self._error is not None:
                raise self._error
            return 0

    def read(self, size):
        with self._lock:
            if not self._chunks:
                if self._error is not None:
                    raise self._error
                return b""
            stamp, data = self._chunks.popleft()
            result, rest = data[:size], data[size:]
            if rest:
                self._chunks.appendleft((stamp, rest))
            self._buffered -= len(result)
            self.received_at = stamp
            return result

    def close(self):
        # join/serial.close burada yapılmaz: sürücü beklese de Durdur döner.
        self._stop.set()
