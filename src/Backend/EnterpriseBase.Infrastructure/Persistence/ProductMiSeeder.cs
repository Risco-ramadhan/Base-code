using EnterpriseBase.Domain.Constants;
using EnterpriseBase.Domain.Entities;
using EnterpriseBase.Domain.Entities.ProductMi;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace EnterpriseBase.Infrastructure.Persistence;

public sealed class ProductMiSeeder(AppDbContext dbContext, ILogger<ProductMiSeeder> logger)
{
    public async Task SeedAsync(List<AppMenu> menus, Dictionary<string, AppRole> roles, CancellationToken ct = default)
    {
        await SeedProductMiMenusAndApprovalRulesAsync(menus, roles, ct);
        await SeedMasterValuesIfMissingAsync(ct);

        // Seed domain master & sample records once (idempotent check on MST_Currency)
        if (await dbContext.MiCurrencies.AnyAsync(ct))
        {
            await BackfillLegacyMasterDataDefaultsAsync(ct);
            return;
        }

        var now = DateTime.UtcNow;
        var today = DateOnly.FromDateTime(now);

        static T Approved<T>(T entity, string docNo, DateTime ts) where T : ApprovableEntity<Guid>
        {
            entity.Id = entity.Id == Guid.Empty ? Guid.NewGuid() : entity.Id;
            entity.DocumentNumber = docNo;
            entity.ApprovalStatus = ApprovalStatus.Approved;
            entity.SubmittedAt = ts;
            entity.SubmittedBy = "SYSTEM";
            entity.FinalizedAt = ts;
            entity.FinalizedBy = "SYSTEM";
            entity.StatusRemarks = "Seeded baseline ProductMI master data.";
            return entity;
        }

        // 1. Currencies & FX Rates
        var idr = Approved(new MiCurrency { Code = "IDR", Name = "Indonesian Rupiah", Symbol = "Rp", DecimalPrecision = 2, IsBaseCurrency = true }, "CUR-SEED-0001", now);
        var usd = Approved(new MiCurrency { Code = "USD", Name = "US Dollar", Symbol = "$", DecimalPrecision = 2, IsBaseCurrency = false }, "CUR-SEED-0002", now);
        var sgd = Approved(new MiCurrency { Code = "SGD", Name = "Singapore Dollar", Symbol = "S$", DecimalPrecision = 2, IsBaseCurrency = false }, "CUR-SEED-0003", now);
        dbContext.MiCurrencies.AddRange(idr, usd, sgd);

        dbContext.MiCurrencyRates.AddRange(
            Approved(new MiCurrencyRate { RateDate = today, FromCurrencyId = usd.Id, ToCurrencyId = idr.Id, RateType = MiRateType.BI, Rate = 15850.2500000000m, SourceTemplate = "BI_JISDOR" }, "FXR-SEED-0001", now),
            Approved(new MiCurrencyRate { RateDate = today, FromCurrencyId = sgd.Id, ToCurrencyId = idr.Id, RateType = MiRateType.BI, Rate = 11842.7500000000m, SourceTemplate = "BI_JISDOR" }, "FXR-SEED-0002", now)
        );

        // 2. Market Holidays
        dbContext.MiMarketHolidays.AddRange(
            Approved(new MiMarketHoliday { HolidayDate = new DateOnly(today.Year, 1, 1), MarketCode = "IDX", Description = "New Year's Day", IsSettlementHoliday = true, IsTradingHoliday = true }, "HOL-SEED-0001", now),
            Approved(new MiMarketHoliday { HolidayDate = new DateOnly(today.Year, 8, 17), MarketCode = "IDX", Description = "Indonesian Independence Day", IsSettlementHoliday = true, IsTradingHoliday = true }, "HOL-SEED-0002", now)
        );

        // 3. Company & Departments
        var company = new MiCompany
        {
            Id = Guid.NewGuid(),
            Code = "PMIAM",
            Name = "PT ProductMI Asset Management",
            Npwp = "01.234.567.8-012.000",
            Email = "ops@productmi.co.id",
            Phone = "+62-21-5000-8899",
            Address = "SCBD Lot 28, Jl. Jend. Sudirman Kav. 52-53, Jakarta Selatan"
        };
        dbContext.MiCompanies.Add(company);
        dbContext.MiDepartments.AddRange(
            new MiDepartment { Id = Guid.NewGuid(), CompanyId = company.Id, Code = "INV", Name = "Investment & Dealing", Description = "Front Office Portfolio Management & OMS" },
            new MiDepartment { Id = Guid.NewGuid(), CompanyId = company.Id, Code = "UR", Name = "Unit Registry & Investor Ops", Description = "KYC, S-INVEST, APERD, Subscription/Redemption" },
            new MiDepartment { Id = Guid.NewGuid(), CompanyId = company.Id, Code = "FA", Name = "Fund Accounting & Valuation", Description = "EOD Trails, Close NAV, Journal & TB Reconcile" },
            new MiDepartment { Id = Guid.NewGuid(), CompanyId = company.Id, Code = "COMP", Name = "Compliance & Risk Management", Description = "AML/CFT Watchlist, Risk Profile & Exposure Limit" }
        );

        // 4. Banks & Branches
        var bca = Approved(new MiBank { Code = "BCA", Name = "PT Bank Central Asia Tbk", SwiftCode = "CENAIDJA", BiCode = "014", InterestDaysBasis = MiInterestDaysBasis.Actual365, InterestPaymentType = MiInterestPaymentType.Maturity, IsCustodian = true, IsTimeDepositEligible = true }, "BNK-SEED-0001", now);
        var bmri = Approved(new MiBank { Code = "BMRI", Name = "PT Bank Mandiri (Persero) Tbk", SwiftCode = "BMRIIDJA", BiCode = "008", InterestDaysBasis = MiInterestDaysBasis.Actual365, InterestPaymentType = MiInterestPaymentType.Monthly, IsCustodian = true, IsTimeDepositEligible = true }, "BNK-SEED-0002", now);
        var cimb = Approved(new MiBank { Code = "CIMB", Name = "PT Bank CIMB Niaga Tbk", SwiftCode = "BNIAIDJA", BiCode = "022", InterestDaysBasis = MiInterestDaysBasis.Actual360, InterestPaymentType = MiInterestPaymentType.SpecificDate, SpecificPaymentDay = 25, IsCustodian = true, IsTimeDepositEligible = true }, "BNK-SEED-0003", now);
        dbContext.MiBanks.AddRange(bca, bmri, cimb);

        var bcaScbd = Approved(new MiBankBranch { BankId = bca.Id, BranchCode = "001-SCBD", Name = "KCU Sudirman SCBD", City = "Jakarta Selatan", Address = "Jl. Jend. Sudirman Kav. 52" }, "BRN-SEED-0001", now);
        var bmriPlaza = Approved(new MiBankBranch { BankId = bmri.Id, BranchCode = "008-PLAZA", Name = "KC Plaza Mandiri Gatot Subroto", City = "Jakarta Selatan", Address = "Jl. Jend. Gatot Subroto Kav. 36-38" }, "BRN-SEED-0002", now);
        dbContext.MiBankBranches.AddRange(bcaScbd, bmriPlaza);

        // 5. Counterparts & Commissions
        var cpBroker1 = Approved(new MiCounterpart { Code = "CC", Name = "PT Mandiri Sekuritas", CounterpartType = MiCounterpartType.Broker, BicCode = "MANSIDJA", Npwp = "01.300.111.2-054.000" }, "CTP-SEED-0001", now);
        var cpBroker2 = Approved(new MiCounterpart { Code = "DX", Name = "PT Bahana Sekuritas", CounterpartType = MiCounterpartType.Broker, BicCode = "BAHAIDJA", Npwp = "01.300.222.3-054.000" }, "CTP-SEED-0002", now);
        var cpCustodian = Approved(new MiCounterpart { Code = "CUST-BCA", Name = "BCA Securities Services (Custodian)", CounterpartType = MiCounterpartType.Custodian, BicCode = "CENAIDJA" }, "CTP-SEED-0003", now);
        dbContext.MiCounterparts.AddRange(cpBroker1, cpBroker2, cpCustodian);

        dbContext.MiCounterpartCommissions.Add(Approved(new MiCounterpartCommission
        {
            EffectiveDate = today,
            CounterpartId = cpBroker1.Id,
            CurrencyId = idr.Id,
            BoardType = MiBoardType.RG,
            BrokerageFeePct = 0.1500m,
            CommissionPct = 0.1000m,
            LevyPct = 0.0430m,
            KpeiPct = 0.0100m,
            VatPct = 11.0000m,
            WhtPct = 2.0000m
        }, "CCM-SEED-0001", now));

        // 6. Holdings, Issuers, Sectors, SubSectors, Universe & Instruments
        var hDjarum = Approved(new MiHolding { Code = "HLD-DJRM", Name = "Djarum Group" }, "HLD-SEED-0001", now);
        var hSov = Approved(new MiHolding { Code = "HLD-SOV", Name = "Republic of Indonesia / Sovereign" }, "HLD-SEED-0002", now);
        dbContext.MiHoldings.AddRange(hDjarum, hSov);

        var issBbca = Approved(new MiIssuer { HoldingId = hDjarum.Id, Code = "ISS-BBCA", Name = "PT Bank Central Asia Tbk", Rating = "idAAA", CountryCode = "ID" }, "ISS-SEED-0001", now);
        var issGov = Approved(new MiIssuer { HoldingId = hSov.Id, Code = "ISS-RI", Name = "Pemerintah Republik Indonesia (Kemenkeu)", Rating = "BBB", CountryCode = "ID" }, "ISS-SEED-0002", now);
        var issBi = Approved(new MiIssuer { HoldingId = hSov.Id, Code = "ISS-BI", Name = "Bank Indonesia", Rating = "idAAA", CountryCode = "ID" }, "ISS-SEED-0003", now);
        dbContext.MiIssuers.AddRange(issBbca, issGov, issBi);

        var secFin = Approved(new MiSector { Code = "IDXFIN", Name = "Financials" }, "SEC-SEED-0001", now);
        var secGov = Approved(new MiSector { Code = "SOV", Name = "Government & Monetary" }, "SEC-SEED-0002", now);
        dbContext.MiSectors.AddRange(secFin, secGov);

        var subBank = Approved(new MiSubSector { SectorId = secFin.Id, Code = "FIN-BNK", Name = "Commercial Banks" }, "SSC-SEED-0001", now);
        var subSov = Approved(new MiSubSector { SectorId = secGov.Id, Code = "SOV-BND", Name = "Sovereign Debt & Central Bank Bills" }, "SSC-SEED-0002", now);
        dbContext.MiSubSectors.AddRange(subBank, subSov);

        var univCore = Approved(new MiInstrumentUniverse { Code = "UNIV-CORE", Name = "Core Approved Investment Universe", Description = "IC-approved liquid equities, sovereign bonds, and SRBI" }, "UNV-SEED-0001", now);
        dbContext.MiInstrumentUniverses.Add(univCore);

        var insBbca = Approved(new MiInstrument
        {
            Code = "BBCA",
            Name = "Bank Central Asia Tbk",
            IsinCode = "ID1000109507",
            InstrumentGroup = MiInstrumentGroup.Equity,
            SubType = MiInstrumentSubType.Stock,
            IssuerId = issBbca.Id,
            SubSectorId = subBank.Id,
            InstrumentUniverseId = univCore.Id,
            CurrencyId = idr.Id,
            MarketCode = "IDX",
            LotSize = 100
        }, "INS-SEED-0001", now);

        var insFr0100 = Approved(new MiInstrument
        {
            Code = "FR0100",
            Name = "Obligasi Negara Republik Indonesia Seri FR0100",
            IsinCode = "IDG000023707",
            InstrumentGroup = MiInstrumentGroup.Bond,
            SubType = MiInstrumentSubType.GovBond,
            IssuerId = issGov.Id,
            SubSectorId = subSov.Id,
            InstrumentUniverseId = univCore.Id,
            CurrencyId = idr.Id,
            MarketCode = "IDX",
            LotSize = 1,
            CouponRatePct = 6.6250m,
            IssueDate = new DateOnly(2023, 8, 24),
            MaturityDate = new DateOnly(2034, 2, 15),
            CouponFrequencyPerYear = 2,
            InterestDaysBasis = MiInterestDaysBasis.ActualActual
        }, "INS-SEED-0002", now);

        var insSrbi = Approved(new MiInstrument
        {
            Code = "SRBI-12M-2026",
            Name = "Sekuritas Rupiah Bank Indonesia 12 Bulan",
            IsinCode = "IDBI20261201",
            InstrumentGroup = MiInstrumentGroup.Bond,
            SubType = MiInstrumentSubType.SRBI,
            IssuerId = issBi.Id,
            SubSectorId = subSov.Id,
            InstrumentUniverseId = univCore.Id,
            CurrencyId = idr.Id,
            MarketCode = "BI",
            LotSize = 1,
            CouponRatePct = 6.8500m,
            IssueDate = today.AddMonths(-1),
            MaturityDate = today.AddMonths(11),
            InterestDaysBasis = MiInterestDaysBasis.Actual360
        }, "INS-SEED-0003", now);

        var insTdBmri = Approved(new MiInstrument
        {
            Code = "TD-BMRI-1M",
            Name = "Deposito Berjangka Bank Mandiri 1 Bulan",
            InstrumentGroup = MiInstrumentGroup.TimeDeposit,
            SubType = MiInstrumentSubType.Deposit,
            SubSectorId = subBank.Id,
            CurrencyId = idr.Id,
            MarketCode = "OTC",
            LotSize = 1,
            CouponRatePct = 5.5000m,
            InterestDaysBasis = MiInterestDaysBasis.Actual365
        }, "INS-SEED-0004", now);

        dbContext.MiInstruments.AddRange(insBbca, insFr0100, insSrbi, insTdBmri);

        dbContext.MiInstrumentSyariahs.Add(Approved(new MiInstrumentSyariah
        {
            EffectiveDate = today,
            InstrumentId = insFr0100.Id,
            PeriodLabel = "DES OJK 2026-II",
            IsSyariahCompliant = false
        }, "SYR-SEED-0001", now));

        dbContext.MiBenchmarkIndices.Add(Approved(new MiBenchmarkIndex
        {
            IndexDate = today,
            IndexCode = "JCI",
            IndexName = "Jakarta Composite Index (IHSG)",
            IndexValue = 7385.4215000000m,
            Source = "IDX"
        }, "BMK-SEED-0001", now));

        dbContext.MiClosePrices.AddRange(
            Approved(new MiClosePrice { PriceDate = today, InstrumentId = insBbca.Id, PriceSource = MiPriceSource.IDX, ClosePrice = 10250.0000000000m, BidPrice = 10225.0000000000m, AskPrice = 10275.0000000000m }, "CPR-SEED-0001", now),
            Approved(new MiClosePrice { PriceDate = today, InstrumentId = insFr0100.Id, PriceSource = MiPriceSource.PHEI, ClosePrice = 99.8425123400m, DirtyPrice = 101.4218000000m, AccruedInterest = 1.5792876600m }, "CPR-SEED-0002", now),
            Approved(new MiClosePrice { PriceDate = today, InstrumentId = insSrbi.Id, PriceSource = MiPriceSource.PHEI, ClosePrice = 94.1256789000m }, "CPR-SEED-0003", now)
        );

        // 7. Funds, Fund Cash Accounts & Multi-Share Class Mapping
        var fundEq = Approved(new MiFund
        {
            FundCode = "MI-EQ01",
            FundName = "Reksa Dana ProductMI Saham Unggulan",
            FundType = MiFundType.Equity,
            FundCategory = "OpenEnd",
            FundTypeInternal = "Retail",
            CurrencyId = idr.Id,
            CustodianBankId = bca.Id,
            SafekeepingAccountNo = "SK-BCA-9901001",
            SinvestCode = "PMIEQ01IDR00",
            IsinCode = "IDN000490101",
            LaunchDate = new DateOnly(2022, 3, 15),
            IsMultishareParent = true,
            AllowSwitching = true,
            NeedRecon = true,
            ManagementFeePct = 2.0000m,
            CustodyFeePct = 0.2000m,
            MaxSubscriptionFeePct = 2.0000m,
            MaxRedemptionFeePct = 1.0000m,
            MaxSwitchingFeePct = 1.0000m,
            DefaultSubscriptionFeePct = 1.0000m,
            DefaultRedemptionFeePct = 0.5000m,
            DefaultSwitchingFeePct = 0.5000m,
            DefaultRedemptionPaymentDays = 2,
            NavDecimalPrecision = 4,
            UnitDecimalPlaces = 4,
            MinInitialSubscription = 100_000m,
            MinSubsequentSubscription = 100_000m,
            MinRedemptionAmount = 100_000m,
            MinRemainingBalanceUnits = 100m,
            MinRemainingBalanceAmount = 100_000m,
            MinSwitchOutAmount = 100_000m,
            MinSwitchInAmount = 100_000m,
            Description = "Reksa Dana Saham unggulan multishare (Induk)."
        }, "FND-SEED-0001", now);

        var fundEqClassA = Approved(new MiFund
        {
            FundCode = "MI-EQ01A",
            FundName = "Reksa Dana ProductMI Saham Unggulan Kelas A",
            FundType = MiFundType.Equity,
            FundCategory = "OpenEnd",
            FundTypeInternal = "Retail",
            CurrencyId = idr.Id,
            CustodianBankId = bca.Id,
            SafekeepingAccountNo = "SK-BCA-9901001A",
            SinvestCode = "PMIEQ01AIDR0",
            IsinCode = "IDN000490102",
            LaunchDate = new DateOnly(2023, 1, 10),
            AllowSwitching = true,
            NeedRecon = true,
            ManagementFeePct = 2.0000m,
            CustodyFeePct = 0.2000m,
            MaxSubscriptionFeePct = 2.0000m,
            MaxRedemptionFeePct = 1.0000m,
            MaxSwitchingFeePct = 1.0000m,
            DefaultSubscriptionFeePct = 1.0000m,
            DefaultRedemptionFeePct = 0.5000m,
            DefaultSwitchingFeePct = 0.5000m,
            DefaultRedemptionPaymentDays = 2,
            NavDecimalPrecision = 4,
            UnitDecimalPlaces = 4,
            MinInitialSubscription = 100_000m,
            MinSubsequentSubscription = 100_000m,
            MinRedemptionAmount = 100_000m,
            MinRemainingBalanceUnits = 100m,
            MinRemainingBalanceAmount = 100_000m,
            MinSwitchOutAmount = 100_000m,
            MinSwitchInAmount = 100_000m,
            Description = "Share Class A (Retail)."
        }, "FND-SEED-0002", now);

        var fundFi = Approved(new MiFund
        {
            FundCode = "MI-FI01",
            FundName = "Reksa Dana ProductMI Pendapatan Tetap Utama",
            FundType = MiFundType.FixedIncome,
            FundCategory = "OpenEnd",
            FundTypeInternal = "Retail",
            CurrencyId = idr.Id,
            CustodianBankId = bmri.Id,
            SafekeepingAccountNo = "SK-BMRI-8802001",
            SinvestCode = "PMIFI01IDR00",
            IsinCode = "IDN000490201",
            LaunchDate = new DateOnly(2021, 7, 1),
            AllowSwitching = true,
            NeedRecon = true,
            ManagementFeePct = 1.2500m,
            CustodyFeePct = 0.1500m,
            MaxSubscriptionFeePct = 1.0000m,
            MaxRedemptionFeePct = 1.0000m,
            MaxSwitchingFeePct = 0.5000m,
            DefaultSubscriptionFeePct = 0.5000m,
            DefaultRedemptionFeePct = 0.5000m,
            DefaultSwitchingFeePct = 0.2500m,
            DefaultRedemptionPaymentDays = 2,
            NavDecimalPrecision = 4,
            UnitDecimalPlaces = 4,
            MinInitialSubscription = 100_000m,
            MinSubsequentSubscription = 100_000m,
            MinRedemptionAmount = 100_000m,
            MinRemainingBalanceUnits = 100m,
            MinRemainingBalanceAmount = 100_000m,
            MinSwitchOutAmount = 100_000m,
            MinSwitchInAmount = 100_000m,
            Description = "Reksa Dana Pendapatan Tetap Non-Multishare (SBN & SRBI)."
        }, "FND-SEED-0003", now);

        dbContext.MiFunds.AddRange(fundEq, fundEqClassA, fundFi);

        dbContext.MiFundCashAccounts.AddRange(
            Approved(new MiFundCashAccount { FundId = fundEq.Id, BankId = bca.Id, BankBranchId = bcaScbd.Id, CurrencyId = idr.Id, AccountNumber = "500-991-0001", AccountName = "RD ProductMI Saham Unggulan - Subs", Purpose = MiCashAccountPurpose.Subscription, IsPublic = true, IsDefaultInvestment = true }, "FCR-SEED-0001", now),
            Approved(new MiFundCashAccount { FundId = fundFi.Id, BankId = bmri.Id, BankBranchId = bmriPlaza.Id, CurrencyId = idr.Id, AccountNumber = "102-000-8802001", AccountName = "RD ProductMI Pendapatan Tetap - Subs", Purpose = MiCashAccountPurpose.Subscription, IsPublic = true, IsDefaultInvestment = true }, "FCR-SEED-0002", now)
        );

        dbContext.MiFundMultiShareClasses.Add(Approved(new MiFundMultiShareClass
        {
            EffectiveDate = new DateOnly(2023, 1, 10),
            ParentFundId = fundEq.Id,
            ChildFundId = fundEqClassA.Id,
            ShareClassCode = "CLASS-A",
            AllocationRatioPct = 100.0000m
        }, "MSC-SEED-0001", now));

        dbContext.MiInternalClosePrices.Add(Approved(new MiInternalClosePrice
        {
            PriceDate = today,
            FundId = fundFi.Id,
            InstrumentId = insFr0100.Id,
            ClosePrice = 99.8456789123m,
            Remarks = "Internal valuation override (10-decimal precision test)"
        }, "ICP-SEED-0001", now));

        dbContext.MiAumMarkets.Add(Approved(new MiAumMarket
        {
            ReportDate = today,
            FundManagerCode = "PMIAM",
            FundManagerName = "PT ProductMI Asset Management",
            FundCategory = "All Mutual Funds",
            TotalAumAmount = 14850000000000.0000m,
            CurrencyId = idr.Id
        }, "AUM-SEED-0001", now));

        // 8. Agents & Fee Rules
        var agDirect = Approved(new MiAgent { AgentCode = "AG-DIR01", Name = "Direct Sales Desk Jakarta", AgentType = MiAgentType.DirectSales, Email = "sales@productmi.co.id", Phone = "+62-21-5000-8801", BankId = bca.Id, BankAccountNo = "500-112-3344" }, "AGN-SEED-0001", now);
        var agAperd = Approved(new MiAgent { AgentCode = "APERD-BMRI", Name = "APERD PT Bank Mandiri Tbk", AgentType = MiAgentType.APERD, Email = "aperd@bankmandiri.co.id", Phone = "+62-21-5299-7777", BankId = bmri.Id, BankAccountNo = "102-000-556677" }, "AGN-SEED-0002", now);
        dbContext.MiAgents.AddRange(agDirect, agAperd);

        dbContext.MiAgentFeeRules.Add(Approved(new MiAgentFeeRule
        {
            AgentId = agAperd.Id,
            FundId = fundEq.Id,
            EffectiveFrom = today,
            SharingFeeType = MiSharingFeeType.ManagementFee,
            SharePct = 40.0000m,
            IsDirect = false
        }, "AFR-SEED-0001", now));

        // 9. Compliance: Blacklist, Risk Appetite Tiers, Questionnaire & Fund Risk Profile
        dbContext.MiBlacklistEntries.AddRange(
            Approved(new MiBlacklistEntry { WatchlistSource = MiWatchlistSource.OFAC_SDN, ExternalCode = "OFAC-34912", FullName = "VIKTOR VOLKOV", AliasName = "V. VOLKOV", PassportNumber = "RU9988112", Occupation = "Arms Broker", Description = "OFAC SDN sample watchlist entry" }, "BLK-SEED-0001", now),
            Approved(new MiBlacklistEntry { WatchlistSource = MiWatchlistSource.Judol, ExternalCode = "JUDOL-2026-01", FullName = "BUDI SANTOSO JUDOL", KtpNumber = "3174011122334455", AccountNumber = "8899001122", BankName = "Bank Sample", Description = "PPATK / OJK Judol Watchlist sample" }, "BLK-SEED-0002", now),
            Approved(new MiBlacklistEntry { WatchlistSource = MiWatchlistSource.DTTOT, ExternalCode = "DTTOT-8812", FullName = "AHMAD AL-FAROOK", AliasName = "ABU FAROOK", KtpNumber = "3201998877665544", Description = "DTTOT sample entry" }, "BLK-SEED-0003", now)
        );

        var tierCons = Approved(new MiRiskAppetiteTier { Code = "CONSERVATIVE", Name = "Conservative (Low Risk)", MinScore = 4, MaxScore = 7, RiskLevelOrder = 1, Description = "Prioritas menjaga pokok investasi (Pasar Uang / Obligasi jangka pendek)." }, "RT-SEED-0001", now);
        var tierMod = Approved(new MiRiskAppetiteTier { Code = "MODERATE", Name = "Moderate (Medium Risk)", MinScore = 8, MaxScore = 12, RiskLevelOrder = 2, Description = "Keseimbangan imbal hasil dan stabilitas (Pendapatan Tetap / Campuran)." }, "RT-SEED-0002", now);
        var tierAggr = Approved(new MiRiskAppetiteTier { Code = "AGGRESSIVE", Name = "Aggressive (High Risk)", MinScore = 13, MaxScore = 20, RiskLevelOrder = 3, Description = "Pertumbuhan jangka panjang dengan toleransi fluktuasi tinggi (Saham)." }, "RT-SEED-0003", now);
        dbContext.MiRiskAppetiteTiers.AddRange(tierCons, tierMod, tierAggr);

        var q1 = Approved(new MiRiskQuestionnaire { QuestionCode = "Q01", SortOrder = 1, QuestionText = "Berapa lama horizon waktu investasi Anda?" }, "RQ-SEED-0001", now);
        var q2 = Approved(new MiRiskQuestionnaire { QuestionCode = "Q02", SortOrder = 2, QuestionText = "Apa tujuan utama investasi Anda?" }, "RQ-SEED-0002", now);
        var q3 = Approved(new MiRiskQuestionnaire { QuestionCode = "Q03", SortOrder = 3, QuestionText = "Bagaimana reaksi Anda jika nilai investasi turun 15% dalam sebulan?" }, "RQ-SEED-0003", now);
        var q4 = Approved(new MiRiskQuestionnaire { QuestionCode = "Q04", SortOrder = 4, QuestionText = "Pengalaman Anda pada instrumen pasar modal?" }, "RQ-SEED-0004", now);
        dbContext.MiRiskQuestionnaires.AddRange(q1, q2, q3, q4);

        var q1Opt3 = new MiRiskQuestionOption { Id = Guid.NewGuid(), QuestionnaireId = q1.Id, OptionCode = "C", OptionText = "> 5 Tahun", ScoreWeight = 4, SortOrder = 3 };
        var q2Opt3 = new MiRiskQuestionOption { Id = Guid.NewGuid(), QuestionnaireId = q2.Id, OptionCode = "C", OptionText = "Pertumbuhan modal agresif jangka panjang", ScoreWeight = 4, SortOrder = 3 };
        var q3Opt2 = new MiRiskQuestionOption { Id = Guid.NewGuid(), QuestionnaireId = q3.Id, OptionCode = "B", OptionText = "Tahan posisi & evaluasi fundamental", ScoreWeight = 3, SortOrder = 2 };
        var q4Opt3 = new MiRiskQuestionOption { Id = Guid.NewGuid(), QuestionnaireId = q4.Id, OptionCode = "C", OptionText = "Berpengalaman (> 3 tahun di Saham/Obligasi)", ScoreWeight = 4, SortOrder = 3 };

        dbContext.MiRiskQuestionOptions.AddRange(
            new MiRiskQuestionOption { Id = Guid.NewGuid(), QuestionnaireId = q1.Id, OptionCode = "A", OptionText = "< 1 Tahun", ScoreWeight = 1, SortOrder = 1 },
            new MiRiskQuestionOption { Id = Guid.NewGuid(), QuestionnaireId = q1.Id, OptionCode = "B", OptionText = "1 - 5 Tahun", ScoreWeight = 2, SortOrder = 2 },
            q1Opt3,
            new MiRiskQuestionOption { Id = Guid.NewGuid(), QuestionnaireId = q2.Id, OptionCode = "A", OptionText = "Likuiditas & keamanan pokok", ScoreWeight = 1, SortOrder = 1 },
            new MiRiskQuestionOption { Id = Guid.NewGuid(), QuestionnaireId = q2.Id, OptionCode = "B", OptionText = "Pendapatan berkala & pertumbuhan moderat", ScoreWeight = 2, SortOrder = 2 },
            q2Opt3,
            new MiRiskQuestionOption { Id = Guid.NewGuid(), QuestionnaireId = q3.Id, OptionCode = "A", OptionText = "Segera mencairkan seluruh investasi", ScoreWeight = 1, SortOrder = 1 },
            q3Opt2,
            new MiRiskQuestionOption { Id = Guid.NewGuid(), QuestionnaireId = q3.Id, OptionCode = "C", OptionText = "Menambah investasi (buy on dip)", ScoreWeight = 4, SortOrder = 3 },
            new MiRiskQuestionOption { Id = Guid.NewGuid(), QuestionnaireId = q4.Id, OptionCode = "A", OptionText = "Pemula / Deposito saja", ScoreWeight = 1, SortOrder = 1 },
            new MiRiskQuestionOption { Id = Guid.NewGuid(), QuestionnaireId = q4.Id, OptionCode = "B", OptionText = "Pernah berinvestasi di Reksa Dana", ScoreWeight = 2, SortOrder = 2 },
            q4Opt3
        );

        dbContext.MiFundRiskProfileRules.AddRange(
            Approved(new MiFundRiskProfileRule { FundId = fundEq.Id, RiskAppetiteTierId = tierAggr.Id, Notes = "Reksa Dana Saham sesuai untuk investor Agresif" }, "FRP-SEED-0001", now),
            Approved(new MiFundRiskProfileRule { FundId = fundFi.Id, RiskAppetiteTierId = tierMod.Id, Notes = "Reksa Dana Pendapatan Tetap sesuai untuk investor Moderat" }, "FRP-SEED-0002", now)
        );

        // 10. Sample Fund Clients (1 Individual Approved + 1 Institution Draft)
        var clientInd = Approved(new MiFundClient
        {
            ClientCode = "CLT-IND-0001",
            CifNumber = "CIF-2026-00001",
            InvestorType = MiInvestorType.Individual,
            SalesChannel = MiSalesChannel.Direct,
            AgentId = agDirect.Id,
            DisplayName = "Risco Ramadhan",
            SidNumber = "IDD123456789012",
            IfuaNumber = "PMI010000000123",
            IfuaStatus = MiIfuaStatus.Active,
            OnlineFlag = true,
            AssetOwner = "Self",
            KycStatementType = "Electronic",
            EffectiveRiskTierId = tierAggr.Id,
            EffectiveRiskAppetiteCode = tierAggr.Code,
            LastAmendmentAt = now
        }, "CLT-SEED-0001", now);

        var assessmentInd = new MiClientRiskAssessment
        {
            Id = Guid.NewGuid(),
            FundClientId = clientInd.Id,
            AssessmentDate = now,
            TotalScore = 15,
            ComputedRiskTierId = tierAggr.Id,
            ComputedRiskTierCode = tierAggr.Code,
            AnswersJson = "[{\"questionCode\":\"Q01\",\"optionCode\":\"C\",\"score\":4},{\"questionCode\":\"Q02\",\"optionCode\":\"C\",\"score\":4},{\"questionCode\":\"Q03\",\"optionCode\":\"B\",\"score\":3},{\"questionCode\":\"Q04\",\"optionCode\":\"C\",\"score\":4}]",
            IsActive = true,
            Notes = "Initial KYC risk assessment"
        };
        clientInd.ActiveRiskAssessmentId = assessmentInd.Id;

        var clientInst = new MiFundClient
        {
            Id = Guid.NewGuid(),
            DocumentNumber = "CLT-SEED-0002",
            ApprovalStatus = ApprovalStatus.Draft,
            ClientCode = "CLT-INS-0001",
            CifNumber = "CIF-2026-00002",
            InvestorType = MiInvestorType.Institution,
            SalesChannel = MiSalesChannel.APERD,
            AgentId = agAperd.Id,
            DisplayName = "Dana Pensiun Nusantara Sejahtera",
            IfuaStatus = MiIfuaStatus.Pending,
            IsActive = true,
            IsSellingAgent = false,
            AssetOwner = "Pension Fund Beneficiaries",
            KycStatementType = "Electronic",
            Description = "Calon nasabah institusi via APERD Mandiri (Draft menunggu submit approval)"
        };

        dbContext.MiFundClients.AddRange(clientInd, clientInst);
        dbContext.MiClientRiskAssessments.Add(assessmentInd);

        dbContext.MiFundClientIndividualProfiles.Add(new MiFundClientIndividualProfile
        {
            Id = Guid.NewGuid(),
            FundClientId = clientInd.Id,
            FullName = "Risco Ramadhan",
            NikNumber = "3174051995010001",
            NpwpNumber = "88.123.456.7-012.000",
            BirthPlace = "Jakarta",
            BirthDate = new DateOnly(1995, 1, 15),
            Gender = "Male",
            Nationality = "ID",
            IdentityCity = "Jakarta Selatan",
            IdentityAddress = "Jl. Kemang Raya No. 18, Jakarta Selatan",
            Email = "risco.investor@example.com",
            PhoneNumber = "+62-812-9000-1122",
            Occupation = "Technology Architect",
            EmployerName = "PT Nusantara Digital",
            IncomeBracket = "> 500 Juta / Tahun",
            SourceOfFund = "Gaji & Bonus",
            IsPep = false
        });

        dbContext.MiFundClientInstitutionProfiles.Add(new MiFundClientInstitutionProfile
        {
            Id = Guid.NewGuid(),
            FundClientId = clientInst.Id,
            CompanyName = "Dana Pensiun Nusantara Sejahtera",
            DeedNumber = "AHU-0018291.AH.01.01",
            DeedDate = new DateOnly(2015, 5, 20),
            NpwpNumber = "02.555.666.7-011.000",
            NibNumber = "9120301122334",
            DomicileCountry = "ID",
            LegalForm = "Dana Pensiun",
            IndustrySector = "Financial Services",
            AssetSizeBracket = "> 1 Triliun",
            AnnualRevenue = 250000000000m,
            OfficeAddress = "Jl. HR Rasuna Said Kav. C-11, Kuningan, Jakarta",
            ContactPersonName = "Hendra Wijaya",
            ContactEmail = "treasury@dpns.co.id",
            ContactPhone = "+62-21-520-9911",
            AuthorizedSignatoryName = "Drs. Bambang Suryadi"
        });

        dbContext.MiFundClientBankAccounts.Add(new MiFundClientBankAccount
        {
            Id = Guid.NewGuid(),
            FundClientId = clientInd.Id,
            BankId = bca.Id,
            BankBranchId = bcaScbd.Id,
            CurrencyId = idr.Id,
            AccountNumber = "5270112233",
            AccountHolderName = "Risco Ramadhan",
            IsDefaultRedemption = true
        });

        dbContext.MiFundClientBeneficialOwners.Add(new MiFundClientBeneficialOwner
        {
            Id = Guid.NewGuid(),
            FundClientId = clientInd.Id,
            FullName = "Risco Ramadhan",
            Relationship = "Self",
            IdentityType = "KTP",
            IdentityNumber = "3174051995010001",
            Nationality = "ID",
            OwnershipPct = 100.0000m,
            IsPep = false
        });

        dbContext.MiClientAmendmentSnapshots.Add(new MiClientAmendmentSnapshot
        {
            Id = Guid.NewGuid(),
            FundClientId = clientInd.Id,
            VersionNumber = 1,
            ChangeType = "CREATE",
            SnapshotJson = "{\"clientCode\":\"CLT-IND-0001\",\"displayName\":\"Risco Ramadhan\",\"sid\":\"IDD123456789012\",\"riskAppetite\":\"AGGRESSIVE\"}",
            Remarks = "Initial seeded KYC record",
            RecordedBy = "SYSTEM",
            RecordedAt = now
        });

        await dbContext.SaveChangesAsync(ct);
        logger.LogInformation("Seeded ProductMI Fase 1 master, compliance, fund, and investor KYC sample data.");
    }

