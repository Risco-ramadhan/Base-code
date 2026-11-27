using EnterpriseBase.Domain.Entities;
using EnterpriseBase.Domain.Entities.ProductMi;
using EnterpriseBase.Infrastructure.Persistence.Configurations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EnterpriseBase.Infrastructure.Persistence;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<AppUser> Users => Set<AppUser>();
    public DbSet<AppRole> Roles => Set<AppRole>();
    public DbSet<AppPermission> Permissions => Set<AppPermission>();
    public DbSet<AppMenu> Menus => Set<AppMenu>();
    public DbSet<UserRole> UserRoles => Set<UserRole>();
    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();
    public DbSet<RoleMenu> RoleMenus => Set<RoleMenu>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    // Approval Workflow Engine & Sample Approvable Entity
    public DbSet<MenuApprovalStep> MenuApprovalSteps => Set<MenuApprovalStep>();
    public DbSet<ApprovalInstance> ApprovalInstances => Set<ApprovalInstance>();
    public DbSet<ApprovalInstanceStep> ApprovalInstanceSteps => Set<ApprovalInstanceStep>();
    public DbSet<ApprovalActionLog> ApprovalActionLogs => Set<ApprovalActionLog>();
    public DbSet<PurchaseRequest> PurchaseRequests => Set<PurchaseRequest>();

    // ProductMI Fase 1 — Cluster A: Reference & Market Data
    public DbSet<DocumentSequence> DocumentSequences => Set<DocumentSequence>();
    public DbSet<MiMasterValue> MiMasterValues => Set<MiMasterValue>();
    public DbSet<MiCurrency> MiCurrencies => Set<MiCurrency>();
    public DbSet<MiCurrencyRate> MiCurrencyRates => Set<MiCurrencyRate>();
    public DbSet<MiMarketHoliday> MiMarketHolidays => Set<MiMarketHoliday>();
    public DbSet<MiCompany> MiCompanies => Set<MiCompany>();
    public DbSet<MiDepartment> MiDepartments => Set<MiDepartment>();
    public DbSet<MiBank> MiBanks => Set<MiBank>();
    public DbSet<MiBankBranch> MiBankBranches => Set<MiBankBranch>();
    public DbSet<MiCounterpart> MiCounterparts => Set<MiCounterpart>();
    public DbSet<MiCounterpartCommission> MiCounterpartCommissions => Set<MiCounterpartCommission>();
    public DbSet<MiHolding> MiHoldings => Set<MiHolding>();
    public DbSet<MiIssuer> MiIssuers => Set<MiIssuer>();
    public DbSet<MiSector> MiSectors => Set<MiSector>();
    public DbSet<MiSubSector> MiSubSectors => Set<MiSubSector>();
    public DbSet<MiInstrumentUniverse> MiInstrumentUniverses => Set<MiInstrumentUniverse>();
    public DbSet<MiInstrument> MiInstruments => Set<MiInstrument>();
    public DbSet<MiInstrumentSyariah> MiInstrumentSyariahs => Set<MiInstrumentSyariah>();
    public DbSet<MiBenchmarkIndex> MiBenchmarkIndices => Set<MiBenchmarkIndex>();
    public DbSet<MiClosePrice> MiClosePrices => Set<MiClosePrice>();
    public DbSet<MiInternalClosePrice> MiInternalClosePrices => Set<MiInternalClosePrice>();
    public DbSet<MiAumMarket> MiAumMarkets => Set<MiAumMarket>();

    // ProductMI Fase 1 — Cluster B: Fund, Agent, Watchlist, Risk & Investor KYC
    public DbSet<MiFund> MiFunds => Set<MiFund>();
    public DbSet<MiFundCashAccount> MiFundCashAccounts => Set<MiFundCashAccount>();
    public DbSet<MiFundMultiShareClass> MiFundMultiShareClasses => Set<MiFundMultiShareClass>();
    public DbSet<MiAgent> MiAgents => Set<MiAgent>();
    public DbSet<MiAgentFeeRule> MiAgentFeeRules => Set<MiAgentFeeRule>();
    public DbSet<MiBlacklistEntry> MiBlacklistEntries => Set<MiBlacklistEntry>();
    public DbSet<MiRiskAppetiteTier> MiRiskAppetiteTiers => Set<MiRiskAppetiteTier>();
    public DbSet<MiRiskQuestionnaire> MiRiskQuestionnaires => Set<MiRiskQuestionnaire>();
    public DbSet<MiRiskQuestionOption> MiRiskQuestionOptions => Set<MiRiskQuestionOption>();
    public DbSet<MiFundRiskProfileRule> MiFundRiskProfileRules => Set<MiFundRiskProfileRule>();
    public DbSet<MiFundClient> MiFundClients => Set<MiFundClient>();
    public DbSet<MiFundClientIndividualProfile> MiFundClientIndividualProfiles => Set<MiFundClientIndividualProfile>();
    public DbSet<MiFundClientInstitutionProfile> MiFundClientInstitutionProfiles => Set<MiFundClientInstitutionProfile>();
    public DbSet<MiFundClientBankAccount> MiFundClientBankAccounts => Set<MiFundClientBankAccount>();
    public DbSet<MiFundClientBeneficialOwner> MiFundClientBeneficialOwners => Set<MiFundClientBeneficialOwner>();
    public DbSet<MiFundClientFamilyMember> MiFundClientFamilyMembers => Set<MiFundClientFamilyMember>();
    public DbSet<MiFundClientHeir> MiFundClientHeirs => Set<MiFundClientHeir>();
    public DbSet<MiFundClientShareholder> MiFundClientShareholders => Set<MiFundClientShareholder>();
    public DbSet<MiFundClientKeyPerson> MiFundClientKeyPersons => Set<MiFundClientKeyPerson>();
    public DbSet<MiFundClientAgentAssignment> MiFundClientAgentAssignments => Set<MiFundClientAgentAssignment>();
    public DbSet<MiFundClientDocument> MiFundClientDocuments => Set<MiFundClientDocument>();
    public DbSet<MiClientRiskAssessment> MiClientRiskAssessments => Set<MiClientRiskAssessment>();
    public DbSet<MiClientAmendmentSnapshot> MiClientAmendmentSnapshots => Set<MiClientAmendmentSnapshot>();

    // ProductMI Fase 2 — Cluster C: Unit Registry Core, APERD, Distributed Income, FCP & Reconcile
    public DbSet<MiRegularInstructionProject> MiRegularInstructionProjects => Set<MiRegularInstructionProject>();
    public DbSet<MiRegularInstruction> MiRegularInstructions => Set<MiRegularInstruction>();
    public DbSet<MiAperdImportBatch> MiAperdImportBatches => Set<MiAperdImportBatch>();
    public DbSet<MiAperdTransactionStaging> MiAperdTransactionStagings => Set<MiAperdTransactionStaging>();
    public DbSet<MiUnitTransaction> MiUnitTransactions => Set<MiUnitTransaction>();
    public DbSet<MiDistributedIncome> MiDistributedIncomes => Set<MiDistributedIncome>();
    public DbSet<MiDistributedIncomeAllocation> MiDistributedIncomeAllocations => Set<MiDistributedIncomeAllocation>();
    public DbSet<MiUnitClientPosition> MiUnitClientPositions => Set<MiUnitClientPosition>();
    public DbSet<MiUnitFeeSummary> MiUnitFeeSummaries => Set<MiUnitFeeSummary>();
    public DbSet<MiUnitReconcileBatch> MiUnitReconcileBatches => Set<MiUnitReconcileBatch>();
    public DbSet<MiUnitReconcileItem> MiUnitReconcileItems => Set<MiUnitReconcileItem>();

    // ProductMI Fase 3 — Cluster D: Front Office OMS, Dealing, Settlement, Corporate Actions & Risk Alerts
    public DbSet<MiFundExposureLimit> MiFundExposureLimits => Set<MiFundExposureLimit>();
    public DbSet<MiInvestmentOrder> MiInvestmentOrders => Set<MiInvestmentOrder>();
    public DbSet<MiOrderEquityDetail> MiOrderEquityDetails => Set<MiOrderEquityDetail>();
    public DbSet<MiOrderBondDetail> MiOrderBondDetails => Set<MiOrderBondDetail>();
    public DbSet<MiOrderTimeDepositDetail> MiOrderTimeDepositDetails => Set<MiOrderTimeDepositDetail>();
    public DbSet<MiOrderMutualFundDetail> MiOrderMutualFundDetails => Set<MiOrderMutualFundDetail>();
    public DbSet<MiInvestmentExecution> MiInvestmentExecutions => Set<MiInvestmentExecution>();
    public DbSet<MiInvestmentSettlement> MiInvestmentSettlements => Set<MiInvestmentSettlement>();
    public DbSet<MiCorporateAction> MiCorporateActions => Set<MiCorporateAction>();
    public DbSet<MiCorporateActionEntitlement> MiCorporateActionEntitlements => Set<MiCorporateActionEntitlement>();
    public DbSet<MiExercise> MiExercises => Set<MiExercise>();
    public DbSet<MiAssetMovement> MiAssetMovements => Set<MiAssetMovement>();
    public DbSet<MiHighRiskAlert> MiHighRiskAlerts => Set<MiHighRiskAlert>();
    public DbSet<MiAmlTransactionAlert> MiAmlTransactionAlerts => Set<MiAmlTransactionAlert>();

    // ProductMI Fase 4 — Cluster E: Fund Accounting, EOD Trails, Close NAV, Journals & TB Reconcile
    public DbSet<MiEodBatchRun> MiEodBatchRuns => Set<MiEodBatchRun>();
    public DbSet<MiPortfolioValuation> MiPortfolioValuations => Set<MiPortfolioValuation>();
    public DbSet<MiCloseNav> MiCloseNavs => Set<MiCloseNav>();
    public DbSet<MiChartOfAccountMapping> MiChartOfAccountMappings => Set<MiChartOfAccountMapping>();
    public DbSet<MiJournalHeader> MiJournalHeaders => Set<MiJournalHeader>();
    public DbSet<MiJournalLine> MiJournalLines => Set<MiJournalLine>();
    public DbSet<MiTbReconcileBatch> MiTbReconcileBatches => Set<MiTbReconcileBatch>();
    public DbSet<MiTbReconcileItem> MiTbReconcileItems => Set<MiTbReconcileItem>();
    public DbSet<MiTbReconcileLock> MiTbReconcileLocks => Set<MiTbReconcileLock>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.ApplyConfiguration(new AppUserConfiguration());
        modelBuilder.ApplyConfiguration(new AppRoleConfiguration());
        modelBuilder.ApplyConfiguration(new AppPermissionConfiguration());
        modelBuilder.ApplyConfiguration(new AppMenuConfiguration());
        modelBuilder.ApplyConfiguration(new UserRoleConfiguration());
        modelBuilder.ApplyConfiguration(new RolePermissionConfiguration());
        modelBuilder.ApplyConfiguration(new RoleMenuConfiguration());
        modelBuilder.ApplyConfiguration(new AuditLogConfiguration());

        modelBuilder.ApplyConfiguration(new MenuApprovalStepConfiguration());
        modelBuilder.ApplyConfiguration(new ApprovalInstanceConfiguration());
        modelBuilder.ApplyConfiguration(new ApprovalInstanceStepConfiguration());
        modelBuilder.ApplyConfiguration(new ApprovalActionLogConfiguration());
        modelBuilder.ApplyConfiguration(new PurchaseRequestConfiguration());

        modelBuilder.ApplyProductMiConfigurations();
        modelBuilder.ApplyProductMiPhase2Configurations();
        modelBuilder.ApplyProductMiPhase3Configurations();
        modelBuilder.ApplyProductMiPhase4Configurations();
    }
}

