using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EnterpriseBase.Infrastructure.Persistence.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class AddProductMiComplexMasterAndUr : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "BreachReason",
                table: "TRX_UnitTransaction",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(600)",
                oldMaxLength: 600,
                oldNullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CounterpartClientId",
                table: "TRX_UnitTransaction",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TransferDirection",
                table: "TRX_UnitTransaction",
                type: "nvarchar(10)",
                maxLength: 10,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TransferGroupId",
                table: "TRX_UnitTransaction",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "AssetLast1Year",
                table: "MST_FundClientInstitutionProfile",
                type: "decimal(22,4)",
                precision: 22,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "AssetLast2Year",
                table: "MST_FundClientInstitutionProfile",
                type: "decimal(22,4)",
                precision: 22,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "AssetLast3Year",
                table: "MST_FundClientInstitutionProfile",
                type: "decimal(22,4)",
                precision: 22,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Characteristic",
                table: "MST_FundClientInstitutionProfile",
                type: "nvarchar(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CompanyCity",
                table: "MST_FundClientInstitutionProfile",
                type: "nvarchar(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CompanyCountry",
                table: "MST_FundClientInstitutionProfile",
                type: "nvarchar(10)",
                maxLength: 10,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CompanyDistrict",
                table: "MST_FundClientInstitutionProfile",
                type: "nvarchar(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CompanyProvince",
                table: "MST_FundClientInstitutionProfile",
                type: "nvarchar(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CompanySubDistrict",
                table: "MST_FundClientInstitutionProfile",
                type: "nvarchar(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CompanyType",
                table: "MST_FundClientInstitutionProfile",
                type: "nvarchar(60)",
                maxLength: 60,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CompanyZipCode",
                table: "MST_FundClientInstitutionProfile",
                type: "nvarchar(15)",
                maxLength: 15,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DomicileAddress",
                table: "MST_FundClientInstitutionProfile",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DomicileCity",
                table: "MST_FundClientInstitutionProfile",
                type: "nvarchar(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DomicileDistrict",
                table: "MST_FundClientInstitutionProfile",
                type: "nvarchar(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DomicileProvince",
                table: "MST_FundClientInstitutionProfile",
                type: "nvarchar(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "DomicileSameAsCompany",
                table: "MST_FundClientInstitutionProfile",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "DomicileSubDistrict",
                table: "MST_FundClientInstitutionProfile",
                type: "nvarchar(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DomicileZipCode",
                table: "MST_FundClientInstitutionProfile",
                type: "nvarchar(15)",
                maxLength: 15,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "EstablishmentCountry",
                table: "MST_FundClientInstitutionProfile",
                type: "nvarchar(10)",
                maxLength: 10,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "EstablishmentDate",
                table: "MST_FundClientInstitutionProfile",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "EstablishmentPlace",
                table: "MST_FundClientInstitutionProfile",
                type: "nvarchar(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FatcaStatus",
                table: "MST_FundClientInstitutionProfile",
                type: "nvarchar(60)",
                maxLength: 60,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FaxNumber",
                table: "MST_FundClientInstitutionProfile",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "GiinNumber",
                table: "MST_FundClientInstitutionProfile",
                type: "nvarchar(60)",
                maxLength: 60,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "InvestmentObjective",
                table: "MST_FundClientInstitutionProfile",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "InvestmentObjectiveOther",
                table: "MST_FundClientInstitutionProfile",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LineOfBusiness",
                table: "MST_FundClientInstitutionProfile",
                type: "nvarchar(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LineOfBusinessOther",
                table: "MST_FundClientInstitutionProfile",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "NpwpRegDate",
                table: "MST_FundClientInstitutionProfile",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "OperatingProfitLast1Year",
                table: "MST_FundClientInstitutionProfile",
                type: "decimal(22,4)",
                precision: 22,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "OperatingProfitLast2Year",
                table: "MST_FundClientInstitutionProfile",
                type: "decimal(22,4)",
                precision: 22,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "OperatingProfitLast3Year",
                table: "MST_FundClientInstitutionProfile",
                type: "decimal(22,4)",
                precision: 22,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "SiupExpDate",
                table: "MST_FundClientInstitutionProfile",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SiupNumber",
                table: "MST_FundClientInstitutionProfile",
                type: "nvarchar(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "SkdExpDate",
                table: "MST_FundClientInstitutionProfile",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SkdNumber",
                table: "MST_FundClientInstitutionProfile",
                type: "nvarchar(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SourceOfFund",
                table: "MST_FundClientInstitutionProfile",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SourceOfFundOther",
                table: "MST_FundClientInstitutionProfile",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SubstantialUsOwnerAddress",
                table: "MST_FundClientInstitutionProfile",
                type: "nvarchar(400)",
                maxLength: 400,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SubstantialUsOwnerName",
                table: "MST_FundClientInstitutionProfile",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SubstantialUsOwnerTin",
                table: "MST_FundClientInstitutionProfile",
                type: "nvarchar(60)",
                maxLength: 60,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Website",
                table: "MST_FundClientInstitutionProfile",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AdditionalIncomeBracket",
                table: "MST_FundClientIndividualProfile",
                type: "nvarchar(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "BirthCountry",
                table: "MST_FundClientIndividualProfile",
                type: "nvarchar(10)",
                maxLength: 10,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CorrespondenceCity",
                table: "MST_FundClientIndividualProfile",
                type: "nvarchar(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CorrespondenceCountry",
                table: "MST_FundClientIndividualProfile",
                type: "nvarchar(10)",
                maxLength: 10,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CorrespondenceDistrict",
                table: "MST_FundClientIndividualProfile",
                type: "nvarchar(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CorrespondenceProvince",
                table: "MST_FundClientIndividualProfile",
                type: "nvarchar(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CorrespondenceRt",
                table: "MST_FundClientIndividualProfile",
                type: "nvarchar(10)",
                maxLength: 10,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CorrespondenceRw",
                table: "MST_FundClientIndividualProfile",
                type: "nvarchar(10)",
                maxLength: 10,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "CorrespondenceSameAsIdentity",
                table: "MST_FundClientIndividualProfile",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "CorrespondenceSubDistrict",
                table: "MST_FundClientIndividualProfile",
                type: "nvarchar(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CorrespondenceZipCode",
                table: "MST_FundClientIndividualProfile",
                type: "nvarchar(15)",
                maxLength: 15,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DomicileAddress",
                table: "MST_FundClientIndividualProfile",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DomicileCity",
                table: "MST_FundClientIndividualProfile",
                type: "nvarchar(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DomicileCountry",
                table: "MST_FundClientIndividualProfile",
                type: "nvarchar(10)",
                maxLength: 10,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DomicileDistrict",
                table: "MST_FundClientIndividualProfile",
                type: "nvarchar(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DomicileProvince",
                table: "MST_FundClientIndividualProfile",
                type: "nvarchar(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DomicileRt",
                table: "MST_FundClientIndividualProfile",
                type: "nvarchar(10)",
                maxLength: 10,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DomicileRw",
                table: "MST_FundClientIndividualProfile",
                type: "nvarchar(10)",
                maxLength: 10,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "DomicileSameAsIdentity",
                table: "MST_FundClientIndividualProfile",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "DomicileSubDistrict",
                table: "MST_FundClientIndividualProfile",
                type: "nvarchar(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DomicileZipCode",
                table: "MST_FundClientIndividualProfile",
                type: "nvarchar(15)",
                maxLength: 15,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Education",
                table: "MST_FundClientIndividualProfile",
                type: "nvarchar(60)",
                maxLength: 60,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FatcaStatus",
                table: "MST_FundClientIndividualProfile",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FaxNumber",
                table: "MST_FundClientIndividualProfile",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FirstName",
                table: "MST_FundClientIndividualProfile",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ForeignTinNumber",
                table: "MST_FundClientIndividualProfile",
                type: "nvarchar(60)",
                maxLength: 60,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "IdentityCountry",
                table: "MST_FundClientIndividualProfile",
                type: "nvarchar(10)",
                maxLength: 10,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "IdentityDistrict",
                table: "MST_FundClientIndividualProfile",
                type: "nvarchar(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "IdentityExpDate",
                table: "MST_FundClientIndividualProfile",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IdentityLifetime",
                table: "MST_FundClientIndividualProfile",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "IdentityProvince",
                table: "MST_FundClientIndividualProfile",
                type: "nvarchar(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "IdentityRegDate",
                table: "MST_FundClientIndividualProfile",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "IdentityRt",
                table: "MST_FundClientIndividualProfile",
                type: "nvarchar(10)",
                maxLength: 10,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "IdentityRw",
                table: "MST_FundClientIndividualProfile",
                type: "nvarchar(10)",
                maxLength: 10,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "IdentitySubDistrict",
                table: "MST_FundClientIndividualProfile",
                type: "nvarchar(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "IdentityType",
                table: "MST_FundClientIndividualProfile",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "IdentityZipCode",
                table: "MST_FundClientIndividualProfile",
                type: "nvarchar(15)",
                maxLength: 15,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "InvestmentObjective",
                table: "MST_FundClientIndividualProfile",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "InvestmentObjectiveOther",
                table: "MST_FundClientIndividualProfile",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsUsPerson",
                table: "MST_FundClientIndividualProfile",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "JobPosition",
                table: "MST_FundClientIndividualProfile",
                type: "nvarchar(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LastName",
                table: "MST_FundClientIndividualProfile",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "LengthOfEmploymentMonths",
                table: "MST_FundClientIndividualProfile",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MaritalStatus",
                table: "MST_FundClientIndividualProfile",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MiddleName",
                table: "MST_FundClientIndividualProfile",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MobilePhone",
                table: "MST_FundClientIndividualProfile",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MothersMaidenName",
                table: "MST_FundClientIndividualProfile",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "NpwpRegDate",
                table: "MST_FundClientIndividualProfile",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OfficeAddress",
                table: "MST_FundClientIndividualProfile",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OfficeCity",
                table: "MST_FundClientIndividualProfile",
                type: "nvarchar(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OfficeCountry",
                table: "MST_FundClientIndividualProfile",
                type: "nvarchar(10)",
                maxLength: 10,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OfficeDistrict",
                table: "MST_FundClientIndividualProfile",
                type: "nvarchar(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OfficePhone",
                table: "MST_FundClientIndividualProfile",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OfficeProvince",
                table: "MST_FundClientIndividualProfile",
                type: "nvarchar(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OfficeSubDistrict",
                table: "MST_FundClientIndividualProfile",
                type: "nvarchar(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OfficeZipCode",
                table: "MST_FundClientIndividualProfile",
                type: "nvarchar(15)",
                maxLength: 15,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Religion",
                table: "MST_FundClientIndividualProfile",
                type: "nvarchar(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SourceOfFundOther",
                table: "MST_FundClientIndividualProfile",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TinIssuanceCountry",
                table: "MST_FundClientIndividualProfile",
                type: "nvarchar(10)",
                maxLength: 10,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TinNumber",
                table: "MST_FundClientIndividualProfile",
                type: "nvarchar(60)",
                maxLength: 60,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Address",
                table: "MST_FundClientBeneficialOwner",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "BirthDate",
                table: "MST_FundClientBeneficialOwner",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "BirthPlace",
                table: "MST_FundClientBeneficialOwner",
                type: "nvarchar(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "BoKind",
                table: "MST_FundClientBeneficialOwner",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Characteristic",
                table: "MST_FundClientBeneficialOwner",
                type: "nvarchar(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CompanyType",
                table: "MST_FundClientBeneficialOwner",
                type: "nvarchar(60)",
                maxLength: 60,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Email",
                table: "MST_FundClientBeneficialOwner",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "IdentityExpDate",
                table: "MST_FundClientBeneficialOwner",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "IncomeBracket",
                table: "MST_FundClientBeneficialOwner",
                type: "nvarchar(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LineOfBusiness",
                table: "MST_FundClientBeneficialOwner",
                type: "nvarchar(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "NibNumber",
                table: "MST_FundClientBeneficialOwner",
                type: "nvarchar(60)",
                maxLength: 60,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "NpwpNumber",
                table: "MST_FundClientBeneficialOwner",
                type: "nvarchar(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Occupation",
                table: "MST_FundClientBeneficialOwner",
                type: "nvarchar(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PhoneNumber",
                table: "MST_FundClientBeneficialOwner",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SourceOfFund",
                table: "MST_FundClientBeneficialOwner",
                type: "nvarchar(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "BiMemberCode",
                table: "MST_FundClientBankAccount",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "BicCode",
                table: "MST_FundClientBankAccount",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ActiveStatusMaster",
                table: "MST_FundClient",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ActiveStatusSubRek",
                table: "MST_FundClient",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "CantRedeem",
                table: "MST_FundClient",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "CantSubscribe",
                table: "MST_FundClient",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "CantSwitch",
                table: "MST_FundClient",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateOnly>(
                name: "DeactivationDate",
                table: "MST_FundClient",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsAffiliated",
                table: "MST_FundClient",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateOnly>(
                name: "OpeningDateSinvest",
                table: "MST_FundClient",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "WeightedRiskScore",
                table: "MST_FundClient",
                type: "decimal(9,4)",
                precision: 9,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "AllowSwitching",
                table: "MST_Fund",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "BloombergCode",
                table: "MST_Fund",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CustodianBankBranchId",
                table: "MST_Fund",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "DefaultRedemptionFeePct",
                table: "MST_Fund",
                type: "decimal(9,4)",
                precision: 9,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<int>(
                name: "DefaultRedemptionPaymentDays",
                table: "MST_Fund",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<decimal>(
                name: "DefaultSubscriptionFeePct",
                table: "MST_Fund",
                type: "decimal(9,4)",
                precision: 9,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "DefaultSwitchingFeePct",
                table: "MST_Fund",
                type: "decimal(9,4)",
                precision: 9,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<DateOnly>(
                name: "EffectiveDate",
                table: "MST_Fund",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FundCategory",
                table: "MST_Fund",
                type: "nvarchar(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FundSid",
                table: "MST_Fund",
                type: "nvarchar(60)",
                maxLength: 60,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FundTypeInternal",
                table: "MST_Fund",
                type: "nvarchar(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "InternalCode",
                table: "MST_Fund",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsHighRiskInvestment",
                table: "MST_Fund",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsNonWht",
                table: "MST_Fund",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "IsinCode",
                table: "MST_Fund",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "IssueDate",
                table: "MST_Fund",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ManagementFeeMethod",
                table: "MST_Fund",
                type: "nvarchar(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "MaturityDate",
                table: "MST_Fund",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "MaxRedemptionPerDayAmount",
                table: "MST_Fund",
                type: "decimal(22,4)",
                precision: 22,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "MaxRedemptionPerDayPct",
                table: "MST_Fund",
                type: "decimal(9,4)",
                precision: 9,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "MaxSwitchingPerDayAmount",
                table: "MST_Fund",
                type: "decimal(22,4)",
                precision: 22,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "MaxUnits",
                table: "MST_Fund",
                type: "decimal(24,4)",
                precision: 24,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "MinInitialSubscription",
                table: "MST_Fund",
                type: "decimal(22,4)",
                precision: 22,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "MinRedemptionAmount",
                table: "MST_Fund",
                type: "decimal(22,4)",
                precision: 22,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "MinRemainingBalanceAmount",
                table: "MST_Fund",
                type: "decimal(22,4)",
                precision: 22,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "MinRemainingBalanceUnits",
                table: "MST_Fund",
                type: "decimal(24,10)",
                precision: 24,
                scale: 10,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "MinSubsequentSubscription",
                table: "MST_Fund",
                type: "decimal(22,4)",
                precision: 22,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "MinSwitchInAmount",
                table: "MST_Fund",
                type: "decimal(22,4)",
                precision: 22,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "MinSwitchOutAmount",
                table: "MST_Fund",
                type: "decimal(22,4)",
                precision: 22,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "NavRoundingMode",
                table: "MST_Fund",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<bool>(
                name: "NeedRecon",
                table: "MST_Fund",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "NkpdName",
                table: "MST_Fund",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Npwp",
                table: "MST_Fund",
                type: "nvarchar(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OjkLetterNo",
                table: "MST_Fund",
                type: "nvarchar(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SharingFeeCalculation",
                table: "MST_Fund",
                type: "nvarchar(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "UnitDecimalPlaces",
                table: "MST_Fund",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "UnitRoundingMode",
                table: "MST_Fund",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<bool>(
                name: "UseInternalClosePrice",
                table: "MST_Fund",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "UseSinvestFee",
                table: "MST_Fund",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "MST_FundClientAgentAssignment",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FundClientId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AgentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EffectiveDate = table.Column<DateOnly>(type: "date", nullable: false),
                    IsPrimary = table.Column<bool>(type: "bit", nullable: false),
                    Remarks = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: true),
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
                    table.PrimaryKey("PK_MST_FundClientAgentAssignment", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MST_FundClientAgentAssignment_MST_Agent_AgentId",
                        column: x => x.AgentId,
                        principalTable: "MST_Agent",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MST_FundClientAgentAssignment_MST_FundClient_FundClientId",
                        column: x => x.FundClientId,
                        principalTable: "MST_FundClient",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MST_FundClientFamilyMember",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FundClientId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Relationship = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    FullName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    MobilePhone = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    BirthPlace = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    BirthDate = table.Column<DateOnly>(type: "date", nullable: true),
                    IdentityType = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    IdentityNumber = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                    Occupation = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    IncomeBracket = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    SourceOfFund = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    OfficeName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    JobPosition = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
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
                    table.PrimaryKey("PK_MST_FundClientFamilyMember", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MST_FundClientFamilyMember_MST_FundClient_FundClientId",
                        column: x => x.FundClientId,
                        principalTable: "MST_FundClient",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MST_FundClientHeir",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FundClientId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FullName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Relationship = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    IdentityType = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    IdentityNumber = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                    PhoneNumber = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    AllocationPct = table.Column<decimal>(type: "decimal(9,4)", precision: 9, scale: 4, nullable: true),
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
                    table.PrimaryKey("PK_MST_FundClientHeir", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MST_FundClientHeir_MST_FundClient_FundClientId",
                        column: x => x.FundClientId,
                        principalTable: "MST_FundClient",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MST_FundClientKeyPerson",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FundClientId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RoleType = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    FullName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    PositionTitle = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    Email = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    PhoneNumber = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    BirthPlace = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    BirthDate = table.Column<DateOnly>(type: "date", nullable: true),
                    Nationality = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: true),
                    IdentityType = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    IdentityNumber = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                    IdentityExpDate = table.Column<DateOnly>(type: "date", nullable: true),
                    NpwpNumber = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    IsPep = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_MST_FundClientKeyPerson", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MST_FundClientKeyPerson_MST_FundClient_FundClientId",
                        column: x => x.FundClientId,
                        principalTable: "MST_FundClient",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MST_FundClientShareholder",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FundClientId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ShareholderType = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    FullName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Nationality = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: true),
                    IdentityOrNibNumber = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                    RegistrationDate = table.Column<DateOnly>(type: "date", nullable: true),
                    OwnershipPct = table.Column<decimal>(type: "decimal(9,4)", precision: 9, scale: 4, nullable: false),
                    IsPep = table.Column<bool>(type: "bit", nullable: false),
                    RegisteredAddress = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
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
                    table.PrimaryKey("PK_MST_FundClientShareholder", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MST_FundClientShareholder_MST_FundClient_FundClientId",
                        column: x => x.FundClientId,
                        principalTable: "MST_FundClient",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TRX_UnitTransaction_CounterpartClientId",
                table: "TRX_UnitTransaction",
                column: "CounterpartClientId");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_UnitTransaction_SinvestReference_NavDate",
                table: "TRX_UnitTransaction",
                columns: new[] { "SinvestReference", "NavDate" });

            migrationBuilder.CreateIndex(
                name: "IX_TRX_UnitTransaction_TransferGroupId",
                table: "TRX_UnitTransaction",
                column: "TransferGroupId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_Fund_CustodianBankBranchId",
                table: "MST_Fund",
                column: "CustodianBankBranchId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_FundClientAgentAssignment_AgentId",
                table: "MST_FundClientAgentAssignment",
                column: "AgentId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_FundClientAgentAssignment_FundClientId",
                table: "MST_FundClientAgentAssignment",
                column: "FundClientId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_FundClientFamilyMember_FundClientId",
                table: "MST_FundClientFamilyMember",
                column: "FundClientId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_FundClientHeir_FundClientId",
                table: "MST_FundClientHeir",
                column: "FundClientId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_FundClientKeyPerson_FundClientId",
                table: "MST_FundClientKeyPerson",
                column: "FundClientId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_FundClientShareholder_FundClientId",
                table: "MST_FundClientShareholder",
                column: "FundClientId");

            migrationBuilder.AddForeignKey(
                name: "FK_MST_Fund_MST_BankBranch_CustodianBankBranchId",
                table: "MST_Fund",
                column: "CustodianBankBranchId",
                principalTable: "MST_BankBranch",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_TRX_UnitTransaction_MST_FundClient_CounterpartClientId",
                table: "TRX_UnitTransaction",
                column: "CounterpartClientId",
                principalTable: "MST_FundClient",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_MST_Fund_MST_BankBranch_CustodianBankBranchId",
                table: "MST_Fund");

            migrationBuilder.DropForeignKey(
                name: "FK_TRX_UnitTransaction_MST_FundClient_CounterpartClientId",
                table: "TRX_UnitTransaction");

            migrationBuilder.DropTable(
                name: "MST_FundClientAgentAssignment");

            migrationBuilder.DropTable(
                name: "MST_FundClientFamilyMember");

            migrationBuilder.DropTable(
                name: "MST_FundClientHeir");

            migrationBuilder.DropTable(
                name: "MST_FundClientKeyPerson");

            migrationBuilder.DropTable(
                name: "MST_FundClientShareholder");

            migrationBuilder.DropIndex(
                name: "IX_TRX_UnitTransaction_CounterpartClientId",
                table: "TRX_UnitTransaction");

            migrationBuilder.DropIndex(
                name: "IX_TRX_UnitTransaction_SinvestReference_NavDate",
                table: "TRX_UnitTransaction");

            migrationBuilder.DropIndex(
                name: "IX_TRX_UnitTransaction_TransferGroupId",
                table: "TRX_UnitTransaction");

            migrationBuilder.DropIndex(
                name: "IX_MST_Fund_CustodianBankBranchId",
                table: "MST_Fund");

            migrationBuilder.DropColumn(
                name: "CounterpartClientId",
                table: "TRX_UnitTransaction");

            migrationBuilder.DropColumn(
                name: "TransferDirection",
                table: "TRX_UnitTransaction");

            migrationBuilder.DropColumn(
                name: "TransferGroupId",
                table: "TRX_UnitTransaction");

            migrationBuilder.DropColumn(
                name: "AssetLast1Year",
                table: "MST_FundClientInstitutionProfile");

            migrationBuilder.DropColumn(
                name: "AssetLast2Year",
                table: "MST_FundClientInstitutionProfile");

            migrationBuilder.DropColumn(
                name: "AssetLast3Year",
                table: "MST_FundClientInstitutionProfile");

            migrationBuilder.DropColumn(
                name: "Characteristic",
                table: "MST_FundClientInstitutionProfile");

            migrationBuilder.DropColumn(
                name: "CompanyCity",
                table: "MST_FundClientInstitutionProfile");

            migrationBuilder.DropColumn(
                name: "CompanyCountry",
                table: "MST_FundClientInstitutionProfile");

            migrationBuilder.DropColumn(
                name: "CompanyDistrict",
                table: "MST_FundClientInstitutionProfile");

            migrationBuilder.DropColumn(
                name: "CompanyProvince",
                table: "MST_FundClientInstitutionProfile");

            migrationBuilder.DropColumn(
                name: "CompanySubDistrict",
                table: "MST_FundClientInstitutionProfile");

            migrationBuilder.DropColumn(
                name: "CompanyType",
                table: "MST_FundClientInstitutionProfile");

            migrationBuilder.DropColumn(
                name: "CompanyZipCode",
                table: "MST_FundClientInstitutionProfile");

            migrationBuilder.DropColumn(
                name: "DomicileAddress",
                table: "MST_FundClientInstitutionProfile");

            migrationBuilder.DropColumn(
                name: "DomicileCity",
                table: "MST_FundClientInstitutionProfile");

            migrationBuilder.DropColumn(
                name: "DomicileDistrict",
                table: "MST_FundClientInstitutionProfile");

            migrationBuilder.DropColumn(
                name: "DomicileProvince",
                table: "MST_FundClientInstitutionProfile");

            migrationBuilder.DropColumn(
                name: "DomicileSameAsCompany",
                table: "MST_FundClientInstitutionProfile");

            migrationBuilder.DropColumn(
                name: "DomicileSubDistrict",
                table: "MST_FundClientInstitutionProfile");

            migrationBuilder.DropColumn(
                name: "DomicileZipCode",
                table: "MST_FundClientInstitutionProfile");

            migrationBuilder.DropColumn(
                name: "EstablishmentCountry",
                table: "MST_FundClientInstitutionProfile");

            migrationBuilder.DropColumn(
                name: "EstablishmentDate",
                table: "MST_FundClientInstitutionProfile");

            migrationBuilder.DropColumn(
                name: "EstablishmentPlace",
                table: "MST_FundClientInstitutionProfile");

            migrationBuilder.DropColumn(
                name: "FatcaStatus",
                table: "MST_FundClientInstitutionProfile");

            migrationBuilder.DropColumn(
                name: "FaxNumber",
                table: "MST_FundClientInstitutionProfile");

            migrationBuilder.DropColumn(
                name: "GiinNumber",
                table: "MST_FundClientInstitutionProfile");

            migrationBuilder.DropColumn(
                name: "InvestmentObjective",
                table: "MST_FundClientInstitutionProfile");

            migrationBuilder.DropColumn(
                name: "InvestmentObjectiveOther",
                table: "MST_FundClientInstitutionProfile");

            migrationBuilder.DropColumn(
                name: "LineOfBusiness",
                table: "MST_FundClientInstitutionProfile");

            migrationBuilder.DropColumn(
                name: "LineOfBusinessOther",
                table: "MST_FundClientInstitutionProfile");

            migrationBuilder.DropColumn(
                name: "NpwpRegDate",
                table: "MST_FundClientInstitutionProfile");

            migrationBuilder.DropColumn(
                name: "OperatingProfitLast1Year",
                table: "MST_FundClientInstitutionProfile");

            migrationBuilder.DropColumn(
                name: "OperatingProfitLast2Year",
                table: "MST_FundClientInstitutionProfile");

            migrationBuilder.DropColumn(
                name: "OperatingProfitLast3Year",
                table: "MST_FundClientInstitutionProfile");

            migrationBuilder.DropColumn(
                name: "SiupExpDate",
                table: "MST_FundClientInstitutionProfile");

            migrationBuilder.DropColumn(
                name: "SiupNumber",
                table: "MST_FundClientInstitutionProfile");

            migrationBuilder.DropColumn(
                name: "SkdExpDate",
                table: "MST_FundClientInstitutionProfile");

            migrationBuilder.DropColumn(
                name: "SkdNumber",
                table: "MST_FundClientInstitutionProfile");

            migrationBuilder.DropColumn(
                name: "SourceOfFund",
                table: "MST_FundClientInstitutionProfile");

            migrationBuilder.DropColumn(
                name: "SourceOfFundOther",
                table: "MST_FundClientInstitutionProfile");

            migrationBuilder.DropColumn(
                name: "SubstantialUsOwnerAddress",
                table: "MST_FundClientInstitutionProfile");

            migrationBuilder.DropColumn(
                name: "SubstantialUsOwnerName",
                table: "MST_FundClientInstitutionProfile");

            migrationBuilder.DropColumn(
                name: "SubstantialUsOwnerTin",
                table: "MST_FundClientInstitutionProfile");

            migrationBuilder.DropColumn(
                name: "Website",
                table: "MST_FundClientInstitutionProfile");

            migrationBuilder.DropColumn(
                name: "AdditionalIncomeBracket",
                table: "MST_FundClientIndividualProfile");

            migrationBuilder.DropColumn(
                name: "BirthCountry",
                table: "MST_FundClientIndividualProfile");

            migrationBuilder.DropColumn(
                name: "CorrespondenceCity",
                table: "MST_FundClientIndividualProfile");

            migrationBuilder.DropColumn(
                name: "CorrespondenceCountry",
                table: "MST_FundClientIndividualProfile");

            migrationBuilder.DropColumn(
                name: "CorrespondenceDistrict",
                table: "MST_FundClientIndividualProfile");

            migrationBuilder.DropColumn(
                name: "CorrespondenceProvince",
                table: "MST_FundClientIndividualProfile");

            migrationBuilder.DropColumn(
                name: "CorrespondenceRt",
                table: "MST_FundClientIndividualProfile");

            migrationBuilder.DropColumn(
                name: "CorrespondenceRw",
                table: "MST_FundClientIndividualProfile");

            migrationBuilder.DropColumn(
                name: "CorrespondenceSameAsIdentity",
                table: "MST_FundClientIndividualProfile");

            migrationBuilder.DropColumn(
                name: "CorrespondenceSubDistrict",
                table: "MST_FundClientIndividualProfile");

            migrationBuilder.DropColumn(
                name: "CorrespondenceZipCode",
                table: "MST_FundClientIndividualProfile");

            migrationBuilder.DropColumn(
                name: "DomicileAddress",
                table: "MST_FundClientIndividualProfile");

            migrationBuilder.DropColumn(
                name: "DomicileCity",
                table: "MST_FundClientIndividualProfile");

            migrationBuilder.DropColumn(
                name: "DomicileCountry",
                table: "MST_FundClientIndividualProfile");

            migrationBuilder.DropColumn(
                name: "DomicileDistrict",
                table: "MST_FundClientIndividualProfile");

            migrationBuilder.DropColumn(
                name: "DomicileProvince",
                table: "MST_FundClientIndividualProfile");

            migrationBuilder.DropColumn(
                name: "DomicileRt",
                table: "MST_FundClientIndividualProfile");

            migrationBuilder.DropColumn(
                name: "DomicileRw",
                table: "MST_FundClientIndividualProfile");

            migrationBuilder.DropColumn(
                name: "DomicileSameAsIdentity",
                table: "MST_FundClientIndividualProfile");

            migrationBuilder.DropColumn(
                name: "DomicileSubDistrict",
                table: "MST_FundClientIndividualProfile");

            migrationBuilder.DropColumn(
                name: "DomicileZipCode",
                table: "MST_FundClientIndividualProfile");

            migrationBuilder.DropColumn(
                name: "Education",
                table: "MST_FundClientIndividualProfile");

            migrationBuilder.DropColumn(
                name: "FatcaStatus",
                table: "MST_FundClientIndividualProfile");

            migrationBuilder.DropColumn(
                name: "FaxNumber",
                table: "MST_FundClientIndividualProfile");

            migrationBuilder.DropColumn(
                name: "FirstName",
                table: "MST_FundClientIndividualProfile");

            migrationBuilder.DropColumn(
                name: "ForeignTinNumber",
                table: "MST_FundClientIndividualProfile");

            migrationBuilder.DropColumn(
                name: "IdentityCountry",
                table: "MST_FundClientIndividualProfile");

            migrationBuilder.DropColumn(
                name: "IdentityDistrict",
                table: "MST_FundClientIndividualProfile");

            migrationBuilder.DropColumn(
                name: "IdentityExpDate",
                table: "MST_FundClientIndividualProfile");

            migrationBuilder.DropColumn(
                name: "IdentityLifetime",
                table: "MST_FundClientIndividualProfile");

            migrationBuilder.DropColumn(
                name: "IdentityProvince",
                table: "MST_FundClientIndividualProfile");

            migrationBuilder.DropColumn(
                name: "IdentityRegDate",
                table: "MST_FundClientIndividualProfile");

            migrationBuilder.DropColumn(
                name: "IdentityRt",
                table: "MST_FundClientIndividualProfile");

            migrationBuilder.DropColumn(
                name: "IdentityRw",
                table: "MST_FundClientIndividualProfile");

            migrationBuilder.DropColumn(
                name: "IdentitySubDistrict",
                table: "MST_FundClientIndividualProfile");

            migrationBuilder.DropColumn(
                name: "IdentityType",
                table: "MST_FundClientIndividualProfile");

            migrationBuilder.DropColumn(
                name: "IdentityZipCode",
                table: "MST_FundClientIndividualProfile");

            migrationBuilder.DropColumn(
                name: "InvestmentObjective",
                table: "MST_FundClientIndividualProfile");

            migrationBuilder.DropColumn(
                name: "InvestmentObjectiveOther",
                table: "MST_FundClientIndividualProfile");

            migrationBuilder.DropColumn(
                name: "IsUsPerson",
                table: "MST_FundClientIndividualProfile");

            migrationBuilder.DropColumn(
                name: "JobPosition",
                table: "MST_FundClientIndividualProfile");

            migrationBuilder.DropColumn(
                name: "LastName",
                table: "MST_FundClientIndividualProfile");

            migrationBuilder.DropColumn(
                name: "LengthOfEmploymentMonths",
                table: "MST_FundClientIndividualProfile");

            migrationBuilder.DropColumn(
                name: "MaritalStatus",
                table: "MST_FundClientIndividualProfile");

            migrationBuilder.DropColumn(
                name: "MiddleName",
                table: "MST_FundClientIndividualProfile");

            migrationBuilder.DropColumn(
                name: "MobilePhone",
                table: "MST_FundClientIndividualProfile");

            migrationBuilder.DropColumn(
                name: "MothersMaidenName",
                table: "MST_FundClientIndividualProfile");

            migrationBuilder.DropColumn(
                name: "NpwpRegDate",
                table: "MST_FundClientIndividualProfile");

            migrationBuilder.DropColumn(
                name: "OfficeAddress",
                table: "MST_FundClientIndividualProfile");

            migrationBuilder.DropColumn(
                name: "OfficeCity",
                table: "MST_FundClientIndividualProfile");

            migrationBuilder.DropColumn(
                name: "OfficeCountry",
                table: "MST_FundClientIndividualProfile");

            migrationBuilder.DropColumn(
                name: "OfficeDistrict",
                table: "MST_FundClientIndividualProfile");

            migrationBuilder.DropColumn(
                name: "OfficePhone",
                table: "MST_FundClientIndividualProfile");

            migrationBuilder.DropColumn(
                name: "OfficeProvince",
                table: "MST_FundClientIndividualProfile");

            migrationBuilder.DropColumn(
                name: "OfficeSubDistrict",
                table: "MST_FundClientIndividualProfile");

            migrationBuilder.DropColumn(
                name: "OfficeZipCode",
                table: "MST_FundClientIndividualProfile");

            migrationBuilder.DropColumn(
                name: "Religion",
                table: "MST_FundClientIndividualProfile");

            migrationBuilder.DropColumn(
                name: "SourceOfFundOther",
                table: "MST_FundClientIndividualProfile");

            migrationBuilder.DropColumn(
                name: "TinIssuanceCountry",
                table: "MST_FundClientIndividualProfile");

            migrationBuilder.DropColumn(
                name: "TinNumber",
                table: "MST_FundClientIndividualProfile");

            migrationBuilder.DropColumn(
                name: "Address",
                table: "MST_FundClientBeneficialOwner");

            migrationBuilder.DropColumn(
                name: "BirthDate",
                table: "MST_FundClientBeneficialOwner");

            migrationBuilder.DropColumn(
                name: "BirthPlace",
                table: "MST_FundClientBeneficialOwner");

            migrationBuilder.DropColumn(
                name: "BoKind",
                table: "MST_FundClientBeneficialOwner");

            migrationBuilder.DropColumn(
                name: "Characteristic",
                table: "MST_FundClientBeneficialOwner");

            migrationBuilder.DropColumn(
                name: "CompanyType",
                table: "MST_FundClientBeneficialOwner");

            migrationBuilder.DropColumn(
                name: "Email",
                table: "MST_FundClientBeneficialOwner");

            migrationBuilder.DropColumn(
                name: "IdentityExpDate",
                table: "MST_FundClientBeneficialOwner");

            migrationBuilder.DropColumn(
                name: "IncomeBracket",
                table: "MST_FundClientBeneficialOwner");

            migrationBuilder.DropColumn(
                name: "LineOfBusiness",
                table: "MST_FundClientBeneficialOwner");

            migrationBuilder.DropColumn(
                name: "NibNumber",
                table: "MST_FundClientBeneficialOwner");

            migrationBuilder.DropColumn(
                name: "NpwpNumber",
                table: "MST_FundClientBeneficialOwner");

            migrationBuilder.DropColumn(
                name: "Occupation",
                table: "MST_FundClientBeneficialOwner");

            migrationBuilder.DropColumn(
                name: "PhoneNumber",
                table: "MST_FundClientBeneficialOwner");

            migrationBuilder.DropColumn(
                name: "SourceOfFund",
                table: "MST_FundClientBeneficialOwner");

            migrationBuilder.DropColumn(
                name: "BiMemberCode",
                table: "MST_FundClientBankAccount");

            migrationBuilder.DropColumn(
                name: "BicCode",
                table: "MST_FundClientBankAccount");

            migrationBuilder.DropColumn(
                name: "ActiveStatusMaster",
                table: "MST_FundClient");

            migrationBuilder.DropColumn(
                name: "ActiveStatusSubRek",
                table: "MST_FundClient");

            migrationBuilder.DropColumn(
                name: "CantRedeem",
                table: "MST_FundClient");

            migrationBuilder.DropColumn(
                name: "CantSubscribe",
                table: "MST_FundClient");

            migrationBuilder.DropColumn(
                name: "CantSwitch",
                table: "MST_FundClient");

            migrationBuilder.DropColumn(
                name: "DeactivationDate",
                table: "MST_FundClient");

            migrationBuilder.DropColumn(
                name: "IsAffiliated",
                table: "MST_FundClient");

            migrationBuilder.DropColumn(
                name: "OpeningDateSinvest",
                table: "MST_FundClient");

            migrationBuilder.DropColumn(
                name: "WeightedRiskScore",
                table: "MST_FundClient");

            migrationBuilder.DropColumn(
                name: "AllowSwitching",
                table: "MST_Fund");

            migrationBuilder.DropColumn(
                name: "BloombergCode",
                table: "MST_Fund");

            migrationBuilder.DropColumn(
                name: "CustodianBankBranchId",
                table: "MST_Fund");

            migrationBuilder.DropColumn(
                name: "DefaultRedemptionFeePct",
                table: "MST_Fund");

            migrationBuilder.DropColumn(
                name: "DefaultRedemptionPaymentDays",
                table: "MST_Fund");

            migrationBuilder.DropColumn(
                name: "DefaultSubscriptionFeePct",
                table: "MST_Fund");

            migrationBuilder.DropColumn(
                name: "DefaultSwitchingFeePct",
                table: "MST_Fund");

            migrationBuilder.DropColumn(
                name: "EffectiveDate",
                table: "MST_Fund");

            migrationBuilder.DropColumn(
                name: "FundCategory",
                table: "MST_Fund");

            migrationBuilder.DropColumn(
                name: "FundSid",
                table: "MST_Fund");

            migrationBuilder.DropColumn(
                name: "FundTypeInternal",
                table: "MST_Fund");

            migrationBuilder.DropColumn(
                name: "InternalCode",
                table: "MST_Fund");

            migrationBuilder.DropColumn(
                name: "IsHighRiskInvestment",
                table: "MST_Fund");

            migrationBuilder.DropColumn(
                name: "IsNonWht",
                table: "MST_Fund");

            migrationBuilder.DropColumn(
                name: "IsinCode",
                table: "MST_Fund");

            migrationBuilder.DropColumn(
                name: "IssueDate",
                table: "MST_Fund");

            migrationBuilder.DropColumn(
                name: "ManagementFeeMethod",
                table: "MST_Fund");

            migrationBuilder.DropColumn(
                name: "MaturityDate",
                table: "MST_Fund");

            migrationBuilder.DropColumn(
                name: "MaxRedemptionPerDayAmount",
                table: "MST_Fund");

            migrationBuilder.DropColumn(
                name: "MaxRedemptionPerDayPct",
                table: "MST_Fund");

            migrationBuilder.DropColumn(
                name: "MaxSwitchingPerDayAmount",
                table: "MST_Fund");

            migrationBuilder.DropColumn(
                name: "MaxUnits",
                table: "MST_Fund");

            migrationBuilder.DropColumn(
                name: "MinInitialSubscription",
                table: "MST_Fund");

            migrationBuilder.DropColumn(
                name: "MinRedemptionAmount",
                table: "MST_Fund");

            migrationBuilder.DropColumn(
                name: "MinRemainingBalanceAmount",
                table: "MST_Fund");

            migrationBuilder.DropColumn(
                name: "MinRemainingBalanceUnits",
                table: "MST_Fund");

            migrationBuilder.DropColumn(
                name: "MinSubsequentSubscription",
                table: "MST_Fund");

            migrationBuilder.DropColumn(
                name: "MinSwitchInAmount",
                table: "MST_Fund");

            migrationBuilder.DropColumn(
                name: "MinSwitchOutAmount",
                table: "MST_Fund");

            migrationBuilder.DropColumn(
                name: "NavRoundingMode",
                table: "MST_Fund");

            migrationBuilder.DropColumn(
                name: "NeedRecon",
                table: "MST_Fund");

            migrationBuilder.DropColumn(
                name: "NkpdName",
                table: "MST_Fund");

            migrationBuilder.DropColumn(
                name: "Npwp",
                table: "MST_Fund");

            migrationBuilder.DropColumn(
                name: "OjkLetterNo",
                table: "MST_Fund");

            migrationBuilder.DropColumn(
                name: "SharingFeeCalculation",
                table: "MST_Fund");

            migrationBuilder.DropColumn(
                name: "UnitDecimalPlaces",
                table: "MST_Fund");

            migrationBuilder.DropColumn(
                name: "UnitRoundingMode",
                table: "MST_Fund");

            migrationBuilder.DropColumn(
                name: "UseInternalClosePrice",
                table: "MST_Fund");

            migrationBuilder.DropColumn(
                name: "UseSinvestFee",
                table: "MST_Fund");

            migrationBuilder.AlterColumn<string>(
                name: "BreachReason",
                table: "TRX_UnitTransaction",
                type: "nvarchar(600)",
                maxLength: 600,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(1000)",
                oldMaxLength: 1000,
                oldNullable: true);
        }
    }
}