    private async Task SeedProductMiMenusAndApprovalRulesAsync(
        List<AppMenu> existingMenus,
        Dictionary<string, AppRole> roles,
        CancellationToken ct)
    {
        var existingCodes = existingMenus.Select(m => m.Code).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var miMenus = new List<AppMenu>
        {
            new()
            {
                Id = Guid.NewGuid(),
                Code = "MI_MASTER_VALUE",
                Title = "Master Value",
                SectionTitle = "MI MASTER DATA",
                Icon = "mdi-tag-multiple-outline",
                RoutePath = "/mi/master-values",
                PermissionCode = Permissions.MiReference.View,
                RequiredModule = ClientModules.MiMasterData,
                BadgeText = "LOOKUP",
                BadgeColor = "info",
                SortOrder = 95,
                IsVisible = true,
                IsSystemMenu = true,
                RequiresApproval = true
            },
            new()
            {
                Id = Guid.NewGuid(),
                Code = "MI_REFERENCE",
                Title = "Reference & Banks",
                SectionTitle = "MI MASTER DATA",
                Icon = "mdi-bank-outline",
                RoutePath = "/mi/reference",
                PermissionCode = Permissions.MiReference.View,
                RequiredModule = ClientModules.MiMasterData,
                SortOrder = 100,
                IsVisible = true,
                IsSystemMenu = true,
                RequiresApproval = true
            },
            new()
            {
                Id = Guid.NewGuid(),
                Code = "MI_INSTRUMENTS",
                Title = "Instruments & Prices",
                SectionTitle = "MI MASTER DATA",
                Icon = "mdi-chart-line-variant",
                RoutePath = "/mi/instruments",
                PermissionCode = Permissions.MiInstruments.View,
                RequiredModule = ClientModules.MiMasterData,
                SortOrder = 110,
                IsVisible = true,
                IsSystemMenu = true,
                RequiresApproval = true
            },
            new()
            {
                Id = Guid.NewGuid(),
                Code = "MI_FUNDS",
                Title = "Funds & Agents",
                SectionTitle = "MI MASTER DATA",
                Icon = "mdi-briefcase-variant-outline",
                RoutePath = "/mi/funds",
                PermissionCode = Permissions.MiFunds.View,
                RequiredModule = ClientModules.MiMasterData,
                BadgeText = "MI",
                BadgeColor = "primary",
                SortOrder = 120,
                IsVisible = true,
                IsSystemMenu = true,
                RequiresApproval = true
            },
            new()
            {
                Id = Guid.NewGuid(),
                Code = "MI_CLIENTS",
                Title = "Fund Clients & KYC",
                SectionTitle = "MI UNIT REGISTRY",
                Icon = "mdi-account-tie-outline",
                RoutePath = "/mi/clients",
                PermissionCode = Permissions.MiClients.View,
                RequiredModule = ClientModules.MiUnitRegistry,
                BadgeText = "KYC",
                BadgeColor = "success",
                SortOrder = 130,
                IsVisible = true,
                IsSystemMenu = true,
                RequiresApproval = true
            },
            new()
            {
                Id = Guid.NewGuid(),
                Code = "MI_COMPLIANCE",
                Title = "Blacklist & Risk Matrix",
                SectionTitle = "MI COMPLIANCE",
                Icon = "mdi-shield-alert-outline",
                RoutePath = "/mi/compliance",
                PermissionCode = Permissions.MiCompliance.View,
                RequiredModule = ClientModules.MiCompliance,
                BadgeText = "AML",
                BadgeColor = "warning",
                SortOrder = 140,
                IsVisible = true,
                IsSystemMenu = true,
                RequiresApproval = true
            }
        };

        var toAdd = miMenus.Where(m => !existingCodes.Contains(m.Code)).ToList();
        if (toAdd.Count > 0)
        {
            await dbContext.Menus.AddRangeAsync(toAdd, ct);
            await dbContext.SaveChangesAsync(ct);
            existingMenus.AddRange(toAdd);
        }

        // Ensure SUPER_ADMIN and ADMIN have access to all MI menus and permissions
        var allPermissions = await dbContext.Permissions.ToListAsync(ct);
        var miPermList = allPermissions.Where(p => p.Code.StartsWith("MI.", StringComparison.OrdinalIgnoreCase)).ToList();
        var miMenuList = existingMenus.Where(m => m.Code.StartsWith("MI_", StringComparison.OrdinalIgnoreCase)).ToList();

        foreach (var roleCode in new[] { "SUPER_ADMIN", "ADMIN" })
        {
            if (!roles.TryGetValue(roleCode, out var role)) continue;

            var existingPermIds = await dbContext.RolePermissions
                .Where(rp => rp.RoleId == role.Id)
                .Select(rp => rp.PermissionId)
                .ToHashSetAsync(ct);

            foreach (var perm in miPermList.Where(p => !existingPermIds.Contains(p.Id)))
                dbContext.RolePermissions.Add(new RolePermission { RoleId = role.Id, PermissionId = perm.Id });

            var existingMenuIds = await dbContext.RoleMenus
                .Where(rm => rm.RoleId == role.Id)
                .Select(rm => rm.MenuId)
                .ToHashSetAsync(ct);

            foreach (var menu in miMenuList.Where(m => !existingMenuIds.Contains(m.Id)))
                dbContext.RoleMenus.Add(new RoleMenu { RoleId = role.Id, MenuId = menu.Id });
        }

        await dbContext.SaveChangesAsync(ct);

        // Configure default 1-step Maker-Checker Approval Rule for MI menus if not yet configured
        if (roles.TryGetValue("ADMIN", out var adminRole) && roles.TryGetValue("SUPER_ADMIN", out var superRole))
        {
            foreach (var menu in miMenuList)
            {
                var hasSteps = await dbContext.MenuApprovalSteps.AnyAsync(s => s.MenuId == menu.Id, ct);
                if (!hasSteps)
                {
                    if (menu.Code == "MI_CLIENTS")
                    {
                        // 2-step KYC Approval: Step 1 Admin/UR Checker -> Step 2 SuperAdmin/Compliance Final
                        dbContext.MenuApprovalSteps.AddRange(
                            new MenuApprovalStep { Id = Guid.NewGuid(), MenuId = menu.Id, StepOrder = 1, StepName = "Unit Registry KYC Check", ApproverRoleId = adminRole.Id, IsMandatory = true },
                            new MenuApprovalStep { Id = Guid.NewGuid(), MenuId = menu.Id, StepOrder = 2, StepName = "Compliance Final Approval", ApproverRoleId = superRole.Id, IsMandatory = true }
                        );
                    }
                    else
                    {
                        dbContext.MenuApprovalSteps.Add(new MenuApprovalStep
                        {
                            Id = Guid.NewGuid(),
                            MenuId = menu.Id,
                            StepOrder = 1,
                            StepName = "Checker Approval",
                            ApproverRoleId = adminRole.Id,
                            IsMandatory = true
                        });
                    }
                }
            }
            await dbContext.SaveChangesAsync(ct);
        }
    }

