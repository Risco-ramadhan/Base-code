-- =============================================================================
-- Migration 0007: Product MI v2 — Initial Reference Seed Data (Sub 3: Instruments & Market)
-- Idempotent, Approved (ApprovalStatus = 2), using 202601 DocumentNumbers
-- =============================================================================

DECLARE @Now DATETIME2 = SYSUTCDATETIME();
DECLARE @SeedBy NVARCHAR(150) = N'system-seed';

DECLARE @CurIDR UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM dbo.MI_Currencies WHERE Code = 'IDR' AND IsDeleted = 0);
DECLARE @CurUSD UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM dbo.MI_Currencies WHERE Code = 'USD' AND IsDeleted = 0);
DECLARE @MktIDX UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM dbo.MI_Markets WHERE Code = 'IDX' AND IsDeleted = 0);
DECLARE @IssBBCA UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM dbo.MI_Issuers WHERE Code = 'BBCA' AND IsDeleted = 0);
DECLARE @IssGOV  UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM dbo.MI_Issuers WHERE Code = 'INDOGB' AND IsDeleted = 0);
DECLARE @HldBBCA UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM dbo.MI_Holdings WHERE Code = 'GRP-BBCA' AND IsDeleted = 0);
DECLARE @HldGOV  UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM dbo.MI_Holdings WHERE Code = 'GRP-GOV' AND IsDeleted = 0);
DECLARE @BnkBCA  UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM dbo.MI_Banks WHERE Code = 'BCA' AND IsDeleted = 0);
DECLARE @BrnBca  UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM dbo.MI_BankBranches WHERE Code = 'BCA-OPR' AND IsDeleted = 0);

