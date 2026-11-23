using EnterpriseBase.Domain.Entities.Hris;

namespace EnterpriseBase.Infrastructure.Services;

public sealed record PayrollCalculationInput(
    HrisEmployee Employee,
    HrisEmployeeCompensation Compensation,
    HrisBpjsConfig Bpjs,
    string TaxStatus,
    int OvertimeMinutes,
    decimal ApprovedReimbursements,
    decimal ActiveLoanInstallment,
    string? BankName,
    string? BankAccountNo);

/// <summary>
/// Indonesia Payroll Calculator compliant with:
/// - PP 58/2023 & PMK 168/2023 (PPh 21 TER Categories A, B, C)
/// - BPJS Kesehatan (4% Employer / 1% Employee, Cap Rp 12.000.000)
/// - BPJS Ketenagakerjaan (JKK 0.24%, JKM 0.30%, JHT 3.7%/2%, JP 2%/1% Cap Rp 10.547.400)
/// - Overtime Pay (PP 35/2021 hourly base = Fixed Wage / 173)
/// </summary>
public static class IndonesiaPayrollCalculator
{
    public static string ResolveTerCategory(string? taxStatus)
    {
        var normalized = (taxStatus ?? "TK/0").Trim().ToUpperInvariant();
        return normalized switch
        {
            "TK/0" or "TK/1" or "K/0" => "A",
            "TK/2" or "TK/3" or "K/1" or "K/2" => "B",
            "K/3" => "C",
            _ => "A"
        };
    }

    /// <summary>
    /// Official PP 58/2023 Monthly TER Tax Rate (decimal ratio, e.g. 0.05 = 5%).
    /// </summary>
    public static decimal LookupTerRate(string category, decimal taxableGrossMonthly)
    {
        if (taxableGrossMonthly <= 0) return 0m;

        (decimal UpperLimit, decimal Rate)[] brackets = category.ToUpperInvariant() switch
        {
            "B" =>
            [
                (6_200_000m, 0.0000m), (6_500_000m, 0.0025m), (6_850_000m, 0.0050m), (7_300_000m, 0.0075m),
                (9_200_000m, 0.0100m), (10_750_000m, 0.0150m), (11_250_000m, 0.0200m), (11_600_000m, 0.0250m),
                (12_600_000m, 0.0300m), (13_600_000m, 0.0400m), (14_950_000m, 0.0500m), (16_400_000m, 0.0600m),
                (18_450_000m, 0.0700m), (21_850_000m, 0.0800m), (26_000_000m, 0.0900m), (27_700_000m, 0.1000m),
                (29_350_000m, 0.1100m), (31_450_000m, 0.1200m), (33_950_000m, 0.1300m), (37_100_000m, 0.1400m),
                (41_100_000m, 0.1500m), (45_800_000m, 0.1600m), (49_500_000m, 0.1700m), (53_800_000m, 0.1800m),
                (58_500_000m, 0.1900m), (64_000_000m, 0.2000m), (71_000_000m, 0.2100m), (80_000_000m, 0.2200m),
                (93_000_000m, 0.2300m), (109_000_000m, 0.2400m), (129_000_000m, 0.2500m), (163_000_000m, 0.2600m),
                (211_000_000m, 0.2700m), (374_000_000m, 0.2800m), (459_000_000m, 0.2900m), (555_000_000m, 0.3000m),
                (704_000_000m, 0.3100m), (957_000_000m, 0.3200m), (1_405_000_000m, 0.3300m), (decimal.MaxValue, 0.3400m)
            ],
            "C" =>
            [
                (6_600_000m, 0.0000m), (6_950_000m, 0.0025m), (7_350_000m, 0.0050m), (7_800_000m, 0.0075m),
                (8_850_000m, 0.0100m), (9_800_000m, 0.0125m), (10_950_000m, 0.0150m), (11_200_000m, 0.0175m),
                (12_050_000m, 0.0200m), (12_950_000m, 0.0300m), (14_150_000m, 0.0400m), (15_550_000m, 0.0500m),
                (17_050_000m, 0.0600m), (19_500_000m, 0.0700m), (22_700_000m, 0.0800m), (26_600_000m, 0.0900m),
                (28_100_000m, 0.1000m), (30_100_000m, 0.1100m), (32_600_000m, 0.1200m), (35_400_000m, 0.1300m),
                (38_900_000m, 0.1400m), (43_000_000m, 0.1500m), (47_400_000m, 0.1600m), (51_200_000m, 0.1700m),
                (55_800_000m, 0.1800m), (60_400_000m, 0.1900m), (66_700_000m, 0.2000m), (74_500_000m, 0.2100m),
                (83_200_000m, 0.2200m), (95_600_000m, 0.2300m), (110_000_000m, 0.2400m), (134_000_000m, 0.2500m),
                (169_000_000m, 0.2600m), (221_000_000m, 0.2700m), (390_000_000m, 0.2800m), (463_000_000m, 0.2900m),
                (561_000_000m, 0.3000m), (709_000_000m, 0.3100m), (965_000_000m, 0.3200m), (1_419_000_000m, 0.3300m),
                (decimal.MaxValue, 0.3400m)
            ],
            _ => // Category A
            [
                (5_400_000m, 0.0000m), (5_650_000m, 0.0025m), (5_950_000m, 0.0050m), (6_300_000m, 0.0075m),
                (6_750_000m, 0.0100m), (7_500_000m, 0.0125m), (8_550_000m, 0.0150m), (9_650_000m, 0.0175m),
                (10_050_000m, 0.0200m), (10_350_000m, 0.0225m), (10_700_000m, 0.0250m), (11_050_000m, 0.0300m),
                (11_600_000m, 0.0350m), (12_500_000m, 0.0400m), (13_750_000m, 0.0500m), (15_100_000m, 0.0600m),
                (16_950_000m, 0.0700m), (19_750_000m, 0.0800m), (24_150_000m, 0.0900m), (26_450_000m, 0.1000m),
                (28_000_000m, 0.1100m), (30_050_000m, 0.1200m), (32_400_000m, 0.1300m), (35_400_000m, 0.1400m),
                (39_100_000m, 0.1500m), (43_850_000m, 0.1600m), (47_800_000m, 0.1700m), (51_400_000m, 0.1800m),
                (56_300_000m, 0.1900m), (62_200_000m, 0.2000m), (68_600_000m, 0.2100m), (77_500_000m, 0.2200m),
                (89_000_000m, 0.2300m), (103_000_000m, 0.2400m), (125_000_000m, 0.2500m), (157_000_000m, 0.2600m),
                (206_000_000m, 0.2700m), (337_000_000m, 0.2800m), (454_000_000m, 0.2900m), (550_000_000m, 0.3000m),
                (695_000_000m, 0.3100m), (910_000_000m, 0.3200m), (1_400_000_000m, 0.3300m), (decimal.MaxValue, 0.3400m)
            ]
        };

        foreach (var (limit, rate) in brackets)
        {
            if (taxableGrossMonthly <= limit) return rate;
        }
        return 0.34m;
    }

