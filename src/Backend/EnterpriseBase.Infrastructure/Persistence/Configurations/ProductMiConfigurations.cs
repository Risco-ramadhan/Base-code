using EnterpriseBase.Domain.Entities;
using EnterpriseBase.Domain.Entities.ProductMi;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EnterpriseBase.Infrastructure.Persistence.Configurations;

public static class ProductMiModelBuilderExtensions
{
    public static void ApplyProductMiConfigurations(this ModelBuilder modelBuilder)
    {
        // Cluster A — Reference & Market Data
        modelBuilder.ApplyConfiguration(new DocumentSequenceConfiguration());
        modelBuilder.ApplyConfiguration(new MiMasterValueConfiguration());
        modelBuilder.ApplyConfiguration(new MiCurrencyConfiguration());
        modelBuilder.ApplyConfiguration(new MiCurrencyRateConfiguration());
        modelBuilder.ApplyConfiguration(new MiMarketHolidayConfiguration());
        modelBuilder.ApplyConfiguration(new MiCompanyConfiguration());
        modelBuilder.ApplyConfiguration(new MiDepartmentConfiguration());
        modelBuilder.ApplyConfiguration(new MiBankConfiguration());
        modelBuilder.ApplyConfiguration(new MiBankBranchConfiguration());
        modelBuilder.ApplyConfiguration(new MiCounterpartConfiguration());
        modelBuilder.ApplyConfiguration(new MiCounterpartCommissionConfiguration());
        modelBuilder.ApplyConfiguration(new MiHoldingConfiguration());
        modelBuilder.ApplyConfiguration(new MiIssuerConfiguration());
        modelBuilder.ApplyConfiguration(new MiSectorConfiguration());
        modelBuilder.ApplyConfiguration(new MiSubSectorConfiguration());
        modelBuilder.ApplyConfiguration(new MiInstrumentUniverseConfiguration());
        modelBuilder.ApplyConfiguration(new MiInstrumentConfiguration());
        modelBuilder.ApplyConfiguration(new MiInstrumentSyariahConfiguration());
        modelBuilder.ApplyConfiguration(new MiBenchmarkIndexConfiguration());
        modelBuilder.ApplyConfiguration(new MiClosePriceConfiguration());
        modelBuilder.ApplyConfiguration(new MiInternalClosePriceConfiguration());
        modelBuilder.ApplyConfiguration(new MiAumMarketConfiguration());

        // Cluster B — Fund, Agent, Watchlist, Risk & Investor KYC
        modelBuilder.ApplyConfiguration(new MiFundConfiguration());
        modelBuilder.ApplyConfiguration(new MiFundCashAccountConfiguration());
        modelBuilder.ApplyConfiguration(new MiFundMultiShareClassConfiguration());
        modelBuilder.ApplyConfiguration(new MiAgentConfiguration());
        modelBuilder.ApplyConfiguration(new MiAgentFeeRuleConfiguration());
        modelBuilder.ApplyConfiguration(new MiBlacklistEntryConfiguration());
        modelBuilder.ApplyConfiguration(new MiRiskAppetiteTierConfiguration());
        modelBuilder.ApplyConfiguration(new MiRiskQuestionnaireConfiguration());
        modelBuilder.ApplyConfiguration(new MiRiskQuestionOptionConfiguration());
        modelBuilder.ApplyConfiguration(new MiFundRiskProfileRuleConfiguration());
        modelBuilder.ApplyConfiguration(new MiFundClientConfiguration());
        modelBuilder.ApplyConfiguration(new MiFundClientIndividualProfileConfiguration());
        modelBuilder.ApplyConfiguration(new MiFundClientInstitutionProfileConfiguration());
        modelBuilder.ApplyConfiguration(new MiFundClientBankAccountConfiguration());
        modelBuilder.ApplyConfiguration(new MiFundClientBeneficialOwnerConfiguration());
        modelBuilder.ApplyConfiguration(new MiFundClientFamilyMemberConfiguration());
        modelBuilder.ApplyConfiguration(new MiFundClientHeirConfiguration());
        modelBuilder.ApplyConfiguration(new MiFundClientShareholderConfiguration());
        modelBuilder.ApplyConfiguration(new MiFundClientKeyPersonConfiguration());
        modelBuilder.ApplyConfiguration(new MiFundClientAgentAssignmentConfiguration());
        modelBuilder.ApplyConfiguration(new MiFundClientDocumentConfiguration());
        modelBuilder.ApplyConfiguration(new MiClientRiskAssessmentConfiguration());
        modelBuilder.ApplyConfiguration(new MiClientAmendmentSnapshotConfiguration());
    }

    internal static void ConfigureApprovable<T>(EntityTypeBuilder<T> builder) where T : ApprovableEntity<Guid>
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.DocumentNumber).HasMaxLength(60).IsRequired();
        builder.Property(x => x.SubmittedBy).HasMaxLength(150);
        builder.Property(x => x.FinalizedBy).HasMaxLength(150);
        builder.Property(x => x.StatusRemarks).HasMaxLength(600);
        builder.Property(x => x.CreatedBy).HasMaxLength(150);
        builder.Property(x => x.UpdatedBy).HasMaxLength(150);
        builder.Property(x => x.DeletedBy).HasMaxLength(150);
        builder.HasIndex(x => x.DocumentNumber).IsUnique().HasFilter("[IsDeleted] = 0");
        builder.HasIndex(x => x.ApprovalStatus);
        builder.HasQueryFilter(x => !x.IsDeleted);
    }
}

internal sealed class DocumentSequenceConfiguration : IEntityTypeConfiguration<DocumentSequence>
{
    public void Configure(EntityTypeBuilder<DocumentSequence> builder)
    {
        builder.ToTable("MST_DocumentSequence");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.ModuleCode).HasMaxLength(60).IsRequired();
        builder.Property(x => x.Prefix).HasMaxLength(20).IsRequired();
        builder.Property(x => x.PeriodKey).HasMaxLength(20).IsRequired();
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.HasIndex(x => new { x.ModuleCode, x.PeriodKey }).IsUnique();
    }
}

internal sealed class MiMasterValueConfiguration : IEntityTypeConfiguration<MiMasterValue>
{
    public void Configure(EntityTypeBuilder<MiMasterValue> builder)
    {
        builder.ToTable("MST_MasterValue");
        ProductMiModelBuilderExtensions.ConfigureApprovable(builder);
        builder.Property(x => x.TypeCode).HasMaxLength(60).IsRequired();
        builder.Property(x => x.Code).HasMaxLength(60).IsRequired();
        builder.Property(x => x.DescOne).HasMaxLength(250).IsRequired();
        builder.Property(x => x.DescTwo).HasMaxLength(250);
        builder.Property(x => x.Score).HasPrecision(10, 4);
        builder.HasIndex(x => new { x.TypeCode, x.Code }).IsUnique().HasFilter("[IsDeleted] = 0");
        builder.HasIndex(x => x.TypeCode);
    }
}

internal sealed class MiCurrencyConfiguration : IEntityTypeConfiguration<MiCurrency>
{
    public void Configure(EntityTypeBuilder<MiCurrency> builder)
    {
        builder.ToTable("MST_Currency");
        ProductMiModelBuilderExtensions.ConfigureApprovable(builder);
        builder.Property(x => x.Code).HasMaxLength(10).IsRequired();
        builder.Property(x => x.Name).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Symbol).HasMaxLength(10);
        builder.HasIndex(x => x.Code).IsUnique().HasFilter("[IsDeleted] = 0");
    }
}

