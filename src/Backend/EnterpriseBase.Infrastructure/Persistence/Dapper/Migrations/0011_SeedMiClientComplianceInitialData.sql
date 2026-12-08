-- =============================================================================
-- Product MI v2 — Master Data Sub 5: Initial Idempotent Approved Seed Data
-- Migration 0011: MasterValues, Offices, Employees, Signatures, Risk Setup,
-- Questionnaires, High-Risk Values, Watchlist & Sample Direct/APERD Investors
-- =============================================================================

-- 1. Seed Sub 5 Master Values (MVR-202601-0401..0460)
DECLARE @MV TABLE (
    DocNo NVARCHAR(40), Cat NVARCHAR(60), Code NVARCHAR(60), DescOne NVARCHAR(200), Priority INT, Score DECIMAL(10,2), IsHighRisk BIT
);
INSERT INTO @MV (DocNo, Cat, Code, DescOne, Priority, Score, IsHighRisk) VALUES
(N'MVR-202601-0401', N'CustomerPosition', N'DIRECTOR', N'Direktur / Executive Director', 1, 0, 0),
(N'MVR-202601-0402', N'CustomerPosition', N'FUND_MGR', N'Fund Manager (WMI)', 2, 0, 0),
(N'MVR-202601-0403', N'CustomerPosition', N'COMPLIANCE', N'Head of Compliance & AML', 3, 0, 0),
(N'MVR-202601-0404', N'CustomerPosition', N'OPS_HEAD', N'Head of Operations', 4, 0, 0),
(N'MVR-202601-0405', N'CEOSigning', N'CEO', N'Direktur Utama (CEO)', 1, 0, 0),
(N'MVR-202601-0406', N'CEOSigning', N'DIR_OPS', N'Direktur Operasional', 2, 0, 0),
(N'MVR-202601-0407', N'FormatSK', N'SK_DIR', N'Surat Keputusan Direksi', 1, 0, 0),
(N'MVR-202601-0408', N'FormatSK', N'SK_OJK', N'Keputusan Dewan Komisioner OJK', 2, 0, 0),
(N'MVR-202601-0409', N'LicenseStatus', N'ACTIVE', N'Active License', 1, 0, 0),
(N'MVR-202601-0410', N'LicenseStatus', N'EXPIRED', N'Expired License', 2, 0, 0),
(N'MVR-202601-0411', N'ClientCategory', N'RETAIL', N'Retail / Individual Direct', 1, 0, 0),
(N'MVR-202601-0412', N'ClientCategory', N'INSTITUTION', N'Institutional / Corporate', 2, 0, 0),
(N'MVR-202601-0413', N'ClientCategory', N'HNWI', N'High Net Worth Individual (Priority)', 3, 0, 0),
(N'MVR-202601-0414', N'Occupation', N'EMP_PRIVATE', N'Karyawan Swasta', 1, 2.00, 0),
(N'MVR-202601-0415', N'Occupation', N'ENTREPRENEUR', N'Wiraswasta / Pengusaha', 2, 5.00, 0),
(N'MVR-202601-0416', N'Occupation', N'GOV_OFFICIAL', N'Pejabat Negara / Politisi (PEP)', 3, 9.00, 1),
(N'MVR-202601-0417', N'Occupation', N'PROFESSIONAL', N'Profesional (Dokter/Pengacara/Akuntan)', 4, 4.00, 0),
(N'MVR-202601-0418', N'HRBusiness', N'FIN_BANK', N'Perbankan & Jasa Keuangan', 1, 3.00, 0),
(N'MVR-202601-0419', N'HRBusiness', N'MINING_OG', N'Pertambangan & Migas', 2, 8.00, 1),
(N'MVR-202601-0420', N'HRBusiness', N'MONEY_CHG', N'Money Changer / Remittance / Crypto', 3, 9.00, 1),
(N'MVR-202601-0421', N'HRBusiness', N'MFG_RETAIL', N'Manufaktur & Perdagangan Umum', 4, 3.00, 0),
(N'MVR-202601-0422', N'CompanyType', N'PT_TBK', N'PT Terbuka (Listed)', 1, 2.00, 0),
(N'MVR-202601-0423', N'CompanyType', N'PT_PRIVATE', N'PT Tertutup (Private)', 2, 4.00, 0),
(N'MVR-202601-0424', N'CompanyType', N'DANA_PENSIUN', N'Dana Pensiun / Asuransi', 3, 2.00, 0),
(N'MVR-202601-0425', N'CompanyType', N'YAYASAN', N'Yayasan / NGO', 4, 7.00, 1),
(N'MVR-202601-0426', N'CompanyCharacteristic', N'LOCAL_CORP', N'Korporasi Domestik', 1, 2.00, 0),
(N'MVR-202601-0427', N'CompanyCharacteristic', N'SOE_BUMN', N'BUMN / BUMD', 2, 3.00, 0),
(N'MVR-202601-0428', N'CompanyCharacteristic', N'OFFSHORE_SPV', N'Offshore Entity / SPV', 3, 9.00, 1),
(N'MVR-202601-0429', N'InvestorRiskProfile', N'CONSERVATIVE', N'Konservatif (Conservative)', 1, 1.00, 0),
(N'MVR-202601-0430', N'InvestorRiskProfile', N'MODERATE', N'Moderat (Balanced)', 2, 2.00, 0),
(N'MVR-202601-0431', N'InvestorRiskProfile', N'AGGRESSIVE', N'Agresif (Growth)', 3, 3.00, 0),
(N'MVR-202601-0432', N'KYCRiskProfile', N'LOW', N'Low Risk (Simplified CDD)', 1, 1.00, 0),
(N'MVR-202601-0433', N'KYCRiskProfile', N'MEDIUM', N'Medium Risk (Standard CDD)', 2, 2.00, 0),
(N'MVR-202601-0434', N'KYCRiskProfile', N'HIGH', N'High Risk (Enhanced Due Diligence / EDD)', 3, 3.00, 1),
(N'MVR-202601-0435', N'BlackListType', N'PPATK', N'PPATK Watchlist', 1, 0, 1),
(N'MVR-202601-0436', N'BlackListType', N'DTTOT', N'DTTOT (Daftar Terduga Teroris)', 2, 0, 1),
(N'MVR-202601-0437', N'BlackListType', N'OFAC', N'OFAC SDN Sanctions', 3, 0, 1),
(N'MVR-202601-0438', N'BlackListType', N'KPK', N'KPK Enforcement List', 4, 0, 1),
(N'MVR-202601-0439', N'BlackListType', N'PEP', N'Politically Exposed Person (PEP/DPPSM)', 5, 0, 1),
(N'MVR-202601-0440', N'BlackListType', N'JUDI_ONLINE', N'PPATK Judi Online / Blocked Accounts', 6, 0, 1),
(N'MVR-202601-0441', N'BlackListType', N'SIPENDAR', N'SIPENDAR / Proliferasi WMD', 7, 0, 1),
(N'MVR-202601-0442', N'FundClientDocType', N'KTP', N'e-KTP / Identity Card', 1, 0, 0),
(N'MVR-202601-0443', N'FundClientDocType', N'NPWP', N'Kartu NPWP', 2, 0, 0),
(N'MVR-202601-0444', N'FundClientDocType', N'AKTA', N'Akta Pendirian & Perubahan Terakhir', 3, 0, 0),
(N'MVR-202601-0445', N'FundClientDocType', N'SKD_NIB', N'SKD / NIB / OSS Legalitas', 4, 0, 0),
(N'MVR-202601-0446', N'FundClientDocType', N'KYC_FORM', N'Formulir Pembukaan Rekening & KYC', 5, 0, 0),
(N'MVR-202601-0447', N'FundClientDocType', N'SPECIMEN', N'Specimen Tanda Tangan', 6, 0, 0),
(N'MVR-202601-0448', N'FatcaStatus', N'NON_US', N'Non-US Person / Exempt', 1, 0, 0),
(N'MVR-202601-0449', N'FatcaStatus', N'US_SPECIFIED', N'Specified US Person', 2, 0, 1),
(N'MVR-202601-0450', N'FatcaStatus', N'PFFI', N'Participating FFI (GIIN Registered)', 3, 0, 0),
(N'MVR-202601-0451', N'IncomeRange', N'INC_1', N'< Rp 100 Juta / Tahun', 1, 0, 0),
(N'MVR-202601-0452', N'IncomeRange', N'INC_2', N'Rp 100 Juta - Rp 500 Juta / Tahun', 2, 0, 0),
(N'MVR-202601-0453', N'IncomeRange', N'INC_3', N'> Rp 500 Juta - Rp 5 Miliar / Tahun', 3, 0, 0),
(N'MVR-202601-0454', N'IncomeRange', N'INC_4', N'> Rp 5 Miliar / Tahun', 4, 0, 0),
(N'MVR-202601-0455', N'SourceOfFund', N'SALARY', N'Gaji / Penghasilan Rutin', 1, 0, 0),
(N'MVR-202601-0456', N'SourceOfFund', N'BUSINESS', N'Hasil Usaha / Dividen', 2, 0, 0),
(N'MVR-202601-0457', N'SourceOfFund', N'TREASURY', N'Kas Operasional / Treasury Institusi', 3, 0, 0),
(N'MVR-202601-0458', N'InvestmentObjective', N'LIQUIDITY', N'Likuiditas & Pengelolaan Kas', 1, 0, 0),
(N'MVR-202601-0459', N'InvestmentObjective', N'INCOME', N'Pendapatan Berkala (Fixed Income)', 2, 0, 0),
(N'MVR-202601-0460', N'InvestmentObjective', N'GROWTH', N'Pertumbuhan Aset Jangka Panjang', 3, 0, 0);

