using EnterpriseBase.Domain.Constants;
using EnterpriseBase.Domain.Entities;
using EnterpriseBase.Domain.Entities.ProductMi;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace EnterpriseBase.Infrastructure.Persistence;

public sealed class ProductMiPhase3Seeder(AppDbContext dbContext, ILogger<ProductMiPhase3Seeder> logger)
{
    public async Task SeedAsync(List<AppMenu> existingMenus, Dictionary<string, AppRole> roles, CancellationToken ct = default)
    {
        await SeedPhase3MenusAndPermissionsAsync(existingMenus, roles, ct);

        if (await dbContext.MiInvestmentOrders.AnyAsync(ct))
        {
            return;
        }

        var idr = await dbContext.MiCurrencies.FirstOrDefaultAsync(x => x.Code == "IDR", ct);
        var fundEq = await dbContext.MiFunds.FirstOrDefaultAsync(x => x.FundCode == "MI-EQ01", ct);
        var fundFi = await dbContext.MiFunds.FirstOrDefaultAsync(x => x.FundCode == "MI-FI01", ct);
        var cashEq = fundEq is null ? null : await dbContext.MiFundCashAccounts.FirstOrDefaultAsync(x => x.FundId == fundEq.Id, ct);
        var cashFi = fundFi is null ? null : await dbContext.MiFundCashAccounts.FirstOrDefaultAsync(x => x.FundId == fundFi.Id, ct);
        var insBbca = await dbContext.MiInstruments.FirstOrDefaultAsync(x => x.Code == "BBCA", ct);
        var insSrbi = await dbContext.MiInstruments.FirstOrDefaultAsync(x => x.Code == "SRBI-12M-2026", ct);
        var insTd = await dbContext.MiInstruments.FirstOrDefaultAsync(x => x.Code == "TD-BMRI-1M", ct);
        var insFr = await dbContext.MiInstruments.FirstOrDefaultAsync(x => x.Code == "FR0100", ct);
        var bankBmri = await dbContext.MiBanks.FirstOrDefaultAsync(x => x.Code == "BMRI", ct);
        var brokerCc = await dbContext.MiCounterparts.FirstOrDefaultAsync(x => x.Code == "CC", ct);
        var commCc = brokerCc is null ? null : await dbContext.MiCounterpartCommissions.FirstOrDefaultAsync(x => x.CounterpartId == brokerCc.Id, ct);
        var clientInd = await dbContext.MiFundClients.FirstOrDefaultAsync(x => x.ClientCode == "CLT-IND-0001", ct);

        if (idr is null || fundEq is null || fundFi is null || insBbca is null || insSrbi is null || insTd is null || bankBmri is null || brokerCc is null)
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
            entity.StatusRemarks = "Seeded ProductMI Fase 3 Front Office OMS data.";
            return entity;
        }

        // 1. Pre-Trade Fund Exposure Limits
        dbContext.MiFundExposureLimits.AddRange(
            Approved(new MiFundExposureLimit { FundId = fundEq.Id, RuleCategory = MiExposureRuleCategory.SingleIssuer, TargetCode = "MAX_SINGLE_ISSUER", MaxPct = 10.0000m, IsHardBlock = false, EffectiveFrom = today.AddMonths(-6), Notes = "POJK batas maksimum eksposur 10% per emiten" }, "EXP-SEED-0001", now),
            Approved(new MiFundExposureLimit { FundId = fundFi.Id, RuleCategory = MiExposureRuleCategory.MinBondRating, TargetCode = "MIN_BOND_RATING", MinRating = "idA-", MaxPct = 80.0000m, IsHardBlock = true, EffectiveFrom = today.AddMonths(-6), Notes = "Minimum investment grade untuk obligasi korporasi" }, "EXP-SEED-0002", now),
            Approved(new MiFundExposureLimit { FundId = null, RuleCategory = MiExposureRuleCategory.CashFloor, TargetCode = "MIN_CASH_LIQUIDITY", MinPct = 2.0000m, IsHardBlock = false, EffectiveFrom = today.AddMonths(-6), Notes = "Minimum kas tersedia 2% AUM untuk likuiditas redemption" }, "EXP-SEED-0003", now)
        );

        // 2. OMS Orders (Equity Dealt+Settled, Bond SRBI Approved Open, Time Deposit Placement Approved + Rollover Draft)
        var ordEquity = Approved(new MiInvestmentOrder
        {
            OrderDate = today.AddDays(-2),
            ValueDate = today,
            FundId = fundEq.Id,
            FundCashAccountId = cashEq?.Id,
            InstrumentId = insBbca.Id,
            CurrencyId = idr.Id,
            InstrumentGroup = MiInstrumentGroup.Equity,
            OrderAction = MiOrderAction.Buy,
            InputMethod = MiOrderInputMethod.Lot,
            OrderQuantity = 50000m, // 500 lots * 100
            TargetPrice = 10250m,
            OrderGrossAmount = 512500000m,
            CashAvailableSnapshot = 12500000000m,
            AumNettSnapshot = 85000000000m,
            DealingStatus = MiDealingStatus.Dealt,
            SettlementStatus = MiSettlementStatus.Settled,
            Remarks = "Akumulasi BBCA Regular Board"
        }, "OME-SEED-0001", now);