internal sealed class MiCurrencyRateConfiguration : IEntityTypeConfiguration<MiCurrencyRate>
{
    public void Configure(EntityTypeBuilder<MiCurrencyRate> builder)
    {
        builder.ToTable("MST_CurrencyRate");
        ProductMiModelBuilderExtensions.ConfigureApprovable(builder);
        builder.Property(x => x.RateType).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.Rate).HasPrecision(24, 10);
        builder.Property(x => x.SourceTemplate).HasMaxLength(80);
        builder.HasOne(x => x.FromCurrency).WithMany().HasForeignKey(x => x.FromCurrencyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.ToCurrency).WithMany().HasForeignKey(x => x.ToCurrencyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.RateDate, x.FromCurrencyId, x.ToCurrencyId, x.RateType }).IsUnique().HasFilter("[IsDeleted] = 0");
    }
}

internal sealed class MiMarketHolidayConfiguration : IEntityTypeConfiguration<MiMarketHoliday>
{
    public void Configure(EntityTypeBuilder<MiMarketHoliday> builder)
    {
        builder.ToTable("MST_MarketHoliday");
        ProductMiModelBuilderExtensions.ConfigureApprovable(builder);
        builder.Property(x => x.MarketCode).HasMaxLength(20).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(250).IsRequired();
        builder.HasIndex(x => new { x.HolidayDate, x.MarketCode }).IsUnique().HasFilter("[IsDeleted] = 0");
    }
}

internal sealed class MiCompanyConfiguration : IEntityTypeConfiguration<MiCompany>
{
    public void Configure(EntityTypeBuilder<MiCompany> builder)
    {
        builder.ToTable("MST_Company");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Code).HasMaxLength(40).IsRequired();
        builder.Property(x => x.Name).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Npwp).HasMaxLength(40);
        builder.Property(x => x.Email).HasMaxLength(150);
        builder.Property(x => x.Phone).HasMaxLength(50);
        builder.Property(x => x.Fax).HasMaxLength(50);
        builder.Property(x => x.Address).HasMaxLength(500);
        builder.HasIndex(x => x.Code).IsUnique().HasFilter("[IsDeleted] = 0");
        builder.HasQueryFilter(x => !x.IsDeleted);
    }
}

internal sealed class MiDepartmentConfiguration : IEntityTypeConfiguration<MiDepartment>
{
    public void Configure(EntityTypeBuilder<MiDepartment> builder)
    {
        builder.ToTable("MST_Department");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Code).HasMaxLength(40).IsRequired();
        builder.Property(x => x.Name).HasMaxLength(150).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(400);
        builder.HasOne(x => x.Company).WithMany(c => c.Departments).HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => x.Code).IsUnique().HasFilter("[IsDeleted] = 0");
        builder.HasQueryFilter(x => !x.IsDeleted);
    }
}

internal sealed class MiBankConfiguration : IEntityTypeConfiguration<MiBank>
{
    public void Configure(EntityTypeBuilder<MiBank> builder)
    {
        builder.ToTable("MST_Bank");
        ProductMiModelBuilderExtensions.ConfigureApprovable(builder);
        builder.Property(x => x.Code).HasMaxLength(30).IsRequired();
        builder.Property(x => x.Name).HasMaxLength(200).IsRequired();
        builder.Property(x => x.SwiftCode).HasMaxLength(30);
        builder.Property(x => x.BiCode).HasMaxLength(30);
        builder.Property(x => x.CountryCode).HasMaxLength(10).IsRequired().HasDefaultValue("ID");
        builder.Property(x => x.SapCustId).HasMaxLength(60);
        builder.Property(x => x.InterestDaysBasis).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.InterestPaymentType).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.HasIndex(x => x.Code).IsUnique().HasFilter("[IsDeleted] = 0");
    }
}

internal sealed class MiBankBranchConfiguration : IEntityTypeConfiguration<MiBankBranch>
{
    public void Configure(EntityTypeBuilder<MiBankBranch> builder)
    {
        builder.ToTable("MST_BankBranch");
        ProductMiModelBuilderExtensions.ConfigureApprovable(builder);
        builder.Property(x => x.BranchCode).HasMaxLength(40).IsRequired();
        builder.Property(x => x.Name).HasMaxLength(200).IsRequired();
        builder.Property(x => x.City).HasMaxLength(120);
        builder.Property(x => x.Address).HasMaxLength(500);
        builder.HasOne(x => x.Bank).WithMany(b => b.Branches).HasForeignKey(x => x.BankId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.BankId, x.BranchCode }).IsUnique().HasFilter("[IsDeleted] = 0");
    }
}

internal sealed class MiCounterpartConfiguration : IEntityTypeConfiguration<MiCounterpart>
{
    public void Configure(EntityTypeBuilder<MiCounterpart> builder)
    {
        builder.ToTable("MST_Counterpart");
        ProductMiModelBuilderExtensions.ConfigureApprovable(builder);
        builder.Property(x => x.Code).HasMaxLength(40).IsRequired();
        builder.Property(x => x.Name).HasMaxLength(200).IsRequired();
        builder.Property(x => x.CounterpartType).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.OffshoreName).HasMaxLength(200);
        builder.Property(x => x.SinvestCode).HasMaxLength(60);
        builder.Property(x => x.MarketCode).HasMaxLength(30);
        builder.Property(x => x.DecimalPlaces).HasDefaultValue(2);
        builder.Property(x => x.RoundingMode).HasConversion<string>().HasMaxLength(20).IsRequired().HasDefaultValue(MiRoundingMode.HalfUp);
        builder.Property(x => x.StampDutyFee).HasPrecision(22, 4);
        builder.Property(x => x.LimitTransactionStampDuty).HasPrecision(22, 4);
        builder.Property(x => x.ContactPerson).HasMaxLength(150);
        builder.Property(x => x.Fax).HasMaxLength(50);
        builder.Property(x => x.Description).HasMaxLength(500);
        builder.Property(x => x.CountryCode).HasMaxLength(10).IsRequired().HasDefaultValue("ID");
        builder.Property(x => x.SafekeepingAccountNo).HasMaxLength(80);
        builder.Property(x => x.PlaceOfSettlement).HasMaxLength(80);
        builder.Property(x => x.Npwp).HasMaxLength(40);
        builder.Property(x => x.BicCode).HasMaxLength(30);
        builder.Property(x => x.Email).HasMaxLength(150);
        builder.Property(x => x.Phone).HasMaxLength(50);
        builder.Property(x => x.Address).HasMaxLength(500);
        builder.HasOne(x => x.Currency).WithMany().HasForeignKey(x => x.CurrencyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => x.Code).IsUnique().HasFilter("[IsDeleted] = 0");
    }
}