INSERT INTO dbo.MI_MasterValues (Id, DocumentNumber, CategoryCode, Code, DescOne, Priority, Score, IsHighRisk, ApprovalStatus, CurrentStepOrder, TotalSteps, FinalizedAt, FinalizedBy, CreatedAt, CreatedBy, IsDeleted)
SELECT NEWID(), m.DocNo, m.Cat, m.Code, m.DescOne, m.Priority, m.Score, m.IsHighRisk, 2, 1, 1, SYSUTCDATETIME(), N'system', SYSUTCDATETIME(), N'system', 0
FROM @MV m
WHERE NOT EXISTS (SELECT 1 FROM dbo.MI_MasterValues x WHERE x.CategoryCode = m.Cat AND x.Code = m.Code AND x.IsDeleted = 0);

-- 2. Seed Offices (HO-JKT + BR-SBY)
DECLARE @HoId UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM dbo.MI_Offices WHERE Code = N'HO-JKT' AND IsDeleted = 0);
IF @HoId IS NULL
BEGIN
    SET @HoId = NEWID();
    INSERT INTO dbo.MI_Offices (Id, DocumentNumber, Code, Name, Address, CityCode, CountryCode, ZipCode, Phone, Email, ManagerName, IsGroup, ParentOfficeId, Depth, ApprovalStatus, CurrentStepOrder, TotalSteps, FinalizedAt, FinalizedBy, CreatedAt, CreatedBy, IsDeleted)
    VALUES (@HoId, N'OFC-202601-0001', N'HO-JKT', N'Kantor Pusat Jakarta (SCBD)', N'Sudirman Central Business District Lot 18, Jakarta Selatan', N'JAKARTA', N'ID', N'12190', N'021-5150001', N'ho@productmi.local', N'Hendra Wijaya', 1, NULL, 0, 2, 1, 1, SYSUTCDATETIME(), N'system', SYSUTCDATETIME(), N'system', 0);