-- 1. Seed Sub 3 MasterValues Categories
IF NOT EXISTS (SELECT 1 FROM dbo.MI_MasterValues WHERE CategoryCode = 'BondRating' AND Code = 'idAAA' AND IsDeleted = 0)
BEGIN
    INSERT INTO dbo.MI_MasterValues
        (Id, DocumentNumber, CategoryCode, SubType, Code, ParentCode, DescOne, DescTwo, DescThree, Priority, Score, IsHighRisk, FrontCode, FrontSync,
         ApprovalStatus, CurrentStepOrder, TotalSteps, SubmittedAt, SubmittedBy, FinalizedAt, FinalizedBy, StatusRemarks, CreatedAt, CreatedBy)
    VALUES
        -- BondRating
        (NEWID(), 'MVR-202601-0201', 'BondRating', 'PEFINDO', 'idAAA', NULL, 'idAAA (Highest Credit Quality)', NULL, NULL, 1, NULL, 0, 'AAA', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub3 Seed', @Now, @SeedBy),
        (NEWID(), 'MVR-202601-0202', 'BondRating', 'PEFINDO', 'idAA+', NULL, 'idAA+ (Very Strong)', NULL, NULL, 2, NULL, 0, 'AA+', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub3 Seed', @Now, @SeedBy),
        (NEWID(), 'MVR-202601-0203', 'BondRating', 'PEFINDO', 'idAA',  NULL, 'idAA (Very Strong)', NULL, NULL, 3, NULL, 0, 'AA',  1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub3 Seed', @Now, @SeedBy),
        (NEWID(), 'MVR-202601-0204', 'BondRating', 'PEFINDO', 'idA+',  NULL, 'idA+ (Strong)', NULL, NULL, 4, NULL, 0, 'A+',  1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub3 Seed', @Now, @SeedBy),
        (NEWID(), 'MVR-202601-0205', 'BondRating', 'SOVEREIGN', 'BBB', NULL, 'BBB (Investment Grade Sovereign)', NULL, NULL, 5, NULL, 0, 'BBB', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub3 Seed', @Now, @SeedBy),
        -- RatingSource
        (NEWID(), 'MVR-202601-0206', 'RatingSource', NULL, 'PEFINDO', NULL, 'PT Pemeringkat Efek Indonesia (PEFINDO)', NULL, NULL, 1, NULL, 0, 'PEF', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub3 Seed', @Now, @SeedBy),
        (NEWID(), 'MVR-202601-0207', 'RatingSource', NULL, 'FITCH',   NULL, 'Fitch Ratings Indonesia', NULL, NULL, 2, NULL, 0, 'FIT', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub3 Seed', @Now, @SeedBy),
        (NEWID(), 'MVR-202601-0208', 'RatingSource', NULL, 'MOODYS',  NULL, 'Moody''s Investors Service', NULL, NULL, 3, NULL, 0, 'MDY', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub3 Seed', @Now, @SeedBy),
        -- InterestType
        (NEWID(), 'MVR-202601-0209', 'InterestType', NULL, 'Fixed',    NULL, 'Fixed Coupon Rate', NULL, NULL, 1, NULL, 0, 'FX', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub3 Seed', @Now, @SeedBy),
        (NEWID(), 'MVR-202601-0210', 'InterestType', NULL, 'Floating', NULL, 'Floating / Variable Rate', NULL, NULL, 2, NULL, 0, 'FL', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub3 Seed', @Now, @SeedBy),
        (NEWID(), 'MVR-202601-0211', 'InterestType', NULL, 'ZeroCoupon', NULL, 'Zero Coupon (Discounted)', NULL, NULL, 3, NULL, 0, 'ZC', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub3 Seed', @Now, @SeedBy),
        -- BondCouponFreq
        (NEWID(), 'MVR-202601-0212', 'BondCouponFreq', NULL, 'Monthly',    NULL, 'Monthly (12x / Year)', NULL, NULL, 1, NULL, 0, '1M', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub3 Seed', @Now, @SeedBy),
        (NEWID(), 'MVR-202601-0213', 'BondCouponFreq', NULL, 'Quarterly',  NULL, 'Quarterly (4x / Year)', NULL, NULL, 2, NULL, 0, '3M', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub3 Seed', @Now, @SeedBy),
        (NEWID(), 'MVR-202601-0214', 'BondCouponFreq', NULL, 'SemiAnnual', NULL, 'Semi-Annual (2x / Year)', NULL, NULL, 3, NULL, 0, '6M', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub3 Seed', @Now, @SeedBy),
        (NEWID(), 'MVR-202601-0215', 'BondCouponFreq', NULL, 'Annual',     NULL, 'Annual (1x / Year)', NULL, NULL, 4, NULL, 0, '1Y', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub3 Seed', @Now, @SeedBy),
        -- ReksadanaType
        (NEWID(), 'MVR-202601-0216', 'ReksadanaType', NULL, 'RDPU', NULL, 'Reksa Dana Pasar Uang (Money Market)', NULL, NULL, 1, NULL, 0, 'MM', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub3 Seed', @Now, @SeedBy),
        (NEWID(), 'MVR-202601-0217', 'ReksadanaType', NULL, 'RDPT', NULL, 'Reksa Dana Pendapatan Tetap (Fixed Income)', NULL, NULL, 2, NULL, 0, 'FI', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub3 Seed', @Now, @SeedBy),
        (NEWID(), 'MVR-202601-0218', 'ReksadanaType', NULL, 'RDS',  NULL, 'Reksa Dana Saham (Equity)', NULL, NULL, 3, NULL, 0, 'EQ', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub3 Seed', @Now, @SeedBy),
        (NEWID(), 'MVR-202601-0219', 'ReksadanaType', NULL, 'RDC',  NULL, 'Reksa Dana Campuran (Balanced)', NULL, NULL, 4, NULL, 0, 'BL', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub3 Seed', @Now, @SeedBy),
        -- DepositCategory
        (NEWID(), 'MVR-202601-0220', 'DepositCategory', NULL, 'OnCall',   NULL, 'Deposit On Call (DOC)', NULL, NULL, 1, NULL, 0, 'DOC', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub3 Seed', @Now, @SeedBy),
        (NEWID(), 'MVR-202601-0221', 'DepositCategory', NULL, 'TimeDep',  NULL, 'Time Deposit Berjangka', NULL, NULL, 2, NULL, 0, 'TD',  1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub3 Seed', @Now, @SeedBy),
        (NEWID(), 'MVR-202601-0222', 'DepositCategory', NULL, 'Syariah',  NULL, 'Deposito Mudharabah Syariah', NULL, NULL, 3, NULL, 0, 'TDS', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub3 Seed', @Now, @SeedBy);
END;

-- Deterministic GUIDs for Sub 3 Seed Data
DECLARE @SecFin   UNIQUEIDENTIFIER = '60000000-0000-0000-0000-000000000001';
DECLARE @SecGov   UNIQUEIDENTIFIER = '60000000-0000-0000-0000-000000000002';
DECLARE @SecInfra UNIQUEIDENTIFIER = '60000000-0000-0000-0000-000000000003';

DECLARE @SubBank  UNIQUEIDENTIFIER = '61000000-0000-0000-0000-000000000001';
DECLARE @SubSov   UNIQUEIDENTIFIER = '61000000-0000-0000-0000-000000000002';
DECLARE @SubTelco UNIQUEIDENTIFIER = '61000000-0000-0000-0000-000000000003';

DECLARE @IndBank  UNIQUEIDENTIFIER = '62000000-0000-0000-0000-000000000001';
DECLARE @IndTelco UNIQUEIDENTIFIER = '62000000-0000-0000-0000-000000000002';

DECLARE @SubIndBk UNIQUEIDENTIFIER = '63000000-0000-0000-0000-000000000001';

DECLARE @TypeEQ   UNIQUEIDENTIFIER = '64000000-0000-0000-0000-000000000001';
DECLARE @TypeFI   UNIQUEIDENTIFIER = '64000000-0000-0000-0000-000000000002';
DECLARE @TypeSRBI UNIQUEIDENTIFIER = '64000000-0000-0000-0000-000000000003';
DECLARE @TypeTD   UNIQUEIDENTIFIER = '64000000-0000-0000-0000-000000000004';
DECLARE @TypeMF   UNIQUEIDENTIFIER = '64000000-0000-0000-0000-000000000005';

DECLARE @InstBBCA UNIQUEIDENTIFIER = '65000000-0000-0000-0000-000000000001';
DECLARE @InstFR100 UNIQUEIDENTIFIER = '65000000-0000-0000-0000-000000000002';
DECLARE @InstTDBCA UNIQUEIDENTIFIER = '65000000-0000-0000-0000-000000000003';

DECLARE @UnivCore UNIQUEIDENTIFIER = '66000000-0000-0000-0000-000000000001';

DECLARE @IdxIHSG  UNIQUEIDENTIFIER = '67000000-0000-0000-0000-000000000001';
DECLARE @IdxLQ45  UNIQUEIDENTIFIER = '67000000-0000-0000-0000-000000000002';
DECLARE @IdxIBX   UNIQUEIDENTIFIER = '67000000-0000-0000-0000-000000000003';

-- 2. Seed Classification Hierarchy (Sector -> SubSector -> Industry -> SubIndustry)
IF NOT EXISTS (SELECT 1 FROM dbo.MI_Sectors WHERE Code = 'IDXFIN' AND IsDeleted = 0)
BEGIN
    INSERT INTO dbo.MI_Sectors (Id, DocumentNumber, Code, Name, Description, ApprovalStatus, CurrentStepOrder, TotalSteps, SubmittedAt, SubmittedBy, FinalizedAt, FinalizedBy, StatusRemarks, CreatedAt, CreatedBy)
    VALUES
        (@SecFin,   'SEC-202601-0001', 'IDXFIN',   'Financials',     'IDX-IC Financials Sector', 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial seed', @Now, @SeedBy),
        (@SecGov,   'SEC-202601-0002', 'SOVEREIGN','Government/SBN', 'Sovereign & Central Bank Instruments', 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial seed', @Now, @SeedBy),
        (@SecInfra, 'SEC-202601-0003', 'IDXINFRA', 'Infrastructures','IDX-IC Infrastructure & Telecom', 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial seed', @Now, @SeedBy);

    INSERT INTO dbo.MI_SubSectors (Id, DocumentNumber, SectorId, Code, Name, Description, ApprovalStatus, CurrentStepOrder, TotalSteps, SubmittedAt, SubmittedBy, FinalizedAt, FinalizedBy, StatusRemarks, CreatedAt, CreatedBy)
    VALUES
        (@SubBank,  'SSC-202601-0001', @SecFin,   'G1', 'Banks', 'Commercial & Syariah Banks', 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial seed', @Now, @SeedBy),
        (@SubSov,   'SSC-202601-0002', @SecGov,   'S1', 'Government Securities', 'SUN / SBSN / SRBI', 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial seed', @Now, @SeedBy),
        (@SubTelco, 'SSC-202601-0003', @SecInfra, 'J3', 'Telecommunication', 'Integrated & Wireless Telecom', 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial seed', @Now, @SeedBy);

    INSERT INTO dbo.MI_Industries (Id, DocumentNumber, SubSectorId, Code, Name, Description, ApprovalStatus, CurrentStepOrder, TotalSteps, SubmittedAt, SubmittedBy, FinalizedAt, FinalizedBy, StatusRemarks, CreatedAt, CreatedBy)
    VALUES
        (@IndBank,  'IND-202601-0001', @SubBank,  'G11', 'Commercial Banking', 'Core commercial banks', 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial seed', @Now, @SeedBy),
        (@IndTelco, 'IND-202601-0002', @SubTelco, 'J31', 'Telecom Services',   'Telecommunication service providers', 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial seed', @Now, @SeedBy);

    INSERT INTO dbo.MI_SubIndustries (Id, DocumentNumber, IndustryId, Code, Name, Description, ApprovalStatus, CurrentStepOrder, TotalSteps, SubmittedAt, SubmittedBy, FinalizedAt, FinalizedBy, StatusRemarks, CreatedAt, CreatedBy)
    VALUES
        (@SubIndBk, 'SIN-202601-0001', @IndBank, 'G111', 'KBMI 4 Core Banks', 'Tier-1 Systemic Banks', 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial seed', @Now, @SeedBy);
END;

-- 3. Seed Instrument Types & Boards
IF NOT EXISTS (SELECT 1 FROM dbo.MI_InstrumentTypes WHERE Code = 'EQ' AND IsDeleted = 0)
BEGIN
    INSERT INTO dbo.MI_InstrumentTypes (Id, DocumentNumber, Code, Name, TypeCode, GroupType, BondType, Description, ApprovalStatus, CurrentStepOrder, TotalSteps, SubmittedAt, SubmittedBy, FinalizedAt, FinalizedBy, StatusRemarks, CreatedAt, CreatedBy)
    VALUES
        (@TypeEQ,   'ITP-202601-0001', 'EQ',   'Equity / Common Stock',      'Equity',      1, NULL,         'Listed shares on IDX / Offshore', 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial seed', @Now, @SeedBy),
        (@TypeFI,   'ITP-202601-0002', 'BOND', 'Fixed Income / Gov & Corp',  'Bond',        2, 'CouponBond', 'Coupon bearing government & corporate bonds', 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial seed', @Now, @SeedBy),
        (@TypeSRBI, 'ITP-202601-0003', 'SRBI', 'SRBI / Zero Coupon T-Bill',  'Bond',        2, 'ZeroCoupon', 'Discounted zero-coupon money market note', 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial seed', @Now, @SeedBy),
        (@TypeTD,   'ITP-202601-0004', 'TD',   'Time Deposit / DOC',         'TimeDeposit', 3, NULL,         'Bank time deposits & deposit on call', 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial seed', @Now, @SeedBy),
        (@TypeMF,   'ITP-202601-0005', 'MF',   'Mutual Fund / Reksa Dana',   'MutualFund',  4, NULL,         'Fund-of-funds mutual fund units', 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial seed', @Now, @SeedBy);
END;

IF NOT EXISTS (SELECT 1 FROM dbo.MI_Boards WHERE Code = 'RG' AND IsDeleted = 0)
BEGIN
    INSERT INTO dbo.MI_Boards (Id, DocumentNumber, Code, Name, BoardType, Description, ApprovalStatus, CurrentStepOrder, TotalSteps, SubmittedAt, SubmittedBy, FinalizedAt, FinalizedBy, StatusRemarks, CreatedAt, CreatedBy)
    VALUES
        (NEWID(), 'BRD-202601-0001', 'RG',  'Regular Market',    'Regular',    'IDX Regular Board (T+2)', 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial seed', @Now, @SeedBy),
        (NEWID(), 'BRD-202601-0002', 'NG',  'Negotiated Market', 'Negotiated', 'IDX Negotiated / Crossing Board', 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial seed', @Now, @SeedBy),
        (NEWID(), 'BRD-202601-0003', 'TN',  'Cash Market',       'Cash',       'IDX Cash / Tunai Board (T+0)', 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial seed', @Now, @SeedBy),
        (NEWID(), 'BRD-202601-0004', 'OTC', 'Over The Counter',  'OTC',        'Fixed Income & Money Market OTC', 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial seed', @Now, @SeedBy);
END;

-- 4. Seed Instruments (Equity, Government Bond, Time Deposit)
IF NOT EXISTS (SELECT 1 FROM dbo.MI_Instruments WHERE Code = 'BBCA' AND IsDeleted = 0) AND @CurIDR IS NOT NULL
BEGIN
    INSERT INTO dbo.MI_Instruments
        (Id, DocumentNumber, Code, Name, ShortName, InstrumentTypeId, ISIN, MarketId, CurrencyId,
         BloombergCode, IsAffiliated, IssuerId, HoldingId, SubSectorId, IssueDate, CountryCode, LotInShare,
         MaturityDate, FirstCouponDate, InterestDaysType, InterestType, InterestPaymentType, InterestPercent, TaxExpensePercent, BondRating,
         BankId, BankBranchId, DepositCategory, Remarks,
         ApprovalStatus, CurrentStepOrder, TotalSteps, SubmittedAt, SubmittedBy, FinalizedAt, FinalizedBy, StatusRemarks, CreatedAt, CreatedBy)
    VALUES
        (@InstBBCA, 'INS-202601-0001', 'BBCA', 'PT Bank Central Asia Tbk', 'BCA', @TypeEQ, 'ID1000109507', @MktIDX, @CurIDR,
         'BBCA IJ Equity', 0, @IssBBCA, @HldBBCA, @SubBank, '2000-05-31', 'ID', 100,
         NULL, NULL, NULL, NULL, NULL, 0, 0, NULL,
         NULL, NULL, NULL, 'Blue-chip IDX equity seed',
         2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial seed', @Now, @SeedBy),

        (@InstFR100, 'INS-202601-0002', 'FR0100', 'Obligasi Negara Republik Indonesia Seri FR0100', 'FR0100', @TypeFI, 'IDG000023207', @MktIDX, @CurIDR,
         'INDOGB 6.625 02/15/34', 0, @IssGOV, @HldGOV, @SubSov, '2023-08-24', 'ID', 1,
         '2034-02-15', '2024-02-15', 'ActualActual', 'Fixed', 'SemiAnnual', 6.625000, 10.000000, 'BBB',
         NULL, NULL, NULL, '10Y Benchmark SUN Bond seed',
         2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial seed', @Now, @SeedBy),

        (@InstTDBCA, 'INS-202601-0003', 'TD-BCA-1M', 'Time Deposit BCA 1 Month 4.75%', 'TD BCA 1M', @TypeTD, NULL, NULL, @CurIDR,
         NULL, 0, NULL, NULL, NULL, '2026-01-01', 'ID', 1,
         '2026-12-31', NULL, 'Actual365', 'Fixed', 'Maturity', 4.750000, 20.000000, NULL,
         @BnkBCA, @BrnBca, 'TimeDep', 'Standard 1M time deposit seed',
         2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial seed', @Now, @SeedBy);
END;

-- 5. Seed Universe + Items, Syariah, Bond Rating
IF NOT EXISTS (SELECT 1 FROM dbo.MI_Universes WHERE Code = 'UNIV-CORE' AND IsDeleted = 0)
BEGIN
    INSERT INTO dbo.MI_Universes (Id, DocumentNumber, Code, Name, Description, ApprovalStatus, CurrentStepOrder, TotalSteps, SubmittedAt, SubmittedBy, FinalizedAt, FinalizedBy, StatusRemarks, CreatedAt, CreatedBy)
    VALUES (@UnivCore, 'UNV-202601-0001', 'UNIV-CORE', 'Core Approved Investment Universe 2026', 'IC Approved Equity, SBN & Tier-1 Banks', 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial seed', @Now, @SeedBy);

    INSERT INTO dbo.MI_UniverseItems (Id, UniverseId, InstrumentTypeId, InstrumentId, BankId, IssuerId, ValueDate, BankLimit, Remarks, CreatedAt, CreatedBy)
    VALUES
        (NEWID(), @UnivCore, @TypeEQ, @InstBBCA, NULL, @IssBBCA, '2026-01-01', 0, 'Core LQ45 Equity', @Now, @SeedBy),
        (NEWID(), @UnivCore, @TypeFI, @InstFR100, NULL, @IssGOV, '2026-01-01', 0, 'Core Benchmark SBN', @Now, @SeedBy),
        (NEWID(), @UnivCore, @TypeTD, NULL, @BnkBCA, NULL, '2026-01-01', 250000000000.0000, 'BCA TD Placement Limit 250B', @Now, @SeedBy);
END;

IF NOT EXISTS (SELECT 1 FROM dbo.MI_InstrumentSyariahs WHERE DocumentNumber = 'SYR-202601-0001' AND IsDeleted = 0) AND EXISTS (SELECT 1 FROM dbo.MI_Instruments WHERE Id = @InstFR100)
BEGIN
    INSERT INTO dbo.MI_InstrumentSyariahs (Id, DocumentNumber, EffectiveDate, InstrumentId, SourceReference, Remarks, ApprovalStatus, CurrentStepOrder, TotalSteps, SubmittedAt, SubmittedBy, FinalizedAt, FinalizedBy, StatusRemarks, CreatedAt, CreatedBy)
    VALUES (NEWID(), 'SYR-202601-0001', '2026-01-01', @InstFR100, 'KEP-OJK-DES-2026-P1', 'Sample DES reference record', 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial seed', @Now, @SeedBy);
END;

IF NOT EXISTS (SELECT 1 FROM dbo.MI_BondRatings WHERE DocumentNumber = 'BRT-202601-0001' AND IsDeleted = 0) AND EXISTS (SELECT 1 FROM dbo.MI_Instruments WHERE Id = @InstFR100)
BEGIN
    INSERT INTO dbo.MI_BondRatings (Id, DocumentNumber, EffectiveDate, InstrumentId, SourceFrom, Rating, Outlook, Remarks, ApprovalStatus, CurrentStepOrder, TotalSteps, SubmittedAt, SubmittedBy, FinalizedAt, FinalizedBy, StatusRemarks, CreatedAt, CreatedBy)
    VALUES (NEWID(), 'BRT-202601-0001', '2026-01-01', @InstFR100, 'FITCH', 'BBB', 'Stable', 'Indonesia Sovereign Rating 2026', 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial seed', @Now, @SeedBy);
END;

-- 6. Seed Indices, Constituents & Benchmark Values
IF NOT EXISTS (SELECT 1 FROM dbo.MI_Indices WHERE Code = 'IHSG' AND IsDeleted = 0)
BEGIN
    INSERT INTO dbo.MI_Indices (Id, DocumentNumber, Code, Name, Provider, Description, ApprovalStatus, CurrentStepOrder, TotalSteps, SubmittedAt, SubmittedBy, FinalizedAt, FinalizedBy, StatusRemarks, CreatedAt, CreatedBy)
    VALUES
        (@IdxIHSG, 'IDX-202601-0001', 'IHSG',    'IDX Composite Index (JCI)',       'IDX',  'Main Indonesian Equity Benchmark', 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial seed', @Now, @SeedBy),
        (@IdxLQ45, 'IDX-202601-0002', 'LQ45',    'IDX Liquid 45 Index',             'IDX',  '45 Most Liquid Blue-Chip Equities', 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial seed', @Now, @SeedBy),
        (@IdxIBX,  'IDX-202601-0003', 'INDOBEX', 'Indonesia Composite Bond Index',  'PHEI', 'IBPA / PHEI Composite Bond Benchmark', 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial seed', @Now, @SeedBy);

    INSERT INTO dbo.MI_InstrumentIndices (Id, DocumentNumber, EffectiveDate, IndexId, InstrumentId, SharesForIndex, LastPrice, MarketCap, WeightPercent, Remarks, ApprovalStatus, CurrentStepOrder, TotalSteps, SubmittedAt, SubmittedBy, FinalizedAt, FinalizedBy, StatusRemarks, CreatedAt, CreatedBy)
    VALUES
        (NEWID(), 'IIX-202601-0001', '2026-11-27', @IdxLQ45, @InstBBCA, 123275050000, 10250.00, 1263569262500000.00, 15.250000, 'LQ45 Constituent Weight seed', 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial seed', @Now, @SeedBy);

    INSERT INTO dbo.MI_BenchmarkIndices (Id, DocumentNumber, PriceDate, IndexId, CloseInd, Remarks, ApprovalStatus, CurrentStepOrder, TotalSteps, SubmittedAt, SubmittedBy, FinalizedAt, FinalizedBy, StatusRemarks, CreatedAt, CreatedBy)
    VALUES
        (NEWID(), 'BMK-202601-0001', '2026-11-27', @IdxIHSG, 7425.650000, 'IDX Composite Close', 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial seed', @Now, @SeedBy),
        (NEWID(), 'BMK-202601-0002', '2026-11-27', @IdxLQ45,  912.400000, 'LQ45 Close', 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial seed', @Now, @SeedBy);
END;

-- 7. Seed Close Prices, Internal Close Price, Range Price & Market AUM
IF NOT EXISTS (SELECT 1 FROM dbo.MI_ClosePrices WHERE DocumentNumber = 'CPR-202601-0001' AND IsDeleted = 0) AND EXISTS (SELECT 1 FROM dbo.MI_Instruments WHERE Id = @InstBBCA)
BEGIN
    INSERT INTO dbo.MI_ClosePrices (Id, DocumentNumber, PriceDate, InstrumentId, ClosePriceValue, LowPriceValue, HighPriceValue, MidPrice, IbpaPriceValue, TotalNavReksadana, PriceSource, Remarks, ApprovalStatus, CurrentStepOrder, TotalSteps, SubmittedAt, SubmittedBy, FinalizedAt, FinalizedBy, StatusRemarks, CreatedAt, CreatedBy)
    VALUES
        (NEWID(), 'CPR-202601-0001', '2026-11-27', @InstBBCA,  10250.000000, 10125.000000, 10350.000000, 10237.500000, 0, 0, 'IDX',  'IDX Regular Closing Price', 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial seed', @Now, @SeedBy),
        (NEWID(), 'CPR-202601-0002', '2026-11-27', @InstFR100,    99.450000,    99.200000,    99.650000,    99.425000, 99.450000, 0, 'IBPA', 'PHEI / IBPA Fair Market Price', 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial seed', @Now, @SeedBy);

    INSERT INTO dbo.MI_InternalClosePrices (Id, DocumentNumber, PriceDate, FundId, FundLabel, InstrumentId, ClosePriceValue, Remarks, ApprovalStatus, CurrentStepOrder, TotalSteps, SubmittedAt, SubmittedBy, FinalizedAt, FinalizedBy, StatusRemarks, CreatedAt, CreatedBy)
    VALUES
        (NEWID(), 'ICP-202601-0001', '2026-11-27', NULL, 'Global Default', @InstFR100, 99.500000, 'Internal valuation adjustment', 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial seed', @Now, @SeedBy);
END;

IF NOT EXISTS (SELECT 1 FROM dbo.MI_RangePrices WHERE DocumentNumber = 'RPR-202601-0001' AND IsDeleted = 0)
BEGIN
    INSERT INTO dbo.MI_RangePrices (Id, DocumentNumber, MinPrice, MaxPrice, MinPricePercent, MaxPricePercent, Remarks, ApprovalStatus, CurrentStepOrder, TotalSteps, SubmittedAt, SubmittedBy, FinalizedAt, FinalizedBy, StatusRemarks, CreatedAt, CreatedBy)
    VALUES
        (NEWID(), 'RPR-202601-0001', 50.000000, 150.000000, 5.000000, 5.000000, 'Standard Bond Fair Price Range (+/- 5%)', 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial seed', @Now, @SeedBy);
END;

IF NOT EXISTS (SELECT 1 FROM dbo.MI_MarketAums WHERE DocumentNumber = 'AUM-202601-0001' AND IsDeleted = 0)
BEGIN
    INSERT INTO dbo.MI_MarketAums (Id, DocumentNumber, AumDate, Amount, Source, Remarks, ApprovalStatus, CurrentStepOrder, TotalSteps, SubmittedAt, SubmittedBy, FinalizedAt, FinalizedBy, StatusRemarks, CreatedAt, CreatedBy)
    VALUES
        (NEWID(), 'AUM-202601-0001', '2026-11-27', 515250000000000.0000, 'OJK', 'Total Indonesia Mutual Fund Industry AUM', 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial seed', @Now, @SeedBy);
END;
