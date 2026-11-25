using EnterpriseBase.Domain.Entities.ProductMi;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EnterpriseBase.Infrastructure.Persistence.Configurations;

public static class ProductMiPhase3ModelBuilderExtensions
{
    public static void ApplyProductMiPhase3Configurations(this ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfiguration(new MiFundExposureLimitConfiguration());
        modelBuilder.ApplyConfiguration(new MiInvestmentOrderConfiguration());
        modelBuilder.ApplyConfiguration(new MiOrderEquityDetailConfiguration());
        modelBuilder.ApplyConfiguration(new MiOrderBondDetailConfiguration());
        modelBuilder.ApplyConfiguration(new MiOrderTimeDepositDetailConfiguration());
        modelBuilder.ApplyConfiguration(new MiOrderMutualFundDetailConfiguration());
        modelBuilder.ApplyConfiguration(new MiInvestmentExecutionConfiguration());
        modelBuilder.ApplyConfiguration(new MiInvestmentSettlementConfiguration());
        modelBuilder.ApplyConfiguration(new MiCorporateActionConfiguration());
        modelBuilder.ApplyConfiguration(new MiCorporateActionEntitlementConfiguration());
        modelBuilder.ApplyConfiguration(new MiExerciseConfiguration());
        modelBuilder.ApplyConfiguration(new MiAssetMovementConfiguration());
        modelBuilder.ApplyConfiguration(new MiHighRiskAlertConfiguration());
        modelBuilder.ApplyConfiguration(new MiAmlTransactionAlertConfiguration());
    }
}

internal sealed class MiFundExposureLimitConfiguration : IEntityTypeConfiguration<MiFundExposureLimit>
{
    public void Configure(EntityTypeBuilder<MiFundExposureLimit> builder)
    {
        builder.ToTable("MST_FundExposureLimit");
        ProductMiModelBuilderExtensions.ConfigureApprovable(builder);
        builder.Property(x => x.RuleCategory).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.TargetCode).HasMaxLength(60).IsRequired();
        builder.Property(x => x.MinRating).HasMaxLength(20);
        builder.Property(x => x.MinPct).HasPrecision(9, 4);
        builder.Property(x => x.MaxPct).HasPrecision(9, 4);
        builder.Property(x => x.Notes).HasMaxLength(500);
        builder.HasOne(x => x.Fund).WithMany().HasForeignKey(x => x.FundId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class MiInvestmentOrderConfiguration : IEntityTypeConfiguration<MiInvestmentOrder>
{
    public void Configure(EntityTypeBuilder<MiInvestmentOrder> builder)
    {
        builder.ToTable("TRX_InvestmentOrder");
        ProductMiModelBuilderExtensions.ConfigureApprovable(builder);
        builder.Property(x => x.InstrumentGroup).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.OrderAction).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.InputMethod).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.DealingStatus).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.SettlementStatus).HasConversion<string>().HasMaxLength(20).IsRequired();

        builder.Property(x => x.OrderQuantity).HasPrecision(24, 10);
        builder.Property(x => x.TargetPrice).HasPrecision(24, 10);
        builder.Property(x => x.OrderGrossAmount).HasPrecision(22, 4);
        builder.Property(x => x.CashAvailableSnapshot).HasPrecision(22, 4);
        builder.Property(x => x.AumNettSnapshot).HasPrecision(22, 4);
        builder.Property(x => x.BreachNotes).HasMaxLength(600);
        builder.Property(x => x.Remarks).HasMaxLength(500);

        builder.HasOne(x => x.Fund).WithMany().HasForeignKey(x => x.FundId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.FundCashAccount).WithMany().HasForeignKey(x => x.FundCashAccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Instrument).WithMany().HasForeignKey(x => x.InstrumentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Currency).WithMany().HasForeignKey(x => x.CurrencyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.OrderDate, x.FundId, x.InstrumentGroup });
    }
}

