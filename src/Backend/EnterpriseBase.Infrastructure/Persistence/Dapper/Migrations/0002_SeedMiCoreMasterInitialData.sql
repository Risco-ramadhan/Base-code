-- =============================================================================
-- Migration 0002: Product MI v2 — Initial Reference Seed Data (Sub 1)
-- All seeded records are idempotent and pre-approved (ApprovalStatus = 2)
-- =============================================================================

DECLARE @Now DATETIME2 = SYSUTCDATETIME();
DECLARE @SeedBy NVARCHAR(150) = N'system-seed';

-- Fixed deterministic GUIDs for core reference data
DECLARE @CurIDR UNIQUEIDENTIFIER = '10000000-0000-0000-0000-000000000001';
DECLARE @CurUSD UNIQUEIDENTIFIER = '10000000-0000-0000-0000-000000000002';
DECLARE @CurSGD UNIQUEIDENTIFIER = '10000000-0000-0000-0000-000000000003';
DECLARE @CurEUR UNIQUEIDENTIFIER = '10000000-0000-0000-0000-000000000004';
DECLARE @CurJPY UNIQUEIDENTIFIER = '10000000-0000-0000-0000-000000000005';

DECLARE @MktIDX  UNIQUEIDENTIFIER = '20000000-0000-0000-0000-000000000001';
DECLARE @MktBI   UNIQUEIDENTIFIER = '20000000-0000-0000-0000-000000000002';
DECLARE @MktNYSE UNIQUEIDENTIFIER = '20000000-0000-0000-0000-000000000003';
DECLARE @MktSGX  UNIQUEIDENTIFIER = '20000000-0000-0000-0000-000000000004';

DECLARE @CompMain UNIQUEIDENTIFIER = '30000000-0000-0000-0000-000000000001';

DECLARE @DeptRoot UNIQUEIDENTIFIER = '40000000-0000-0000-0000-000000000001';
DECLARE @DeptOps  UNIQUEIDENTIFIER = '40000000-0000-0000-0000-000000000002';
DECLARE @DeptInv  UNIQUEIDENTIFIER = '40000000-0000-0000-0000-000000000003';
DECLARE @DeptFA   UNIQUEIDENTIFIER = '40000000-0000-0000-0000-000000000004';
DECLARE @DeptTrd  UNIQUEIDENTIFIER = '40000000-0000-0000-0000-000000000005';

