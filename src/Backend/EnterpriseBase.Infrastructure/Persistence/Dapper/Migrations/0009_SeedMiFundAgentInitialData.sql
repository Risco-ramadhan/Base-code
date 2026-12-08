-- =============================================================================
-- Migration 0009: Product MI v2 — Initial Reference Seed Data (Sub 4: Fund & Agent)
-- Idempotent, Approved (ApprovalStatus = 2), using 202601 DocumentNumbers
-- =============================================================================

DECLARE @Now DATETIME2 = SYSUTCDATETIME();
DECLARE @SeedBy NVARCHAR(150) = N'system-seed';

DECLARE @CurIDR   UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM dbo.MI_Currencies WHERE Code = 'IDR' AND IsDeleted = 0);
DECLARE @CustBca  UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM dbo.MI_BankBranches WHERE Code = 'BCA-CUST' AND IsDeleted = 0);
DECLARE @BrnBca   UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM dbo.MI_BankBranches WHERE Code = 'BCA-OPR' AND IsDeleted = 0);
DECLARE @CpMirae  UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM dbo.MI_Counterparts WHERE Code = 'MIRAE' AND IsDeleted = 0);
DECLARE @IdxIHSG  UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM dbo.MI_Indices WHERE Code = 'IHSG' AND IsDeleted = 0);
DECLARE @IdxIBX   UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM dbo.MI_Indices WHERE Code = 'INDOBEX' AND IsDeleted = 0);