internal sealed class MiOrderEquityDetailConfiguration : IEntityTypeConfiguration<MiOrderEquityDetail>
{
    public void Configure(EntityTypeBuilder<MiOrderEquityDetail> builder)
    {
        builder.ToTable("TRX_OrderEquityDetail");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.OrderLots).HasPrecision(24, 10);
        builder.Property(x => x.BoardType).HasConversion<string>().HasMaxLength(10).IsRequired();
        builder.Property(x => x.FxRate).HasPrecision(24, 10);
        builder.HasOne(x => x.InvestmentOrder).WithOne(o => o.EquityDetail).HasForeignKey<MiOrderEquityDetail>(x => x.InvestmentOrderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.FxCurrency).WithMany().HasForeignKey(x => x.FxCurrencyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.IndicativeBroker).WithMany().HasForeignKey(x => x.IndicativeBrokerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => x.InvestmentOrderId).IsUnique();
    }
}

internal sealed class MiOrderBondDetailConfiguration : IEntityTypeConfiguration<MiOrderBondDetail>
{
    public void Configure(EntityTypeBuilder<MiOrderBondDetail> builder)
    {
        builder.ToTable("TRX_OrderBondDetail");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.BondSubType).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.NominalAmount).HasPrecision(22, 4);
        builder.Property(x => x.CleanPrice).HasPrecision(24, 10);
        builder.Property(x => x.YieldPct).HasPrecision(9, 4);
        builder.Property(x => x.AccruedInterest).HasPrecision(22, 4);
        builder.HasOne(x => x.InvestmentOrder).WithOne(o => o.BondDetail).HasForeignKey<MiOrderBondDetail>(x => x.InvestmentOrderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.CounterpartFund).WithMany().HasForeignKey(x => x.CounterpartFundId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => x.InvestmentOrderId).IsUnique();
    }
}

internal sealed class MiOrderTimeDepositDetailConfiguration : IEntityTypeConfiguration<MiOrderTimeDepositDetail>
{
    public void Configure(EntityTypeBuilder<MiOrderTimeDepositDetail> builder)
    {
        builder.ToTable("TRX_OrderTimeDepositDetail");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.PrincipalAmount).HasPrecision(22, 4);
        builder.Property(x => x.InterestRatePct).HasPrecision(9, 4);
        builder.Property(x => x.InterestDaysBasis).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.InterestPaymentType).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.AmountToTransfer).HasPrecision(22, 4);
        builder.HasOne(x => x.InvestmentOrder).WithOne(o => o.TimeDepositDetail).HasForeignKey<MiOrderTimeDepositDetail>(x => x.InvestmentOrderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Bank).WithMany().HasForeignKey(x => x.BankId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.BankBranch).WithMany().HasForeignKey(x => x.BankBranchId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => x.InvestmentOrderId).IsUnique();
    }
}

internal sealed class MiOrderMutualFundDetailConfiguration : IEntityTypeConfiguration<MiOrderMutualFundDetail>
{
    public void Configure(EntityTypeBuilder<MiOrderMutualFundDetail> builder)
    {
        builder.ToTable("TRX_OrderMutualFundDetail");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.EstimatedNav).HasPrecision(24, 10);
        builder.Property(x => x.EstimatedUnits).HasPrecision(24, 10);
        builder.Property(x => x.FeePct).HasPrecision(9, 4);
        builder.Property(x => x.FeeAmount).HasPrecision(22, 4);
        builder.HasOne(x => x.InvestmentOrder).WithOne(o => o.MutualFundDetail).HasForeignKey<MiOrderMutualFundDetail>(x => x.InvestmentOrderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => x.InvestmentOrderId).IsUnique();
    }
}

