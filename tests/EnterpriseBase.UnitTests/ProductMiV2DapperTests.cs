using ClosedXML.Excel;
using EnterpriseBase.Application.Common.Interfaces;
using EnterpriseBase.Application.Features.ProductMiV2;
using EnterpriseBase.Domain.Exceptions;
using EnterpriseBase.Infrastructure.Persistence.Dapper;
using EnterpriseBase.Infrastructure.Repositories.ProductMiV2;
using Xunit;

namespace EnterpriseBase.UnitTests;

public class ProductMiV2DapperTests
{
    private sealed class DummyUser : ICurrentUserService
    {
        public Guid? UserId => Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        public string? Username => "unit.tester";
        public string? Email => "test@productmi.local";
        public string? IpAddress => "127.0.0.1";
        public bool IsAuthenticated => true;
        public IReadOnlyCollection<string> Permissions => [];
        public bool HasPermission(string permissionCode) => true;
    }

    [Fact]
    public void DapperApprovalEngine_WhitelistsAll8Sub1Tables_AndRejectsUnknown()
    {
        string[] expected =
        [
            "MI_Companies", "MI_Departments", "MI_MasterValues", "MI_Currencies",
            "MI_CurrencyRates", "MI_Markets", "MI_MarketHolidays", "MI_SinvestFeeSetups"
        ];

        foreach (var table in expected)
            Assert.True(DapperApprovalEngine.IsManagedTable(table));

        Assert.False(DapperApprovalEngine.IsManagedTable("AppUsers"));
        Assert.False(DapperApprovalEngine.IsManagedTable("MI_Companies; DROP TABLE AppUsers;"));
    }

    [Fact]
    public void SqlDateOnlyTypeHandler_ParsesDateTimeAndStringCleanly()
    {
        var handler = new SqlDateOnlyTypeHandler();
        Assert.Equal(new DateOnly(2026, 11, 27), handler.Parse(new DateTime(2026, 11, 27, 14, 30, 0)));
        Assert.Equal(new DateOnly(2026, 1, 15), handler.Parse("2026-01-15"));
        Assert.Equal(new DateOnly(2026, 8, 17), handler.Parse(new DateOnly(2026, 8, 17)));
    }

    [Fact]
    public void CurrencyRate_GenerateTemplateExcel_ProducesValidStandardAndBiWorkbooks()
    {
        var factory = new SqlConnectionFactory("Server=localhost;Database=ProductMI_V2;Trusted_Connection=True;");
        var uow = new DapperUnitOfWork(factory);
        var seq = new DapperDocumentSequenceService();
        var user = new DummyUser();
        var engine = new DapperApprovalEngine(factory, uow, user);
        var repo = new MiCurrencyRateRepository(factory, uow, seq, engine, user);

        var stdBytes = repo.GenerateTemplateExcel("Standard");
        Assert.True(stdBytes.Length > 0);
        using (var wb = new XLWorkbook(new MemoryStream(stdBytes)))
        {
            var ws = wb.Worksheets.First();
            Assert.Equal("Currency_Rates", ws.Name);
            Assert.Equal("USD", ws.Cell(2, 2).GetString());
            Assert.Equal("IDR", ws.Cell(2, 3).GetString());
        }

        var biBytes = repo.GenerateTemplateExcel("BIMiddleRate");
        Assert.True(biBytes.Length > 0);
        using (var wb = new XLWorkbook(new MemoryStream(biBytes)))
        {
            var ws = wb.Worksheets.First();
            Assert.Equal("BI_Middle_Rate", ws.Name);
            Assert.Equal("BuyRate", ws.Cell(1, 4).GetString());
            Assert.Equal("SellRate", ws.Cell(1, 5).GetString());
        }
    }