END;

IF NOT EXISTS (SELECT 1 FROM dbo.MI_Offices WHERE Code = N'BR-SBY' AND IsDeleted = 0)
BEGIN
    INSERT INTO dbo.MI_Offices (Id, DocumentNumber, Code, Name, Address, CityCode, CountryCode, ZipCode, Phone, Email, ManagerName, IsGroup, ParentOfficeId, Depth, ApprovalStatus, CurrentStepOrder, TotalSteps, FinalizedAt, FinalizedBy, CreatedAt, CreatedBy, IsDeleted)
    VALUES (NEWID(), N'OFC-202601-0002', N'BR-SBY', N'Cabang Surabaya (Tunjungan)', N'Jl. Basuki Rahmat No. 88, Surabaya', N'SURABAYA', N'ID', N'60271', N'031-5310002', N'sby@productmi.local', N'Ratna Sari', 0, @HoId, 1, 2, 1, 1, SYSUTCDATETIME(), N'system', SYSUTCDATETIME(), N'system', 0);
END;

-- 3. Seed Employees (1 Active WMI, 1 Expiring SK soon for alert test)
DECLARE @DeptId UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM dbo.MI_Departments WHERE IsDeleted = 0 AND ApprovalStatus = 2 ORDER BY Code);
IF NOT EXISTS (SELECT 1 FROM dbo.MI_Employees WHERE Code = N'EMP-001' AND IsDeleted = 0)
BEGIN
    INSERT INTO dbo.MI_Employees (Id, DocumentNumber, Code, Name, Nik, Npwp, GenderCode, PositionCode, ChiefCode, DepartmentId, OfficeId, DateOfWork, SkNumber, SkDate, SkExpiredDate, SkFormatCode, LicenseName, LicenseExpiredDate, LicenseStatusCode, BitReportToOjk, ApprovalStatus, CurrentStepOrder, TotalSteps, FinalizedAt, FinalizedBy, CreatedAt, CreatedBy, IsDeleted)
    VALUES (NEWID(), N'EMP-202601-0001', N'EMP-001', N'Rama Prasetya, CFA', N'3174011205850001', N'091234567890123', N'M', N'FUND_MGR', N'CEO', @DeptId, @HoId, '2022-03-01', N'KEP-102/PM.21/2023', '2023-06-01', '2028-06-01', N'SK_OJK', N'Wakil Manajer Investasi (WMI)', '2028-06-01', N'ACTIVE', 1, 2, 1, 1, SYSUTCDATETIME(), N'system', SYSUTCDATETIME(), N'system', 0);