internal sealed class MiInvestmentExecutionConfiguration : IEntityTypeConfiguration<MiInvestmentExecution>
{
    public void Configure(EntityTypeBuilder<MiInvestmentExecution> builder)
    {
        builder.ToTable("TRX_InvestmentExecution");
        ProductMiModelBuilderExtensions.ConfigureApprovable(builder);
        builder.Property(x => x.DonePrice).HasPrecision(24, 10);
        builder.Property(x => x.DoneLot).HasPrecision(24, 10);
        builder.Property(x => x.DoneVolume).HasPrecision(24, 10);
        builder.Property(x => x.PrincipalAmount).HasPrecision(22, 4);
        builder.Property(x => x.AcqPrice).HasPrecision(24, 10);
        builder.Property(x => x.AcqVolume).HasPrecision(24, 10);
        builder.Property(x => x.CommissionAmount).HasPrecision(22, 4);
        builder.Property(x => x.LevyAmount).HasPrecision(22, 4);
        builder.Property(x => x.KpeiAmount).HasPrecision(22, 4);
        builder.Property(x => x.VatAmount).HasPrecision(22, 4);
        builder.Property(x => x.WhtAmount).HasPrecision(22, 4);
        builder.Property(x => x.CapitalGainTaxAmount).HasPrecision(22, 4);
        builder.Property(x => x.NetProceeds).HasPrecision(22, 4);
        builder.Property(x => x.BrokerReference).HasMaxLength(100);

        builder.HasOne(x => x.InvestmentOrder).WithMany(o => o.Executions).HasForeignKey(x => x.InvestmentOrderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Counterpart).WithMany().HasForeignKey(x => x.CounterpartId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.CounterpartCommission).WithMany().HasForeignKey(x => x.CounterpartCommissionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => x.DealDate);
    }
}