    [Fact]
    public async Task CompanyRepository_ValidatesNpwpLengthAndEmailBeforeDbAccess()
    {
        var factory = new SqlConnectionFactory("Server=localhost;Database=ProductMI_V2;Trusted_Connection=True;");
        var uow = new DapperUnitOfWork(factory);
        var seq = new DapperDocumentSequenceService();
        var user = new DummyUser();
        var engine = new DapperApprovalEngine(factory, uow, user);
        var repo = new MiCompanyRepository(factory, uow, seq, engine, user);

        var badNpwp = new UpsertMiCompanyRequest(
            "CMP-BAD", "PT Test", "12345", null, null, null, null, null, null,
            null, null, null, null, null, 0, 0, null, false, false);
        await Assert.ThrowsAsync<ValidationException>(() => repo.CreateAsync(badNpwp));

        var badEmail = new UpsertMiCompanyRequest(
            "CMP-BAD2", "PT Test", "0123456789012345", null, null, "not-an-email", null, null, null,
            null, null, null, null, null, 0, 0, null, false, false);
        await Assert.ThrowsAsync<ValidationException>(() => repo.CreateAsync(badEmail));
    }

    [Fact]
    public async Task SinvestSetupRepository_ValidatesFeeDaysAndPercentagesBeforeDbAccess()
    {
        var factory = new SqlConnectionFactory("Server=localhost;Database=ProductMI_V2;Trusted_Connection=True;");
        var uow = new DapperUnitOfWork(factory);
        var seq = new DapperDocumentSequenceService();
        var user = new DummyUser();
        var engine = new DapperApprovalEngine(factory, uow, user);
        var repo = new MiSinvestSetupRepository(factory, uow, seq, engine, user);

        var zeroDays = new UpsertMiSinvestSetupRequest(new DateOnly(2026, 1, 1), null, null, 0.005m, 0.01m, 0.015m, 0, 0.0450m, false);
        await Assert.ThrowsAsync<ValidationException>(() => repo.CreateAsync(zeroDays));

        var negativeOjk = new UpsertMiSinvestSetupRequest(new DateOnly(2026, 1, 1), null, null, 0.005m, 0.01m, 0.015m, 365, -0.0100m, false);
        await Assert.ThrowsAsync<ValidationException>(() => repo.CreateAsync(negativeOjk));
    }

    // =========================================================================
    // Sub 2 (Bank & Counterparty) Unit Tests
    // =========================================================================
    [Fact]
    public void DapperApprovalEngine_WhitelistsAll8Sub2Tables()
    {
        string[] sub2Tables =
        [
            "MI_Holdings", "MI_Issuers", "MI_Banks", "MI_BankBranches",
            "MI_BankInterestSetups", "MI_Counterparts", "MI_CounterpartCommissions", "MI_Consignees"
        ];

        foreach (var table in sub2Tables)
            Assert.True(DapperApprovalEngine.IsManagedTable(table));
    }

    [Fact]
    public void BankRepository_ValidatesSpecificDayOnlyWhenFixedDate()
    {
        var missingDay = new UpsertMiBankRequest(
            "TESTB", "Test Bank", "014", null, null, null, null, null, null, "ID", null, false,
            2900m, 30000m, 100000000m, 10000m, "Normal", 2, "Actual365", "FixedDate", null, "Normal", false);
        Assert.Throws<ValidationException>(() => MiBankRepository.ValidateRequest(missingDay));

        var dayOutOfRange = missingDay with { PaymentInterestSpecificDay = 32 };
        Assert.Throws<ValidationException>(() => MiBankRepository.ValidateRequest(dayOutOfRange));

        var validFixed = missingDay with { PaymentInterestSpecificDay = 25 };
        MiBankRepository.ValidateRequest(validFixed);

        var validMaturity = missingDay with { InterestPaymentType = "Maturity", PaymentInterestSpecificDay = null };
        MiBankRepository.ValidateRequest(validMaturity);
    }

    [Fact]
    public void BankInterestSetupRepository_ValidatesTieringRangesAndInterestDays()
    {
        var badTieringNoFrom = new UpsertMiBankInterestSetupRequest(
            new DateOnly(2026, 1, 1), null, "Tiering", 0m, 5.25m, 365, null, 1000000m, null, false);
        Assert.Throws<ValidationException>(() => MiBankInterestSetupRepository.ValidateRequest(badTieringNoFrom));

        var badTieringInverted = new UpsertMiBankInterestSetupRequest(
            new DateOnly(2026, 1, 1), null, "Tiering", 0m, 5.25m, 365, 5000000m, 1000000m, null, false);
        Assert.Throws<ValidationException>(() => MiBankInterestSetupRepository.ValidateRequest(badTieringInverted));

        var badZeroDays = new UpsertMiBankInterestSetupRequest(
            new DateOnly(2026, 1, 1), null, "Flat", 0m, 4.5m, 0, null, null, null, false);
        Assert.Throws<ValidationException>(() => MiBankInterestSetupRepository.ValidateRequest(badZeroDays));

        var validTiering = new UpsertMiBankInterestSetupRequest(
            new DateOnly(2026, 1, 1), null, "Tiering", 500000m, 5.25m, 365, 500000m, 5000000m, null, false);
        MiBankInterestSetupRepository.ValidateRequest(validTiering);
    }

