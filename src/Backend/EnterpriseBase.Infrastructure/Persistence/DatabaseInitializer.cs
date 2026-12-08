using EnterpriseBase.Application.Common.Interfaces;
using EnterpriseBase.Application.Common.Settings;
using EnterpriseBase.Domain.Constants;
using EnterpriseBase.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace EnterpriseBase.Infrastructure.Persistence;

public sealed class DatabaseInitializer(
    AppDbContext dbContext,
    IOptions<ClientConfigurationOptions> clientOptions,
    IPasswordHasher passwordHasher,
    ILogger<DatabaseInitializer> logger)
{
    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        var config = clientOptions.Value;

        if (config.Database.AutoMigrateOnStartup)
        {
            var provider = config.Database.Provider;
            logger.LogInformation("Initializing database for client [{ClientCode}] using provider [{Provider}]...",
                config.ClientCode, provider);

            if (provider.Equals("SqlServer", StringComparison.OrdinalIgnoreCase) &&
                dbContext.Database.GetMigrations().Any())
            {
                await dbContext.Database.MigrateAsync(cancellationToken);
            }
            else
            {
                await dbContext.Database.EnsureCreatedAsync(cancellationToken);
            }
        }

        if (config.Database.AutoSeedOnStartup)
        {
            await SeedPermissionsAsync(cancellationToken);
            var menus = await SeedMenusAsync(cancellationToken);
            var roles = await SeedRolesAsync(menus, cancellationToken);
            await SeedInitialUsersAsync(config, roles, cancellationToken);
            await SeedDefaultApprovalRulesAndSamplesAsync(menus, roles, cancellationToken);
        }
    }

    private async Task SeedPermissionsAsync(CancellationToken ct)
    {
        var existingCodes = await dbContext.Permissions
            .Select(p => p.Code)
            .ToListAsync(ct);

        var existingSet = existingCodes.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var toAdd = new List<AppPermission>();

        foreach (var def in Permissions.All)
        {
            if (!existingSet.Contains(def.Code))
            {
                toAdd.Add(new AppPermission
                {
                    Id = Guid.NewGuid(),
                    Code = def.Code,
                    Group = def.Group,
                    Name = def.Name,
                    Description = def.Description,
                    RequiredModule = def.RequiredModule
                });
            }
        }

        if (toAdd.Count > 0)
        {
            await dbContext.Permissions.AddRangeAsync(toAdd, ct);
            await dbContext.SaveChangesAsync(ct);
            logger.LogInformation("Seeded {Count} permissions.", toAdd.Count);
        }
    }

    private async Task<List<AppMenu>> SeedMenusAsync(CancellationToken ct)
    {
        var existingMenus = await dbContext.Menus.IgnoreQueryFilters().ToListAsync(ct);
        var existingCodes = existingMenus.Select(m => m.Code).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var defaultMenus = new List<AppMenu>
        {
            new()
            {
                Id = Guid.NewGuid(),
                Code = "DASHBOARD",
                Title = "Dashboard",
                SectionTitle = "OVERVIEW",
                Icon = "mdi-view-dashboard-outline",
                RoutePath = "/dashboard",
                PermissionCode = Permissions.Dashboard.View,
                SortOrder = 1,
                IsVisible = true,
                IsSystemMenu = true
            },
            new()
            {
                Id = Guid.NewGuid(),
                Code = "APPROVAL_INBOX",
                Title = "Approval Center",
                SectionTitle = "WORKFLOW & TRANSACTIONS",
                Icon = "mdi-checkbox-marked-circle-auto-outline",
                RoutePath = "/approvals",
                PermissionCode = Permissions.Approvals.ViewInbox,
                RequiredModule = ClientModules.ApprovalWorkflow,
                BadgeText = "INBOX",
                BadgeColor = "warning",
                SortOrder = 5,
                IsVisible = true,
                IsSystemMenu = true
            },
            new()
            {
                Id = Guid.NewGuid(),
                Code = "PURCHASE_REQUESTS",
                Title = "Purchase Requests",
                SectionTitle = "WORKFLOW & TRANSACTIONS",
                Icon = "mdi-file-document-check-outline",
                RoutePath = "/purchase-requests",
                PermissionCode = Permissions.PurchaseRequests.View,
                RequiredModule = ClientModules.PurchaseRequests,
                BadgeText = "2-STEP",
                BadgeColor = "success",
                SortOrder = 6,
                IsVisible = true,
                IsSystemMenu = true,
                RequiresApproval = true
            },
            // MASTER DATA — SUB 1: CORE & ORGANISASI (PRODUCT MI V2)
            new()
            {
                Id = Guid.NewGuid(),
                Code = "MI_COMPANIES",
                Title = "Company",
                SectionTitle = "MASTER DATA — CORE & ORG",
                Icon = "mdi-domain",
                RoutePath = "/mi/core/companies",
                PermissionCode = Permissions.MiCoreMaster.View,
                RequiredModule = ClientModules.MiCoreMaster,
                SortOrder = 101,
                IsVisible = true,
                IsSystemMenu = true,
                RequiresApproval = true
            },
            new()
            {
                Id = Guid.NewGuid(),
                Code = "MI_DEPARTMENTS",
                Title = "Department",
                SectionTitle = "MASTER DATA — CORE & ORG",
                Icon = "mdi-sitemap-outline",
                RoutePath = "/mi/core/departments",
                PermissionCode = Permissions.MiCoreMaster.View,
                RequiredModule = ClientModules.MiCoreMaster,
                SortOrder = 102,
                IsVisible = true,
                IsSystemMenu = true,
                RequiresApproval = true
            },
            new()
            {
                Id = Guid.NewGuid(),
                Code = "MI_MASTER_VALUES",
                Title = "Master Value",
                SectionTitle = "MASTER DATA — CORE & ORG",
                Icon = "mdi-format-list-bulleted-type",
                RoutePath = "/mi/core/master-values",
                PermissionCode = Permissions.MiCoreMaster.View,
                RequiredModule = ClientModules.MiCoreMaster,
                SortOrder = 103,
                IsVisible = true,
                IsSystemMenu = true,
                RequiresApproval = true
            },
            new()
            {
                Id = Guid.NewGuid(),
                Code = "MI_CURRENCIES",
                Title = "Currency",
                SectionTitle = "MASTER DATA — CORE & ORG",
                Icon = "mdi-currency-usd",
                RoutePath = "/mi/core/currencies",
                PermissionCode = Permissions.MiCoreMaster.View,
                RequiredModule = ClientModules.MiCoreMaster,
                SortOrder = 104,
                IsVisible = true,
                IsSystemMenu = true,
                RequiresApproval = true
            },
            new()
            {
                Id = Guid.NewGuid(),
                Code = "MI_CURRENCY_RATES",
                Title = "Currency Rate",
                SectionTitle = "MASTER DATA — CORE & ORG",
                Icon = "mdi-chart-line",
                RoutePath = "/mi/core/currency-rates",
                PermissionCode = Permissions.MiCoreMaster.View,
                RequiredModule = ClientModules.MiCoreMaster,
                SortOrder = 105,
                IsVisible = true,
                IsSystemMenu = true,
                RequiresApproval = true
            },
            new()
            {
                Id = Guid.NewGuid(),
                Code = "MI_MARKETS",
                Title = "Market",
                SectionTitle = "MASTER DATA — CORE & ORG",
                Icon = "mdi-bank-outline",
                RoutePath = "/mi/core/markets",
                PermissionCode = Permissions.MiCoreMaster.View,
                RequiredModule = ClientModules.MiCoreMaster,
                SortOrder = 106,
                IsVisible = true,
                IsSystemMenu = true,
                RequiresApproval = true
            },
            new()
            {
                Id = Guid.NewGuid(),
                Code = "MI_MARKET_HOLIDAYS",
                Title = "Market Holiday",
                SectionTitle = "MASTER DATA — CORE & ORG",
                Icon = "mdi-calendar-remove-outline",
                RoutePath = "/mi/core/market-holidays",
                PermissionCode = Permissions.MiCoreMaster.View,
                RequiredModule = ClientModules.MiCoreMaster,
                SortOrder = 107,
                IsVisible = true,
                IsSystemMenu = true,
                RequiresApproval = true
            },
            new()
            {
                Id = Guid.NewGuid(),
                Code = "MI_SINVEST_SETUPS",
                Title = "S-INVEST Setup",
                SectionTitle = "MASTER DATA — CORE & ORG",
                Icon = "mdi-percent-box-outline",
                RoutePath = "/mi/core/sinvest-setups",
                PermissionCode = Permissions.MiCoreMaster.View,
                RequiredModule = ClientModules.MiCoreMaster,
                SortOrder = 108,
                IsVisible = true,
                IsSystemMenu = true,
                RequiresApproval = true
            },
            // MASTER DATA — SUB 2: BANK & COUNTERPARTY (PRODUCT MI V2)
            new()
            {
                Id = Guid.NewGuid(),
                Code = "MI_HOLDINGS",
                Title = "Holding",
                SectionTitle = "MASTER DATA — BANK & COUNTERPARTY",
                Icon = "mdi-office-building-cog-outline",
                RoutePath = "/mi/bank/holdings",
                PermissionCode = Permissions.MiBankCounterparty.View,
                RequiredModule = ClientModules.MiBankCounterparty,
                SortOrder = 201,
                IsVisible = true,
                IsSystemMenu = true,
                RequiresApproval = true
            },
            new()
            {
                Id = Guid.NewGuid(),
                Code = "MI_ISSUERS",
                Title = "Issuer",
                SectionTitle = "MASTER DATA — BANK & COUNTERPARTY",
                Icon = "mdi-certificate-outline",
                RoutePath = "/mi/bank/issuers",
                PermissionCode = Permissions.MiBankCounterparty.View,
                RequiredModule = ClientModules.MiBankCounterparty,
                SortOrder = 202,
                IsVisible = true,
                IsSystemMenu = true,
                RequiresApproval = true
            },
            new()
            {
                Id = Guid.NewGuid(),
                Code = "MI_BANKS",
                Title = "Bank",
                SectionTitle = "MASTER DATA — BANK & COUNTERPARTY",
                Icon = "mdi-bank",
                RoutePath = "/mi/bank/banks",
                PermissionCode = Permissions.MiBankCounterparty.View,
                RequiredModule = ClientModules.MiBankCounterparty,
                SortOrder = 203,
                IsVisible = true,
                IsSystemMenu = true,
                RequiresApproval = true
            },
            new()
            {
                Id = Guid.NewGuid(),
                Code = "MI_BANK_BRANCHES",
                Title = "Bank Branch",
                SectionTitle = "MASTER DATA — BANK & COUNTERPARTY",
                Icon = "mdi-source-branch",
                RoutePath = "/mi/bank/bank-branches",
                PermissionCode = Permissions.MiBankCounterparty.View,
                RequiredModule = ClientModules.MiBankCounterparty,
                SortOrder = 204,
                IsVisible = true,
                IsSystemMenu = true,
                RequiresApproval = true
            },
            new()
            {
                Id = Guid.NewGuid(),
                Code = "MI_BANK_INTEREST_SETUPS",
                Title = "Bank Interest Setup",
                SectionTitle = "MASTER DATA — BANK & COUNTERPARTY",
                Icon = "mdi-percent-outline",
                RoutePath = "/mi/bank/bank-interest-setups",
                PermissionCode = Permissions.MiBankCounterparty.View,
                RequiredModule = ClientModules.MiBankCounterparty,
                SortOrder = 205,
                IsVisible = true,
                IsSystemMenu = true,
                RequiresApproval = true
            },
            new()
            {
                Id = Guid.NewGuid(),
                Code = "MI_COUNTERPARTS",
                Title = "Counterpart",
                SectionTitle = "MASTER DATA — BANK & COUNTERPARTY",
                Icon = "mdi-handshake-outline",
                RoutePath = "/mi/bank/counterparts",
                PermissionCode = Permissions.MiBankCounterparty.View,
                RequiredModule = ClientModules.MiBankCounterparty,
                SortOrder = 206,
                IsVisible = true,
                IsSystemMenu = true,
                RequiresApproval = true
            },
            new()
            {
                Id = Guid.NewGuid(),
                Code = "MI_COUNTERPART_COMMISSIONS",
                Title = "Counterpart Commission",
                SectionTitle = "MASTER DATA — BANK & COUNTERPARTY",
                Icon = "mdi-calculator-variant-outline",
                RoutePath = "/mi/bank/counterpart-commissions",
                PermissionCode = Permissions.MiBankCounterparty.View,
                RequiredModule = ClientModules.MiBankCounterparty,
                SortOrder = 207,
                IsVisible = true,
                IsSystemMenu = true,
                RequiresApproval = true
            },
            new()
            {
                Id = Guid.NewGuid(),
                Code = "MI_CONSIGNEES",
                Title = "Consignee",
                SectionTitle = "MASTER DATA — BANK & COUNTERPARTY",
                Icon = "mdi-account-cash-outline",
                RoutePath = "/mi/bank/consignees",
                PermissionCode = Permissions.MiBankCounterparty.View,
                RequiredModule = ClientModules.MiBankCounterparty,
                SortOrder = 208,
                IsVisible = true,
                IsSystemMenu = true,
                RequiresApproval = true
            },
            // MASTER DATA — SUB 3: INSTRUMENTS & MARKET DATA (PRODUCT MI V2)
            new()
            {
                Id = Guid.NewGuid(),
                Code = "MI_CLASSIFICATIONS",
                Title = "Classification Setup",
                SectionTitle = "MASTER DATA — INSTRUMENTS & MARKET",
                Icon = "mdi-shape-outline",
                RoutePath = "/mi/instruments/classifications",
                PermissionCode = Permissions.MiInstrumentMarket.View,
                RequiredModule = ClientModules.MiInstrumentMarket,
                SortOrder = 301,
                IsVisible = true,
                IsSystemMenu = true,
                RequiresApproval = true
            },
            new()
            {
                Id = Guid.NewGuid(),
                Code = "MI_INSTRUMENT_TYPES_BOARDS",
                Title = "Instrument Type & Board",
                SectionTitle = "MASTER DATA — INSTRUMENTS & MARKET",
                Icon = "mdi-tag-multiple-outline",
                RoutePath = "/mi/instruments/types-boards",
                PermissionCode = Permissions.MiInstrumentMarket.View,
                RequiredModule = ClientModules.MiInstrumentMarket,
                SortOrder = 302,
                IsVisible = true,
                IsSystemMenu = true,
                RequiresApproval = true
            },
            new()
            {
                Id = Guid.NewGuid(),
                Code = "MI_INSTRUMENTS",
                Title = "Instrument",
                SectionTitle = "MASTER DATA — INSTRUMENTS & MARKET",
                Icon = "mdi-chart-box-outline",
                RoutePath = "/mi/instruments/list",
                PermissionCode = Permissions.MiInstrumentMarket.View,
                RequiredModule = ClientModules.MiInstrumentMarket,
                SortOrder = 303,
                IsVisible = true,
                IsSystemMenu = true,
                RequiresApproval = true
            },
            new()
            {
                Id = Guid.NewGuid(),
                Code = "MI_INSTRUMENT_UNIVERSES",
                Title = "Instrument Universe",
                SectionTitle = "MASTER DATA — INSTRUMENTS & MARKET",
                Icon = "mdi-earth-box",
                RoutePath = "/mi/instruments/universes",
                PermissionCode = Permissions.MiInstrumentMarket.View,
                RequiredModule = ClientModules.MiInstrumentMarket,
                SortOrder = 304,
                IsVisible = true,
                IsSystemMenu = true,
                RequiresApproval = true
            },
            new()
            {
                Id = Guid.NewGuid(),
                Code = "MI_INSTRUMENT_SYARIAH",
                Title = "Instrument Syariah",
                SectionTitle = "MASTER DATA — INSTRUMENTS & MARKET",
                Icon = "mdi-star-crescent",
                RoutePath = "/mi/instruments/syariah",
                PermissionCode = Permissions.MiInstrumentMarket.View,
                RequiredModule = ClientModules.MiInstrumentMarket,
                SortOrder = 305,
                IsVisible = true,
                IsSystemMenu = true,
                RequiresApproval = true
            },
            new()
            {
                Id = Guid.NewGuid(),
                Code = "MI_BOND_RATINGS",
                Title = "Bond Rating",
                SectionTitle = "MASTER DATA — INSTRUMENTS & MARKET",
                Icon = "mdi-medal-outline",
                RoutePath = "/mi/instruments/bond-ratings",
                PermissionCode = Permissions.MiInstrumentMarket.View,
                RequiredModule = ClientModules.MiInstrumentMarket,
                SortOrder = 306,
                IsVisible = true,
                IsSystemMenu = true,
                RequiresApproval = true
            },
            new()
            {
                Id = Guid.NewGuid(),
                Code = "MI_INDICES",
                Title = "Index & Constituents",
                SectionTitle = "MASTER DATA — INSTRUMENTS & MARKET",
                Icon = "mdi-chart-areaspline",
                RoutePath = "/mi/instruments/indices",
                PermissionCode = Permissions.MiInstrumentMarket.View,
                RequiredModule = ClientModules.MiInstrumentMarket,
                SortOrder = 307,
                IsVisible = true,
                IsSystemMenu = true,
                RequiresApproval = true
            },
            new()
            {
                Id = Guid.NewGuid(),
                Code = "MI_BENCHMARK_INDICES",
                Title = "Benchmark Index",
                SectionTitle = "MASTER DATA — INSTRUMENTS & MARKET",
                Icon = "mdi-trending-up",
                RoutePath = "/mi/instruments/benchmark-indices",
                PermissionCode = Permissions.MiInstrumentMarket.View,
                RequiredModule = ClientModules.MiInstrumentMarket,
                SortOrder = 308,
                IsVisible = true,
                IsSystemMenu = true,
                RequiresApproval = true
            },
            new()
            {
                Id = Guid.NewGuid(),
                Code = "MI_CLOSE_PRICES",
                Title = "Close Price & Valuation",
                SectionTitle = "MASTER DATA — INSTRUMENTS & MARKET",
                Icon = "mdi-cash-fast",
                RoutePath = "/mi/instruments/close-prices",
                PermissionCode = Permissions.MiInstrumentMarket.View,
                RequiredModule = ClientModules.MiInstrumentMarket,
                SortOrder = 309,
                IsVisible = true,
                IsSystemMenu = true,
                RequiresApproval = true
            },
            new()
            {
                Id = Guid.NewGuid(),
                Code = "MI_MARKET_AUM",
                Title = "Market AUM",
                SectionTitle = "MASTER DATA — INSTRUMENTS & MARKET",
                Icon = "mdi-finance",
                RoutePath = "/mi/instruments/aum",
                PermissionCode = Permissions.MiInstrumentMarket.View,
                RequiredModule = ClientModules.MiInstrumentMarket,
                SortOrder = 310,
                IsVisible = true,
                IsSystemMenu = true,
                RequiresApproval = true
            },
            new()
            {
                Id = Guid.NewGuid(),
                Code = "MI_FUNDS",
                Title = "Fund",
                SectionTitle = "MASTER DATA — FUND & AGENT",
                Icon = "mdi-briefcase-outline",
                RoutePath = "/mi/fund/funds",
                PermissionCode = Permissions.MiFundAgent.View,
                RequiredModule = ClientModules.MiFundAgent,
                SortOrder = 401,
                IsVisible = true,
                IsSystemMenu = true,
                RequiresApproval = true
            },
            new()
            {
                Id = Guid.NewGuid(),
                Code = "MI_FUND_FEES",
                Title = "Fund Fee & BackLoad",
                SectionTitle = "MASTER DATA — FUND & AGENT",
                Icon = "mdi-percent-box-outline",
                RoutePath = "/mi/fund/fees",
                PermissionCode = Permissions.MiFundAgent.View,
                RequiredModule = ClientModules.MiFundAgent,
                SortOrder = 402,
                IsVisible = true,
                IsSystemMenu = true,
                RequiresApproval = true
            },
            new()
            {
                Id = Guid.NewGuid(),
                Code = "MI_FUND_INDICES",
                Title = "Fund Index & Benchmark",
                SectionTitle = "MASTER DATA — FUND & AGENT",
                Icon = "mdi-chart-timeline-variant",
                RoutePath = "/mi/fund/indices",
                PermissionCode = Permissions.MiFundAgent.View,
                RequiredModule = ClientModules.MiFundAgent,
                SortOrder = 403,
                IsVisible = true,
                IsSystemMenu = true,
                RequiresApproval = true
            },
            new()
            {
                Id = Guid.NewGuid(),
                Code = "MI_FUND_CASH_REFS",
                Title = "Fund Cash Reference",
                SectionTitle = "MASTER DATA — FUND & AGENT",
                Icon = "mdi-bank-transfer",
                RoutePath = "/mi/fund/cash-refs",
                PermissionCode = Permissions.MiFundAgent.View,
                RequiredModule = ClientModules.MiFundAgent,
                SortOrder = 404,
                IsVisible = true,
                IsSystemMenu = true,
                RequiresApproval = true
            },
            new()
            {
                Id = Guid.NewGuid(),
                Code = "MI_SWITCHING_CUTOFF",
                Title = "Switching & APERD Cut-Off",
                SectionTitle = "MASTER DATA — FUND & AGENT",
                Icon = "mdi-swap-horizontal-circle-outline",
                RoutePath = "/mi/fund/switching-cutoff",
                PermissionCode = Permissions.MiFundAgent.View,
                RequiredModule = ClientModules.MiFundAgent,
                SortOrder = 405,
                IsVisible = true,
                IsSystemMenu = true,
                RequiresApproval = true
            },
            new()
            {
                Id = Guid.NewGuid(),
                Code = "MI_AGENTS",
                Title = "Selling Agent (APERD)",
                SectionTitle = "MASTER DATA — FUND & AGENT",
                Icon = "mdi-account-tie-outline",
                RoutePath = "/mi/fund/agents",
                PermissionCode = Permissions.MiFundAgent.View,
                RequiredModule = ClientModules.MiFundAgent,
                SortOrder = 406,
                IsVisible = true,
                IsSystemMenu = true,
                RequiresApproval = true
            },
            new()
            {
                Id = Guid.NewGuid(),
                Code = "MI_AGENT_FEES",
                Title = "Agent Fee Setup",
                SectionTitle = "MASTER DATA — FUND & AGENT",
                Icon = "mdi-cash-sync",
                RoutePath = "/mi/fund/agent-fees",
                PermissionCode = Permissions.MiFundAgent.View,
                RequiredModule = ClientModules.MiFundAgent,
                SortOrder = 407,
                IsVisible = true,
                IsSystemMenu = true,
                RequiresApproval = true
            },
            new()
            {
                Id = Guid.NewGuid(),
                Code = "MI_PARENT_AGENT_MOVEMENTS",
                Title = "Parent Agent Movement",
                SectionTitle = "MASTER DATA — FUND & AGENT",
                Icon = "mdi-file-tree",
                RoutePath = "/mi/fund/agent-movements",
                PermissionCode = Permissions.MiFundAgent.View,
                RequiredModule = ClientModules.MiFundAgent,
                SortOrder = 408,
                IsVisible = true,
                IsSystemMenu = true,
                RequiresApproval = true
            },
            // MASTER DATA — SUB 5: INVESTOR/KYC, ADDITIONAL ORG & AML/RISK (PRODUCT MI V2)
            new()
            {
                Id = Guid.NewGuid(),
                Code = "MI_OFFICES",
                Title = "Office & Branch",
                SectionTitle = "MASTER DATA — INVESTOR, ORG & AML",
                Icon = "mdi-office-building-marker-outline",
                RoutePath = "/mi/compliance/offices",
                PermissionCode = Permissions.MiClientCompliance.View,
                RequiredModule = ClientModules.MiClientCompliance,
                SortOrder = 501,
                IsVisible = true,
                IsSystemMenu = true,
                RequiresApproval = true
            },
            new()
            {
                Id = Guid.NewGuid(),
                Code = "MI_EMPLOYEES",
                Title = "Employee & Officer",
                SectionTitle = "MASTER DATA — INVESTOR, ORG & AML",
                Icon = "mdi-badge-account-horizontal-outline",
                RoutePath = "/mi/compliance/employees",
                PermissionCode = Permissions.MiClientCompliance.View,
                RequiredModule = ClientModules.MiClientCompliance,
                SortOrder = 502,
                IsVisible = true,
                IsSystemMenu = true,
                RequiresApproval = true
            },
            new()
            {
                Id = Guid.NewGuid(),
                Code = "MI_SIGNATURES",
                Title = "Authorized Signature",
                SectionTitle = "MASTER DATA — INVESTOR, ORG & AML",
                Icon = "mdi-draw-pen",
                RoutePath = "/mi/compliance/signatures",
                PermissionCode = Permissions.MiClientCompliance.View,
                RequiredModule = ClientModules.MiClientCompliance,
                SortOrder = 503,
                IsVisible = true,
                IsSystemMenu = true,
                RequiresApproval = true
            },
            new()
            {
                Id = Guid.NewGuid(),
                Code = "MI_FUND_CLIENTS",
                Title = "Investor Master (Direct KYC)",
                SectionTitle = "MASTER DATA — INVESTOR, ORG & AML",
                Icon = "mdi-account-details-outline",
                RoutePath = "/mi/compliance/fund-clients",
                PermissionCode = Permissions.MiClientCompliance.View,
                RequiredModule = ClientModules.MiClientCompliance,
                SortOrder = 504,
                IsVisible = true,
                IsSystemMenu = true,
                RequiresApproval = true
            },
            new()
            {
                Id = Guid.NewGuid(),
                Code = "MI_FUND_CLIENT_APERDS",
                Title = "APERD Investor (KYC)",
                SectionTitle = "MASTER DATA — INVESTOR, ORG & AML",
                Icon = "mdi-account-multiple-check-outline",
                RoutePath = "/mi/compliance/fund-client-aperds",
                PermissionCode = Permissions.MiClientCompliance.View,
                RequiredModule = ClientModules.MiClientCompliance,
                SortOrder = 505,
                IsVisible = true,
                IsSystemMenu = true,
                RequiresApproval = true
            },
            new()
            {
                Id = Guid.NewGuid(),
                Code = "MI_FUND_CLIENT_DOCUMENTS",
                Title = "Investor KYC Document",
                SectionTitle = "MASTER DATA — INVESTOR, ORG & AML",
                Icon = "mdi-file-document-check-outline",
                RoutePath = "/mi/compliance/fund-client-documents",
                PermissionCode = Permissions.MiClientCompliance.View,
                RequiredModule = ClientModules.MiClientCompliance,
                SortOrder = 506,
                IsVisible = true,
                IsSystemMenu = true,
                RequiresApproval = true
            },
            new()
            {
                Id = Guid.NewGuid(),
                Code = "MI_RISK_SCORES",
                Title = "Risk Profile & Scoring",
                SectionTitle = "MASTER DATA — INVESTOR, ORG & AML",
                Icon = "mdi-gauge",
                RoutePath = "/mi/compliance/risk-scores",
                PermissionCode = Permissions.MiClientCompliance.View,
                RequiredModule = ClientModules.MiClientCompliance,
                SortOrder = 507,
                IsVisible = true,
                IsSystemMenu = true,
                RequiresApproval = true
            },
            new()
            {
                Id = Guid.NewGuid(),
                Code = "MI_RISK_QUESTIONNAIRES",
                Title = "Risk Questionnaire",
                SectionTitle = "MASTER DATA — INVESTOR, ORG & AML",
                Icon = "mdi-clipboard-list-outline",
                RoutePath = "/mi/compliance/risk-questionnaires",
                PermissionCode = Permissions.MiClientCompliance.View,
                RequiredModule = ClientModules.MiClientCompliance,
                SortOrder = 508,
                IsVisible = true,
                IsSystemMenu = true,
                RequiresApproval = true
            },
            new()
            {
                Id = Guid.NewGuid(),
                Code = "MI_AML_WATCHLIST",
                Title = "AML Watchlist & High-Risk",
                SectionTitle = "MASTER DATA — INVESTOR, ORG & AML",
                Icon = "mdi-shield-alert-outline",
                RoutePath = "/mi/compliance/aml-watchlist",
                PermissionCode = Permissions.MiClientCompliance.View,
                RequiredModule = ClientModules.MiClientCompliance,
                SortOrder = 509,
                IsVisible = true,
                IsSystemMenu = true,
                RequiresApproval = true
            },
            new()
            {
                Id = Guid.NewGuid(),
                Code = "USERS",
                Title = "Users",
                SectionTitle = "IDENTITY & ACCESS",
                Icon = "mdi-account-group-outline",
                RoutePath = "/users",
                PermissionCode = Permissions.Users.View,
                RequiredModule = ClientModules.UserManagement,
                SortOrder = 10,
                IsVisible = true,
                IsSystemMenu = true
            },
            new()
            {
                Id = Guid.NewGuid(),
                Code = "ROLES",
                Title = "Roles & Permissions",
                SectionTitle = "IDENTITY & ACCESS",
                Icon = "mdi-shield-account-outline",
                RoutePath = "/roles",
                PermissionCode = Permissions.Roles.View,
                RequiredModule = ClientModules.RolePermissionManagement,
                BadgeText = "RBAC",
                BadgeColor = "primary",
                SortOrder = 20,
                IsVisible = true,
                IsSystemMenu = true
            },
            new()
            {
                Id = Guid.NewGuid(),
                Code = "MENUS",
                Title = "Menu Management",
                SectionTitle = "SYSTEM & PLATFORM",
                Icon = "mdi-file-tree-outline",
                RoutePath = "/menus",
                PermissionCode = Permissions.Menus.View,
                RequiredModule = ClientModules.MenuManagement,
                SortOrder = 30,
                IsVisible = true,
                IsSystemMenu = true
            },
            new()
            {
                Id = Guid.NewGuid(),
                Code = "AUDIT_LOGS",
                Title = "Audit Trail",
                SectionTitle = "SYSTEM & PLATFORM",
                Icon = "mdi-history",
                RoutePath = "/audit-logs",
                PermissionCode = Permissions.AuditLogs.View,
                RequiredModule = ClientModules.AuditTrail,
                SortOrder = 40,
                IsVisible = true,
                IsSystemMenu = true
            },
            new()
            {
                Id = Guid.NewGuid(),
                Code = "CLIENT_PROFILE",
                Title = "Client Server Setup",
                SectionTitle = "SYSTEM & PLATFORM",
                Icon = "mdi-server-security",
                RoutePath = "/client-profile",
                PermissionCode = Permissions.ClientConfig.View,
                RequiredModule = ClientModules.SystemSettings,
                BadgeText = "CONFIG",
                BadgeColor = "info",
                SortOrder = 50,
                IsVisible = true,
                IsSystemMenu = true
            }
        };

        var newMenus = defaultMenus.Where(m => !existingCodes.Contains(m.Code)).ToList();
        if (newMenus.Count > 0)
        {
            await dbContext.Menus.AddRangeAsync(newMenus, ct);
            await dbContext.SaveChangesAsync(ct);
            logger.LogInformation("Seeded {Count} navigation menus.", newMenus.Count);
        }

        return await dbContext.Menus.Where(m => !m.IsDeleted).ToListAsync(ct);
    }

    private async Task<Dictionary<string, AppRole>> SeedRolesAsync(List<AppMenu> menus, CancellationToken ct)
    {
        var allPermissions = await dbContext.Permissions.ToListAsync(ct);
        var existingRoles = await dbContext.Roles
            .Include(r => r.RolePermissions)
            .Include(r => r.RoleMenus)
            .ToDictionaryAsync(r => r.Code, StringComparer.OrdinalIgnoreCase, ct);

        if (!existingRoles.TryGetValue("SUPER_ADMIN", out var superAdminRole))
        {
            superAdminRole = new AppRole
            {
                Id = Guid.NewGuid(),
                Code = "SUPER_ADMIN",
                Name = "Super Administrator",
                Description = "Unrestricted platform administrator with full RBAC, menu, approval, audit, and system access.",
                AccentColor = "#8C57FF",
                IsSystemRole = true,
                IsDefault = false
            };
            dbContext.Roles.Add(superAdminRole);
            existingRoles["SUPER_ADMIN"] = superAdminRole;
        }

        if (!existingRoles.TryGetValue("ADMIN", out var adminRole))
        {
            adminRole = new AppRole
            {
                Id = Guid.NewGuid(),
                Code = "ADMIN",
                Name = "Tenant Admin",
                Description = "Operational administrator managing users, roles, Step-1 approvals, and inspecting activity logs.",
                AccentColor = "#16B1FF",
                IsSystemRole = true,
                IsDefault = false
            };
            dbContext.Roles.Add(adminRole);
            existingRoles["ADMIN"] = adminRole;
        }

        if (!existingRoles.TryGetValue("STAFF", out var staffRole))
        {
            staffRole = new AppRole
            {
                Id = Guid.NewGuid(),
                Code = "STAFF",
                Name = "Standard Staff",
                Description = "Standard user able to create & submit draft documents and track submission progress.",
                AccentColor = "#56CA00",
                IsSystemRole = false,
                IsDefault = true
            };
            dbContext.Roles.Add(staffRole);
            existingRoles["STAFF"] = staffRole;
        }

        await dbContext.SaveChangesAsync(ct);

        // SuperAdmin always receives every permission and every menu
        var superAdminPermIds = superAdminRole.RolePermissions.Select(rp => rp.PermissionId).ToHashSet();
        foreach (var perm in allPermissions.Where(p => !superAdminPermIds.Contains(p.Id)))
            dbContext.RolePermissions.Add(new RolePermission { RoleId = superAdminRole.Id, PermissionId = perm.Id });

        var superAdminMenuIds = superAdminRole.RoleMenus.Select(rm => rm.MenuId).ToHashSet();
        foreach (var menu in menus.Where(m => !superAdminMenuIds.Contains(m.Id)))
            dbContext.RoleMenus.Add(new RoleMenu { RoleId = superAdminRole.Id, MenuId = menu.Id });

        // Ensure Admin has core + workflow permissions/menus
        var adminPermCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            Permissions.Dashboard.View,
            Permissions.Users.View, Permissions.Users.Create, Permissions.Users.Edit, Permissions.Users.AssignRoles,
            Permissions.Roles.View,
            Permissions.Approvals.ViewInbox, Permissions.Approvals.Act,
            Permissions.PurchaseRequests.View, Permissions.PurchaseRequests.Create, Permissions.PurchaseRequests.Edit,
            Permissions.PurchaseRequests.Delete, Permissions.PurchaseRequests.Submit, Permissions.PurchaseRequests.Void,
            Permissions.AuditLogs.View,
            Permissions.ClientConfig.View,
            Permissions.MiCoreMaster.View, Permissions.MiCoreMaster.Create, Permissions.MiCoreMaster.Edit,
            Permissions.MiCoreMaster.Delete, Permissions.MiCoreMaster.Submit, Permissions.MiCoreMaster.Void,
            Permissions.MiCoreMaster.Manage,
            Permissions.MiBankCounterparty.View, Permissions.MiBankCounterparty.Create, Permissions.MiBankCounterparty.Edit,
            Permissions.MiBankCounterparty.Delete, Permissions.MiBankCounterparty.Submit, Permissions.MiBankCounterparty.Void,
            Permissions.MiInstrumentMarket.View, Permissions.MiInstrumentMarket.Create, Permissions.MiInstrumentMarket.Edit,
            Permissions.MiInstrumentMarket.Delete, Permissions.MiInstrumentMarket.Submit, Permissions.MiInstrumentMarket.Void,
            Permissions.MiInstrumentMarket.Manage,
            Permissions.MiFundAgent.View, Permissions.MiFundAgent.Create, Permissions.MiFundAgent.Edit,
            Permissions.MiFundAgent.Delete, Permissions.MiFundAgent.Submit, Permissions.MiFundAgent.Void,
            Permissions.MiFundAgent.Manage,
            Permissions.MiClientCompliance.View, Permissions.MiClientCompliance.Create, Permissions.MiClientCompliance.Edit,
            Permissions.MiClientCompliance.Delete, Permissions.MiClientCompliance.Submit, Permissions.MiClientCompliance.Void,
            Permissions.MiClientCompliance.Manage
        };
        var existingAdminPermIds = adminRole.RolePermissions.Select(rp => rp.PermissionId).ToHashSet();
        foreach (var perm in allPermissions.Where(p => adminPermCodes.Contains(p.Code) && !existingAdminPermIds.Contains(p.Id)))
            dbContext.RolePermissions.Add(new RolePermission { RoleId = adminRole.Id, PermissionId = perm.Id });

        var adminMenuCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "DASHBOARD", "APPROVAL_INBOX", "PURCHASE_REQUESTS", "USERS", "ROLES", "AUDIT_LOGS", "CLIENT_PROFILE",
            "MI_COMPANIES", "MI_DEPARTMENTS", "MI_MASTER_VALUES", "MI_CURRENCIES",
            "MI_CURRENCY_RATES", "MI_MARKETS", "MI_MARKET_HOLIDAYS", "MI_SINVEST_SETUPS",
            "MI_HOLDINGS", "MI_ISSUERS", "MI_BANKS", "MI_BANK_BRANCHES",
            "MI_BANK_INTEREST_SETUPS", "MI_COUNTERPARTS", "MI_COUNTERPART_COMMISSIONS", "MI_CONSIGNEES",
            "MI_CLASSIFICATIONS", "MI_INSTRUMENT_TYPES_BOARDS", "MI_INSTRUMENTS", "MI_INSTRUMENT_UNIVERSES",
            "MI_INSTRUMENT_SYARIAH", "MI_BOND_RATINGS", "MI_INDICES", "MI_BENCHMARK_INDICES",
            "MI_CLOSE_PRICES", "MI_MARKET_AUM",
            "MI_FUNDS", "MI_FUND_FEES", "MI_FUND_INDICES", "MI_FUND_CASH_REFS",
            "MI_SWITCHING_CUTOFF", "MI_AGENTS", "MI_AGENT_FEES", "MI_PARENT_AGENT_MOVEMENTS",
            "MI_OFFICES", "MI_EMPLOYEES", "MI_SIGNATURES", "MI_FUND_CLIENTS",
            "MI_FUND_CLIENT_APERDS", "MI_FUND_CLIENT_DOCUMENTS", "MI_RISK_SCORES",
            "MI_RISK_QUESTIONNAIRES", "MI_AML_WATCHLIST"
        };
        var existingAdminMenuIds = adminRole.RoleMenus.Select(rm => rm.MenuId).ToHashSet();
        foreach (var menu in menus.Where(m => adminMenuCodes.Contains(m.Code) && !existingAdminMenuIds.Contains(m.Id)))
            dbContext.RoleMenus.Add(new RoleMenu { RoleId = adminRole.Id, MenuId = menu.Id });

        // Ensure Staff has dashboard + purchase request + MI Core, Bank & Instrument Master draft/submit + inbox view
        var staffPermCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            Permissions.Dashboard.View,
            Permissions.Users.View,
            Permissions.Approvals.ViewInbox,
            Permissions.PurchaseRequests.View, Permissions.PurchaseRequests.Create,
            Permissions.PurchaseRequests.Edit, Permissions.PurchaseRequests.Delete, Permissions.PurchaseRequests.Submit,
            Permissions.MiCoreMaster.View, Permissions.MiCoreMaster.Create,
            Permissions.MiCoreMaster.Edit, Permissions.MiCoreMaster.Delete, Permissions.MiCoreMaster.Submit,
            Permissions.MiBankCounterparty.View, Permissions.MiBankCounterparty.Create,
            Permissions.MiBankCounterparty.Edit, Permissions.MiBankCounterparty.Delete, Permissions.MiBankCounterparty.Submit,
            Permissions.MiInstrumentMarket.View, Permissions.MiInstrumentMarket.Create,
            Permissions.MiInstrumentMarket.Edit, Permissions.MiInstrumentMarket.Delete, Permissions.MiInstrumentMarket.Submit,
            Permissions.MiFundAgent.View, Permissions.MiFundAgent.Create,
            Permissions.MiFundAgent.Edit, Permissions.MiFundAgent.Delete, Permissions.MiFundAgent.Submit,
            Permissions.MiClientCompliance.View, Permissions.MiClientCompliance.Create,
            Permissions.MiClientCompliance.Edit, Permissions.MiClientCompliance.Delete, Permissions.MiClientCompliance.Submit
        };
        var existingStaffPermIds = staffRole.RolePermissions.Select(rp => rp.PermissionId).ToHashSet();
        foreach (var perm in allPermissions.Where(p => staffPermCodes.Contains(p.Code) && !existingStaffPermIds.Contains(p.Id)))
            dbContext.RolePermissions.Add(new RolePermission { RoleId = staffRole.Id, PermissionId = perm.Id });

        var staffMenuCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "DASHBOARD", "APPROVAL_INBOX", "PURCHASE_REQUESTS", "USERS",
            "MI_COMPANIES", "MI_DEPARTMENTS", "MI_MASTER_VALUES", "MI_CURRENCIES",
            "MI_CURRENCY_RATES", "MI_MARKETS", "MI_MARKET_HOLIDAYS", "MI_SINVEST_SETUPS",
            "MI_HOLDINGS", "MI_ISSUERS", "MI_BANKS", "MI_BANK_BRANCHES",
            "MI_BANK_INTEREST_SETUPS", "MI_COUNTERPARTS", "MI_COUNTERPART_COMMISSIONS", "MI_CONSIGNEES",
            "MI_CLASSIFICATIONS", "MI_INSTRUMENT_TYPES_BOARDS", "MI_INSTRUMENTS", "MI_INSTRUMENT_UNIVERSES",
            "MI_INSTRUMENT_SYARIAH", "MI_BOND_RATINGS", "MI_INDICES", "MI_BENCHMARK_INDICES",
            "MI_CLOSE_PRICES", "MI_MARKET_AUM",
            "MI_FUNDS", "MI_FUND_FEES", "MI_FUND_INDICES", "MI_FUND_CASH_REFS",
            "MI_SWITCHING_CUTOFF", "MI_AGENTS", "MI_AGENT_FEES", "MI_PARENT_AGENT_MOVEMENTS",
            "MI_OFFICES", "MI_EMPLOYEES", "MI_SIGNATURES", "MI_FUND_CLIENTS",
            "MI_FUND_CLIENT_APERDS", "MI_FUND_CLIENT_DOCUMENTS", "MI_RISK_SCORES",
            "MI_RISK_QUESTIONNAIRES", "MI_AML_WATCHLIST"
        };
        var existingStaffMenuIds = staffRole.RoleMenus.Select(rm => rm.MenuId).ToHashSet();
        foreach (var menu in menus.Where(m => staffMenuCodes.Contains(m.Code) && !existingStaffMenuIds.Contains(m.Id)))
            dbContext.RoleMenus.Add(new RoleMenu { RoleId = staffRole.Id, MenuId = menu.Id });

        await dbContext.SaveChangesAsync(ct);
        return existingRoles;
    }

    private async Task SeedInitialUsersAsync(
        ClientConfigurationOptions config,
        Dictionary<string, AppRole> roles,
        CancellationToken ct)
    {
        var superAdminExists = await dbContext.Users
            .IgnoreQueryFilters()
            .AnyAsync(u => u.Email == config.InitialSuperAdmin.Email || u.Username == config.InitialSuperAdmin.Username, ct);

        if (!superAdminExists)
        {
            var superAdmin = new AppUser
            {
                Id = Guid.NewGuid(),
                Username = config.InitialSuperAdmin.Username,
                Email = config.InitialSuperAdmin.Email,
                FullName = config.InitialSuperAdmin.FullName,
                JobTitle = "Platform Architect",
                PhoneNumber = "+62 812-0000-0001",
                PasswordHash = passwordHasher.HashPassword(config.InitialSuperAdmin.Password),
                IsActive = true,
                IsSystemUser = true
            };

            dbContext.Users.Add(superAdmin);
            dbContext.UserRoles.Add(new UserRole { UserId = superAdmin.Id, RoleId = roles["SUPER_ADMIN"].Id });

            var managerUser = new AppUser
            {
                Id = Guid.NewGuid(),
                Username = "ops.admin",
                Email = "manager@materio.local",
                FullName = "Nadia Kusuma",
                JobTitle = "Operations Admin",
                PhoneNumber = "+62 812-0000-0002",
                PasswordHash = passwordHasher.HashPassword("Manager123!"),
                IsActive = true,
                IsSystemUser = false
            };

            var staffUser = new AppUser
            {
                Id = Guid.NewGuid(),
                Username = "budi.staff",
                Email = "staff@materio.local",
                FullName = "Budi Santoso",
                JobTitle = "Business Analyst",
                PhoneNumber = "+62 812-0000-0003",
                PasswordHash = passwordHasher.HashPassword("Staff123!"),
                IsActive = true,
                IsSystemUser = false
            };

            dbContext.Users.AddRange(managerUser, staffUser);
            dbContext.UserRoles.Add(new UserRole { UserId = managerUser.Id, RoleId = roles["ADMIN"].Id });
            dbContext.UserRoles.Add(new UserRole { UserId = staffUser.Id, RoleId = roles["STAFF"].Id });

            await dbContext.SaveChangesAsync(ct);
            logger.LogInformation("Seeded initial SuperAdmin [{Email}] and sample RBAC users.", superAdmin.Email);
        }
    }

    private async Task SeedDefaultApprovalRulesAndSamplesAsync(
        List<AppMenu> menus,
        Dictionary<string, AppRole> roles,
        CancellationToken ct)
    {
        // Seed default 1-step full approval rules for all MI Master menus (Admin / SuperAdmin approver)
        string[] miCoreMenuCodes =
        [
            "MI_COMPANIES", "MI_DEPARTMENTS", "MI_MASTER_VALUES", "MI_CURRENCIES",
            "MI_CURRENCY_RATES", "MI_MARKETS", "MI_MARKET_HOLIDAYS", "MI_SINVEST_SETUPS",
            "MI_HOLDINGS", "MI_ISSUERS", "MI_BANKS", "MI_BANK_BRANCHES",
            "MI_BANK_INTEREST_SETUPS", "MI_COUNTERPARTS", "MI_COUNTERPART_COMMISSIONS", "MI_CONSIGNEES",
            "MI_CLASSIFICATIONS", "MI_INSTRUMENT_TYPES_BOARDS", "MI_INSTRUMENTS", "MI_INSTRUMENT_UNIVERSES",
            "MI_INSTRUMENT_SYARIAH", "MI_BOND_RATINGS", "MI_INDICES", "MI_BENCHMARK_INDICES",
            "MI_CLOSE_PRICES", "MI_MARKET_AUM",
            "MI_FUNDS", "MI_FUND_FEES", "MI_FUND_INDICES", "MI_FUND_CASH_REFS",
            "MI_SWITCHING_CUTOFF", "MI_AGENTS", "MI_AGENT_FEES", "MI_PARENT_AGENT_MOVEMENTS",
            "MI_OFFICES", "MI_EMPLOYEES", "MI_SIGNATURES", "MI_FUND_CLIENTS",
            "MI_FUND_CLIENT_APERDS", "MI_FUND_CLIENT_DOCUMENTS", "MI_RISK_SCORES",
            "MI_RISK_QUESTIONNAIRES", "MI_AML_WATCHLIST"
        ];
        var miMenusAddedSteps = 0;
        foreach (var code in miCoreMenuCodes)
        {
            var miMenu = menus.FirstOrDefault(m => m.Code == code);
            if (miMenu is null) continue;
            var miHasSteps = await dbContext.MenuApprovalSteps.AnyAsync(s => s.MenuId == miMenu.Id, ct);
            if (!miHasSteps)
            {
                miMenu.RequiresApproval = true;
                dbContext.MenuApprovalSteps.Add(new MenuApprovalStep
                {
                    Id = Guid.NewGuid(),
                    MenuId = miMenu.Id,
                    StepOrder = 1,
                    StepName = "Operations Checker Approval",
                    ApproverRoleId = roles["ADMIN"].Id,
                    IsMandatory = true
                });
                miMenusAddedSteps++;
            }
        }
        if (miMenusAddedSteps > 0)
        {
            await dbContext.SaveChangesAsync(ct);
            logger.LogInformation("Seeded default approval rules on {Count} MI Core Master menus.", miMenusAddedSteps);
        }

        var prMenu = menus.FirstOrDefault(m => m.Code == "PURCHASE_REQUESTS");
        if (prMenu is null) return;

        var hasSteps = await dbContext.MenuApprovalSteps.AnyAsync(s => s.MenuId == prMenu.Id, ct);
        if (!hasSteps)
        {
            prMenu.RequiresApproval = true;
            dbContext.MenuApprovalSteps.AddRange(
                new MenuApprovalStep
                {
                    Id = Guid.NewGuid(),
                    MenuId = prMenu.Id,
                    StepOrder = 1,
                    StepName = "Operational Admin Verification",
                    ApproverRoleId = roles["ADMIN"].Id,
                    IsMandatory = true
                },
                new MenuApprovalStep
                {
                    Id = Guid.NewGuid(),
                    MenuId = prMenu.Id,
                    StepOrder = 2,
                    StepName = "Executive Final Approval",
                    ApproverRoleId = roles["SUPER_ADMIN"].Id,
                    IsMandatory = true
                });
            await dbContext.SaveChangesAsync(ct);
            logger.LogInformation("Seeded 2-step approval rule on PURCHASE_REQUESTS menu.");
        }

        if (await dbContext.PurchaseRequests.IgnoreQueryFilters().AnyAsync(ct))
            return;

        var staffUser = await dbContext.Users.FirstOrDefaultAsync(u => u.Username == "budi.staff", ct)
            ?? await dbContext.Users.FirstAsync(ct);
        var adminUser = await dbContext.Users.FirstOrDefaultAsync(u => u.Username == "ops.admin", ct) ?? staffUser;
        var superAdmin = await dbContext.Users.FirstOrDefaultAsync(u => u.IsSystemUser, ct) ?? staffUser;
        var now = DateTime.UtcNow;

        // 1. DRAFT sample
        var prDraft = new PurchaseRequest
        {
            Id = Guid.NewGuid(),
            DocumentNumber = "PR-202611-0001",
            Title = "Q4 Workstation Monitors (10 Units)",
            Department = "Engineering",
            VendorName = "PT Solusi Hardware Prima",
            TotalAmount = 32500000m,
            Currency = "IDR",
            Notes = "Still verifying final quotation before submitting.",
            ApprovalStatus = ApprovalStatus.Draft,
            CreatedBy = staffUser.Username,
            CreatedAt = now.AddHours(-5)
        };

        // 2. PENDING (Step 1 of 2) sample
        var prPendingId = Guid.NewGuid();
        var instPendingId = Guid.NewGuid();
        var prPending = new PurchaseRequest
        {
            Id = prPendingId,
            DocumentNumber = "PR-202611-0002",
            Title = "Annual Cloud Infrastructure Renewal",
            Department = "IT Infrastructure",
            VendorName = "CloudScale Indonesia",
            TotalAmount = 148000000m,
            Currency = "IDR",
            Notes = "Production SQL & Kubernetes cluster renewal for 12 months.",
            ApprovalStatus = ApprovalStatus.Pending,
            CurrentStepOrder = 1,
            TotalSteps = 2,
            ApprovalInstanceId = instPendingId,
            SubmittedAt = now.AddHours(-4),
            SubmittedBy = staffUser.FullName,
            CreatedBy = staffUser.Username,
            CreatedAt = now.AddHours(-4)
        };

        var instPending = new ApprovalInstance
        {
            Id = instPendingId,
            MenuCode = prMenu.Code,
            MenuTitle = prMenu.Title,
            EntityName = nameof(PurchaseRequest),
            EntityId = prPendingId,
            DocumentNumber = prPending.DocumentNumber,
            DocumentTitle = prPending.Title,
            DocumentSummary = $"{prPending.Department} • Vendor: {prPending.VendorName} • IDR {prPending.TotalAmount:N0}",
            RoutePath = prMenu.RoutePath,
            Status = ApprovalStatus.Pending,
            CurrentStepOrder = 1,
            TotalSteps = 2,
            RequestedByUserId = staffUser.Id,
            RequestedByName = staffUser.FullName,
            RequestedAt = now.AddHours(-4),
            Steps =
            [
                new ApprovalInstanceStep
                {
                    Id = Guid.NewGuid(), ApprovalInstanceId = instPendingId, StepOrder = 1,
                    StepName = "Operational Admin Verification", ApproverRoleId = roles["ADMIN"].Id,
                    ApproverRoleCode = "ADMIN", ApproverRoleName = roles["ADMIN"].Name, StepStatus = ApprovalStatus.Pending
                },
                new ApprovalInstanceStep
                {
                    Id = Guid.NewGuid(), ApprovalInstanceId = instPendingId, StepOrder = 2,
                    StepName = "Executive Final Approval", ApproverRoleId = roles["SUPER_ADMIN"].Id,
                    ApproverRoleCode = "SUPER_ADMIN", ApproverRoleName = roles["SUPER_ADMIN"].Name, StepStatus = ApprovalStatus.Pending
                }
            ],
            ActionLogs =
            [
                new ApprovalActionLog
                {
                    Id = Guid.NewGuid(), ApprovalInstanceId = instPendingId, StepOrder = 1, ActionType = "SUBMIT",
                    FromStatus = ApprovalStatus.Draft, ToStatus = ApprovalStatus.Pending,
                    ActorUserId = staffUser.Id, ActorName = staffUser.FullName,
                    Comments = "Submitted for 2-level approval.", CreatedAt = now.AddHours(-4)
                }
            ]
        };

        // 3. APPROVED sample
        var prApprovedId = Guid.NewGuid();
        var instApprovedId = Guid.NewGuid();
        var prApproved = new PurchaseRequest
        {
            Id = prApprovedId,
            DocumentNumber = "PR-202611-0003",
            Title = "Enterprise Security Audit & Pentest",
            Department = "Information Security",
            VendorName = "CyberGuard Advisory",
            TotalAmount = 75000000m,
            Currency = "IDR",
            Notes = "ISO 27001 pre-assessment scope.",
            ApprovalStatus = ApprovalStatus.Approved,
            CurrentStepOrder = 2,
            TotalSteps = 2,
            ApprovalInstanceId = instApprovedId,
            SubmittedAt = now.AddDays(-2),
            SubmittedBy = staffUser.FullName,
            FinalizedAt = now.AddDays(-1),
            FinalizedBy = superAdmin.FullName,
            StatusRemarks = "Approved for Q4 security roadmap.",
            CreatedBy = staffUser.Username,
            CreatedAt = now.AddDays(-2)
        };

        var instApproved = new ApprovalInstance
        {
            Id = instApprovedId,
            MenuCode = prMenu.Code,
            MenuTitle = prMenu.Title,
            EntityName = nameof(PurchaseRequest),
            EntityId = prApprovedId,
            DocumentNumber = prApproved.DocumentNumber,
            DocumentTitle = prApproved.Title,
            DocumentSummary = $"{prApproved.Department} • Vendor: {prApproved.VendorName} • IDR {prApproved.TotalAmount:N0}",
            RoutePath = prMenu.RoutePath,
            Status = ApprovalStatus.Approved,
            CurrentStepOrder = 2,
            TotalSteps = 2,
            RequestedByUserId = staffUser.Id,
            RequestedByName = staffUser.FullName,
            RequestedAt = now.AddDays(-2),
            CompletedAt = now.AddDays(-1),
            CompletedByName = superAdmin.FullName,
            FinalRemarks = "Approved for Q4 security roadmap.",
            Steps =
            [
                new ApprovalInstanceStep
                {
                    Id = Guid.NewGuid(), ApprovalInstanceId = instApprovedId, StepOrder = 1,
                    StepName = "Operational Admin Verification", ApproverRoleId = roles["ADMIN"].Id,
                    ApproverRoleCode = "ADMIN", ApproverRoleName = roles["ADMIN"].Name,
                    StepStatus = ApprovalStatus.Approved, ActionByUserId = adminUser.Id,
                    ActionByName = adminUser.FullName, ActionAt = now.AddDays(-1).AddHours(-6), Comments = "Budget verified."
                },
                new ApprovalInstanceStep
                {
                    Id = Guid.NewGuid(), ApprovalInstanceId = instApprovedId, StepOrder = 2,
                    StepName = "Executive Final Approval", ApproverRoleId = roles["SUPER_ADMIN"].Id,
                    ApproverRoleCode = "SUPER_ADMIN", ApproverRoleName = roles["SUPER_ADMIN"].Name,
                    StepStatus = ApprovalStatus.Approved, ActionByUserId = superAdmin.Id,
                    ActionByName = superAdmin.FullName, ActionAt = now.AddDays(-1), Comments = "Approved for Q4 security roadmap."
                }
            ],
            ActionLogs =
            [
                new ApprovalActionLog { Id = Guid.NewGuid(), ApprovalInstanceId = instApprovedId, StepOrder = 1, ActionType = "SUBMIT", FromStatus = ApprovalStatus.Draft, ToStatus = ApprovalStatus.Pending, ActorUserId = staffUser.Id, ActorName = staffUser.FullName, Comments = "Submitted for approval.", CreatedAt = now.AddDays(-2) },
                new ApprovalActionLog { Id = Guid.NewGuid(), ApprovalInstanceId = instApprovedId, StepOrder = 1, ActionType = "APPROVE_STEP", FromStatus = ApprovalStatus.Pending, ToStatus = ApprovalStatus.Pending, ActorUserId = adminUser.Id, ActorName = adminUser.FullName, Comments = "Budget verified.", CreatedAt = now.AddDays(-1).AddHours(-6) },
                new ApprovalActionLog { Id = Guid.NewGuid(), ApprovalInstanceId = instApprovedId, StepOrder = 2, ActionType = "APPROVE_FINAL", FromStatus = ApprovalStatus.Pending, ToStatus = ApprovalStatus.Approved, ActorUserId = superAdmin.Id, ActorName = superAdmin.FullName, Comments = "Approved for Q4 security roadmap.", CreatedAt = now.AddDays(-1) }
            ]
        };

        // 4. REJECTED (Final) sample
        var prRejectedId = Guid.NewGuid();
        var instRejectedId = Guid.NewGuid();
        var prRejected = new PurchaseRequest
        {
            Id = prRejectedId,
            DocumentNumber = "PR-202611-0004",
            Title = "Unbudgeted Office Espresso Machine Upgrade",
            Department = "General Affairs",
            VendorName = "Kopi Nusantara Tech",
            TotalAmount = 42000000m,
            Currency = "IDR",
            Notes = "Pantry lounge upgrade request.",
            ApprovalStatus = ApprovalStatus.Rejected,
            CurrentStepOrder = 1,
            TotalSteps = 2,
            ApprovalInstanceId = instRejectedId,
            SubmittedAt = now.AddDays(-3),
            SubmittedBy = staffUser.FullName,
            FinalizedAt = now.AddDays(-3).AddHours(3),
            FinalizedBy = adminUser.FullName,
            StatusRemarks = "Exceeds Q4 GA budget cap; please propose in FY2027 budget.",
            CreatedBy = staffUser.Username,
            CreatedAt = now.AddDays(-3)
        };

        var instRejected = new ApprovalInstance
        {
            Id = instRejectedId,
            MenuCode = prMenu.Code,
            MenuTitle = prMenu.Title,
            EntityName = nameof(PurchaseRequest),
            EntityId = prRejectedId,
            DocumentNumber = prRejected.DocumentNumber,
            DocumentTitle = prRejected.Title,
            DocumentSummary = $"{prRejected.Department} • Vendor: {prRejected.VendorName} • IDR {prRejected.TotalAmount:N0}",
            RoutePath = prMenu.RoutePath,
            Status = ApprovalStatus.Rejected,
            CurrentStepOrder = 1,
            TotalSteps = 2,
            RequestedByUserId = staffUser.Id,
            RequestedByName = staffUser.FullName,
            RequestedAt = now.AddDays(-3),
            CompletedAt = now.AddDays(-3).AddHours(3),
            CompletedByName = adminUser.FullName,
            FinalRemarks = prRejected.StatusRemarks,
            Steps =
            [
                new ApprovalInstanceStep
                {
                    Id = Guid.NewGuid(), ApprovalInstanceId = instRejectedId, StepOrder = 1,
                    StepName = "Operational Admin Verification", ApproverRoleId = roles["ADMIN"].Id,
                    ApproverRoleCode = "ADMIN", ApproverRoleName = roles["ADMIN"].Name,
                    StepStatus = ApprovalStatus.Rejected, ActionByUserId = adminUser.Id,
                    ActionByName = adminUser.FullName, ActionAt = now.AddDays(-3).AddHours(3), Comments = prRejected.StatusRemarks
                },
                new ApprovalInstanceStep
                {
                    Id = Guid.NewGuid(), ApprovalInstanceId = instRejectedId, StepOrder = 2,
                    StepName = "Executive Final Approval", ApproverRoleId = roles["SUPER_ADMIN"].Id,
                    ApproverRoleCode = "SUPER_ADMIN", ApproverRoleName = roles["SUPER_ADMIN"].Name, StepStatus = ApprovalStatus.Pending
                }
            ],
            ActionLogs =
            [
                new ApprovalActionLog { Id = Guid.NewGuid(), ApprovalInstanceId = instRejectedId, StepOrder = 1, ActionType = "SUBMIT", FromStatus = ApprovalStatus.Draft, ToStatus = ApprovalStatus.Pending, ActorUserId = staffUser.Id, ActorName = staffUser.FullName, Comments = "Submitted for approval.", CreatedAt = now.AddDays(-3) },
                new ApprovalActionLog { Id = Guid.NewGuid(), ApprovalInstanceId = instRejectedId, StepOrder = 1, ActionType = "REJECT", FromStatus = ApprovalStatus.Pending, ToStatus = ApprovalStatus.Rejected, ActorUserId = adminUser.Id, ActorName = adminUser.FullName, Comments = prRejected.StatusRemarks, CreatedAt = now.AddDays(-3).AddHours(3) }
            ]
        };

        // 5. VOID (Final) sample
        var prVoidId = Guid.NewGuid();
        var instVoidId = Guid.NewGuid();
        var prVoid = new PurchaseRequest
        {
            Id = prVoidId,
            DocumentNumber = "PR-202611-0005",
            Title = "Legacy CRM Seat Licenses (25 Users)",
            Department = "Sales Operations",
            VendorName = "GlobalSoft Reseller",
            TotalAmount = 55000000m,
            Currency = "IDR",
            Notes = "Voided because company migrated to internal ERP CRM.",
            ApprovalStatus = ApprovalStatus.Void,
            CurrentStepOrder = 2,
            TotalSteps = 2,
            ApprovalInstanceId = instVoidId,
            SubmittedAt = now.AddDays(-5),
            SubmittedBy = staffUser.FullName,
            FinalizedAt = now.AddDays(-4),
            FinalizedBy = superAdmin.FullName,
            StatusRemarks = "Voided: vendor contract cancelled after internal migration.",
            CreatedBy = staffUser.Username,
            CreatedAt = now.AddDays(-5)
        };

        var instVoid = new ApprovalInstance
        {
            Id = instVoidId,
            MenuCode = prMenu.Code,
            MenuTitle = prMenu.Title,
            EntityName = nameof(PurchaseRequest),
            EntityId = prVoidId,
            DocumentNumber = prVoid.DocumentNumber,
            DocumentTitle = prVoid.Title,
            DocumentSummary = $"{prVoid.Department} • Vendor: {prVoid.VendorName} • IDR {prVoid.TotalAmount:N0}",
            RoutePath = prMenu.RoutePath,
            Status = ApprovalStatus.Void,
            CurrentStepOrder = 2,
            TotalSteps = 2,
            RequestedByUserId = staffUser.Id,
            RequestedByName = staffUser.FullName,
            RequestedAt = now.AddDays(-5),
            CompletedAt = now.AddDays(-4),
            CompletedByName = superAdmin.FullName,
            FinalRemarks = prVoid.StatusRemarks,
            Steps =
            [
                new ApprovalInstanceStep
                {
                    Id = Guid.NewGuid(), ApprovalInstanceId = instVoidId, StepOrder = 1,
                    StepName = "Operational Admin Verification", ApproverRoleId = roles["ADMIN"].Id,
                    ApproverRoleCode = "ADMIN", ApproverRoleName = roles["ADMIN"].Name,
                    StepStatus = ApprovalStatus.Approved, ActionByUserId = adminUser.Id,
                    ActionByName = adminUser.FullName, ActionAt = now.AddDays(-5).AddHours(2), Comments = "Verified."
                },
                new ApprovalInstanceStep
                {
                    Id = Guid.NewGuid(), ApprovalInstanceId = instVoidId, StepOrder = 2,
                    StepName = "Executive Final Approval", ApproverRoleId = roles["SUPER_ADMIN"].Id,
                    ApproverRoleCode = "SUPER_ADMIN", ApproverRoleName = roles["SUPER_ADMIN"].Name,
                    StepStatus = ApprovalStatus.Approved, ActionByUserId = superAdmin.Id,
                    ActionByName = superAdmin.FullName, ActionAt = now.AddDays(-5).AddHours(4), Comments = "Approved."
                }
            ],
            ActionLogs =
            [
                new ApprovalActionLog { Id = Guid.NewGuid(), ApprovalInstanceId = instVoidId, StepOrder = 1, ActionType = "SUBMIT", FromStatus = ApprovalStatus.Draft, ToStatus = ApprovalStatus.Pending, ActorUserId = staffUser.Id, ActorName = staffUser.FullName, Comments = "Submitted.", CreatedAt = now.AddDays(-5) },
                new ApprovalActionLog { Id = Guid.NewGuid(), ApprovalInstanceId = instVoidId, StepOrder = 2, ActionType = "APPROVE_FINAL", FromStatus = ApprovalStatus.Pending, ToStatus = ApprovalStatus.Approved, ActorUserId = superAdmin.Id, ActorName = superAdmin.FullName, Comments = "Approved.", CreatedAt = now.AddDays(-5).AddHours(4) },
                new ApprovalActionLog { Id = Guid.NewGuid(), ApprovalInstanceId = instVoidId, ActionType = "VOID", FromStatus = ApprovalStatus.Approved, ToStatus = ApprovalStatus.Void, ActorUserId = superAdmin.Id, ActorName = superAdmin.FullName, Comments = prVoid.StatusRemarks, CreatedAt = now.AddDays(-4) }
            ]
        };

        dbContext.PurchaseRequests.AddRange(prDraft, prPending, prApproved, prRejected, prVoid);
        dbContext.ApprovalInstances.AddRange(instPending, instApproved, instRejected, instVoid);
        await dbContext.SaveChangesAsync(ct);
        logger.LogInformation("Seeded 5 sample Purchase Requests demonstrating Draft, Pending, Approved, Rejected, and Void lifecycles.");
    }
}