END;

IF NOT EXISTS (SELECT 1 FROM dbo.MI_Employees WHERE Code = N'EMP-002' AND IsDeleted = 0)
BEGIN
    INSERT INTO dbo.MI_Employees (Id, DocumentNumber, Code, Name, Nik, Npwp, GenderCode, PositionCode, ChiefCode, DepartmentId, OfficeId, DateOfWork, SkNumber, SkDate, SkExpiredDate, SkFormatCode, LicenseName, LicenseExpiredDate, LicenseStatusCode, BitReportToOjk, ApprovalStatus, CurrentStepOrder, TotalSteps, FinalizedAt, FinalizedBy, CreatedAt, CreatedBy, IsDeleted)
    VALUES (NEWID(), N'EMP-202601-0002', N'EMP-002', N'Sinta Wulandari', N'3174024508900002', N'092345678901234', N'F', N'COMPLIANCE', N'DIR_OPS', @DeptId, @HoId, '2021-01-15', N'KEP-055/PM.21/2024', '2024-01-15', DATEADD(DAY, 30, CAST(GETUTCDATE() AS DATE)), N'SK_OJK', N'WAPERD & Compliance Officer', DATEADD(DAY, 30, CAST(GETUTCDATE() AS DATE)), N'ACTIVE', 1, 2, 1, 1, SYSUTCDATETIME(), N'system', SYSUTCDATETIME(), N'system', 0);
END;

-- 4. Seed Authorized Signatures (Slot 1 & Slot 2)
IF NOT EXISTS (SELECT 1 FROM dbo.MI_Signatures WHERE DocumentNumber = N'SIG-202601-0001' AND IsDeleted = 0)
BEGIN
    INSERT INTO dbo.MI_Signatures (Id, DocumentNumber, Name, Position, BitIsDefault1, BitIsDefault2, BitIsDefault3, BitIsDefault4, Remarks, ApprovalStatus, CurrentStepOrder, TotalSteps, FinalizedAt, FinalizedBy, CreatedAt, CreatedBy, IsDeleted)
    VALUES
    (NEWID(), N'SIG-202601-0001', N'Hendra Wijaya', N'Direktur Utama', 1, 0, 0, 0, N'Primary Signatory Slot 1', 2, 1, 1, SYSUTCDATETIME(), N'system', SYSUTCDATETIME(), N'system', 0),
    (NEWID(), N'SIG-202601-0002', N'Nadia Kusuma', N'Head of Operations', 0, 1, 0, 0, N'Secondary Signatory Slot 2', 2, 1, 1, SYSUTCDATETIME(), N'system', SYSUTCDATETIME(), N'system', 0);
END;

-- 5. Seed Risk Profile Scores (Appetite) & AML KYC Risk Score Bands
IF NOT EXISTS (SELECT 1 FROM dbo.MI_RiskProfileScores WHERE IsDeleted = 0)
BEGIN
    INSERT INTO dbo.MI_RiskProfileScores (Id, DocumentNumber, InvestorType, FromValue, ToValue, RiskProfileCode, RiskProfileLabel, ApprovalStatus, CurrentStepOrder, TotalSteps, FinalizedAt, FinalizedBy, CreatedAt, CreatedBy, IsDeleted)
    VALUES
    (NEWID(), N'RPS-202601-0001', 1, 0, 15, N'CONSERVATIVE', N'Konservatif (Conservative)', 2, 1, 1, SYSUTCDATETIME(), N'system', SYSUTCDATETIME(), N'system', 0),
    (NEWID(), N'RPS-202601-0002', 1, 16, 30, N'MODERATE', N'Moderat (Balanced)', 2, 1, 1, SYSUTCDATETIME(), N'system', SYSUTCDATETIME(), N'system', 0),
    (NEWID(), N'RPS-202601-0003', 1, 31, 100, N'AGGRESSIVE', N'Agresif (Growth)', 2, 1, 1, SYSUTCDATETIME(), N'system', SYSUTCDATETIME(), N'system', 0),
    (NEWID(), N'RPS-202601-0004', 2, 0, 15, N'CONSERVATIVE', N'Konservatif Institusi', 2, 1, 1, SYSUTCDATETIME(), N'system', SYSUTCDATETIME(), N'system', 0),
    (NEWID(), N'RPS-202601-0005', 2, 16, 30, N'MODERATE', N'Moderat Institusi', 2, 1, 1, SYSUTCDATETIME(), N'system', SYSUTCDATETIME(), N'system', 0),
    (NEWID(), N'RPS-202601-0006', 2, 31, 100, N'AGGRESSIVE', N'Agresif Institusi', 2, 1, 1, SYSUTCDATETIME(), N'system', SYSUTCDATETIME(), N'system', 0);