internal sealed class MiInvestmentSettlementConfiguration : IEntityTypeConfiguration<MiInvestmentSettlement>
{
    public void Configure(EntityTypeBuilder<MiInvestmentSettlement> builder)
    {
        builder.ToTable("TRX_InvestmentSettlement");
        ProductMiModelBuilderExtensions.ConfigureApprovable(builder);
        builder.Property(x => x.SettlementMode).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.SettlementStatus).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.SettlementAmount).HasPrecision(22, 4);
        builder.Property(x => x.SettlementReference).HasMaxLength(100);
        builder.Property(x => x.Notes).HasMaxLength(500);
        builder.HasOne(x => x.InvestmentExecution).WithMany(e => e.Settlements).HasForeignKey(x => x.InvestmentExecutionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.FundCashAccount).WithMany().HasForeignKey(x => x.FundCashAccountId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class MiCorporateActionConfiguration : IEntityTypeConfiguration<MiCorporateAction>
{
    public void Configure(EntityTypeBuilder<MiCorporateAction> builder)
    {
        builder.ToTable("TRX_CorporateAction");
        ProductMiModelBuilderExtensions.ConfigureApprovable(builder);
        builder.Property(x => x.ActionType).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.RatioNumerator).HasPrecision(18, 6);
        builder.Property(x => x.RatioDenominator).HasPrecision(18, 6);
        builder.Property(x => x.AmountPerUnit).HasPrecision(24, 10);
        builder.Property(x => x.TaxRatePct).HasPrecision(9, 4);
        builder.Property(x => x.Notes).HasMaxLength(500);
        builder.HasOne(x => x.Instrument).WithMany().HasForeignKey(x => x.InstrumentId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class MiCorporateActionEntitlementConfiguration : IEntityTypeConfiguration<MiCorporateActionEntitlement>
{
    public void Configure(EntityTypeBuilder<MiCorporateActionEntitlement> builder)
    {
        builder.ToTable("TRX_CorporateActionEntitlement");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.EligibleQuantity).HasPrecision(24, 10);
        builder.Property(x => x.GrossEntitlementAmount).HasPrecision(22, 4);
        builder.Property(x => x.TaxAmount).HasPrecision(22, 4);
        builder.Property(x => x.NetEntitlementAmount).HasPrecision(22, 4);
        builder.Property(x => x.AdditionalUnits).HasPrecision(24, 10);
        builder.HasOne(x => x.CorporateAction).WithMany(c => c.Entitlements).HasForeignKey(x => x.CorporateActionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Fund).WithMany().HasForeignKey(x => x.FundId).OnDelete(DeleteBehavior.Restrict);
        builder.HasQueryFilter(x => !x.IsDeleted);
    }
}

internal sealed class MiExerciseConfiguration : IEntityTypeConfiguration<MiExercise>
{
    public void Configure(EntityTypeBuilder<MiExercise> builder)
    {
        builder.ToTable("TRX_Exercise");
        ProductMiModelBuilderExtensions.ConfigureApprovable(builder);
        builder.Property(x => x.ExerciseQuantity).HasPrecision(24, 10);
        builder.Property(x => x.ExercisePrice).HasPrecision(24, 10);
        builder.Property(x => x.TotalExerciseAmount).HasPrecision(22, 4);
        builder.Property(x => x.Notes).HasMaxLength(500);
        builder.HasOne(x => x.Fund).WithMany().HasForeignKey(x => x.FundId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.SourceInstrument).WithMany().HasForeignKey(x => x.SourceInstrumentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.TargetInstrument).WithMany().HasForeignKey(x => x.TargetInstrumentId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class MiAssetMovementConfiguration : IEntityTypeConfiguration<MiAssetMovement>
{
    public void Configure(EntityTypeBuilder<MiAssetMovement> builder)
    {
        builder.ToTable("TRX_AssetMovement");
        ProductMiModelBuilderExtensions.ConfigureApprovable(builder);
        builder.Property(x => x.InstrumentGroup).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.CurrentBalanceUnits).HasPrecision(24, 10);
        builder.Property(x => x.MovePercentage).HasPrecision(9, 4);
        builder.Property(x => x.MoveUnits).HasPrecision(24, 10);
        builder.Property(x => x.ValuationPrice).HasPrecision(24, 10);
        builder.Property(x => x.MoveValue).HasPrecision(22, 4);
        builder.Property(x => x.Reason).HasMaxLength(500);
        builder.HasOne(x => x.FromFund).WithMany().HasForeignKey(x => x.FromFundId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.ToFund).WithMany().HasForeignKey(x => x.ToFundId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Instrument).WithMany().HasForeignKey(x => x.InstrumentId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class MiHighRiskAlertConfiguration : IEntityTypeConfiguration<MiHighRiskAlert>
{
    public void Configure(EntityTypeBuilder<MiHighRiskAlert> builder)
    {
        builder.ToTable("TRX_HighRiskAlert");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.AlertSource).HasMaxLength(40).IsRequired();
        builder.Property(x => x.AlertCategory).HasMaxLength(60).IsRequired();
        builder.Property(x => x.ReferenceEntityType).HasMaxLength(60).IsRequired();
        builder.Property(x => x.ReferenceDocNo).HasMaxLength(60);
        builder.Property(x => x.TriggerReason).HasMaxLength(600).IsRequired();
        builder.Property(x => x.ResolutionStatus).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.ResolutionNotes).HasMaxLength(600);
        builder.Property(x => x.ResolvedBy).HasMaxLength(150);
        builder.HasOne(x => x.Fund).WithMany().HasForeignKey(x => x.FundId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.FundClient).WithMany().HasForeignKey(x => x.FundClientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasQueryFilter(x => !x.IsDeleted);
    }
}

internal sealed class MiAmlTransactionAlertConfiguration : IEntityTypeConfiguration<MiAmlTransactionAlert>
{
    public void Configure(EntityTypeBuilder<MiAmlTransactionAlert> builder)
    {
        builder.ToTable("TRX_AmlTransactionAlert");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.AmlRuleCode).HasMaxLength(60).IsRequired();
        builder.Property(x => x.TransactionAmount).HasPrecision(22, 4);
        builder.Property(x => x.TriggerSummary).HasMaxLength(600).IsRequired();
        builder.Property(x => x.ResolutionStatus).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.ResolutionNotes).HasMaxLength(600);
        builder.Property(x => x.ResolvedBy).HasMaxLength(150);
        builder.HasOne(x => x.Fund).WithMany().HasForeignKey(x => x.FundId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.FundClient).WithMany().HasForeignKey(x => x.FundClientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasQueryFilter(x => !x.IsDeleted);
    }
}
