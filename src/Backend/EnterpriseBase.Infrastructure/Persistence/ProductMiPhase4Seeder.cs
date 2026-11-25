using EnterpriseBase.Domain.Constants;
using EnterpriseBase.Domain.Entities;
using EnterpriseBase.Domain.Entities.ProductMi;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace EnterpriseBase.Infrastructure.Persistence;

public sealed class ProductMiPhase4Seeder(AppDbContext dbContext, ILogger<ProductMiPhase4Seeder> logger)
{
    public async Task SeedAsync(List<AppMenu> existingMenus, Dictionary<string, AppRole> roles, CancellationToken ct = default)
    {
        await SeedPhase4MenusAndPermissionsAsync(existingMenus, roles, ct);

        if (await dbContext.MiChartOfAccountMappings.AnyAsync(ct))
        {
            return;
        }

        var idr = await dbContext.MiCurrencies.FirstOrDefaultAsync(x => x.Code == "IDR", ct);
        var bca = await dbContext.MiBanks.FirstOrDefaultAsync(x => x.Code == "BCA", ct);
        var bmri = await dbContext.MiBanks.FirstOrDefaultAsync(x => x.Code == "BMRI", ct);
        var fundEq = await dbContext.MiFunds.FirstOrDefaultAsync(x => x.FundCode == "MI-EQ01", ct);
        var fundFi = await dbContext.MiFunds.FirstOrDefaultAsync(x => x.FundCode == "MI-FI01", ct);
        var insBbca = await dbContext.MiInstruments.FirstOrDefaultAsync(x => x.Code == "BBCA", ct);
        var insFr = await dbContext.MiInstruments.FirstOrDefaultAsync(x => x.Code == "FR0100", ct);

        if (idr is null || bca is null || bmri is null || fundEq is null || fundFi is null || insBbca is null)
        {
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
            entity.StatusRemarks = "Seeded ProductMI Fase 4 Fund Accounting baseline.";
            return entity;
        }

        // 1. Chart of Account / TB Mapping Accounts (Custodian <-> Internal GL + Dynamic Journal Events)
        dbContext.MiChartOfAccountMappings.AddRange(
            Approved(new MiChartOfAccountMapping { CustodianBankId = bca.Id, CustodianAccountCode = "101001", CustodianAccountName = "Cash in Bank Custodian", InternalAccountCode = "110100", InternalAccountName = "Kas di Bank Kustodian", NormalBalance = MiNormalBalance.Debit, ToleranceAmount = 1000m, JournalEventCode = MiJournalEventCode.SUBS }, "COA-SEED-0001", now),
            Approved(new MiChartOfAccountMapping { CustodianBankId = bca.Id, CustodianAccountCode = "121001", CustodianAccountName = "Equity Portfolio at Fair Value", InternalAccountCode = "120100", InternalAccountName = "Portofolio Efek Ekuitas (FVTPL)", NormalBalance = MiNormalBalance.Debit, ToleranceAmount = 5000m, JournalEventCode = MiJournalEventCode.INVEST_BUY }, "COA-SEED-0002", now),
            Approved(new MiChartOfAccountMapping { CustodianBankId = bmri.Id, CustodianAccountCode = "122001", CustodianAccountName = "Fixed Income / SBN / SRBI Portfolio", InternalAccountCode = "120200", InternalAccountName = "Portofolio Efek Utang & SRBI", NormalBalance = MiNormalBalance.Debit, ToleranceAmount = 5000m, JournalEventCode = MiJournalEventCode.INVEST_BUY }, "COA-SEED-0003", now),
            Approved(new MiChartOfAccountMapping { CustodianBankId = bca.Id, CustodianAccountCode = "210001", CustodianAccountName = "Accrued Management & Custody Fee", InternalAccountCode = "210100", InternalAccountName = "Utang Biaya Pengelolaan & Kustodian", NormalBalance = MiNormalBalance.Credit, ToleranceAmount = 1000m, JournalEventCode = MiJournalEventCode.FEE_MGMT }, "COA-SEED-0004", now),
            Approved(new MiChartOfAccountMapping { CustodianBankId = bca.Id, CustodianAccountCode = "310001", CustodianAccountName = "Unit Holder Capital (Subscription/Redemption)", InternalAccountCode = "310100", InternalAccountName = "Modal Unit Penyertaan", NormalBalance = MiNormalBalance.Credit, ToleranceAmount = 1000m, JournalEventCode = MiJournalEventCode.SUBS }, "COA-SEED-0005", now),
            Approved(new MiChartOfAccountMapping { CustodianBankId = bca.Id, CustodianAccountCode = "410001", CustodianAccountName = "Subscription & Switching Fee Payable", InternalAccountCode = "210200", InternalAccountName = "Utang Fee Subscription / Switching", NormalBalance = MiNormalBalance.Credit, ToleranceAmount = 500m, JournalEventCode = MiJournalEventCode.SUBS_FEE }, "COA-SEED-0006", now)
        );

        // 2. Initial EOD Batch Run (Completed)
        var eodBatch = new MiEodBatchRun
        {
            Id = Guid.NewGuid(),
            BatchNumber = "EOD-SEED-0001",
            ValuationDate = today,
            FundId = fundEq.Id,
            BatchScope = MiEodBatchScope.FullEod,
            RunStatus = MiEodBatchStatus.Completed,
            StepSummaryJson = "{\"portfolioValuations\":2,\"closeNavs\":2,\"journalsPosted\":3}",
            LogMessages = "EOD Portfolio Valuation, Close NAV & Dynamic Fund Journals generated cleanly."
        };
        dbContext.MiEodBatchRuns.Add(eodBatch);

        // 3. Portfolio Valuations (PVR)
        dbContext.MiPortfolioValuations.Add(new MiPortfolioValuation
        {
            Id = Guid.NewGuid(),
            EodBatchRunId = eodBatch.Id,
            ValuationDate = today,
            FundId = fundEq.Id,
            InstrumentId = insBbca.Id,
            HoldingUnits = 50000m,
            AvgCostPrice = 10225.0000000000m,
            AvgFxRate = 1.0000000000m,
            MarketClosePrice = 10250.0000000000m,
            MarketValueBase = 512500000.0000m,
            UnrealizedGainLoss = 1250000.0000m,
            AccruedCouponOrInterest = 0m
        });

        if (insFr is not null)
        {
            dbContext.MiPortfolioValuations.Add(new MiPortfolioValuation
            {
                Id = Guid.NewGuid(),
                EodBatchRunId = eodBatch.Id,
                ValuationDate = today,
                FundId = fundFi.Id,
                InstrumentId = insFr.Id,
                HoldingUnits = 5000000000m,
                AvgCostPrice = 99.5000000000m,
                AvgFxRate = 1.0000000000m,
                MarketClosePrice = 99.8456789123m,
                MarketValueBase = 4992283945.6150m,
                UnrealizedGainLoss = 17283945.6150m,
                AccruedCouponOrInterest = 78964383.0000m
            });
        }

        // 4. Close NAV (Approved & Synced)
        dbContext.MiCloseNavs.AddRange(
            Approved(new MiCloseNav
            {
                EodBatchRunId = eodBatch.Id,
                NavDate = today,
                FundId = fundEq.Id,
                TotalAssets = 85250000000m,
                TotalLiabilities = 250000000m,
                NetAssetValue = 85000000000m,
                OutstandingUnits = 55721916.4328000000m,
                NavPerUnit = 1525.4321000000m,
                NavSource = MiNavSource.Calculated,
                IsSyncedToClosePrice = true,
                Notes = "Close NAV Harian MI-EQ01 (Multishare Parent)"
            }, "NAV-SEED-0001", now),
            Approved(new MiCloseNav
            {
                EodBatchRunId = eodBatch.Id,
                NavDate = today,
                FundId = fundFi.Id,
                TotalAssets = 62150000000m,
                TotalLiabilities = 150000000m,
                NetAssetValue = 62000000000m,
                OutstandingUnits = 48409135.2723000000m,
                NavPerUnit = 1280.7500000000m,
                NavSource = MiNavSource.Calculated,
                IsSyncedToClosePrice = true,
                Notes = "Close NAV Harian MI-FI01 (Non-Multishare)"
            }, "NAV-SEED-0002", now)
        );

        // 5. Balanced Double-Entry Fund Journals (TotalDebit == TotalCredit strictly enforced)
        var jSubs = new MiJournalHeader
        {
            Id = Guid.NewGuid(),
            JournalNumber = "JRN-SEED-0001",
            EodBatchRunId = eodBatch.Id,
            PostingDate = today,
            FundId = fundEq.Id,
            JournalEventCode = MiJournalEventCode.SUBS,
            SourceEntityType = nameof(MiUnitTransaction),
            Description = "Posting Subscription Direct + Fee — MI-EQ01 (SUB-SEED-0001)",
            TotalDebit = 100000000.0000m,
            TotalCredit = 100000000.0000m
        };
        var jInvest = new MiJournalHeader
        {
            Id = Guid.NewGuid(),
            JournalNumber = "JRN-SEED-0002",
            EodBatchRunId = eodBatch.Id,
            PostingDate = today,
            FundId = fundEq.Id,
            JournalEventCode = MiJournalEventCode.INVEST_BUY,
            SourceEntityType = nameof(MiInvestmentExecution),
            Description = "Posting Buy Equity BBCA 500 Lots — MI-EQ01 (DLG-SEED-0001)",
            TotalDebit = 512078225.0000m,
            TotalCredit = 512078225.0000m
        };
        dbContext.MiJournalHeaders.AddRange(jSubs, jInvest);

        dbContext.MiJournalLines.AddRange(
            new MiJournalLine { Id = Guid.NewGuid(), JournalHeaderId = jSubs.Id, LineNo = 1, InternalAccountCode = "110100", AccountName = "Kas di Bank Kustodian", DebitAmount = 100000000.0000m, CreditAmount = 0m, CurrencyId = idr.Id, FxRate = 1m, BaseAmount = 100000000.0000m },
            new MiJournalLine { Id = Guid.NewGuid(), JournalHeaderId = jSubs.Id, LineNo = 2, InternalAccountCode = "310100", AccountName = "Modal Unit Penyertaan", DebitAmount = 0m, CreditAmount = 99009900.9901m, CurrencyId = idr.Id, FxRate = 1m, BaseAmount = 99009900.9901m },
            new MiJournalLine { Id = Guid.NewGuid(), JournalHeaderId = jSubs.Id, LineNo = 3, InternalAccountCode = "210200", AccountName = "Utang Fee Subscription / Switching", DebitAmount = 0m, CreditAmount = 990099.0099m, CurrencyId = idr.Id, FxRate = 1m, BaseAmount = 990099.0099m },
            new MiJournalLine { Id = Guid.NewGuid(), JournalHeaderId = jInvest.Id, LineNo = 1, InternalAccountCode = "120100", AccountName = "Portofolio Efek Ekuitas (FVTPL)", DebitAmount = 512078225.0000m, CreditAmount = 0m, CurrencyId = idr.Id, FxRate = 1m, BaseAmount = 512078225.0000m },
            new MiJournalLine { Id = Guid.NewGuid(), JournalHeaderId = jInvest.Id, LineNo = 2, InternalAccountCode = "110100", AccountName = "Kas di Bank Kustodian", DebitAmount = 0m, CreditAmount = 512078225.0000m, CurrencyId = idr.Id, FxRate = 1m, BaseAmount = 512078225.0000m }
        );

        // 6. TB Reconcile with Bank Kustodian (Multishare Parent MI-EQ01 + Non-Multishare MI-FI01) & Lock
        var tbMulti = Approved(new MiTbReconcileBatch
        {
            ValueDate = today,
            CustodianBankId = bca.Id,
            FundId = fundEq.Id,
            IsMultishareParent = true,
            TotalAccounts = 3,
            MatchedCount = 2,
            WithinToleranceCount = 1,
            MismatchCount = 0,
            Notes = "TB Reconcile Multishare Parent MI-EQ01 vs BCA Custodian"
        }, "TBR-SEED-0001", now);

        var tbNonMulti = Approved(new MiTbReconcileBatch
        {
            ValueDate = today,
            CustodianBankId = bmri.Id,
            FundId = fundFi.Id,
            IsMultishareParent = false,
            TotalAccounts = 2,
            MatchedCount = 1,
            WithinToleranceCount = 0,
            MismatchCount = 1,
            Notes = "TB Reconcile Non-Multishare MI-FI01 vs Bank Mandiri Custodian"
        }, "TBR-SEED-0002", now);

        dbContext.MiTbReconcileBatches.AddRange(tbMulti, tbNonMulti);

        dbContext.MiTbReconcileItems.AddRange(
            new MiTbReconcileItem { Id = Guid.NewGuid(), BatchId = tbMulti.Id, InternalAccountCode = "120100", AccountName = "Portofolio Efek Ekuitas (FVTPL)", CustodianAccountCode = "121001", GlBalance = 512078225.0000m, BkBalance = 512078225.0000m, Variance = 0m, ToleranceAmount = 5000m, MatchStatus = MiTbMatchStatus.Matched },
            new MiTbReconcileItem { Id = Guid.NewGuid(), BatchId = tbMulti.Id, InternalAccountCode = "310100", AccountName = "Modal Unit Penyertaan", CustodianAccountCode = "310001", GlBalance = 99009900.9901m, BkBalance = 99009900.9901m, Variance = 0m, ToleranceAmount = 1000m, MatchStatus = MiTbMatchStatus.Matched },
            new MiTbReconcileItem { Id = Guid.NewGuid(), BatchId = tbMulti.Id, InternalAccountCode = "210200", AccountName = "Utang Fee Subscription / Switching", CustodianAccountCode = "410001", GlBalance = 990099.0099m, BkBalance = 990100.0000m, Variance = -0.9901m, ToleranceAmount = 500m, MatchStatus = MiTbMatchStatus.WithinTolerance },
            new MiTbReconcileItem { Id = Guid.NewGuid(), BatchId = tbNonMulti.Id, InternalAccountCode = "120200", AccountName = "Portofolio Efek Utang & SRBI", CustodianAccountCode = "122001", GlBalance = 4992283945.6150m, BkBalance = 4992283945.6150m, Variance = 0m, ToleranceAmount = 5000m, MatchStatus = MiTbMatchStatus.Matched },
            new MiTbReconcileItem { Id = Guid.NewGuid(), BatchId = tbNonMulti.Id, InternalAccountCode = "210100", AccountName = "Utang Biaya Pengelolaan & Kustodian", CustodianAccountCode = "210001", GlBalance = 150000000.0000m, BkBalance = 150025000.0000m, Variance = -25000.0000m, ToleranceAmount = 1000m, MatchStatus = MiTbMatchStatus.Mismatch }
        );

        dbContext.MiTbReconcileLocks.Add(new MiTbReconcileLock
        {
            Id = Guid.NewGuid(),
            ValueDate = today,
            FundId = fundEq.Id,
            IsLocked = true,
            LockedAt = now,
            LockedBy = "SYSTEM",
            Remarks = "Locked after Multishare TB Reconcile cleared"
        });

        await dbContext.SaveChangesAsync(ct);
        logger.LogInformation("Seeded ProductMI Fase 4 Fund Accounting, EOD, Close NAV, Journals & TB Reconcile baseline.");
    }

