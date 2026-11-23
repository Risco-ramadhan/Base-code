using EnterpriseBase.Domain.Entities.Hris;
using Microsoft.EntityFrameworkCore;

namespace EnterpriseBase.Infrastructure.Persistence.Configurations;

internal static class HrisPayrollModelConfiguration
{
    public static void ApplyHrisPayrollConfigurations(this ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<HrisBank>(b =>
        {
            b.ToTable("MST_Bank");
            b.HasKey(x => x.Id);
            b.Property(x => x.Code).HasMaxLength(30).IsRequired();
            b.Property(x => x.Name).HasMaxLength(150).IsRequired();
            b.Property(x => x.SwiftCode).HasMaxLength(30);
            b.HasIndex(x => x.Code).IsUnique();
            b.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<HrisEmployeeBankAccount>(b =>
        {
            b.ToTable("MST_BankAccount");
            b.HasKey(x => x.Id);
            b.Property(x => x.AccountNumber).HasMaxLength(60).IsRequired();
            b.Property(x => x.AccountHolderName).HasMaxLength(180).IsRequired();
            b.Property(x => x.BranchName).HasMaxLength(120);
            b.HasOne(x => x.Employee).WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.Bank).WithMany().HasForeignKey(x => x.BankId).OnDelete(DeleteBehavior.Restrict);
            b.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<HrisSalaryComponent>(b =>
        {
            b.ToTable("MST_SalaryComponent");
            b.HasKey(x => x.Id);
            b.Property(x => x.Code).HasMaxLength(40).IsRequired();
            b.Property(x => x.Name).HasMaxLength(150).IsRequired();
            b.Property(x => x.ComponentType).HasMaxLength(40).IsRequired();
            b.HasIndex(x => x.Code).IsUnique();
            b.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<HrisEmployeeCompensation>(b =>
        {
            b.ToTable("MST_EmployeeCompensation");
            b.HasKey(x => x.Id);
            b.Property(x => x.BasicSalary).HasPrecision(18, 2);
            b.Property(x => x.PositionAllowance).HasPrecision(18, 2);
            b.Property(x => x.TransportAllowance).HasPrecision(18, 2);
            b.Property(x => x.MealAllowance).HasPrecision(18, 2);
            b.Property(x => x.Currency).HasMaxLength(10).IsRequired();
            b.HasOne(x => x.Employee).WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
            b.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<HrisBpjsConfig>(b =>
        {
            b.ToTable("MST_BpjsConfig");
            b.HasKey(x => x.Id);
            b.Property(x => x.KesehatanEmployerRate).HasPrecision(6, 4);
            b.Property(x => x.KesehatanEmployeeRate).HasPrecision(6, 4);
            b.Property(x => x.KesehatanWageCap).HasPrecision(18, 2);
            b.Property(x => x.JkkEmployerRate).HasPrecision(6, 4);
            b.Property(x => x.JkmEmployerRate).HasPrecision(6, 4);
            b.Property(x => x.JhtEmployerRate).HasPrecision(6, 4);
            b.Property(x => x.JhtEmployeeRate).HasPrecision(6, 4);
            b.Property(x => x.JpEmployerRate).HasPrecision(6, 4);
            b.Property(x => x.JpEmployeeRate).HasPrecision(6, 4);
            b.Property(x => x.JpWageCap).HasPrecision(18, 2);
            b.HasIndex(x => x.CompanyId).IsUnique();
            b.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
            b.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<HrisPayrollPeriod>(b =>
        {
            b.ToTable("MST_PayrollPeriod");
            b.HasKey(x => x.Id);
            b.Property(x => x.PeriodCode).HasMaxLength(30).IsRequired();
            b.Property(x => x.PeriodName).HasMaxLength(100).IsRequired();
            b.HasIndex(x => new { x.CompanyId, x.PeriodCode }).IsUnique();
            b.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
            b.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<HrisPayrollRun>(b =>
        {
            b.ToTable("TRX_PayrollRun");
            b.HasKey(x => x.Id);
            b.Property(x => x.DocumentNumber).HasMaxLength(80).IsRequired();
            b.Property(x => x.TotalGrossSalary).HasPrecision(18, 2);
            b.Property(x => x.TotalAllowances).HasPrecision(18, 2);
            b.Property(x => x.TotalOvertimePay).HasPrecision(18, 2);
            b.Property(x => x.TotalReimbursements).HasPrecision(18, 2);
            b.Property(x => x.TotalBpjsEmployee).HasPrecision(18, 2);
            b.Property(x => x.TotalBpjsEmployer).HasPrecision(18, 2);
            b.Property(x => x.TotalPph21Tax).HasPrecision(18, 2);
            b.Property(x => x.TotalLoanDeductions).HasPrecision(18, 2);
            b.Property(x => x.TotalNetTakeHomePay).HasPrecision(18, 2);
            b.Property(x => x.Notes).HasMaxLength(800);
            b.Property(x => x.SubmittedBy).HasMaxLength(180);
            b.Property(x => x.FinalizedBy).HasMaxLength(180);
            b.Property(x => x.StatusRemarks).HasMaxLength(1000);
            b.HasIndex(x => x.DocumentNumber).IsUnique();
            b.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.PayrollPeriod).WithMany().HasForeignKey(x => x.PayrollPeriodId).OnDelete(DeleteBehavior.Restrict);
            b.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<HrisPayrollSlip>(b =>
        {
            b.ToTable("TRX_Payroll");
            b.HasKey(x => x.Id);
            b.Property(x => x.PayslipNo).HasMaxLength(80).IsRequired();
            b.Property(x => x.TaxStatus).HasMaxLength(20).IsRequired();
            b.Property(x => x.TerCategory).HasMaxLength(10).IsRequired();
            b.Property(x => x.TerRatePercent).HasPrecision(6, 2);
            b.Property(x => x.BasicSalary).HasPrecision(18, 2);
            b.Property(x => x.TotalAllowances).HasPrecision(18, 2);
            b.Property(x => x.OvertimePay).HasPrecision(18, 2);
            b.Property(x => x.Reimbursements).HasPrecision(18, 2);
            b.Property(x => x.TaxableGross).HasPrecision(18, 2);
            b.Property(x => x.BpjsKesehatanEmployee).HasPrecision(18, 2);
            b.Property(x => x.BpjsJhtEmployee).HasPrecision(18, 2);
            b.Property(x => x.BpjsJpEmployee).HasPrecision(18, 2);
            b.Property(x => x.BpjsEmployerTotal).HasPrecision(18, 2);
            b.Property(x => x.Pph21Tax).HasPrecision(18, 2);
            b.Property(x => x.LoanDeduction).HasPrecision(18, 2);
            b.Property(x => x.TotalEarnings).HasPrecision(18, 2);
            b.Property(x => x.TotalDeductions).HasPrecision(18, 2);
            b.Property(x => x.NetTakeHomePay).HasPrecision(18, 2);
            b.Property(x => x.BankName).HasMaxLength(120);
            b.Property(x => x.BankAccountNo).HasMaxLength(60);
            b.HasIndex(x => x.PayslipNo).IsUnique();
            b.HasOne(x => x.PayrollRun).WithMany(r => r.Slips).HasForeignKey(x => x.PayrollRunId).OnDelete(DeleteBehavior.Cascade);
            b.HasOne(x => x.Employee).WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
            b.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<HrisPayrollDetail>(b =>
        {
            b.ToTable("TRX_PayrollDetail");
            b.HasKey(x => x.Id);
            b.Property(x => x.ComponentCode).HasMaxLength(40).IsRequired();
            b.Property(x => x.ComponentName).HasMaxLength(160).IsRequired();
            b.Property(x => x.ComponentType).HasMaxLength(40).IsRequired();
            b.Property(x => x.Amount).HasPrecision(18, 2);
            b.Property(x => x.CalculationNote).HasMaxLength(300);
            b.HasOne(x => x.PayrollSlip).WithMany(s => s.Details).HasForeignKey(x => x.PayrollSlipId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<HrisEmployeeLoan>(b =>
        {
            b.ToTable("TRX_EmployeeLoan");
            b.HasKey(x => x.Id);
            b.Property(x => x.DocumentNumber).HasMaxLength(80).IsRequired();
            b.Property(x => x.LoanType).HasMaxLength(40).IsRequired();
            b.Property(x => x.PrincipalAmount).HasPrecision(18, 2);
            b.Property(x => x.MonthlyInstallment).HasPrecision(18, 2);
            b.Property(x => x.RemainingBalance).HasPrecision(18, 2);
            b.Property(x => x.Reason).HasMaxLength(800).IsRequired();
            b.Property(x => x.SubmittedBy).HasMaxLength(180);
            b.Property(x => x.FinalizedBy).HasMaxLength(180);
            b.Property(x => x.StatusRemarks).HasMaxLength(1000);
            b.HasIndex(x => x.DocumentNumber).IsUnique();
            b.HasOne(x => x.Employee).WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
            b.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<HrisLoanInstallment>(b =>
        {
            b.ToTable("TRX_LoanInstallment");
            b.HasKey(x => x.Id);
            b.Property(x => x.AmountPaid).HasPrecision(18, 2);
            b.Property(x => x.BalanceAfter).HasPrecision(18, 2);
            b.HasOne(x => x.EmployeeLoan).WithMany().HasForeignKey(x => x.EmployeeLoanId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<HrisExpenseCategory>(b =>
        {
            b.ToTable("MST_ExpenseCategory");
            b.HasKey(x => x.Id);
            b.Property(x => x.Code).HasMaxLength(40).IsRequired();
            b.Property(x => x.Name).HasMaxLength(150).IsRequired();
            b.Property(x => x.MaxLimitPerClaim).HasPrecision(18, 2);
            b.HasIndex(x => x.Code).IsUnique();
            b.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<HrisExpenseClaim>(b =>
        {
            b.ToTable("TRX_ExpenseClaim");
            b.HasKey(x => x.Id);
            b.Property(x => x.DocumentNumber).HasMaxLength(80).IsRequired();
            b.Property(x => x.Title).HasMaxLength(200).IsRequired();
            b.Property(x => x.Destination).HasMaxLength(150);
            b.Property(x => x.Amount).HasPrecision(18, 2);
            b.Property(x => x.Currency).HasMaxLength(10).IsRequired();
            b.Property(x => x.ReceiptUrl).HasMaxLength(500);
            b.Property(x => x.Notes).HasMaxLength(800);
            b.Property(x => x.SubmittedBy).HasMaxLength(180);
            b.Property(x => x.FinalizedBy).HasMaxLength(180);
            b.Property(x => x.StatusRemarks).HasMaxLength(1000);
            b.HasIndex(x => x.DocumentNumber).IsUnique();
            b.HasOne(x => x.Employee).WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.ExpenseCategory).WithMany().HasForeignKey(x => x.ExpenseCategoryId).OnDelete(DeleteBehavior.Restrict);
            b.HasQueryFilter(x => !x.IsDeleted);
        });
    }
}