internal sealed class AppUserConfiguration : IEntityTypeConfiguration<AppUser>
{
    public void Configure(EntityTypeBuilder<AppUser> builder)
    {
        builder.ToTable("AppUsers");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Username).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Email).HasMaxLength(200).IsRequired();
        builder.Property(x => x.PasswordHash).HasMaxLength(500).IsRequired();
        builder.Property(x => x.FullName).HasMaxLength(200).IsRequired();
        builder.Property(x => x.JobTitle).HasMaxLength(150);
        builder.Property(x => x.PhoneNumber).HasMaxLength(50);
        builder.Property(x => x.AvatarUrl).HasMaxLength(500);
        builder.Property(x => x.RefreshToken).HasMaxLength(500);
        builder.HasIndex(x => x.Username).IsUnique();
        builder.HasIndex(x => x.Email).IsUnique();
        builder.HasQueryFilter(x => !x.IsDeleted);
    }
}

internal sealed class AppRoleConfiguration : IEntityTypeConfiguration<AppRole>
{
    public void Configure(EntityTypeBuilder<AppRole> builder)
    {
        builder.ToTable("AppRoles");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Code).HasMaxLength(80).IsRequired();
        builder.Property(x => x.Name).HasMaxLength(120).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(400);
        builder.Property(x => x.AccentColor).HasMaxLength(40);
        builder.HasIndex(x => x.Code).IsUnique();
        builder.HasQueryFilter(x => !x.IsDeleted);
    }
}