internal sealed class MiCounterpartCommissionConfiguration : IEntityTypeConfiguration<MiCounterpartCommission>
{
    public void Configure(EntityTypeBuilder<MiCounterpartCommission> builder)
    {
        builder.ToTable("MST_CounterpartCommission");
        ProductMiModelBuilderExtensions.ConfigureApprovable(builder);
        builder.Property(x => x.CommissionCode).HasMaxLength(60);
        builder.Property(x => x.BoardType).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.DefaultTax).HasDefaultValue(true);
        builder.Property(x => x.BrokerageFeePct).HasPrecision(9, 4);
        builder.Property(x => x.CommissionPct).HasPrecision(9, 4);
        builder.Property(x => x.LevyPct).HasPrecision(9, 4);
        builder.Property(x => x.KpeiPct).HasPrecision(9, 4);
        builder.Property(x => x.VatPct).HasPrecision(9, 4);
        builder.Property(x => x.WhtPct).HasPrecision(9, 4);
        builder.Property(x => x.IncomeTaxSellPct).HasPrecision(9, 4).HasDefaultValue(0.10m);
        builder.Property(x => x.OtcType).HasMaxLength(20);
        builder.Property(x => x.OtcValue).HasPrecision(22, 4);
        builder.Property(x => x.RoundingCommission).HasConversion<string>().HasMaxLength(20).IsRequired().HasDefaultValue(MiRoundingMode.HalfUp);
        builder.Property(x => x.DecimalCommission).HasDefaultValue(2);
        builder.Property(x => x.RoundingLevy).HasConversion<string>().HasMaxLength(20).IsRequired().HasDefaultValue(MiRoundingMode.HalfUp);
        builder.Property(x => x.DecimalLevy).HasDefaultValue(2);
        builder.Property(x => x.RoundingKpei).HasConversion<string>().HasMaxLength(20).IsRequired().HasDefaultValue(MiRoundingMode.HalfUp);
        builder.Property(x => x.DecimalKpei).HasDefaultValue(2);
        builder.Property(x => x.RoundingVat).HasConversion<string>().HasMaxLength(20).IsRequired().HasDefaultValue(MiRoundingMode.HalfUp);
        builder.Property(x => x.DecimalVat).HasDefaultValue(2);
        builder.Property(x => x.RoundingWht).HasConversion<string>().HasMaxLength(20).IsRequired().HasDefaultValue(MiRoundingMode.HalfUp);
        builder.Property(x => x.DecimalWht).HasDefaultValue(2);
        builder.Property(x => x.RoundingIncomeTaxSell).HasConversion<string>().HasMaxLength(20).IsRequired().HasDefaultValue(MiRoundingMode.HalfUp);
        builder.Property(x => x.DecimalIncomeTaxSell).HasDefaultValue(2);
        builder.HasOne(x => x.Counterpart).WithMany(c => c.Commissions).HasForeignKey(x => x.CounterpartId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Fund).WithMany().HasForeignKey(x => x.FundId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Currency).WithMany().HasForeignKey(x => x.CurrencyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.EffectiveDate, x.CounterpartId, x.FundId, x.CurrencyId, x.BoardType });
    }
}

internal sealed class MiHoldingConfiguration : IEntityTypeConfiguration<MiHolding>
{
    public void Configure(EntityTypeBuilder<MiHolding> builder)
    {
        builder.ToTable("MST_Holding");
        ProductMiModelBuilderExtensions.ConfigureApprovable(builder);
        builder.Property(x => x.Code).HasMaxLength(40).IsRequired();
        builder.Property(x => x.Name).HasMaxLength(200).IsRequired();
        builder.HasIndex(x => x.Code).IsUnique().HasFilter("[IsDeleted] = 0");
    }
}

internal sealed class MiIssuerConfiguration : IEntityTypeConfiguration<MiIssuer>
{
    public void Configure(EntityTypeBuilder<MiIssuer> builder)
    {
        builder.ToTable("MST_Issuer");
        ProductMiModelBuilderExtensions.ConfigureApprovable(builder);
        builder.Property(x => x.Code).HasMaxLength(40).IsRequired();
        builder.Property(x => x.Name).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Rating).HasMaxLength(30);
        builder.Property(x => x.CountryCode).HasMaxLength(10).IsRequired();
        builder.HasOne(x => x.Holding).WithMany(h => h.Issuers).HasForeignKey(x => x.HoldingId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => x.Code).IsUnique().HasFilter("[IsDeleted] = 0");
    }
}

internal sealed class MiSectorConfiguration : IEntityTypeConfiguration<MiSector>
{
    public void Configure(EntityTypeBuilder<MiSector> builder)
    {
        builder.ToTable("MST_Sector");
        ProductMiModelBuilderExtensions.ConfigureApprovable(builder);
        builder.Property(x => x.Code).HasMaxLength(40).IsRequired();
        builder.Property(x => x.Name).HasMaxLength(150).IsRequired();
        builder.HasIndex(x => x.Code).IsUnique().HasFilter("[IsDeleted] = 0");
    }
}

internal sealed class MiSubSectorConfiguration : IEntityTypeConfiguration<MiSubSector>
{
    public void Configure(EntityTypeBuilder<MiSubSector> builder)
    {
        builder.ToTable("MST_SubSector");
        ProductMiModelBuilderExtensions.ConfigureApprovable(builder);
        builder.Property(x => x.Code).HasMaxLength(40).IsRequired();
        builder.Property(x => x.Name).HasMaxLength(150).IsRequired();
        builder.HasOne(x => x.Sector).WithMany(s => s.SubSectors).HasForeignKey(x => x.SectorId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => x.Code).IsUnique().HasFilter("[IsDeleted] = 0");
    }
}

internal sealed class MiInstrumentUniverseConfiguration : IEntityTypeConfiguration<MiInstrumentUniverse>
{
    public void Configure(EntityTypeBuilder<MiInstrumentUniverse> builder)
    {
        builder.ToTable("MST_InstrumentUniverse");
        ProductMiModelBuilderExtensions.ConfigureApprovable(builder);
        builder.Property(x => x.Code).HasMaxLength(40).IsRequired();
        builder.Property(x => x.Name).HasMaxLength(150).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(400);
        builder.HasIndex(x => x.Code).IsUnique().HasFilter("[IsDeleted] = 0");
    }
}

internal sealed class MiInstrumentConfiguration : IEntityTypeConfiguration<MiInstrument>
{
    public void Configure(EntityTypeBuilder<MiInstrument> builder)
    {
        builder.ToTable("MST_Instrument");
        ProductMiModelBuilderExtensions.ConfigureApprovable(builder);
        builder.Property(x => x.Code).HasMaxLength(50).IsRequired();
        builder.Property(x => x.Name).HasMaxLength(250).IsRequired();
        builder.Property(x => x.ShortName).HasMaxLength(100);
        builder.Property(x => x.IsinCode).HasMaxLength(30);
        builder.Property(x => x.BloombergIsin).HasMaxLength(40);
        builder.Property(x => x.BloombergCode).HasMaxLength(50);
        builder.Property(x => x.Sedol).HasMaxLength(30);
        builder.Property(x => x.CountryCode).HasMaxLength(10).IsRequired().HasDefaultValue("ID");
        builder.Property(x => x.InstrumentGroup).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.SubType).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.MarketCode).HasMaxLength(20).IsRequired();
        builder.Property(x => x.LotInShare).HasDefaultValue(100);
        builder.Property(x => x.CouponRatePct).HasPrecision(9, 4);
        builder.Property(x => x.InterestDaysBasis).HasConversion<string>().HasMaxLength(30);
        builder.HasOne(x => x.Issuer).WithMany().HasForeignKey(x => x.IssuerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.SubSector).WithMany().HasForeignKey(x => x.SubSectorId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.InstrumentUniverse).WithMany().HasForeignKey(x => x.InstrumentUniverseId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Currency).WithMany().HasForeignKey(x => x.CurrencyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => x.Code).IsUnique().HasFilter("[IsDeleted] = 0");
        builder.HasIndex(x => new { x.InstrumentGroup, x.SubType });
    }
}

internal sealed class MiInstrumentSyariahConfiguration : IEntityTypeConfiguration<MiInstrumentSyariah>
{
    public void Configure(EntityTypeBuilder<MiInstrumentSyariah> builder)
    {
        builder.ToTable("MST_InstrumentSyariah");
        ProductMiModelBuilderExtensions.ConfigureApprovable(builder);
        builder.Property(x => x.PeriodLabel).HasMaxLength(80).IsRequired();
        builder.HasOne(x => x.Instrument).WithMany().HasForeignKey(x => x.InstrumentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.EffectiveDate, x.InstrumentId }).IsUnique().HasFilter("[IsDeleted] = 0");
    }
}