END;

IF NOT EXISTS (SELECT 1 FROM dbo.MI_KycRiskProfileScores WHERE IsDeleted = 0)
BEGIN
    INSERT INTO dbo.MI_KycRiskProfileScores (Id, DocumentNumber, FromValue, ToValue, KycRiskLevelCode, KycRiskLevelLabel, ApprovalStatus, CurrentStepOrder, TotalSteps, FinalizedAt, FinalizedBy, CreatedAt, CreatedBy, IsDeleted)
    VALUES
    (NEWID(), N'KRS-202601-0001', 0.00, 3.00, N'LOW', N'Low Risk (Simplified CDD)', 2, 1, 1, SYSUTCDATETIME(), N'system', SYSUTCDATETIME(), N'system', 0),
    (NEWID(), N'KRS-202601-0002', 3.01, 6.00, N'MEDIUM', N'Medium Risk (Standard CDD)', 2, 1, 1, SYSUTCDATETIME(), N'system', SYSUTCDATETIME(), N'system', 0),
    (NEWID(), N'KRS-202601-0003', 6.01, 10.00, N'HIGH', N'High Risk (Enhanced Due Diligence / EDD)', 2, 1, 1, SYSUTCDATETIME(), N'system', SYSUTCDATETIME(), N'system', 0);
END;

-- 6. Seed Fund Risk Profiles (link existing Approved Funds)
DECLARE @RdptId UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM dbo.MI_Funds WHERE Code = N'RDPT-CORE' AND IsDeleted = 0);
DECLARE @RdsId UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM dbo.MI_Funds WHERE Code = N'RDS-CORE' AND IsDeleted = 0);
IF @RdptId IS NOT NULL AND NOT EXISTS (SELECT 1 FROM dbo.MI_FundRiskProfiles WHERE FundId = @RdptId AND IsDeleted = 0)
    INSERT INTO dbo.MI_FundRiskProfiles (Id, DocumentNumber, FundId, RiskProfileCode, RiskProfileLabel, ApprovalStatus, CurrentStepOrder, TotalSteps, FinalizedAt, FinalizedBy, CreatedAt, CreatedBy, IsDeleted)
    VALUES (NEWID(), N'FRP-202601-0001', @RdptId, N'MODERATE', N'Moderat (Balanced)', 2, 1, 1, SYSUTCDATETIME(), N'system', SYSUTCDATETIME(), N'system', 0);
IF @RdsId IS NOT NULL AND NOT EXISTS (SELECT 1 FROM dbo.MI_FundRiskProfiles WHERE FundId = @RdsId AND IsDeleted = 0)
    INSERT INTO dbo.MI_FundRiskProfiles (Id, DocumentNumber, FundId, RiskProfileCode, RiskProfileLabel, ApprovalStatus, CurrentStepOrder, TotalSteps, FinalizedAt, FinalizedBy, CreatedAt, CreatedBy, IsDeleted)
    VALUES (NEWID(), N'FRP-202601-0002', @RdsId, N'AGGRESSIVE', N'Agresif (Growth)', 2, 1, 1, SYSUTCDATETIME(), N'system', SYSUTCDATETIME(), N'system', 0);

