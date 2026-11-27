using EnterpriseBase.Domain.Entities.ProductMi;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EnterpriseBase.Infrastructure.Persistence.Configurations;

public static class ProductMiPhase2ModelBuilderExtensions
{
    public static void ApplyProductMiPhase2Configurations(this ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfiguration(new MiRegularInstructionProjectConfiguration());
        modelBuilder.ApplyConfiguration(new MiRegularInstructionConfiguration());
        modelBuilder.ApplyConfiguration(new MiAperdImportBatchConfiguration());
        modelBuilder.ApplyConfiguration(new MiAperdTransactionStagingConfiguration());
        modelBuilder.ApplyConfiguration(new MiUnitTransactionConfiguration());
        modelBuilder.ApplyConfiguration(new MiDistributedIncomeConfiguration());
        modelBuilder.ApplyConfiguration(new MiDistributedIncomeAllocationConfiguration());
        modelBuilder.ApplyConfiguration(new MiUnitClientPositionConfiguration());
        modelBuilder.ApplyConfiguration(new MiUnitFeeSummaryConfiguration());
        modelBuilder.ApplyConfiguration(new MiUnitReconcileBatchConfiguration());
        modelBuilder.ApplyConfiguration(new MiUnitReconcileItemConfiguration());
    }
}

internal sealed class MiRegularInstructionProjectConfiguration : IEntityTypeConfiguration<MiRegularInstructionProject>
{
    public void Configure(EntityTypeBuilder<MiRegularInstructionProject> builder)
    {
        builder.ToTable("MST_RegularInstructionProject");
        ProductMiModelBuilderExtensions.ConfigureApprovable(builder);
        builder.Property(x => x.ProjectCode).HasMaxLength(50).IsRequired();
        builder.Property(x => x.Name).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(500);
        builder.HasOne(x => x.Bank).WithMany().HasForeignKey(x => x.BankId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => x.ProjectCode).IsUnique().HasFilter("[IsDeleted] = 0");
    }
}

internal sealed class MiRegularInstructionConfiguration : IEntityTypeConfiguration<MiRegularInstruction>
{
    public void Configure(EntityTypeBuilder<MiRegularInstruction> builder)
    {
        builder.ToTable("MST_RegularInstruction");
        ProductMiModelBuilderExtensions.ConfigureApprovable(builder);
        builder.Property(x => x.TransactionType).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.GrossAmount).HasPrecision(22, 4);
        builder.Property(x => x.FeeType).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.FeeValue).HasPrecision(22, 4);
        builder.Property(x => x.NetAmount).HasPrecision(22, 4);
        builder.Property(x => x.Notes).HasMaxLength(500);
        builder.HasOne(x => x.FundClient).WithMany().HasForeignKey(x => x.FundClientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Fund).WithMany().HasForeignKey(x => x.FundId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.FundCashAccount).WithMany().HasForeignKey(x => x.FundCashAccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Project).WithMany(p => p.Instructions).HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class MiAperdImportBatchConfiguration : IEntityTypeConfiguration<MiAperdImportBatch>
{
    public void Configure(EntityTypeBuilder<MiAperdImportBatch> builder)
    {
        builder.ToTable("TRX_AperdImportBatch");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.BatchNumber).HasMaxLength(60).IsRequired();
        builder.Property(x => x.SellingAgentCode).HasMaxLength(60).IsRequired();
        builder.Property(x => x.FileName).HasMaxLength(250);
        builder.Property(x => x.Notes).HasMaxLength(500);
        builder.HasIndex(x => x.BatchNumber).IsUnique().HasFilter("[IsDeleted] = 0");
        builder.HasQueryFilter(x => !x.IsDeleted);
    }
}

