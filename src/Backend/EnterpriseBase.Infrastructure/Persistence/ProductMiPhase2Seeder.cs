using EnterpriseBase.Domain.Constants;
using EnterpriseBase.Domain.Entities;
using EnterpriseBase.Domain.Entities.ProductMi;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace EnterpriseBase.Infrastructure.Persistence;

public sealed class ProductMiPhase2Seeder(AppDbContext dbContext, ILogger<ProductMiPhase2Seeder> logger)
{
    public async Task SeedAsync(List<AppMenu> existingMenus, Dictionary<string, AppRole> roles, CancellationToken ct = default)
    {
        await SeedPhase2MenusAndPermissionsAsync(existingMenus, roles, ct);

        if (await dbContext.MiUnitTransactions.AnyAsync(ct))
        {
            return;
        }

        var idr = await dbContext.MiCurrencies.FirstOrDefaultAsync(x => x.Code == "IDR", ct);
        var fundEq = await dbContext.MiFunds.FirstOrDefaultAsync(x => x.FundCode == "MI-EQ01", ct);
        var fundFi = await dbContext.MiFunds.FirstOrDefaultAsync(x => x.FundCode == "MI-FI01", ct);
        var cashEq = fundEq is null ? null : await dbContext.MiFundCashAccounts.FirstOrDefaultAsync(x => x.FundId == fundEq.Id, ct);
        var cashFi = fundFi is null ? null : await dbContext.MiFundCashAccounts.FirstOrDefaultAsync(x => x.FundId == fundFi.Id, ct);
        var clientInd = await dbContext.MiFundClients.Include(c => c.BankAccounts).FirstOrDefaultAsync(x => x.ClientCode == "CLT-IND-0001", ct);
        var agDirect = await dbContext.MiAgents.FirstOrDefaultAsync(x => x.AgentCode == "AG-DIR01", ct);
        var agAperd = await dbContext.MiAgents.FirstOrDefaultAsync(x => x.AgentCode == "APERD-BMRI", ct);

        if (idr is null || fundEq is null || fundFi is null || clientInd is null)
        {
            return;
        }

        var now = DateTime.UtcNow;
        var today = DateOnly.FromDateTime(now);
        var yesterday = today.AddDays(-1);
        var defaultBank = clientInd.BankAccounts.FirstOrDefault();

        static T Approved<T>(T entity, string docNo, DateTime ts) where T : ApprovableEntity<Guid>
        {
            entity.Id = entity.Id == Guid.Empty ? Guid.NewGuid() : entity.Id;
            entity.DocumentNumber = docNo;
            entity.ApprovalStatus = ApprovalStatus.Approved;
            entity.SubmittedAt = ts;
            entity.SubmittedBy = "SYSTEM";
            entity.FinalizedAt = ts;
            entity.FinalizedBy = "SYSTEM";
            entity.StatusRemarks = "Seeded ProductMI Fase 2 sample data.";
            return entity;
        }

        // 1. Regular Instruction Project & Schedule
        var regProj = Approved(new MiRegularInstructionProject
        {
            ProjectCode = "AUTODEBIT-RETAIL-2026",
            Name = "Program Investasi Berkala Retail 2026",
            Description = "Paket autodebit bulanan Reksa Dana Saham & Pendapatan Tetap"
        }, "RIP-SEED-0001", now);
        dbContext.MiRegularInstructionProjects.Add(regProj);

        dbContext.MiRegularInstructions.Add(Approved(new MiRegularInstruction
        {
            FundClientId = clientInd.Id,
            FundId = fundEq.Id,
            FundCashAccountId = cashEq?.Id,
            ProjectId = regProj.Id,
            TransactionType = MiUnitTransactionType.Subscription,
            StartDate = new DateOnly(today.Year, 1, 1),
            ExpirationDate = new DateOnly(today.Year + 2, 12, 31),
            DebitDayOfMonth = 25,
            GrossAmount = 5000000.0000m,
            FeeType = MiFeeType.Percent,
            FeeValue = 1.0000m,
            IsActive = true,
            Notes = "Autodebit rutin tanggal 25 setiap bulan"
        }, "REG-SEED-0001", now));

        // 2. Unit Transactions (Subscription Approved, Switching Pair Approved, Redemption Draft)
        var navEq = 1525.4321000000m;
        var navFi = 1280.7500000000m;

        var subApproved = Approved(new MiUnitTransaction
        {
            EntryDate = yesterday,
            NavDate = yesterday,
            PaymentDate = yesterday,
            TransactionType = MiUnitTransactionType.Subscription,
            TransactionChannel = MiUnitTransactionChannel.Direct,
            FundId = fundEq.Id,
            FundCashAccountId = cashEq?.Id,
            FundClientId = clientInd.Id,
            AgentId = agDirect?.Id,
            CurrencyId = idr.Id,
            InputMode = MiUnitInputMode.Amount,
            GrossAmount = 100000000.0000m,
            FeeType = MiFeeType.Percent,
            FeeCalculationType = MiFeeCalculationType.Include,
            FeePct = 1.0000m,
            FeeAmount = 990099.0099m,
            TaxAmount = 0m,
            NetAmount = 99009900.9901m,
            TotalCashAmount = 100000000.0000m,
            NavPerUnit = navEq,
            EstimatedUnits = Math.Round(99009900.9901m / navEq, 10),
            SettledUnits = Math.Round(99009900.9901m / navEq, 10),
            PaymentMethod = "Transfer",
            TransferType = "RTGS",
            SinvestReference = "SINV-SUB-20261101",
            Description = "Initial Subscription Direct — Risco Ramadhan"
        }, "SUB-SEED-0001", now);

        var switchPairId = Guid.NewGuid();
        var swOut = Approved(new MiUnitTransaction
        {
            EntryDate = today,
            NavDate = today,
            PaymentDate = today,
            TransactionType = MiUnitTransactionType.SwitchingOut,
            TransactionChannel = MiUnitTransactionChannel.Direct,
            FundId = fundEq.Id,
            FundCashAccountId = cashEq?.Id,
            CounterpartFundId = fundFi.Id,
            CounterpartCashAccountId = cashFi?.Id,
            LinkedSwitchPairId = switchPairId,
            FundClientId = clientInd.Id,
            AgentId = agDirect?.Id,
            CurrencyId = idr.Id,
            InputMode = MiUnitInputMode.Unit,
            GrossAmount = Math.Round(10000m * navEq, 4),
            FeeType = MiFeeType.Percent,
            FeeCalculationType = MiFeeCalculationType.Include,
            FeePct = 0.5000m,
            FeeAmount = Math.Round(10000m * navEq * 0.005m, 4),
            NetAmount = Math.Round(10000m * navEq * 0.995m, 4),
            TotalCashAmount = Math.Round(10000m * navEq, 4),
            NavPerUnit = navEq,
            EstimatedUnits = 10000.0000000000m,
            SettledUnits = 10000.0000000000m,
            PaymentMethod = "InternalSwitch",
            Description = "Partial Switching Out MI-EQ01 -> MI-FI01"
        }, "SWO-SEED-0001", now);

        var swIn = Approved(new MiUnitTransaction
        {
            EntryDate = today,
            NavDate = today,
            PaymentDate = today,
            TransactionType = MiUnitTransactionType.SwitchingIn,
            TransactionChannel = MiUnitTransactionChannel.Direct,
            FundId = fundFi.Id,
            FundCashAccountId = cashFi?.Id,
            CounterpartFundId = fundEq.Id,
            CounterpartCashAccountId = cashEq?.Id,
            LinkedSwitchPairId = switchPairId,
            FundClientId = clientInd.Id,
            AgentId = agDirect?.Id,
            CurrencyId = idr.Id,
            InputMode = MiUnitInputMode.Amount,
            GrossAmount = swOut.NetAmount,
            FeeType = MiFeeType.Percent,
            FeeCalculationType = MiFeeCalculationType.Include,
            FeePct = 0m,
            FeeAmount = 0m,
            NetAmount = swOut.NetAmount,
            TotalCashAmount = swOut.NetAmount,
            NavPerUnit = navFi,
            EstimatedUnits = Math.Round(swOut.NetAmount / navFi, 10),
            SettledUnits = Math.Round(swOut.NetAmount / navFi, 10),
            PaymentMethod = "InternalSwitch",
            Description = "Partial Switching In MI-EQ01 -> MI-FI01"
        }, "SWI-SEED-0001", now);

        var redDraft = new MiUnitTransaction
        {
            Id = Guid.NewGuid(),
            DocumentNumber = "RED-SEED-0001",
            ApprovalStatus = ApprovalStatus.Draft,
            EntryDate = today,
            NavDate = today,
            PaymentDate = today.AddDays(2),
            TransactionType = MiUnitTransactionType.Redemption,
            TransactionChannel = MiUnitTransactionChannel.Direct,
            FundId = fundEq.Id,
            FundCashAccountId = cashEq?.Id,
            FundClientId = clientInd.Id,
            ClientBankAccountId = defaultBank?.Id,
            AgentId = agDirect?.Id,
            CurrencyId = idr.Id,
            InputMode = MiUnitInputMode.Unit,
            GrossAmount = Math.Round(5000m * navEq, 4),
            FeeType = MiFeeType.Percent,
            FeeCalculationType = MiFeeCalculationType.Include,
            FeePct = 0.5000m,
            FeeAmount = Math.Round(5000m * navEq * 0.005m, 4),
            NetAmount = Math.Round(5000m * navEq * 0.995m, 4),
            TotalCashAmount = Math.Round(5000m * navEq * 0.995m, 4),
            NavPerUnit = navEq,
            EstimatedUnits = 5000.0000000000m,
            SettledUnits = 5000.0000000000m,
            PaymentMethod = "Transfer",
            TransferType = "BI-FAST",
            Description = "Draft Redemption menunggu submit approval"
        };

        dbContext.MiUnitTransactions.AddRange(subApproved, swOut, swIn, redDraft);

        // 3. APERD Staging Batch (1 Validated row ready to promote!)
        var aperdBatch = new MiAperdImportBatch
        {
            Id = Guid.NewGuid(),
            BatchNumber = "APRD-SEED-0001",
            ValueDate = today,
            SellingAgentCode = "APERD-BMRI",
            FileName = "SINVEST_APERD_BMRI_20261125.txt",
            TotalRows = 1,
            ValidRows = 1,
            PromotedRows = 0,
            FailedRows = 0,
            Notes = "Sample validated S-INVEST APERD batch ready to promote to Unit Transaction"
        };
        dbContext.MiAperdImportBatches.Add(aperdBatch);

        dbContext.MiAperdTransactionStagings.Add(new MiAperdTransactionStaging
        {
            Id = Guid.NewGuid(),
            BatchId = aperdBatch.Id,
            ValueDate = today,
            SellingAgentCode = agAperd?.AgentCode ?? "APERD-BMRI",
            SaReferenceNo = "SA-BMRI-20261125-001",
            FundCode = fundFi.FundCode,
            ResolvedFundId = fundFi.Id,
            ClientSid = clientInd.SidNumber,
            IfuaNo = clientInd.IfuaNumber,
            ResolvedFundClientId = clientInd.Id,
            TransactionType = MiUnitTransactionType.Subscription,
            GrossAmount = 25000000.0000m,
            FeeAmount = 250000.0000m,
            NetAmount = 24750000.0000m,
            PaymentStatus = "PAID",
            ProcessingStatus = MiAperdStagingStatus.Validated
        });

        // 4. Fund Client Position (FCP) for yesterday & today
        var posYesterdayEq = new MiUnitClientPosition
        {
            Id = Guid.NewGuid(),
            PositionDate = yesterday,
            PositionScope = MiSalesChannel.Direct,
            FundId = fundEq.Id,
            FundClientId = clientInd.Id,
            OpeningUnits = 0m,
            SubscriptionUnits = subApproved.SettledUnits,
            ClosingUnits = subApproved.SettledUnits,
            NavPerUnit = navEq,
            MarketValue = Math.Round(subApproved.SettledUnits * navEq, 4),
            AverageUnitCostNav = navEq,
            BatchTag = "FCP-SEED-INIT"
        };

        var closingEqToday = subApproved.SettledUnits - swOut.SettledUnits;
        var posTodayEq = new MiUnitClientPosition
        {
            Id = Guid.NewGuid(),
            PositionDate = today,
            PositionScope = MiSalesChannel.Direct,
            FundId = fundEq.Id,
            FundClientId = clientInd.Id,
            OpeningUnits = subApproved.SettledUnits,
            SwitchOutUnits = swOut.SettledUnits,
            ClosingUnits = closingEqToday,
            NavPerUnit = navEq,
            MarketValue = Math.Round(closingEqToday * navEq, 4),
            AverageUnitCostNav = navEq,
            BatchTag = "FCP-SEED-INIT"
        };

        var posTodayFi = new MiUnitClientPosition
        {
            Id = Guid.NewGuid(),
            PositionDate = today,
            PositionScope = MiSalesChannel.Direct,
            FundId = fundFi.Id,
            FundClientId = clientInd.Id,
            OpeningUnits = 0m,
            SwitchInUnits = swIn.SettledUnits,
            ClosingUnits = swIn.SettledUnits,
            NavPerUnit = navFi,
            MarketValue = Math.Round(swIn.SettledUnits * navFi, 4),
            AverageUnitCostNav = navFi,
            BatchTag = "FCP-SEED-INIT"
        };

        dbContext.MiUnitClientPositions.AddRange(posYesterdayEq, posTodayEq, posTodayFi);

        // 5. Distributed Income Sample (Posted)
        var di = Approved(new MiDistributedIncome
        {
            FundId = fundFi.Id,
            CumDate = today,
            ExDate = today.AddDays(1),
            PaymentDate = today.AddDays(3),
            DistributionPolicyType = MiDistributionPolicyType.Cash,
            NavDate = today,
            NavPerUnit = navFi,
            TotalCashAmount = Math.Round(swIn.SettledUnits * 12.5000m, 4),
            IncomePerUnit = 12.5000000000m,
            PostingStatus = MiPostingStatus.Posted,
            PostedAt = now,
            PostedBy = "SYSTEM",
            Notes = "Pembagian hasil investasi kuartalan MI-FI01"
        }, "DI-SEED-0001", now);
        dbContext.MiDistributedIncomes.Add(di);

        dbContext.MiDistributedIncomeAllocations.Add(new MiDistributedIncomeAllocation
        {
            Id = Guid.NewGuid(),
            DistributedIncomeId = di.Id,
            FundClientId = clientInd.Id,
            EligibleUnits = swIn.SettledUnits,
            GrossIncomeAmount = Math.Round(swIn.SettledUnits * 12.5000m, 4),
            TaxAmount = 0m,
            NetIncomeAmount = Math.Round(swIn.SettledUnits * 12.5000m, 4),
            PayoutMode = MiDistributionPolicyType.Cash,
            ReinvestedUnits = 0m
        });

        // 6. Unit Fee Summary & Unit Reconcile Sample
        dbContext.MiUnitFeeSummaries.Add(new MiUnitFeeSummary
        {
            Id = Guid.NewGuid(),
            PeriodFrom = yesterday,
            PeriodTo = today,
            PositionDate = today,
            FundId = fundEq.Id,
            FundClientId = clientInd.Id,
            AgentId = agDirect?.Id,
            ClosingUnits = posTodayEq.ClosingUnits,
            AumValue = posTodayEq.MarketValue,
            ManagementFeePct = fundEq.ManagementFeePct,
            ManagementFeeAmount = Math.Round(posTodayEq.MarketValue * (fundEq.ManagementFeePct / 100m) / 365m, 4),
            SharingFeePct = 0m,
            SharingFeeAmount = 0m,
            BatchTag = "FEE-SEED-INIT"
        });

        var recBatch = new MiUnitReconcileBatch
        {
            Id = Guid.NewGuid(),
            BatchNumber = "UREC-SEED-0001",
            AsOfDate = today,
            SourceType = MiUnitReconcileSource.IFUA,
            TotalItems = 2,
            MatchedCount = 1,
            VarianceCount = 1,
            AdjustedCount = 0,
            Notes = "Rekonsiliasi saldo unit KSEI / S-INVEST harian"
        };
        dbContext.MiUnitReconcileBatches.Add(recBatch);

        dbContext.MiUnitReconcileItems.AddRange(
            new MiUnitReconcileItem
            {
                Id = Guid.NewGuid(),
                BatchId = recBatch.Id,
                FundId = fundEq.Id,
                FundClientId = clientInd.Id,
                ExternalAccountRef = clientInd.IfuaNumber,
                InternalUnits = posTodayEq.ClosingUnits,
                ExternalUnits = posTodayEq.ClosingUnits,
                VarianceUnits = 0m,
                MatchStatus = MiReconcileMatchStatus.Matched
            },
            new MiUnitReconcileItem
            {
                Id = Guid.NewGuid(),
                BatchId = recBatch.Id,
                FundId = fundFi.Id,
                FundClientId = clientInd.Id,
                ExternalAccountRef = clientInd.IfuaNumber,
                InternalUnits = posTodayFi.ClosingUnits,
                ExternalUnits = posTodayFi.ClosingUnits + 0.0050m,
                VarianceUnits = -0.0050m,
                MatchStatus = MiReconcileMatchStatus.Variance
            }
        );

        await dbContext.SaveChangesAsync(ct);
        logger.LogInformation("Seeded ProductMI Fase 2 Unit Registry, APERD, Distributed Income, FCP, Fee Summary & Unit Reconcile samples.");
    }

