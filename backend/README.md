# RadarPlatformGame API

Oyunun kullanıcı/sonuç hizmeti `RadarPlatformGame.Api` projesidir (.NET 10).

```powershell
Set-Location 'C:\Users\Dila\Documents\JumpDetectionTest\backend\RadarPlatformGame.Api'
dotnet run --launch-profile http
```

Adres: `http://localhost:5269`. SQL bağlantı kontrolü: `http://localhost:5269/api/health`.
Geliştirme sırasında bu terminal açık kalır; kapatmak API'yi durdurur.

İlk kurulumda SQL Server üzerinde `database/01_create_database.sql` dosyasının tamamını
SSMS'te çalıştırın. Mevcut yerel veritabanı için yeniden oluşturma gerekmez.
Mevcut kurulumda `database/02_world_map.sql` bir kez çalıştırılır (tekrarı güvenlidir):
`UserProgress.BestScore` ve kamera kaynak desteğini ekler; hesapları ve sonuçları silmez.
En iyi skor ilerleme kaydında korunur; son beş sonuç sınırından etkilenmez.
Geçmişte temizlenmiş skorlar geri getirilemez; geçiş yalnız halen saklanan sonuçları geri doldurur.
Kombinasyon düzeni için mevcut kurulumda ardından `database/03_combo_course_scores.sql` uygulanır.
`BestScore` eski skor olarak korunur; yeni `NewCourseBestScore` ayrı tutulur.
Yeni istemci `courseVersion: 2` gönderir. Eski sonuçlar sürüm 1 olarak kalır;
son beş sonuç kuralı ve tamamlanmış bölüm ilerlemesi korunur.
Bonuslu puanlama için ardından `database/04_bonus_course_scores.sql` uygulanır.
Yeni istemci `courseVersion: 3` gönderir; `BonusCourseBestScore` yalnız bu sürümü tutar.
İlerleme yanıtında `bonusBestScore` sürüm 3, `bestScore` sürüm 2, `legacyBestScore`
sürüm 1'dir. Eski istemcilerin alan anlamları korunur; bölüm kilitleri sürümler arasında
korunur. Geçiş, önceki iki puan ve ilerleme alanlarını transaction içinde karşılaştırır.
SQLCMD ile `-b` seçeneğini kullanın; eski geçişleri güncel geçişin ardından çalıştırmayın.
`appsettings.json`, Windows kimlik doğrulamasıyla `localhost/RadarPlatformGameDb` kullanır.
Başka sunucu için `ConnectionStrings__GameDatabase` ortam değişkeniyle geçersiz kılınabilir.
Gerçek bağlantı şifrelerini kaynak dosyalarına yazmayın.

Derleme (SQL'in açık olması gerekmez):

```powershell
dotnet build .\RadarPlatformGame.Api\RadarPlatformGame.Api.csproj
```

Uçlar ve veri akışı: [5 Kasım çalışma özeti](../docs/2026-11-05-progress.md).
HTTP örnekleri: [RadarPlatformGame.Api.http](RadarPlatformGame.Api/RadarPlatformGame.Api.http).
Örnek kullanıcı/şifre ve token alanları yer tutucudur; gerçek değerler commit edilmez.
