using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EnterpriseBase.Infrastructure.Persistence.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class AddProductMiUnitRegistryParity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "DistributedIncomeId",
                table: "TRX_UnitTransaction",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "PostedAt",
                table: "TRX_UnitTransaction",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PostedBy",
                table: "TRX_UnitTransaction",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PostingStatus",
                table: "TRX_UnitTransaction",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Draft");

            migrationBuilder.AddColumn<Guid>(
                name: "RegularInstructionId",
                table: "TRX_UnitTransaction",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "RevisedAt",
                table: "TRX_UnitTransaction",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RevisedBy",
                table: "TRX_UnitTransaction",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TransactionSubType",
                table: "TRX_UnitTransaction",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "Ordinary");

            migrationBuilder.AddColumn<decimal>(
                name: "AdjustmentUnits",
                table: "TRX_UnitReconcileItem",
                type: "decimal(24,10)",
                precision: 24,
                scale: 10,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "DscFeeAmount",
                table: "TRX_UnitFeeSummary",
                type: "decimal(22,4)",
                precision: 22,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "DscFeePct",
                table: "TRX_UnitFeeSummary",
                type: "decimal(9,4)",
                precision: 9,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<int>(
                name: "DscHoldingDays",
                table: "TRX_UnitFeeSummary",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FeeScope",
                table: "TRX_UnitFeeSummary",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Direct");

            migrationBuilder.AddColumn<bool>(
                name: "UseDsc",
                table: "TRX_UnitFeeSummary",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "CalculationBasis",
                table: "TRX_DistributedIncome",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "PerUnit");

            migrationBuilder.AddColumn<string>(
                name: "DistributionMode",
                table: "TRX_DistributedIncome",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "Confirmed");

            migrationBuilder.AddColumn<decimal>(
                name: "EligibleUnitPosition",
                table: "TRX_DistributedIncome",
                type: "decimal(24,10)",
                precision: 24,
                scale: 10,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "CounterpartFundCode",
                table: "TRX_AperdTransactionStaging",
                type: "nvarchar(60)",
                maxLength: 60,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "FeePct",
                table: "TRX_AperdTransactionStaging",
                type: "decimal(9,4)",
                precision: 9,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<DateOnly>(
                name: "PaymentDate",
                table: "TRX_AperdTransactionStaging",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReferenceNo",
                table: "TRX_AperdTransactionStaging",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ResolvedCounterpartFundId",
                table: "TRX_AperdTransactionStaging",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "BankId",
                table: "MST_RegularInstructionProject",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "GeneratedCount",
                table: "MST_RegularInstruction",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateOnly>(
                name: "LastGeneratedDate",
                table: "MST_RegularInstruction",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "NetAmount",
                table: "MST_RegularInstruction",
                type: "decimal(22,4)",
                precision: 22,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "SpouseName",
                table: "MST_FundClientIndividualProfile",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Email",
                table: "MST_FundClientHeir",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RelationshipOther",
                table: "MST_FundClientHeir",
                type: "nvarchar(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "ActiveStatus",
                table: "MST_FundClientBankAccount",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<int>(
                name: "NoBank",
                table: "MST_FundClientBankAccount",
                type: "int",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.CreateIndex(
                name: "IX_TRX_UnitTransaction_DistributedIncomeId",
                table: "TRX_UnitTransaction",
                column: "DistributedIncomeId");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_UnitTransaction_RegularInstructionId",
                table: "TRX_UnitTransaction",
                column: "RegularInstructionId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_RegularInstructionProject_BankId",
                table: "MST_RegularInstructionProject",
                column: "BankId");

            migrationBuilder.AddForeignKey(
                name: "FK_MST_RegularInstructionProject_MST_Bank_BankId",
                table: "MST_RegularInstructionProject",
                column: "BankId",
                principalTable: "MST_Bank",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_TRX_UnitTransaction_MST_RegularInstruction_RegularInstructionId",
                table: "TRX_UnitTransaction",
                column: "RegularInstructionId",
                principalTable: "MST_RegularInstruction",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_TRX_UnitTransaction_TRX_DistributedIncome_DistributedIncomeId",
                table: "TRX_UnitTransaction",
                column: "DistributedIncomeId",
                principalTable: "TRX_DistributedIncome",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_MST_RegularInstructionProject_MST_Bank_BankId",
                table: "MST_RegularInstructionProject");

            migrationBuilder.DropForeignKey(
                name: "FK_TRX_UnitTransaction_MST_RegularInstruction_RegularInstructionId",
                table: "TRX_UnitTransaction");

            migrationBuilder.DropForeignKey(
                name: "FK_TRX_UnitTransaction_TRX_DistributedIncome_DistributedIncomeId",
                table: "TRX_UnitTransaction");

            migrationBuilder.DropIndex(
                name: "IX_TRX_UnitTransaction_DistributedIncomeId",
                table: "TRX_UnitTransaction");

            migrationBuilder.DropIndex(
                name: "IX_TRX_UnitTransaction_RegularInstructionId",
                table: "TRX_UnitTransaction");

            migrationBuilder.DropIndex(
                name: "IX_MST_RegularInstructionProject_BankId",
                table: "MST_RegularInstructionProject");

            migrationBuilder.DropColumn(
                name: "DistributedIncomeId",
                table: "TRX_UnitTransaction");

            migrationBuilder.DropColumn(
                name: "PostedAt",
                table: "TRX_UnitTransaction");

            migrationBuilder.DropColumn(
                name: "PostedBy",
                table: "TRX_UnitTransaction");

            migrationBuilder.DropColumn(
                name: "PostingStatus",
                table: "TRX_UnitTransaction");

            migrationBuilder.DropColumn(
                name: "RegularInstructionId",
                table: "TRX_UnitTransaction");

            migrationBuilder.DropColumn(
                name: "RevisedAt",
                table: "TRX_UnitTransaction");

            migrationBuilder.DropColumn(
                name: "RevisedBy",
                table: "TRX_UnitTransaction");

            migrationBuilder.DropColumn(
                name: "TransactionSubType",
                table: "TRX_UnitTransaction");

            migrationBuilder.DropColumn(
                name: "AdjustmentUnits",
                table: "TRX_UnitReconcileItem");

            migrationBuilder.DropColumn(
                name: "DscFeeAmount",
                table: "TRX_UnitFeeSummary");

            migrationBuilder.DropColumn(
                name: "DscFeePct",
                table: "TRX_UnitFeeSummary");

            migrationBuilder.DropColumn(
                name: "DscHoldingDays",
                table: "TRX_UnitFeeSummary");

            migrationBuilder.DropColumn(
                name: "FeeScope",
                table: "TRX_UnitFeeSummary");

            migrationBuilder.DropColumn(
                name: "UseDsc",
                table: "TRX_UnitFeeSummary");

            migrationBuilder.DropColumn(
                name: "CalculationBasis",
                table: "TRX_DistributedIncome");

            migrationBuilder.DropColumn(
                name: "DistributionMode",
                table: "TRX_DistributedIncome");

            migrationBuilder.DropColumn(
                name: "EligibleUnitPosition",
                table: "TRX_DistributedIncome");

            migrationBuilder.DropColumn(
                name: "CounterpartFundCode",
                table: "TRX_AperdTransactionStaging");

            migrationBuilder.DropColumn(
                name: "FeePct",
                table: "TRX_AperdTransactionStaging");

            migrationBuilder.DropColumn(
                name: "PaymentDate",
                table: "TRX_AperdTransactionStaging");

            migrationBuilder.DropColumn(
                name: "ReferenceNo",
                table: "TRX_AperdTransactionStaging");

            migrationBuilder.DropColumn(
                name: "ResolvedCounterpartFundId",
                table: "TRX_AperdTransactionStaging");

            migrationBuilder.DropColumn(
                name: "BankId",
                table: "MST_RegularInstructionProject");

            migrationBuilder.DropColumn(
                name: "GeneratedCount",
                table: "MST_RegularInstruction");

            migrationBuilder.DropColumn(
                name: "LastGeneratedDate",
                table: "MST_RegularInstruction");

            migrationBuilder.DropColumn(
                name: "NetAmount",
                table: "MST_RegularInstruction");

            migrationBuilder.DropColumn(
                name: "SpouseName",
                table: "MST_FundClientIndividualProfile");

            migrationBuilder.DropColumn(
                name: "Email",
                table: "MST_FundClientHeir");

            migrationBuilder.DropColumn(
                name: "RelationshipOther",
                table: "MST_FundClientHeir");

            migrationBuilder.DropColumn(
                name: "ActiveStatus",
                table: "MST_FundClientBankAccount");

            migrationBuilder.DropColumn(
                name: "NoBank",
                table: "MST_FundClientBankAccount");
        }
    }
}
