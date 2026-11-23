using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EnterpriseBase.Infrastructure.Persistence.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class AddHrisPhase1Core : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "MST_AddressType",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_MST_AddressType", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "MST_Company",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    TaxId = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Industry = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    Address = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: true),
                    Phone = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Email = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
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
                name: "MST_Country",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_MST_Country", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "MST_Currency",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Symbol = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_MST_Currency", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "MST_EmploymentStatus",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_MST_EmploymentStatus", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "MST_EmploymentType",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_MST_EmploymentType", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "MST_Grade",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    Level = table.Column<int>(type: "int", nullable: false),
                    Band = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_MST_Grade", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "MST_JobFamily",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_MST_JobFamily", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "MST_JobFunction",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_MST_JobFunction", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "MST_Language",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(15)", maxLength: 15, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_MST_Language", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "MST_MaritalStatus",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_MST_MaritalStatus", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "MST_Religion",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_MST_Religion", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "MST_ResignReason",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_MST_ResignReason", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "MST_Timezone",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Offset = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_MST_Timezone", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "MST_ProfitCenter",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CompanyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ParentProfitCenterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Code = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_MST_ProfitCenter", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MST_ProfitCenter_MST_Company_CompanyId",
                        column: x => x.CompanyId,
                        principalTable: "MST_Company",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MST_ProfitCenter_MST_ProfitCenter_ParentProfitCenterId",
                        column: x => x.ParentProfitCenterId,
                        principalTable: "MST_ProfitCenter",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MST_Project",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CompanyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(180)", maxLength: 180, nullable: false),
                    StartDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    EndDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_MST_Project", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MST_Project_MST_Company_CompanyId",
                        column: x => x.CompanyId,
                        principalTable: "MST_Company",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MST_LegalEntity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CompanyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    TaxId = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    CountryId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_MST_LegalEntity", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MST_LegalEntity_MST_Company_CompanyId",
                        column: x => x.CompanyId,
                        principalTable: "MST_Company",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MST_LegalEntity_MST_Country_CountryId",
                        column: x => x.CountryId,
                        principalTable: "MST_Country",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MST_Province",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CountryId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_MST_Province", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MST_Province_MST_Country_CountryId",
                        column: x => x.CountryId,
                        principalTable: "MST_Country",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MST_GradeStep",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    GradeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StepNo = table.Column<int>(type: "int", nullable: false),
                    MinSalary = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    MidSalary = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    MaxSalary = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_MST_GradeStep", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MST_GradeStep_MST_Grade_GradeId",
                        column: x => x.GradeId,
                        principalTable: "MST_Grade",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MST_JobCategory",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    JobFamilyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_MST_JobCategory", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MST_JobCategory_MST_JobFamily_JobFamilyId",
                        column: x => x.JobFamilyId,
                        principalTable: "MST_JobFamily",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MST_Employee",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CompanyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    EmployeeNo = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    FullName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    NickName = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    Gender = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    DateOfBirth = table.Column<DateTime>(type: "datetime2", nullable: true),
                    PlaceOfBirth = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    NationalityId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ReligionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    MaritalStatusId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    BloodType = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: true),
                    PhotoUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    HireDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_MST_Employee", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MST_Employee_AppUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AppUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MST_Employee_MST_Company_CompanyId",
                        column: x => x.CompanyId,
                        principalTable: "MST_Company",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MST_Employee_MST_Country_NationalityId",
                        column: x => x.NationalityId,
                        principalTable: "MST_Country",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MST_Employee_MST_MaritalStatus_MaritalStatusId",
                        column: x => x.MaritalStatusId,
                        principalTable: "MST_MaritalStatus",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MST_Employee_MST_Religion_ReligionId",
                        column: x => x.ReligionId,
                        principalTable: "MST_Religion",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MST_CostCenter",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CompanyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProfitCenterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Code = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_MST_CostCenter", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MST_CostCenter_MST_Company_CompanyId",
                        column: x => x.CompanyId,
                        principalTable: "MST_Company",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MST_CostCenter_MST_ProfitCenter_ProfitCenterId",
                        column: x => x.ProfitCenterId,
                        principalTable: "MST_ProfitCenter",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MST_BusinessUnit",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LegalEntityId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_MST_BusinessUnit", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MST_BusinessUnit_MST_LegalEntity_LegalEntityId",
                        column: x => x.LegalEntityId,
                        principalTable: "MST_LegalEntity",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MST_City",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProvinceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_MST_City", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MST_City_MST_Province_ProvinceId",
                        column: x => x.ProvinceId,
                        principalTable: "MST_Province",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MST_Job",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Title = table.Column<string>(type: "nvarchar(180)", maxLength: 180, nullable: false),
                    JobFamilyId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    JobCategoryId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    JobFunctionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_MST_Job", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MST_Job_MST_JobCategory_JobCategoryId",
                        column: x => x.JobCategoryId,
                        principalTable: "MST_JobCategory",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MST_Job_MST_JobFamily_JobFamilyId",
                        column: x => x.JobFamilyId,
                        principalTable: "MST_JobFamily",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MST_Job_MST_JobFunction_JobFunctionId",
                        column: x => x.JobFunctionId,
                        principalTable: "MST_JobFunction",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MST_Contact",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EmployeeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EmailPersonal = table.Column<string>(type: "nvarchar(180)", maxLength: 180, nullable: true),
                    EmailCompany = table.Column<string>(type: "nvarchar(180)", maxLength: 180, nullable: true),
                    MobileNo = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    EmergencyContactName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    EmergencyRelation = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    EmergencyPhone = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    IsPrimary = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_MST_Contact", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MST_Contact_MST_Employee_EmployeeId",
                        column: x => x.EmployeeId,
                        principalTable: "MST_Employee",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MST_EmployeeDependent",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EmployeeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FullName = table.Column<string>(type: "nvarchar(180)", maxLength: 180, nullable: false),
                    Relationship = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Gender = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    DateOfBirth = table.Column<DateTime>(type: "datetime2", nullable: true),
                    NationalIdNo = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    IsTaxDependent = table.Column<bool>(type: "bit", nullable: false),
                    IsBpjsCovered = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_MST_EmployeeDependent", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MST_EmployeeDependent_MST_Employee_EmployeeId",
                        column: x => x.EmployeeId,
                        principalTable: "MST_Employee",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MST_EmployeeEducation",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EmployeeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Degree = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    InstitutionName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Major = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    StartYear = table.Column<int>(type: "int", nullable: true),
                    GraduationYear = table.Column<int>(type: "int", nullable: true),
                    Gpa = table.Column<decimal>(type: "decimal(4,2)", precision: 4, scale: 2, nullable: true),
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
                    table.PrimaryKey("PK_MST_EmployeeEducation", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MST_EmployeeEducation_MST_Employee_EmployeeId",
                        column: x => x.EmployeeId,
                        principalTable: "MST_Employee",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MST_EmployeeExperience",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EmployeeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CompanyName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    JobTitle = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    StartDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    EndDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Summary = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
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
                    table.PrimaryKey("PK_MST_EmployeeExperience", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MST_EmployeeExperience_MST_Employee_EmployeeId",
                        column: x => x.EmployeeId,
                        principalTable: "MST_Employee",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MST_PersonalDetail",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EmployeeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    KtpNumber = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    PassportNo = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    PassportExpiry = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Npwp = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    BpjsKesehatanNo = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    BpjsTkNo = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    DrivingLicenseNo = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    VisaNo = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    KitasNo = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    TaxStatus = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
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
                    table.PrimaryKey("PK_MST_PersonalDetail", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MST_PersonalDetail_MST_Employee_EmployeeId",
                        column: x => x.EmployeeId,
                        principalTable: "MST_Employee",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MST_Division",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BusinessUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_MST_Division", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MST_Division_MST_BusinessUnit_BusinessUnitId",
                        column: x => x.BusinessUnitId,
                        principalTable: "MST_BusinessUnit",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MST_Address",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EmployeeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AddressTypeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AddressLine1 = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    AddressLine2 = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    CityId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ProvinceId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CountryId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PostalCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    IsPrimary = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_MST_Address", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MST_Address_MST_AddressType_AddressTypeId",
                        column: x => x.AddressTypeId,
                        principalTable: "MST_AddressType",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MST_Address_MST_City_CityId",
                        column: x => x.CityId,
                        principalTable: "MST_City",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MST_Address_MST_Country_CountryId",
                        column: x => x.CountryId,
                        principalTable: "MST_Country",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MST_Address_MST_Employee_EmployeeId",
                        column: x => x.EmployeeId,
                        principalTable: "MST_Employee",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MST_Address_MST_Province_ProvinceId",
                        column: x => x.ProvinceId,
                        principalTable: "MST_Province",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MST_WorkLocation",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CompanyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(180)", maxLength: 180, nullable: false),
                    Address = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: true),
                    CityId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Latitude = table.Column<decimal>(type: "decimal(9,6)", precision: 9, scale: 6, nullable: true),
                    Longitude = table.Column<decimal>(type: "decimal(9,6)", precision: 9, scale: 6, nullable: true),
                    GeofenceRadiusMeters = table.Column<int>(type: "int", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_MST_WorkLocation", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MST_WorkLocation_MST_City_CityId",
                        column: x => x.CityId,
                        principalTable: "MST_City",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MST_WorkLocation_MST_Company_CompanyId",
                        column: x => x.CompanyId,
                        principalTable: "MST_Company",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MST_Department",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DivisionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CostCenterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Code = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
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
                        name: "FK_MST_Department_MST_CostCenter_CostCenterId",
                        column: x => x.CostCenterId,
                        principalTable: "MST_CostCenter",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MST_Department_MST_Division_DivisionId",
                        column: x => x.DivisionId,
                        principalTable: "MST_Division",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MST_Position",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CompanyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DepartmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Code = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(180)", maxLength: 180, nullable: false),
                    JobId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    GradeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ParentPositionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    BudgetHeadcount = table.Column<int>(type: "int", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_MST_Position", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MST_Position_MST_Company_CompanyId",
                        column: x => x.CompanyId,
                        principalTable: "MST_Company",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MST_Position_MST_Department_DepartmentId",
                        column: x => x.DepartmentId,
                        principalTable: "MST_Department",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MST_Position_MST_Grade_GradeId",
                        column: x => x.GradeId,
                        principalTable: "MST_Grade",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MST_Position_MST_Job_JobId",
                        column: x => x.JobId,
                        principalTable: "MST_Job",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MST_Position_MST_Position_ParentPositionId",
                        column: x => x.ParentPositionId,
                        principalTable: "MST_Position",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MST_Section",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DepartmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_MST_Section", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MST_Section_MST_Department_DepartmentId",
                        column: x => x.DepartmentId,
                        principalTable: "MST_Department",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MST_PositionHierarchy",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PositionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ParentPositionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StartDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    EndDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_MST_PositionHierarchy", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MST_PositionHierarchy_MST_Position_ParentPositionId",
                        column: x => x.ParentPositionId,
                        principalTable: "MST_Position",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MST_PositionHierarchy_MST_Position_PositionId",
                        column: x => x.PositionId,
                        principalTable: "MST_Position",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TRX_EmployeeMovement",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EmployeeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MovementType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    EffectiveDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    FromCompanyId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ToCompanyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FromDepartmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ToDepartmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FromPositionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ToPositionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ToEmploymentTypeId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ToWorkLocationId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    NewContractEndDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Reason = table.Column<string>(type: "nvarchar(800)", maxLength: 800, nullable: true),
                    IsAppliedToEmployment = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    DocumentNumber = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    ApprovalStatus = table.Column<int>(type: "int", nullable: false),
                    CurrentStepOrder = table.Column<int>(type: "int", nullable: false),
                    TotalSteps = table.Column<int>(type: "int", nullable: false),
                    ApprovalInstanceId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SubmittedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    SubmittedBy = table.Column<string>(type: "nvarchar(180)", maxLength: 180, nullable: true),
                    FinalizedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    FinalizedBy = table.Column<string>(type: "nvarchar(180)", maxLength: 180, nullable: true),
                    StatusRemarks = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TRX_EmployeeMovement", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TRX_EmployeeMovement_MST_Company_ToCompanyId",
                        column: x => x.ToCompanyId,
                        principalTable: "MST_Company",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TRX_EmployeeMovement_MST_Department_ToDepartmentId",
                        column: x => x.ToDepartmentId,
                        principalTable: "MST_Department",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TRX_EmployeeMovement_MST_Employee_EmployeeId",
                        column: x => x.EmployeeId,
                        principalTable: "MST_Employee",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TRX_EmployeeMovement_MST_EmploymentType_ToEmploymentTypeId",
                        column: x => x.ToEmploymentTypeId,
                        principalTable: "MST_EmploymentType",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TRX_EmployeeMovement_MST_Position_ToPositionId",
                        column: x => x.ToPositionId,
                        principalTable: "MST_Position",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TRX_EmployeeMovement_MST_WorkLocation_ToWorkLocationId",
                        column: x => x.ToWorkLocationId,
                        principalTable: "MST_WorkLocation",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TRX_Employment",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EmployeeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CompanyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EmploymentTypeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EmploymentStatusId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PositionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DepartmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CostCenterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    WorkLocationId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ManagerEmployeeId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    JoinDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ProbationStartDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ProbationEndDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ConfirmationDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ContractStartDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ContractEndDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ResignDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ResignReasonId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RehireDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsPrimary = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_TRX_Employment", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TRX_Employment_MST_Company_CompanyId",
                        column: x => x.CompanyId,
                        principalTable: "MST_Company",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TRX_Employment_MST_CostCenter_CostCenterId",
                        column: x => x.CostCenterId,
                        principalTable: "MST_CostCenter",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TRX_Employment_MST_Department_DepartmentId",
                        column: x => x.DepartmentId,
                        principalTable: "MST_Department",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TRX_Employment_MST_Employee_EmployeeId",
                        column: x => x.EmployeeId,
                        principalTable: "MST_Employee",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TRX_Employment_MST_Employee_ManagerEmployeeId",
                        column: x => x.ManagerEmployeeId,
                        principalTable: "MST_Employee",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TRX_Employment_MST_EmploymentStatus_EmploymentStatusId",
                        column: x => x.EmploymentStatusId,
                        principalTable: "MST_EmploymentStatus",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TRX_Employment_MST_EmploymentType_EmploymentTypeId",
                        column: x => x.EmploymentTypeId,
                        principalTable: "MST_EmploymentType",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TRX_Employment_MST_Position_PositionId",
                        column: x => x.PositionId,
                        principalTable: "MST_Position",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TRX_Employment_MST_ResignReason_ResignReasonId",
                        column: x => x.ResignReasonId,
                        principalTable: "MST_ResignReason",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TRX_Employment_MST_WorkLocation_WorkLocationId",
                        column: x => x.WorkLocationId,
                        principalTable: "MST_WorkLocation",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MST_Address_AddressTypeId",
                table: "MST_Address",
                column: "AddressTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_Address_CityId",
                table: "MST_Address",
                column: "CityId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_Address_CountryId",
                table: "MST_Address",
                column: "CountryId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_Address_EmployeeId",
                table: "MST_Address",
                column: "EmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_Address_ProvinceId",
                table: "MST_Address",
                column: "ProvinceId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_AddressType_Code",
                table: "MST_AddressType",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MST_BusinessUnit_Code",
                table: "MST_BusinessUnit",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MST_BusinessUnit_LegalEntityId",
                table: "MST_BusinessUnit",
                column: "LegalEntityId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_City_Code",
                table: "MST_City",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MST_City_ProvinceId",
                table: "MST_City",
                column: "ProvinceId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_Company_Code",
                table: "MST_Company",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MST_Contact_EmployeeId",
                table: "MST_Contact",
                column: "EmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_CostCenter_Code",
                table: "MST_CostCenter",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MST_CostCenter_CompanyId",
                table: "MST_CostCenter",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_CostCenter_ProfitCenterId",
                table: "MST_CostCenter",
                column: "ProfitCenterId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_Country_Code",
                table: "MST_Country",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MST_Currency_Code",
                table: "MST_Currency",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MST_Department_Code",
                table: "MST_Department",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MST_Department_CostCenterId",
                table: "MST_Department",
                column: "CostCenterId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_Department_DivisionId",
                table: "MST_Department",
                column: "DivisionId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_Division_BusinessUnitId",
                table: "MST_Division",
                column: "BusinessUnitId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_Division_Code",
                table: "MST_Division",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MST_Employee_CompanyId_EmployeeNo",
                table: "MST_Employee",
                columns: new[] { "CompanyId", "EmployeeNo" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MST_Employee_MaritalStatusId",
                table: "MST_Employee",
                column: "MaritalStatusId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_Employee_NationalityId",
                table: "MST_Employee",
                column: "NationalityId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_Employee_ReligionId",
                table: "MST_Employee",
                column: "ReligionId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_Employee_UserId",
                table: "MST_Employee",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_EmployeeDependent_EmployeeId",
                table: "MST_EmployeeDependent",
                column: "EmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_EmployeeEducation_EmployeeId",
                table: "MST_EmployeeEducation",
                column: "EmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_EmployeeExperience_EmployeeId",
                table: "MST_EmployeeExperience",
                column: "EmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_EmploymentStatus_Code",
                table: "MST_EmploymentStatus",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MST_EmploymentType_Code",
                table: "MST_EmploymentType",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MST_Grade_Code",
                table: "MST_Grade",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MST_GradeStep_GradeId_StepNo",
                table: "MST_GradeStep",
                columns: new[] { "GradeId", "StepNo" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MST_Job_Code",
                table: "MST_Job",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MST_Job_JobCategoryId",
                table: "MST_Job",
                column: "JobCategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_Job_JobFamilyId",
                table: "MST_Job",
                column: "JobFamilyId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_Job_JobFunctionId",
                table: "MST_Job",
                column: "JobFunctionId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_JobCategory_Code",
                table: "MST_JobCategory",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MST_JobCategory_JobFamilyId",
                table: "MST_JobCategory",
                column: "JobFamilyId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_JobFamily_Code",
                table: "MST_JobFamily",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MST_JobFunction_Code",
                table: "MST_JobFunction",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MST_Language_Code",
                table: "MST_Language",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MST_LegalEntity_Code",
                table: "MST_LegalEntity",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MST_LegalEntity_CompanyId",
                table: "MST_LegalEntity",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_LegalEntity_CountryId",
                table: "MST_LegalEntity",
                column: "CountryId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_MaritalStatus_Code",
                table: "MST_MaritalStatus",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MST_PersonalDetail_EmployeeId",
                table: "MST_PersonalDetail",
                column: "EmployeeId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MST_Position_CompanyId_Code",
                table: "MST_Position",
                columns: new[] { "CompanyId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MST_Position_DepartmentId",
                table: "MST_Position",
                column: "DepartmentId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_Position_GradeId",
                table: "MST_Position",
                column: "GradeId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_Position_JobId",
                table: "MST_Position",
                column: "JobId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_Position_ParentPositionId",
                table: "MST_Position",
                column: "ParentPositionId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_PositionHierarchy_ParentPositionId",
                table: "MST_PositionHierarchy",
                column: "ParentPositionId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_PositionHierarchy_PositionId",
                table: "MST_PositionHierarchy",
                column: "PositionId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_ProfitCenter_Code",
                table: "MST_ProfitCenter",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MST_ProfitCenter_CompanyId",
                table: "MST_ProfitCenter",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_ProfitCenter_ParentProfitCenterId",
                table: "MST_ProfitCenter",
                column: "ParentProfitCenterId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_Project_Code",
                table: "MST_Project",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MST_Project_CompanyId",
                table: "MST_Project",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_Province_Code",
                table: "MST_Province",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MST_Province_CountryId",
                table: "MST_Province",
                column: "CountryId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_Religion_Code",
                table: "MST_Religion",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MST_ResignReason_Code",
                table: "MST_ResignReason",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MST_Section_Code",
                table: "MST_Section",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MST_Section_DepartmentId",
                table: "MST_Section",
                column: "DepartmentId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_Timezone_Code",
                table: "MST_Timezone",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MST_WorkLocation_CityId",
                table: "MST_WorkLocation",
                column: "CityId");

            migrationBuilder.CreateIndex(
                name: "IX_MST_WorkLocation_Code",
                table: "MST_WorkLocation",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MST_WorkLocation_CompanyId",
                table: "MST_WorkLocation",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_EmployeeMovement_ApprovalStatus",
                table: "TRX_EmployeeMovement",
                column: "ApprovalStatus");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_EmployeeMovement_DocumentNumber",
                table: "TRX_EmployeeMovement",
                column: "DocumentNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TRX_EmployeeMovement_EmployeeId",
                table: "TRX_EmployeeMovement",
                column: "EmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_EmployeeMovement_ToCompanyId",
                table: "TRX_EmployeeMovement",
                column: "ToCompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_EmployeeMovement_ToDepartmentId",
                table: "TRX_EmployeeMovement",
                column: "ToDepartmentId");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_EmployeeMovement_ToEmploymentTypeId",
                table: "TRX_EmployeeMovement",
                column: "ToEmploymentTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_EmployeeMovement_ToPositionId",
                table: "TRX_EmployeeMovement",
                column: "ToPositionId");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_EmployeeMovement_ToWorkLocationId",
                table: "TRX_EmployeeMovement",
                column: "ToWorkLocationId");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_Employment_CompanyId",
                table: "TRX_Employment",
                column: "CompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_Employment_CostCenterId",
                table: "TRX_Employment",
                column: "CostCenterId");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_Employment_DepartmentId",
                table: "TRX_Employment",
                column: "DepartmentId");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_Employment_EmployeeId",
                table: "TRX_Employment",
                column: "EmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_Employment_EmploymentStatusId",
                table: "TRX_Employment",
                column: "EmploymentStatusId");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_Employment_EmploymentTypeId",
                table: "TRX_Employment",
                column: "EmploymentTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_Employment_ManagerEmployeeId",
                table: "TRX_Employment",
                column: "ManagerEmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_Employment_PositionId",
                table: "TRX_Employment",
                column: "PositionId");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_Employment_ResignReasonId",
                table: "TRX_Employment",
                column: "ResignReasonId");

            migrationBuilder.CreateIndex(
                name: "IX_TRX_Employment_WorkLocationId",
                table: "TRX_Employment",
                column: "WorkLocationId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MST_Address");

            migrationBuilder.DropTable(
                name: "MST_Contact");

            migrationBuilder.DropTable(
                name: "MST_Currency");

            migrationBuilder.DropTable(
                name: "MST_EmployeeDependent");

            migrationBuilder.DropTable(
                name: "MST_EmployeeEducation");

            migrationBuilder.DropTable(
                name: "MST_EmployeeExperience");

            migrationBuilder.DropTable(
                name: "MST_GradeStep");

            migrationBuilder.DropTable(
                name: "MST_Language");

            migrationBuilder.DropTable(
                name: "MST_PersonalDetail");

            migrationBuilder.DropTable(
                name: "MST_PositionHierarchy");

            migrationBuilder.DropTable(
                name: "MST_Project");

            migrationBuilder.DropTable(
                name: "MST_Section");

            migrationBuilder.DropTable(
                name: "MST_Timezone");

            migrationBuilder.DropTable(
                name: "TRX_EmployeeMovement");

            migrationBuilder.DropTable(
                name: "TRX_Employment");

            migrationBuilder.DropTable(
                name: "MST_AddressType");

            migrationBuilder.DropTable(
                name: "MST_Employee");

            migrationBuilder.DropTable(
                name: "MST_EmploymentStatus");

            migrationBuilder.DropTable(
                name: "MST_EmploymentType");

            migrationBuilder.DropTable(
                name: "MST_Position");

            migrationBuilder.DropTable(
                name: "MST_ResignReason");

            migrationBuilder.DropTable(
                name: "MST_WorkLocation");

            migrationBuilder.DropTable(
                name: "MST_MaritalStatus");

            migrationBuilder.DropTable(
                name: "MST_Religion");

            migrationBuilder.DropTable(
                name: "MST_Department");

            migrationBuilder.DropTable(
                name: "MST_Grade");

            migrationBuilder.DropTable(
                name: "MST_Job");

            migrationBuilder.DropTable(
                name: "MST_City");

            migrationBuilder.DropTable(
                name: "MST_CostCenter");

            migrationBuilder.DropTable(
                name: "MST_Division");

            migrationBuilder.DropTable(
                name: "MST_JobCategory");

            migrationBuilder.DropTable(
                name: "MST_JobFunction");

            migrationBuilder.DropTable(
                name: "MST_Province");

            migrationBuilder.DropTable(
                name: "MST_ProfitCenter");

            migrationBuilder.DropTable(
                name: "MST_BusinessUnit");

            migrationBuilder.DropTable(
                name: "MST_JobFamily");

            migrationBuilder.DropTable(
                name: "MST_LegalEntity");

            migrationBuilder.DropTable(
                name: "MST_Company");

            migrationBuilder.DropTable(
                name: "MST_Country");
        }
    }
}
