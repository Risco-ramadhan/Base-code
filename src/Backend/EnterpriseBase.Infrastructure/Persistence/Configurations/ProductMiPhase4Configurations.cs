using EnterpriseBase.Domain.Entities.ProductMi;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EnterpriseBase.Infrastructure.Persistence.Configurations;

public static class ProductMiPhase4ModelBuilderExtensions
{
    public static void ApplyProductMiPhase4Configurations(this ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfiguration(new MiEodBatchRunConfiguration());
        modelBuilder.ApplyConfiguration(new MiPortfolioValuationConfiguration());
        modelBuilder.ApplyConfiguration(new MiCloseNavConfiguration());
        modelBuilder.ApplyConfiguration(new MiChartOfAccountMappingConfiguration());
        modelBuilder.ApplyConfiguration(new MiJournalHeaderConfiguration());
        modelBuilder.ApplyConfiguration(new MiJournalLineConfiguration());
        modelBuilder.ApplyConfiguration(new MiTbReconcileBatchConfiguration());
        modelBuilder.ApplyConfiguration(new MiTbReconcileItemConfiguration());
        modelBuilder.ApplyConfiguration(new MiTbReconcileLockConfiguration());
    }
}

internal sealed class MiEodBatchRunConfiguration : IEntityTypeConfiguration<MiEodBatchRun>
{
    public void Configure(EntityTypeBuilder<MiEodBatchRun> builder)
    {
        builder.ToTable("TRX_EodBatchRun");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.BatchNumber).HasMaxLength(60).IsRequired();
        builder.Property(x => x.BatchScope).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.RunStatus).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.VoidReason).HasMaxLength(500);
        builder.Property(x => x.VoidedBy).HasMaxLength(150);
        builder.HasOne(x => x.Fund).WithMany().HasForeignKey(x => x.FundId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => x.BatchNumber).IsUnique().HasFilter("[IsDeleted] = 0");
        builder.HasIndex(x => new { x.ValuationDate, x.FundId });
        builder.HasQueryFilter(x => !x.IsDeleted);
    }
}

internal sealed class MiPortfolioValuationConfiguration : IEntityTypeConfiguration<MiPortfolioValuation>
{
    public void Configure(EntityTypeBuilder<MiPortfolioValuation> builder)
    {
        builder.ToTable("TRX_PortfolioValuation");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.HoldingUnits).HasPrecision(24, 10);
        builder.Property(x => x.AvgCostPrice).HasPrecision(24, 10);
        builder.Property(x => x.AvgFxRate).HasPrecision(24, 10);
        builder.Property(x => x.MarketClosePrice).HasPrecision(24, 10);
        builder.Property(x => x.MarketValueBase).HasPrecision(22, 4);
        builder.Property(x => x.UnrealizedGainLoss).HasPrecision(22, 4);
        builder.Property(x => x.AccruedCouponOrInterest).HasPrecision(22, 4);
        builder.HasOne(x => x.EodBatchRun).WithMany().HasForeignKey(x => x.EodBatchRunId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Fund).WithMany().HasForeignKey(x => x.FundId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Instrument).WithMany().HasForeignKey(x => x.InstrumentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.ValuationDate, x.FundId, x.InstrumentId });
        builder.HasQueryFilter(x => !x.IsDeleted);
    }
}

internal sealed class MiCloseNavConfiguration : IEntityTypeConfiguration<MiCloseNav>
{
    public void Configure(EntityTypeBuilder<MiCloseNav> builder)
    {
        builder.ToTable("TRX_CloseNav");
        ProductMiModelBuilderExtensions.ConfigureApprovable(builder);
        builder.Property(x => x.TotalAssets).HasPrecision(22, 4);
        builder.Property(x => x.TotalLiabilities).HasPrecision(22, 4);
        builder.Property(x => x.NetAssetValue).HasPrecision(22, 4);
        builder.Property(x => x.OutstandingUnits).HasPrecision(24, 10);
        builder.Property(x => x.NavPerUnit).HasPrecision(24, 10);
        builder.Property(x => x.NavSource).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.Notes).HasMaxLength(500);
        builder.HasOne(x => x.EodBatchRun).WithMany().HasForeignKey(x => x.EodBatchRunId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Fund).WithMany().HasForeignKey(x => x.FundId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.NavDate, x.FundId });
    }
}

internal sealed class MiChartOfAccountMappingConfiguration : IEntityTypeConfiguration<MiChartOfAccountMapping>
{
    public void Configure(EntityTypeBuilder<MiChartOfAccountMapping> builder)
    {
        builder.ToTable("MST_ChartOfAccountMapping");
        ProductMiModelBuilderExtensions.ConfigureApprovable(builder);
        builder.Property(x => x.CustodianAccountCode).HasMaxLength(60).IsRequired();
        builder.Property(x => x.CustodianAccountName).HasMaxLength(200).IsRequired();
        builder.Property(x => x.InternalAccountCode).HasMaxLength(60).IsRequired();
        builder.Property(x => x.InternalAccountName).HasMaxLength(200).IsRequired();
        builder.Property(x => x.NormalBalance).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.ToleranceAmount).HasPrecision(22, 4);
        builder.Property(x => x.JournalEventCode).HasConversion<string>().HasMaxLength(30);
        builder.HasOne(x => x.CustodianBank).WithMany().HasForeignKey(x => x.CustodianBankId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.CustodianBankId, x.CustodianAccountCode, x.InternalAccountCode });
    }
}

