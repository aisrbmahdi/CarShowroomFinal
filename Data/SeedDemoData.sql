/*
  Demo seed for CarShowroomDB1 — all business tables.
  Safe to re-run only when Cars is empty (guard at top).
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;

IF EXISTS (SELECT 1 FROM Cars)
BEGIN
    PRINT 'Seed skipped: Cars already has data.';
    RETURN;
END

BEGIN TRANSACTION;

DECLARE @now DATETIME2 = SYSDATETIME();
DECLARE @adminId NVARCHAR(450) = (SELECT TOP 1 Id FROM AspNetUsers ORDER BY UserName);

------------------------------------------------------------
-- Agents (20)
------------------------------------------------------------
INSERT INTO Agents (Name, CreateAt, UpdateAt) VALUES
(N'علی رضایی', DATEADD(DAY,-180,@now), DATEADD(DAY,-20,@now)),
(N'محمد کریمی', DATEADD(DAY,-170,@now), DATEADD(DAY,-19,@now)),
(N'حسین موسوی', DATEADD(DAY,-160,@now), DATEADD(DAY,-18,@now)),
(N'رضا احمدی', DATEADD(DAY,-150,@now), DATEADD(DAY,-17,@now)),
(N'امیر حسینی', DATEADD(DAY,-140,@now), DATEADD(DAY,-16,@now)),
(N'سعید محمدی', DATEADD(DAY,-130,@now), DATEADD(DAY,-15,@now)),
(N'مهدی جعفری', DATEADD(DAY,-120,@now), DATEADD(DAY,-14,@now)),
(N'پویا نوری', DATEADD(DAY,-110,@now), DATEADD(DAY,-13,@now)),
(N'فرهاد اکبری', DATEADD(DAY,-100,@now), DATEADD(DAY,-12,@now)),
(N'کامران صادقی', DATEADD(DAY,-90,@now), DATEADD(DAY,-11,@now)),
(N'بهرام قاسمی', DATEADD(DAY,-80,@now), DATEADD(DAY,-10,@now)),
(N'نیما شریفی', DATEADD(DAY,-70,@now), DATEADD(DAY,-9,@now)),
(N'هادی مرادی', DATEADD(DAY,-60,@now), DATEADD(DAY,-8,@now)),
(N'یوسف کاظمی', DATEADD(DAY,-50,@now), DATEADD(DAY,-7,@now)),
(N'بابک نجفی', DATEADD(DAY,-40,@now), DATEADD(DAY,-6,@now)),
(N'داریوش حیدری', DATEADD(DAY,-35,@now), DATEADD(DAY,-5,@now)),
(N'مجید رحیمی', DATEADD(DAY,-30,@now), DATEADD(DAY,-4,@now)),
(N'شاهین طاهری', DATEADD(DAY,-25,@now), DATEADD(DAY,-3,@now)),
(N'احسان غفاری', DATEADD(DAY,-20,@now), DATEADD(DAY,-2,@now)),
(N'آرش سلیمانی', DATEADD(DAY,-15,@now), DATEADD(DAY,-1,@now));

------------------------------------------------------------
-- Business plan
------------------------------------------------------------
UPDATE BusinessPlanSettings
SET ParkingCapacity = 120,
    TargetEntries = 80,
    TargetExits = 70,
    TargetDocuments = 90,
    PersianYear = 1404,
    PersianMonth = 8,
    UpdatedAt = @now
WHERE Id = 1;

------------------------------------------------------------
-- Customers (120)
------------------------------------------------------------
DECLARE @i INT = 1;
DECLARE @fn NVARCHAR(50), @ln NVARCHAR(50), @city NVARCHAR(200);
DECLARE @isSeller BIT;

WHILE @i <= 120
BEGIN
    SET @fn = CHOOSE(((@i - 1) % 15) + 1,
        N'علی', N'محمد', N'حسین', N'رضا', N'امیر',
        N'فاطمه', N'زهرا', N'مریم', N'سارا', N'نرگس',
        N'پارسا', N'آرین', N'کیان', N'نیما', N'پویا');
    SET @ln = CHOOSE(((@i * 3) % 15) + 1,
        N'رضایی', N'محمدی', N'حسینی', N'کریمی', N'موسوی',
        N'احمدی', N'جعفری', N'نوری', N'اکبری', N'صادقی',
        N'قاسمی', N'شریفی', N'مرادی', N'کاظمی', N'نجفی');
    SET @city = CHOOSE(((@i - 1) % 10) + 1,
        N'تهران، خیابان ولیعصر', N'تهران، جردن', N'کرج، مهرشهر', N'اصفهان، چهارباغ',
        N'شیراز، بلوار زند', N'مشهد، وکیل‌آباد', N'تبریز، ولیعصر', N'اهواز، کیانپارس',
        N'رشت، گلسار', N'یزد، صفائیه');
    SET @isSeller = CASE WHEN @i % 2 = 1 THEN 1 ELSE 0 END;

    INSERT INTO Customers (NationalCode, FirstName, LastName, PhoneNumber, LandlinePhone, Address, CreateAt, UpdateAt, BuyAt, Type)
    VALUES (
        RIGHT('0000000000' + CAST(@i AS VARCHAR(10)), 10),
        @fn, @ln,
        '09' + RIGHT('000000000' + CAST(100000000 + @i * 7919 AS VARCHAR(12)), 9),
        CASE WHEN @i % 3 = 0 THEN '021' + RIGHT('00000000' + CAST(20000000 + @i * 111 AS VARCHAR(10)), 8) ELSE NULL END,
        @city + N'، پلاک ' + CAST((@i % 180) + 1 AS NVARCHAR(10)),
        DATEADD(DAY, -(@i % 360) - 5, @now),
        DATEADD(DAY, -(@i % 30), @now),
        CASE WHEN @isSeller = 0 THEN DATEADD(DAY, -(@i % 40), @now) ELSE NULL END,
        CASE WHEN @isSeller = 1 THEN 1 ELSE 2 END
    );
    SET @i += 1;
END

------------------------------------------------------------
-- Cars (150)
------------------------------------------------------------
DECLARE @agentMin INT = (SELECT MIN(Id) FROM Agents);
DECLARE @agentCnt INT = (SELECT COUNT(*) FROM Agents);
DECLARE @sellerIds TABLE (Rn INT IDENTITY(1,1), Id INT);
INSERT INTO @sellerIds (Id) SELECT Id FROM Customers WHERE Type = 1 ORDER BY Id;

DECLARE @c INT = 1;
DECLARE @chassis NVARCHAR(50), @name NVARCHAR(100), @model NVARCHAR(10), @color NVARCHAR(30);
DECLARE @plate NVARCHAR(50), @owner NVARCHAR(100), @entry DATETIME2, @pos INT, @agentId INT, @sellerId INT;
DECLARE @legacyCustomerId INT;
DECLARE @sellerCount INT = (SELECT COUNT(*) FROM @sellerIds);

WHILE @c <= 150
BEGIN
    SET @name = CHOOSE(((@c - 1) % 20) + 1,
        N'پژو ۲۰۶ تیپ ۵', N'پژو ۲۰۷ دنده‌ای', N'پژو پارس XU7', N'سمند LX', N'دنا پلاس توربو',
        N'تیبا ۲', N'کوییک R', N'شاهین G', N'ساینا S', N'رانا پلاس',
        N'سورن پلاس', N'هایما S7', N'جک S5', N'چری تیگو ۷', N'ام‌وی‌ام X22',
        N'فیدلیتی پرایم', N'دیگنیتی پرایم', N'ریرا', N'کیا سراتو', N'هیوندای النترا');
    SET @model = CHOOSE(((@c - 1) % 6) + 1, N'1398', N'1399', N'1400', N'1401', N'1402', N'1403');
    SET @color = CHOOSE(((@c - 1) % 8) + 1, N'سفید', N'مشکی', N'خاکستری', N'نقره‌ای', N'آبی', N'قرمز', N'نوک‌مدادی', N'بژ');
    SET @plate = CAST(10 + (@c % 89) AS VARCHAR(2))
        + CHOOSE(((@c - 1) % 8) + 1, N'ب', N'ج', N'د', N'س', N'ص', N'ط', N'ق', N'ل')
        + RIGHT('000' + CAST(100 + (@c * 7) % 900 AS VARCHAR(3)), 3)
        + '-' + RIGHT('00' + CAST(10 + (@c % 89) AS VARCHAR(2)), 2);
    SET @chassis = 'IR' + CAST(1400 + (@c % 5) AS VARCHAR(4)) + RIGHT('00000000' + CAST(@c AS VARCHAR(8)), 8) + 'XYZ';
    SET @entry = DATEADD(HOUR, 8 + (@c % 10), DATEADD(DAY, -((@c * 3) % 340) - 1, CAST(CAST(@now AS DATE) AS DATETIME2)));
    SET @pos = CASE WHEN @c % 5 = 0 THEN 2 ELSE 1 END;
    SET @agentId = @agentMin + ((@c - 1) % @agentCnt);
    SELECT @sellerId = Id FROM @sellerIds WHERE Rn = ((@c - 1) % @sellerCount) + 1;
    SELECT @owner = FirstName + N' ' + LastName FROM Customers WHERE Id = @sellerId;

    -- CustomerId is unique (legacy 1:1) — only one car per seller via this column
    SET @legacyCustomerId = NULL;
    IF @c <= @sellerCount
    BEGIN
        SELECT @legacyCustomerId = Id FROM @sellerIds WHERE Rn = @c;
        SELECT @owner = FirstName + N' ' + LastName FROM Customers WHERE Id = @legacyCustomerId;
        SET @sellerId = @legacyCustomerId;
    END

    INSERT INTO Cars (ChassisNumber, Name, LicensePlate, Model, EntryDate, Color, Owner, CreateAt, UpdateAt, SoldAt, CustomerId, AgentId, CarPositionId)
    VALUES (
        @chassis, @name, @plate, @model, @entry, @color, @owner,
        DATEADD(HOUR, 1, @entry), DATEADD(DAY, (@c % 20), @entry),
        CASE WHEN @pos = 2 THEN DATEADD(DAY, 10 + (@c % 60), @entry) ELSE NULL END,
        @legacyCustomerId, @agentId, @pos
    );

    IF @legacyCustomerId IS NOT NULL
        UPDATE Customers SET CarChassisNumber = @chassis WHERE Id = @legacyCustomerId AND CarChassisNumber IS NULL;

    SET @c += 1;
END

------------------------------------------------------------
-- CustomerCars (Seller for all + Buyer for many)
------------------------------------------------------------
DECLARE @buyerIds TABLE (Rn INT IDENTITY(1,1), Id INT);
INSERT INTO @buyerIds (Id) SELECT Id FROM Customers WHERE Type = 2 ORDER BY Id;

-- Seller link for every car (cycle sellers); prefer legacy CustomerId when present
INSERT INTO CustomerCars (CustomerId, CarChassisNumber, RelationType, AssignedAt)
SELECT
    COALESCE(c.CustomerId, s.Id),
    c.ChassisNumber,
    N'Seller',
    c.EntryDate
FROM (
    SELECT ChassisNumber, CustomerId, EntryDate,
           ROW_NUMBER() OVER (ORDER BY ChassisNumber) AS Rn
    FROM Cars
) c
INNER JOIN @sellerIds s ON s.Rn = ((c.Rn - 1) % @sellerCount) + 1;

INSERT INTO CustomerCars (CustomerId, CarChassisNumber, RelationType, AssignedAt)
SELECT b.Id, c.ChassisNumber, N'Buyer',
       COALESCE(c.SoldAt, DATEADD(DAY, 5, c.EntryDate))
FROM Cars c
CROSS APPLY (
    SELECT Id FROM @buyerIds
    WHERE Rn = ((ABS(CHECKSUM(c.ChassisNumber)) % (SELECT COUNT(*) FROM @buyerIds)) + 1)
) b
WHERE c.CarPositionId = 2 OR (ABS(CHECKSUM(c.ChassisNumber)) % 3) = 0;

------------------------------------------------------------
-- Documents (100)
------------------------------------------------------------
SET @i = 1;
DECLARE @carChassis NVARCHAR(50), @custId INT, @signed DATETIME2;
WHILE @i <= 100
BEGIN
    SELECT @carChassis = ChassisNumber, @entry = EntryDate
    FROM (
        SELECT ChassisNumber, EntryDate, ROW_NUMBER() OVER (ORDER BY ChassisNumber) AS Rn
        FROM Cars
    ) x WHERE Rn = ((@i - 1) % 150) + 1;

    SELECT @custId = Id FROM (
        SELECT Id, ROW_NUMBER() OVER (ORDER BY Id) AS Rn FROM Customers
    ) y WHERE Rn = ((@i - 1) % 120) + 1;

    SET @signed = DATEADD(DAY, (@i % 15), COALESCE(@entry, @now));

    INSERT INTO Documents (
        PowerOfAttorneyDuration, RecipientName, Description,
        DocumentSigningDate, DocumentDeliveryDate, DocumentsSendDate,
        CreateAt, UpdateAt, RegisteredAt, CustomerId, CarChassisNumber, PowerOfAttorneyTypeId
    )
    VALUES (
        CHOOSE(((@i - 1) % 5) + 1, N'۳ ماه', N'۶ ماه', N'۱ سال', N'۲ سال', N'نامحدود'),
        CHOOSE(((@i - 1) % 5) + 1, N'دفترخانه شماره ۱۲ تهران', N'دفترخانه شماره ۵ کرج', N'آقای وکیل نوری', N'خانم وکیل شریفی', N'نمایشگاه همکار'),
        N'وکالت خودرو — پرونده شماره ' + CAST(1000 + @i AS NVARCHAR(10)),
        @signed, DATEADD(DAY, 2, @signed), DATEADD(DAY, 1, @signed),
        @signed, DATEADD(DAY, 1, @signed), DATEADD(HOUR, 2, @signed),
        @custId, @carChassis, ((@i - 1) % 2) + 1
    );
    SET @i += 1;
END

------------------------------------------------------------
-- Notes (50)
------------------------------------------------------------
SET @i = 1;
WHILE @i <= 50
BEGIN
    INSERT INTO Notes (Title, Content, DueDateTime, CreatedAt, IsNotified, IsCompleted)
    VALUES (
        CHOOSE(((@i - 1) % 10) + 1,
            N'تماس با فروشنده', N'پیگیری مدارک', N'بررسی پلاک', N'قرار ملاقات خریدار', N'انتقال سند',
            N'یادآوری پرداخت', N'کارشناسی رنگ', N'هماهنگی بیمه', N'پیگیری وکالت', N'تحویل خودرو'),
        N'یادداشت شماره ' + CAST(@i AS NVARCHAR(10)) + N': پیگیری پرونده نمایشگاه جهان خودرو.',
        DATEADD(HOUR, 9 + (@i % 8), DATEADD(DAY, (@i % 25) - 8, CAST(CAST(@now AS DATE) AS DATETIME2))),
        DATEADD(DAY, -((@i % 10) + 1), @now),
        CASE WHEN @i % 4 = 0 THEN 1 ELSE 0 END,
        CASE WHEN @i % 5 = 0 THEN 1 ELSE 0 END
    );
    SET @i += 1;
END

------------------------------------------------------------
-- Entertainment (stats + score logs for admin)
------------------------------------------------------------
IF @adminId IS NOT NULL
BEGIN
    IF NOT EXISTS (SELECT 1 FROM EntertainmentUserStats WHERE UserId = @adminId)
        INSERT INTO EntertainmentUserStats (UserId, DisplayName, TotalPoints, LoginStreak, LastVisitDate, BadgesJson, UpdatedAt)
        VALUES (@adminId, N'jahankhodro', 1850, 12, CAST(@now AS DATE), N'["starter","active","pro"]', SYSUTCDATETIME());
    ELSE
        UPDATE EntertainmentUserStats
        SET TotalPoints = 1850, LoginStreak = 12, LastVisitDate = CAST(@now AS DATE),
            BadgesJson = N'["starter","active","pro"]', UpdatedAt = SYSUTCDATETIME()
        WHERE UserId = @adminId;

    SET @i = 1;
    WHILE @i <= 40
    BEGIN
        INSERT INTO EntertainmentScoreLogs (UserId, DisplayName, GameType, Points, CreatedAt)
        VALUES (
            @adminId, N'jahankhodro',
            CHOOSE(((@i - 1) % 5) + 1, N'quiz', N'memory', N'reaction', N'puzzle', N'daily'),
            10 + (@i * 7) % 110,
            DATEADD(DAY, -(@i % 55), SYSUTCDATETIME())
        );
        SET @i += 1;
    END
END

------------------------------------------------------------
-- Social Telegram
------------------------------------------------------------
IF NOT EXISTS (SELECT 1 FROM SocialTelegramSettings WHERE Id = 1)
    INSERT INTO SocialTelegramSettings (Id, ApiId, ApiHash, PhoneNumber, AccountName, IsConnected, LastSyncAt, LastConnectivityOk, LastConnectivityAt, LastConnectivityMessage, UpdatedAt)
    VALUES (1, 12345678, N'demo_api_hash_not_real', N'+989121234567', N'جهان خودرو دمو', 1, DATEADD(HOUR,-2,@now), 1, DATEADD(MINUTE,-30,@now), N'اتصال آزمایشی موفق', @now);
ELSE
    UPDATE SocialTelegramSettings
    SET ApiId = 12345678, ApiHash = N'demo_api_hash_not_real', PhoneNumber = N'+989121234567',
        AccountName = N'جهان خودرو دمو', IsConnected = 1, LastSyncAt = DATEADD(HOUR,-2,@now),
        LastConnectivityOk = 1, LastConnectivityAt = DATEADD(MINUTE,-30,@now),
        LastConnectivityMessage = N'اتصال آزمایشی موفق', UpdatedAt = @now
    WHERE Id = 1;

INSERT INTO SocialTelegramChannels (TelegramChannelId, AccessHash, Title, Username, IsSelected, LastSyncedMessageId, LastSyncedAt, LastSyncError, AddedAt)
VALUES
(-1001111111111, 1111111111, N'بازار خودرو تهران', N'bazar_khodro_tehran', 1, 4200, DATEADD(HOUR,-3,@now), NULL, DATEADD(DAY,-40,@now)),
(-1001222222222, 2222222222, N'آگهی ماشین ایران', N'agahi_mashin_iran', 1, 3800, DATEADD(HOUR,-5,@now), NULL, DATEADD(DAY,-35,@now)),
(-1001333333333, 3333333333, N'خرید فروش پژو', N'peugeot_buy_sell', 1, 2900, DATEADD(HOUR,-8,@now), NULL, DATEADD(DAY,-28,@now)),
(-1001444444444, 4444444444, N'خودروهای صفر', N'zero_cars_ir', 1, 5100, DATEADD(HOUR,-1,@now), NULL, DATEADD(DAY,-20,@now)),
(-1001555555555, 5555555555, N'نمایشگاه‌داران ایران', N'namayeshgahdaran', 1, 1600, DATEADD(HOUR,-12,@now), NULL, DATEADD(DAY,-15,@now));

DECLARE @ch TABLE (Rn INT IDENTITY(1,1), Id INT);
INSERT INTO @ch (Id) SELECT Id FROM SocialTelegramChannels ORDER BY Id;

DECLARE @chRn INT = 1, @chId INT, @msgN INT, @tgMsgId INT = 1;
DECLARE @mName NVARCHAR(150), @phone NVARCHAR(20), @price BIGINT, @msgDate DATETIME2;

WHILE @chRn <= 5
BEGIN
    SELECT @chId = Id FROM @ch WHERE Rn = @chRn;
    SET @msgN = 1;
    WHILE @msgN <= 40
    BEGIN
        SET @mName = CHOOSE(((@tgMsgId - 1) % 10) + 1,
            N'پژو ۲۰۶', N'دنا پلاس', N'شاهین', N'تیبا ۲', N'کوییک',
            N'هایما S7', N'فیدلیتی', N'سمند', N'چری تیگو ۷', N'پژو ۲۰۷');
        SET @phone = '09' + RIGHT('000000000' + CAST(200000000 + @tgMsgId * 1357 AS VARCHAR(12)), 9);
        SET @price = CAST(350 + ((@tgMsgId * 17) % 2400) AS BIGINT) * 1000000;
        SET @msgDate = DATEADD(HOUR, -(@tgMsgId % 20), DATEADD(DAY, -(@tgMsgId % 40), @now));

        INSERT INTO SocialTelegramMessages (ChannelId, TelegramMessageId, Text, ExtractedPhone, ExtractedPrice, ExtractedModel, MessageDate, SyncedAt, IsHidden)
        VALUES (
            @chId, @tgMsgId,
            N'فروش ' + @mName + NCHAR(10) + N'قیمت: ' + FORMAT(@price, 'N0') + N' تومان' + NCHAR(10) + N'تماس: ' + @phone,
            @phone, FORMAT(@price, 'N0'), @mName, @msgDate, DATEADD(MINUTE, 5, @msgDate),
            CASE WHEN @tgMsgId % 17 = 0 THEN 1 ELSE 0 END
        );
        SET @tgMsgId += 1;
        SET @msgN += 1;
    END
    SET @chRn += 1;
END

INSERT INTO SocialTelegramSavedSearches (Query, AlertEnabled, LastNotifiedMessageId, CreatedAt)
VALUES
(N'پژو ۲۰۶', 1, 0, DATEADD(DAY,-20,@now)),
(N'دنا پلاس', 1, 0, DATEADD(DAY,-18,@now)),
(N'شاهین', 1, 0, DATEADD(DAY,-15,@now)),
(N'تیبا', 1, 0, DATEADD(DAY,-12,@now)),
(N'هایما', 1, 0, DATEADD(DAY,-10,@now)),
(N'فیدلیتی', 1, 0, DATEADD(DAY,-9,@now)),
(N'سمند', 1, 0, DATEADD(DAY,-7,@now)),
(N'کوییک', 1, 0, DATEADD(DAY,-5,@now)),
(N'چری تیگو', 1, 0, DATEADD(DAY,-3,@now)),
(N'آبی صفر', 1, 0, DATEADD(DAY,-1,@now));

COMMIT TRANSACTION;

PRINT 'Demo seed completed successfully.';
SELECT t.name AS TableName, SUM(p.rows) AS [RowCount]
FROM sys.tables t
JOIN sys.partitions p ON t.object_id = p.object_id AND p.index_id IN (0,1)
GROUP BY t.name
ORDER BY t.name;
