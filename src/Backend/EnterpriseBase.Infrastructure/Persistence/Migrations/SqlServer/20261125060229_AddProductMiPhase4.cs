using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EnterpriseBase.Infrastructure.Persistence.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class AddProductMiPhase4 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "MST_ChartOfAccountMapping",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CustodianBankId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CustodianAccountCode = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    CustodianAccountName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    InternalAccountCode = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    InternalAccountName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    NormalBalance = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    ToleranceAmount = table.Column<decimal>(type: "decimal(22,4)", precision: 22, scale: 4, nullable: false),
                    JournalEventCode = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_MST_ChartOfAccountMapping", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MST_ChartOfAccountMapping_MST_Bank_CustodianBankId",
                        column: x => x.CustodianBankId,
                        principalTable: "MST_Bank",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TRX_EodBatchRun",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BatchNumber = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    ValuationDate = table.Column<DateOnly>(type: "date", nullable: false),
                    FundId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    BatchScope = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    RunStatus = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    StepSummaryJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    LogMessages = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    SupersededByBatchId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    VoidReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    VoidedBy = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    VoidedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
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
                    table.PrimaryKey("PK_TRX_EodBatchRun", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TRX_EodBatchRun_MST_Fund_FundId",
                        column: x => x.FundId,
                        principalTable: "MST_Fund",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TRX_TbReconcileBatch",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ValueDate = table.Column<DateOnly>(type: "date", nullable: false),
                    CustodianBankId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FundId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IsMultishareParent = table.Column<bool>(type: "bit", nullable: false),
                    TotalAccounts = table.Column<int>(type: "int", nullable: false),
                    MatchedCount = table.Column<int>(type: "int", nullable: false),
                    WithinToleranceCount = table.Column<int>(type: "int", nullable: false),
                    MismatchCount = table.Column<int>(type: "int", nullable: false),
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
                    table.PrimaryKey("PK_TRX_TbReconcileBatch", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TRX_TbReconcileBatch_MST_Bank_CustodianBankId",
                        column: x => x.CustodianBankId,
                        principalTable: "MST_Bank",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TRX_TbReconcileBatch_MST_Fund_FundId",
                        column: x => x.FundId,
                        principalTable: "MST_Fund",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TRX_TbReconcileLock",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ValueDate = table.Column<DateOnly>(type: "date", nullable: false),
                    FundId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IsLocked = table.Column<bool>(type: "bit", nullable: false),
                    LockedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LockedBy = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    UnlockedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UnlockedBy = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    Remarks = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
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
                    table.PrimaryKey("PK_TRX_TbReconcileLock", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TRX_TbReconcileLock_MST_Fund_FundId",
                        column: x => x.FundId,
                        principalTable: "MST_Fund",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TRX_CloseNav",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EodBatchRunId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    NavDate = table.Column<DateOnly>(type: "date", nullable: false),
                    FundId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TotalAssets = table.Column<decimal>(type: "decimal(22,4)", precision: 22, scale: 4, nullable: false),
                    TotalLiabilities = table.Column<decimal>(type: "decimal(22,4)", precision: 22, scale: 4, nullable: false),
                    NetAssetValue = table.Column<decimal>(type: "decimal(22,4)", precision: 22, scale: 4, nullable: false),
                    OutstandingUnits = table.Column<decimal>(type: "decimal(24,10)", precision: 24, scale: 10, nullable: false),
                    NavPerUnit = table.Column<decimal>(type: "decimal(24,10)", precision: 24, scale: 10, nullable: false),
                    NavSource = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    IsSyncedToClosePrice = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_TRX_CloseNav", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TRX_CloseNav_MST_Fund_FundId",
                        column: x => x.FundId,
                        principalTable: "MST_Fund",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TRX_CloseNav_TRX_EodBatchRun_EodBatchRunId",
                        column: x => x.EodBatchRunId,
                        principalTable: "TRX_EodBatchRun",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TRX_JournalHeader",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    JournalNumber = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    EodBatchRunId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PostingDate = table.Column<DateOnly>(type: "date", nullable: false),
                    FundId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    JournalEventCode = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    SourceEntityType = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                    SourceEntityId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    TotalDebit = table.Column<decimal>(type: "decimal(22,4)", precision: 22, scale: 4, nullable: false),
                    TotalCredit = table.Column<decimal>(type: "decimal(22,4)", precision: 22, scale: 4, nullable: false),
                    IsReversal = table.Column<bool>(type: "bit", nullable: false),
                    ReversedJournalId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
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
                    table.PrimaryKey("PK_TRX_JournalHeader", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TRX_JournalHeader_MST_Fund_FundId",
                        column: x => x.FundId,
                        principalTable: "MST_Fund",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TRX_JournalHeader_TRX_EodBatchRun_EodBatchRunId",
                        column: x => x.EodBatchRunId,
                        principalTable: "TRX_EodBatchRun",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TRX_PortfolioValuation",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EodBatchRunId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ValuationDate = table.Column<DateOnly>(type: "date", nullable: false),
                    FundId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InstrumentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    HoldingUnits = table.Column<decimal>(type: "decimal(24,10)", precision: 24, scale: 10, nullable: false),
                    AvgCostPrice = table.Column<decimal>(type: "decimal(24,10)", precision: 24, scale: 10, nullable: false),
                    AvgFxRate = table.Column<decimal>(type: "decimal(24,10)", precision: 24, scale: 10, nullable: false),
                    MarketClosePrice = table.Column<decimal>(type: "decimal(24,10)", precision: 24, scale: 10, nullable: false),
                    MarketValueBase = table.Column<decimal>(type: "decimal(22,4)", precision: 22, scale: 4, nullable: false),
                    UnrealizedGainLoss = table.Column<decimal>(type: "decimal(22,4)", precision: 22, scale: 4, nullable: false),
                    AccruedCouponOrInterest = table.Column<decimal>(type: "decimal(22,4)", precision: 22, scale: 4, nullable: false),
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
                    table.PrimaryKey("PK_TRX_PortfolioValuation", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TRX_PortfolioValuation_MST_Fund_FundId",
                        column: x => x.FundId,
                        principalTable: "MST_Fund",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TRX_PortfolioValuation_MST_Instrument_InstrumentId",
                        column: x => x.InstrumentId,
                        principalTable: "MST_Instrument",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TRX_PortfolioValuation_TRX_EodBatchRun_EodBatchRunId",
                        column: x => x.EodBatchRunId,
                        principalTable: "TRX_EodBatchRun",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TRX_TbReconcileItem",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BatchId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InternalAccountCode = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    AccountName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    CustodianAccountCode = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                    GlBalance = table.Column<decimal>(type: "decimal(22,4)", precision: 22, scale: 4, nullable: false),
                    BkBalance = table.Column<decimal>(type: "decimal(22,4)", precision: 22, scale: 4, nullable: false),
                    Variance = table.Column<decimal>(type: "decimal(22,4)", precision: 22, scale: 4, nullable: false),
                    ToleranceAmount = table.Column<decimal>(type: "decimal(22,4)", precision: 22, scale: 4, nullable: false),
                    MatchStatus = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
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
                    table.PrimaryKey("PK_TRX_TbReconcileItem", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TRX_TbReconcileItem_TRX_TbReconcileBatch_BatchId",
                        column: x => x.BatchId,
                        principalTable: "TRX_TbReconcileBatch",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TRX_JournalLine",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    JournalHeaderId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LineNo = table.Column<int>(type: "int", nullable: false),
                    InternalAccountCode = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    AccountName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    DebitAmount = table.Column<decimal>(type: "decimal(22,4)", precision: 22, scale: 4, nullable: false),
                    CreditAmount = table.Column<decimal>(type: "decimal(22,4)", precision: 22, scale: 4, nullable: false),
                    CurrencyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FxRate = table.Column<decimal>(type: "decimal(24,10)", precision: 24, scale: 10, nullable: false),
                    BaseAmount = table.Column<decimal>(type: "decimal(22,4)", precision: 22, scale: 4, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TRX_JournalLine", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TRX_JournalLine_MST_Currency_CurrencyId",
                        column: x => x.CurrencyId,
                        principalTable: "MST_Currency",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TRX_JournalLine_TRX_JournalHeader_JournalHeaderId",
                        column: x => x.JournalHeaderId,
                        principalTable: "TRX_JournalHeader",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MST_ChartOfAccountMapping_ApprovalStatus",
                table: "MST_ChartOfAccountMapping",
                column: "ApprovalStatus");

            migrationBuilder.CreateIndex(
                name: "IX_MST_ChartOfAccountMapping_CustodianBankId_CustodianAccountCode_InternalAccountCode",
                table: "MST_ChartOfAccountMapping",
                columns: new[] { "CustodianBankId", "CustodianAccountCode", "InternalAccountCode" });

            migrationBuilder.CreateIndex(
                name: "IX_MST_ChartOfAccountMapping_DocumentNumber",
                table: "MST_ChartOfAccountMapping",
                column: "DocumentNumber",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_CloseNav_ApprovalStatus",
                table: "TRX_CloseNav",
                column: "ApprovalStatus");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_CloseNav_DocumentNumber",
                table: "TRX_CloseNav",
                column: "DocumentNumber",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_CloseNav_EodBatchRunId",
                table: "TRX_CloseNav",
                column: "EodBatchRunId");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_CloseNav_FundId",
                table: "TRX_CloseNav",
                column: "FundId");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_CloseNav_NavDate_FundId",
                table: "TRX_CloseNav",
                columns: new[] { "NavDate", "FundId" });

            migrationBuilder.CreateIndex(
                name: "IX_TRX_EodBatchRun_BatchNumber",
                table: "TRX_EodBatchRun",
                column: "BatchNumber",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_EodBatchRun_FundId",
                table: "TRX_EodBatchRun",
                column: "FundId");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_EodBatchRun_ValuationDate_FundId",
                table: "TRX_EodBatchRun",
                columns: new[] { "ValuationDate", "FundId" });

            migrationBuilder.CreateIndex(
                name: "IX_TRX_JournalHeader_EodBatchRunId",
                table: "TRX_JournalHeader",
                column: "EodBatchRunId");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_JournalHeader_FundId",
                table: "TRX_JournalHeader",
                column: "FundId");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_JournalHeader_JournalNumber",
                table: "TRX_JournalHeader",
                column: "JournalNumber",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_JournalHeader_PostingDate_FundId",
                table: "TRX_JournalHeader",
                columns: new[] { "PostingDate", "FundId" });

            migrationBuilder.CreateIndex(
                name: "IX_TRX_JournalLine_CurrencyId",
                table: "TRX_JournalLine",
                column: "CurrencyId");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_JournalLine_JournalHeaderId_LineNo",
                table: "TRX_JournalLine",
                columns: new[] { "JournalHeaderId", "LineNo" });

            migrationBuilder.CreateIndex(
                name: "IX_TRX_PortfolioValuation_EodBatchRunId",
                table: "TRX_PortfolioValuation",
                column: "EodBatchRunId");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_PortfolioValuation_FundId",
                table: "TRX_PortfolioValuation",
                column: "FundId");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_PortfolioValuation_InstrumentId",
                table: "TRX_PortfolioValuation",
                column: "InstrumentId");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_PortfolioValuation_ValuationDate_FundId_InstrumentId",
                table: "TRX_PortfolioValuation",
                columns: new[] { "ValuationDate", "FundId", "InstrumentId" });

            migrationBuilder.CreateIndex(
                name: "IX_TRX_TbReconcileBatch_ApprovalStatus",
                table: "TRX_TbReconcileBatch",
                column: "ApprovalStatus");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_TbReconcileBatch_CustodianBankId",
                table: "TRX_TbReconcileBatch",
                column: "CustodianBankId");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_TbReconcileBatch_DocumentNumber",
                table: "TRX_TbReconcileBatch",
                column: "DocumentNumber",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_TbReconcileBatch_FundId",
                table: "TRX_TbReconcileBatch",
                column: "FundId");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_TbReconcileBatch_ValueDate_FundId",
                table: "TRX_TbReconcileBatch",
                columns: new[] { "ValueDate", "FundId" });

            migrationBuilder.CreateIndex(
                name: "IX_TRX_TbReconcileItem_BatchId",
                table: "TRX_TbReconcileItem",
                column: "BatchId");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_TbReconcileLock_FundId",
                table: "TRX_TbReconcileLock",
                column: "FundId");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_TbReconcileLock_ValueDate_FundId",
                table: "TRX_TbReconcileLock",
                columns: new[] { "ValueDate", "FundId" },
                unique: true,
                filter: "[IsDeleted] = 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MST_ChartOfAccountMapping");

            migrationBuilder.DropTable(
                name: "TRX_CloseNav");

            migrationBuilder.DropTable(
                name: "TRX_JournalLine");

            migrationBuilder.DropTable(
                name: "TRX_PortfolioValuation");

            migrationBuilder.DropTable(
                name: "TRX_TbReconcileItem");

            migrationBuilder.DropTable(
                name: "TRX_TbReconcileLock");

            migrationBuilder.DropTable(
                name: "TRX_JournalHeader");

            migrationBuilder.DropTable(
                name: "TRX_TbReconcileBatch");

            migrationBuilder.DropTable(
                name: "TRX_EodBatchRun");
        }
    }
}