-- 7. Seed Risk Questionnaires & Answers (2 Individual + 1 Institution)
IF NOT EXISTS (SELECT 1 FROM dbo.MI_RiskQuestionnaires WHERE IsDeleted = 0)
BEGIN
    DECLARE @Q1 UNIQUEIDENTIFIER = NEWID(), @Q2 UNIQUEIDENTIFIER = NEWID(), @Q3 UNIQUEIDENTIFIER = NEWID();
    INSERT INTO dbo.MI_RiskQuestionnaires (Id, DocumentNumber, InvestorType, PriorityNo, QuestionIdText, QuestionEnText, IsEnabled, ApprovalStatus, CurrentStepOrder, TotalSteps, FinalizedAt, FinalizedBy, CreatedAt, CreatedBy, IsDeleted)
    VALUES
    (@Q1, N'RKQ-202601-0001', 1, 1, N'Berapa lama horizon jangka waktu investasi Anda?', N'What is your investment time horizon?', 1, 2, 1, 1, SYSUTCDATETIME(), N'system', SYSUTCDATETIME(), N'system', 0),
    (@Q2, N'RKQ-202601-0002', 1, 2, N'Bagaimana reaksi Anda jika nilai portofolio turun 15% dalam 1 bulan?', N'How do you react if your portfolio drops 15% in a month?', 1, 2, 1, 1, SYSUTCDATETIME(), N'system', SYSUTCDATETIME(), N'system', 0),
    (@Q3, N'RKQ-202601-0003', 2, 1, N'Apa tujuan utama penempatan dana treasury / institusi Anda?', N'What is the primary objective of institutional treasury allocation?', 1, 2, 1, 1, SYSUTCDATETIME(), N'system', SYSUTCDATETIME(), N'system', 0);

    INSERT INTO dbo.MI_RiskQuestionnaireAnswers (Id, QuestionnaireId, PrefixAnswer, AnswerIdText, AnswerEnText, Score, CreatedAt, CreatedBy)
    VALUES
    (NEWID(), @Q1, N'A', N'< 1 Tahun', N'< 1 Year', 5, SYSUTCDATETIME(), N'system'),
    (NEWID(), @Q1, N'B', N'1 - 3 Tahun', N'1 - 3 Years', 10, SYSUTCDATETIME(), N'system'),
    (NEWID(), @Q1, N'C', N'> 5 Tahun', N'> 5 Years', 20, SYSUTCDATETIME(), N'system'),
    (NEWID(), @Q2, N'A', N'Langsung mencairkan seluruh dana', N'Redeem all immediately', 5, SYSUTCDATETIME(), N'system'),
    (NEWID(), @Q2, N'B', N'Menunggu kondisi pasar membaik', N'Hold and wait for recovery', 12, SYSUTCDATETIME(), N'system'),
    (NEWID(), @Q2, N'C', N'Menambah investasi (Top-Up)', N'Top up while prices are discounted', 20, SYSUTCDATETIME(), N'system'),
    (NEWID(), @Q3, N'A', N'Likuiditas operasional jangka pendek', N'Short-term liquidity management', 10, SYSUTCDATETIME(), N'system'),
    (NEWID(), @Q3, N'B', N'Pertumbuhan jangka panjang & yield optimal', N'Long-term capital growth & optimal yield', 35, SYSUTCDATETIME(), N'system');
END;

-- 8. Seed High-Risk AML Parameter Values
IF NOT EXISTS (SELECT 1 FROM dbo.MI_HighRiskValues WHERE IsDeleted = 0)
BEGIN
    INSERT INTO dbo.MI_HighRiskValues (Id, DocumentNumber, ParameterCategory, Code, Label, IsHighRisk, KycScore, RiskCddLevel, ApprovalStatus, CurrentStepOrder, TotalSteps, FinalizedAt, FinalizedBy, CreatedAt, CreatedBy, IsDeleted)
    VALUES
    (NEWID(), N'HRV-202601-0001', N'Occupation', N'EMP_PRIVATE', N'Karyawan Swasta', 0, 2.00, N'SIMPLIFIED', 2, 1, 1, SYSUTCDATETIME(), N'system', SYSUTCDATETIME(), N'system', 0),
    (NEWID(), N'HRV-202601-0002', N'Occupation', N'GOV_OFFICIAL', N'Pejabat Negara / Politisi', 1, 9.00, N'ENHANCED', 2, 1, 1, SYSUTCDATETIME(), N'system', SYSUTCDATETIME(), N'system', 0),
    (NEWID(), N'HRV-202601-0003', N'SDICountry', N'ID', N'Indonesia (Domestic)', 0, 2.00, N'STANDARD', 2, 1, 1, SYSUTCDATETIME(), N'system', SYSUTCDATETIME(), N'system', 0),
    (NEWID(), N'HRV-202601-0004', N'SDICountry', N'KP', N'North Korea (FATF Blacklist)', 1, 10.00, N'ENHANCED', 2, 1, 1, SYSUTCDATETIME(), N'system', SYSUTCDATETIME(), N'system', 0),
    (NEWID(), N'HRV-202601-0005', N'Province', N'DKI_JAKARTA', N'DKI Jakarta', 0, 3.00, N'STANDARD', 2, 1, 1, SYSUTCDATETIME(), N'system', SYSUTCDATETIME(), N'system', 0),
    (NEWID(), N'HRV-202601-0006', N'HRBusiness', N'MONEY_CHG', N'Money Changer / Remittance / Crypto', 1, 9.00, N'ENHANCED', 2, 1, 1, SYSUTCDATETIME(), N'system', SYSUTCDATETIME(), N'system', 0),
    (NEWID(), N'HRV-202601-0007', N'CompanyType', N'PT_TBK', N'PT Terbuka (Listed)', 0, 2.00, N'SIMPLIFIED', 2, 1, 1, SYSUTCDATETIME(), N'system', SYSUTCDATETIME(), N'system', 0),
    (NEWID(), N'HRV-202601-0008', N'FundType', N'CONV', N'Reksa Dana Konvensional', 0, 3.00, N'STANDARD', 2, 1, 1, SYSUTCDATETIME(), N'system', SYSUTCDATETIME(), N'system', 0);