        var eqDetail = new MiOrderEquityDetail
        {
            Id = Guid.NewGuid(),
            InvestmentOrderId = ordEquity.Id,
            OrderLots = 500m,
            BoardType = MiBoardType.RG,
            IsOffshore = false,
            IndicativeBrokerId = brokerCc.Id
        };

        var ordSrbi = Approved(new MiInvestmentOrder
        {
            OrderDate = today,
            ValueDate = today.AddDays(2),
            FundId = fundFi.Id,
            FundCashAccountId = cashFi?.Id,
            InstrumentId = insSrbi.Id,
            CurrencyId = idr.Id,
            InstrumentGroup = MiInstrumentGroup.Bond,
            OrderAction = MiOrderAction.Buy,
            InputMethod = MiOrderInputMethod.Amount,
            OrderQuantity = 5000000000m,
            TargetPrice = 94.1256789000m,
            OrderGrossAmount = 4706283945m,
            CashAvailableSnapshot = 9800000000m,
            AumNettSnapshot = 62000000000m,
            DealingStatus = MiDealingStatus.Open,
            SettlementStatus = MiSettlementStatus.Pending,
            Remarks = "Pembelian SRBI 12M (verifikasi tipe SRBI muncul di OMS Bond)"
        }, "OMB-SEED-0001", now);

        var bondDetail = new MiOrderBondDetail
        {
            Id = Guid.NewGuid(),
            InvestmentOrderId = ordSrbi.Id,
            BondSubType = MiInstrumentSubType.SRBI,
            NominalAmount = 5000000000m,
            CleanPrice = 94.1256789000m,
            YieldPct = 6.8500m,
            AccruedDays = 0,
            AccruedInterest = 0m,
            IsNettMode = true,
            IsCrossFund = false
        };

        var ordTdPlace = Approved(new MiInvestmentOrder
        {
            OrderDate = today.AddDays(-30),
            ValueDate = today.AddDays(-30),
            FundId = fundFi.Id,
            FundCashAccountId = cashFi?.Id,
            InstrumentId = insTd.Id,
            CurrencyId = idr.Id,
            InstrumentGroup = MiInstrumentGroup.TimeDeposit,
            OrderAction = MiOrderAction.Placement,
            InputMethod = MiOrderInputMethod.Amount,
            OrderQuantity = 2000000000m,
            TargetPrice = 1m,
            OrderGrossAmount = 2000000000m,
            CashAvailableSnapshot = 11000000000m,
            AumNettSnapshot = 62000000000m,
            DealingStatus = MiDealingStatus.Dealt,
            SettlementStatus = MiSettlementStatus.Settled,
            Remarks = "Penempatan Deposito 1 Bulan Bank Mandiri"
        }, "OMD-SEED-0001", now);

        var tdDetailPlace = new MiOrderTimeDepositDetail
        {
            Id = Guid.NewGuid(),
            InvestmentOrderId = ordTdPlace.Id,
            BankId = bankBmri.Id,
            PrincipalAmount = 2000000000m,
            InterestRatePct = 5.5000m,
            InterestDaysBasis = MiInterestDaysBasis.Actual365,
            PlacementDate = today.AddDays(-30),
            MaturityDate = today,
            TenorDays = 30,
            InterestPaymentType = MiInterestPaymentType.Maturity,
            AmountToTransfer = 2000000000m
        };

        var ordTdRollover = new MiInvestmentOrder
        {
            Id = Guid.NewGuid(),
            DocumentNumber = "OMD-SEED-0002",
            ApprovalStatus = ApprovalStatus.Draft,
            OrderDate = today,
            ValueDate = today,
            FundId = fundFi.Id,
            FundCashAccountId = cashFi?.Id,
            InstrumentId = insTd.Id,
            CurrencyId = idr.Id,
            InstrumentGroup = MiInstrumentGroup.TimeDeposit,
            OrderAction = MiOrderAction.Rollover,
            InputMethod = MiOrderInputMethod.Amount,
            OrderQuantity = 2000000000m,
            TargetPrice = 1m,
            OrderGrossAmount = 2000000000m,
            CashAvailableSnapshot = 9800000000m,
            AumNettSnapshot = 62000000000m,
            DealingStatus = MiDealingStatus.Open,
            SettlementStatus = MiSettlementStatus.Pending,
            Remarks = "Draft Rollover Deposito jatuh tempo hari ini"
        };

