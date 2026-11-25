using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EnterpriseBase.Infrastructure.Persistence.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class AddProductMiPhase3 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "MST_FundExposureLimit",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FundId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RuleCategory = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    TargetCode = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    MinRating = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    MinPct = table.Column<decimal>(type: "decimal(9,4)", precision: 9, scale: 4, nullable: true),
                    MaxPct = table.Column<decimal>(type: "decimal(9,4)", precision: 9, scale: 4, nullable: true),
                    IsHardBlock = table.Column<bool>(type: "bit", nullable: false),
                    EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    EffectiveTo = table.Column<DateOnly>(type: "date", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    DocumentNumber = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    ApprovalStatus = table.Column<int>(type: "int", nullable: false),
                    CurrentStepOrder = table.Column<int>(type: "int", nullable: false),
                    TotalSteps = table.Column<int>(type: "int", nullable: false),
                    ApprovalInstanceId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SubmittedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    SubmittedBy = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    FinalizedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    FinalizedBy = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    StatusRemarks = table.Column<string>(type: "nvarchar(600)", maxLength: 600, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MST_FundExposureLimit", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MST_FundExposureLimit_MST_Fund_FundId",
                        column: x => x.FundId,
                        principalTable: "MST_Fund",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TRX_AmlTransactionAlert",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AlertDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    FundId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    FundClientId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AmlRuleCode = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    TransactionAmount = table.Column<decimal>(type: "decimal(22,4)", precision: 22, scale: 4, nullable: false),
                    TriggerSummary = table.Column<string>(type: "nvarchar(600)", maxLength: 600, nullable: false),
                    ResolutionStatus = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    ResolutionNotes = table.Column<string>(type: "nvarchar(600)", maxLength: 600, nullable: true),
                    ResolvedBy = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    ResolvedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TRX_AmlTransactionAlert", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TRX_AmlTransactionAlert_MST_FundClient_FundClientId",
                        column: x => x.FundClientId,
                        principalTable: "MST_FundClient",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TRX_AmlTransactionAlert_MST_Fund_FundId",
                        column: x => x.FundId,
                        principalTable: "MST_Fund",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TRX_AssetMovement",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MovementDate = table.Column<DateOnly>(type: "date", nullable: false),
                    FromFundId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ToFundId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InstrumentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InstrumentGroup = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    CurrentBalanceUnits = table.Column<decimal>(type: "decimal(24,10)", precision: 24, scale: 10, nullable: false),
                    MovePercentage = table.Column<decimal>(type: "decimal(9,4)", precision: 9, scale: 4, nullable: false),
                    MoveUnits = table.Column<decimal>(type: "decimal(24,10)", precision: 24, scale: 10, nullable: false),
                    ValuationPrice = table.Column<decimal>(type: "decimal(24,10)", precision: 24, scale: 10, nullable: false),
                    MoveValue = table.Column<decimal>(type: "decimal(22,4)", precision: 22, scale: 4, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    DocumentNumber = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    ApprovalStatus = table.Column<int>(type: "int", nullable: false),
                    CurrentStepOrder = table.Column<int>(type: "int", nullable: false),
                    TotalSteps = table.Column<int>(type: "int", nullable: false),
                    ApprovalInstanceId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SubmittedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    SubmittedBy = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    FinalizedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    FinalizedBy = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    StatusRemarks = table.Column<string>(type: "nvarchar(600)", maxLength: 600, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TRX_AssetMovement", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TRX_AssetMovement_MST_Fund_FromFundId",
                        column: x => x.FromFundId,
                        principalTable: "MST_Fund",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TRX_AssetMovement_MST_Fund_ToFundId",
                        column: x => x.ToFundId,
                        principalTable: "MST_Fund",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TRX_AssetMovement_MST_Instrument_InstrumentId",
                        column: x => x.InstrumentId,
                        principalTable: "MST_Instrument",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TRX_CorporateAction",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InstrumentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ActionType = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    CumDate = table.Column<DateOnly>(type: "date", nullable: false),
                    ExDate = table.Column<DateOnly>(type: "date", nullable: false),
                    RecordingDate = table.Column<DateOnly>(type: "date", nullable: false),
                    PaymentDate = table.Column<DateOnly>(type: "date", nullable: false),
                    RatioNumerator = table.Column<decimal>(type: "decimal(18,6)", precision: 18, scale: 6, nullable: true),
                    RatioDenominator = table.Column<decimal>(type: "decimal(18,6)", precision: 18, scale: 6, nullable: true),
                    AmountPerUnit = table.Column<decimal>(type: "decimal(24,10)", precision: 24, scale: 10, nullable: false),
                    TaxRatePct = table.Column<decimal>(type: "decimal(9,4)", precision: 9, scale: 4, nullable: false),
                    AccountingGenerated = table.Column<bool>(type: "bit", nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    DocumentNumber = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    ApprovalStatus = table.Column<int>(type: "int", nullable: false),
                    CurrentStepOrder = table.Column<int>(type: "int", nullable: false),
                    TotalSteps = table.Column<int>(type: "int", nullable: false),
                    ApprovalInstanceId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SubmittedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    SubmittedBy = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    FinalizedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    FinalizedBy = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    StatusRemarks = table.Column<string>(type: "nvarchar(600)", maxLength: 600, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TRX_CorporateAction", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TRX_CorporateAction_MST_Instrument_InstrumentId",
                        column: x => x.InstrumentId,
                        principalTable: "MST_Instrument",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TRX_Exercise",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ExerciseDate = table.Column<DateOnly>(type: "date", nullable: false),
                    FundId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SourceInstrumentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TargetInstrumentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ExerciseQuantity = table.Column<decimal>(type: "decimal(24,10)", precision: 24, scale: 10, nullable: false),
                    ExercisePrice = table.Column<decimal>(type: "decimal(24,10)", precision: 24, scale: 10, nullable: false),
                    TotalExerciseAmount = table.Column<decimal>(type: "decimal(22,4)", precision: 22, scale: 4, nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    DocumentNumber = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    ApprovalStatus = table.Column<int>(type: "int", nullable: false),
                    CurrentStepOrder = table.Column<int>(type: "int", nullable: false),
                    TotalSteps = table.Column<int>(type: "int", nullable: false),
                    ApprovalInstanceId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SubmittedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    SubmittedBy = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    FinalizedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    FinalizedBy = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    StatusRemarks = table.Column<string>(type: "nvarchar(600)", maxLength: 600, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TRX_Exercise", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TRX_Exercise_MST_Fund_FundId",
                        column: x => x.FundId,
                        principalTable: "MST_Fund",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TRX_Exercise_MST_Instrument_SourceInstrumentId",
                        column: x => x.SourceInstrumentId,
                        principalTable: "MST_Instrument",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TRX_Exercise_MST_Instrument_TargetInstrumentId",
                        column: x => x.TargetInstrumentId,
                        principalTable: "MST_Instrument",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TRX_HighRiskAlert",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AlertDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    AlertSource = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    AlertCategory = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    ReferenceEntityType = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    ReferenceEntityId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ReferenceDocNo = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                    FundId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    FundClientId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TriggerReason = table.Column<string>(type: "nvarchar(600)", maxLength: 600, nullable: false),
                    ResolutionStatus = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    ResolutionNotes = table.Column<string>(type: "nvarchar(600)", maxLength: 600, nullable: true),
                    ResolvedBy = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    ResolvedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TRX_HighRiskAlert", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TRX_HighRiskAlert_MST_FundClient_FundClientId",
                        column: x => x.FundClientId,
                        principalTable: "MST_FundClient",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TRX_HighRiskAlert_MST_Fund_FundId",
                        column: x => x.FundId,
                        principalTable: "MST_Fund",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TRX_InvestmentOrder",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrderDate = table.Column<DateOnly>(type: "date", nullable: false),
                    ValueDate = table.Column<DateOnly>(type: "date", nullable: false),
                    FundId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FundCashAccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    InstrumentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CurrencyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InstrumentGroup = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    OrderAction = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    InputMethod = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    OrderQuantity = table.Column<decimal>(type: "decimal(24,10)", precision: 24, scale: 10, nullable: false),
                    TargetPrice = table.Column<decimal>(type: "decimal(24,10)", precision: 24, scale: 10, nullable: false),
                    OrderGrossAmount = table.Column<decimal>(type: "decimal(22,4)", precision: 22, scale: 4, nullable: false),
                    CashAvailableSnapshot = table.Column<decimal>(type: "decimal(22,4)", precision: 22, scale: 4, nullable: false),
                    AumNettSnapshot = table.Column<decimal>(type: "decimal(22,4)", precision: 22, scale: 4, nullable: false),
                    DealingStatus = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    SettlementStatus = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    IsExposureBreached = table.Column<bool>(type: "bit", nullable: false),
                    BreachNotes = table.Column<string>(type: "nvarchar(600)", maxLength: 600, nullable: true),
                    Remarks = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    DocumentNumber = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    ApprovalStatus = table.Column<int>(type: "int", nullable: false),
                    CurrentStepOrder = table.Column<int>(type: "int", nullable: false),
                    TotalSteps = table.Column<int>(type: "int", nullable: false),
                    ApprovalInstanceId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SubmittedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    SubmittedBy = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    FinalizedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    FinalizedBy = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    StatusRemarks = table.Column<string>(type: "nvarchar(600)", maxLength: 600, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TRX_InvestmentOrder", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TRX_InvestmentOrder_MST_Currency_CurrencyId",
                        column: x => x.CurrencyId,
                        principalTable: "MST_Currency",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TRX_InvestmentOrder_MST_FundCashAccount_FundCashAccountId",
                        column: x => x.FundCashAccountId,
                        principalTable: "MST_FundCashAccount",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TRX_InvestmentOrder_MST_Fund_FundId",
                        column: x => x.FundId,
                        principalTable: "MST_Fund",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TRX_InvestmentOrder_MST_Instrument_InstrumentId",
                        column: x => x.InstrumentId,
                        principalTable: "MST_Instrument",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TRX_CorporateActionEntitlement",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CorporateActionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FundId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EligibleQuantity = table.Column<decimal>(type: "decimal(24,10)", precision: 24, scale: 10, nullable: false),
                    GrossEntitlementAmount = table.Column<decimal>(type: "decimal(22,4)", precision: 22, scale: 4, nullable: false),
                    TaxAmount = table.Column<decimal>(type: "decimal(22,4)", precision: 22, scale: 4, nullable: false),
                    NetEntitlementAmount = table.Column<decimal>(type: "decimal(22,4)", precision: 22, scale: 4, nullable: false),
                    AdditionalUnits = table.Column<decimal>(type: "decimal(24,10)", precision: 24, scale: 10, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TRX_CorporateActionEntitlement", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TRX_CorporateActionEntitlement_MST_Fund_FundId",
                        column: x => x.FundId,
                        principalTable: "MST_Fund",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TRX_CorporateActionEntitlement_TRX_CorporateAction_CorporateActionId",
                        column: x => x.CorporateActionId,
                        principalTable: "TRX_CorporateAction",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TRX_InvestmentExecution",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InvestmentOrderId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CounterpartId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CounterpartCommissionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DealDate = table.Column<DateOnly>(type: "date", nullable: false),
                    DonePrice = table.Column<decimal>(type: "decimal(24,10)", precision: 24, scale: 10, nullable: false),
                    DoneLot = table.Column<decimal>(type: "decimal(24,10)", precision: 24, scale: 10, nullable: false),
                    DoneVolume = table.Column<decimal>(type: "decimal(24,10)", precision: 24, scale: 10, nullable: false),
                    PrincipalAmount = table.Column<decimal>(type: "decimal(22,4)", precision: 22, scale: 4, nullable: false),
                    AcqDate = table.Column<DateOnly>(type: "date", nullable: true),
                    AcqPrice = table.Column<decimal>(type: "decimal(24,10)", precision: 24, scale: 10, nullable: true),
                    AcqVolume = table.Column<decimal>(type: "decimal(24,10)", precision: 24, scale: 10, nullable: true),
                    CommissionAmount = table.Column<decimal>(type: "decimal(22,4)", precision: 22, scale: 4, nullable: false),
                    LevyAmount = table.Column<decimal>(type: "decimal(22,4)", precision: 22, scale: 4, nullable: false),
                    KpeiAmount = table.Column<decimal>(type: "decimal(22,4)", precision: 22, scale: 4, nullable: false),
                    VatAmount = table.Column<decimal>(type: "decimal(22,4)", precision: 22, scale: 4, nullable: false),
                    WhtAmount = table.Column<decimal>(type: "decimal(22,4)", precision: 22, scale: 4, nullable: false),
                    CapitalGainTaxAmount = table.Column<decimal>(type: "decimal(22,4)", precision: 22, scale: 4, nullable: false),
                    NetProceeds = table.Column<decimal>(type: "decimal(22,4)", precision: 22, scale: 4, nullable: false),
                    BrokerReference = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    DocumentNumber = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    ApprovalStatus = table.Column<int>(type: "int", nullable: false),
                    CurrentStepOrder = table.Column<int>(type: "int", nullable: false),
                    TotalSteps = table.Column<int>(type: "int", nullable: false),
                    ApprovalInstanceId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SubmittedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    SubmittedBy = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    FinalizedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    FinalizedBy = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    StatusRemarks = table.Column<string>(type: "nvarchar(600)", maxLength: 600, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TRX_InvestmentExecution", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TRX_InvestmentExecution_MST_CounterpartCommission_CounterpartCommissionId",
                        column: x => x.CounterpartCommissionId,
                        principalTable: "MST_CounterpartCommission",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TRX_InvestmentExecution_MST_Counterpart_CounterpartId",
                        column: x => x.CounterpartId,
                        principalTable: "MST_Counterpart",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TRX_InvestmentExecution_TRX_InvestmentOrder_InvestmentOrderId",
                        column: x => x.InvestmentOrderId,
                        principalTable: "TRX_InvestmentOrder",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TRX_OrderBondDetail",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InvestmentOrderId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BondSubType = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    NominalAmount = table.Column<decimal>(type: "decimal(22,4)", precision: 22, scale: 4, nullable: false),
                    CleanPrice = table.Column<decimal>(type: "decimal(24,10)", precision: 24, scale: 10, nullable: false),
                    YieldPct = table.Column<decimal>(type: "decimal(9,4)", precision: 9, scale: 4, nullable: true),
                    AccruedDays = table.Column<int>(type: "int", nullable: false),
                    AccruedInterest = table.Column<decimal>(type: "decimal(22,4)", precision: 22, scale: 4, nullable: false),
                    IsNettMode = table.Column<bool>(type: "bit", nullable: false),
                    IsCrossFund = table.Column<bool>(type: "bit", nullable: false),
                    CounterpartFundId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TRX_OrderBondDetail", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TRX_OrderBondDetail_MST_Fund_CounterpartFundId",
                        column: x => x.CounterpartFundId,
                        principalTable: "MST_Fund",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TRX_OrderBondDetail_TRX_InvestmentOrder_InvestmentOrderId",
                        column: x => x.InvestmentOrderId,
                        principalTable: "TRX_InvestmentOrder",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TRX_OrderEquityDetail",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InvestmentOrderId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrderLots = table.Column<decimal>(type: "decimal(24,10)", precision: 24, scale: 10, nullable: false),
                    BoardType = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    IsOffshore = table.Column<bool>(type: "bit", nullable: false),
                    FxCurrencyId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    FxRate = table.Column<decimal>(type: "decimal(24,10)", precision: 24, scale: 10, nullable: true),
                    IndicativeBrokerId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TRX_OrderEquityDetail", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TRX_OrderEquityDetail_MST_Counterpart_IndicativeBrokerId",
                        column: x => x.IndicativeBrokerId,
                        principalTable: "MST_Counterpart",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TRX_OrderEquityDetail_MST_Currency_FxCurrencyId",
                        column: x => x.FxCurrencyId,
                        principalTable: "MST_Currency",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TRX_OrderEquityDetail_TRX_InvestmentOrder_InvestmentOrderId",
                        column: x => x.InvestmentOrderId,
                        principalTable: "TRX_InvestmentOrder",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TRX_OrderMutualFundDetail",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InvestmentOrderId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EstimatedNav = table.Column<decimal>(type: "decimal(24,10)", precision: 24, scale: 10, nullable: false),
                    EstimatedUnits = table.Column<decimal>(type: "decimal(24,10)", precision: 24, scale: 10, nullable: false),
                    FeePct = table.Column<decimal>(type: "decimal(9,4)", precision: 9, scale: 4, nullable: false),
                    FeeAmount = table.Column<decimal>(type: "decimal(22,4)", precision: 22, scale: 4, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TRX_OrderMutualFundDetail", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TRX_OrderMutualFundDetail_TRX_InvestmentOrder_InvestmentOrderId",
                        column: x => x.InvestmentOrderId,
                        principalTable: "TRX_InvestmentOrder",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TRX_OrderTimeDepositDetail",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InvestmentOrderId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BankId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BankBranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ParentDepositOrderId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PrincipalAmount = table.Column<decimal>(type: "decimal(22,4)", precision: 22, scale: 4, nullable: false),
                    InterestRatePct = table.Column<decimal>(type: "decimal(9,4)", precision: 9, scale: 4, nullable: false),
                    InterestDaysBasis = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    PlacementDate = table.Column<DateOnly>(type: "date", nullable: false),
                    MaturityDate = table.Column<DateOnly>(type: "date", nullable: false),
                    TenorDays = table.Column<int>(type: "int", nullable: false),
                    InterestPaymentType = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    AmountToTransfer = table.Column<decimal>(type: "decimal(22,4)", precision: 22, scale: 4, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TRX_OrderTimeDepositDetail", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TRX_OrderTimeDepositDetail_MST_BankBranch_BankBranchId",
                        column: x => x.BankBranchId,
                        principalTable: "MST_BankBranch",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TRX_OrderTimeDepositDetail_MST_Bank_BankId",
                        column: x => x.BankId,
                        principalTable: "MST_Bank",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TRX_OrderTimeDepositDetail_TRX_InvestmentOrder_InvestmentOrderId",
                        column: x => x.InvestmentOrderId,
                        principalTable: "TRX_InvestmentOrder",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TRX_InvestmentSettlement",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InvestmentExecutionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ScheduledSettlementDate = table.Column<DateOnly>(type: "date", nullable: false),
                    ActualSettlementDate = table.Column<DateOnly>(type: "date", nullable: true),
                    SettlementMode = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    FundCashAccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SettlementAmount = table.Column<decimal>(type: "decimal(22,4)", precision: 22, scale: 4, nullable: false),
                    IsMaturedDeposit = table.Column<bool>(type: "bit", nullable: false),
                    PtpExportedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    SettlementStatus = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    SettlementReference = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    DocumentNumber = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    ApprovalStatus = table.Column<int>(type: "int", nullable: false),
                    CurrentStepOrder = table.Column<int>(type: "int", nullable: false),
                    TotalSteps = table.Column<int>(type: "int", nullable: false),
                    ApprovalInstanceId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SubmittedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    SubmittedBy = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    FinalizedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    FinalizedBy = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    StatusRemarks = table.Column<string>(type: "nvarchar(600)", maxLength: 600, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TRX_InvestmentSettlement", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TRX_InvestmentSettlement_MST_FundCashAccount_FundCashAccountId",
                        column: x => x.FundCashAccountId,
                        principalTable: "MST_FundCashAccount",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TRX_InvestmentSettlement_TRX_InvestmentExecution_InvestmentExecutionId",
                        column: x => x.InvestmentExecutionId,
                        principalTable: "TRX_InvestmentExecution",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MST_FundExposureLimit_ApprovalStatus",
                table: "MST_FundExposureLimit",
                column: "ApprovalStatus");

            migrationBuilder.CreateIndex(
                name: "IX_MST_FundExposureLimit_DocumentNumber",
                table: "MST_FundExposureLimit",
                column: "DocumentNumber",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_MST_FundExposureLimit_FundId",
                table: "MST_FundExposureLimit",
                column: "FundId");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_AmlTransactionAlert_FundClientId",
                table: "TRX_AmlTransactionAlert",
                column: "FundClientId");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_AmlTransactionAlert_FundId",
                table: "TRX_AmlTransactionAlert",
                column: "FundId");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_AssetMovement_ApprovalStatus",
                table: "TRX_AssetMovement",
                column: "ApprovalStatus");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_AssetMovement_DocumentNumber",
                table: "TRX_AssetMovement",
                column: "DocumentNumber",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_AssetMovement_FromFundId",
                table: "TRX_AssetMovement",
                column: "FromFundId");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_AssetMovement_InstrumentId",
                table: "TRX_AssetMovement",
                column: "InstrumentId");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_AssetMovement_ToFundId",
                table: "TRX_AssetMovement",
                column: "ToFundId");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_CorporateAction_ApprovalStatus",
                table: "TRX_CorporateAction",
                column: "ApprovalStatus");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_CorporateAction_DocumentNumber",
                table: "TRX_CorporateAction",
                column: "DocumentNumber",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_CorporateAction_InstrumentId",
                table: "TRX_CorporateAction",
                column: "InstrumentId");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_CorporateActionEntitlement_CorporateActionId",
                table: "TRX_CorporateActionEntitlement",
                column: "CorporateActionId");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_CorporateActionEntitlement_FundId",
                table: "TRX_CorporateActionEntitlement",
                column: "FundId");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_Exercise_ApprovalStatus",
                table: "TRX_Exercise",
                column: "ApprovalStatus");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_Exercise_DocumentNumber",
                table: "TRX_Exercise",
                column: "DocumentNumber",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_Exercise_FundId",
                table: "TRX_Exercise",
                column: "FundId");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_Exercise_SourceInstrumentId",
                table: "TRX_Exercise",
                column: "SourceInstrumentId");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_Exercise_TargetInstrumentId",
                table: "TRX_Exercise",
                column: "TargetInstrumentId");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_HighRiskAlert_FundClientId",
                table: "TRX_HighRiskAlert",
                column: "FundClientId");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_HighRiskAlert_FundId",
                table: "TRX_HighRiskAlert",
                column: "FundId");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_InvestmentExecution_ApprovalStatus",
                table: "TRX_InvestmentExecution",
                column: "ApprovalStatus");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_InvestmentExecution_CounterpartCommissionId",
                table: "TRX_InvestmentExecution",
                column: "CounterpartCommissionId");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_InvestmentExecution_CounterpartId",
                table: "TRX_InvestmentExecution",
                column: "CounterpartId");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_InvestmentExecution_DealDate",
                table: "TRX_InvestmentExecution",
                column: "DealDate");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_InvestmentExecution_DocumentNumber",
                table: "TRX_InvestmentExecution",
                column: "DocumentNumber",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_InvestmentExecution_InvestmentOrderId",
                table: "TRX_InvestmentExecution",
                column: "InvestmentOrderId");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_InvestmentOrder_ApprovalStatus",
                table: "TRX_InvestmentOrder",
                column: "ApprovalStatus");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_InvestmentOrder_CurrencyId",
                table: "TRX_InvestmentOrder",
                column: "CurrencyId");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_InvestmentOrder_DocumentNumber",
                table: "TRX_InvestmentOrder",
                column: "DocumentNumber",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_InvestmentOrder_FundCashAccountId",
                table: "TRX_InvestmentOrder",
                column: "FundCashAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_InvestmentOrder_FundId",
                table: "TRX_InvestmentOrder",
                column: "FundId");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_InvestmentOrder_InstrumentId",
                table: "TRX_InvestmentOrder",
                column: "InstrumentId");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_InvestmentOrder_OrderDate_FundId_InstrumentGroup",
                table: "TRX_InvestmentOrder",
                columns: new[] { "OrderDate", "FundId", "InstrumentGroup" });

            migrationBuilder.CreateIndex(
                name: "IX_TRX_InvestmentSettlement_ApprovalStatus",
                table: "TRX_InvestmentSettlement",
                column: "ApprovalStatus");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_InvestmentSettlement_DocumentNumber",
                table: "TRX_InvestmentSettlement",
                column: "DocumentNumber",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_InvestmentSettlement_FundCashAccountId",
                table: "TRX_InvestmentSettlement",
                column: "FundCashAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_InvestmentSettlement_InvestmentExecutionId",
                table: "TRX_InvestmentSettlement",
                column: "InvestmentExecutionId");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_OrderBondDetail_CounterpartFundId",
                table: "TRX_OrderBondDetail",
                column: "CounterpartFundId");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_OrderBondDetail_InvestmentOrderId",
                table: "TRX_OrderBondDetail",
                column: "InvestmentOrderId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TRX_OrderEquityDetail_FxCurrencyId",
                table: "TRX_OrderEquityDetail",
                column: "FxCurrencyId");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_OrderEquityDetail_IndicativeBrokerId",
                table: "TRX_OrderEquityDetail",
                column: "IndicativeBrokerId");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_OrderEquityDetail_InvestmentOrderId",
                table: "TRX_OrderEquityDetail",
                column: "InvestmentOrderId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TRX_OrderMutualFundDetail_InvestmentOrderId",
                table: "TRX_OrderMutualFundDetail",
                column: "InvestmentOrderId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TRX_OrderTimeDepositDetail_BankBranchId",
                table: "TRX_OrderTimeDepositDetail",
                column: "BankBranchId");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_OrderTimeDepositDetail_BankId",
                table: "TRX_OrderTimeDepositDetail",
                column: "BankId");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_OrderTimeDepositDetail_InvestmentOrderId",
                table: "TRX_OrderTimeDepositDetail",
                column: "InvestmentOrderId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MST_FundExposureLimit");

            migrationBuilder.DropTable(
                name: "TRX_AmlTransactionAlert");

            migrationBuilder.DropTable(
                name: "TRX_AssetMovement");

            migrationBuilder.DropTable(
                name: "TRX_CorporateActionEntitlement");

            migrationBuilder.DropTable(
                name: "TRX_Exercise");

            migrationBuilder.DropTable(
                name: "TRX_HighRiskAlert");

            migrationBuilder.DropTable(
                name: "TRX_InvestmentSettlement");

            migrationBuilder.DropTable(
                name: "TRX_OrderBondDetail");

            migrationBuilder.DropTable(
                name: "TRX_OrderEquityDetail");

            migrationBuilder.DropTable(
                name: "TRX_OrderMutualFundDetail");

            migrationBuilder.DropTable(
                name: "TRX_OrderTimeDepositDetail");

            migrationBuilder.DropTable(
                name: "TRX_CorporateAction");

            migrationBuilder.DropTable(
                name: "TRX_InvestmentExecution");

            migrationBuilder.DropTable(
                name: "TRX_InvestmentOrder");
        }
    }
}
