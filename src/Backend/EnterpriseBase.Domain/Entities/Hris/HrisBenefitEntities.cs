using EnterpriseBase.Domain.Common;

namespace EnterpriseBase.Domain.Entities.Hris;

// =========================================================================
// 8. EMPLOYEE BENEFITS MANAGEMENT (MenuCode: HR_BENEFITS)
// =========================================================================
public class HrisBenefitPlan : AuditableEntity<Guid>
{
    public string Code { get; set; } = string.Empty; // MED-PRIV, DENTAL-OPT, WELLNESS
    public string Name { get; set; } = string.Empty;
    public string BenefitType { get; set; } = "HealthInsurance"; // HealthInsurance, OpticalDental, Wellness, LifeInsurance, Allowance
    public string Provider { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;

    public ICollection<HrisBenefitCoverage> Coverages { get; set; } = [];
}

public class HrisBenefitCoverage : AuditableEntity<Guid>
{
    public Guid BenefitPlanId { get; set; }
    public HrisBenefitPlan BenefitPlan { get; set; } = null!;

    public string Code { get; set; } = string.Empty; // VIP-FAM, STD-EMP
    public string Name { get; set; } = string.Empty;
    public decimal AnnualLimitAmount { get; set; }
    public decimal MonthlyEmployerCost { get; set; }
    public decimal MonthlyEmployeeShare { get; set; }
    public string? Description { get; set; }
}

public class HrisBenefitEnrollment : ApprovableEntity<Guid>
{
    public Guid CompanyId { get; set; }
    public HrisCompany Company { get; set; } = null!;

    public Guid EmployeeId { get; set; }
    public HrisEmployee Employee { get; set; } = null!;

    public Guid BenefitCoverageId { get; set; }
    public HrisBenefitCoverage BenefitCoverage { get; set; } = null!;

    public DateTime EffectiveFrom { get; set; }
    public DateTime? EffectiveTo { get; set; }
    public int DependentCount { get; set; }
    public decimal MonthlyEmployerCost { get; set; }
    public decimal MonthlyEmployeeShare { get; set; }
    public string? PolicyNumber { get; set; }
    public string? Notes { get; set; }
}