        var tdDetailRollover = new MiOrderTimeDepositDetail
        {
            Id = Guid.NewGuid(),
            InvestmentOrderId = ordTdRollover.Id,
            BankId = bankBmri.Id,
            ParentDepositOrderId = ordTdPlace.Id,
            PrincipalAmount = 2000000000m,
            InterestRatePct = 5.6500m,
            InterestDaysBasis = MiInterestDaysBasis.Actual365,
            PlacementDate = today,
            MaturityDate = today.AddDays(30),
            TenorDays = 30,
            InterestPaymentType = MiInterestPaymentType.Maturity,
            AmountToTransfer = 0m
        };

        dbContext.MiInvestmentOrders.AddRange(ordEquity, ordSrbi, ordTdPlace, ordTdRollover);
        dbContext.MiOrderEquityDetails.Add(eqDetail);
        dbContext.MiOrderBondDetails.Add(bondDetail);
        dbContext.MiOrderTimeDepositDetails.AddRange(tdDetailPlace, tdDetailRollover);

        // 3. Dealing Execution & Settlement for BBCA Equity Order
        var execEq = Approved(new MiInvestmentExecution
        {
            InvestmentOrderId = ordEquity.Id,
            CounterpartId = brokerCc.Id,
            CounterpartCommissionId = commCc?.Id,
            DealDate = today.AddDays(-2),
            DonePrice = 10225.0000000000m,
            DoneLot = 500m,
            DoneVolume = 50000m,
            PrincipalAmount = 511250000m,
            CommissionAmount = 511250m,
            LevyAmount = 219837.5000m,
            KpeiAmount = 51125m,
            VatAmount = 56237.5000m,
            WhtAmount = 10225m,
            CapitalGainTaxAmount = 0m,
            NetProceeds = 512078225m,
            BrokerReference = "CC-EXEC-20261123-01"
        }, "DLG-SEED-0001", now);

        var setEq = Approved(new MiInvestmentSettlement
        {
            InvestmentExecutionId = execEq.Id,
            ScheduledSettlementDate = today,
            ActualSettlementDate = today,
            SettlementMode = MiSettlementMode.DVP,
            FundCashAccountId = cashEq?.Id,
            SettlementAmount = execEq.NetProceeds,
            SettlementStatus = MiSettlementStatus.Settled,
            SettlementReference = "KSEI-DVP-889901",
            Notes = "Settled T+2 via BCA Custodian"
        }, "STL-SEED-0001", now);

        dbContext.MiInvestmentExecutions.Add(execEq);
        dbContext.MiInvestmentSettlements.Add(setEq);

        // 4. Corporate Action (BBCA Cash Dividend) + Entitlement & Asset Movement
        var ca = Approved(new MiCorporateAction
        {
            InstrumentId = insBbca.Id,
            ActionType = MiCorporateActionType.CashDividend,
            CumDate = today,
            ExDate = today.AddDays(1),
            RecordingDate = today.AddDays(3),
            PaymentDate = today.AddDays(10),
            AmountPerUnit = 227.5000000000m,
            TaxRatePct = 0m,
            AccountingGenerated = false,
            Notes = "Dividen Tunai Interim BBCA"
        }, "CA-SEED-0001", now);
        dbContext.MiCorporateActions.Add(ca);

        dbContext.MiCorporateActionEntitlements.Add(new MiCorporateActionEntitlement
        {
            Id = Guid.NewGuid(),
            CorporateActionId = ca.Id,
            FundId = fundEq.Id,
            EligibleQuantity = 50000m,
            GrossEntitlementAmount = 11375000m,
            TaxAmount = 0m,
            NetEntitlementAmount = 11375000m,
            AdditionalUnits = 0m
        });

        if (insFr is not null)
        {
            dbContext.MiAssetMovements.Add(Approved(new MiAssetMovement
            {
                MovementDate = today,
                FromFundId = fundFi.Id,
                ToFundId = fundEq.Id,
                InstrumentId = insFr.Id,
                InstrumentGroup = MiInstrumentGroup.Bond,
                CurrentBalanceUnits = 10000000000m,
                MovePercentage = 50.0000m,
                MoveUnits = 5000000000m,
                ValuationPrice = 99.8425123400m,
                MoveValue = 4992125617m,
                Reason = "Rebalancing 50% posisi FR0100 antar portofolio (spec #68356010)"
            }, "AMV-SEED-0001", now));
        }