internal sealed class MiBenchmarkIndexConfiguration : IEntityTypeConfiguration<MiBenchmarkIndex>
{
    public void Configure(EntityTypeBuilder<MiBenchmarkIndex> builder)
    {
        builder.ToTable("MST_BenchmarkIndex");
        ProductMiModelBuilderExtensions.ConfigureApprovable(builder);
        builder.Property(x => x.IndexCode).HasMaxLength(40).IsRequired();
        builder.Property(x => x.IndexName).HasMaxLength(150).IsRequired();
        builder.Property(x => x.IndexValue).HasPrecision(24, 10);
        builder.Property(x => x.Source).HasMaxLength(80);
        builder.HasIndex(x => new { x.IndexDate, x.IndexCode }).IsUnique().HasFilter("[IsDeleted] = 0");
    }
}

internal sealed class MiClosePriceConfiguration : IEntityTypeConfiguration<MiClosePrice>
{
    public void Configure(EntityTypeBuilder<MiClosePrice> builder)
    {
        builder.ToTable("MST_ClosePrice");
        ProductMiModelBuilderExtensions.ConfigureApprovable(builder);
        builder.Property(x => x.PriceSource).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.ClosePrice).HasPrecision(24, 10);
        builder.Property(x => x.LowPrice).HasPrecision(24, 10);
        builder.Property(x => x.HighPrice).HasPrecision(24, 10);
        builder.Property(x => x.BidPrice).HasPrecision(24, 10);
        builder.Property(x => x.AskPrice).HasPrecision(24, 10);
        builder.Property(x => x.DirtyPrice).HasPrecision(24, 10);
        builder.Property(x => x.AccruedInterest).HasPrecision(24, 10);
        builder.HasOne(x => x.Instrument).WithMany().HasForeignKey(x => x.InstrumentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.PriceDate, x.InstrumentId, x.PriceSource }).IsUnique().HasFilter("[IsDeleted] = 0");
    }
}

internal sealed class MiInternalClosePriceConfiguration : IEntityTypeConfiguration<MiInternalClosePrice>
{
    public void Configure(EntityTypeBuilder<MiInternalClosePrice> builder)
    {
        builder.ToTable("MST_InternalClosePrice");
        ProductMiModelBuilderExtensions.ConfigureApprovable(builder);
        builder.Property(x => x.ClosePrice).HasPrecision(24, 10);
        builder.Property(x => x.Remarks).HasMaxLength(400);
        builder.HasOne(x => x.Fund).WithMany().HasForeignKey(x => x.FundId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Instrument).WithMany().HasForeignKey(x => x.InstrumentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.PriceDate, x.FundId, x.InstrumentId }).IsUnique().HasFilter("[IsDeleted] = 0");
    }
}

internal sealed class MiAumMarketConfiguration : IEntityTypeConfiguration<MiAumMarket>
{
    public void Configure(EntityTypeBuilder<MiAumMarket> builder)
    {
        builder.ToTable("MST_AumMarket");
        ProductMiModelBuilderExtensions.ConfigureApprovable(builder);
        builder.Property(x => x.FundManagerCode).HasMaxLength(50).IsRequired();
        builder.Property(x => x.FundManagerName).HasMaxLength(200).IsRequired();
        builder.Property(x => x.FundCategory).HasMaxLength(80);
        builder.Property(x => x.TotalAumAmount).HasPrecision(22, 4);
        builder.HasOne(x => x.Currency).WithMany().HasForeignKey(x => x.CurrencyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.ReportDate, x.FundManagerCode, x.FundCategory });
    }
}

// =========================================================================
// Cluster B — Fund, Agent, Watchlist, Risk & Investor KYC
// =========================================================================

internal sealed class MiFundConfiguration : IEntityTypeConfiguration<MiFund>
{
    public void Configure(EntityTypeBuilder<MiFund> builder)
    {
        builder.ToTable("MST_Fund");
        ProductMiModelBuilderExtensions.ConfigureApprovable(builder);
        builder.Property(x => x.FundCode).HasMaxLength(40).IsRequired();
        builder.Property(x => x.FundName).HasMaxLength(250).IsRequired();
        builder.Property(x => x.FundType).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.FundCategory).HasMaxLength(40);
        builder.Property(x => x.FundTypeInternal).HasMaxLength(40);
        builder.Property(x => x.SafekeepingAccountNo).HasMaxLength(80);
        builder.Property(x => x.SinvestCode).HasMaxLength(60);
        builder.Property(x => x.FundSid).HasMaxLength(60);
        builder.Property(x => x.InternalCode).HasMaxLength(50);
        builder.Property(x => x.BloombergCode).HasMaxLength(50);
        builder.Property(x => x.IsinCode).HasMaxLength(30);
        builder.Property(x => x.NkpdName).HasMaxLength(200);
        builder.Property(x => x.Npwp).HasMaxLength(40);
        builder.Property(x => x.OjkLetterNo).HasMaxLength(120);
        builder.Property(x => x.MaxUnits).HasPrecision(24, 4);

        builder.Property(x => x.ManagementFeePct).HasPrecision(9, 4);
        builder.Property(x => x.CustodyFeePct).HasPrecision(9, 4);
        builder.Property(x => x.MaxSubscriptionFeePct).HasPrecision(9, 4);
        builder.Property(x => x.MaxRedemptionFeePct).HasPrecision(9, 4);
        builder.Property(x => x.MaxSwitchingFeePct).HasPrecision(9, 4);
        builder.Property(x => x.DefaultSubscriptionFeePct).HasPrecision(9, 4);
        builder.Property(x => x.DefaultRedemptionFeePct).HasPrecision(9, 4);
        builder.Property(x => x.DefaultSwitchingFeePct).HasPrecision(9, 4);
        builder.Property(x => x.ManagementFeeMethod).HasMaxLength(40);
        builder.Property(x => x.SharingFeeCalculation).HasMaxLength(40);
        builder.Property(x => x.NavRoundingMode).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.UnitRoundingMode).HasConversion<string>().HasMaxLength(20).IsRequired();

        builder.Property(x => x.MinInitialSubscription).HasPrecision(22, 4);
        builder.Property(x => x.MinSubsequentSubscription).HasPrecision(22, 4);
        builder.Property(x => x.MinRedemptionAmount).HasPrecision(22, 4);
        builder.Property(x => x.MinRemainingBalanceUnits).HasPrecision(24, 10);
        builder.Property(x => x.MinRemainingBalanceAmount).HasPrecision(22, 4);
        builder.Property(x => x.MaxRedemptionPerDayPct).HasPrecision(9, 4);
        builder.Property(x => x.MaxRedemptionPerDayAmount).HasPrecision(22, 4);
        builder.Property(x => x.MaxSwitchingPerDayAmount).HasPrecision(22, 4);
        builder.Property(x => x.MinSwitchOutAmount).HasPrecision(22, 4);
        builder.Property(x => x.MinSwitchInAmount).HasPrecision(22, 4);

        builder.Property(x => x.Description).HasMaxLength(500);
        builder.HasOne(x => x.Currency).WithMany().HasForeignKey(x => x.CurrencyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.CustodianBank).WithMany().HasForeignKey(x => x.CustodianBankId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.CustodianBankBranch).WithMany().HasForeignKey(x => x.CustodianBankBranchId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => x.FundCode).IsUnique().HasFilter("[IsDeleted] = 0");
    }
}

