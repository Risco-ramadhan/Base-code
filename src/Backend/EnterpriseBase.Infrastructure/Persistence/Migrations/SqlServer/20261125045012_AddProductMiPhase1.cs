using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EnterpriseBase.Infrastructure.Persistence.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class AddProductMiPhase1 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "MST_Bank",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    SwiftCode = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    BiCode = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    InterestDaysBasis = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    InterestPaymentType = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    SpecificPaymentDay = table.Column<int>(type: "int", nullable: true),
                    IsCustodian = table.Column<bool>(type: "bit", nullable: false),
                    IsTimeDepositEligible = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_MST_Bank", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "MST_BenchmarkIndex",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IndexDate = table.Column<DateOnly>(type: "date", nullable: false),
                    IndexCode = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    IndexName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    IndexValue = table.Column<decimal>(type: "decimal(24,10)", precision: 24, scale: 10, nullable: false),
                    Source = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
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
                    table.PrimaryKey("PK_MST_BenchmarkIndex", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "MST_BlacklistEntry",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    WatchlistSource = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    ExternalCode = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    FullName = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: false),
                    AliasName = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: true),
                    KtpNumber = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                    PassportNumber = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                    Occupation = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    AccountNumber = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    BankName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    Description = table.Column<string>(type: "nvarchar(800)", maxLength: 800, nullable: true),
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
                    table.PrimaryKey("PK_MST_BlacklistEntry", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "MST_Company",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Npwp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    Email = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    Phone = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Fax = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Address = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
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
                    table.PrimaryKey("PK_MST_Company", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "MST_Counterpart",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    CounterpartType = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Npwp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    BicCode = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    Email = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    Phone = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Address = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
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
                    table.PrimaryKey("PK_MST_Counterpart", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "MST_Currency",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Symbol = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: true),
                    DecimalPrecision = table.Column<int>(type: "int", nullable: false),
                    IsBaseCurrency = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_MST_Currency", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "MST_DocumentSequence",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ModuleCode = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    Prefix = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    PeriodKey = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    LastNumber = table.Column<long>(type: "bigint", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MST_DocumentSequence", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "MST_Holding",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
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
                    table.PrimaryKey("PK_MST_Holding", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "MST_InstrumentUniverse",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: true),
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
                    table.PrimaryKey("PK_MST_InstrumentUniverse", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "MST_MarketHoliday",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    HolidayDate = table.Column<DateOnly>(type: "date", nullable: false),
                    MarketCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: false),
                    IsSettlementHoliday = table.Column<bool>(type: "bit", nullable: false),
                    IsTradingHoliday = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_MST_MarketHoliday", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "MST_RiskAppetiteTier",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    MinScore = table.Column<int>(type: "int", nullable: false),
                    MaxScore = table.Column<int>(type: "int", nullable: false),
                    RiskLevelOrder = table.Column<int>(type: "int", nullable: false),
                    Description = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: true),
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
                    table.PrimaryKey("PK_MST_RiskAppetiteTier", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "MST_RiskQuestionnaire",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    QuestionCode = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    TargetInvestorType = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    QuestionText = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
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
                    table.PrimaryKey("PK_MST_RiskQuestionnaire", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "MST_Sector",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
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
                    table.PrimaryKey("PK_MST_Sector", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "MST_Agent",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AgentCode = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    AgentType = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Email = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    Phone = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Fax = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Address = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Npwp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    BankId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    BankAccountNo = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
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
                    table.PrimaryKey("PK_MST_Agent", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MST_Agent_MST_Bank_BankId",
                        column: x => x.BankId,
                        principalTable: "MST_Bank",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MST_BankBranch",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BankId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BranchCode = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    City = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    Address = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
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
                    table.PrimaryKey("PK_MST_BankBranch", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MST_BankBranch_MST_Bank_BankId",
                        column: x => x.BankId,
                        principalTable: "MST_Bank",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MST_Department",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CompanyId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Code = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: true),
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
                    table.PrimaryKey("PK_MST_Department", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MST_Department_MST_Company_CompanyId",
                        column: x => x.CompanyId,
                        principalTable: "MST_Company",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MST_AumMarket",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReportDate = table.Column<DateOnly>(type: "date", nullable: false),
                    FundManagerCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    FundManagerName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    FundCategory = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    TotalAumAmount = table.Column<decimal>(type: "decimal(22,4)", precision: 22, scale: 4, nullable: false),
                    CurrencyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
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
                    table.PrimaryKey("PK_MST_AumMarket", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MST_AumMarket_MST_Currency_CurrencyId",
                        column: x => x.CurrencyId,
                        principalTable: "MST_Currency",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MST_CurrencyRate",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RateDate = table.Column<DateOnly>(type: "date", nullable: false),
                    FromCurrencyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ToCurrencyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RateType = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Rate = table.Column<decimal>(type: "decimal(24,10)", precision: 24, scale: 10, nullable: false),
                    SourceTemplate = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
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
                    table.PrimaryKey("PK_MST_CurrencyRate", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MST_CurrencyRate_MST_Currency_FromCurrencyId",
                        column: x => x.FromCurrencyId,
                        principalTable: "MST_Currency",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MST_CurrencyRate_MST_Currency_ToCurrencyId",
                        column: x => x.ToCurrencyId,
                        principalTable: "MST_Currency",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MST_Fund",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FundCode = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    FundName = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: false),
                    FundType = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    CurrencyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CustodianBankId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SafekeepingAccountNo = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    SinvestCode = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                    LaunchDate = table.Column<DateOnly>(type: "date", nullable: false),
                    IsDormant = table.Column<bool>(type: "bit", nullable: false),
                    IsMultishareParent = table.Column<bool>(type: "bit", nullable: false),
                    IsSyariah = table.Column<bool>(type: "bit", nullable: false),
                    ManagementFeePct = table.Column<decimal>(type: "decimal(9,4)", precision: 9, scale: 4, nullable: false),
                    CustodyFeePct = table.Column<decimal>(type: "decimal(9,4)", precision: 9, scale: 4, nullable: false),
                    MaxSubscriptionFeePct = table.Column<decimal>(type: "decimal(9,4)", precision: 9, scale: 4, nullable: false),
                    MaxRedemptionFeePct = table.Column<decimal>(type: "decimal(9,4)", precision: 9, scale: 4, nullable: false),
                    MaxSwitchingFeePct = table.Column<decimal>(type: "decimal(9,4)", precision: 9, scale: 4, nullable: false),
                    NavDecimalPrecision = table.Column<int>(type: "int", nullable: false),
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
                    table.PrimaryKey("PK_MST_Fund", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MST_Fund_MST_Bank_CustodianBankId",
                        column: x => x.CustodianBankId,
                        principalTable: "MST_Bank",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MST_Fund_MST_Currency_CurrencyId",
                        column: x => x.CurrencyId,
                        principalTable: "MST_Currency",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MST_Issuer",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    HoldingId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Code = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Rating = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    CountryCode = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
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
                    table.PrimaryKey("PK_MST_Issuer", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MST_Issuer_MST_Holding_HoldingId",
                        column: x => x.HoldingId,
                        principalTable: "MST_Holding",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MST_RiskQuestionOption",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    QuestionnaireId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OptionCode = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    OptionText = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: false),
                    ScoreWeight = table.Column<int>(type: "int", nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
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
                    table.PrimaryKey("PK_MST_RiskQuestionOption", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MST_RiskQuestionOption_MST_RiskQuestionnaire_QuestionnaireId",
                        column: x => x.QuestionnaireId,
                        principalTable: "MST_RiskQuestionnaire",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MST_SubSector",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SectorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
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
                    table.PrimaryKey("PK_MST_SubSector", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MST_SubSector_MST_Sector_SectorId",
                        column: x => x.SectorId,
                        principalTable: "MST_Sector",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MST_FundClient",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ClientCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    CifNumber = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    InvestorType = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    SalesChannel = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    AgentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DisplayName = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: false),
                    SidNumber = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    IfuaNumber = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    IfuaStatus = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    IsSuspended = table.Column<bool>(type: "bit", nullable: false),
                    SuspensionReason = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: true),
                    OnlineFlag = table.Column<bool>(type: "bit", nullable: false),
                    AssetOwner = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    IsSellingAgent = table.Column<bool>(type: "bit", nullable: false),
                    SellingAgentCode = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                    KycStatementType = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    LastAmendmentAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ActiveRiskAssessmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    EffectiveRiskTierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    EffectiveRiskAppetiteCode = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    IsWatchlistFlagged = table.Column<bool>(type: "bit", nullable: false),
                    WatchlistMatchSummary = table.Column<string>(type: "nvarchar(600)", maxLength: 600, nullable: true),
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
                    table.PrimaryKey("PK_MST_FundClient", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MST_FundClient_MST_Agent_AgentId",
                        column: x => x.AgentId,
                        principalTable: "MST_Agent",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MST_FundClient_MST_RiskAppetiteTier_EffectiveRiskTierId",
                        column: x => x.EffectiveRiskTierId,
                        principalTable: "MST_RiskAppetiteTier",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MST_AgentFeeRule",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AgentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FundId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    SharingFeeType = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    SharePct = table.Column<decimal>(type: "decimal(9,4)", precision: 9, scale: 4, nullable: false),
                    IsDirect = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_MST_AgentFeeRule", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MST_AgentFeeRule_MST_Agent_AgentId",
                        column: x => x.AgentId,
                        principalTable: "MST_Agent",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MST_AgentFeeRule_MST_Fund_FundId",
                        column: x => x.FundId,
                        principalTable: "MST_Fund",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MST_CounterpartCommission",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EffectiveDate = table.Column<DateOnly>(type: "date", nullable: false),
                    CounterpartId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FundId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CurrencyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BoardType = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    BrokerageFeePct = table.Column<decimal>(type: "decimal(9,4)", precision: 9, scale: 4, nullable: false),
                    CommissionPct = table.Column<decimal>(type: "decimal(9,4)", precision: 9, scale: 4, nullable: false),
                    LevyPct = table.Column<decimal>(type: "decimal(9,4)", precision: 9, scale: 4, nullable: false),
                    KpeiPct = table.Column<decimal>(type: "decimal(9,4)", precision: 9, scale: 4, nullable: false),
                    VatPct = table.Column<decimal>(type: "decimal(9,4)", precision: 9, scale: 4, nullable: false),
                    WhtPct = table.Column<decimal>(type: "decimal(9,4)", precision: 9, scale: 4, nullable: false),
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
                    table.PrimaryKey("PK_MST_CounterpartCommission", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MST_CounterpartCommission_MST_Counterpart_CounterpartId",
                        column: x => x.CounterpartId,
                        principalTable: "MST_Counterpart",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MST_CounterpartCommission_MST_Currency_CurrencyId",
                        column: x => x.CurrencyId,
                        principalTable: "MST_Currency",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MST_CounterpartCommission_MST_Fund_FundId",
                        column: x => x.FundId,
                        principalTable: "MST_Fund",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MST_FundCashAccount",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FundId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BankId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BankBranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CurrencyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AccountNumber = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    AccountName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Purpose = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    IsPublic = table.Column<bool>(type: "bit", nullable: false),
                    IsDefaultInvestment = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_MST_FundCashAccount", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MST_FundCashAccount_MST_BankBranch_BankBranchId",
                        column: x => x.BankBranchId,
                        principalTable: "MST_BankBranch",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MST_FundCashAccount_MST_Bank_BankId",
                        column: x => x.BankId,
                        principalTable: "MST_Bank",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MST_FundCashAccount_MST_Currency_CurrencyId",
                        column: x => x.CurrencyId,
                        principalTable: "MST_Currency",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MST_FundCashAccount_MST_Fund_FundId",
                        column: x => x.FundId,
                        principalTable: "MST_Fund",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MST_FundMultiShareClass",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EffectiveDate = table.Column<DateOnly>(type: "date", nullable: false),
                    ParentFundId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ChildFundId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ShareClassCode = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    AllocationRatioPct = table.Column<decimal>(type: "decimal(9,4)", precision: 9, scale: 4, nullable: true),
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
                    table.PrimaryKey("PK_MST_FundMultiShareClass", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MST_FundMultiShareClass_MST_Fund_ChildFundId",
                        column: x => x.ChildFundId,
                        principalTable: "MST_Fund",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MST_FundMultiShareClass_MST_Fund_ParentFundId",
                        column: x => x.ParentFundId,
                        principalTable: "MST_Fund",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MST_FundRiskProfileRule",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FundId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RiskAppetiteTierId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: true),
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
                    table.PrimaryKey("PK_MST_FundRiskProfileRule", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MST_FundRiskProfileRule_MST_Fund_FundId",
                        column: x => x.FundId,
                        principalTable: "MST_Fund",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MST_FundRiskProfileRule_MST_RiskAppetiteTier_RiskAppetiteTierId",
                        column: x => x.RiskAppetiteTierId,
                        principalTable: "MST_RiskAppetiteTier",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MST_Instrument",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: false),
                    IsinCode = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    InstrumentGroup = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    SubType = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    IssuerId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SubSectorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    InstrumentUniverseId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CurrencyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MarketCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    LotSize = table.Column<int>(type: "int", nullable: false),
                    CouponRatePct = table.Column<decimal>(type: "decimal(9,4)", precision: 9, scale: 4, nullable: true),
                    IssueDate = table.Column<DateOnly>(type: "date", nullable: true),
                    MaturityDate = table.Column<DateOnly>(type: "date", nullable: true),
                    CouponFrequencyPerYear = table.Column<int>(type: "int", nullable: true),
                    InterestDaysBasis = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    IsOffshore = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_MST_Instrument", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MST_Instrument_MST_Currency_CurrencyId",
                        column: x => x.CurrencyId,
                        principalTable: "MST_Currency",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MST_Instrument_MST_InstrumentUniverse_InstrumentUniverseId",
                        column: x => x.InstrumentUniverseId,
                        principalTable: "MST_InstrumentUniverse",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MST_Instrument_MST_Issuer_IssuerId",
                        column: x => x.IssuerId,
                        principalTable: "MST_Issuer",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MST_Instrument_MST_SubSector_SubSectorId",
                        column: x => x.SubSectorId,
                        principalTable: "MST_SubSector",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "LOG_ClientAmendmentSnapshot",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FundClientId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VersionNumber = table.Column<int>(type: "int", nullable: false),
                    ChangeType = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    SnapshotJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Remarks = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    RecordedBy = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    RecordedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LOG_ClientAmendmentSnapshot", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LOG_ClientAmendmentSnapshot_MST_FundClient_FundClientId",
                        column: x => x.FundClientId,
                        principalTable: "MST_FundClient",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MST_FundClientBankAccount",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FundClientId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BankId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BankBranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CurrencyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AccountNumber = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    AccountHolderName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    IsDefaultRedemption = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_MST_FundClientBankAccount", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MST_FundClientBankAccount_MST_BankBranch_BankBranchId",
                        column: x => x.BankBranchId,
                        principalTable: "MST_BankBranch",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MST_FundClientBankAccount_MST_Bank_BankId",
                        column: x => x.BankId,
                        principalTable: "MST_Bank",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MST_FundClientBankAccount_MST_Currency_CurrencyId",
                        column: x => x.CurrencyId,
                        principalTable: "MST_Currency",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MST_FundClientBankAccount_MST_FundClient_FundClientId",
                        column: x => x.FundClientId,
                        principalTable: "MST_FundClient",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MST_FundClientBeneficialOwner",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FundClientId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FullName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Relationship = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    IdentityType = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    IdentityNumber = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                    Nationality = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: true),
                    OwnershipPct = table.Column<decimal>(type: "decimal(9,4)", precision: 9, scale: 4, nullable: true),
                    IsPep = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_MST_FundClientBeneficialOwner", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MST_FundClientBeneficialOwner_MST_FundClient_FundClientId",
                        column: x => x.FundClientId,
                        principalTable: "MST_FundClient",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MST_FundClientDocument",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FundClientId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DocumentType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    DocumentNumber = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    FileName = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: true),
                    StoragePath = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ExpiryDate = table.Column<DateOnly>(type: "date", nullable: true),
                    IsVerified = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_MST_FundClientDocument", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MST_FundClientDocument_MST_FundClient_FundClientId",
                        column: x => x.FundClientId,
                        principalTable: "MST_FundClient",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MST_FundClientIndividualProfile",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FundClientId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FullName = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: false),
                    NikNumber = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    PassportNumber = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    NpwpNumber = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    BirthPlace = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    BirthDate = table.Column<DateOnly>(type: "date", nullable: true),
                    Gender = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    Nationality = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    IdentityCity = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    IdentityAddress = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CorrespondenceAddress = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Email = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    PhoneNumber = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Occupation = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    EmployerName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    IncomeBracket = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    SourceOfFund = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    IsPep = table.Column<bool>(type: "bit", nullable: false),
                    FamilyRelationshipSummary = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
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
                    table.PrimaryKey("PK_MST_FundClientIndividualProfile", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MST_FundClientIndividualProfile_MST_FundClient_FundClientId",
                        column: x => x.FundClientId,
                        principalTable: "MST_FundClient",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MST_FundClientInstitutionProfile",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FundClientId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CompanyName = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: false),
                    DeedNumber = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    DeedDate = table.Column<DateOnly>(type: "date", nullable: true),
                    NpwpNumber = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    NibNumber = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                    DomicileCountry = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    LegalForm = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                    IndustrySector = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    AssetSizeBracket = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    IncomeBracket = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    AnnualRevenue = table.Column<decimal>(type: "decimal(22,4)", precision: 22, scale: 4, nullable: true),
                    OfficeAddress = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ContactPersonName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    ContactEmail = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    ContactPhone = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    AuthorizedSignatoryName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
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
                    table.PrimaryKey("PK_MST_FundClientInstitutionProfile", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MST_FundClientInstitutionProfile_MST_FundClient_FundClientId",
                        column: x => x.FundClientId,
                        principalTable: "MST_FundClient",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TRX_ClientRiskAssessment",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FundClientId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AssessmentDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    TotalScore = table.Column<int>(type: "int", nullable: false),
                    ComputedRiskTierId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ComputedRiskTierCode = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    PortfolioOverrideTierCode = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    AnswersJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_TRX_ClientRiskAssessment", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TRX_ClientRiskAssessment_MST_FundClient_FundClientId",
                        column: x => x.FundClientId,
                        principalTable: "MST_FundClient",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TRX_ClientRiskAssessment_MST_RiskAppetiteTier_ComputedRiskTierId",
                        column: x => x.ComputedRiskTierId,
                        principalTable: "MST_RiskAppetiteTier",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MST_ClosePrice",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PriceDate = table.Column<DateOnly>(type: "date", nullable: false),
                    InstrumentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PriceSource = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    ClosePrice = table.Column<decimal>(type: "decimal(24,10)", precision: 24, scale: 10, nullable: false),
                    BidPrice = table.Column<decimal>(type: "decimal(24,10)", precision: 24, scale: 10, nullable: true),
                    AskPrice = table.Column<decimal>(type: "decimal(24,10)", precision: 24, scale: 10, nullable: true),
                    DirtyPrice = table.Column<decimal>(type: "decimal(24,10)", precision: 24, scale: 10, nullable: true),
                    AccruedInterest = table.Column<decimal>(type: "decimal(24,10)", precision: 24, scale: 10, nullable: true),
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
                    table.PrimaryKey("PK_MST_ClosePrice", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MST_ClosePrice_MST_Instrument_InstrumentId",
                        column: x => x.InstrumentId,
                        principalTable: "MST_Instrument",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MST_InstrumentSyariah",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EffectiveDate = table.Column<DateOnly>(type: "date", nullable: false),
                    InstrumentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PeriodLabel = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    IsSyariahCompliant = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_MST_InstrumentSyariah", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MST_InstrumentSyariah_MST_Instrument_InstrumentId",
                        column: x => x.InstrumentId,
                        principalTable: "MST_Instrument",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MST_InternalClosePrice",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PriceDate = table.Column<DateOnly>(type: "date", nullable: false),
                    FundId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InstrumentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ClosePrice = table.Column<decimal>(type: "decimal(24,10)", precision: 24, scale: 10, nullable: false),
                    Remarks = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: true),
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
                    table.PrimaryKey("PK_MST_InternalClosePrice", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MST_InternalClosePrice_MST_Fund_FundId",
                        column: x => x.FundId,
                        principalTable: "MST_Fund",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MST_InternalClosePrice_MST_Instrument_InstrumentId",
                        column: x => x.InstrumentId,
                        principalTable: "MST_Instrument",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_LOG_ClientAmendmentSnapshot_FundClientId_VersionNumber",
                table: "LOG_ClientAmendmentSnapshot",
                columns: new[] { "FundClientId", "VersionNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MST_Agent_AgentCode",
                table: "MST_Agent",
                column: "AgentCode",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_MST_Agent_ApprovalStatus",
                table: "MST_Agent",
                column: "ApprovalStatus");

            migrationBuilder.CreateIndex(
                name: "IX_MST_Agent_BankId",
                table: "MST_Agent",
                column: "BankId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_Agent_DocumentNumber",
                table: "MST_Agent",
                column: "DocumentNumber",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_MST_AgentFeeRule_AgentId",
                table: "MST_AgentFeeRule",
                column: "AgentId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_AgentFeeRule_ApprovalStatus",
                table: "MST_AgentFeeRule",
                column: "ApprovalStatus");

            migrationBuilder.CreateIndex(
                name: "IX_MST_AgentFeeRule_DocumentNumber",
                table: "MST_AgentFeeRule",
                column: "DocumentNumber",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_MST_AgentFeeRule_FundId",
                table: "MST_AgentFeeRule",
                column: "FundId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_AumMarket_ApprovalStatus",
                table: "MST_AumMarket",
                column: "ApprovalStatus");

            migrationBuilder.CreateIndex(
                name: "IX_MST_AumMarket_CurrencyId",
                table: "MST_AumMarket",
                column: "CurrencyId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_AumMarket_DocumentNumber",
                table: "MST_AumMarket",
                column: "DocumentNumber",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_MST_AumMarket_ReportDate_FundManagerCode_FundCategory",
                table: "MST_AumMarket",
                columns: new[] { "ReportDate", "FundManagerCode", "FundCategory" });

            migrationBuilder.CreateIndex(
                name: "IX_MST_Bank_ApprovalStatus",
                table: "MST_Bank",
                column: "ApprovalStatus");

            migrationBuilder.CreateIndex(
                name: "IX_MST_Bank_Code",
                table: "MST_Bank",
                column: "Code",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_MST_Bank_DocumentNumber",
                table: "MST_Bank",
                column: "DocumentNumber",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_MST_BankBranch_ApprovalStatus",
                table: "MST_BankBranch",
                column: "ApprovalStatus");

            migrationBuilder.CreateIndex(
                name: "IX_MST_BankBranch_BankId_BranchCode",
                table: "MST_BankBranch",
                columns: new[] { "BankId", "BranchCode" },
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_MST_BankBranch_DocumentNumber",
                table: "MST_BankBranch",
                column: "DocumentNumber",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_MST_BenchmarkIndex_ApprovalStatus",
                table: "MST_BenchmarkIndex",
                column: "ApprovalStatus");

            migrationBuilder.CreateIndex(
                name: "IX_MST_BenchmarkIndex_DocumentNumber",
                table: "MST_BenchmarkIndex",
                column: "DocumentNumber",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_MST_BenchmarkIndex_IndexDate_IndexCode",
                table: "MST_BenchmarkIndex",
                columns: new[] { "IndexDate", "IndexCode" },
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_MST_BlacklistEntry_AccountNumber",
                table: "MST_BlacklistEntry",
                column: "AccountNumber");

            migrationBuilder.CreateIndex(
                name: "IX_MST_BlacklistEntry_ApprovalStatus",
                table: "MST_BlacklistEntry",
                column: "ApprovalStatus");

            migrationBuilder.CreateIndex(
                name: "IX_MST_BlacklistEntry_DocumentNumber",
                table: "MST_BlacklistEntry",
                column: "DocumentNumber",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_MST_BlacklistEntry_FullName",
                table: "MST_BlacklistEntry",
                column: "FullName");

            migrationBuilder.CreateIndex(
                name: "IX_MST_BlacklistEntry_KtpNumber",
                table: "MST_BlacklistEntry",
                column: "KtpNumber");

            migrationBuilder.CreateIndex(
                name: "IX_MST_ClosePrice_ApprovalStatus",
                table: "MST_ClosePrice",
                column: "ApprovalStatus");

            migrationBuilder.CreateIndex(
                name: "IX_MST_ClosePrice_DocumentNumber",
                table: "MST_ClosePrice",
                column: "DocumentNumber",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_MST_ClosePrice_InstrumentId",
                table: "MST_ClosePrice",
                column: "InstrumentId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_ClosePrice_PriceDate_InstrumentId_PriceSource",
                table: "MST_ClosePrice",
                columns: new[] { "PriceDate", "InstrumentId", "PriceSource" },
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_MST_Company_Code",
                table: "MST_Company",
                column: "Code",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_MST_Counterpart_ApprovalStatus",
                table: "MST_Counterpart",
                column: "ApprovalStatus");

            migrationBuilder.CreateIndex(
                name: "IX_MST_Counterpart_Code",
                table: "MST_Counterpart",
                column: "Code",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_MST_Counterpart_DocumentNumber",
                table: "MST_Counterpart",
                column: "DocumentNumber",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_MST_CounterpartCommission_ApprovalStatus",
                table: "MST_CounterpartCommission",
                column: "ApprovalStatus");

            migrationBuilder.CreateIndex(
                name: "IX_MST_CounterpartCommission_CounterpartId",
                table: "MST_CounterpartCommission",
                column: "CounterpartId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_CounterpartCommission_CurrencyId",
                table: "MST_CounterpartCommission",
                column: "CurrencyId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_CounterpartCommission_DocumentNumber",
                table: "MST_CounterpartCommission",
                column: "DocumentNumber",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_MST_CounterpartCommission_EffectiveDate_CounterpartId_FundId_CurrencyId_BoardType",
                table: "MST_CounterpartCommission",
                columns: new[] { "EffectiveDate", "CounterpartId", "FundId", "CurrencyId", "BoardType" });

            migrationBuilder.CreateIndex(
                name: "IX_MST_CounterpartCommission_FundId",
                table: "MST_CounterpartCommission",
                column: "FundId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_Currency_ApprovalStatus",
                table: "MST_Currency",
                column: "ApprovalStatus");

            migrationBuilder.CreateIndex(
                name: "IX_MST_Currency_Code",
                table: "MST_Currency",
                column: "Code",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_MST_Currency_DocumentNumber",
                table: "MST_Currency",
                column: "DocumentNumber",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_MST_CurrencyRate_ApprovalStatus",
                table: "MST_CurrencyRate",
                column: "ApprovalStatus");

            migrationBuilder.CreateIndex(
                name: "IX_MST_CurrencyRate_DocumentNumber",
                table: "MST_CurrencyRate",
                column: "DocumentNumber",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_MST_CurrencyRate_FromCurrencyId",
                table: "MST_CurrencyRate",
                column: "FromCurrencyId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_CurrencyRate_RateDate_FromCurrencyId_ToCurrencyId_RateType",
                table: "MST_CurrencyRate",
                columns: new[] { "RateDate", "FromCurrencyId", "ToCurrencyId", "RateType" },
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_MST_CurrencyRate_ToCurrencyId",
                table: "MST_CurrencyRate",
                column: "ToCurrencyId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_Department_Code",
                table: "MST_Department",
                column: "Code",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_MST_Department_CompanyId",
                table: "MST_Department",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_DocumentSequence_ModuleCode_PeriodKey",
                table: "MST_DocumentSequence",
                columns: new[] { "ModuleCode", "PeriodKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MST_Fund_ApprovalStatus",
                table: "MST_Fund",
                column: "ApprovalStatus");

            migrationBuilder.CreateIndex(
                name: "IX_MST_Fund_CurrencyId",
                table: "MST_Fund",
                column: "CurrencyId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_Fund_CustodianBankId",
                table: "MST_Fund",
                column: "CustodianBankId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_Fund_DocumentNumber",
                table: "MST_Fund",
                column: "DocumentNumber",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_MST_Fund_FundCode",
                table: "MST_Fund",
                column: "FundCode",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_MST_FundCashAccount_ApprovalStatus",
                table: "MST_FundCashAccount",
                column: "ApprovalStatus");

            migrationBuilder.CreateIndex(
                name: "IX_MST_FundCashAccount_BankBranchId",
                table: "MST_FundCashAccount",
                column: "BankBranchId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_FundCashAccount_BankId",
                table: "MST_FundCashAccount",
                column: "BankId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_FundCashAccount_CurrencyId",
                table: "MST_FundCashAccount",
                column: "CurrencyId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_FundCashAccount_DocumentNumber",
                table: "MST_FundCashAccount",
                column: "DocumentNumber",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_MST_FundCashAccount_FundId_AccountNumber",
                table: "MST_FundCashAccount",
                columns: new[] { "FundId", "AccountNumber" },
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_MST_FundClient_AgentId",
                table: "MST_FundClient",
                column: "AgentId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_FundClient_ApprovalStatus",
                table: "MST_FundClient",
                column: "ApprovalStatus");

            migrationBuilder.CreateIndex(
                name: "IX_MST_FundClient_ClientCode",
                table: "MST_FundClient",
                column: "ClientCode",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_MST_FundClient_DocumentNumber",
                table: "MST_FundClient",
                column: "DocumentNumber",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_MST_FundClient_EffectiveRiskTierId",
                table: "MST_FundClient",
                column: "EffectiveRiskTierId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_FundClient_IfuaNumber",
                table: "MST_FundClient",
                column: "IfuaNumber");

            migrationBuilder.CreateIndex(
                name: "IX_MST_FundClient_InvestorType_SalesChannel_IfuaStatus",
                table: "MST_FundClient",
                columns: new[] { "InvestorType", "SalesChannel", "IfuaStatus" });

            migrationBuilder.CreateIndex(
                name: "IX_MST_FundClient_SidNumber",
                table: "MST_FundClient",
                column: "SidNumber");

            migrationBuilder.CreateIndex(
                name: "IX_MST_FundClientBankAccount_BankBranchId",
                table: "MST_FundClientBankAccount",
                column: "BankBranchId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_FundClientBankAccount_BankId",
                table: "MST_FundClientBankAccount",
                column: "BankId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_FundClientBankAccount_CurrencyId",
                table: "MST_FundClientBankAccount",
                column: "CurrencyId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_FundClientBankAccount_FundClientId",
                table: "MST_FundClientBankAccount",
                column: "FundClientId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_FundClientBeneficialOwner_FundClientId",
                table: "MST_FundClientBeneficialOwner",
                column: "FundClientId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_FundClientDocument_FundClientId",
                table: "MST_FundClientDocument",
                column: "FundClientId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_FundClientIndividualProfile_FundClientId",
                table: "MST_FundClientIndividualProfile",
                column: "FundClientId",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_MST_FundClientInstitutionProfile_FundClientId",
                table: "MST_FundClientInstitutionProfile",
                column: "FundClientId",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_MST_FundMultiShareClass_ApprovalStatus",
                table: "MST_FundMultiShareClass",
                column: "ApprovalStatus");

            migrationBuilder.CreateIndex(
                name: "IX_MST_FundMultiShareClass_ChildFundId",
                table: "MST_FundMultiShareClass",
                column: "ChildFundId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_FundMultiShareClass_DocumentNumber",
                table: "MST_FundMultiShareClass",
                column: "DocumentNumber",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_MST_FundMultiShareClass_ParentFundId_ChildFundId",
                table: "MST_FundMultiShareClass",
                columns: new[] { "ParentFundId", "ChildFundId" },
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_MST_FundRiskProfileRule_ApprovalStatus",
                table: "MST_FundRiskProfileRule",
                column: "ApprovalStatus");

            migrationBuilder.CreateIndex(
                name: "IX_MST_FundRiskProfileRule_DocumentNumber",
                table: "MST_FundRiskProfileRule",
                column: "DocumentNumber",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_MST_FundRiskProfileRule_FundId",
                table: "MST_FundRiskProfileRule",
                column: "FundId",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_MST_FundRiskProfileRule_RiskAppetiteTierId",
                table: "MST_FundRiskProfileRule",
                column: "RiskAppetiteTierId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_Holding_ApprovalStatus",
                table: "MST_Holding",
                column: "ApprovalStatus");

            migrationBuilder.CreateIndex(
                name: "IX_MST_Holding_Code",
                table: "MST_Holding",
                column: "Code",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_MST_Holding_DocumentNumber",
                table: "MST_Holding",
                column: "DocumentNumber",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_MST_Instrument_ApprovalStatus",
                table: "MST_Instrument",
                column: "ApprovalStatus");

            migrationBuilder.CreateIndex(
                name: "IX_MST_Instrument_Code",
                table: "MST_Instrument",
                column: "Code",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_MST_Instrument_CurrencyId",
                table: "MST_Instrument",
                column: "CurrencyId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_Instrument_DocumentNumber",
                table: "MST_Instrument",
                column: "DocumentNumber",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_MST_Instrument_InstrumentGroup_SubType",
                table: "MST_Instrument",
                columns: new[] { "InstrumentGroup", "SubType" });

            migrationBuilder.CreateIndex(
                name: "IX_MST_Instrument_InstrumentUniverseId",
                table: "MST_Instrument",
                column: "InstrumentUniverseId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_Instrument_IssuerId",
                table: "MST_Instrument",
                column: "IssuerId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_Instrument_SubSectorId",
                table: "MST_Instrument",
                column: "SubSectorId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_InstrumentSyariah_ApprovalStatus",
                table: "MST_InstrumentSyariah",
                column: "ApprovalStatus");

            migrationBuilder.CreateIndex(
                name: "IX_MST_InstrumentSyariah_DocumentNumber",
                table: "MST_InstrumentSyariah",
                column: "DocumentNumber",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_MST_InstrumentSyariah_EffectiveDate_InstrumentId",
                table: "MST_InstrumentSyariah",
                columns: new[] { "EffectiveDate", "InstrumentId" },
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_MST_InstrumentSyariah_InstrumentId",
                table: "MST_InstrumentSyariah",
                column: "InstrumentId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_InstrumentUniverse_ApprovalStatus",
                table: "MST_InstrumentUniverse",
                column: "ApprovalStatus");

            migrationBuilder.CreateIndex(
                name: "IX_MST_InstrumentUniverse_Code",
                table: "MST_InstrumentUniverse",
                column: "Code",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_MST_InstrumentUniverse_DocumentNumber",
                table: "MST_InstrumentUniverse",
                column: "DocumentNumber",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_MST_InternalClosePrice_ApprovalStatus",
                table: "MST_InternalClosePrice",
                column: "ApprovalStatus");

            migrationBuilder.CreateIndex(
                name: "IX_MST_InternalClosePrice_DocumentNumber",
                table: "MST_InternalClosePrice",
                column: "DocumentNumber",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_MST_InternalClosePrice_FundId",
                table: "MST_InternalClosePrice",
                column: "FundId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_InternalClosePrice_InstrumentId",
                table: "MST_InternalClosePrice",
                column: "InstrumentId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_InternalClosePrice_PriceDate_FundId_InstrumentId",
                table: "MST_InternalClosePrice",
                columns: new[] { "PriceDate", "FundId", "InstrumentId" },
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_MST_Issuer_ApprovalStatus",
                table: "MST_Issuer",
                column: "ApprovalStatus");

            migrationBuilder.CreateIndex(
                name: "IX_MST_Issuer_Code",
                table: "MST_Issuer",
                column: "Code",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_MST_Issuer_DocumentNumber",
                table: "MST_Issuer",
                column: "DocumentNumber",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_MST_Issuer_HoldingId",
                table: "MST_Issuer",
                column: "HoldingId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_MarketHoliday_ApprovalStatus",
                table: "MST_MarketHoliday",
                column: "ApprovalStatus");

            migrationBuilder.CreateIndex(
                name: "IX_MST_MarketHoliday_DocumentNumber",
                table: "MST_MarketHoliday",
                column: "DocumentNumber",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_MST_MarketHoliday_HolidayDate_MarketCode",
                table: "MST_MarketHoliday",
                columns: new[] { "HolidayDate", "MarketCode" },
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_MST_RiskAppetiteTier_ApprovalStatus",
                table: "MST_RiskAppetiteTier",
                column: "ApprovalStatus");

            migrationBuilder.CreateIndex(
                name: "IX_MST_RiskAppetiteTier_Code",
                table: "MST_RiskAppetiteTier",
                column: "Code",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_MST_RiskAppetiteTier_DocumentNumber",
                table: "MST_RiskAppetiteTier",
                column: "DocumentNumber",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_MST_RiskQuestionnaire_ApprovalStatus",
                table: "MST_RiskQuestionnaire",
                column: "ApprovalStatus");

            migrationBuilder.CreateIndex(
                name: "IX_MST_RiskQuestionnaire_DocumentNumber",
                table: "MST_RiskQuestionnaire",
                column: "DocumentNumber",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_MST_RiskQuestionnaire_QuestionCode",
                table: "MST_RiskQuestionnaire",
                column: "QuestionCode",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_MST_RiskQuestionOption_QuestionnaireId",
                table: "MST_RiskQuestionOption",
                column: "QuestionnaireId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_Sector_ApprovalStatus",
                table: "MST_Sector",
                column: "ApprovalStatus");

            migrationBuilder.CreateIndex(
                name: "IX_MST_Sector_Code",
                table: "MST_Sector",
                column: "Code",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_MST_Sector_DocumentNumber",
                table: "MST_Sector",
                column: "DocumentNumber",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_MST_SubSector_ApprovalStatus",
                table: "MST_SubSector",
                column: "ApprovalStatus");

            migrationBuilder.CreateIndex(
                name: "IX_MST_SubSector_Code",
                table: "MST_SubSector",
                column: "Code",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_MST_SubSector_DocumentNumber",
                table: "MST_SubSector",
                column: "DocumentNumber",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_MST_SubSector_SectorId",
                table: "MST_SubSector",
                column: "SectorId");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_ClientRiskAssessment_ComputedRiskTierId",
                table: "TRX_ClientRiskAssessment",
                column: "ComputedRiskTierId");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_ClientRiskAssessment_FundClientId",
                table: "TRX_ClientRiskAssessment",
                column: "FundClientId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "LOG_ClientAmendmentSnapshot");

            migrationBuilder.DropTable(
                name: "MST_AgentFeeRule");

            migrationBuilder.DropTable(
                name: "MST_AumMarket");

            migrationBuilder.DropTable(
                name: "MST_BenchmarkIndex");

            migrationBuilder.DropTable(
                name: "MST_BlacklistEntry");

            migrationBuilder.DropTable(
                name: "MST_ClosePrice");

            migrationBuilder.DropTable(
                name: "MST_CounterpartCommission");

            migrationBuilder.DropTable(
                name: "MST_CurrencyRate");

            migrationBuilder.DropTable(
                name: "MST_Department");

            migrationBuilder.DropTable(
                name: "MST_DocumentSequence");

            migrationBuilder.DropTable(
                name: "MST_FundCashAccount");

            migrationBuilder.DropTable(
                name: "MST_FundClientBankAccount");

            migrationBuilder.DropTable(
                name: "MST_FundClientBeneficialOwner");

            migrationBuilder.DropTable(
                name: "MST_FundClientDocument");

            migrationBuilder.DropTable(
                name: "MST_FundClientIndividualProfile");

            migrationBuilder.DropTable(
                name: "MST_FundClientInstitutionProfile");

            migrationBuilder.DropTable(
                name: "MST_FundMultiShareClass");

            migrationBuilder.DropTable(
                name: "MST_FundRiskProfileRule");

            migrationBuilder.DropTable(
                name: "MST_InstrumentSyariah");

            migrationBuilder.DropTable(
                name: "MST_InternalClosePrice");

            migrationBuilder.DropTable(
                name: "MST_MarketHoliday");

            migrationBuilder.DropTable(
                name: "MST_RiskQuestionOption");

            migrationBuilder.DropTable(
                name: "TRX_ClientRiskAssessment");

            migrationBuilder.DropTable(
                name: "MST_Counterpart");

            migrationBuilder.DropTable(
                name: "MST_Company");

            migrationBuilder.DropTable(
                name: "MST_BankBranch");

            migrationBuilder.DropTable(
                name: "MST_Fund");

            migrationBuilder.DropTable(
                name: "MST_Instrument");

            migrationBuilder.DropTable(
                name: "MST_RiskQuestionnaire");

            migrationBuilder.DropTable(
                name: "MST_FundClient");

            migrationBuilder.DropTable(
                name: "MST_Currency");

            migrationBuilder.DropTable(
                name: "MST_InstrumentUniverse");

            migrationBuilder.DropTable(
                name: "MST_Issuer");

            migrationBuilder.DropTable(
                name: "MST_SubSector");

            migrationBuilder.DropTable(
                name: "MST_Agent");

            migrationBuilder.DropTable(
                name: "MST_RiskAppetiteTier");

            migrationBuilder.DropTable(
                name: "MST_Holding");

            migrationBuilder.DropTable(
                name: "MST_Sector");

            migrationBuilder.DropTable(
                name: "MST_Bank");
        }
    }
}