END;

-- 9. Seed Watchlist Samples (PPATK / DTTOT / OFAC)
IF NOT EXISTS (SELECT 1 FROM dbo.MI_BlackListNames WHERE IsDeleted = 0)
BEGIN
    INSERT INTO dbo.MI_BlackListNames (Id, DocumentNumber, RefDocNo, WatchlistTypeCode, Name, NameAlias, IdentityNumber, PassportNumber, NationalityCode, SourceData, ListedDate, Description, ApprovalStatus, CurrentStepOrder, TotalSteps, FinalizedAt, FinalizedBy, CreatedAt, CreatedBy, IsDeleted)
    VALUES
    (NEWID(), N'BLN-202601-0001', N'DTTOT-2026-001', N'DTTOT', N'AHMAD SANCTIONED SAMPLE', N'AHMAD S.', N'3174009999990001', N'P9990001', N'ID', N'PPATK / Polri DTTOT', '2026-01-02', N'Sample DTTOT entry for fuzzy screening verification', 2, 1, 1, SYSUTCDATETIME(), N'system', SYSUTCDATETIME(), N'system', 0),
    (NEWID(), N'BLN-202601-0002', N'OFAC-SDN-8821', N'OFAC', N'VIKTOR PETROV SAMPLE', N'V. PETROV', NULL, N'RU882199', N'RU', N'US Treasury OFAC SDN', '2026-01-02', N'Sample OFAC SDN entry for compliance screening', 2, 1, 1, SYSUTCDATETIME(), N'system', SYSUTCDATETIME(), N'system', 0);
END;

-- 10. Seed Sample Direct Investors (1 Individual, 1 Institution) + 1 APERD Investor
DECLARE @IdrId UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM dbo.MI_Currencies WHERE Code = N'IDR' AND IsDeleted = 0);
DECLARE @BcaAgentId UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM dbo.MI_Agents WHERE Code = N'BCA-APERD' AND IsDeleted = 0);
DECLARE @BranchId UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM dbo.MI_BankBranches WHERE IsDeleted = 0 AND ApprovalStatus = 2 ORDER BY Code);

IF NOT EXISTS (SELECT 1 FROM dbo.MI_FundClientMasters WHERE ClientCode = N'IND-0001' AND IsDeleted = 0)
BEGIN
    DECLARE @IndId UNIQUEIDENTIFIER = NEWID();
    INSERT INTO dbo.MI_FundClientMasters (Id, DocumentNumber, ClientCode, Name, InvestorType, ClientCategoryCode, Sid, Npwp, CountryCode, NationalityCode, ProvinceCode, CityCode, Email, MobilePhone, FirstName, LastName, BirthPlace, BirthDate, GenderCode, OccupationCode, IncomeRangeCode, SourceOfFundCode, InvestmentObjectiveCode, IdentityTypeCode, IdentityNumber, DomicileAddress, IsPep, IsFaceToFace, FatcaStatusCode, TotalQuestionnaireScore, InvestorRiskProfileCode, AmlRiskScore, KycRiskProfileCode, ApprovalStatus, CurrentStepOrder, TotalSteps, FinalizedAt, FinalizedBy, CreatedAt, CreatedBy, IsDeleted)
    VALUES (@IndId, N'FCM-202601-0001', N'IND-0001', N'Budi Hartono', 1, N'RETAIL', N'IDD010285000001', N'091112223334445', N'ID', N'ID', N'DKI_JAKARTA', N'JAKARTA', N'budi.hartono@example.com', N'081210001001', N'Budi', N'Hartono', N'Jakarta', '1985-02-01', N'M', N'EMP_PRIVATE', N'INC_3', N'SALARY', N'GROWTH', N'KTP', N'3174010102850001', N'Jl. Kemang Raya No. 10, Jakarta Selatan', 0, 1, N'NON_US', 22, N'MODERATE', 3.13, N'MEDIUM', 2, 1, 1, SYSUTCDATETIME(), N'system', SYSUTCDATETIME(), N'system', 0);

    INSERT INTO dbo.MI_FundClientAccounts (Id, FundClientMasterId, AccountCode, IfuaCode, AgentId, OpeningDateSinvest, CreatedAt, CreatedBy)
    VALUES (NEWID(), @IndId, N'ACC-IND-0001', N'MI001000000001', @BcaAgentId, '2026-01-05', SYSUTCDATETIME(), N'system');

    IF @IdrId IS NOT NULL
        INSERT INTO dbo.MI_FundClientBanks (Id, FundClientMasterId, BankBranchId, BankBranchName, CurrencyId, AccountNo, AccountName, AccountType, BitIsDefault, IsActive, CreatedAt, CreatedBy)
        VALUES (NEWID(), @IndId, @BranchId, N'KCU Sudirman', @IdrId, N'5220100011', N'BUDI HARTONO', N'SAVING', 1, 1, SYSUTCDATETIME(), N'system');