    private async Task SeedMasterValuesIfMissingAsync(CancellationToken ct)
    {
        if (await dbContext.MiMasterValues.AnyAsync(ct)) return;

        var now = DateTime.UtcNow;
        var seq = 1;
        MiMasterValue Mv(string type, string code, string descOne, string? descTwo = null, int priority = 1, decimal? score = null, bool isHighRisk = false) => new()
        {
            Id = Guid.NewGuid(),
            DocumentNumber = $"MVL-SEED-{seq++:0000}",
            TypeCode = type,
            Code = code,
            DescOne = descOne,
            DescTwo = descTwo,
            Priority = priority,
            Score = score,
            IsHighRisk = isHighRisk,
            IsActive = true,
            ApprovalStatus = ApprovalStatus.Approved,
            SubmittedAt = now,
            SubmittedBy = "SYSTEM",
            FinalizedAt = now,
            FinalizedBy = "SYSTEM",
            StatusRemarks = "Seeded baseline ProductMI Master Value catalog."
        };

        var items = new List<MiMasterValue>
        {
            // COUNTRY (with FATF High-Risk flag & AML Score)
            Mv("COUNTRY", "ID", "Indonesia", "IDN", 1, 1.0m, false),
            Mv("COUNTRY", "SG", "Singapore", "SGP", 2, 1.0m, false),
            Mv("COUNTRY", "US", "United States", "USA", 3, 1.5m, false),
            Mv("COUNTRY", "JP", "Japan", "JPN", 4, 1.0m, false),
            Mv("COUNTRY", "GB", "United Kingdom", "GBR", 5, 1.0m, false),
            Mv("COUNTRY", "HK", "Hong Kong", "HKG", 6, 1.5m, false),
            Mv("COUNTRY", "MY", "Malaysia", "MYS", 7, 1.5m, false),
            Mv("COUNTRY", "KP", "North Korea (DPRK)", "PRK", 98, 5.0m, true),
            Mv("COUNTRY", "IR", "Iran", "IRN", 99, 5.0m, true),

            // BOND_RATING (PEFINDO / S&P Priority 1=AAA .. 4=AA- per Freedcamp)
            Mv("BOND_RATING", "AAA", "idAAA / AAA (Prime)", "Highest Credit Quality", 1, 1.0m, false),
            Mv("BOND_RATING", "AA+", "idAA+ / AA+ (High Grade)", "Very Strong Capacity", 2, 1.5m, false),
            Mv("BOND_RATING", "AA", "idAA / AA (High Grade)", "Strong Capacity", 3, 2.0m, false),
            Mv("BOND_RATING", "AA-", "idAA- / AA- (High Grade)", "Strong Capacity (-)", 4, 2.5m, false),
            Mv("BOND_RATING", "A+", "idA+ / A+ (Upper Medium)", "Adequate Capacity (+)", 5, 3.0m, false),
            Mv("BOND_RATING", "A", "idA / A (Upper Medium)", "Adequate Capacity", 6, 3.5m, false),
            Mv("BOND_RATING", "BBB", "idBBB / BBB (Investment Grade)", "Moderate Credit Risk", 7, 4.0m, false),
            Mv("BOND_RATING", "BB", "idBB / BB (Non-Investment)", "Speculative Grade", 8, 5.0m, true),

            // KYC_RISK_PROFILE
            Mv("KYC_RISK_PROFILE", "LOW", "Low Risk", "Standard CDD", 1, 1.0m, false),
            Mv("KYC_RISK_PROFILE", "MEDIUM", "Medium Risk", "Standard / Periodic CDD", 2, 2.5m, false),
            Mv("KYC_RISK_PROFILE", "HIGH", "High Risk", "Enhanced Due Diligence (EDD)", 3, 5.0m, true),

            // OCCUPATION
            Mv("OCCUPATION", "PRIVATE_EMP", "Karyawan Swasta", "Private Employee", 1, 1.0m, false),
            Mv("OCCUPATION", "CIVIL_SERVANT", "PNS / ASN / BUMN", "Government / SOE Employee", 2, 2.0m, false),
            Mv("OCCUPATION", "ENTREPRENEUR", "Wiraswasta / Pengusaha", "Business Owner", 3, 2.5m, false),
            Mv("OCCUPATION", "PROFESSIONAL", "Profesional (Dokter/Pengacara/Akuntan)", "Licensed Professional", 4, 2.0m, false),
            Mv("OCCUPATION", "PEP_OFFICIAL", "Pejabat Negara / Politik (PEP)", "Politically Exposed Person", 5, 5.0m, true),

            // SOURCE_OF_FUND
            Mv("SOURCE_OF_FUND", "SALARY", "Gaji / Penghasilan Rutin", "Employment Salary", 1, 1.0m, false),
            Mv("SOURCE_OF_FUND", "BUSINESS_PROFIT", "Hasil Usaha / Dividen", "Business Operating Profit", 2, 2.0m, false),
            Mv("SOURCE_OF_FUND", "INVESTMENT", "Hasil Investasi", "Investment Proceeds", 3, 1.5m, false),
            Mv("SOURCE_OF_FUND", "INHERITANCE", "Warisan / Hibah", "Inheritance / Grant", 4, 2.5m, false),
            Mv("SOURCE_OF_FUND", "CASH_INTENSIVE", "Transaksi Tunai Intensif", "High-Risk Cash Intensive", 5, 4.5m, true),

            // INVESTMENT_OBJECTIVE
            Mv("INVESTMENT_OBJECTIVE", "GROWTH", "Pertumbuhan Modal (Capital Growth)", "Long-Term Appreciation", 1, 1.0m, false),
            Mv("INVESTMENT_OBJECTIVE", "INCOME", "Pendapatan Berkala (Income)", "Dividend / Coupon Yield", 2, 1.0m, false),
            Mv("INVESTMENT_OBJECTIVE", "LIQUIDITY", "Likuiditas & Keamanan Dana", "Capital Preservation", 3, 1.0m, false),
            Mv("INVESTMENT_OBJECTIVE", "SPECULATION", "Spekulasi / Trading Jangka Pendek", "Short-Term Trading", 4, 3.0m, false),

            // LINE_OF_BUSINESS
            Mv("LINE_OF_BUSINESS", "FINANCE", "Jasa Keuangan & Perbankan", "Financial Services", 1, 1.5m, false),
            Mv("LINE_OF_BUSINESS", "MANUFACTURING", "Manufaktur & Industri", "Manufacturing", 2, 1.5m, false),
            Mv("LINE_OF_BUSINESS", "TECHNOLOGY", "Teknologi Informasi & Telekomunikasi", "Technology & Telco", 3, 1.5m, false),
            Mv("LINE_OF_BUSINESS", "MINING_OIL", "Pertambangan, Migas & Komoditas", "Extractive Industries", 4, 3.5m, true),

            // COMPANY_TYPE & CHARACTERISTIC
            Mv("COMPANY_TYPE", "PT", "Perseroan Terbatas (PT)", "Limited Liability Company", 1, 1.0m, false),
            Mv("COMPANY_TYPE", "PT_TBK", "PT Terbuka (Tbk)", "Public Listed Company", 2, 1.0m, false),
            Mv("COMPANY_TYPE", "YAYASAN", "Yayasan / Dana Pensiun", "Foundation / Pension Fund", 3, 2.0m, false),
            Mv("COMPANY_TYPE", "OFFSHORE_SPV", "Offshore Trust / SPV", "Special Purpose Vehicle", 4, 4.5m, true),

            Mv("CHARACTERISTIC", "PRIVATE_CORP", "Swasta Nasional", "Domestic Private", 1, 1.0m, false),
            Mv("CHARACTERISTIC", "BUMN", "BUMN / BUMD", "State-Owned Enterprise", 2, 1.0m, false),
            Mv("CHARACTERISTIC", "FOREIGN_PMA", "PMA / Multinasional", "Foreign Direct Investment", 3, 2.0m, false),

            // RELIGION, MARITAL_STATUS, EDUCATION, FUND_CATEGORY
            Mv("RELIGION", "ISLAM", "Islam", null, 1, null, false),
            Mv("RELIGION", "KRISTEN", "Kristen Protestan", null, 2, null, false),
            Mv("RELIGION", "KATOLIK", "Katolik", null, 3, null, false),
            Mv("RELIGION", "HINDU", "Hindu", null, 4, null, false),
            Mv("RELIGION", "BUDDHA", "Buddha", null, 5, null, false),

            Mv("MARITAL_STATUS", "SINGLE", "Belum Menikah", "Single", 1, null, false),
            Mv("MARITAL_STATUS", "MARRIED", "Menikah", "Married", 2, null, false),
            Mv("MARITAL_STATUS", "DIVORCED", "Cerai", "Divorced / Widowed", 3, null, false),

            Mv("EDUCATION", "S1", "Sarjana (S1)", "Bachelor's Degree", 1, null, false),
            Mv("EDUCATION", "S2", "Magister (S2)", "Master's Degree", 2, null, false),
            Mv("EDUCATION", "S3", "Doktor (S3)", "Doctorate", 3, null, false),
            Mv("EDUCATION", "SMA", "SMA / Sederajat", "High School", 4, null, false),

            Mv("FUND_CATEGORY", "OPEN_END", "Open-End Mutual Fund", "Reksa Dana Terbuka", 1, null, false),
            Mv("FUND_CATEGORY", "CLOSE_END", "Close-End / Protected", "Reksa Dana Terproteksi", 2, null, false),
            Mv("FUND_CATEGORY", "ETF", "Exchange Traded Fund", "ETF", 3, null, false),
            Mv("FUND_CATEGORY", "KPD", "Kontrak Pengelolaan Dana", "Discretionary Fund", 4, null, false)
        };

        await dbContext.MiMasterValues.AddRangeAsync(items, ct);
        await dbContext.SaveChangesAsync(ct);
        logger.LogInformation("Seeded {Count} baseline Master Value lookup entries.", items.Count);
    }

