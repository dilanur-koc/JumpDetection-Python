"""Sayaç sınır durumları; gerçek zıplama doğruluğu ölçülmez."""
import unittest

from radar.counter import CounterSettings, ExperimentalCounter
from radar.protocol import Target


def target(x=0, speed=0, slot=1, y=1000):
    return Target(slot, True, x, y, speed, 320)


class RadarStateGuardTests(unittest.TestCase):
    def calibrated(self, settings=None):
        counter = ExperimentalCounter(settings)
        for i in range(12):
            counter.update(i / 10, [target()])
        self.assertTrue(counter.ready)
        return counter

    def test_slow_drift_cannot_supply_displacement_for_a_later_small_bout(self):
        for settings in (CounterSettings(), CounterSettings.for_demo()):
            with self.subTest(demo=settings.demo_mode):
                counter = self.calibrated(settings)
                # Hazır beklerken küçük adımlarla uzaklaşılan eski konum, yeni
                # hareketin yer değiştirmesi olarak kullanılamaz.
                for i in range(1, 16):
                    self.assertFalse(counter.update(1.1 + i / 10, [target(i * 10, 8)]))
                for now, x, speed in ((2.7, 152, 16), (2.8, 155, 16),
                                       (2.9, 155, 0), (3.02, 155, 0),
                                       (3.2, 155, 0), (3.32, 155, 0)):
                    self.assertFalse(counter.update(now, [target(x, speed)]))
                self.assertEqual(counter.count, 0)
                # Gerçekten yeterli düzlemsel hareketi tamamen susturan bir
                # düzeltme de kabul edilmez; aynı eşiklerle bir sonraki aday sayılır.
                for now, x, speed in ((3.4, 200, 16), (3.5, 210, 24),
                                       (3.6, 205, 0), (3.72, 205, 0)):
                    counter.update(now, [target(x, speed)])
                self.assertEqual(counter.count, 1)

    def test_normal_cooldown_requires_two_new_quiet_samples(self):
        counter = self.calibrated()
        for now, x, speed in ((1.2, 80, 16), (1.3, 100, 24),
                               (1.4, 90, 0), (1.52, 90, 0)):
            counter.update(now, [target(x, speed)])
        self.assertEqual(counter.count, 1)
        counter.update(1.8, [target(90)])
        self.assertFalse(counter.ready)
        counter.update(1.92, [target(90)])
        self.assertTrue(counter.ready)
        self.assertEqual(counter.count, 1)

    def test_same_timestamp_still_validates_each_frames_tracking(self):
        cases = (
            ([], "Hedef yok"),
            ([target(), target(10, slot=2)], "Birden fazla hedef"),
            ([target(100, slot=2)], "Hedef yuvasi degisti"),
            ([target(1500)], "Konum sicramasi"),
            ([target(y=3000)], "Oyun alaninda hedef yok"),
            ([target(float("nan"))], "Gecersiz hedef verisi"),
        )
        for bad_targets, status in cases:
            with self.subTest(status=status):
                counter = self.calibrated(CounterSettings(max_distance_mm=2500))
                counter.update(1.2, [target(80, 24)])
                self.assertFalse(counter.update(1.2, bad_targets))
                self.assertIn(status, counter.status)
                for now, x, speed in ((1.3, 100, 24), (1.4, 90, 0), (1.52, 90, 0)):
                    self.assertFalse(counter.update(now, [target(x, speed)]))
                self.assertEqual(counter.count, 0)
                # Güvenlik iptali sayacı kalıcı olarak kilitlememeli: tam, taze
                # kalibrasyondan sonraki bağımsız hareket yeniden sayılabilir.
                for i in range(16, 29):
                    counter.update(i / 10, [target(90)])
                self.assertTrue(counter.ready)
                for now, x, speed in ((3.0, 180, 16), (3.1, 190, 24),
                                       (3.2, 185, 0), (3.32, 185, 0)):
                    counter.update(now, [target(x, speed)])
                self.assertEqual(counter.count, 1)

    def test_recalibration_reason_is_visible_on_the_triggering_frame(self):
        cases = ((.5, target(), "Zaman geri gitti"),
                 (2.0, target(), "Veri araligi"),
                 (1.2, target(slot=2), "Hedef yuvasi degisti"),
                 (1.2, target(1200), "Konum sicramasi"))
        for now, sample, reason in cases:
            with self.subTest(reason=reason):
                counter = self.calibrated()
                self.assertFalse(counter.update(now, [sample]))
                self.assertFalse(counter.ready)
                self.assertIn(reason, counter.status)
                counter.update(now + .1, [sample])
                self.assertEqual(counter.status, "Kalibrasyon: sabit durun")


if __name__ == "__main__":
    unittest.main()