    [Fact]
    public void Counterpart_StampDutyAutoFills10000_WhenLimitMeetsThreshold()
    {
        Assert.Equal(10_000m, MiCounterpartRepository.ResolveStampDuty(10_000_000m, 0m));
        Assert.Equal(10_000m, MiCounterpartRepository.ResolveStampDuty(25_000_000m, 0m));
        Assert.Equal(0m, MiCounterpartRepository.ResolveStampDuty(5_000_000m, 0m));
        Assert.Equal(15_000m, MiCounterpartRepository.ResolveStampDuty(10_000_000m, 15_000m));
    }

    [Fact]
    public void CounterpartCommission_CalculateBreakdown_ComputesIdrAndForeignPrecision()
    {
        var idr = MiCounterpartCommissionRepository.CalculateBreakdown(
            new CalculateCommissionBreakdownRequest(0.15m, "IDR", 11m, 0.043m, 2m));

        Assert.Equal(0.043m, idr.LevyPercent);
        Assert.Equal(0.096396396396m, idr.CommissionPercent);
        Assert.Equal(0.010603603604m, idr.VatPercent);
        Assert.Equal(0.001927927928m, idr.WhtPercent);
        Assert.Equal(0m, idr.KpeiPercent);
        Assert.Equal(0.15m, Math.Round(idr.CommissionPercent + idr.LevyPercent + idr.VatPercent, 10));

        var usd = MiCounterpartCommissionRepository.CalculateBreakdown(
            new CalculateCommissionBreakdownRequest(0.20m, "USD", 11m, 0.043m, 2m));
        Assert.Equal(0.20m, usd.CommissionPercent);
        Assert.Equal(0m, usd.LevyPercent);
        Assert.Equal(0m, usd.VatPercent);
        Assert.Equal(0m, usd.WhtPercent);
    }

    // =========================================================================
    // Sub 3 (Instruments & Market Data) Unit Tests
    // =========================================================================
    [Fact]
    public void DapperApprovalEngine_WhitelistsAll18Sub3Tables()
    {
        string[] sub3Tables =
        [
            "MI_Sectors", "MI_SubSectors", "MI_Industries", "MI_SubIndustries",
            "MI_InstrumentTypes", "MI_Boards", "MI_Instruments", "MI_Universes",
            "MI_InstrumentSyariahs", "MI_BondRatings", "MI_Indices", "MI_InstrumentIndices",
            "MI_BenchmarkIndices", "MI_ClosePrices", "MI_InternalClosePrices",
            "MI_RangePrices", "MI_BondPrices", "MI_MarketAums"
        ];

        foreach (var table in sub3Tables)
            Assert.True(DapperApprovalEngine.IsManagedTable(table));
    }

