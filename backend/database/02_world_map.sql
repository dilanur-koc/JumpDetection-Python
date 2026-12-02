-- 02: harita için kalıcı en iyi skor ve kamera kaynağı. Hesaplar korunur.
USE RadarPlatformGameDb;
GO
SET XACT_ABORT ON;
BEGIN TRANSACTION;
IF COL_LENGTH(N'dbo.UserProgress',N'BestScore') IS NULL
    ALTER TABLE dbo.UserProgress ADD BestScore INT NOT NULL CONSTRAINT DF_UserProgress_BestScore DEFAULT 0;
IF OBJECT_ID(N'dbo.CK_GameResults_InputSource',N'C') IS NOT NULL
    ALTER TABLE dbo.GameResults DROP CONSTRAINT CK_GameResults_InputSource;
ALTER TABLE dbo.GameResults WITH CHECK ADD CONSTRAINT CK_GameResults_InputSource
    CHECK(InputSource IN ('keyboard','simulator','radar','camera'));

IF COL_LENGTH(N'dbo.UserProgress',N'NewCourseBestScore') IS NULL
    ALTER TABLE dbo.UserProgress ADD NewCourseBestScore INT NOT NULL CONSTRAINT DF_UserProgress_NewCourseBestScore DEFAULT 0;
IF COL_LENGTH(N'dbo.GameResults',N'CourseVersion') IS NULL
    ALTER TABLE dbo.GameResults ADD CourseVersion INT NOT NULL CONSTRAINT DF_GameResults_CourseVersion DEFAULT 1;

COMMIT;
GO
-- Yalnız halen saklanan skorlar geri doldurulabilir; daha önce silinmiş sonuçlar uydurulmaz.
UPDATE p SET BestScore=CASE WHEN r.BestScore>p.BestScore THEN r.BestScore ELSE p.BestScore END
FROM dbo.UserProgress p
JOIN (SELECT UserId,LevelNumber,MAX(Score) BestScore FROM dbo.GameResults WHERE CourseVersion = 1 GROUP BY UserId,LevelNumber) r
  ON p.UserId=r.UserId AND p.LevelNumber=r.LevelNumber;
GO
CREATE OR ALTER PROCEDURE dbo.SaveGameResult
    @UserId INT,
    @LevelNumber INT,
    @Score INT,
    @DurationMs INT,
    @InputSource VARCHAR(16),
    @Completed BIT,
    @CourseVersion INT = 1
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    -- Prosedur kendi islem sinirini yonetir. API bunu ayri bir komut olarak cagirir.
    IF @@TRANCOUNT <> 0
        THROW 50000, N'SaveGameResult acik bir transaction icinden cagrilamaz.', 1;

    BEGIN TRY
        BEGIN TRANSACTION;

        DECLARE @AccountId INT;

        -- Ayni kullanici icin iki kayit ayni anda gelirse sira ile islenir.
        -- Kilit sonuc eklenmeden once alinir ve COMMIT'e kadar tutulur.
        SELECT @AccountId = Id
        FROM dbo.Users WITH (UPDLOCK, HOLDLOCK)
        WHERE Id = @UserId;

        IF @AccountId IS NULL
            THROW 50001, N'Kullanici bulunamadi.', 1;

        INSERT INTO dbo.GameResults
            (UserId, LevelNumber, Score, DurationMs, InputSource, Completed, CourseVersion)
        VALUES
            (@UserId, @LevelNumber, @Score, @DurationMs, @InputSource, @Completed, @CourseVersion);

        DECLARE @ResultId BIGINT = CONVERT(BIGINT, SCOPE_IDENTITY());

        -- Kullanicinin en yeni 5 sonucu saklanir. Tarih ayniysa buyuk Id daha yenidir.
        ;WITH OrderedResults AS
        (
            SELECT Id,
                ROW_NUMBER() OVER (ORDER BY CreatedAtUtc DESC, Id DESC) AS Position
            FROM dbo.GameResults
            WHERE UserId = @UserId
        )
        DELETE FROM OrderedResults WHERE Position > 5;

        -- Daha once tamamlanan bolum, sonraki basarisiz denemeyle kilitlenmez.
        UPDATE dbo.UserProgress
        SET IsCompleted = CASE WHEN @Completed = 1 THEN 1 ELSE IsCompleted END,
            -- Eski skor alanı yeni parkur tarafından değiştirilmez.
            BestScore = CASE WHEN @CourseVersion = 1 AND @Score > BestScore THEN @Score ELSE BestScore END,
            NewCourseBestScore = CASE WHEN @CourseVersion = 2 AND @Score > NewCourseBestScore THEN @Score ELSE NewCourseBestScore END,
            UpdatedAtUtc = SYSUTCDATETIME()
        WHERE UserId = @UserId AND LevelNumber = @LevelNumber;

        IF @@ROWCOUNT = 0
        BEGIN
            INSERT INTO dbo.UserProgress (UserId, LevelNumber, IsCompleted, BestScore, NewCourseBestScore)
            VALUES (@UserId, @LevelNumber, @Completed,
                CASE WHEN @CourseVersion = 1 THEN @Score ELSE 0 END,
                CASE WHEN @CourseVersion = 2 THEN @Score ELSE 0 END);
        END;

        COMMIT TRANSACTION;
        SELECT @ResultId AS ResultId;
    END TRY
    BEGIN CATCH
        IF XACT_STATE() <> 0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH;
END;
GO