internal sealed class AppPermissionConfiguration : IEntityTypeConfiguration<AppPermission>
{
    public void Configure(EntityTypeBuilder<AppPermission> builder)
    {
        builder.ToTable("AppPermissions");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Code).HasMaxLength(150).IsRequired();
        builder.Property(x => x.Group).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Name).HasMaxLength(150).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(400);
        builder.Property(x => x.RequiredModule).HasMaxLength(100);
        builder.HasIndex(x => x.Code).IsUnique();
    }
}

internal sealed class AppMenuConfiguration : IEntityTypeConfiguration<AppMenu>
{
    public void Configure(EntityTypeBuilder<AppMenu> builder)
    {
        builder.ToTable("AppMenus");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Code).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Title).HasMaxLength(150).IsRequired();
        builder.Property(x => x.SectionTitle).HasMaxLength(100);
        builder.Property(x => x.Icon).HasMaxLength(100);
        builder.Property(x => x.RoutePath).HasMaxLength(250);
        builder.Property(x => x.PermissionCode).HasMaxLength(150);
        builder.Property(x => x.RequiredModule).HasMaxLength(100);
        builder.Property(x => x.BadgeText).HasMaxLength(50);
        builder.Property(x => x.BadgeColor).HasMaxLength(40);
        builder.HasIndex(x => x.Code).IsUnique();
        builder.HasOne(x => x.Parent)
            .WithMany(x => x.Children)
            .HasForeignKey(x => x.ParentId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasQueryFilter(x => !x.IsDeleted);
    }
}