        // 5. High-Risk & AML Alerts
        dbContext.MiHighRiskAlerts.Add(new MiHighRiskAlert
        {
            Id = Guid.NewGuid(),
            AlertDate = now,
            AlertSource = "OMS_PRETRADE",
            AlertCategory = "ExposureBreach",
            ReferenceEntityType = nameof(MiInvestmentOrder),
            ReferenceEntityId = ordSrbi.Id,
            ReferenceDocNo = ordSrbi.DocumentNumber,
            FundId = fundFi.Id,
            TriggerReason = "Simulasi soft breach eksposur emiten mendekati 9.8% dari batas 10% AUM",
            ResolutionStatus = MiAlertResolutionStatus.Open
        });

        dbContext.MiAmlTransactionAlerts.Add(new MiAmlTransactionAlert
        {
            Id = Guid.NewGuid(),
            AlertDate = now,
            FundId = fundEq.Id,
            FundClientId = clientInd?.Id,
            AmlRuleCode = "LARGE_SUBS_THRESHOLD",
            TransactionAmount = 100000000m,
            TriggerSummary = "Transaksi Subscription Direct >= Rp 100 Juta untuk review berkala AML/APU-PPT",
            ResolutionStatus = MiAlertResolutionStatus.Open
        });

        await dbContext.SaveChangesAsync(ct);
        logger.LogInformation("Seeded ProductMI Fase 3 Front Office OMS, Dealing, Settlement, Corporate Action & Compliance Alert samples.");
    }

    private async Task SeedPhase3MenusAndPermissionsAsync(
        List<AppMenu> existingMenus,
        Dictionary<string, AppRole> roles,
        CancellationToken ct)
    {
        var existingCodes = existingMenus.Select(m => m.Code).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var phase3Menus = new List<AppMenu>
        {
            new()
            {
                Id = Guid.NewGuid(),
                Code = "MI_OMS",
                Title = "Order Management (OMS)",
                SectionTitle = "MI FRONT OFFICE OMS",
                Icon = "mdi-order-bool-ascending-variant",
                RoutePath = "/mi/oms",
                PermissionCode = Permissions.MiOms.View,
                RequiredModule = ClientModules.MiPortfolioOms,
                BadgeText = "OMS",
                BadgeColor = "primary",
                SortOrder = 150,
                IsVisible = true,
                IsSystemMenu = true,
                RequiresApproval = true
            },
            new()
            {
                Id = Guid.NewGuid(),
                Code = "MI_DEALING",
                Title = "Dealing & Settlement",
                SectionTitle = "MI FRONT OFFICE OMS",
                Icon = "mdi-handshake-outline",
                RoutePath = "/mi/dealing",
                PermissionCode = Permissions.MiDealing.View,
                RequiredModule = ClientModules.MiPortfolioOms,
                SortOrder = 152,
                IsVisible = true,
                IsSystemMenu = true,
                RequiresApproval = true
            },
            new()
            {
                Id = Guid.NewGuid(),
                Code = "MI_CORP_ACTION",
                Title = "Corp Action & Movement",
                SectionTitle = "MI FRONT OFFICE OMS",
                Icon = "mdi-bank-transfer",
                RoutePath = "/mi/corporate-actions",
                PermissionCode = Permissions.MiCorporateActions.View,
                RequiredModule = ClientModules.MiPortfolioOms,
                SortOrder = 154,
                IsVisible = true,
                IsSystemMenu = true,
                RequiresApproval = true
            },
            new()
            {
                Id = Guid.NewGuid(),
                Code = "MI_RISK_ALERTS",
                Title = "Exposure & Risk Alerts",
                SectionTitle = "MI COMPLIANCE",
                Icon = "mdi-bell-alert-outline",
                RoutePath = "/mi/risk-alerts",
                PermissionCode = Permissions.MiRiskMonitoring.View,
                RequiredModule = ClientModules.MiCompliance,
                BadgeText = "ALERT",
                BadgeColor = "error",
                SortOrder = 145,
                IsVisible = true,
                IsSystemMenu = true,
                RequiresApproval = false
            }
        };

        var toAdd = phase3Menus.Where(m => !existingCodes.Contains(m.Code)).ToList();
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
            foreach (var code in new[] { "MI_OMS", "MI_DEALING", "MI_CORP_ACTION" })
            {
                var menu = existingMenus.FirstOrDefault(m => m.Code == code);
                if (menu is not null && !await dbContext.MenuApprovalSteps.AnyAsync(s => s.MenuId == menu.Id, ct))
                {
                    dbContext.MenuApprovalSteps.Add(new MenuApprovalStep
                    {
                        Id = Guid.NewGuid(),
                        MenuId = menu.Id,
                        StepOrder = 1,
                        StepName = "Investment Manager / Risk Checker",
                        ApproverRoleId = adminRole.Id,
                        IsMandatory = true
                    });
                }
            }
            await dbContext.SaveChangesAsync(ct);
        }
    }
}
