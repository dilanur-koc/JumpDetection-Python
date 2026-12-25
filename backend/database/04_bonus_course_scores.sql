-- 04: sürüm 3 yol+bonus puanları; önceki skor ve ilerleme alanlarına dokunmaz.
-- SQLCMD ile -b kullanın. Bütün şema/prosedür değişikliği tek transaction içindedir.
USE RadarPlatformGameDb;
GO
SET XACT_ABORT ON;
BEGIN TRANSACTION;
SELECT UserId,LevelNumber,IsCompleted,BestScore,NewCourseBestScore,UpdatedAtUtc
INTO #BeforeBonusMigration FROM dbo.UserProgress WITH(UPDLOCK,HOLDLOCK);
IF COL_LENGTH(N'dbo.UserProgress',N'BonusCourseBestScore') IS NULL
    EXEC(N'ALTER TABLE dbo.UserProgress ADD BonusCourseBestScore INT NOT NULL CONSTRAINT DF_UserProgress_BonusCourseBestScore DEFAULT 0;');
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

    IF @CourseVersion NOT BETWEEN 1 AND 3 THROW 50002, N'Gecersiz parkur surumu.', 1;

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
            BonusCourseBestScore = CASE WHEN @CourseVersion = 3 AND @Score > BonusCourseBestScore THEN @Score ELSE BonusCourseBestScore END,
            UpdatedAtUtc = SYSUTCDATETIME()
        WHERE UserId = @UserId AND LevelNumber = @LevelNumber;

        IF @@ROWCOUNT = 0
        BEGIN
            INSERT INTO dbo.UserProgress (UserId, LevelNumber, IsCompleted, BestScore, NewCourseBestScore, BonusCourseBestScore)
            VALUES (@UserId, @LevelNumber, @Completed,
                CASE WHEN @CourseVersion = 1 THEN @Score ELSE 0 END,
                CASE WHEN @CourseVersion = 2 THEN @Score ELSE 0 END,
                CASE WHEN @CourseVersion = 3 THEN @Score ELSE 0 END);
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
-- İki eski puan alanı ve bölüm ilerlemesi birebir aynı kalmalıdır.
IF EXISTS(SELECT * FROM #BeforeBonusMigration EXCEPT
    SELECT UserId,LevelNumber,IsCompleted,BestScore,NewCourseBestScore,UpdatedAtUtc FROM dbo.UserProgress)
 OR EXISTS(SELECT UserId,LevelNumber,IsCompleted,BestScore,NewCourseBestScore,UpdatedAtUtc FROM dbo.UserProgress
    EXCEPT SELECT * FROM #BeforeBonusMigration)
BEGIN
    ROLLBACK TRANSACTION;
    THROW 50003, N'Eski skor/ilerleme koruma kontrolu basarisiz.', 1;
END;
COMMIT TRANSACTION;
DROP TABLE #BeforeBonusMigration;
PRINT 'Bonus course schema ready; previous scores and progress preserved.';
GO