internal sealed class MiFundCashAccountConfiguration : IEntityTypeConfiguration<MiFundCashAccount>
{
    public void Configure(EntityTypeBuilder<MiFundCashAccount> builder)
    {
        builder.ToTable("MST_FundCashAccount");
        ProductMiModelBuilderExtensions.ConfigureApprovable(builder);
        builder.Property(x => x.AccountNumber).HasMaxLength(60).IsRequired();
        builder.Property(x => x.AccountName).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Purpose).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.HasOne(x => x.Fund).WithMany(f => f.CashAccounts).HasForeignKey(x => x.FundId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Bank).WithMany().HasForeignKey(x => x.BankId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.BankBranch).WithMany().HasForeignKey(x => x.BankBranchId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Currency).WithMany().HasForeignKey(x => x.CurrencyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Agent).WithMany().HasForeignKey(x => x.AgentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.FundId, x.AccountNumber }).IsUnique().HasFilter("[IsDeleted] = 0");
    }
}

internal sealed class MiFundMultiShareClassConfiguration : IEntityTypeConfiguration<MiFundMultiShareClass>
{
    public void Configure(EntityTypeBuilder<MiFundMultiShareClass> builder)
    {
        builder.ToTable("MST_FundMultiShareClass");
        ProductMiModelBuilderExtensions.ConfigureApprovable(builder);
        builder.Property(x => x.ShareClassCode).HasMaxLength(40).IsRequired();
        builder.Property(x => x.AllocationRatioPct).HasPrecision(9, 4);
        builder.HasOne(x => x.ParentFund).WithMany(f => f.ChildShareClasses).HasForeignKey(x => x.ParentFundId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.ChildFund).WithMany().HasForeignKey(x => x.ChildFundId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.ParentFundId, x.ChildFundId }).IsUnique().HasFilter("[IsDeleted] = 0");
    }
}

internal sealed class MiAgentConfiguration : IEntityTypeConfiguration<MiAgent>
{
    public void Configure(EntityTypeBuilder<MiAgent> builder)
    {
        builder.ToTable("MST_Agent");
        ProductMiModelBuilderExtensions.ConfigureApprovable(builder);
        builder.Property(x => x.AgentCode).HasMaxLength(40).IsRequired();
        builder.Property(x => x.Name).HasMaxLength(200).IsRequired();
        builder.Property(x => x.AgentType).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.Email).HasMaxLength(150);
        builder.Property(x => x.Phone).HasMaxLength(50);
        builder.Property(x => x.Fax).HasMaxLength(50);
        builder.Property(x => x.Address).HasMaxLength(500);
        builder.Property(x => x.Npwp).HasMaxLength(40);
        builder.Property(x => x.BankAccountNo).HasMaxLength(60);
        builder.Property(x => x.ManagementFeeCalculation).HasMaxLength(40);
        builder.Property(x => x.SharingFeeCalculation).HasMaxLength(40);
        builder.Property(x => x.AgentLevel).HasMaxLength(40);
        builder.Property(x => x.AgentGroup).HasMaxLength(60);
        builder.Property(x => x.AllowedFifo).HasDefaultValue(true);
        builder.Property(x => x.Description).HasMaxLength(500);
        builder.HasOne(x => x.Bank).WithMany().HasForeignKey(x => x.BankId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.ParentAgent).WithMany(a => a.ChildAgents).HasForeignKey(x => x.ParentAgentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => x.AgentCode).IsUnique().HasFilter("[IsDeleted] = 0");
    }
}

internal sealed class MiAgentFeeRuleConfiguration : IEntityTypeConfiguration<MiAgentFeeRule>
{
    public void Configure(EntityTypeBuilder<MiAgentFeeRule> builder)
    {
        builder.ToTable("MST_AgentFeeRule");
        ProductMiModelBuilderExtensions.ConfigureApprovable(builder);
        builder.Property(x => x.SharingFeeType).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.SharePct).HasPrecision(9, 4);
        builder.HasOne(x => x.Agent).WithMany(a => a.FeeRules).HasForeignKey(x => x.AgentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Fund).WithMany().HasForeignKey(x => x.FundId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class MiBlacklistEntryConfiguration : IEntityTypeConfiguration<MiBlacklistEntry>
{
    public void Configure(EntityTypeBuilder<MiBlacklistEntry> builder)
    {
        builder.ToTable("MST_BlacklistEntry");
        ProductMiModelBuilderExtensions.ConfigureApprovable(builder);
        builder.Property(x => x.WatchlistSource).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.ExternalCode).HasMaxLength(80).IsRequired();
        builder.Property(x => x.FullName).HasMaxLength(250).IsRequired();
        builder.Property(x => x.AliasName).HasMaxLength(250);
        builder.Property(x => x.KtpNumber).HasMaxLength(60);
        builder.Property(x => x.PassportNumber).HasMaxLength(60);
        builder.Property(x => x.Occupation).HasMaxLength(150);
        builder.Property(x => x.AccountNumber).HasMaxLength(80);
        builder.Property(x => x.BankName).HasMaxLength(150);
        builder.Property(x => x.Description).HasMaxLength(800);
        builder.HasIndex(x => x.FullName);
        builder.HasIndex(x => x.KtpNumber);
        builder.HasIndex(x => x.AccountNumber);
    }
}

internal sealed class MiRiskAppetiteTierConfiguration : IEntityTypeConfiguration<MiRiskAppetiteTier>
{
    public void Configure(EntityTypeBuilder<MiRiskAppetiteTier> builder)
    {
        builder.ToTable("MST_RiskAppetiteTier");
        ProductMiModelBuilderExtensions.ConfigureApprovable(builder);
        builder.Property(x => x.Code).HasMaxLength(40).IsRequired();
        builder.Property(x => x.Name).HasMaxLength(120).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(400);
        builder.HasIndex(x => x.Code).IsUnique().HasFilter("[IsDeleted] = 0");
    }
}

internal sealed class MiRiskQuestionnaireConfiguration : IEntityTypeConfiguration<MiRiskQuestionnaire>
{
    public void Configure(EntityTypeBuilder<MiRiskQuestionnaire> builder)
    {
        builder.ToTable("MST_RiskQuestionnaire");
        ProductMiModelBuilderExtensions.ConfigureApprovable(builder);
        builder.Property(x => x.QuestionCode).HasMaxLength(40).IsRequired();
        builder.Property(x => x.TargetInvestorType).HasConversion<string>().HasMaxLength(30);
        builder.Property(x => x.QuestionText).HasMaxLength(500).IsRequired();
        builder.HasIndex(x => x.QuestionCode).IsUnique().HasFilter("[IsDeleted] = 0");
    }
}

internal sealed class MiRiskQuestionOptionConfiguration : IEntityTypeConfiguration<MiRiskQuestionOption>
{
    public void Configure(EntityTypeBuilder<MiRiskQuestionOption> builder)
    {
        builder.ToTable("MST_RiskQuestionOption");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.OptionCode).HasMaxLength(30).IsRequired();
        builder.Property(x => x.OptionText).HasMaxLength(400).IsRequired();
        builder.HasOne(x => x.Questionnaire).WithMany(q => q.Options).HasForeignKey(x => x.QuestionnaireId).OnDelete(DeleteBehavior.Restrict);
        builder.HasQueryFilter(x => !x.IsDeleted);
    }
}

internal sealed class MiFundRiskProfileRuleConfiguration : IEntityTypeConfiguration<MiFundRiskProfileRule>
{
    public void Configure(EntityTypeBuilder<MiFundRiskProfileRule> builder)
    {
        builder.ToTable("MST_FundRiskProfileRule");
        ProductMiModelBuilderExtensions.ConfigureApprovable(builder);
        builder.Property(x => x.Notes).HasMaxLength(400);
        builder.HasOne(x => x.Fund).WithMany().HasForeignKey(x => x.FundId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.RiskAppetiteTier).WithMany().HasForeignKey(x => x.RiskAppetiteTierId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => x.FundId).IsUnique().HasFilter("[IsDeleted] = 0");
    }
}