-- 1. Seed Currencies
IF NOT EXISTS (SELECT 1 FROM dbo.MI_Currencies WHERE Code = 'IDR' AND IsDeleted = 0)
BEGIN
    INSERT INTO dbo.MI_Currencies
        (Id, DocumentNumber, Code, Name, Symbol, DecimalPrecision, IsBaseCurrency,
         ApprovalStatus, CurrentStepOrder, TotalSteps, SubmittedAt, SubmittedBy, FinalizedAt, FinalizedBy, StatusRemarks, CreatedAt, CreatedBy)
    VALUES
        (@CurIDR, 'CUR-202601-0001', 'IDR', 'Indonesian Rupiah', 'Rp', 2, 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial base currency seed', @Now, @SeedBy),
        (@CurUSD, 'CUR-202601-0002', 'USD', 'US Dollar', '$', 2, 0, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial currency seed', @Now, @SeedBy),
        (@CurSGD, 'CUR-202601-0003', 'SGD', 'Singapore Dollar', 'S$', 2, 0, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial currency seed', @Now, @SeedBy),
        (@CurEUR, 'CUR-202601-0004', 'EUR', 'Euro', '€', 2, 0, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial currency seed', @Now, @SeedBy),
        (@CurJPY, 'CUR-202601-0005', 'JPY', 'Japanese Yen', '¥', 0, 0, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial currency seed', @Now, @SeedBy);
END;

-- 2. Seed Primary Company
IF NOT EXISTS (SELECT 1 FROM dbo.MI_Companies WHERE Code = 'PMI-HQ' AND IsDeleted = 0)
BEGIN
    INSERT INTO dbo.MI_Companies
        (Id, DocumentNumber, Code, Name, NPWP, NoIDPJK, ContactPerson, EmailCP, Phone, Fax, Address,
         DirectorOne, DirectorTwo, DirectorThree, MKBDCode, SinvestFundCode, PPEMinimalMKBD, MIMinimalMKBD,
         DefaultCurrencyId, IsPrimary,
         ApprovalStatus, CurrentStepOrder, TotalSteps, SubmittedAt, SubmittedBy, FinalizedAt, FinalizedBy, StatusRemarks, CreatedAt, CreatedBy)
    VALUES
        (@CompMain, 'CMP-202601-0001', 'PMI-HQ', 'PT Product MI Asset Management',
         '0123456789012345', 'KEP-001/PM.21/2026', 'Corporate Secretary', 'corpsec@productmi.co.id',
         '+62 21-5150-8800', '+62 21-5150-8801', 'SCBD Lot 18, Jl. Jend. Sudirman Kav. 52-53, Jakarta Selatan 12190',
         'Budi Pratama', 'Siti Rahmawati', 'Hendra Wijaya',
         'MI-001', 'PMI01', 25000000000.0000, 25000000000.0000,
         @CurIDR, 1,
         2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial primary Asset Manager company seed', @Now, @SeedBy);
END;

-- 3. Seed Departments (3-Level Hierarchy)
IF NOT EXISTS (SELECT 1 FROM dbo.MI_Departments WHERE Code = 'DIR' AND IsDeleted = 0)
BEGIN
    INSERT INTO dbo.MI_Departments
        (Id, DocumentNumber, Code, Name, IsGroup, Level, ParentId, Depth, HierarchyPath, ShowInFinance,
         ApprovalStatus, CurrentStepOrder, TotalSteps, SubmittedAt, SubmittedBy, FinalizedAt, FinalizedBy, StatusRemarks, CreatedAt, CreatedBy)
    VALUES
        (@DeptRoot, 'DPT-202601-0001', 'DIR', 'Board of Directors', 1, 1, NULL, 0, '/DIR', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial org tree seed', @Now, @SeedBy),
        (@DeptOps,  'DPT-202601-0002', 'OPS', 'Operations & Settlement', 1, 2, @DeptRoot, 1, '/DIR/OPS', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial org tree seed', @Now, @SeedBy),
        (@DeptInv,  'DPT-202601-0003', 'INV', 'Investment Management', 1, 2, @DeptRoot, 1, '/DIR/INV', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial org tree seed', @Now, @SeedBy),
        (@DeptFA,   'DPT-202601-0004', 'FA',  'Fund Accounting & NAV', 0, 3, @DeptOps, 2, '/DIR/OPS/FA', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial org tree seed', @Now, @SeedBy),
        (@DeptTrd,  'DPT-202601-0005', 'TRD', 'Dealing & Trading Desk', 0, 3, @DeptInv, 2, '/DIR/INV/TRD', 0, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial org tree seed', @Now, @SeedBy);
END;

-- 4. Seed Markets
IF NOT EXISTS (SELECT 1 FROM dbo.MI_Markets WHERE Code = 'IDX' AND IsDeleted = 0)
BEGIN
    INSERT INTO dbo.MI_Markets
        (Id, DocumentNumber, Code, Name, CountryCode,
         ApprovalStatus, CurrentStepOrder, TotalSteps, SubmittedAt, SubmittedBy, FinalizedAt, FinalizedBy, StatusRemarks, CreatedAt, CreatedBy)
    VALUES
        (@MktIDX,  'MKT-202601-0001', 'IDX',  'Indonesia Stock Exchange (BEI)', 'ID', 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial market seed', @Now, @SeedBy),
        (@MktBI,   'MKT-202601-0002', 'BI',   'Bank Indonesia (BI-RTGS / JISDOR)', 'ID', 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial market seed', @Now, @SeedBy),
        (@MktNYSE, 'MKT-202601-0003', 'NYSE', 'New York Stock Exchange', 'US', 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial market seed', @Now, @SeedBy),
        (@MktSGX,  'MKT-202601-0004', 'SGX',  'Singapore Exchange', 'SG', 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial market seed', @Now, @SeedBy);
END;

-- 5. Seed Core Master Values (Generic Dictionary + KYC Scoring)
IF NOT EXISTS (SELECT 1 FROM dbo.MI_MasterValues WHERE CategoryCode = 'Country' AND Code = 'ID' AND IsDeleted = 0)
BEGIN
    INSERT INTO dbo.MI_MasterValues
        (Id, DocumentNumber, CategoryCode, SubType, Code, ParentCode, DescOne, DescTwo, DescThree, Priority, Score, IsHighRisk, FrontCode, FrontSync,
         ApprovalStatus, CurrentStepOrder, TotalSteps, SubmittedAt, SubmittedBy, FinalizedAt, FinalizedBy, StatusRemarks, CreatedAt, CreatedBy)
    VALUES
        (NEWID(), 'MVR-202601-0001', 'Country', 'ASEAN', 'ID', NULL, 'Indonesia', 'Republic of Indonesia', 'IDN', 1, 1.0000, 0, 'ID', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Seed', @Now, @SeedBy),
        (NEWID(), 'MVR-202601-0002', 'Country', 'ASEAN', 'SG', NULL, 'Singapore', 'Republic of Singapore', 'SGP', 2, 1.0000, 0, 'SG', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Seed', @Now, @SeedBy),
        (NEWID(), 'MVR-202601-0003', 'Country', 'NON-ASEAN', 'US', NULL, 'United States', 'United States of America', 'USA', 3, 2.0000, 0, 'US', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Seed', @Now, @SeedBy),
        (NEWID(), 'MVR-202601-0004', 'Religion', NULL, 'ISLAM', NULL, 'Islam', NULL, NULL, 1, NULL, 0, '1', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Seed', @Now, @SeedBy),
        (NEWID(), 'MVR-202601-0005', 'Religion', NULL, 'KRISTEN', NULL, 'Kristen Protestan', NULL, NULL, 2, NULL, 0, '2', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Seed', @Now, @SeedBy),
        (NEWID(), 'MVR-202601-0006', 'MaritalStatus', NULL, 'SINGLE', NULL, 'Belum Menikah', 'Single', NULL, 1, NULL, 0, 'S', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Seed', @Now, @SeedBy),
        (NEWID(), 'MVR-202601-0007', 'MaritalStatus', NULL, 'MARRIED', NULL, 'Menikah', 'Married', NULL, 2, NULL, 0, 'M', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Seed', @Now, @SeedBy),
        (NEWID(), 'MVR-202601-0008', 'Occupation', 'INDIVIDUAL', 'EMP', NULL, 'Karyawan Swasta', 'Private Employee', NULL, 1, 1.0000, 0, 'EMP', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Seed', @Now, @SeedBy),
        (NEWID(), 'MVR-202601-0009', 'Occupation', 'INDIVIDUAL', 'PEP', NULL, 'Pejabat Publik (PEP)', 'Politically Exposed Person', NULL, 2, 5.0000, 1, 'PEP', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Seed', @Now, @SeedBy),
        (NEWID(), 'MVR-202601-0010', 'SourceOfFund', 'INDIVIDUAL', 'SALARY', NULL, 'Gaji / Penghasilan Rutin', 'Regular Salary', NULL, 1, 1.0000, 0, 'SAL', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Seed', @Now, @SeedBy),
        (NEWID(), 'MVR-202601-0011', 'InvestmentObjective', NULL, 'GROWTH', NULL, 'Pertumbuhan Modal Jangka Panjang', 'Capital Growth', NULL, 1, NULL, 0, 'GRW', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Seed', @Now, @SeedBy),
        (NEWID(), 'MVR-202601-0012', 'KYCRiskProfile', NULL, 'LOW', NULL, 'Low Risk', 'Score <= 2.0', NULL, 1, 1.0000, 0, 'L', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Seed', @Now, @SeedBy),
        (NEWID(), 'MVR-202601-0013', 'KYCRiskProfile', NULL, 'HIGH', NULL, 'High Risk (EDD Required)', 'Score >= 4.0', NULL, 3, 5.0000, 1, 'H', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Seed', @Now, @SeedBy);
END;

-- 6. Seed Sample Currency Rates
IF NOT EXISTS (SELECT 1 FROM dbo.MI_CurrencyRates WHERE RateDate = '2026-11-27' AND FromCurrencyId = @CurUSD AND ToCurrencyId = @CurIDR AND IsDeleted = 0)
BEGIN
    INSERT INTO dbo.MI_CurrencyRates
        (Id, DocumentNumber, RateDate, FromCurrencyId, ToCurrencyId, Rate, RateSource,
         ApprovalStatus, CurrentStepOrder, TotalSteps, SubmittedAt, SubmittedBy, FinalizedAt, FinalizedBy, StatusRemarks, CreatedAt, CreatedBy)
    VALUES
        (NEWID(), 'CRT-202601-0001', '2026-11-27', @CurUSD, @CurIDR, 15850.000000, 'BIMiddleRate', 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'BI JISDOR Middle Rate seed', @Now, @SeedBy),
        (NEWID(), 'CRT-202601-0002', '2026-11-27', @CurSGD, @CurIDR, 11820.500000, 'BIMiddleRate', 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'BI Middle Rate seed', @Now, @SeedBy),
        (NEWID(), 'CRT-202601-0003', '2026-11-27', @CurEUR, @CurIDR, 17125.250000, 'Manual',       2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Manual treasury rate seed', @Now, @SeedBy);
END;

-- 7. Seed Sample Market Holidays (IDX 2026)
IF NOT EXISTS (SELECT 1 FROM dbo.MI_MarketHolidays WHERE HolidayDate = '2026-01-01' AND MarketId = @MktIDX AND IsDeleted = 0)
BEGIN
    INSERT INTO dbo.MI_MarketHolidays
        (Id, DocumentNumber, HolidayDate, MarketId, Description, IsTradingHoliday, IsSettlementHoliday,
         ApprovalStatus, CurrentStepOrder, TotalSteps, SubmittedAt, SubmittedBy, FinalizedAt, FinalizedBy, StatusRemarks, CreatedAt, CreatedBy)
    VALUES
        (NEWID(), 'MHL-202601-0001', '2026-01-01', @MktIDX, 'Tahun Baru 2026 Masehi', 1, 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'SKB 3 Menteri 2026', @Now, @SeedBy),
        (NEWID(), 'MHL-202601-0002', '2026-08-17', @MktIDX, 'Hari Kemerdekaan Republik Indonesia', 1, 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'SKB 3 Menteri 2026', @Now, @SeedBy),
        (NEWID(), 'MHL-202601-0003', '2026-12-25', @MktIDX, 'Hari Raya Natal', 1, 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'SKB 3 Menteri 2026', @Now, @SeedBy),
        (NEWID(), 'MHL-202601-0004', '2026-12-25', @MktBI,  'Hari Raya Natal (BI-RTGS Closed)', 1, 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'BI Calendar 2026', @Now, @SeedBy);
END;

-- 8. Seed Default S-INVEST & OJK Fee Setup (4-decimal OJKFeePercent)
IF NOT EXISTS (SELECT 1 FROM dbo.MI_SinvestFeeSetups WHERE EffectiveFrom = '2026-01-01' AND FundId IS NULL AND IsDeleted = 0)
BEGIN
    INSERT INTO dbo.MI_SinvestFeeSetups
        (Id, DocumentNumber, EffectiveFrom, FundId, FundLabel,
         SinvestMoneyMarketFeePercent, SinvestBondFeePercent, SinvestEquityFeePercent, SInvestFeeDays, OJKFeePercent,
         ApprovalStatus, CurrentStepOrder, TotalSteps, SubmittedAt, SubmittedBy, FinalizedAt, FinalizedBy, StatusRemarks, CreatedAt, CreatedBy)
    VALUES
        (NEWID(), 'SIN-202601-0001', '2026-01-01', NULL, 'Global Default (All Funds)',
         0.0050, 0.0100, 0.0150, 365, 0.0450,
         2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Default KSEI S-INVEST & OJK Levy 2026', @Now, @SeedBy);
END;