    private async Task BackfillLegacyMasterDataDefaultsAsync(CancellationToken ct)
    {
        var changed = false;

        var legacyFunds = await dbContext.MiFunds.Where(f => f.UnitDecimalPlaces == 0).ToListAsync(ct);
        foreach (var f in legacyFunds)
        {
            f.FundCategory ??= "OpenEnd";
            f.FundTypeInternal ??= "Retail";
            f.AllowSwitching = true;
            f.NeedRecon = true;
            f.DefaultRedemptionPaymentDays = 2;
            f.UnitDecimalPlaces = 4;
            f.NavRoundingMode = MiRoundingMode.HalfUp;
            f.UnitRoundingMode = MiRoundingMode.RoundDown;
            f.MinInitialSubscription = 100_000m;
            f.MinSubsequentSubscription = 100_000m;
            f.MinRedemptionAmount = 100_000m;
            f.MinRemainingBalanceUnits = 100m;
            f.MinRemainingBalanceAmount = 100_000m;
            f.MinSwitchOutAmount = 100_000m;
            f.MinSwitchInAmount = 100_000m;
            if (f.DefaultSubscriptionFeePct == 0m) f.DefaultSubscriptionFeePct = Math.Min(1.0m, f.MaxSubscriptionFeePct > 0 ? f.MaxSubscriptionFeePct : 1.0m);
            if (f.DefaultRedemptionFeePct == 0m) f.DefaultRedemptionFeePct = Math.Min(0.5m, f.MaxRedemptionFeePct > 0 ? f.MaxRedemptionFeePct : 0.5m);
            if (f.DefaultSwitchingFeePct == 0m) f.DefaultSwitchingFeePct = Math.Min(0.5m, f.MaxSwitchingFeePct > 0 ? f.MaxSwitchingFeePct : 0.5m);
            changed = true;
        }

        var legacyInstruments = await dbContext.MiInstruments.Where(i => i.LotInShare == 0 || string.IsNullOrEmpty(i.CountryCode)).ToListAsync(ct);
        foreach (var inst in legacyInstruments)
        {
            if (inst.LotInShare <= 0) inst.LotInShare = inst.InstrumentGroup == MiInstrumentGroup.Equity ? 100 : 1;
            if (string.IsNullOrWhiteSpace(inst.CountryCode)) inst.CountryCode = "ID";
            changed = true;
        }

        var legacyBanks = await dbContext.MiBanks.Where(b => string.IsNullOrEmpty(b.CountryCode)).ToListAsync(ct);
        foreach (var b in legacyBanks)
        {
            b.CountryCode = "ID";
            changed = true;
        }

        var legacyCounterparts = await dbContext.MiCounterparts.Where(c => string.IsNullOrEmpty(c.CountryCode) || c.DecimalPlaces == 0).ToListAsync(ct);
        foreach (var cp in legacyCounterparts)
        {
            if (string.IsNullOrWhiteSpace(cp.CountryCode)) cp.CountryCode = "ID";
            if (cp.DecimalPlaces == 0) cp.DecimalPlaces = 2;
            changed = true;
        }

        var legacyComms = await dbContext.MiCounterpartCommissions.Where(c => string.IsNullOrEmpty(c.CommissionCode)).ToListAsync(ct);
        foreach (var cm in legacyComms)
        {
            cm.CommissionCode = cm.DocumentNumber;
            if (cm.IncomeTaxSellPct == 0m) cm.IncomeTaxSellPct = 0.10m;
            changed = true;
        }

        var legacyAgents = await dbContext.MiAgents.Where(a => a.AgentLevel == null).ToListAsync(ct);
        foreach (var ag in legacyAgents)
        {
            ag.AgentLevel = ag.AgentType == MiAgentType.DirectSales ? "HQ" : "Branch";
            ag.AgentGroup = ag.AgentType == MiAgentType.APERD ? "BankAPERD" : "Internal";
            ag.ManagementFeeCalculation ??= "DailyNav";
            ag.SharingFeeCalculation ??= "DailyAum";
            ag.UsePph23 = true;
            ag.UsePpn = true;
            ag.AllowedFifo = true;
            changed = true;
        }

        if (changed)
        {
            await dbContext.SaveChangesAsync(ct);
            logger.LogInformation("Backfilled MI Master Data parity defaults on existing records.");
        }
    }
}