internal sealed class MiFundClientConfiguration : IEntityTypeConfiguration<MiFundClient>
{
    public void Configure(EntityTypeBuilder<MiFundClient> builder)
    {
        builder.ToTable("MST_FundClient");
        ProductMiModelBuilderExtensions.ConfigureApprovable(builder);
        builder.Property(x => x.ClientCode).HasMaxLength(50).IsRequired();
        builder.Property(x => x.CifNumber).HasMaxLength(50);
        builder.Property(x => x.InvestorType).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(x => x.SalesChannel).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.DisplayName).HasMaxLength(250).IsRequired();
        builder.Property(x => x.SidNumber).HasMaxLength(40);
        builder.Property(x => x.IfuaNumber).HasMaxLength(40);
        builder.Property(x => x.IfuaStatus).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.SuspensionReason).HasMaxLength(400);
        builder.Property(x => x.ActiveStatusMaster).HasMaxLength(30);
        builder.Property(x => x.ActiveStatusSubRek).HasMaxLength(30);
        builder.Property(x => x.AssetOwner).HasMaxLength(150);
        builder.Property(x => x.SellingAgentCode).HasMaxLength(60);
        builder.Property(x => x.KycStatementType).HasMaxLength(60);
        builder.Property(x => x.Description).HasMaxLength(500);
        builder.Property(x => x.EffectiveRiskAppetiteCode).HasMaxLength(40);
        builder.Property(x => x.WeightedRiskScore).HasPrecision(9, 4);
        builder.Property(x => x.WatchlistMatchSummary).HasMaxLength(600);

        builder.HasOne(x => x.Agent).WithMany().HasForeignKey(x => x.AgentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.EffectiveRiskTier).WithMany().HasForeignKey(x => x.EffectiveRiskTierId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.ClientCode).IsUnique().HasFilter("[IsDeleted] = 0");
        builder.HasIndex(x => x.SidNumber);
        builder.HasIndex(x => x.IfuaNumber);
        builder.HasIndex(x => new { x.InvestorType, x.SalesChannel, x.IfuaStatus });
    }
}

internal sealed class MiFundClientIndividualProfileConfiguration : IEntityTypeConfiguration<MiFundClientIndividualProfile>
{
    public void Configure(EntityTypeBuilder<MiFundClientIndividualProfile> builder)
    {
        builder.ToTable("MST_FundClientIndividualProfile");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.FullName).HasMaxLength(250).IsRequired();
        builder.Property(x => x.FirstName).HasMaxLength(100);
        builder.Property(x => x.MiddleName).HasMaxLength(100);
        builder.Property(x => x.LastName).HasMaxLength(100);
        builder.Property(x => x.IdentityType).HasMaxLength(30);
        builder.Property(x => x.NikNumber).HasMaxLength(40);
        builder.Property(x => x.PassportNumber).HasMaxLength(40);
        builder.Property(x => x.NpwpNumber).HasMaxLength(40);
        builder.Property(x => x.BirthPlace).HasMaxLength(120);
        builder.Property(x => x.BirthCountry).HasMaxLength(10);
        builder.Property(x => x.Gender).HasMaxLength(20);
        builder.Property(x => x.Religion).HasMaxLength(40);
        builder.Property(x => x.MaritalStatus).HasMaxLength(30);
        builder.Property(x => x.Education).HasMaxLength(60);
        builder.Property(x => x.MothersMaidenName).HasMaxLength(150);
        builder.Property(x => x.SpouseName).HasMaxLength(150);
        builder.Property(x => x.Nationality).HasMaxLength(10).IsRequired();
        builder.Property(x => x.Email).HasMaxLength(150);
        builder.Property(x => x.PhoneNumber).HasMaxLength(50);
        builder.Property(x => x.MobilePhone).HasMaxLength(50);
        builder.Property(x => x.FaxNumber).HasMaxLength(50);

        builder.Property(x => x.IdentityCountry).HasMaxLength(10);
        builder.Property(x => x.IdentityProvince).HasMaxLength(120);
        builder.Property(x => x.IdentityCity).HasMaxLength(120);
        builder.Property(x => x.IdentityDistrict).HasMaxLength(120);
        builder.Property(x => x.IdentitySubDistrict).HasMaxLength(120);
        builder.Property(x => x.IdentityRt).HasMaxLength(10);
        builder.Property(x => x.IdentityRw).HasMaxLength(10);
        builder.Property(x => x.IdentityZipCode).HasMaxLength(15);
        builder.Property(x => x.IdentityAddress).HasMaxLength(500);

        builder.Property(x => x.CorrespondenceCountry).HasMaxLength(10);
        builder.Property(x => x.CorrespondenceProvince).HasMaxLength(120);
        builder.Property(x => x.CorrespondenceCity).HasMaxLength(120);
        builder.Property(x => x.CorrespondenceDistrict).HasMaxLength(120);
        builder.Property(x => x.CorrespondenceSubDistrict).HasMaxLength(120);
        builder.Property(x => x.CorrespondenceRt).HasMaxLength(10);
        builder.Property(x => x.CorrespondenceRw).HasMaxLength(10);
        builder.Property(x => x.CorrespondenceZipCode).HasMaxLength(15);
        builder.Property(x => x.CorrespondenceAddress).HasMaxLength(500);

        builder.Property(x => x.DomicileCountry).HasMaxLength(10);
        builder.Property(x => x.DomicileProvince).HasMaxLength(120);
        builder.Property(x => x.DomicileCity).HasMaxLength(120);
        builder.Property(x => x.DomicileDistrict).HasMaxLength(120);
        builder.Property(x => x.DomicileSubDistrict).HasMaxLength(120);
        builder.Property(x => x.DomicileRt).HasMaxLength(10);
        builder.Property(x => x.DomicileRw).HasMaxLength(10);
        builder.Property(x => x.DomicileZipCode).HasMaxLength(15);
        builder.Property(x => x.DomicileAddress).HasMaxLength(500);

        builder.Property(x => x.Occupation).HasMaxLength(150);
        builder.Property(x => x.EmployerName).HasMaxLength(200);
        builder.Property(x => x.JobPosition).HasMaxLength(120);
        builder.Property(x => x.IncomeBracket).HasMaxLength(80);
        builder.Property(x => x.AdditionalIncomeBracket).HasMaxLength(80);
        builder.Property(x => x.SourceOfFund).HasMaxLength(150);
        builder.Property(x => x.SourceOfFundOther).HasMaxLength(200);
        builder.Property(x => x.InvestmentObjective).HasMaxLength(150);
        builder.Property(x => x.InvestmentObjectiveOther).HasMaxLength(200);
        builder.Property(x => x.OfficeCountry).HasMaxLength(10);
        builder.Property(x => x.OfficeProvince).HasMaxLength(120);
        builder.Property(x => x.OfficeCity).HasMaxLength(120);
        builder.Property(x => x.OfficeDistrict).HasMaxLength(120);
        builder.Property(x => x.OfficeSubDistrict).HasMaxLength(120);
        builder.Property(x => x.OfficeZipCode).HasMaxLength(15);
        builder.Property(x => x.OfficeAddress).HasMaxLength(500);
        builder.Property(x => x.OfficePhone).HasMaxLength(50);

        builder.Property(x => x.FatcaStatus).HasMaxLength(50);
        builder.Property(x => x.TinNumber).HasMaxLength(60);
        builder.Property(x => x.ForeignTinNumber).HasMaxLength(60);
        builder.Property(x => x.TinIssuanceCountry).HasMaxLength(10);
        builder.Property(x => x.FamilyRelationshipSummary).HasMaxLength(500);