internal sealed class MiAperdTransactionStagingConfiguration : IEntityTypeConfiguration<MiAperdTransactionStaging>
{
    public void Configure(EntityTypeBuilder<MiAperdTransactionStaging> builder)
    {
        builder.ToTable("TRX_AperdTransactionStaging");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.SellingAgentCode).HasMaxLength(60).IsRequired();
        builder.Property(x => x.SaReferenceNo).HasMaxLength(100).IsRequired();
        builder.Property(x => x.ReferenceNo).HasMaxLength(100);
        builder.Property(x => x.FundCode).HasMaxLength(60).IsRequired();
        builder.Property(x => x.CounterpartFundCode).HasMaxLength(60);
        builder.Property(x => x.ClientSid).HasMaxLength(50);
        builder.Property(x => x.IfuaNo).HasMaxLength(50);
        builder.Property(x => x.TransactionType).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.GrossAmount).HasPrecision(22, 4);
        builder.Property(x => x.FeePct).HasPrecision(9, 4);
        builder.Property(x => x.FeeAmount).HasPrecision(22, 4);
        builder.Property(x => x.NetAmount).HasPrecision(22, 4);
        builder.Property(x => x.UnitAmount).HasPrecision(24, 10);
        builder.Property(x => x.PaymentStatus).HasMaxLength(30).IsRequired();
        builder.Property(x => x.ProcessingStatus).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.ValidationError).HasMaxLength(600);
        builder.HasOne(x => x.Batch).WithMany(b => b.Rows).HasForeignKey(x => x.BatchId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.ResolvedFund).WithMany().HasForeignKey(x => x.ResolvedFundId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.ResolvedFundClient).WithMany().HasForeignKey(x => x.ResolvedFundClientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.SellingAgentCode, x.SaReferenceNo });
        builder.HasQueryFilter(x => !x.IsDeleted);
    }
}

internal sealed class MiUnitTransactionConfiguration : IEntityTypeConfiguration<MiUnitTransaction>
{
    public void Configure(EntityTypeBuilder<MiUnitTransaction> builder)
    {
        builder.ToTable("TRX_UnitTransaction");
        ProductMiModelBuilderExtensions.ConfigureApprovable(builder);
        builder.Property(x => x.TransactionType).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.TransactionChannel).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.InputMode).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.FeeType).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.FeeCalculationType).HasConversion<string>().HasMaxLength(20).IsRequired();

        builder.Property(x => x.GrossAmount).HasPrecision(22, 4);
        builder.Property(x => x.FeePct).HasPrecision(9, 4);
        builder.Property(x => x.FeeAmount).HasPrecision(22, 4);
        builder.Property(x => x.TaxAmount).HasPrecision(22, 4);
        builder.Property(x => x.NetAmount).HasPrecision(22, 4);
        builder.Property(x => x.TotalCashAmount).HasPrecision(22, 4);
        builder.Property(x => x.NavPerUnit).HasPrecision(24, 10);
        builder.Property(x => x.EstimatedUnits).HasPrecision(24, 10);
        builder.Property(x => x.SettledUnits).HasPrecision(24, 10);

        builder.Property(x => x.PaymentMethod).HasMaxLength(50);
        builder.Property(x => x.TransferType).HasMaxLength(50);
        builder.Property(x => x.TransferDirection).HasMaxLength(10);
        builder.Property(x => x.SinvestReference).HasMaxLength(100);
        builder.Property(x => x.Description).HasMaxLength(500);
        builder.Property(x => x.BreachReason).HasMaxLength(1000);
        builder.Property(x => x.TransactionSubType).HasMaxLength(30).IsRequired().HasDefaultValue("Ordinary");
        builder.Property(x => x.PostingStatus).HasConversion<string>().HasMaxLength(20).IsRequired().HasDefaultValue(MiPostingStatus.Draft);
        builder.Property(x => x.PostedBy).HasMaxLength(150);
        builder.Property(x => x.RevisedBy).HasMaxLength(150);

        builder.HasOne(x => x.Fund).WithMany().HasForeignKey(x => x.FundId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.FundCashAccount).WithMany().HasForeignKey(x => x.FundCashAccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.CounterpartFund).WithMany().HasForeignKey(x => x.CounterpartFundId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.CounterpartCashAccount).WithMany().HasForeignKey(x => x.CounterpartCashAccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.FundClient).WithMany().HasForeignKey(x => x.FundClientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.CounterpartClient).WithMany().HasForeignKey(x => x.CounterpartClientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.ClientBankAccount).WithMany().HasForeignKey(x => x.ClientBankAccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Agent).WithMany().HasForeignKey(x => x.AgentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Currency).WithMany().HasForeignKey(x => x.CurrencyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.DistributedIncome).WithMany().HasForeignKey(x => x.DistributedIncomeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.RegularInstruction).WithMany().HasForeignKey(x => x.RegularInstructionId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.NavDate, x.FundId, x.TransactionType });
        builder.HasIndex(x => new { x.FundClientId, x.NavDate });
        builder.HasIndex(x => x.LinkedSwitchPairId);
        builder.HasIndex(x => x.TransferGroupId);
        builder.HasIndex(x => x.DistributedIncomeId);
        builder.HasIndex(x => new { x.SinvestReference, x.NavDate });
    }
}