END;

IF NOT EXISTS (SELECT 1 FROM dbo.MI_FundClientMasters WHERE ClientCode = N'INS-0001' AND IsDeleted = 0)
BEGIN
    DECLARE @InsId UNIQUEIDENTIFIER = NEWID();
    INSERT INTO dbo.MI_FundClientMasters (Id, DocumentNumber, ClientCode, Name, InvestorType, ClientCategoryCode, Sid, Npwp, CountryCode, NationalityCode, ProvinceCode, CityCode, Email, OfficePhone, CompanyName, CompanyTypeCode, CharacteristicCode, LineOfBusinessCode, NibNumber, SiupNo, EstablishedDate, CompanyAddress, IsPep, IsFaceToFace, FatcaStatusCode, TotalQuestionnaireScore, InvestorRiskProfileCode, AmlRiskScore, KycRiskProfileCode, ApprovalStatus, CurrentStepOrder, TotalSteps, FinalizedAt, FinalizedBy, CreatedAt, CreatedBy, IsDeleted)
    VALUES (@InsId, N'FCM-202601-0002', N'INS-0001', N'Dana Pensiun Nusantara Sejahtera', 2, N'INSTITUTION', N'IDC010199000002', N'012223334445556', N'ID', N'ID', N'DKI_JAKARTA', N'JAKARTA', N'treasury@dapen-nusantara.co.id', N'021-5790009', N'Dana Pensiun Nusantara Sejahtera', N'DANA_PENSIUN', N'LOCAL_CORP', N'FIN_BANK', N'9120100112233', N'SIUP-001/JKT/2020', '1999-01-01', N'Jl. Jend. Sudirman Kav 52, Jakarta', 0, 1, N'NON_US', 35, N'AGGRESSIVE', 3.13, N'MEDIUM', 2, 1, 1, SYSUTCDATETIME(), N'system', SYSUTCDATETIME(), N'system', 0);

    INSERT INTO dbo.MI_FundClientParties (Id, FundClientMasterId, PartyRole, FullName, JobPosition, IdentityTypeCode, IdentityNumber, NationalityCode, Email, Phone, CreatedAt, CreatedBy)
    VALUES (NEWID(), @InsId, N'AuthorizedOfficer', N'Agus Salim', N'Direktur Investasi', N'KTP', N'3171021010750003', N'ID', N'agus.salim@dapen-nusantara.co.id', N'08119000888', SYSUTCDATETIME(), N'system');
END;

IF @BcaAgentId IS NOT NULL AND NOT EXISTS (SELECT 1 FROM dbo.MI_FundClientAperds WHERE ClientCode = N'AP-0001' AND IsDeleted = 0)
BEGIN
    INSERT INTO dbo.MI_FundClientAperds (Id, DocumentNumber, ClientCode, Name, InvestorType, AgentId, SaCode, Sid, IfuaCode, Npwp, IdentityNumber, Email, MobilePhone, NationalityCode, ProvinceCode, CityCode, Address, OccupationCode, InvestorRiskProfileCode, KycRiskProfileCode, IsPep, FatcaStatusCode, ApprovalStatus, CurrentStepOrder, TotalSteps, FinalizedAt, FinalizedBy, CreatedAt, CreatedBy, IsDeleted)
    VALUES (NEWID(), N'FAP-202601-0001', N'AP-0001', N'Dewi Lestari (APERD BCA)', 1, @BcaAgentId, N'BCA-APERD', N'IDD150892000101', N'BCA00100000101', N'093334445556667', N'3174035508920001', N'dewi.lestari@example.com', N'081388001122', N'ID', N'DKI_JAKARTA', N'JAKARTA', N'Jl. Menteng Dalam No. 5, Jakarta', N'EMP_PRIVATE', N'MODERATE', N'LOW', 0, N'NON_US', 2, 1, 1, SYSUTCDATETIME(), N'system', SYSUTCDATETIME(), N'system', 0);
END;