        builder.HasOne(x => x.FundClient).WithOne(c => c.IndividualProfile).HasForeignKey<MiFundClientIndividualProfile>(x => x.FundClientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => x.FundClientId).IsUnique().HasFilter("[IsDeleted] = 0");
        builder.HasQueryFilter(x => !x.IsDeleted);
    }
}

internal sealed class MiFundClientInstitutionProfileConfiguration : IEntityTypeConfiguration<MiFundClientInstitutionProfile>
{
    public void Configure(EntityTypeBuilder<MiFundClientInstitutionProfile> builder)
    {
        builder.ToTable("MST_FundClientInstitutionProfile");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.CompanyName).HasMaxLength(250).IsRequired();
        builder.Property(x => x.CompanyType).HasMaxLength(60);
        builder.Property(x => x.Characteristic).HasMaxLength(80);
        builder.Property(x => x.LineOfBusiness).HasMaxLength(120);
        builder.Property(x => x.LineOfBusinessOther).HasMaxLength(200);
        builder.Property(x => x.DeedNumber).HasMaxLength(80);
        builder.Property(x => x.EstablishmentPlace).HasMaxLength(120);
        builder.Property(x => x.EstablishmentCountry).HasMaxLength(10);
        builder.Property(x => x.NpwpNumber).HasMaxLength(40);
        builder.Property(x => x.NibNumber).HasMaxLength(60);
        builder.Property(x => x.SiupNumber).HasMaxLength(80);
        builder.Property(x => x.SkdNumber).HasMaxLength(80);
        builder.Property(x => x.DomicileCountry).HasMaxLength(10).IsRequired();
        builder.Property(x => x.LegalForm).HasMaxLength(60);
        builder.Property(x => x.IndustrySector).HasMaxLength(120);
        builder.Property(x => x.AssetSizeBracket).HasMaxLength(80);
        builder.Property(x => x.IncomeBracket).HasMaxLength(80);
        builder.Property(x => x.AnnualRevenue).HasPrecision(22, 4);
        builder.Property(x => x.AssetLast1Year).HasPrecision(22, 4);
        builder.Property(x => x.AssetLast2Year).HasPrecision(22, 4);
        builder.Property(x => x.AssetLast3Year).HasPrecision(22, 4);
        builder.Property(x => x.OperatingProfitLast1Year).HasPrecision(22, 4);
        builder.Property(x => x.OperatingProfitLast2Year).HasPrecision(22, 4);
        builder.Property(x => x.OperatingProfitLast3Year).HasPrecision(22, 4);
        builder.Property(x => x.SourceOfFund).HasMaxLength(150);
        builder.Property(x => x.SourceOfFundOther).HasMaxLength(200);
        builder.Property(x => x.InvestmentObjective).HasMaxLength(150);
        builder.Property(x => x.InvestmentObjectiveOther).HasMaxLength(200);

        builder.Property(x => x.CompanyCountry).HasMaxLength(10);
        builder.Property(x => x.CompanyProvince).HasMaxLength(120);
        builder.Property(x => x.CompanyCity).HasMaxLength(120);
        builder.Property(x => x.CompanyDistrict).HasMaxLength(120);
        builder.Property(x => x.CompanySubDistrict).HasMaxLength(120);
        builder.Property(x => x.CompanyZipCode).HasMaxLength(15);
        builder.Property(x => x.OfficeAddress).HasMaxLength(500);

        builder.Property(x => x.DomicileProvince).HasMaxLength(120);
        builder.Property(x => x.DomicileCity).HasMaxLength(120);
        builder.Property(x => x.DomicileDistrict).HasMaxLength(120);
        builder.Property(x => x.DomicileSubDistrict).HasMaxLength(120);
        builder.Property(x => x.DomicileZipCode).HasMaxLength(15);
        builder.Property(x => x.DomicileAddress).HasMaxLength(500);

        builder.Property(x => x.ContactPersonName).HasMaxLength(150);
        builder.Property(x => x.ContactEmail).HasMaxLength(150);
        builder.Property(x => x.ContactPhone).HasMaxLength(50);
        builder.Property(x => x.FaxNumber).HasMaxLength(50);
        builder.Property(x => x.Website).HasMaxLength(200);
        builder.Property(x => x.AuthorizedSignatoryName).HasMaxLength(150);

        builder.Property(x => x.FatcaStatus).HasMaxLength(60);
        builder.Property(x => x.GiinNumber).HasMaxLength(60);
        builder.Property(x => x.SubstantialUsOwnerName).HasMaxLength(200);
        builder.Property(x => x.SubstantialUsOwnerAddress).HasMaxLength(400);
        builder.Property(x => x.SubstantialUsOwnerTin).HasMaxLength(60);

        builder.HasOne(x => x.FundClient).WithOne(c => c.InstitutionProfile).HasForeignKey<MiFundClientInstitutionProfile>(x => x.FundClientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => x.FundClientId).IsUnique().HasFilter("[IsDeleted] = 0");
        builder.HasQueryFilter(x => !x.IsDeleted);
    }
}

internal sealed class MiFundClientBankAccountConfiguration : IEntityTypeConfiguration<MiFundClientBankAccount>
{
    public void Configure(EntityTypeBuilder<MiFundClientBankAccount> builder)
    {
        builder.ToTable("MST_FundClientBankAccount");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.AccountNumber).HasMaxLength(60).IsRequired();
        builder.Property(x => x.AccountHolderName).HasMaxLength(200).IsRequired();
        builder.Property(x => x.BicCode).HasMaxLength(30);
        builder.Property(x => x.BiMemberCode).HasMaxLength(30);
        builder.Property(x => x.ActiveStatus).HasDefaultValue(true);
        builder.Property(x => x.NoBank).HasDefaultValue(1);
        builder.HasOne(x => x.FundClient).WithMany(c => c.BankAccounts).HasForeignKey(x => x.FundClientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Bank).WithMany().HasForeignKey(x => x.BankId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.BankBranch).WithMany().HasForeignKey(x => x.BankBranchId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Currency).WithMany().HasForeignKey(x => x.CurrencyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasQueryFilter(x => !x.IsDeleted);
    }
}

internal sealed class MiFundClientBeneficialOwnerConfiguration : IEntityTypeConfiguration<MiFundClientBeneficialOwner>
{
    public void Configure(EntityTypeBuilder<MiFundClientBeneficialOwner> builder)
    {
        builder.ToTable("MST_FundClientBeneficialOwner");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.BoKind).HasMaxLength(20).IsRequired();
        builder.Property(x => x.FullName).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Relationship).HasMaxLength(80);
        builder.Property(x => x.IdentityType).HasMaxLength(30);
        builder.Property(x => x.IdentityNumber).HasMaxLength(60);
        builder.Property(x => x.Nationality).HasMaxLength(10);
        builder.Property(x => x.BirthPlace).HasMaxLength(120);
        builder.Property(x => x.Email).HasMaxLength(150);
        builder.Property(x => x.PhoneNumber).HasMaxLength(50);
        builder.Property(x => x.Occupation).HasMaxLength(120);
        builder.Property(x => x.IncomeBracket).HasMaxLength(80);
        builder.Property(x => x.SourceOfFund).HasMaxLength(120);
        builder.Property(x => x.Address).HasMaxLength(500);
        builder.Property(x => x.CompanyType).HasMaxLength(60);
        builder.Property(x => x.Characteristic).HasMaxLength(80);
        builder.Property(x => x.LineOfBusiness).HasMaxLength(120);
        builder.Property(x => x.NibNumber).HasMaxLength(60);
        builder.Property(x => x.NpwpNumber).HasMaxLength(40);
        builder.Property(x => x.OwnershipPct).HasPrecision(9, 4);
        builder.HasOne(x => x.FundClient).WithMany(c => c.BeneficialOwners).HasForeignKey(x => x.FundClientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasQueryFilter(x => !x.IsDeleted);
    }
}

