using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EnterpriseBase.Infrastructure.Persistence.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class AddProductMiMasterValueAndMasterDataParity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "BloombergCode",
                table: "MST_Instrument",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "BloombergIsin",
                table: "MST_Instrument",
                type: "nvarchar(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CountryCode",
                table: "MST_Instrument",
                type: "nvarchar(10)",
                maxLength: 10,
                nullable: false,
                defaultValue: "ID");

            migrationBuilder.AddColumn<bool>(
                name: "IsAffiliated",
                table: "MST_Instrument",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "LotInShare",
                table: "MST_Instrument",
                type: "int",
                nullable: false,
                defaultValue: 100);

            migrationBuilder.AddColumn<string>(
                name: "Sedol",
                table: "MST_Instrument",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ShortName",
                table: "MST_Instrument",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "AgentId",
                table: "MST_FundCashAccount",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CommissionCode",
                table: "MST_CounterpartCommission",
                type: "nvarchar(60)",
                maxLength: 60,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "DecimalCommission",
                table: "MST_CounterpartCommission",
                type: "int",
                nullable: false,
                defaultValue: 2);

            migrationBuilder.AddColumn<int>(
                name: "DecimalIncomeTaxSell",
                table: "MST_CounterpartCommission",
                type: "int",
                nullable: false,
                defaultValue: 2);

            migrationBuilder.AddColumn<int>(
                name: "DecimalKpei",
                table: "MST_CounterpartCommission",
                type: "int",
                nullable: false,
                defaultValue: 2);

            migrationBuilder.AddColumn<int>(
                name: "DecimalLevy",
                table: "MST_CounterpartCommission",
                type: "int",
                nullable: false,
                defaultValue: 2);

            migrationBuilder.AddColumn<int>(
                name: "DecimalVat",
                table: "MST_CounterpartCommission",
                type: "int",
                nullable: false,
                defaultValue: 2);

            migrationBuilder.AddColumn<int>(
                name: "DecimalWht",
                table: "MST_CounterpartCommission",
                type: "int",
                nullable: false,
                defaultValue: 2);

            migrationBuilder.AddColumn<bool>(
                name: "DefaultTax",
                table: "MST_CounterpartCommission",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<decimal>(
                name: "IncomeTaxSellPct",
                table: "MST_CounterpartCommission",
                type: "decimal(9,4)",
                precision: 9,
                scale: 4,
                nullable: false,
                defaultValue: 0.10m);

            migrationBuilder.AddColumn<string>(
                name: "OtcType",
                table: "MST_CounterpartCommission",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "OtcValue",
                table: "MST_CounterpartCommission",
                type: "decimal(22,4)",
                precision: 22,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RoundingCommission",
                table: "MST_CounterpartCommission",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "HalfUp");

            migrationBuilder.AddColumn<string>(
                name: "RoundingIncomeTaxSell",
                table: "MST_CounterpartCommission",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "HalfUp");

            migrationBuilder.AddColumn<string>(
                name: "RoundingKpei",
                table: "MST_CounterpartCommission",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "HalfUp");

            migrationBuilder.AddColumn<string>(
                name: "RoundingLevy",
                table: "MST_CounterpartCommission",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "HalfUp");

            migrationBuilder.AddColumn<string>(
                name: "RoundingVat",
                table: "MST_CounterpartCommission",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "HalfUp");

            migrationBuilder.AddColumn<string>(
                name: "RoundingWht",
                table: "MST_CounterpartCommission",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "HalfUp");

            migrationBuilder.AddColumn<string>(
                name: "ContactPerson",
                table: "MST_Counterpart",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CountryCode",
                table: "MST_Counterpart",
                type: "nvarchar(10)",
                maxLength: 10,
                nullable: false,
                defaultValue: "ID");

            migrationBuilder.AddColumn<Guid>(
                name: "CurrencyId",
                table: "MST_Counterpart",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "DecimalPlaces",
                table: "MST_Counterpart",
                type: "int",
                nullable: false,
                defaultValue: 2);

            migrationBuilder.AddColumn<string>(
                name: "Description",
                table: "MST_Counterpart",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Fax",
                table: "MST_Counterpart",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "LimitTransactionStampDuty",
                table: "MST_Counterpart",
                type: "decimal(22,4)",
                precision: 22,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MarketCode",
                table: "MST_Counterpart",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OffshoreName",
                table: "MST_Counterpart",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PlaceOfSettlement",
                table: "MST_Counterpart",
                type: "nvarchar(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RoundingMode",
                table: "MST_Counterpart",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "HalfUp");

            migrationBuilder.AddColumn<string>(
                name: "SafekeepingAccountNo",
                table: "MST_Counterpart",
                type: "nvarchar(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SinvestCode",
                table: "MST_Counterpart",
                type: "nvarchar(60)",
                maxLength: 60,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "StampDutyFee",
                table: "MST_Counterpart",
                type: "decimal(22,4)",
                precision: 22,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "HighPrice",
                table: "MST_ClosePrice",
                type: "decimal(24,10)",
                precision: 24,
                scale: 10,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "LowPrice",
                table: "MST_ClosePrice",
                type: "decimal(24,10)",
                precision: 24,
                scale: 10,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsDefaultBankBranch",
                table: "MST_BankBranch",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "CountryCode",
                table: "MST_Bank",
                type: "nvarchar(10)",
                maxLength: 10,
                nullable: false,
                defaultValue: "ID");

            migrationBuilder.AddColumn<string>(
                name: "SapCustId",
                table: "MST_Bank",
                type: "nvarchar(60)",
                maxLength: 60,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "ActiveDate",
                table: "MST_Agent",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AgentGroup",
                table: "MST_Agent",
                type: "nvarchar(60)",
                maxLength: 60,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AgentLevel",
                table: "MST_Agent",
                type: "nvarchar(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "AllowedFifo",
                table: "MST_Agent",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<int>(
                name: "Depth",
                table: "MST_Agent",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "Description",
                table: "MST_Agent",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ManagementFeeCalculation",
                table: "MST_Agent",
                type: "nvarchar(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ParentAgentId",
                table: "MST_Agent",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "ParentEffectiveDate",
                table: "MST_Agent",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SharingFeeCalculation",
                table: "MST_Agent",
                type: "nvarchar(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "UsePph21",
                table: "MST_Agent",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "UsePph23",
                table: "MST_Agent",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "UsePpn",
                table: "MST_Agent",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "MST_MasterValue",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TypeCode = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    Code = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    DescOne = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: false),
                    DescTwo = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: true),
                    Priority = table.Column<int>(type: "int", nullable: false),
                    Score = table.Column<decimal>(type: "decimal(10,4)", precision: 10, scale: 4, nullable: true),
                    IsHighRisk = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_MST_MasterValue", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MST_FundCashAccount_AgentId",
                table: "MST_FundCashAccount",
                column: "AgentId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_Counterpart_CurrencyId",
                table: "MST_Counterpart",
                column: "CurrencyId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_Agent_ParentAgentId",
                table: "MST_Agent",
                column: "ParentAgentId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_MasterValue_ApprovalStatus",
                table: "MST_MasterValue",
                column: "ApprovalStatus");

            migrationBuilder.CreateIndex(
                name: "IX_MST_MasterValue_DocumentNumber",
                table: "MST_MasterValue",
                column: "DocumentNumber",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_MST_MasterValue_TypeCode",
                table: "MST_MasterValue",
                column: "TypeCode");

            migrationBuilder.CreateIndex(
                name: "IX_MST_MasterValue_TypeCode_Code",
                table: "MST_MasterValue",
                columns: new[] { "TypeCode", "Code" },
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.AddForeignKey(
                name: "FK_MST_Agent_MST_Agent_ParentAgentId",
                table: "MST_Agent",
                column: "ParentAgentId",
                principalTable: "MST_Agent",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_MST_Counterpart_MST_Currency_CurrencyId",
                table: "MST_Counterpart",
                column: "CurrencyId",
                principalTable: "MST_Currency",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_MST_FundCashAccount_MST_Agent_AgentId",
                table: "MST_FundCashAccount",
                column: "AgentId",
                principalTable: "MST_Agent",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_MST_Agent_MST_Agent_ParentAgentId",
                table: "MST_Agent");

            migrationBuilder.DropForeignKey(
                name: "FK_MST_Counterpart_MST_Currency_CurrencyId",
                table: "MST_Counterpart");

            migrationBuilder.DropForeignKey(
                name: "FK_MST_FundCashAccount_MST_Agent_AgentId",
                table: "MST_FundCashAccount");

            migrationBuilder.DropTable(
                name: "MST_MasterValue");

            migrationBuilder.DropIndex(
                name: "IX_MST_FundCashAccount_AgentId",
                table: "MST_FundCashAccount");

            migrationBuilder.DropIndex(
                name: "IX_MST_Counterpart_CurrencyId",
                table: "MST_Counterpart");

            migrationBuilder.DropIndex(
                name: "IX_MST_Agent_ParentAgentId",
                table: "MST_Agent");

            migrationBuilder.DropColumn(
                name: "BloombergCode",
                table: "MST_Instrument");

            migrationBuilder.DropColumn(
                name: "BloombergIsin",
                table: "MST_Instrument");

            migrationBuilder.DropColumn(
                name: "CountryCode",
                table: "MST_Instrument");

            migrationBuilder.DropColumn(
                name: "IsAffiliated",
                table: "MST_Instrument");

            migrationBuilder.DropColumn(
                name: "LotInShare",
                table: "MST_Instrument");

            migrationBuilder.DropColumn(
                name: "Sedol",
                table: "MST_Instrument");

            migrationBuilder.DropColumn(
                name: "ShortName",
                table: "MST_Instrument");

            migrationBuilder.DropColumn(
                name: "AgentId",
                table: "MST_FundCashAccount");

            migrationBuilder.DropColumn(
                name: "CommissionCode",
                table: "MST_CounterpartCommission");

            migrationBuilder.DropColumn(
                name: "DecimalCommission",
                table: "MST_CounterpartCommission");

            migrationBuilder.DropColumn(
                name: "DecimalIncomeTaxSell",
                table: "MST_CounterpartCommission");

            migrationBuilder.DropColumn(
                name: "DecimalKpei",
                table: "MST_CounterpartCommission");

            migrationBuilder.DropColumn(
                name: "DecimalLevy",
                table: "MST_CounterpartCommission");

            migrationBuilder.DropColumn(
                name: "DecimalVat",
                table: "MST_CounterpartCommission");

            migrationBuilder.DropColumn(
                name: "DecimalWht",
                table: "MST_CounterpartCommission");

            migrationBuilder.DropColumn(
                name: "DefaultTax",
                table: "MST_CounterpartCommission");

            migrationBuilder.DropColumn(
                name: "IncomeTaxSellPct",
                table: "MST_CounterpartCommission");

            migrationBuilder.DropColumn(
                name: "OtcType",
                table: "MST_CounterpartCommission");

            migrationBuilder.DropColumn(
                name: "OtcValue",
                table: "MST_CounterpartCommission");

            migrationBuilder.DropColumn(
                name: "RoundingCommission",
                table: "MST_CounterpartCommission");

            migrationBuilder.DropColumn(
                name: "RoundingIncomeTaxSell",
                table: "MST_CounterpartCommission");

            migrationBuilder.DropColumn(
                name: "RoundingKpei",
                table: "MST_CounterpartCommission");

            migrationBuilder.DropColumn(
                name: "RoundingLevy",
                table: "MST_CounterpartCommission");

            migrationBuilder.DropColumn(
                name: "RoundingVat",
                table: "MST_CounterpartCommission");

            migrationBuilder.DropColumn(
                name: "RoundingWht",
                table: "MST_CounterpartCommission");

            migrationBuilder.DropColumn(
                name: "ContactPerson",
                table: "MST_Counterpart");

            migrationBuilder.DropColumn(
                name: "CountryCode",
                table: "MST_Counterpart");

            migrationBuilder.DropColumn(
                name: "CurrencyId",
                table: "MST_Counterpart");

            migrationBuilder.DropColumn(
                name: "DecimalPlaces",
                table: "MST_Counterpart");

            migrationBuilder.DropColumn(
                name: "Description",
                table: "MST_Counterpart");

            migrationBuilder.DropColumn(
                name: "Fax",
                table: "MST_Counterpart");

            migrationBuilder.DropColumn(
                name: "LimitTransactionStampDuty",
                table: "MST_Counterpart");

            migrationBuilder.DropColumn(
                name: "MarketCode",
                table: "MST_Counterpart");

            migrationBuilder.DropColumn(
                name: "OffshoreName",
                table: "MST_Counterpart");

            migrationBuilder.DropColumn(
                name: "PlaceOfSettlement",
                table: "MST_Counterpart");

            migrationBuilder.DropColumn(
                name: "RoundingMode",
                table: "MST_Counterpart");

            migrationBuilder.DropColumn(
                name: "SafekeepingAccountNo",
                table: "MST_Counterpart");

            migrationBuilder.DropColumn(
                name: "SinvestCode",
                table: "MST_Counterpart");

            migrationBuilder.DropColumn(
                name: "StampDutyFee",
                table: "MST_Counterpart");

            migrationBuilder.DropColumn(
                name: "HighPrice",
                table: "MST_ClosePrice");

            migrationBuilder.DropColumn(
                name: "LowPrice",
                table: "MST_ClosePrice");

            migrationBuilder.DropColumn(
                name: "IsDefaultBankBranch",
                table: "MST_BankBranch");

            migrationBuilder.DropColumn(
                name: "CountryCode",
                table: "MST_Bank");

            migrationBuilder.DropColumn(
                name: "SapCustId",
                table: "MST_Bank");

            migrationBuilder.DropColumn(
                name: "ActiveDate",
                table: "MST_Agent");

            migrationBuilder.DropColumn(
                name: "AgentGroup",
                table: "MST_Agent");

            migrationBuilder.DropColumn(
                name: "AgentLevel",
                table: "MST_Agent");

            migrationBuilder.DropColumn(
                name: "AllowedFifo",
                table: "MST_Agent");

            migrationBuilder.DropColumn(
                name: "Depth",
                table: "MST_Agent");

            migrationBuilder.DropColumn(
                name: "Description",
                table: "MST_Agent");

            migrationBuilder.DropColumn(
                name: "ManagementFeeCalculation",
                table: "MST_Agent");

            migrationBuilder.DropColumn(
                name: "ParentAgentId",
                table: "MST_Agent");

            migrationBuilder.DropColumn(
                name: "ParentEffectiveDate",
                table: "MST_Agent");

            migrationBuilder.DropColumn(
                name: "SharingFeeCalculation",
                table: "MST_Agent");

            migrationBuilder.DropColumn(
                name: "UsePph21",
                table: "MST_Agent");

            migrationBuilder.DropColumn(
                name: "UsePph23",
                table: "MST_Agent");

            migrationBuilder.DropColumn(
                name: "UsePpn",
                table: "MST_Agent");
        }
    }
}