    [Fact]
    public void InstrumentRepository_ValidatesDynamicRulesByGroupType()
    {
        var baseReq = new UpsertMiInstrumentRequest(
            "AAPL", "Apple Inc.", "AAPL", Guid.NewGuid(), null, null, Guid.NewGuid(),
            null, null, null, null, false, null,
            null, null, null, new DateOnly(2020, 1, 1), "US", null, 100m,
            null, null, null, null, null, 0m, 0m, null, null, false,
            null, null, null, null, null, 0m, null, null, null, null, false);

        // Offshore Equity requires SEDOL
        Assert.Throws<ValidationException>(() => MiInstrumentRepository.ValidateByGroupType(baseReq, 1, null, "USD"));
        MiInstrumentRepository.ValidateByGroupType(baseReq with { Sedol = "2046251" }, 1, null, "USD");
        // Domestic IDR Equity does NOT require SEDOL
        MiInstrumentRepository.ValidateByGroupType(baseReq, 1, null, "IDR");

        // Coupon Bond requires FirstCouponDate and MaturityDate > IssueDate
        var bondReq = baseReq with { Code = "FR0100", IssueDate = new DateOnly(2024, 1, 15), MaturityDate = new DateOnly(2034, 1, 15), FirstCouponDate = null };
        Assert.Throws<ValidationException>(() => MiInstrumentRepository.ValidateByGroupType(bondReq, 2, "Coupon", "IDR"));
        // ZeroCoupon Bond allows null FirstCouponDate
        MiInstrumentRepository.ValidateByGroupType(bondReq, 2, "ZeroCoupon", "IDR");
        // Coupon Bond with FirstCouponDate passes
        MiInstrumentRepository.ValidateByGroupType(bondReq with { FirstCouponDate = new DateOnly(2024, 7, 15) }, 2, "Coupon", "IDR");

        // Time Deposit requires BankId and MaturityDate
        Assert.Throws<ValidationException>(() => MiInstrumentRepository.ValidateByGroupType(baseReq, 3, null, "IDR"));
        MiInstrumentRepository.ValidateByGroupType(baseReq with { BankId = Guid.NewGuid(), MaturityDate = new DateOnly(2027, 1, 1) }, 3, null, "IDR");

        // Mutual Fund requires ReksadanaType
        Assert.Throws<ValidationException>(() => MiInstrumentRepository.ValidateByGroupType(baseReq, 4, null, "IDR"));
        MiInstrumentRepository.ValidateByGroupType(baseReq with { ReksadanaType = "EquityFund" }, 4, null, "IDR");
    }

    [Fact]
    public void InstrumentRepository_GenerateCouponSchedule_ComputesPeriodsAndDays()
    {
        var semi = MiInstrumentRepository.GenerateCouponSchedule(
            new DateOnly(2026, 1, 15), new DateOnly(2028, 1, 15),
            new DateOnly(2026, 7, 15), "SemiAnnual", 6.625m, "Coupon");
        Assert.Equal(4, semi.Count);
        Assert.Equal(new DateOnly(2026, 7, 15), semi[0].CouponToDate);
        Assert.Equal(new DateOnly(2028, 1, 15), semi[^1].CouponToDate);
        Assert.All(semi, r => Assert.True(r.CouponDays > 170));

        var zero = MiInstrumentRepository.GenerateCouponSchedule(
            new DateOnly(2026, 1, 15), new DateOnly(2027, 1, 15),
            null, "SemiAnnual", 0m, "ZeroCoupon");
        Assert.Empty(zero);
    }

    [Fact]
    public void RangePriceRepository_IsPriceOutOfRange_FlagsPriceAndPercentViolations()
    {
        // Within bounds [80..120] and [-5%..+5%]
        Assert.False(MiRangePriceRepository.IsPriceOutOfRange(100m, 103m, 80m, 120m, -5m, 5m));
        // Exceeds +5% change
        Assert.True(MiRangePriceRepository.IsPriceOutOfRange(100m, 108m, 80m, 120m, -5m, 5m));
        // Drops below MinPrice
        Assert.True(MiRangePriceRepository.IsPriceOutOfRange(82m, 79m, 80m, 120m, -10m, 10m));
    }

    // =========================================================================
    // Sub 4 (Fund & Selling Agent / APERD) Unit Tests
    // =========================================================================
    [Fact]
    public void DapperApprovalEngine_WhitelistsAll11Sub4Tables()
    {
        string[] sub4Tables =
        [
            "MI_Funds", "MI_FundFees", "MI_BackLoadSetups", "MI_FundIndices",
            "MI_FundIndexSetups", "MI_FundCashRefs", "MI_SwitchingFunds",
            "MI_CutOffDateAperdDscs", "MI_Agents", "MI_AgentFeeSetups",
            "MI_ParentAgentMovements"
        ];

        foreach (var table in sub4Tables)
            Assert.True(DapperApprovalEngine.IsManagedTable(table));
    }

    [Fact]
    public void FundRepository_ValidatesKpdContractFieldsConditionally()
    {
        var baseFund = new UpsertMiFundRequest(
            "KPD-TEST", "KPD Test Fund", Guid.NewGuid(), "CONV", "FIXED_INCOME", "KPD",
            null, null, new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 1), null, null, null,
            null, null, 1_000_000_000m, 1000m, null, null, null, null, null, null, null, null,
            "NET", "DAILY", 15, null, "MARKET", "13:00",
            null, null, null, null, null,
            "ROUND", 4, "ROUND", 4,
            0m, 0m, 0m, 0m, 0m, 0m, 100_000m, 100_000m, 0m, 0m, 0m,
            true, true, false, false, false, false, false, true, false, true, null, false);