    public static HrisPayrollSlip CalculateSlip(Guid payrollRunId, string periodCode, PayrollCalculationInput input)
    {
        var comp = input.Compensation;
        var bpjs = input.Bpjs;

        var fixedAllowances = comp.PositionAllowance + comp.TransportAllowance + comp.MealAllowance;
        var fixedWage = comp.BasicSalary + fixedAllowances;

        // Overtime pay (PP 35/2021 hourly base = Fixed Wage / 173, weighted multiplier 1.75x)
        var overtimeHours = Math.Round(input.OvertimeMinutes / 60m, 2);
        var overtimePay = overtimeHours > 0
            ? Math.Round((fixedWage / 173m) * overtimeHours * 1.75m, 0)
            : 0m;

        // BPJS Base (capped where regulated)
        var kesBase = Math.Min(fixedWage, bpjs.KesehatanWageCap);
        var jpBase = Math.Min(fixedWage, bpjs.JpWageCap);

        // Employer BPJS Contributions (Kesehatan 4%, JKK 0.24%, JKM 0.30% are taxable income components for PPh 21 TER)
        var bpjsKesEmployer = Math.Round(kesBase * bpjs.KesehatanEmployerRate, 0);
        var bpjsJkkEmployer = Math.Round(fixedWage * bpjs.JkkEmployerRate, 0);
        var bpjsJkmEmployer = Math.Round(fixedWage * bpjs.JkmEmployerRate, 0);
        var bpjsJhtEmployer = Math.Round(fixedWage * bpjs.JhtEmployerRate, 0);
        var bpjsJpEmployer = Math.Round(jpBase * bpjs.JpEmployerRate, 0);
        var bpjsEmployerTotal = bpjsKesEmployer + bpjsJkkEmployer + bpjsJkmEmployer + bpjsJhtEmployer + bpjsJpEmployer;

        // Employee BPJS Deductions
        var bpjsKesEmp = Math.Round(kesBase * bpjs.KesehatanEmployeeRate, 0);
        var bpjsJhtEmp = Math.Round(fixedWage * bpjs.JhtEmployeeRate, 0);
        var bpjsJpEmp = Math.Round(jpBase * bpjs.JpEmployeeRate, 0);

        // PPh 21 TER Taxable Bruto = Basic + Allowances + Overtime + Taxable Employer BPJS (Kes + JKK + JKM)
        var taxableGross = comp.BasicSalary + fixedAllowances + overtimePay + bpjsKesEmployer + bpjsJkkEmployer + bpjsJkmEmployer;
        var terCategory = ResolveTerCategory(input.TaxStatus);
        var terRate = LookupTerRate(terCategory, taxableGross);
        var pph21 = Math.Round(taxableGross * terRate, 0);

        var totalEarnings = comp.BasicSalary + fixedAllowances + overtimePay + input.ApprovedReimbursements;
        var totalDeductions = bpjsKesEmp + bpjsJhtEmp + bpjsJpEmp + pph21 + input.ActiveLoanInstallment;
        var netTakeHomePay = Math.Max(0m, totalEarnings - totalDeductions);

        var slip = new HrisPayrollSlip
        {
            Id = Guid.NewGuid(),
            PayrollRunId = payrollRunId,
            EmployeeId = input.Employee.Id,
            PayslipNo = $"SLIP-{periodCode}-{input.Employee.EmployeeNo}",
            TaxStatus = input.TaxStatus,
            TerCategory = terCategory,
            TerRatePercent = Math.Round(terRate * 100m, 2),
            BasicSalary = comp.BasicSalary,
            TotalAllowances = fixedAllowances,
            OvertimePay = overtimePay,
            Reimbursements = input.ApprovedReimbursements,
            TaxableGross = taxableGross,
            BpjsKesehatanEmployee = bpjsKesEmp,
            BpjsJhtEmployee = bpjsJhtEmp,
            BpjsJpEmployee = bpjsJpEmp,
            BpjsEmployerTotal = bpjsEmployerTotal,
            Pph21Tax = pph21,
            LoanDeduction = input.ActiveLoanInstallment,
            TotalEarnings = totalEarnings,
            TotalDeductions = totalDeductions,
            NetTakeHomePay = netTakeHomePay,
            BankName = input.BankName,
            BankAccountNo = input.BankAccountNo
        };

        void AddLine(string code, string name, string type, bool taxable, decimal amount, string? note = null)
        {
            if (amount <= 0) return;
            slip.Details.Add(new HrisPayrollDetail
            {
                Id = Guid.NewGuid(),
                PayrollSlipId = slip.Id,
                ComponentCode = code,
                ComponentName = name,
                ComponentType = type,
                IsTaxable = taxable,
                Amount = amount,
                CalculationNote = note
            });
        }

        // Earnings
        AddLine("BASIC", "Basic Salary (Gaji Pokok)", "Earning", true, comp.BasicSalary);
        AddLine("ALW-POS", "Position Allowance (Tunjangan Jabatan)", "Earning", true, comp.PositionAllowance);
        AddLine("ALW-TRN", "Transport Allowance (Tunjangan Transport)", "Earning", true, comp.TransportAllowance);
        AddLine("ALW-MEAL", "Meal Allowance (Tunjangan Makan)", "Earning", true, comp.MealAllowance);
        AddLine("OT-PAY", "Overtime Pay (Upah Lembur)", "Earning", true, overtimePay, $"{overtimeHours:0.##}h × 1.75 × (FixedWage/173)");
        AddLine("REIMB", "Expense Reimbursements (Non-Taxable)", "Reimbursement", false, input.ApprovedReimbursements, "Approved expense claims");

        // Employee Deductions
        AddLine("BPJS-KES-EMP", "BPJS Kesehatan (Employee 1%)", "Deduction", false, bpjsKesEmp, $"1% × min(FixedWage, {bpjs.KesehatanWageCap:N0})");
        AddLine("BPJS-JHT-EMP", "BPJS TK JHT (Employee 2%)", "Deduction", false, bpjsJhtEmp, "2% × FixedWage");
        AddLine("BPJS-JP-EMP", "BPJS TK JP (Employee 1%)", "Deduction", false, bpjsJpEmp, $"1% × min(FixedWage, {bpjs.JpWageCap:N0})");
        AddLine("PPH21-TER", $"PPh 21 TER (Cat {terCategory} • {slip.TerRatePercent:0.##}%)", "Deduction", false, pph21, $"PTKP {input.TaxStatus} on Bruto Rp {taxableGross:N0}");
        AddLine("LOAN-DED", "Employee Loan Installment", "Deduction", false, input.ActiveLoanInstallment, "Active approved loan deduction");

        // Employer Contributions (Informational / Accounting Journal)
        AddLine("BPJS-KES-CO", "BPJS Kesehatan (Company 4%)", "EmployerContribution", true, bpjsKesEmployer, "Included in PPh 21 Bruto");
        AddLine("BPJS-JKK-CO", "BPJS TK JKK (Company 0.24%)", "EmployerContribution", true, bpjsJkkEmployer, "Included in PPh 21 Bruto");
        AddLine("BPJS-JKM-CO", "BPJS TK JKM (Company 0.30%)", "EmployerContribution", true, bpjsJkmEmployer, "Included in PPh 21 Bruto");
        AddLine("BPJS-JHT-CO", "BPJS TK JHT (Company 3.7%)", "EmployerContribution", false, bpjsJhtEmployer);
        AddLine("BPJS-JP-CO", "BPJS TK JP (Company 2%)", "EmployerContribution", false, bpjsJpEmployer);

        return slip;
    }
}