internal sealed class MiJournalHeaderConfiguration : IEntityTypeConfiguration<MiJournalHeader>
{
    public void Configure(EntityTypeBuilder<MiJournalHeader> builder)
    {
        builder.ToTable("TRX_JournalHeader");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.JournalNumber).HasMaxLength(60).IsRequired();
        builder.Property(x => x.JournalEventCode).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.SourceEntityType).HasMaxLength(60);
        builder.Property(x => x.Description).HasMaxLength(500).IsRequired();
        builder.Property(x => x.TotalDebit).HasPrecision(22, 4);
        builder.Property(x => x.TotalCredit).HasPrecision(22, 4);
        builder.HasOne(x => x.EodBatchRun).WithMany().HasForeignKey(x => x.EodBatchRunId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Fund).WithMany().HasForeignKey(x => x.FundId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => x.JournalNumber).IsUnique().HasFilter("[IsDeleted] = 0");
        builder.HasIndex(x => new { x.PostingDate, x.FundId });
        builder.HasQueryFilter(x => !x.IsDeleted);
    }
}

internal sealed class MiJournalLineConfiguration : IEntityTypeConfiguration<MiJournalLine>
{
    public void Configure(EntityTypeBuilder<MiJournalLine> builder)
    {
        builder.ToTable("TRX_JournalLine");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.InternalAccountCode).HasMaxLength(60).IsRequired();
        builder.Property(x => x.AccountName).HasMaxLength(200).IsRequired();
        builder.Property(x => x.DebitAmount).HasPrecision(22, 4);
        builder.Property(x => x.CreditAmount).HasPrecision(22, 4);
        builder.Property(x => x.FxRate).HasPrecision(24, 10);
        builder.Property(x => x.BaseAmount).HasPrecision(22, 4);
        builder.HasOne(x => x.JournalHeader).WithMany(h => h.Lines).HasForeignKey(x => x.JournalHeaderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Currency).WithMany().HasForeignKey(x => x.CurrencyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.JournalHeaderId, x.LineNo });
    }
}

internal sealed class MiTbReconcileBatchConfiguration : IEntityTypeConfiguration<MiTbReconcileBatch>
{
    public void Configure(EntityTypeBuilder<MiTbReconcileBatch> builder)
    {
        builder.ToTable("TRX_TbReconcileBatch");
        ProductMiModelBuilderExtensions.ConfigureApprovable(builder);
        builder.Property(x => x.Notes).HasMaxLength(500);
        builder.HasOne(x => x.CustodianBank).WithMany().HasForeignKey(x => x.CustodianBankId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Fund).WithMany().HasForeignKey(x => x.FundId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.ValueDate, x.FundId });
    }
}

internal sealed class MiTbReconcileItemConfiguration : IEntityTypeConfiguration<MiTbReconcileItem>
{
    public void Configure(EntityTypeBuilder<MiTbReconcileItem> builder)
    {
        builder.ToTable("TRX_TbReconcileItem");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.InternalAccountCode).HasMaxLength(60).IsRequired();
        builder.Property(x => x.AccountName).HasMaxLength(200).IsRequired();
        builder.Property(x => x.CustodianAccountCode).HasMaxLength(60);
        builder.Property(x => x.GlBalance).HasPrecision(22, 4);
        builder.Property(x => x.BkBalance).HasPrecision(22, 4);
        builder.Property(x => x.Variance).HasPrecision(22, 4);
        builder.Property(x => x.ToleranceAmount).HasPrecision(22, 4);
        builder.Property(x => x.MatchStatus).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.HasOne(x => x.Batch).WithMany(b => b.Items).HasForeignKey(x => x.BatchId).OnDelete(DeleteBehavior.Restrict);
        builder.HasQueryFilter(x => !x.IsDeleted);
    }
}

internal sealed class MiTbReconcileLockConfiguration : IEntityTypeConfiguration<MiTbReconcileLock>
{
    public void Configure(EntityTypeBuilder<MiTbReconcileLock> builder)
    {
        builder.ToTable("TRX_TbReconcileLock");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.LockedBy).HasMaxLength(150);
        builder.Property(x => x.UnlockedBy).HasMaxLength(150);
        builder.Property(x => x.Remarks).HasMaxLength(500);
        builder.HasOne(x => x.Fund).WithMany().HasForeignKey(x => x.FundId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.ValueDate, x.FundId }).IsUnique().HasFilter("[IsDeleted] = 0");
        builder.HasQueryFilter(x => !x.IsDeleted);
    }
}
