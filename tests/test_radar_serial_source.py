"""Takılan seri açma/okuma/kapatmanın arayüzü bekletmediğini sınar."""
import threading
import time
import unittest

from radar.serial_source import ThreadedSerialSource


class SerialSourceTests(unittest.TestCase):
    def test_blocked_open_and_close_do_not_block_controller(self):
        open_entered, release_open = threading.Event(), threading.Event()
        close_entered, release_close = threading.Event(), threading.Event()
        calls = []
        class Fake:
            in_waiting = 0
            def open(self):
                calls.append(threading.get_ident())
                open_entered.set()
                release_open.wait(3)
            def read(self, size): return b''
            def close(self):
                calls.append(threading.get_ident())
                close_entered.set()
                release_close.wait(3)
        source = ThreadedSerialSource(port='TEST-blocked', serial_factory=lambda **kw: Fake())
        try:
            source.open()
            self.assertTrue(open_entered.wait(1))
            self.assertEqual(source.in_waiting, 0)
            self.assertEqual(source.read(1), b'')
            source.close()
            self.assertFalse(source.is_closed)
            release_open.set()
            self.assertTrue(close_entered.wait(1))
            self.assertFalse(source.is_closed)
            # Eski kapatma takılıyken yeni bağlantı açma, çağıran da beklemesin.
            other = ThreadedSerialSource(port='TEST-blocked', serial_factory=lambda **kw: Fake())
            with self.assertRaises(OSError): other.open()
            self.assertTrue(all(t != threading.get_ident() for t in calls))
        finally:
            release_open.set()
            release_close.set()
            source.close()
            self.assertTrue(source._closed.wait(1))

    def test_data_is_drained_before_read_error_with_receive_timestamp(self):
        class Fake:
            in_waiting = 3
            reads = 0
            def open(self): pass
            def read(self, size):
                self.reads += 1
                if self.reads == 1: return b'abc'
                raise OSError('USB disconnected')
            def close(self): pass
        source = ThreadedSerialSource(port='TEST-data', serial_factory=lambda **kw: Fake())
        before = time.monotonic()
        source.open()
        try:
            self.assertTrue(source._closed.wait(1))
            self.assertEqual(source.in_waiting, 3)
            self.assertEqual(source.read(2), b'ab')
            stamp = source.received_at
            self.assertGreaterEqual(stamp, before)
            self.assertEqual(source.read(1), b'c')
            self.assertEqual(source.received_at, stamp)
            with self.assertRaisesRegex(OSError, 'USB disconnected'):
                _ = source.in_waiting
        finally:
            source.close()

    def test_blocked_read_keeps_stop_nonblocking_and_port_reserved(self):
        entered, release = threading.Event(), threading.Event()
        class Fake:
            in_waiting = 1
            def open(self): pass
            def read(self, size):
                entered.set()
                release.wait(3)
                return b'x'
            def close(self): pass
        source = ThreadedSerialSource(port='TEST-read', serial_factory=lambda **kw: Fake())
        source.open()
        try:
            self.assertTrue(entered.wait(1))
            source.close()
            self.assertFalse(source.is_closed)
            self.assertEqual(source.read(1), b'')
        finally:
            release.set()
            self.assertTrue(source._closed.wait(1))
        self.assertEqual(source.in_waiting, 0)