-- 1. Seed Sub 4 MasterValues Categories
IF NOT EXISTS (SELECT 1 FROM dbo.MI_MasterValues WHERE CategoryCode = 'FundCategory' AND Code = 'RDPT' AND IsDeleted = 0)
BEGIN
    INSERT INTO dbo.MI_MasterValues
        (Id, DocumentNumber, CategoryCode, SubType, Code, ParentCode, DescOne, DescTwo, DescThree, Priority, Score, IsHighRisk, FrontCode, FrontSync,
         ApprovalStatus, CurrentStepOrder, TotalSteps, SubmittedAt, SubmittedBy, FinalizedAt, FinalizedBy, StatusRemarks, CreatedAt, CreatedBy)
    VALUES
        -- FundCategory
        (NEWID(), 'MVR-202601-0301', 'FundCategory', NULL, 'RDPU', NULL, 'Reksa Dana Pasar Uang (Money Market)', NULL, NULL, 1, NULL, 0, 'MM', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub4 Seed', @Now, @SeedBy),
        (NEWID(), 'MVR-202601-0302', 'FundCategory', NULL, 'RDPT', NULL, 'Reksa Dana Pendapatan Tetap (Fixed Income)', NULL, NULL, 2, NULL, 0, 'FI', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub4 Seed', @Now, @SeedBy),
        (NEWID(), 'MVR-202601-0303', 'FundCategory', NULL, 'RDS',  NULL, 'Reksa Dana Saham (Equity)', NULL, NULL, 3, NULL, 1, 'EQ', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub4 Seed', @Now, @SeedBy),
        (NEWID(), 'MVR-202601-0304', 'FundCategory', NULL, 'RDC',  NULL, 'Reksa Dana Campuran (Balanced)', NULL, NULL, 4, NULL, 0, 'BL', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub4 Seed', @Now, @SeedBy),
        (NEWID(), 'MVR-202601-0305', 'FundCategory', NULL, 'RDPTK',NULL, 'Reksa Dana Terproteksi (Protected)', NULL, NULL, 5, NULL, 0, 'PR', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub4 Seed', @Now, @SeedBy),
        -- FundType
        (NEWID(), 'MVR-202601-0306', 'FundType', NULL, 'OpenEnd',   NULL, 'Open-End Mutual Fund', NULL, NULL, 1, NULL, 0, 'OE', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub4 Seed', @Now, @SeedBy),
        (NEWID(), 'MVR-202601-0307', 'FundType', NULL, 'ClosedEnd', NULL, 'Closed-End / Protected Fund', NULL, NULL, 2, NULL, 0, 'CE', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub4 Seed', @Now, @SeedBy),
        (NEWID(), 'MVR-202601-0308', 'FundType', NULL, 'Discretionary', NULL, 'Kontrak Pengelolaan Dana (KPD)', NULL, NULL, 3, NULL, 0, 'KPD', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub4 Seed', @Now, @SeedBy),
        -- FundTypeInternal
        (NEWID(), 'MVR-202601-0309', 'FundTypeInternal', NULL, 'MutualFund', NULL, '1 — Mutual Fund (Public/Retail)', NULL, NULL, 1, NULL, 0, 'MF', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub4 Seed', @Now, @SeedBy),
        (NEWID(), 'MVR-202601-0310', 'FundTypeInternal', NULL, 'KPD',        NULL, '2 — KPD (Mandat Kontrak)', NULL, NULL, 2, NULL, 0, 'KPD', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub4 Seed', @Now, @SeedBy),
        -- MFeeMethod
        (NEWID(), 'MVR-202601-0311', 'MFeeMethod', NULL, 'MarkToMarket', NULL, 'Mark to Market (Daily NAV)', NULL, NULL, 1, NULL, 0, 'MTM', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub4 Seed', @Now, @SeedBy),
        (NEWID(), 'MVR-202601-0312', 'MFeeMethod', NULL, 'Nav1000',      NULL, 'NAV 1,000 Fixed Par', NULL, NULL, 2, NULL, 0, 'N1K', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub4 Seed', @Now, @SeedBy),
        -- SharingFeeCalculation
        (NEWID(), 'MVR-202601-0313', 'SharingFeeCalculation', NULL, 'ManagementFee', NULL, 'Management Fee Calculation', NULL, NULL, 1, NULL, 0, 'MF', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub4 Seed', @Now, @SeedBy),
        (NEWID(), 'MVR-202601-0314', 'SharingFeeCalculation', NULL, 'AumCalculation',NULL, 'AUM Calculation', NULL, NULL, 2, NULL, 0, 'AUM', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub4 Seed', @Now, @SeedBy),
        -- ClosePriceMethodIBPA
        (NEWID(), 'MVR-202601-0315', 'ClosePriceMethodIBPA', NULL, 'FairPrice', NULL, 'IBPA Fair Market Price', NULL, NULL, 1, NULL, 0, 'FP', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub4 Seed', @Now, @SeedBy),
        (NEWID(), 'MVR-202601-0316', 'ClosePriceMethodIBPA', NULL, 'MidPrice',  NULL, 'IBPA Mid Price', NULL, NULL, 2, NULL, 0, 'MP', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub4 Seed', @Now, @SeedBy),
        -- UnitRegistryAccountType
        (NEWID(), 'MVR-202601-0317', 'UnitRegistryAccountType', NULL, 'Operating',   NULL, 'Operating / Investment Account', NULL, NULL, 1, NULL, 0, 'OPR', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub4 Seed', @Now, @SeedBy),
        (NEWID(), 'MVR-202601-0318', 'UnitRegistryAccountType', NULL, 'Subscription',NULL, 'Subscription Escrow Account', NULL, NULL, 2, NULL, 0, 'SUB', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub4 Seed', @Now, @SeedBy),
        (NEWID(), 'MVR-202601-0319', 'UnitRegistryAccountType', NULL, 'Redemption',  NULL, 'Redemption Disbursement Account', NULL, NULL, 3, NULL, 0, 'RED', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub4 Seed', @Now, @SeedBy),
        -- AgentFeeTrxType
        (NEWID(), 'MVR-202601-0320', 'AgentFeeTrxType', NULL, 'ManagementFee', NULL, 'Sharing Management Fee', NULL, NULL, 1, NULL, 0, 'MGT', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub4 Seed', @Now, @SeedBy),
        (NEWID(), 'MVR-202601-0321', 'AgentFeeTrxType', NULL, 'Subscription',  NULL, 'Subscription Selling Fee', NULL, NULL, 2, NULL, 0, 'SUB', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub4 Seed', @Now, @SeedBy),
        (NEWID(), 'MVR-202601-0322', 'AgentFeeTrxType', NULL, 'Redemption',    NULL, 'Redemption Fee Sharing', NULL, NULL, 3, NULL, 0, 'RED', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub4 Seed', @Now, @SeedBy),
        (NEWID(), 'MVR-202601-0323', 'AgentFeeTrxType', NULL, 'Switching',     NULL, 'Switching Fee Sharing', NULL, NULL, 4, NULL, 0, 'SWC', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub4 Seed', @Now, @SeedBy),
        -- AgentFeeType
        (NEWID(), 'MVR-202601-0324', 'AgentFeeType', NULL, 'Tiering',      NULL, 'Tiering (% by AUM Range)', NULL, NULL, 1, NULL, 0, 'TR', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub4 Seed', @Now, @SeedBy),
        (NEWID(), 'MVR-202601-0325', 'AgentFeeType', NULL, 'Progressive',  NULL, 'Progressive (% by AUM Tier)', NULL, NULL, 2, NULL, 0, 'PR', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub4 Seed', @Now, @SeedBy),
        (NEWID(), 'MVR-202601-0326', 'AgentFeeType', NULL, 'FlatPercent',  NULL, 'Flat Percentage', NULL, NULL, 3, NULL, 0, 'FP', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub4 Seed', @Now, @SeedBy),
        (NEWID(), 'MVR-202601-0327', 'AgentFeeType', NULL, 'FlatAmount',   NULL, 'Flat Fixed Amount', NULL, NULL, 4, NULL, 0, 'FA', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub4 Seed', @Now, @SeedBy),
        (NEWID(), 'MVR-202601-0328', 'AgentFeeType', NULL, 'Amortization', NULL, 'Amortized Fee Amount', NULL, NULL, 5, NULL, 0, 'AM', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub4 Seed', @Now, @SeedBy),
        -- BusinessTypeAgent
        (NEWID(), 'MVR-202601-0329', 'BusinessTypeAgent', NULL, 'Bank',        NULL, 'Bank APERD', NULL, NULL, 1, NULL, 0, 'BNK', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub4 Seed', @Now, @SeedBy),
        (NEWID(), 'MVR-202601-0330', 'BusinessTypeAgent', NULL, 'Fintech',     NULL, 'Digital / Fintech APERD', NULL, NULL, 2, NULL, 0, 'FIN', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub4 Seed', @Now, @SeedBy),
        (NEWID(), 'MVR-202601-0331', 'BusinessTypeAgent', NULL, 'DirectSales', NULL, 'Internal Direct Sales', NULL, NULL, 3, NULL, 0, 'DIR', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub4 Seed', @Now, @SeedBy),
        -- SDIClientType
        (NEWID(), 'MVR-202601-0332', 'SDIClientType', NULL, 'APERD',     NULL, 'External APERD Institution', NULL, NULL, 1, NULL, 0, 'AP', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub4 Seed', @Now, @SeedBy),
        (NEWID(), 'MVR-202601-0333', 'SDIClientType', NULL, 'Direct',    NULL, 'Direct Marketing Team', NULL, NULL, 2, NULL, 0, 'DM', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub4 Seed', @Now, @SeedBy),
        -- CustodiFeeSetupType
        (NEWID(), 'MVR-202601-0334', 'CustodiFeeSetupType', NULL, 'CustodyFee', NULL, 'Custodian Bank Fee', NULL, NULL, 1, NULL, 0, 'CF', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub4 Seed', @Now, @SeedBy),
        (NEWID(), 'MVR-202601-0335', 'CustodiFeeSetupType', NULL, 'TaxFee',     NULL, 'Other / Tax Administration Fee', NULL, NULL, 2, NULL, 0, 'TF', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub4 Seed', @Now, @SeedBy),
        -- AccruedInterestCalculation
        (NEWID(), 'MVR-202601-0336', 'AccruedInterestCalculation', NULL, 'DailyNet',   NULL, 'Daily Net Accrued Interest', NULL, NULL, 1, NULL, 0, 'DN', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub4 Seed', @Now, @SeedBy),
        (NEWID(), 'MVR-202601-0337', 'AccruedInterestCalculation', NULL, 'DailyGross', NULL, 'Daily Gross Accrued Interest', NULL, NULL, 2, NULL, 0, 'DG', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub4 Seed', @Now, @SeedBy);
END;

-- Deterministic GUIDs for Sub 4 Seed Data
DECLARE @FundRDPT UNIQUEIDENTIFIER = '70000000-0000-0000-0000-000000000001';
DECLARE @FundRDS  UNIQUEIDENTIFIER = '70000000-0000-0000-0000-000000000002';
DECLARE @FundKPD  UNIQUEIDENTIFIER = '70000000-0000-0000-0000-000000000003';

DECLARE @AgGroup  UNIQUEIDENTIFIER = '71000000-0000-0000-0000-000000000001';
DECLARE @AgBca    UNIQUEIDENTIFIER = '71000000-0000-0000-0000-000000000002';
DECLARE @AgFin    UNIQUEIDENTIFIER = '71000000-0000-0000-0000-000000000003';

DECLARE @FeeRDPT  UNIQUEIDENTIFIER = '72000000-0000-0000-0000-000000000001';

-- 2. Seed Funds
IF NOT EXISTS (SELECT 1 FROM dbo.MI_Funds WHERE Code = 'RDPT-CORE' AND IsDeleted = 0) AND @CurIDR IS NOT NULL
BEGIN
    INSERT INTO dbo.MI_Funds
        (Id, DocumentNumber, Code, Name, CurrencyId, FundTypeCode, FundCategoryCode, FundTypeInternalCode,
         BankBranchId, CounterpartId, EffectiveDate, IssueDate, MaturityDate, Npwp, OjkLetter, MaxUnits, InitialNav,
         SinvestCode, FundSid, SafekeepingAccountNo, MFeeMethod, SharingFeeCalculation, DefaultPaymentDate, ClosePriceMethodIbpa, EntryApproveTimeCutoff,
         KpdNoContract, KpdDateFromContract, KpdDateToContract,
         NavRoundingMode, NavDecimalPlaces, UnitRoundingMode, UnitDecimalPlaces,
         SubscriptionFeePercent, RedemptionFeePercent, SwitchingFeePercent, MinSubs, SubsequentAmount, MinBalRedsAmt,
         BitNeedRecon, BitSinvestFee, BitAllowSwitching, BitPartialRedemption, Remarks,
         ApprovalStatus, CurrentStepOrder, TotalSteps, SubmittedAt, SubmittedBy, FinalizedAt, FinalizedBy, StatusRemarks, CreatedAt, CreatedBy)
    VALUES
        (@FundRDPT, 'FND-202601-0001', 'RDPT-CORE', 'Reksa Dana Pendapatan Tetap Core Bond', @CurIDR, 'OpenEnd', 'RDPT', 'MutualFund',
         @CustBca, @CpMirae, '2022-01-10', '2022-01-15', NULL, '01.234.567.8-011.000', 'S-101/PM.21/2022', 10000000000, 1000,
         'MI002FISCORE001', 'IDD010120220001', 'SK-BCA-RDPT-001', 'MarkToMarket', 'ManagementFee', 7, 'FairPrice', '13:00',
         NULL, NULL, NULL,
         'Normal', 4, 'Normal', 4,
         1.00, 1.00, 0.50, 100000, 100000, 50000,
         1, 1, 1, 1, 'Core Fixed Income Fund seed',
         2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial seed', @Now, @SeedBy),

        (@FundRDS, 'FND-202601-0002', 'RDS-CORE', 'Reksa Dana Saham Core Equity', @CurIDR, 'OpenEnd', 'RDS', 'MutualFund',
         @CustBca, @CpMirae, '2022-03-01', '2022-03-10', NULL, '01.234.567.8-012.000', 'S-205/PM.21/2022', 5000000000, 1000,
         'MI002EQSCORE002', 'IDD010320220002', 'SK-BCA-RDS-002', 'MarkToMarket', 'ManagementFee', 7, 'FairPrice', '13:00',
         NULL, NULL, NULL,
         'Normal', 4, 'Normal', 4,
         2.00, 1.00, 1.00, 100000, 100000, 50000,
         1, 1, 1, 1, 'Core Equity Fund seed',
         2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial seed', @Now, @SeedBy),

        (@FundKPD, 'FND-202601-0003', 'KPD-GOV', 'KPD Mandat Obligasi Pemerintah 2026', @CurIDR, 'Discretionary', 'RDPT', 'KPD',
         @CustBca, NULL, '2025-01-02', '2025-01-02', '2028-01-02', '01.234.567.8-013.000', 'KPD-2025-001', 1000000000, 1000,
         'MI002KPDGOV003', 'IDD010120250003', 'SK-BCA-KPD-003', 'MarkToMarket', 'AumCalculation', 3, 'FairPrice', '14:00',
         'PKS-KPD/2025/001', '2025-01-02', '2028-01-02',
         'Normal', 4, 'Normal', 4,
         0.00, 0.00, 0.00, 10000000000, 1000000000, 0,
         1, 0, 0, 1, 'Discretionary KPD mandate seed',
         2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial seed', @Now, @SeedBy);
END;

-- 3. Seed Selling Agents (2-Level Tree: Group -> Bank APERD & Fintech APERD)
IF NOT EXISTS (SELECT 1 FROM dbo.MI_Agents WHERE Code = 'GRP-APERD' AND IsDeleted = 0)
BEGIN
    INSERT INTO dbo.MI_Agents
        (Id, DocumentNumber, Code, Name, TypeCode, BusinessType, MFeeMethod, SharingFeeCalculation, AgentFeePercent,
         Email, Phone, NpwpNo, ParentAgentId, ParentEffectiveDate, HierarchyLevel, IsGroup, Depth,
         BitIsAgentBank, EnableTransaction, BitPpn, BitPph23, Pph23Percent, JoinDate, WaperdNo, WaperdExpiredDate, Description,
         ApprovalStatus, CurrentStepOrder, TotalSteps, SubmittedAt, SubmittedBy, FinalizedAt, FinalizedBy, StatusRemarks, CreatedAt, CreatedBy)
    VALUES
        (@AgGroup, 'AGN-202601-0001', 'GRP-APERD', 'National Distribution APERD Group', 'APERD', 'Bank', 'MarkToMarket', 'ManagementFee', 0,
         'dist-group@productmi.local', '(021) 500-1000', '01.999.000.1-011.000', NULL, '2025-01-01', 1, 1, 0,
         0, 1, 1, 1, 2.00, '2025-01-01', NULL, NULL, 'Top-level APERD distribution umbrella group',
         2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial seed', @Now, @SeedBy),

        (@AgBca, 'AGN-202601-0002', 'BCA-APERD', 'PT Bank Central Asia Tbk (Wealth APERD)', 'APERD', 'Bank', 'MarkToMarket', 'ManagementFee', 0.50,
         'wealth.aperd@bca.co.id', '(021) 235-8800', '01.308.449.6-091.000', @AgGroup, '2025-01-01', 2, 0, 1,
         1, 1, 1, 1, 2.00, '2025-01-01', 'WAPERD-BCA-001', '2028-12-31', 'Bank APERD distribution partner',
         2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial seed', @Now, @SeedBy),

        (@AgFin, 'AGN-202601-0003', 'BIBIT-APERD', 'PT Bibit Tumbuh Bersama (Digital APERD)', 'APERD', 'Fintech', 'MarkToMarket', 'ManagementFee', 0.45,
         'ops@bibit.id', '(021) 508-6423', '02.888.123.4-011.000', @AgGroup, '2025-02-01', 2, 0, 1,
         0, 1, 1, 1, 2.00, '2025-02-01', 'WAPERD-FIN-002', '2028-06-30', 'Digital Fintech APERD partner',
         2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial seed', @Now, @SeedBy);
END;

-- 4. Seed Fund Fee + Child Tiers/Other Fees & BackLoad Setup
IF NOT EXISTS (SELECT 1 FROM dbo.MI_FundFees WHERE DocumentNumber = 'FFE-202601-0001' AND IsDeleted = 0) AND EXISTS (SELECT 1 FROM dbo.MI_Funds WHERE Id = @FundRDPT)
BEGIN
    INSERT INTO dbo.MI_FundFees
        (Id, DocumentNumber, FundId, EffectiveDate, DateOfPayment, ManagementFeePercent, CustodiFeePercent, AuditFeeAmount, SwitchingFeePercent, MovementFeeAmount,
         BitActDivDays, ManagementFeeDays, CustodiFeeDays, SinvestFeeDays, BitPendingSubscription, BitPendingRedemption, BitPendingSwitchIn,
         CbestEquityAmount, CbestCorpBondAmount, CbestGovBondAmount, AccruedInterestCalculation, TaxInterestDeposit, Memo,
         ApprovalStatus, CurrentStepOrder, TotalSteps, SubmittedAt, SubmittedBy, FinalizedAt, FinalizedBy, StatusRemarks, CreatedAt, CreatedBy)
    VALUES
        (@FeeRDPT, 'FFE-202601-0001', @FundRDPT, '2026-01-01', 5, 1.50, 0.15, 25000000, 0.50, 0,
         1, 365, 365, 365, 1, 0, 0,
         0, 25000, 15000, 'DailyNet', 1, 'Standard 2026 Core Bond fee schedule',
         2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial seed', @Now, @SeedBy);

    INSERT INTO dbo.MI_FundFeeTiers (Id, FundFeeId, FeeType, EffectiveDate, RangeFrom, RangeTo, MiFeePercent, MiFeeAmount, Remarks, CreatedAt, CreatedBy)
    VALUES
        (NEWID(), @FeeRDPT, 'Tiering', '2026-01-01', 0, 500000000000, 1.50, 0, 'AUM 0 - 500B', @Now, @SeedBy),
        (NEWID(), @FeeRDPT, 'Tiering', '2026-01-01', 500000000001, NULL, 1.25, 0, 'AUM > 500B', @Now, @SeedBy);

    INSERT INTO dbo.MI_FundOtherFeeSetups (Id, FundFeeId, CustodiFeeType, ValueType, FeeType, EffectiveDate, AumFrom, AumTo, FeePercent, FeeAmount, FeeDays, BitActDivDays, Remarks, CreatedAt, CreatedBy)
    VALUES
        (NEWID(), @FeeRDPT, 'CustodyFee', 'Percent', 'Flat', '2026-01-01', 0, NULL, 0.15, 0, 365, 1, 'Standard BCA Custodian fee', @Now, @SeedBy);
END;

IF NOT EXISTS (SELECT 1 FROM dbo.MI_BackLoadSetups WHERE DocumentNumber = 'BKL-202601-0001' AND IsDeleted = 0) AND EXISTS (SELECT 1 FROM dbo.MI_Funds WHERE Id = @FundRDPT)
BEGIN
    INSERT INTO dbo.MI_BackLoadSetups
        (Id, DocumentNumber, EffectiveDate, FundId, AgentId, HoldingPeriodDays, MinimumSubs, RedempFeePercent, Remarks,
         ApprovalStatus, CurrentStepOrder, TotalSteps, SubmittedAt, SubmittedBy, FinalizedAt, FinalizedBy, StatusRemarks, CreatedAt, CreatedBy)
    VALUES
        (NEWID(), 'BKL-202601-0001', '2026-01-01', @FundRDPT, @AgBca, 365, 10000000, 1.00, 'Redemption < 1 year incurs 1% back-end load',
         2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial seed', @Now, @SeedBy);
END;

-- 5. Seed Fund Index & Composite Benchmark Setup
IF NOT EXISTS (SELECT 1 FROM dbo.MI_FundIndices WHERE DocumentNumber = 'FIX-202601-0001' AND IsDeleted = 0) AND @IdxIBX IS NOT NULL AND @IdxIHSG IS NOT NULL
BEGIN
    INSERT INTO dbo.MI_FundIndices (Id, DocumentNumber, FundId, IndexId, IsPrimary, Remarks, ApprovalStatus, CurrentStepOrder, TotalSteps, SubmittedAt, SubmittedBy, FinalizedAt, FinalizedBy, StatusRemarks, CreatedAt, CreatedBy)
    VALUES
        (NEWID(), 'FIX-202601-0001', @FundRDPT, @IdxIBX,  1, 'Primary Fixed Income Benchmark', 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial seed', @Now, @SeedBy),
        (NEWID(), 'FIX-202601-0002', @FundRDS,  @IdxIHSG, 1, 'Primary Equity Benchmark',       2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial seed', @Now, @SeedBy);

    INSERT INTO dbo.MI_FundIndexSetups (Id, DocumentNumber, EffectiveDate, FundId, IndexId, WeightPercent, TaxPercent, AdditionalPercent, Remarks, ApprovalStatus, CurrentStepOrder, TotalSteps, SubmittedAt, SubmittedBy, FinalizedAt, FinalizedBy, StatusRemarks, CreatedAt, CreatedBy)
    VALUES
        (NEWID(), 'FIS-202601-0001', '2026-01-01', @FundRDPT, @IdxIBX,  100.0000, 10.0000, 0.0000, '100% INDOBEX Net Benchmark', 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial seed', @Now, @SeedBy),
        (NEWID(), 'FIS-202601-0002', '2026-01-01', @FundRDS,  @IdxIHSG, 100.0000,  0.0000, 0.0000, '100% IHSG Benchmark',        2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial seed', @Now, @SeedBy);
END;

-- 6. Seed Fund Cash References, Switching Matrix, APERD Cut-Off & Agent Fee Setup
IF NOT EXISTS (SELECT 1 FROM dbo.MI_FundCashRefs WHERE Code = 'RDPT-BCA-OPR' AND IsDeleted = 0) AND @BrnBca IS NOT NULL AND @CurIDR IS NOT NULL
BEGIN
    INSERT INTO dbo.MI_FundCashRefs
        (Id, DocumentNumber, Code, Name, FundId, AccountType, CurrencyId, BankBranchId, BankAccountNo, BankAccountName, SafeKeepingAccountNo, AgentId, FundJournalAccountLabel,
         IsPublic, IsDefaultInvestment, DefaultAutoDebit, Remarks,
         ApprovalStatus, CurrentStepOrder, TotalSteps, SubmittedAt, SubmittedBy, FinalizedAt, FinalizedBy, StatusRemarks, CreatedAt, CreatedBy)
    VALUES
        (NEWID(), 'FCR-202601-0001', 'RDPT-BCA-OPR', 'RDPT Core Bond — BCA Operating Account', @FundRDPT, 'Operating', @CurIDR, @BrnBca, '206-880-1001', 'RDPT CORE BOND', 'SK-BCA-RDPT-001', NULL, '110101 - Cash in Bank IDR',
         1, 1, 0, 'Primary settlement & investment account',
         2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial seed', @Now, @SeedBy),

        (NEWID(), 'FCR-202601-0002', 'RDPT-BCA-SUB', 'RDPT Core Bond — BCA Subscription Escrow', @FundRDPT, 'Subscription', @CurIDR, @BrnBca, '206-880-1002', 'RDPT CORE BOND SUBS', NULL, @AgBca, '110102 - Subscription Escrow IDR',
         1, 0, 1, 'Subscription escrow via BCA APERD',
         2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial seed', @Now, @SeedBy);
END;

IF NOT EXISTS (SELECT 1 FROM dbo.MI_SwitchingFunds WHERE DocumentNumber = 'SWF-202601-0001' AND IsDeleted = 0) AND EXISTS (SELECT 1 FROM dbo.MI_Funds WHERE Id = @FundRDPT)
BEGIN
    INSERT INTO dbo.MI_SwitchingFunds (Id, DocumentNumber, FundFromId, FundToId, SwitchType, Remarks, ApprovalStatus, CurrentStepOrder, TotalSteps, SubmittedAt, SubmittedBy, FinalizedAt, FinalizedBy, StatusRemarks, CreatedAt, CreatedBy)
    VALUES
        (NEWID(), 'SWF-202601-0001', @FundRDPT, @FundRDS,  'APERD', 'Allow switching RDPT -> RDS via APERD', 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial seed', @Now, @SeedBy),
        (NEWID(), 'SWF-202601-0002', @FundRDS,  @FundRDPT, 'APERD', 'Allow switching RDS -> RDPT via APERD', 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial seed', @Now, @SeedBy);
END;

IF NOT EXISTS (SELECT 1 FROM dbo.MI_CutOffDateAperdDscs WHERE DocumentNumber = 'CUT-202601-0001' AND IsDeleted = 0) AND EXISTS (SELECT 1 FROM dbo.MI_Agents WHERE Id = @AgBca)
BEGIN
    INSERT INTO dbo.MI_CutOffDateAperdDscs (Id, DocumentNumber, CutoffDate, AgentId, FundId, Remarks, ApprovalStatus, CurrentStepOrder, TotalSteps, SubmittedAt, SubmittedBy, FinalizedAt, FinalizedBy, StatusRemarks, CreatedAt, CreatedBy)
    VALUES
        (NEWID(), 'CUT-202601-0001', '2026-01-31', @AgBca, @FundRDPT, 'Monthly DSC Cut-off BCA APERD', 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial seed', @Now, @SeedBy);
END;

IF NOT EXISTS (SELECT 1 FROM dbo.MI_AgentFeeSetups WHERE DocumentNumber = 'AFS-202601-0001' AND IsDeleted = 0) AND EXISTS (SELECT 1 FROM dbo.MI_Agents WHERE Id = @AgBca)
BEGIN
    INSERT INTO dbo.MI_AgentFeeSetups
        (Id, DocumentNumber, EffectiveDate, FundId, AgentId, TypeTrx, FeeType, RangeFrom, RangeTo, MiFeePercent, MiFeeAmount, OjkFee, PksNumber, MinimumDays, Remarks,
         ApprovalStatus, CurrentStepOrder, TotalSteps, SubmittedAt, SubmittedBy, FinalizedAt, FinalizedBy, StatusRemarks, CreatedAt, CreatedBy)
    VALUES
        (NEWID(), 'AFS-202601-0001', '2026-01-01', @FundRDPT, @AgBca, 'ManagementFee', 'FlatPercent', 0, NULL, 0.50, 0, 0, 'PKS/APERD/BCA/2026', 0, '50 bps sharing management fee',
         2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial seed', @Now, @SeedBy);
END;
