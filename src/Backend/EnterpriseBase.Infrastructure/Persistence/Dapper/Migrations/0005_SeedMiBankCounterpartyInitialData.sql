-- =============================================================================
-- Migration 0005: Product MI v2 — Initial Reference Seed Data (Sub 2: Bank & Counterparty)
-- Idempotent, Approved (ApprovalStatus = 2), using 202601 DocumentNumbers
-- =============================================================================

DECLARE @Now DATETIME2 = SYSUTCDATETIME();
DECLARE @SeedBy NVARCHAR(150) = N'system-seed';

DECLARE @CurIDR UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM dbo.MI_Currencies WHERE Code = 'IDR' AND IsDeleted = 0);
DECLARE @CurUSD UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM dbo.MI_Currencies WHERE Code = 'USD' AND IsDeleted = 0);
DECLARE @MktIDX UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM dbo.MI_Markets WHERE Code = 'IDX' AND IsDeleted = 0);

-- 1. Seed Additional MI_MasterValues Categories for Sub 2
IF NOT EXISTS (SELECT 1 FROM dbo.MI_MasterValues WHERE CategoryCode = 'RoundingMode' AND Code = 'Normal' AND IsDeleted = 0)
BEGIN
    INSERT INTO dbo.MI_MasterValues
        (Id, DocumentNumber, CategoryCode, SubType, Code, ParentCode, DescOne, DescTwo, DescThree, Priority, Score, IsHighRisk, FrontCode, FrontSync,
         ApprovalStatus, CurrentStepOrder, TotalSteps, SubmittedAt, SubmittedBy, FinalizedAt, FinalizedBy, StatusRemarks, CreatedAt, CreatedBy)
    VALUES
        -- RoundingMode
        (NEWID(), 'MVR-202601-0101', 'RoundingMode', NULL, 'Normal', NULL, 'Standard Half-Up Rounding', NULL, NULL, 1, NULL, 0, '1', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub2 Seed', @Now, @SeedBy),
        (NEWID(), 'MVR-202601-0102', 'RoundingMode', NULL, 'RoundUp', NULL, 'Round Up (Ceiling)', NULL, NULL, 2, NULL, 0, '2', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub2 Seed', @Now, @SeedBy),
        (NEWID(), 'MVR-202601-0103', 'RoundingMode', NULL, 'RoundDown', NULL, 'Round Down (Floor / Truncate)', NULL, NULL, 3, NULL, 0, '3', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub2 Seed', @Now, @SeedBy),
        -- BankCustodianType
        (NEWID(), 'MVR-202601-0104', 'BankCustodianType', NULL, 'BankAccount', NULL, 'Bank Account (Treasury / Deposito)', NULL, NULL, 1, NULL, 0, '1', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub2 Seed', @Now, @SeedBy),
        (NEWID(), 'MVR-202601-0105', 'BankCustodianType', NULL, 'Custodian', NULL, 'Bank Custodian', NULL, NULL, 2, NULL, 0, '2', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub2 Seed', @Now, @SeedBy),
        -- InterestDaysType
        (NEWID(), 'MVR-202601-0106', 'InterestDaysType', NULL, 'Actual365', NULL, 'Actual / 365', NULL, NULL, 1, NULL, 0, '1', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub2 Seed', @Now, @SeedBy),
        (NEWID(), 'MVR-202601-0107', 'InterestDaysType', NULL, 'Actual360', NULL, 'Actual / 360', NULL, NULL, 2, NULL, 0, '2', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub2 Seed', @Now, @SeedBy),
        (NEWID(), 'MVR-202601-0108', 'InterestDaysType', NULL, 'ActualActual', NULL, 'Actual / Actual', NULL, NULL, 3, NULL, 0, '3', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub2 Seed', @Now, @SeedBy),
        (NEWID(), 'MVR-202601-0109', 'InterestDaysType', NULL, '30360', NULL, '30 / 360', NULL, NULL, 4, NULL, 0, '4', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub2 Seed', @Now, @SeedBy),
        -- InterestPaymentType
        (NEWID(), 'MVR-202601-0110', 'InterestPaymentType', NULL, 'Maturity', NULL, 'On Maturity Date', NULL, NULL, 1, NULL, 0, '1', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub2 Seed', @Now, @SeedBy),
        (NEWID(), 'MVR-202601-0111', 'InterestPaymentType', NULL, 'Monthly', NULL, 'Monthly Anniversary', NULL, NULL, 2, NULL, 0, '2', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub2 Seed', @Now, @SeedBy),
        (NEWID(), 'MVR-202601-0112', 'InterestPaymentType', NULL, 'EndOfMonth', NULL, 'End of Month', NULL, NULL, 3, NULL, 0, '3', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub2 Seed', @Now, @SeedBy),
        (NEWID(), 'MVR-202601-0113', 'InterestPaymentType', NULL, 'FixedDate', NULL, 'Fixed Specific Day of Month', NULL, NULL, 4, NULL, 0, '4', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub2 Seed', @Now, @SeedBy),
        -- PaymentModeOnMaturity
        (NEWID(), 'MVR-202601-0114', 'PaymentModeOnMaturity', NULL, 'Normal', NULL, 'Standard Transfer to Account', NULL, NULL, 1, NULL, 0, '1', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub2 Seed', @Now, @SeedBy),
        (NEWID(), 'MVR-202601-0115', 'PaymentModeOnMaturity', NULL, 'ARO', NULL, 'Auto Roll Over (Principal)', NULL, NULL, 2, NULL, 0, '2', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub2 Seed', @Now, @SeedBy),
        (NEWID(), 'MVR-202601-0116', 'PaymentModeOnMaturity', NULL, 'AROPlusInterest', NULL, 'Auto Roll Over (Principal + Interest)', NULL, NULL, 3, NULL, 0, '3', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub2 Seed', @Now, @SeedBy),
        -- FundFeeType
        (NEWID(), 'MVR-202601-0117', 'FundFeeType', NULL, 'Flat', NULL, 'Flat Rate', NULL, NULL, 1, NULL, 0, '1', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub2 Seed', @Now, @SeedBy),
        (NEWID(), 'MVR-202601-0118', 'FundFeeType', NULL, 'Tiering', NULL, 'Tiering (Balance / Volume Range)', NULL, NULL, 2, NULL, 0, '2', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub2 Seed', @Now, @SeedBy),
        -- CounterpartType
        (NEWID(), 'MVR-202601-0119', 'CounterpartType', NULL, 'Broker', NULL, 'Equity / Securities Broker', NULL, NULL, 1, NULL, 0, 'BRK', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub2 Seed', @Now, @SeedBy),
        (NEWID(), 'MVR-202601-0120', 'CounterpartType', NULL, 'Dealer', NULL, 'Fixed Income / Bond Dealer', NULL, NULL, 2, NULL, 0, 'DLR', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub2 Seed', @Now, @SeedBy),
        (NEWID(), 'MVR-202601-0121', 'CounterpartType', NULL, 'MoneyMarket', NULL, 'Money Market Counterparty', NULL, NULL, 3, NULL, 0, 'MM', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub2 Seed', @Now, @SeedBy),
        (NEWID(), 'MVR-202601-0122', 'CounterpartType', NULL, 'APERD', NULL, 'Selling Agent (APERD)', NULL, NULL, 4, NULL, 0, 'APD', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub2 Seed', @Now, @SeedBy),
        -- BoardType
        (NEWID(), 'MVR-202601-0123', 'BoardType', NULL, 'RG', NULL, 'Regular Market (RG)', NULL, NULL, 1, NULL, 0, 'RG', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub2 Seed', @Now, @SeedBy),
        (NEWID(), 'MVR-202601-0124', 'BoardType', NULL, 'NG', NULL, 'Negotiated Market (NG)', NULL, NULL, 2, NULL, 0, 'NG', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub2 Seed', @Now, @SeedBy),
        (NEWID(), 'MVR-202601-0125', 'BoardType', NULL, 'TN', NULL, 'Cash / Tunai Market (TN)', NULL, NULL, 3, NULL, 0, 'TN', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub2 Seed', @Now, @SeedBy),
        -- MVTaxType
        (NEWID(), 'MVR-202601-0126', 'MVTaxType', NULL, 'PPH23', NULL, 'PPh Pasal 23 (2%)', NULL, NULL, 1, NULL, 0, '23', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub2 Seed', @Now, @SeedBy),
        (NEWID(), 'MVR-202601-0127', 'MVTaxType', NULL, 'PPH4_2', NULL, 'PPh Pasal 4 Ayat 2 (Final)', NULL, NULL, 2, NULL, 0, '42', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub2 Seed', @Now, @SeedBy),
        (NEWID(), 'MVR-202601-0128', 'MVTaxType', NULL, 'EXEMPT', NULL, 'Tax Exempt / SKB', NULL, NULL, 3, NULL, 0, '00', 1, 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Sub2 Seed', @Now, @SeedBy);
END;

-- Deterministic GUIDs for Sub 2 Seed Data
DECLARE @HldBBCA UNIQUEIDENTIFIER = '50000000-0000-0000-0000-000000000001';
DECLARE @HldBMRI UNIQUEIDENTIFIER = '50000000-0000-0000-0000-000000000002';
DECLARE @HldBBRI UNIQUEIDENTIFIER = '50000000-0000-0000-0000-000000000003';
DECLARE @HldGOV  UNIQUEIDENTIFIER = '50000000-0000-0000-0000-000000000004';

DECLARE @IssBBCA UNIQUEIDENTIFIER = '51000000-0000-0000-0000-000000000001';
DECLARE @IssBMRI UNIQUEIDENTIFIER = '51000000-0000-0000-0000-000000000002';
DECLARE @IssBBRI UNIQUEIDENTIFIER = '51000000-0000-0000-0000-000000000003';
DECLARE @IssGOV  UNIQUEIDENTIFIER = '51000000-0000-0000-0000-000000000004';

DECLARE @BnkBCA  UNIQUEIDENTIFIER = '52000000-0000-0000-0000-000000000001';
DECLARE @BnkMDR  UNIQUEIDENTIFIER = '52000000-0000-0000-0000-000000000002';
DECLARE @BnkBSI  UNIQUEIDENTIFIER = '52000000-0000-0000-0000-000000000003';
DECLARE @BnkBRI  UNIQUEIDENTIFIER = '52000000-0000-0000-0000-000000000004';

DECLARE @BrnBcaOpr  UNIQUEIDENTIFIER = '53000000-0000-0000-0000-000000000001';
DECLARE @BrnBcaCust UNIQUEIDENTIFIER = '53000000-0000-0000-0000-000000000002';
DECLARE @BrnMdrOpr  UNIQUEIDENTIFIER = '53000000-0000-0000-0000-000000000003';

DECLARE @CtpMirae UNIQUEIDENTIFIER = '54000000-0000-0000-0000-000000000001';
DECLARE @CtpMdr   UNIQUEIDENTIFIER = '54000000-0000-0000-0000-000000000002';
DECLARE @CtpBca   UNIQUEIDENTIFIER = '54000000-0000-0000-0000-000000000003';

-- 2. Seed Holdings
IF NOT EXISTS (SELECT 1 FROM dbo.MI_Holdings WHERE Code = 'GRP-BBCA' AND IsDeleted = 0)
BEGIN
    INSERT INTO dbo.MI_Holdings
        (Id, DocumentNumber, Code, Name, Description,
         ApprovalStatus, CurrentStepOrder, TotalSteps, SubmittedAt, SubmittedBy, FinalizedAt, FinalizedBy, StatusRemarks, CreatedAt, CreatedBy)
    VALUES
        (@HldBBCA, 'HLD-202601-0001', 'GRP-BBCA', 'Djarum / BCA Financial Group', 'Private banking conglomerate group', 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial seed', @Now, @SeedBy),
        (@HldBMRI, 'HLD-202601-0002', 'GRP-BMRI', 'Bank Mandiri BUMN Group', 'State-owned financial services holding', 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial seed', @Now, @SeedBy),
        (@HldBBRI, 'HLD-202601-0003', 'GRP-BBRI', 'BRI Ultra Micro Holding', 'State-owned micro & retail banking group', 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial seed', @Now, @SeedBy),
        (@HldGOV,  'HLD-202601-0004', 'GRP-GOV',  'Government of Republic of Indonesia', 'Sovereign issuer group', 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial seed', @Now, @SeedBy);
END;

-- 3. Seed Issuers
IF NOT EXISTS (SELECT 1 FROM dbo.MI_Issuers WHERE Code = 'BBCA' AND IsDeleted = 0)
BEGIN
    INSERT INTO dbo.MI_Issuers
        (Id, DocumentNumber, Code, Name, HoldingId, Description,
         ApprovalStatus, CurrentStepOrder, TotalSteps, SubmittedAt, SubmittedBy, FinalizedAt, FinalizedBy, StatusRemarks, CreatedAt, CreatedBy)
    VALUES
        (@IssBBCA, 'ISS-202601-0001', 'BBCA',   'PT Bank Central Asia Tbk', @HldBBCA, 'IDX Listed Bank Issuer', 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial seed', @Now, @SeedBy),
        (@IssBMRI, 'ISS-202601-0002', 'BMRI',   'PT Bank Mandiri (Persero) Tbk', @HldBMRI, 'IDX Listed State-Owned Bank', 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial seed', @Now, @SeedBy),
        (@IssBBRI, 'ISS-202601-0003', 'BBRI',   'PT Bank Rakyat Indonesia (Persero) Tbk', @HldBBRI, 'IDX Listed State-Owned Bank', 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial seed', @Now, @SeedBy),
        (@IssGOV,  'ISS-202601-0004', 'INDOGB', 'Pemerintah Republik Indonesia (SUN / SBSN)', @HldGOV, 'Sovereign Bond Issuer', 2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial seed', @Now, @SeedBy);
END;

-- 4. Seed Banks
IF NOT EXISTS (SELECT 1 FROM dbo.MI_Banks WHERE Code = 'BCA' AND IsDeleted = 0)
BEGIN
    INSERT INTO dbo.MI_Banks
        (Id, DocumentNumber, Code, Name, BICode, ClearingCode, RTGSCode, SinvestCode, PTPCodeIDR, PTPCodeUSD, NKPDCode,
         CountryCode, IssuerId, IsSyariah, FeeLLG, FeeRTGS, MinForRTGS, StampDuty,
         JournalRoundingMode, JournalDecimalPlaces, InterestDaysType, InterestPaymentType, PaymentInterestSpecificDay, PaymentModeOnMaturity,
         ApprovalStatus, CurrentStepOrder, TotalSteps, SubmittedAt, SubmittedBy, FinalizedAt, FinalizedBy, StatusRemarks, CreatedAt, CreatedBy)
    VALUES
        (@BnkBCA, 'BNK-202601-0001', 'BCA', 'PT Bank Central Asia Tbk', '014', '0140397', 'CENAIDJA', 'BCA01', 'BCA-IDR', 'BCA-USD', '014',
         'ID', @IssBBCA, 0, 2900.0000, 30000.0000, 100000000.0000, 10000.0000,
         'Normal', 2, 'Actual365', 'Maturity', NULL, 'Normal',
         2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial bank seed', @Now, @SeedBy),
        (@BnkMDR, 'BNK-202601-0002', 'MANDIRI', 'PT Bank Mandiri (Persero) Tbk', '008', '0080017', 'BMRIIDJA', 'MDR01', 'MDR-IDR', 'MDR-USD', '008',
         'ID', @IssBMRI, 0, 2900.0000, 30000.0000, 100000000.0000, 10000.0000,
         'Normal', 2, 'Actual365', 'FixedDate', 25, 'ARO',
         2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial bank seed', @Now, @SeedBy),
        (@BnkBSI, 'BNK-202601-0003', 'BSI', 'PT Bank Syariah Indonesia Tbk', '451', '4510017', 'BSMDIDJA', 'BSI01', 'BSI-IDR', NULL, '451',
         'ID', NULL, 1, 2900.0000, 25000.0000, 100000000.0000, 10000.0000,
         'Normal', 2, 'Actual365', 'Monthly', NULL, 'Normal',
         2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Syariah bank seed', @Now, @SeedBy),
        (@BnkBRI, 'BNK-202601-0004', 'BRI', 'PT Bank Rakyat Indonesia (Persero) Tbk', '002', '0020307', 'BRINIDJA', 'BRI01', 'BRI-IDR', 'BRI-USD', '002',
         'ID', @IssBBRI, 0, 2900.0000, 30000.0000, 100000000.0000, 10000.0000,
         'Normal', 2, 'Actual365', 'Maturity', NULL, 'Normal',
         2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial bank seed', @Now, @SeedBy);
END;

-- 5. Seed Bank Branches + Contacts
IF NOT EXISTS (SELECT 1 FROM dbo.MI_BankBranches WHERE Code = 'BCA-OPR' AND IsDeleted = 0)
BEGIN
    INSERT INTO dbo.MI_BankBranches
        (Id, DocumentNumber, Code, Name, BankId, BranchType, BankAccountNo, BankAccountName, PTPCode, CityName, Address, ContactPerson, InterestDaysType, IsEnabled, IsDefault, Remarks,
         ApprovalStatus, CurrentStepOrder, TotalSteps, SubmittedAt, SubmittedBy, FinalizedAt, FinalizedBy, StatusRemarks, CreatedAt, CreatedBy)
    VALUES
        (@BrnBcaOpr,  'BRN-202601-0001', 'BCA-OPR',  'BCA KCU Sudirman — Treasury', @BnkBCA, 'BankAccount', '035-301-8899', 'PT Product MI Asset Management', 'BCA-SUD', 'Jakarta Selatan', 'Menara BCA, Jl. MH Thamrin No.1, Jakarta', 'Rina Wijaya', 'Actual365', 1, 1, 'Primary operational treasury branch',
         2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial branch seed', @Now, @SeedBy),
        (@BrnBcaCust, 'BRN-202601-0002', 'BCA-CUST', 'BCA Custody Services', @BnkBCA, 'Custodian', 'CUST-BCA-001', 'BCA Securities Services', NULL, 'Jakarta Pusat', 'Menara BCA Lt. 28, Jakarta', 'Arif Budiman', NULL, 1, 0, 'Custodian bank for mutual funds',
         2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial custodian seed', @Now, @SeedBy),
        (@BrnMdrOpr,  'BRN-202601-0003', 'MDR-OPR',  'Mandiri KC Plaza Mandiri', @BnkMDR, 'BankAccount', '102-000-7788990', 'PT Product MI Asset Management', 'MDR-PLZ', 'Jakarta Selatan', 'Plaza Mandiri, Jl. Jend. Gatot Subroto Kav. 36-38', 'Dewi Anggraini', 'Actual365', 1, 1, 'Primary Mandiri branch',
         2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial branch seed', @Now, @SeedBy);

    INSERT INTO dbo.MI_BankBranchContacts (Id, BankBranchId, SortOrder, ContactName, Attn, Phone, Fax, Email, IsPrimary, CreatedAt, CreatedBy)
    VALUES
        (NEWID(), @BrnBcaOpr,  1, 'Rina Wijaya',    'Treasury Desk',   '+62 21-2358-8001', '+62 21-2358-8009', 'rina.treasury@bca.co.id', 1, @Now, @SeedBy),
        (NEWID(), @BrnBcaOpr,  2, 'Dimas Pratama',  'Settlement Unit', '+62 21-2358-8002', NULL,               'dimas.settle@bca.co.id',  0, @Now, @SeedBy),
        (NEWID(), @BrnBcaCust, 1, 'Arif Budiman',   'Custody Ops',     '+62 21-2358-8120', '+62 21-2358-8129', 'custody.ops@bca.co.id',   1, @Now, @SeedBy),
        (NEWID(), @BrnMdrOpr,  1, 'Dewi Anggraini', 'Corporate RM',    '+62 21-5299-7700', NULL,               'dewi.rm@bankmandiri.co.id', 1, @Now, @SeedBy);
END;

-- 6. Seed Bank Interest Setups
IF NOT EXISTS (SELECT 1 FROM dbo.MI_BankInterestSetups WHERE DocumentNumber = 'BIS-202601-0001' AND IsDeleted = 0)
BEGIN
    INSERT INTO dbo.MI_BankInterestSetups
        (Id, DocumentNumber, EffectiveDate, BankBranchId, FeeType, MinimumBalance, InterestPercent, InterestDays, RangeFrom, RangeTo, Remarks,
         ApprovalStatus, CurrentStepOrder, TotalSteps, SubmittedAt, SubmittedBy, FinalizedAt, FinalizedBy, StatusRemarks, CreatedAt, CreatedBy)
    VALUES
        (NEWID(), 'BIS-202601-0001', '2026-01-01', @BrnBcaOpr, 'Flat', 100000000.0000, 4.750000, 365, NULL, NULL, 'Standard Giro / Call Deposit flat rate',
         2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial interest setup seed', @Now, @SeedBy),
        (NEWID(), 'BIS-202601-0002', '2026-01-01', NULL, 'Tiering', 500000000.0000, 5.250000, 365, 500000000.0000, 5000000000.0000, 'Global tier 1 across all branches (500M - 5B)',
         2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial tiering setup seed', @Now, @SeedBy);
END;

-- 7. Seed Counterparts + Counterpart Fee Setups
IF NOT EXISTS (SELECT 1 FROM dbo.MI_Counterparts WHERE Code = 'MIRAE' AND IsDeleted = 0)
BEGIN
    INSERT INTO dbo.MI_Counterparts
        (Id, DocumentNumber, Code, Name, BloombergCode, SinvestCode, CounterpartType, MarketId, CountryCode, CurrencyId,
         SafekeepingAccountNo, PlaceOfSettlement, AlternateCode, AlternateName, IsBank,
         LimitTrxForStampDuty, FeeStampDuty, RoundingMode, DecimalPlaces,
         ContactPerson, Email, Phone, Fax, Address, Description,
         ApprovalStatus, CurrentStepOrder, TotalSteps, SubmittedAt, SubmittedBy, FinalizedAt, FinalizedBy, StatusRemarks, CreatedAt, CreatedBy)
    VALUES
        (@CtpMirae, 'CTP-202601-0001', 'MIRAE', 'PT Mirae Asset Sekuritas Indonesia', 'YP', 'YP001', 'Broker', @MktIDX, 'ID', @CurIDR,
         'KSEI-YP-00192', 'KSEI', 'YP', 'Mirae Asset Sekuritas', 0,
         10000000.0000, 10000.0000, 'Normal', 2,
         'Kevin Tanoto', 'inst.desk@miraeasset.co.id', '+62 21-5088-7000', '+62 21-5088-7001', 'District 8 Treasury Tower Lt. 50, SCBD Jakarta', 'Primary institutional equity broker',
         2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial counterpart seed', @Now, @SeedBy),
        (@CtpMdr, 'CTP-202601-0002', 'MANDIRI-SEK', 'PT Mandiri Sekuritas', 'CC', 'CC001', 'Dealer', @MktIDX, 'ID', @CurIDR,
         'KSEI-CC-00451', 'KSEI', 'CC', 'Mandiri Sekuritas', 0,
         10000000.0000, 10000.0000, 'Normal', 2,
         'Reza Gunawan', 'fi.desk@mandirisekuritas.co.id', '+62 21-526-3445', NULL, 'Menara Mandiri I Lt. 24-25, Jakarta', 'Fixed Income & Equity institutional dealer',
         2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial counterpart seed', @Now, @SeedBy),
        (@CtpBca, 'CTP-202601-0003', 'BCA-SEK', 'PT BCA Sekuritas', 'SQ', 'SQ001', 'Broker', @MktIDX, 'ID', @CurIDR,
         'KSEI-SQ-00210', 'KSEI', 'SQ', 'BCA Sekuritas', 0,
         10000000.0000, 10000.0000, 'Normal', 2,
         'Lina Hartono', 'sales@bcasekuritas.co.id', '+62 21-2358-7222', NULL, 'Menara BCA Lt. 41, Jakarta', 'Equity & bond broker',
         2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial counterpart seed', @Now, @SeedBy);

    INSERT INTO dbo.MI_CounterpartFeeSetups
        (Id, CounterpartId, EffectiveDate, FeeType, RangeFrom, RangeTo, PortionPercent, PortionAmount, Remarks, CreatedAt, CreatedBy)
    VALUES
        (NEWID(), @CtpMirae, '2026-01-01', 'Tiering', 0, 10000000000.0000, 0.250000, 0, 'Tier 1 institutional sharing up to 10B', @Now, @SeedBy),
        (NEWID(), @CtpMirae, '2026-01-01', 'Tiering', 10000000000.0000, NULL, 0.350000, 0, 'Tier 2 institutional sharing > 10B', @Now, @SeedBy),
        (NEWID(), @CtpMdr,   '2026-01-01', 'Flat',    0, NULL, 0.300000, 0, 'Flat institutional selling agent portion', @Now, @SeedBy);
END;

-- 8. Seed Counterpart Commissions (12-decimal IDR Regular Market breakdown)
IF NOT EXISTS (SELECT 1 FROM dbo.MI_CounterpartCommissions WHERE Code = 'COMM-MIRAE-RG-IDR' AND IsDeleted = 0) AND @CurIDR IS NOT NULL
BEGIN
    INSERT INTO dbo.MI_CounterpartCommissions
        (Id, DocumentNumber, EffectiveDate, Code, CounterpartId, FundId, FundLabel, CurrencyId, BoardType, IncludeTax,
         BrokerFeePercent, CommissionPercent, LevyPercent, KPEIPercent, VATPercent, WHTPercent, IncomeTaxSellPercent,
         OtcType, OTCPercent, OTCAmount, ComponentRoundingJson, Remarks,
         ApprovalStatus, CurrentStepOrder, TotalSteps, SubmittedAt, SubmittedBy, FinalizedAt, FinalizedBy, StatusRemarks, CreatedAt, CreatedBy)
    VALUES
        (NEWID(), 'CCM-202601-0001', '2026-01-01', 'COMM-MIRAE-RG-IDR', @CtpMirae, NULL, 'All Funds', @CurIDR, 'RG', 1,
         0.150000000000, 0.096396396396, 0.043000000000, 0.000000000000, 0.010603603604, 0.001927927928, 0.100000000000,
         'Percent', 0.000000000000, 0.0000,
         N'{"commission":{"roundingMode":"Normal","decimalPlaces":2},"levy":{"roundingMode":"Normal","decimalPlaces":2},"kpei":{"roundingMode":"Normal","decimalPlaces":2},"vat":{"roundingMode":"Normal","decimalPlaces":2},"wht":{"roundingMode":"Normal","decimalPlaces":2},"incomeTaxSell":{"roundingMode":"Normal","decimalPlaces":2}}',
         'Standard IDX Regular Market institutional buy/sell fee (All-in 0.15%, VAT 11%)',
         2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial commission seed', @Now, @SeedBy);
END;

-- 9. Seed Consignees
IF NOT EXISTS (SELECT 1 FROM dbo.MI_Consignees WHERE Code = 'CSG-CORP-01' AND IsDeleted = 0)
BEGIN
    INSERT INTO dbo.MI_Consignees
        (Id, DocumentNumber, Code, Name, AccountNo, BankInformation, BeneficiaryName, TaxId, CurrencyId,
         TaxTypeCode, IsPPN, TaxPercentage, IncomeType, PersonName, Position, Phone, Fax, Email, Address, Description,
         ApprovalStatus, CurrentStepOrder, TotalSteps, SubmittedAt, SubmittedBy, FinalizedAt, FinalizedBy, StatusRemarks, CreatedAt, CreatedBy)
    VALUES
        (NEWID(), 'CSG-202601-0001', 'CSG-CORP-01', 'PT Kustodian Sentral Efek Indonesia (KSEI)', '001-8899-2026', 'Bank Mandiri KC BEI Jakarta', 'PT KSEI', '018234567091000', @CurIDR,
         'PPH23', 1, 2.0000, 'Jasa Kustodian & S-INVEST', 'Finance Billing Desk', 'Billing Manager', '+62 21-515-2855', '+62 21-5299-1199', 'billing@ksei.co.id', 'Gedung BEI Tower 1 Lt. 5, SCBD Jakarta', 'Central depository & S-INVEST billing consignee',
         2, 1, 1, @Now, @SeedBy, @Now, @SeedBy, 'Initial consignee seed', @Now, @SeedBy);
END;