    private async Task SeedPhase2MenusAndPermissionsAsync(
        List<AppMenu> existingMenus,
        Dictionary<string, AppRole> roles,
        CancellationToken ct)
    {
        var existingCodes = existingMenus.Select(m => m.Code).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var phase2Menus = new List<AppMenu>
        {
            new()
            {
                Id = Guid.NewGuid(),
                Code = "MI_UNIT_TRX",
                Title = "Unit Transactions",
                SectionTitle = "MI UNIT REGISTRY",
                Icon = "mdi-swap-horizontal-bold",
                RoutePath = "/mi/unit-transactions",
                PermissionCode = Permissions.MiUnitTransactions.View,
                RequiredModule = ClientModules.MiUnitRegistry,
                BadgeText = "UR",
                BadgeColor = "primary",
                SortOrder = 132,
                IsVisible = true,
                IsSystemMenu = true,
                RequiresApproval = true
            },
            new()
            {
                Id = Guid.NewGuid(),
                Code = "MI_APERD",
                Title = "APERD Staging",
                SectionTitle = "MI UNIT REGISTRY",
                Icon = "mdi-cloud-upload-outline",
                RoutePath = "/mi/aperd",
                PermissionCode = Permissions.MiAperd.View,
                RequiredModule = ClientModules.MiUnitRegistry,
                BadgeText = "SA",
                BadgeColor = "warning",
                SortOrder = 134,
                IsVisible = true,
                IsSystemMenu = true,
                RequiresApproval = false
            },
            new()
            {
                Id = Guid.NewGuid(),
                Code = "MI_POSITIONS",
                Title = "FCP, Fees & Reconcile",
                SectionTitle = "MI UNIT REGISTRY",
                Icon = "mdi-scale-balance",
                RoutePath = "/mi/positions",
                PermissionCode = Permissions.MiPositions.View,
                RequiredModule = ClientModules.MiUnitRegistry,
                SortOrder = 136,
                IsVisible = true,
                IsSystemMenu = true,
                RequiresApproval = false
            },
            new()
            {
                Id = Guid.NewGuid(),
                Code = "MI_DIST_INCOME",
                Title = "Income & Regular Instr.",
                SectionTitle = "MI UNIT REGISTRY",
                Icon = "mdi-cash-multiple",
                RoutePath = "/mi/distributed-income",
                PermissionCode = Permissions.MiDistributedIncome.View,
                RequiredModule = ClientModules.MiUnitRegistry,
                SortOrder = 138,
                IsVisible = true,
                IsSystemMenu = true,
                RequiresApproval = true
            }
        };

        var toAdd = phase2Menus.Where(m => !existingCodes.Contains(m.Code)).ToList();
        if (toAdd.Count > 0)
        {
            await dbContext.Menus.AddRangeAsync(toAdd, ct);
            await dbContext.SaveChangesAsync(ct);
            existingMenus.AddRange(toAdd);
        }

        // Grant Fase 2 permissions & menus to SUPER_ADMIN and ADMIN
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

        if (roles.TryGetValue("ADMIN", out var adminRole))
        {
            foreach (var code in new[] { "MI_UNIT_TRX", "MI_DIST_INCOME" })
            {
                var menu = existingMenus.FirstOrDefault(m => m.Code == code);
                if (menu is not null && !await dbContext.MenuApprovalSteps.AnyAsync(s => s.MenuId == menu.Id, ct))
                {
                    dbContext.MenuApprovalSteps.Add(new MenuApprovalStep
                    {
                        Id = Guid.NewGuid(),
                        MenuId = menu.Id,
                        StepOrder = 1,
                        StepName = "Unit Registry Checker Approval",
                        ApproverRoleId = adminRole.Id,
                        IsMandatory = true
                    });
                }
            }
            await dbContext.SaveChangesAsync(ct);
        }
    }
}