internal sealed class MiFundClientFamilyMemberConfiguration : IEntityTypeConfiguration<MiFundClientFamilyMember>
{
    public void Configure(EntityTypeBuilder<MiFundClientFamilyMember> builder)
    {
        builder.ToTable("MST_FundClientFamilyMember");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Relationship).HasMaxLength(60).IsRequired();
        builder.Property(x => x.FullName).HasMaxLength(200).IsRequired();
        builder.Property(x => x.MobilePhone).HasMaxLength(50);
        builder.Property(x => x.BirthPlace).HasMaxLength(120);
        builder.Property(x => x.IdentityType).HasMaxLength(30);
        builder.Property(x => x.IdentityNumber).HasMaxLength(60);
        builder.Property(x => x.Occupation).HasMaxLength(120);
        builder.Property(x => x.IncomeBracket).HasMaxLength(80);
        builder.Property(x => x.SourceOfFund).HasMaxLength(120);
        builder.Property(x => x.OfficeName).HasMaxLength(200);
        builder.Property(x => x.JobPosition).HasMaxLength(120);
        builder.Property(x => x.Address).HasMaxLength(500);
        builder.HasOne(x => x.FundClient).WithMany(c => c.FamilyMembers).HasForeignKey(x => x.FundClientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasQueryFilter(x => !x.IsDeleted);
    }
}

internal sealed class MiFundClientHeirConfiguration : IEntityTypeConfiguration<MiFundClientHeir>
{
    public void Configure(EntityTypeBuilder<MiFundClientHeir> builder)
    {
        builder.ToTable("MST_FundClientHeir");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.FullName).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Relationship).HasMaxLength(60).IsRequired();
        builder.Property(x => x.RelationshipOther).HasMaxLength(120);
        builder.Property(x => x.Email).HasMaxLength(150);
        builder.Property(x => x.IdentityType).HasMaxLength(30);
        builder.Property(x => x.IdentityNumber).HasMaxLength(60);
        builder.Property(x => x.PhoneNumber).HasMaxLength(50);
        builder.Property(x => x.AllocationPct).HasPrecision(9, 4);
        builder.Property(x => x.Address).HasMaxLength(500);
        builder.HasOne(x => x.FundClient).WithMany(c => c.Heirs).HasForeignKey(x => x.FundClientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasQueryFilter(x => !x.IsDeleted);
    }
}

internal sealed class MiFundClientShareholderConfiguration : IEntityTypeConfiguration<MiFundClientShareholder>
{
    public void Configure(EntityTypeBuilder<MiFundClientShareholder> builder)
    {
        builder.ToTable("MST_FundClientShareholder");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.ShareholderType).HasMaxLength(20).IsRequired();
        builder.Property(x => x.FullName).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Nationality).HasMaxLength(10);
        builder.Property(x => x.IdentityOrNibNumber).HasMaxLength(60);
        builder.Property(x => x.OwnershipPct).HasPrecision(9, 4);
        builder.Property(x => x.RegisteredAddress).HasMaxLength(500);
        builder.HasOne(x => x.FundClient).WithMany(c => c.Shareholders).HasForeignKey(x => x.FundClientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasQueryFilter(x => !x.IsDeleted);
    }
}

internal sealed class MiFundClientKeyPersonConfiguration : IEntityTypeConfiguration<MiFundClientKeyPerson>
{
    public void Configure(EntityTypeBuilder<MiFundClientKeyPerson> builder)
    {
        builder.ToTable("MST_FundClientKeyPerson");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.RoleType).HasMaxLength(30).IsRequired();
        builder.Property(x => x.FullName).HasMaxLength(200).IsRequired();
        builder.Property(x => x.PositionTitle).HasMaxLength(120);
        builder.Property(x => x.Email).HasMaxLength(150);
        builder.Property(x => x.PhoneNumber).HasMaxLength(50);
        builder.Property(x => x.BirthPlace).HasMaxLength(120);
        builder.Property(x => x.Nationality).HasMaxLength(10);
        builder.Property(x => x.IdentityType).HasMaxLength(30);
        builder.Property(x => x.IdentityNumber).HasMaxLength(60);
        builder.Property(x => x.NpwpNumber).HasMaxLength(40);
        builder.Property(x => x.Address).HasMaxLength(500);
        builder.HasOne(x => x.FundClient).WithMany(c => c.KeyPersons).HasForeignKey(x => x.FundClientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasQueryFilter(x => !x.IsDeleted);
    }
}

internal sealed class MiFundClientAgentAssignmentConfiguration : IEntityTypeConfiguration<MiFundClientAgentAssignment>
{
    public void Configure(EntityTypeBuilder<MiFundClientAgentAssignment> builder)
    {
        builder.ToTable("MST_FundClientAgentAssignment");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Remarks).HasMaxLength(400);
        builder.HasOne(x => x.FundClient).WithMany(c => c.AgentAssignments).HasForeignKey(x => x.FundClientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Agent).WithMany().HasForeignKey(x => x.AgentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasQueryFilter(x => !x.IsDeleted);
    }
}

internal sealed class MiFundClientDocumentConfiguration : IEntityTypeConfiguration<MiFundClientDocument>
{
    public void Configure(EntityTypeBuilder<MiFundClientDocument> builder)
    {
        builder.ToTable("MST_FundClientDocument");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.DocumentType).HasMaxLength(50).IsRequired();
        builder.Property(x => x.DocumentNumber).HasMaxLength(100).IsRequired();
        builder.Property(x => x.FileName).HasMaxLength(250);
        builder.Property(x => x.StoragePath).HasMaxLength(500);
        builder.HasOne(x => x.FundClient).WithMany(c => c.Documents).HasForeignKey(x => x.FundClientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasQueryFilter(x => !x.IsDeleted);
    }
}

internal sealed class MiClientRiskAssessmentConfiguration : IEntityTypeConfiguration<MiClientRiskAssessment>
{
    public void Configure(EntityTypeBuilder<MiClientRiskAssessment> builder)
    {
        builder.ToTable("TRX_ClientRiskAssessment");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.ComputedRiskTierCode).HasMaxLength(40).IsRequired();
        builder.Property(x => x.PortfolioOverrideTierCode).HasMaxLength(40);
        builder.Property(x => x.Notes).HasMaxLength(500);
        builder.HasOne(x => x.FundClient).WithMany(c => c.RiskAssessments).HasForeignKey(x => x.FundClientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.ComputedRiskTier).WithMany().HasForeignKey(x => x.ComputedRiskTierId).OnDelete(DeleteBehavior.Restrict);
        builder.HasQueryFilter(x => !x.IsDeleted);
    }
}

internal sealed class MiClientAmendmentSnapshotConfiguration : IEntityTypeConfiguration<MiClientAmendmentSnapshot>
{
    public void Configure(EntityTypeBuilder<MiClientAmendmentSnapshot> builder)
    {
        builder.ToTable("LOG_ClientAmendmentSnapshot");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.ChangeType).HasMaxLength(40).IsRequired();
        builder.Property(x => x.Remarks).HasMaxLength(500);
        builder.Property(x => x.RecordedBy).HasMaxLength(150).IsRequired();
        builder.HasOne(x => x.FundClient).WithMany(c => c.AmendmentSnapshots).HasForeignKey(x => x.FundClientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.FundClientId, x.VersionNumber }).IsUnique();
    }
}