internal sealed class MiDistributedIncomeConfiguration : IEntityTypeConfiguration<MiDistributedIncome>
{
    public void Configure(EntityTypeBuilder<MiDistributedIncome> builder)
    {
        builder.ToTable("TRX_DistributedIncome");
        ProductMiModelBuilderExtensions.ConfigureApprovable(builder);
        builder.Property(x => x.DistributionPolicyType).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.DistributionMode).HasMaxLength(30).IsRequired().HasDefaultValue("Confirmed");
        builder.Property(x => x.CalculationBasis).HasMaxLength(30).IsRequired().HasDefaultValue("PerUnit");
        builder.Property(x => x.PostingStatus).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.NavPerUnit).HasPrecision(24, 10);
        builder.Property(x => x.EligibleUnitPosition).HasPrecision(24, 10);
        builder.Property(x => x.TotalCashAmount).HasPrecision(22, 4);
        builder.Property(x => x.IncomePerUnit).HasPrecision(24, 10);
        builder.Property(x => x.CashThresholdAmount).HasPrecision(22, 4);
        builder.Property(x => x.PostedBy).HasMaxLength(150);
        builder.Property(x => x.RevisedBy).HasMaxLength(150);
        builder.Property(x => x.Notes).HasMaxLength(500);
        builder.HasOne(x => x.Fund).WithMany().HasForeignKey(x => x.FundId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.FundId, x.CumDate });
    }
}

internal sealed class MiDistributedIncomeAllocationConfiguration : IEntityTypeConfiguration<MiDistributedIncomeAllocation>
{
    public void Configure(EntityTypeBuilder<MiDistributedIncomeAllocation> builder)
    {
        builder.ToTable("TRX_DistributedIncomeAllocation");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.EligibleUnits).HasPrecision(24, 10);
        builder.Property(x => x.GrossIncomeAmount).HasPrecision(22, 4);
        builder.Property(x => x.TaxAmount).HasPrecision(22, 4);
        builder.Property(x => x.NetIncomeAmount).HasPrecision(22, 4);
        builder.Property(x => x.PayoutMode).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.ReinvestedUnits).HasPrecision(24, 10);
        builder.HasOne(x => x.DistributedIncome).WithMany(d => d.Allocations).HasForeignKey(x => x.DistributedIncomeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.FundClient).WithMany().HasForeignKey(x => x.FundClientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasQueryFilter(x => !x.IsDeleted);
    }
}