internal sealed class UserRoleConfiguration : IEntityTypeConfiguration<UserRole>
{
    public void Configure(EntityTypeBuilder<UserRole> builder)
    {
        builder.ToTable("AppUserRoles");
        builder.HasKey(x => new { x.UserId, x.RoleId });
        builder.HasOne(x => x.User).WithMany(x => x.UserRoles).HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.Role).WithMany(x => x.UserRoles).HasForeignKey(x => x.RoleId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class RolePermissionConfiguration : IEntityTypeConfiguration<RolePermission>
{
    public void Configure(EntityTypeBuilder<RolePermission> builder)
    {
        builder.ToTable("AppRolePermissions");
        builder.HasKey(x => new { x.RoleId, x.PermissionId });
        builder.HasOne(x => x.Role).WithMany(x => x.RolePermissions).HasForeignKey(x => x.RoleId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.Permission).WithMany(x => x.RolePermissions).HasForeignKey(x => x.PermissionId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class RoleMenuConfiguration : IEntityTypeConfiguration<RoleMenu>
{
    public void Configure(EntityTypeBuilder<RoleMenu> builder)
    {
        builder.ToTable("AppRoleMenus");
        builder.HasKey(x => new { x.RoleId, x.MenuId });
        builder.HasOne(x => x.Role).WithMany(x => x.RoleMenus).HasForeignKey(x => x.RoleId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.Menu).WithMany(x => x.RoleMenus).HasForeignKey(x => x.MenuId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> builder)
    {
        builder.ToTable("AuditLogs");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.ClientCode).HasMaxLength(80).IsRequired();
        builder.Property(x => x.UserName).HasMaxLength(150);
        builder.Property(x => x.Action).HasMaxLength(50).IsRequired();
        builder.Property(x => x.EntityName).HasMaxLength(150).IsRequired();
        builder.Property(x => x.EntityId).HasMaxLength(150).IsRequired();
        builder.Property(x => x.AffectedColumns).HasMaxLength(1000);
        builder.Property(x => x.IpAddress).HasMaxLength(64);
        builder.HasIndex(x => x.CreatedAt);
        builder.HasIndex(x => x.EntityName);
    }
}

internal sealed class MenuApprovalStepConfiguration : IEntityTypeConfiguration<MenuApprovalStep>
{
    public void Configure(EntityTypeBuilder<MenuApprovalStep> builder)
    {
        builder.ToTable("MenuApprovalSteps");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.StepName).HasMaxLength(150).IsRequired();
        builder.HasIndex(x => new { x.MenuId, x.StepOrder }).IsUnique();
        builder.HasOne(x => x.Menu)
            .WithMany(m => m.ApprovalSteps)
            .HasForeignKey(x => x.MenuId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.ApproverRole)
            .WithMany()
            .HasForeignKey(x => x.ApproverRoleId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.ApproverUser)
            .WithMany()
            .HasForeignKey(x => x.ApproverUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class ApprovalInstanceConfiguration : IEntityTypeConfiguration<ApprovalInstance>
{
    public void Configure(EntityTypeBuilder<ApprovalInstance> builder)
    {
        builder.ToTable("ApprovalInstances");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.MenuCode).HasMaxLength(100).IsRequired();
        builder.Property(x => x.MenuTitle).HasMaxLength(150).IsRequired();
        builder.Property(x => x.EntityName).HasMaxLength(120).IsRequired();
        builder.Property(x => x.DocumentNumber).HasMaxLength(80).IsRequired();
        builder.Property(x => x.DocumentTitle).HasMaxLength(250).IsRequired();
        builder.Property(x => x.DocumentSummary).HasMaxLength(500);
        builder.Property(x => x.RoutePath).HasMaxLength(250);
        builder.Property(x => x.RequestedByName).HasMaxLength(180).IsRequired();
        builder.Property(x => x.CompletedByName).HasMaxLength(180);
        builder.Property(x => x.FinalRemarks).HasMaxLength(1000);
        builder.HasIndex(x => new { x.MenuCode, x.Status });
        builder.HasIndex(x => x.EntityId);
        builder.HasQueryFilter(x => !x.IsDeleted);
    }
}

internal sealed class ApprovalInstanceStepConfiguration : IEntityTypeConfiguration<ApprovalInstanceStep>
{
    public void Configure(EntityTypeBuilder<ApprovalInstanceStep> builder)
    {
        builder.ToTable("ApprovalInstanceSteps");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.StepName).HasMaxLength(150).IsRequired();
        builder.Property(x => x.ApproverRoleCode).HasMaxLength(80);
        builder.Property(x => x.ApproverRoleName).HasMaxLength(150);
        builder.Property(x => x.ApproverUserName).HasMaxLength(180);
        builder.Property(x => x.ActionByName).HasMaxLength(180);
        builder.Property(x => x.Comments).HasMaxLength(1000);
        builder.HasIndex(x => new { x.ApprovalInstanceId, x.StepOrder }).IsUnique();
        builder.HasOne(x => x.ApprovalInstance)
            .WithMany(i => i.Steps)
            .HasForeignKey(x => x.ApprovalInstanceId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class ApprovalActionLogConfiguration : IEntityTypeConfiguration<ApprovalActionLog>
{
    public void Configure(EntityTypeBuilder<ApprovalActionLog> builder)
    {
        builder.ToTable("ApprovalActionLogs");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.ActionType).HasMaxLength(50).IsRequired();
        builder.Property(x => x.ActorName).HasMaxLength(180).IsRequired();
        builder.Property(x => x.Comments).HasMaxLength(1000);
        builder.HasOne(x => x.ApprovalInstance)
            .WithMany(i => i.ActionLogs)
            .HasForeignKey(x => x.ApprovalInstanceId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class PurchaseRequestConfiguration : IEntityTypeConfiguration<PurchaseRequest>
{
    public void Configure(EntityTypeBuilder<PurchaseRequest> builder)
    {
        builder.ToTable("PurchaseRequests");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.DocumentNumber).HasMaxLength(80).IsRequired();
        builder.Property(x => x.Title).HasMaxLength(220).IsRequired();
        builder.Property(x => x.Department).HasMaxLength(120).IsRequired();
        builder.Property(x => x.VendorName).HasMaxLength(180).IsRequired();
        builder.Property(x => x.TotalAmount).HasPrecision(18, 2);
        builder.Property(x => x.Currency).HasMaxLength(10).IsRequired();
        builder.Property(x => x.Notes).HasMaxLength(1000);
        builder.Property(x => x.SubmittedBy).HasMaxLength(180);
        builder.Property(x => x.FinalizedBy).HasMaxLength(180);
        builder.Property(x => x.StatusRemarks).HasMaxLength(1000);
        builder.HasIndex(x => x.DocumentNumber).IsUnique();
        builder.HasIndex(x => x.ApprovalStatus);
        builder.HasQueryFilter(x => !x.IsDeleted);
    }
}