        // KPD without Contract No must fail
        Assert.Throws<ValidationException>(() => MiFundRepository.ValidateRequest(baseFund));

        // KPD with inverted contract dates must fail
        var invertedDates = baseFund with
        {
            KpdNoContract = "KPD/2026/001",
            KpdDateFromContract = new DateOnly(2027, 1, 1),
            KpdDateToContract = new DateOnly(2026, 1, 1)
        };
        Assert.Throws<ValidationException>(() => MiFundRepository.ValidateRequest(invertedDates));

        // KPD with valid contract passes
        var validKpd = baseFund with
        {
            KpdNoContract = "KPD/2026/001",
            KpdDateFromContract = new DateOnly(2026, 1, 1),
            KpdDateToContract = new DateOnly(2028, 12, 31)
        };
        MiFundRepository.ValidateRequest(validKpd);

        // Non-KPD (RD) allows empty contract
        MiFundRepository.ValidateRequest(baseFund with { FundTypeInternalCode = "RD" });
    }

    [Fact]
    public void FundFeeAndBackLoad_ValidateDaysAndHoldingPeriod()
    {
        Assert.Equal(366, MiFundFeeRepository.ResolveDaysInYear(new DateOnly(2024, 6, 15)));
        Assert.Equal(365, MiFundFeeRepository.ResolveDaysInYear(new DateOnly(2026, 1, 1)));

        var badBackLoad = new UpsertMiBackLoadSetupRequest(
            new DateOnly(2026, 1, 1), Guid.NewGuid(), null, 0, 100_000m, 1.5m, null, false);
        Assert.Throws<ValidationException>(() => MiBackLoadSetupRepository.ValidateRequest(badBackLoad));

        MiBackLoadSetupRepository.ValidateRequest(badBackLoad with { HoldingPeriodDays = 30 });
    }

    [Fact]
    public void SwitchingAndAgentFeeSetup_ValidateBusinessGuards()
    {
        var sameId = Guid.NewGuid();
        Assert.Throws<ValidationException>(() =>
            MiSwitchingFundRepository.ValidateRequest(new UpsertMiSwitchingFundRequest(sameId, sameId, "APERD", null, false)));
        MiSwitchingFundRepository.ValidateRequest(new UpsertMiSwitchingFundRequest(sameId, Guid.NewGuid(), "APERD", null, false));

        var baseAgentFee = new UpsertMiAgentFeeSetupRequest(
            new DateOnly(2026, 1, 1), Guid.NewGuid(), Guid.NewGuid(), "SUBSCRIPTION", "Amortization",
            null, 0m, null, 1.0m, 0m, 0m, null, 0, null, false);
        // Amortization requires DateAmortize
        Assert.Throws<ValidationException>(() => MiAgentFeeSetupRepository.ValidateRequest(baseAgentFee));
        MiAgentFeeSetupRepository.ValidateRequest(baseAgentFee with { DateAmortize = new DateOnly(2026, 12, 31) });

        // FlatAmount requires MiFeeAmount > 0
        Assert.Throws<ValidationException>(() =>
            MiAgentFeeSetupRepository.ValidateRequest(baseAgentFee with { FeeType = "FlatAmount", MiFeeAmount = 0m }));
        MiAgentFeeSetupRepository.ValidateRequest(baseAgentFee with { FeeType = "FlatAmount", MiFeeAmount = 250_000m });
    }

    // =========================================================================
    // Sub 5 (Investor/KYC, Additional Org & AML Compliance) Unit Tests
    // =========================================================================
    [Fact]
    public void DapperApprovalEngine_WhitelistsAll13Sub5Tables()
    {
        string[] sub5Tables =
        [
            "MI_Offices", "MI_Employees", "MI_Signatures",
            "MI_FundClientMasters", "MI_FundClientAperds", "MI_FundClientDocuments",
            "MI_RiskProfileScores", "MI_KycRiskProfileScores", "MI_FundRiskProfiles",
            "MI_RiskQuestionnaires", "MI_BlackListNames", "MI_HighRiskValues",
            "MI_HighRiskAlertPics"
        ];

        foreach (var table in sub5Tables)
            Assert.True(DapperApprovalEngine.IsManagedTable(table));
    }

    [Fact]
    public void FundClientMasterRepository_ValidatesIndividualVsInstitutionAndResolvesName()
    {
        var baseInd = new UpsertMiFundClientMasterRequest(
            "IND-TEST", null, null, 1, null, null, null, null, null,
            "ID", "ID", null, null, null, null, null, null, null,
            null, null, null, null, null, null, null, null, null,
            null, null, null, null, null, null, null, null, null, null, null, null,
            null, null, null, null, null, null, null, null, null, null, null, null, null, null, null, null,
            false, null, null, true, null, null, null, null, null, null, null, null, null, null, null, false);

        // Individual with neither Name nor FirstName must fail
        Assert.Throws<ValidationException>(() => MiFundClientMasterRepository.ValidateRequest(baseInd));

        // Individual with FirstName + LastName passes and resolves display name
        var validInd = baseInd with { FirstName = "Budi", LastName = "Santoso" };
        MiFundClientMasterRepository.ValidateRequest(validInd);
        Assert.Equal("Budi Santoso", MiFundClientMasterRepository.ResolveDisplayName(validInd));

        // Institution with neither Name nor CompanyName must fail
        var baseInst = baseInd with { ClientCode = "INS-TEST", InvestorType = 2 };
        Assert.Throws<ValidationException>(() => MiFundClientMasterRepository.ValidateRequest(baseInst));

        // Institution with CompanyName passes
        var validInst = baseInst with { CompanyName = "PT Dana Sejahtera" };
        MiFundClientMasterRepository.ValidateRequest(validInst);
        Assert.Equal("PT Dana Sejahtera", MiFundClientMasterRepository.ResolveDisplayName(validInst));
    }

    [Fact]
    public void RiskProfileScoreRepository_ValidatesNonNegativeAscendingRange()
    {
        Assert.Throws<ValidationException>(() => MiRiskProfileScoreRepository.ValidateRange(-1m, 10m));
        Assert.Throws<ValidationException>(() => MiRiskProfileScoreRepository.ValidateRange(20m, 10m));
        MiRiskProfileScoreRepository.ValidateRange(0m, 15m);
    }

    [Fact]
    public void BlackListNameRepository_CalculateSimilarityPercent_HandlesExactFuzzyAndUnrelated()
    {
        Assert.Equal(100m, MiBlackListNameRepository.CalculateSimilarityPercent("Ahmad Sanctioned Sample", "AHMAD-SANCTIONED SAMPLE!"));
        Assert.True(MiBlackListNameRepository.CalculateSimilarityPercent("AHMAD SANCTIONED SAMPL", "AHMAD SANCTIONED SAMPLE") >= 90m);
        Assert.True(MiBlackListNameRepository.CalculateSimilarityPercent("BUDI SANTOSO", "VIKTOR PETROV SAMPLE") < 40m);
        Assert.Equal(0m, MiBlackListNameRepository.CalculateSimilarityPercent("", "AHMAD"));
    }

    [Fact]
    public void BlackListNameRepository_CalculateAmlCddScore_EscalatesPepCorrectly()
    {
        // Non-PEP: (3 + 3 + 3 + 4.5) * 0.25 = 3.375 -> 3.38
        Assert.Equal(3.38m, MiBlackListNameRepository.CalculateAmlCddScore(false, 3m, 3m, 3m, 4.5m));
        // PEP: effectivePrimary = (3 + 9) / 2 = 6 -> (6 + 3 + 3 + 4.5) * 0.25 = 4.125 -> 4.12 (banker's) or 4.13
        var pepScore = MiBlackListNameRepository.CalculateAmlCddScore(true, 3m, 3m, 3m, 4.5m);
        Assert.True(pepScore >= 4.12m && pepScore <= 4.13m);
        // High-Risk Occupation (9) + PEP + High-Risk Domicile (9) + High-Risk Fund (9)
        var maxScore = MiBlackListNameRepository.CalculateAmlCddScore(true, 9m, 9m, 9m, 9m);
        Assert.Equal(9.00m, maxScore);
    }
}