internal sealed class MiUnitClientPositionConfiguration : IEntityTypeConfiguration<MiUnitClientPosition>
{
    public void Configure(EntityTypeBuilder<MiUnitClientPosition> builder)
    {
        builder.ToTable("TRX_UnitClientPosition");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.PositionScope).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.OpeningUnits).HasPrecision(24, 10);
        builder.Property(x => x.SubscriptionUnits).HasPrecision(24, 10);
        builder.Property(x => x.RedemptionUnits).HasPrecision(24, 10);
        builder.Property(x => x.SwitchInUnits).HasPrecision(24, 10);
        builder.Property(x => x.SwitchOutUnits).HasPrecision(24, 10);
        builder.Property(x => x.DividendUnits).HasPrecision(24, 10);
        builder.Property(x => x.ClosingUnits).HasPrecision(24, 10);
        builder.Property(x => x.NavPerUnit).HasPrecision(24, 10);
        builder.Property(x => x.MarketValue).HasPrecision(22, 4);
        builder.Property(x => x.AverageUnitCostNav).HasPrecision(24, 10);
        builder.Property(x => x.BatchTag).HasMaxLength(80);
        builder.HasOne(x => x.Fund).WithMany().HasForeignKey(x => x.FundId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.FundClient).WithMany().HasForeignKey(x => x.FundClientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.PositionDate, x.FundId, x.FundClientId, x.PositionScope }).IsUnique().HasFilter("[IsDeleted] = 0");
        builder.HasQueryFilter(x => !x.IsDeleted);
    }
}

internal sealed class MiUnitFeeSummaryConfiguration : IEntityTypeConfiguration<MiUnitFeeSummary>
{
    public void Configure(EntityTypeBuilder<MiUnitFeeSummary> builder)
    {
        builder.ToTable("TRX_UnitFeeSummary");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.ClosingUnits).HasPrecision(24, 10);
        builder.Property(x => x.AumValue).HasPrecision(22, 4);
        builder.Property(x => x.ManagementFeePct).HasPrecision(9, 4);
        builder.Property(x => x.ManagementFeeAmount).HasPrecision(22, 4);
        builder.Property(x => x.SharingFeePct).HasPrecision(9, 4);
        builder.Property(x => x.SharingFeeAmount).HasPrecision(22, 4);
        builder.Property(x => x.FeeScope).HasMaxLength(20).IsRequired().HasDefaultValue("Direct");
        builder.Property(x => x.DscFeePct).HasPrecision(9, 4);
        builder.Property(x => x.DscFeeAmount).HasPrecision(22, 4);
        builder.Property(x => x.BatchTag).HasMaxLength(80);
        builder.HasOne(x => x.Fund).WithMany().HasForeignKey(x => x.FundId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.FundClient).WithMany().HasForeignKey(x => x.FundClientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Agent).WithMany().HasForeignKey(x => x.AgentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.PositionDate, x.FundId, x.FundClientId });
        builder.HasQueryFilter(x => !x.IsDeleted);
    }
}

internal sealed class MiUnitReconcileBatchConfiguration : IEntityTypeConfiguration<MiUnitReconcileBatch>
{
    public void Configure(EntityTypeBuilder<MiUnitReconcileBatch> builder)
    {
        builder.ToTable("TRX_UnitReconcileBatch");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.BatchNumber).HasMaxLength(60).IsRequired();
        builder.Property(x => x.SourceType).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.Notes).HasMaxLength(500);
        builder.HasIndex(x => x.BatchNumber).IsUnique().HasFilter("[IsDeleted] = 0");
        builder.HasQueryFilter(x => !x.IsDeleted);
    }
}

internal sealed class MiUnitReconcileItemConfiguration : IEntityTypeConfiguration<MiUnitReconcileItem>
{
    public void Configure(EntityTypeBuilder<MiUnitReconcileItem> builder)
    {
        builder.ToTable("TRX_UnitReconcileItem");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.ExternalAccountRef).HasMaxLength(80);
        builder.Property(x => x.InternalUnits).HasPrecision(24, 10);
        builder.Property(x => x.ExternalUnits).HasPrecision(24, 10);
        builder.Property(x => x.VarianceUnits).HasPrecision(24, 10);
        builder.Property(x => x.AdjustmentUnits).HasPrecision(24, 10);
        builder.Property(x => x.MatchStatus).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.AdjustmentRemarks).HasMaxLength(500);
        builder.Property(x => x.AdjustedBy).HasMaxLength(150);
        builder.HasOne(x => x.Batch).WithMany(b => b.Items).HasForeignKey(x => x.BatchId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Fund).WithMany().HasForeignKey(x => x.FundId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.FundClient).WithMany().HasForeignKey(x => x.FundClientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasQueryFilter(x => !x.IsDeleted);
    }
}
