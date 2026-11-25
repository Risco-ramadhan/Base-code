using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EnterpriseBase.Infrastructure.Persistence.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class AddProductMiPhase2 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "MST_RegularInstructionProject",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProjectCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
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
                    table.PrimaryKey("PK_MST_RegularInstructionProject", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "TRX_AperdImportBatch",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BatchNumber = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    ValueDate = table.Column<DateOnly>(type: "date", nullable: false),
                    SellingAgentCode = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    FileName = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: true),
                    TotalRows = table.Column<int>(type: "int", nullable: false),
                    ValidRows = table.Column<int>(type: "int", nullable: false),
                    PromotedRows = table.Column<int>(type: "int", nullable: false),
                    FailedRows = table.Column<int>(type: "int", nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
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
                    table.PrimaryKey("PK_TRX_AperdImportBatch", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "TRX_DistributedIncome",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FundId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CumDate = table.Column<DateOnly>(type: "date", nullable: false),
                    ExDate = table.Column<DateOnly>(type: "date", nullable: false),
                    PaymentDate = table.Column<DateOnly>(type: "date", nullable: false),
                    DistributionPolicyType = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    NavDate = table.Column<DateOnly>(type: "date", nullable: false),
                    NavPerUnit = table.Column<decimal>(type: "decimal(24,10)", precision: 24, scale: 10, nullable: false),
                    TotalCashAmount = table.Column<decimal>(type: "decimal(22,4)", precision: 22, scale: 4, nullable: false),
                    IncomePerUnit = table.Column<decimal>(type: "decimal(24,10)", precision: 24, scale: 10, nullable: false),
                    CashThresholdAmount = table.Column<decimal>(type: "decimal(22,4)", precision: 22, scale: 4, nullable: true),
                    PostingStatus = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    PostedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    PostedBy = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    RevisedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RevisedBy = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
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
                    table.PrimaryKey("PK_TRX_DistributedIncome", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TRX_DistributedIncome_MST_Fund_FundId",
                        column: x => x.FundId,
                        principalTable: "MST_Fund",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TRX_UnitClientPosition",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PositionDate = table.Column<DateOnly>(type: "date", nullable: false),
                    PositionScope = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    FundId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FundClientId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OpeningUnits = table.Column<decimal>(type: "decimal(24,10)", precision: 24, scale: 10, nullable: false),
                    SubscriptionUnits = table.Column<decimal>(type: "decimal(24,10)", precision: 24, scale: 10, nullable: false),
                    RedemptionUnits = table.Column<decimal>(type: "decimal(24,10)", precision: 24, scale: 10, nullable: false),
                    SwitchInUnits = table.Column<decimal>(type: "decimal(24,10)", precision: 24, scale: 10, nullable: false),
                    SwitchOutUnits = table.Column<decimal>(type: "decimal(24,10)", precision: 24, scale: 10, nullable: false),
                    DividendUnits = table.Column<decimal>(type: "decimal(24,10)", precision: 24, scale: 10, nullable: false),
                    ClosingUnits = table.Column<decimal>(type: "decimal(24,10)", precision: 24, scale: 10, nullable: false),
                    NavPerUnit = table.Column<decimal>(type: "decimal(24,10)", precision: 24, scale: 10, nullable: false),
                    MarketValue = table.Column<decimal>(type: "decimal(22,4)", precision: 22, scale: 4, nullable: false),
                    AverageUnitCostNav = table.Column<decimal>(type: "decimal(24,10)", precision: 24, scale: 10, nullable: false),
                    BatchTag = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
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
                    table.PrimaryKey("PK_TRX_UnitClientPosition", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TRX_UnitClientPosition_MST_FundClient_FundClientId",
                        column: x => x.FundClientId,
                        principalTable: "MST_FundClient",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TRX_UnitClientPosition_MST_Fund_FundId",
                        column: x => x.FundId,
                        principalTable: "MST_Fund",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TRX_UnitFeeSummary",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PeriodFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    PeriodTo = table.Column<DateOnly>(type: "date", nullable: false),
                    PositionDate = table.Column<DateOnly>(type: "date", nullable: false),
                    FundId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FundClientId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AgentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ClosingUnits = table.Column<decimal>(type: "decimal(24,10)", precision: 24, scale: 10, nullable: false),
                    AumValue = table.Column<decimal>(type: "decimal(22,4)", precision: 22, scale: 4, nullable: false),
                    ManagementFeePct = table.Column<decimal>(type: "decimal(9,4)", precision: 9, scale: 4, nullable: false),
                    ManagementFeeAmount = table.Column<decimal>(type: "decimal(22,4)", precision: 22, scale: 4, nullable: false),
                    SharingFeePct = table.Column<decimal>(type: "decimal(9,4)", precision: 9, scale: 4, nullable: false),
                    SharingFeeAmount = table.Column<decimal>(type: "decimal(22,4)", precision: 22, scale: 4, nullable: false),
                    BatchTag = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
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
                    table.PrimaryKey("PK_TRX_UnitFeeSummary", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TRX_UnitFeeSummary_MST_Agent_AgentId",
                        column: x => x.AgentId,
                        principalTable: "MST_Agent",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TRX_UnitFeeSummary_MST_FundClient_FundClientId",
                        column: x => x.FundClientId,
                        principalTable: "MST_FundClient",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TRX_UnitFeeSummary_MST_Fund_FundId",
                        column: x => x.FundId,
                        principalTable: "MST_Fund",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TRX_UnitReconcileBatch",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BatchNumber = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    AsOfDate = table.Column<DateOnly>(type: "date", nullable: false),
                    SourceType = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    TotalItems = table.Column<int>(type: "int", nullable: false),
                    MatchedCount = table.Column<int>(type: "int", nullable: false),
                    VarianceCount = table.Column<int>(type: "int", nullable: false),
                    AdjustedCount = table.Column<int>(type: "int", nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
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
                    table.PrimaryKey("PK_TRX_UnitReconcileBatch", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "TRX_UnitTransaction",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EntryDate = table.Column<DateOnly>(type: "date", nullable: false),
                    NavDate = table.Column<DateOnly>(type: "date", nullable: false),
                    PaymentDate = table.Column<DateOnly>(type: "date", nullable: true),
                    TransactionType = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    TransactionChannel = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    FundId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FundCashAccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CounterpartFundId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CounterpartCashAccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LinkedSwitchPairId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    FundClientId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ClientBankAccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AgentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CurrencyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InputMode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    GrossAmount = table.Column<decimal>(type: "decimal(22,4)", precision: 22, scale: 4, nullable: false),
                    FeeType = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    FeeCalculationType = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    FeePct = table.Column<decimal>(type: "decimal(9,4)", precision: 9, scale: 4, nullable: false),
                    FeeAmount = table.Column<decimal>(type: "decimal(22,4)", precision: 22, scale: 4, nullable: false),
                    TaxAmount = table.Column<decimal>(type: "decimal(22,4)", precision: 22, scale: 4, nullable: false),
                    NetAmount = table.Column<decimal>(type: "decimal(22,4)", precision: 22, scale: 4, nullable: false),
                    TotalCashAmount = table.Column<decimal>(type: "decimal(22,4)", precision: 22, scale: 4, nullable: false),
                    NavPerUnit = table.Column<decimal>(type: "decimal(24,10)", precision: 24, scale: 10, nullable: false),
                    EstimatedUnits = table.Column<decimal>(type: "decimal(24,10)", precision: 24, scale: 10, nullable: false),
                    SettledUnits = table.Column<decimal>(type: "decimal(24,10)", precision: 24, scale: 10, nullable: false),
                    PaymentMethod = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    TransferType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    SinvestReference = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    IsHighRiskBreached = table.Column<bool>(type: "bit", nullable: false),
                    BreachReason = table.Column<string>(type: "nvarchar(600)", maxLength: 600, nullable: true),
                    AperdStagingId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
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
                    table.PrimaryKey("PK_TRX_UnitTransaction", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TRX_UnitTransaction_MST_Agent_AgentId",
                        column: x => x.AgentId,
                        principalTable: "MST_Agent",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TRX_UnitTransaction_MST_Currency_CurrencyId",
                        column: x => x.CurrencyId,
                        principalTable: "MST_Currency",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TRX_UnitTransaction_MST_FundCashAccount_CounterpartCashAccountId",
                        column: x => x.CounterpartCashAccountId,
                        principalTable: "MST_FundCashAccount",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TRX_UnitTransaction_MST_FundCashAccount_FundCashAccountId",
                        column: x => x.FundCashAccountId,
                        principalTable: "MST_FundCashAccount",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TRX_UnitTransaction_MST_FundClientBankAccount_ClientBankAccountId",
                        column: x => x.ClientBankAccountId,
                        principalTable: "MST_FundClientBankAccount",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TRX_UnitTransaction_MST_FundClient_FundClientId",
                        column: x => x.FundClientId,
                        principalTable: "MST_FundClient",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TRX_UnitTransaction_MST_Fund_CounterpartFundId",
                        column: x => x.CounterpartFundId,
                        principalTable: "MST_Fund",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TRX_UnitTransaction_MST_Fund_FundId",
                        column: x => x.FundId,
                        principalTable: "MST_Fund",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MST_RegularInstruction",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FundClientId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FundId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FundCashAccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ProjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TransactionType = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    StartDate = table.Column<DateOnly>(type: "date", nullable: false),
                    ExpirationDate = table.Column<DateOnly>(type: "date", nullable: false),
                    DebitDayOfMonth = table.Column<int>(type: "int", nullable: false),
                    GrossAmount = table.Column<decimal>(type: "decimal(22,4)", precision: 22, scale: 4, nullable: false),
                    FeeType = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    FeeValue = table.Column<decimal>(type: "decimal(22,4)", precision: 22, scale: 4, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_MST_RegularInstruction", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MST_RegularInstruction_MST_FundCashAccount_FundCashAccountId",
                        column: x => x.FundCashAccountId,
                        principalTable: "MST_FundCashAccount",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MST_RegularInstruction_MST_FundClient_FundClientId",
                        column: x => x.FundClientId,
                        principalTable: "MST_FundClient",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MST_RegularInstruction_MST_Fund_FundId",
                        column: x => x.FundId,
                        principalTable: "MST_Fund",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MST_RegularInstruction_MST_RegularInstructionProject_ProjectId",
                        column: x => x.ProjectId,
                        principalTable: "MST_RegularInstructionProject",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TRX_AperdTransactionStaging",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BatchId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ValueDate = table.Column<DateOnly>(type: "date", nullable: false),
                    SellingAgentCode = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    SaReferenceNo = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    FundCode = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    ResolvedFundId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ClientSid = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    IfuaNo = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    ResolvedFundClientId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TransactionType = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    GrossAmount = table.Column<decimal>(type: "decimal(22,4)", precision: 22, scale: 4, nullable: false),
                    FeeAmount = table.Column<decimal>(type: "decimal(22,4)", precision: 22, scale: 4, nullable: false),
                    NetAmount = table.Column<decimal>(type: "decimal(22,4)", precision: 22, scale: 4, nullable: false),
                    UnitAmount = table.Column<decimal>(type: "decimal(24,10)", precision: 24, scale: 10, nullable: true),
                    PaymentStatus = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    ProcessingStatus = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    ValidationError = table.Column<string>(type: "nvarchar(600)", maxLength: 600, nullable: true),
                    PromotedUnitTransactionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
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
                    table.PrimaryKey("PK_TRX_AperdTransactionStaging", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TRX_AperdTransactionStaging_MST_FundClient_ResolvedFundClientId",
                        column: x => x.ResolvedFundClientId,
                        principalTable: "MST_FundClient",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TRX_AperdTransactionStaging_MST_Fund_ResolvedFundId",
                        column: x => x.ResolvedFundId,
                        principalTable: "MST_Fund",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TRX_AperdTransactionStaging_TRX_AperdImportBatch_BatchId",
                        column: x => x.BatchId,
                        principalTable: "TRX_AperdImportBatch",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TRX_DistributedIncomeAllocation",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DistributedIncomeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FundClientId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EligibleUnits = table.Column<decimal>(type: "decimal(24,10)", precision: 24, scale: 10, nullable: false),
                    GrossIncomeAmount = table.Column<decimal>(type: "decimal(22,4)", precision: 22, scale: 4, nullable: false),
                    TaxAmount = table.Column<decimal>(type: "decimal(22,4)", precision: 22, scale: 4, nullable: false),
                    NetIncomeAmount = table.Column<decimal>(type: "decimal(22,4)", precision: 22, scale: 4, nullable: false),
                    PayoutMode = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    ReinvestedUnits = table.Column<decimal>(type: "decimal(24,10)", precision: 24, scale: 10, nullable: false),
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
                    table.PrimaryKey("PK_TRX_DistributedIncomeAllocation", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TRX_DistributedIncomeAllocation_MST_FundClient_FundClientId",
                        column: x => x.FundClientId,
                        principalTable: "MST_FundClient",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TRX_DistributedIncomeAllocation_TRX_DistributedIncome_DistributedIncomeId",
                        column: x => x.DistributedIncomeId,
                        principalTable: "TRX_DistributedIncome",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TRX_UnitReconcileItem",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BatchId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FundId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FundClientId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ExternalAccountRef = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    InternalUnits = table.Column<decimal>(type: "decimal(24,10)", precision: 24, scale: 10, nullable: false),
                    ExternalUnits = table.Column<decimal>(type: "decimal(24,10)", precision: 24, scale: 10, nullable: false),
                    VarianceUnits = table.Column<decimal>(type: "decimal(24,10)", precision: 24, scale: 10, nullable: false),
                    MatchStatus = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    AdjustmentRemarks = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    AdjustedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    AdjustedBy = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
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
                    table.PrimaryKey("PK_TRX_UnitReconcileItem", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TRX_UnitReconcileItem_MST_FundClient_FundClientId",
                        column: x => x.FundClientId,
                        principalTable: "MST_FundClient",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TRX_UnitReconcileItem_MST_Fund_FundId",
                        column: x => x.FundId,
                        principalTable: "MST_Fund",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TRX_UnitReconcileItem_TRX_UnitReconcileBatch_BatchId",
                        column: x => x.BatchId,
                        principalTable: "TRX_UnitReconcileBatch",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MST_RegularInstruction_ApprovalStatus",
                table: "MST_RegularInstruction",
                column: "ApprovalStatus");

            migrationBuilder.CreateIndex(
                name: "IX_MST_RegularInstruction_DocumentNumber",
                table: "MST_RegularInstruction",
                column: "DocumentNumber",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_MST_RegularInstruction_FundCashAccountId",
                table: "MST_RegularInstruction",
                column: "FundCashAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_RegularInstruction_FundClientId",
                table: "MST_RegularInstruction",
                column: "FundClientId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_RegularInstruction_FundId",
                table: "MST_RegularInstruction",
                column: "FundId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_RegularInstruction_ProjectId",
                table: "MST_RegularInstruction",
                column: "ProjectId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_RegularInstructionProject_ApprovalStatus",
                table: "MST_RegularInstructionProject",
                column: "ApprovalStatus");

            migrationBuilder.CreateIndex(
                name: "IX_MST_RegularInstructionProject_DocumentNumber",
                table: "MST_RegularInstructionProject",
                column: "DocumentNumber",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_MST_RegularInstructionProject_ProjectCode",
                table: "MST_RegularInstructionProject",
                column: "ProjectCode",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_AperdImportBatch_BatchNumber",
                table: "TRX_AperdImportBatch",
                column: "BatchNumber",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_AperdTransactionStaging_BatchId",
                table: "TRX_AperdTransactionStaging",
                column: "BatchId");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_AperdTransactionStaging_ResolvedFundClientId",
                table: "TRX_AperdTransactionStaging",
                column: "ResolvedFundClientId");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_AperdTransactionStaging_ResolvedFundId",
                table: "TRX_AperdTransactionStaging",
                column: "ResolvedFundId");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_AperdTransactionStaging_SellingAgentCode_SaReferenceNo",
                table: "TRX_AperdTransactionStaging",
                columns: new[] { "SellingAgentCode", "SaReferenceNo" });

            migrationBuilder.CreateIndex(
                name: "IX_TRX_DistributedIncome_ApprovalStatus",
                table: "TRX_DistributedIncome",
                column: "ApprovalStatus");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_DistributedIncome_DocumentNumber",
                table: "TRX_DistributedIncome",
                column: "DocumentNumber",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_DistributedIncome_FundId_CumDate",
                table: "TRX_DistributedIncome",
                columns: new[] { "FundId", "CumDate" });

            migrationBuilder.CreateIndex(
                name: "IX_TRX_DistributedIncomeAllocation_DistributedIncomeId",
                table: "TRX_DistributedIncomeAllocation",
                column: "DistributedIncomeId");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_DistributedIncomeAllocation_FundClientId",
                table: "TRX_DistributedIncomeAllocation",
                column: "FundClientId");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_UnitClientPosition_FundClientId",
                table: "TRX_UnitClientPosition",
                column: "FundClientId");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_UnitClientPosition_FundId",
                table: "TRX_UnitClientPosition",
                column: "FundId");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_UnitClientPosition_PositionDate_FundId_FundClientId_PositionScope",
                table: "TRX_UnitClientPosition",
                columns: new[] { "PositionDate", "FundId", "FundClientId", "PositionScope" },
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_UnitFeeSummary_AgentId",
                table: "TRX_UnitFeeSummary",
                column: "AgentId");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_UnitFeeSummary_FundClientId",
                table: "TRX_UnitFeeSummary",
                column: "FundClientId");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_UnitFeeSummary_FundId",
                table: "TRX_UnitFeeSummary",
                column: "FundId");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_UnitFeeSummary_PositionDate_FundId_FundClientId",
                table: "TRX_UnitFeeSummary",
                columns: new[] { "PositionDate", "FundId", "FundClientId" });

            migrationBuilder.CreateIndex(
                name: "IX_TRX_UnitReconcileBatch_BatchNumber",
                table: "TRX_UnitReconcileBatch",
                column: "BatchNumber",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_UnitReconcileItem_BatchId",
                table: "TRX_UnitReconcileItem",
                column: "BatchId");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_UnitReconcileItem_FundClientId",
                table: "TRX_UnitReconcileItem",
                column: "FundClientId");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_UnitReconcileItem_FundId",
                table: "TRX_UnitReconcileItem",
                column: "FundId");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_UnitTransaction_AgentId",
                table: "TRX_UnitTransaction",
                column: "AgentId");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_UnitTransaction_ApprovalStatus",
                table: "TRX_UnitTransaction",
                column: "ApprovalStatus");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_UnitTransaction_ClientBankAccountId",
                table: "TRX_UnitTransaction",
                column: "ClientBankAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_UnitTransaction_CounterpartCashAccountId",
                table: "TRX_UnitTransaction",
                column: "CounterpartCashAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_UnitTransaction_CounterpartFundId",
                table: "TRX_UnitTransaction",
                column: "CounterpartFundId");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_UnitTransaction_CurrencyId",
                table: "TRX_UnitTransaction",
                column: "CurrencyId");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_UnitTransaction_DocumentNumber",
                table: "TRX_UnitTransaction",
                column: "DocumentNumber",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_UnitTransaction_FundCashAccountId",
                table: "TRX_UnitTransaction",
                column: "FundCashAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_UnitTransaction_FundClientId_NavDate",
                table: "TRX_UnitTransaction",
                columns: new[] { "FundClientId", "NavDate" });

            migrationBuilder.CreateIndex(
                name: "IX_TRX_UnitTransaction_FundId",
                table: "TRX_UnitTransaction",
                column: "FundId");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_UnitTransaction_LinkedSwitchPairId",
                table: "TRX_UnitTransaction",
                column: "LinkedSwitchPairId");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_UnitTransaction_NavDate_FundId_TransactionType",
                table: "TRX_UnitTransaction",
                columns: new[] { "NavDate", "FundId", "TransactionType" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MST_RegularInstruction");

            migrationBuilder.DropTable(
                name: "TRX_AperdTransactionStaging");

            migrationBuilder.DropTable(
                name: "TRX_DistributedIncomeAllocation");

            migrationBuilder.DropTable(
                name: "TRX_UnitClientPosition");

            migrationBuilder.DropTable(
                name: "TRX_UnitFeeSummary");

            migrationBuilder.DropTable(
                name: "TRX_UnitReconcileItem");

            migrationBuilder.DropTable(
                name: "TRX_UnitTransaction");

            migrationBuilder.DropTable(
                name: "MST_RegularInstructionProject");

            migrationBuilder.DropTable(
                name: "TRX_AperdImportBatch");

            migrationBuilder.DropTable(
                name: "TRX_DistributedIncome");

            migrationBuilder.DropTable(
                name: "TRX_UnitReconcileBatch");
        }
    }
}