    private async Task SeedPhase4MenusAndPermissionsAsync(
        List<AppMenu> existingMenus,
        Dictionary<string, AppRole> roles,
        CancellationToken ct)
    {
        var existingCodes = existingMenus.Select(m => m.Code).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var phase4Menus = new List<AppMenu>
        {
            new()
            {
                Id = Guid.NewGuid(),
                Code = "MI_EOD_NAV",
                Title = "EOD Trails & Close NAV",
                SectionTitle = "MI FUND ACCOUNTING",
                Icon = "mdi-clock-check-outline",
                RoutePath = "/mi/eod-nav",
                PermissionCode = Permissions.MiEodNav.View,
                RequiredModule = ClientModules.MiFundAccounting,
                BadgeText = "EOD",
                BadgeColor = "success",
                SortOrder = 160,
                IsVisible = true,
                IsSystemMenu = true,
                RequiresApproval = true
            },
            new()
            {
                Id = Guid.NewGuid(),
                Code = "MI_JOURNALS",
                Title = "Fund Journal & COA",
                SectionTitle = "MI FUND ACCOUNTING",
                Icon = "mdi-book-open-page-variant-outline",
                RoutePath = "/mi/journals",
                PermissionCode = Permissions.MiFundJournal.View,
                RequiredModule = ClientModules.MiFundAccounting,
                SortOrder = 162,
                IsVisible = true,
                IsSystemMenu = true,
                RequiresApproval = false
            },
            new()
            {
                Id = Guid.NewGuid(),
                Code = "MI_TB_RECONCILE",
                Title = "TB Reconcile with BK",
                SectionTitle = "MI FUND ACCOUNTING",
                Icon = "mdi-file-check-outline",
                RoutePath = "/mi/tb-reconcile",
                PermissionCode = Permissions.MiTbReconcile.View,
                RequiredModule = ClientModules.MiFundAccounting,
                BadgeText = "BK",
                BadgeColor = "info",
                SortOrder = 164,
                IsVisible = true,
                IsSystemMenu = true,
                RequiresApproval = true
            },
            new()
            {
                Id = Guid.NewGuid(),
                Code = "MI_REPORTS",
                Title = "MI Reports & Monitoring",
                SectionTitle = "MI FUND ACCOUNTING",
                Icon = "mdi-chart-box-outline",
                RoutePath = "/mi/reports",
                PermissionCode = Permissions.MiReports.View,
                RequiredModule = ClientModules.MiFundAccounting,
                SortOrder = 166,
                IsVisible = true,
                IsSystemMenu = true,
                RequiresApproval = false
            }
        };

        var toAdd = phase4Menus.Where(m => !existingCodes.Contains(m.Code)).ToList();
        if (toAdd.Count > 0)
        {
            await dbContext.Menus.AddRangeAsync(toAdd, ct);
            await dbContext.SaveChangesAsync(ct);
            existingMenus.AddRange(toAdd);
        }

        var allPermissions = await dbContext.Permissions.ToListAsync(ct);
        var miPermList = allPermissions.Where(p => p.Code.StartsWith("MI.", StringComparison.OrdinalIgnoreCase)).ToList();
        var miMenuList = existingMenus.Where(m => m.Code.StartsWith("MI_", StringComparison.OrdinalIgnoreCase)).ToList();

        foreach (var roleCode in new[] { "SUPER_ADMIN", "ADMIN" })
        {
            if (!roles.TryGetValue(roleCode, out var role)) continue;

            var existingPermIds = await dbContext.RolePermissions
                .Where(rp => rp.RoleId == role.Id).Select(rp => rp.PermissionId).ToHashSetAsync(ct);
            foreach (var perm in miPermList.Where(p => !existingPermIds.Contains(p.Id)))
                dbContext.RolePermissions.Add(new RolePermission { RoleId = role.Id, PermissionId = perm.Id });

            var existingMenuIds = await dbContext.RoleMenus
                .Where(rm => rm.RoleId == role.Id).Select(rm => rm.MenuId).ToHashSetAsync(ct);
            foreach (var menu in miMenuList.Where(m => !existingMenuIds.Contains(m.Id)))
                dbContext.RoleMenus.Add(new RoleMenu { RoleId = role.Id, MenuId = menu.Id });
        }

        await dbContext.SaveChangesAsync(ct);

        if (roles.TryGetValue("ADMIN", out var adminRole))
        {
            foreach (var code in new[] { "MI_EOD_NAV", "MI_TB_RECONCILE" })
            {
                var menu = existingMenus.FirstOrDefault(m => m.Code == code);
                if (menu is not null && !await dbContext.MenuApprovalSteps.AnyAsync(s => s.MenuId == menu.Id, ct))
                {
                    dbContext.MenuApprovalSteps.Add(new MenuApprovalStep
                    {
                        Id = Guid.NewGuid(),
                        MenuId = menu.Id,
                        StepOrder = 1,
                        StepName = "Fund Accounting Checker Approval",
                        ApproverRoleId = adminRole.Id,
                        IsMandatory = true
                    });
                }
            }
            await dbContext.SaveChangesAsync(ct);
        }
    }
}
