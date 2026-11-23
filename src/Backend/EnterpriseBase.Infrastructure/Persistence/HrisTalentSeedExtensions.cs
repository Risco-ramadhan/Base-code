using EnterpriseBase.Domain.Constants;
using EnterpriseBase.Domain.Entities;
using EnterpriseBase.Domain.Entities.Hris;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace EnterpriseBase.Infrastructure.Persistence;

internal static class HrisTalentSeedExtensions
{
    public static async Task SeedHrisPhase4TalentAsync(
        this AppDbContext db,
        Dictionary<string, AppRole> roles,
        ILogger logger,
        CancellationToken ct = default)
    {
        // 1. Seed TALENT & GROWTH Navigation Menus idempotently
        var existingMenuCodes = (await db.Menus.IgnoreQueryFilters().Select(m => m.Code).ToListAsync(ct))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var phase4Menus = new List<AppMenu>
        {
            new()
            {
                Id = Guid.NewGuid(), Code = "HR_RECRUITMENT", Title = "Recruitment & ATS",
                SectionTitle = "TALENT & GROWTH", Icon = "mdi-account-search-outline", RoutePath = "/hris/recruitment",
                PermissionCode = Permissions.Hris.RecruitmentView, RequiredModule = ClientModules.HrisTalent,
                BadgeText = "ATS", BadgeColor = "info", SortOrder = 25, IsVisible = true, IsSystemMenu = true,
                RequiresApproval = true
            },
            new()
            {
                Id = Guid.NewGuid(), Code = "HR_PERFORMANCE", Title = "Performance & KPI",
                SectionTitle = "TALENT & GROWTH", Icon = "mdi-chart-bell-curve-cumulative", RoutePath = "/hris/performance",
                PermissionCode = Permissions.Hris.PerformanceView, RequiredModule = ClientModules.HrisTalent,
                BadgeText = "2-STEP", BadgeColor = "primary", SortOrder = 26, IsVisible = true, IsSystemMenu = true,
                RequiresApproval = true
            },
            new()
            {
                Id = Guid.NewGuid(), Code = "HR_TRAINING", Title = "Training & LMS",
                SectionTitle = "TALENT & GROWTH", Icon = "mdi-school-outline", RoutePath = "/hris/training",
                PermissionCode = Permissions.Hris.TrainingView, RequiredModule = ClientModules.HrisTalent,
                BadgeText = "LMS", BadgeColor = "success", SortOrder = 27, IsVisible = true, IsSystemMenu = true,
                RequiresApproval = true
            },
            new()
            {
                Id = Guid.NewGuid(), Code = "HR_DOCUMENTS", Title = "Document Vault",
                SectionTitle = "TALENT & GROWTH", Icon = "mdi-file-cabinet", RoutePath = "/hris/documents",
                PermissionCode = Permissions.Hris.DocumentsView, RequiredModule = ClientModules.HrisTalent,
                BadgeText = "VAULT", BadgeColor = "warning", SortOrder = 28, IsVisible = true, IsSystemMenu = true
            }
        };

        var newMenus = phase4Menus.Where(m => !existingMenuCodes.Contains(m.Code)).ToList();
        if (newMenus.Count > 0)
        {
            db.Menus.AddRange(newMenus);
            await db.SaveChangesAsync(ct);

            foreach (var m in newMenus)
            {
                if (roles.TryGetValue("SUPER_ADMIN", out var sa))
                    db.RoleMenus.Add(new RoleMenu { RoleId = sa.Id, MenuId = m.Id });
                if (roles.TryGetValue("ADMIN", out var adm))
                    db.RoleMenus.Add(new RoleMenu { RoleId = adm.Id, MenuId = m.Id });
                if (roles.TryGetValue("STAFF", out var stf) && m.Code is "HR_PERFORMANCE" or "HR_TRAINING" or "HR_DOCUMENTS")
                    db.RoleMenus.Add(new RoleMenu { RoleId = stf.Id, MenuId = m.Id });
            }

            var allPerms = await db.Permissions.ToListAsync(ct);
            if (roles.TryGetValue("ADMIN", out var adminRole))
            {
                var existing = (await db.RolePermissions.Where(rp => rp.RoleId == adminRole.Id).Select(rp => rp.PermissionId).ToListAsync(ct)).ToHashSet();
                foreach (var p in allPerms.Where(p => p.RequiredModule == ClientModules.HrisTalent && !existing.Contains(p.Id)))
                    db.RolePermissions.Add(new RolePermission { RoleId = adminRole.Id, PermissionId = p.Id });
            }

            if (roles.TryGetValue("STAFF", out var staffRole))
            {
                var existing = (await db.RolePermissions.Where(rp => rp.RoleId == staffRole.Id).Select(rp => rp.PermissionId).ToListAsync(ct)).ToHashSet();
                var staffCodes = new HashSet<string>
                {
                    Permissions.Hris.PerformanceView,
                    Permissions.Hris.TrainingView, Permissions.Hris.TrainingManage, Permissions.Hris.TrainingSubmit,
                    Permissions.Hris.DocumentsView
                };
                foreach (var p in allPerms.Where(p => staffCodes.Contains(p.Code) && !existing.Contains(p.Id)))
                    db.RolePermissions.Add(new RolePermission { RoleId = staffRole.Id, PermissionId = p.Id });
            }

            await db.SaveChangesAsync(ct);
        }

        // 2. Seed Approval Steps for HR_RECRUITMENT (1-step), HR_PERFORMANCE (2-step), HR_TRAINING (1-step)
        var menusByCode = await db.Menus.Where(m => m.Code == "HR_RECRUITMENT" || m.Code == "HR_PERFORMANCE" || m.Code == "HR_TRAINING")
            .ToDictionaryAsync(m => m.Code, ct);

        if (menusByCode.TryGetValue("HR_RECRUITMENT", out var recMenu) && !await db.MenuApprovalSteps.AnyAsync(s => s.MenuId == recMenu.Id, ct))
        {
            db.MenuApprovalSteps.Add(new MenuApprovalStep
            {
                Id = Guid.NewGuid(), MenuId = recMenu.Id, StepOrder = 1,
                StepName = "HR & Hiring Budget Approval", ApproverRoleId = roles["ADMIN"].Id, IsMandatory = true
            });
        }

        if (menusByCode.TryGetValue("HR_PERFORMANCE", out var perfMenu) && !await db.MenuApprovalSteps.AnyAsync(s => s.MenuId == perfMenu.Id, ct))
        {
            db.MenuApprovalSteps.AddRange(
                new MenuApprovalStep
                {
                    Id = Guid.NewGuid(), MenuId = perfMenu.Id, StepOrder = 1,
                    StepName = "HR Calibration Review", ApproverRoleId = roles["ADMIN"].Id, IsMandatory = true
                },
                new MenuApprovalStep
                {
                    Id = Guid.NewGuid(), MenuId = perfMenu.Id, StepOrder = 2,
                    StepName = "Executive Final Sign-Off", ApproverRoleId = roles["SUPER_ADMIN"].Id, IsMandatory = true
                });
        }

        if (menusByCode.TryGetValue("HR_TRAINING", out var trnMenu) && !await db.MenuApprovalSteps.AnyAsync(s => s.MenuId == trnMenu.Id, ct))
        {
            db.MenuApprovalSteps.Add(new MenuApprovalStep
            {
                Id = Guid.NewGuid(), MenuId = trnMenu.Id, StepOrder = 1,
                StepName = "L&D Manager Approval", ApproverRoleId = roles["ADMIN"].Id, IsMandatory = true
            });
        }
        await db.SaveChangesAsync(ct);

        if (await db.HrisRecruitmentStages.AnyAsync(ct))
            return;

        // 3. Seed Recruitment Pipeline Stages
        var stageApplied = new HrisRecruitmentStage { Id = Guid.NewGuid(), Code = "APPLIED", Name = "Applied", SortOrder = 1, Color = "secondary" };
        var stageScreening = new HrisRecruitmentStage { Id = Guid.NewGuid(), Code = "SCREENING", Name = "HR Screening", SortOrder = 2, Color = "info" };
        var stageInterview = new HrisRecruitmentStage { Id = Guid.NewGuid(), Code = "INTERVIEW", Name = "User Interview", SortOrder = 3, Color = "warning" };
        var stageOffering = new HrisRecruitmentStage { Id = Guid.NewGuid(), Code = "OFFERING", Name = "Offering", SortOrder = 4, Color = "primary" };
        var stageHired = new HrisRecruitmentStage { Id = Guid.NewGuid(), Code = "HIRED", Name = "Hired", SortOrder = 5, Color = "success", IsFinalHired = true };
        var stageRejected = new HrisRecruitmentStage { Id = Guid.NewGuid(), Code = "REJECTED", Name = "Rejected", SortOrder = 6, Color = "error", IsFinalRejected = true };
        db.HrisRecruitmentStages.AddRange(stageApplied, stageScreening, stageInterview, stageOffering, stageHired, stageRejected);

        // 4. Seed KPI Templates, Training Courses, Document Types
        var kpi1 = new HrisKpiTemplate { Id = Guid.NewGuid(), Code = "KPI-DELIVERY", Name = "On-Time Project & Sprint Delivery", Category = "Operational", DefaultWeightPercent = 40m, MeasurementUnit = "%" };
        var kpi2 = new HrisKpiTemplate { Id = Guid.NewGuid(), Code = "KPI-QUALITY", Name = "Code / Output Quality & Zero Critical Bugs", Category = "Customer", DefaultWeightPercent = 35m, MeasurementUnit = "Score" };
        var kpi3 = new HrisKpiTemplate { Id = Guid.NewGuid(), Code = "KPI-GROWTH", Name = "Skill Upskilling & Knowledge Sharing", Category = "Learning", DefaultWeightPercent = 25m, MeasurementUnit = "Hours" };
        db.HrisKpiTemplates.AddRange(kpi1, kpi2, kpi3);

        var course1 = new HrisTrainingCourse
        {
            Id = Guid.NewGuid(), Code = "TRN-DOTNET10", Title = "Enterprise .NET 10 & Clean Architecture Mastery",
            Category = "Technical", Provider = "Materio Tech Academy", DurationHours = 16m, CostPerParticipant = 3_500_000m,
            IsMandatory = false, Description = "Deep dive into .NET 10, EF Core performance, and CQRS design patterns."
        };
        var course2 = new HrisTrainingCourse
        {
            Id = Guid.NewGuid(), Code = "TRN-PPH21TER", Title = "Indonesia Payroll & PPh 21 TER (PP 58/2023) Compliance",
            Category = "Compliance", Provider = "KPMG Tax Institute", DurationHours = 8m, CostPerParticipant = 2_250_000m,
            IsMandatory = true, Description = "Hands-on statutory compliance for HR & Finance teams."
        };
        db.HrisTrainingCourses.AddRange(course1, course2);

        var docContract = new HrisDocumentType { Id = Guid.NewGuid(), Code = "PKWT", Name = "Employment Contract (PKWT/PKWTT)", Category = "Legal", RequiresExpiry = true };
        var docKtp = new HrisDocumentType { Id = Guid.NewGuid(), Code = "KTP", Name = "National ID Card (KTP)", Category = "Identity", RequiresExpiry = false };
        var docCert = new HrisDocumentType { Id = Guid.NewGuid(), Code = "CERT", Name = "Professional Certification", Category = "Certification", RequiresExpiry = true };
        var docDegree = new HrisDocumentType { Id = Guid.NewGuid(), Code = "DEGREE", Name = "University Degree (Ijazah)", Category = "Education", RequiresExpiry = false };
        db.HrisDocumentTypes.AddRange(docContract, docKtp, docCert, docDegree);

        await db.SaveChangesAsync(ct);

        // 5. Seed Company-scoped Sample Data (Vacancy + Applicants, Cycle + Appraisal, Training Session + Enrollment, Documents)
        var companies = await db.HrisCompanies.ToListAsync(ct);
        var hq = companies.FirstOrDefault(c => c.Code == "MTR-HQ") ?? companies.FirstOrDefault();
        var tech = companies.FirstOrDefault(c => c.Code == "MTR-TECH") ?? hq;
        if (hq is null || tech is null) return;

        var deptTech = await db.HrisDepartments
            .FirstOrDefaultAsync(d => d.Division.BusinessUnit.LegalEntity.CompanyId == tech.Id, ct)
            ?? await db.HrisDepartments.FirstAsync(ct);
        var posTech = await db.HrisPositions.FirstOrDefaultAsync(p => p.CompanyId == tech.Id, ct) ?? await db.HrisPositions.FirstAsync(ct);
        var employees = await db.HrisEmployees.ToListAsync(ct);
        var nadia = employees.FirstOrDefault(e => e.EmployeeNo == "HQ-2023-002") ?? employees.First();
        var budi = employees.FirstOrDefault(e => e.EmployeeNo == "HQ-2024-003") ?? nadia;
        var ayu = employees.FirstOrDefault(e => e.EmployeeNo == "TECH-2025-004") ?? budi;

        // Approved Open Job Vacancy + 2 Candidates
        var vacancy = new HrisJobVacancy
        {
            Id = Guid.NewGuid(),
            DocumentNumber = "VAC-202611-0001",
            CompanyId = tech.Id,
            DepartmentId = deptTech.Id,
            PositionId = posTech.Id,
            Title = "Senior Full-Stack Engineer (.NET 10 + Vue 3)",
            HeadcountNeeded = 2,
            HiredCount = 0,
            SalaryRangeMin = 18_000_000m,
            SalaryRangeMax = 28_000_000m,
            EmploymentType = "Permanent",
            TargetHireDate = DateTime.UtcNow.Date.AddDays(30),
            Description = "Lead multi-client ERP & HRIS platform modules.",
            VacancyStatus = "Open",
            ApprovalStatus = ApprovalStatus.Approved,
            CurrentStepOrder = 1,
            TotalSteps = 1,
            FinalizedAt = DateTime.UtcNow.AddDays(-5),
            FinalizedBy = "Nadia Kusuma",
            StatusRemarks = "Approved Q4 Engineering expansion budget."
        };
        db.HrisJobVacancies.Add(vacancy);

        db.HrisApplicants.AddRange(
            new HrisApplicant
            {
                Id = Guid.NewGuid(), JobVacancyId = vacancy.Id, CurrentStageId = stageOffering.Id,
                ApplicantNo = "APP-202611-0001", FullName = "Dimas Pratama", Email = "dimas.pratama@example.id",
                PhoneNumber = "+62 813-8800-1122", Source = "LinkedIn", ExpectedSalary = 24_000_000m,
                OfferedSalary = 23_500_000m, RatingScore = 5,
                Notes = "Strong .NET 10 & Vuetify 3 portfolio; ready to convert to Employee.",
                AppliedAt = DateTime.UtcNow.AddDays(-4)
            },
            new HrisApplicant
            {
                Id = Guid.NewGuid(), JobVacancyId = vacancy.Id, CurrentStageId = stageInterview.Id,
                ApplicantNo = "APP-202611-0002", FullName = "Siti Rahmawati", Email = "siti.rahma@example.id",
                PhoneNumber = "+62 812-7700-3344", Source = "Referral", ExpectedSalary = 21_000_000m,
                RatingScore = 4, Notes = "Passed technical coding test; scheduled for CTO panel.",
                AppliedAt = DateTime.UtcNow.AddDays(-2)
            });

        // Appraisal Cycles + Sample Approved Appraisal with 3 KPIs
        var cycleHq = new HrisAppraisalCycle
        {
            Id = Guid.NewGuid(), CompanyId = hq.Id, Code = "2026-H2", Name = "FY 2026 Second Half Review",
            Year = 2026, StartDate = new DateTime(2026, 7, 1), EndDate = new DateTime(2026, 12, 31), IsActive = true
        };
        var cycleTech = new HrisAppraisalCycle
        {
            Id = Guid.NewGuid(), CompanyId = tech.Id, Code = "2026-H2", Name = "FY 2026 Tech Performance Review",
            Year = 2026, StartDate = new DateTime(2026, 7, 1), EndDate = new DateTime(2026, 12, 31), IsActive = true
        };
        db.HrisAppraisalCycles.AddRange(cycleHq, cycleTech);

        var appraisal = new HrisPerformanceAppraisal
        {
            Id = Guid.NewGuid(),
            DocumentNumber = "APR-2026-H2-0001",
            CompanyId = ayu.CompanyId,
            AppraisalCycleId = cycleTech.Id,
            EmployeeId = ayu.Id,
            ReviewerName = "Risco Ramadhan",
            TotalScore = 88.75m,
            FinalRating = "B - Exceeds Expectations",
            EmployeeSelfComment = "Delivered HRIS Phase 1–3 APIs on schedule with 0 production regressions.",
            ManagerSummary = "Consistently exceeds technical and collaboration benchmarks.",
            ApprovalStatus = ApprovalStatus.Approved,
            CurrentStepOrder = 2,
            TotalSteps = 2,
            FinalizedAt = DateTime.UtcNow.AddDays(-1),
            FinalizedBy = "Super Administrator",
            KpiResults =
            [
                new HrisPerformanceKpiResult
                {
                    Id = Guid.NewGuid(), KpiTemplateId = kpi1.Id, KpiName = kpi1.Name, Category = kpi1.Category,
                    WeightPercent = 40m, TargetValue = "95% on-time", ActualValue = "98% on-time", Score = 92m, WeightedScore = 36.80m
                },
                new HrisPerformanceKpiResult
                {
                    Id = Guid.NewGuid(), KpiTemplateId = kpi2.Id, KpiName = kpi2.Name, Category = kpi2.Category,
                    WeightPercent = 35m, TargetValue = "0 Sev-1 bugs", ActualValue = "0 Sev-1 bugs", Score = 88m, WeightedScore = 30.80m
                },
                new HrisPerformanceKpiResult
                {
                    Id = Guid.NewGuid(), KpiTemplateId = kpi3.Id, KpiName = kpi3.Name, Category = kpi3.Category,
                    WeightPercent = 25m, TargetValue = "16 hours", ActualValue = "20 hours", Score = 84.60m, WeightedScore = 21.15m
                }
            ]
        };
        db.HrisPerformanceAppraisals.Add(appraisal);

        // Training Session + Sample Approved Enrollment
        var session1 = new HrisTrainingSession
        {
            Id = Guid.NewGuid(), CompanyId = tech.Id, CourseId = course1.Id,
            SessionCode = "SES-202611-001", TrainerName = "Risco Ramadhan", LocationOrUrl = "Materio Tech Auditorium / Zoom",
            StartDate = DateTime.UtcNow.Date.AddDays(5), EndDate = DateTime.UtcNow.Date.AddDays(6),
            MaxParticipants = 20, Status = "Scheduled"
        };
        var session2 = new HrisTrainingSession
        {
            Id = Guid.NewGuid(), CompanyId = hq.Id, CourseId = course2.Id,
            SessionCode = "SES-202611-002", TrainerName = "Dr. Hendra Wijaya, BKP", LocationOrUrl = "Jakarta HQ Boardroom A",
            StartDate = DateTime.UtcNow.Date.AddDays(10), EndDate = DateTime.UtcNow.Date.AddDays(10),
            MaxParticipants = 15, Status = "Scheduled"
        };
        db.HrisTrainingSessions.AddRange(session1, session2);

        db.HrisTrainingEnrollments.Add(new HrisTrainingEnrollment
        {
            Id = Guid.NewGuid(),
            DocumentNumber = "TRN-202611-0001",
            CompanyId = ayu.CompanyId,
            TrainingSessionId = session1.Id,
            EmployeeId = ayu.Id,
            EstimatedCost = course1.CostPerParticipant,
            AttendanceStatus = "Enrolled",
            Notes = "Approved technical upskilling for FY2026 Q4.",
            ApprovalStatus = ApprovalStatus.Approved,
            CurrentStepOrder = 1,
            TotalSteps = 1,
            FinalizedAt = DateTime.UtcNow.AddDays(-2),
            FinalizedBy = "Nadia Kusuma"
        });

        // Employee Vault Documents (including 1 Expiring Soon in 25 days to highlight alert!)
        db.HrisEmployeeDocuments.AddRange(
            new HrisEmployeeDocument
            {
                Id = Guid.NewGuid(), CompanyId = budi.CompanyId, EmployeeId = budi.Id, DocumentTypeId = docContract.Id,
                DocumentNo = "PKWT-2025-HQ-003", Title = "PKWT Renewal Contract — Budi Santoso",
                FileName = "PKWT_Budi_Santoso_2025.pdf", IssueDate = DateTime.UtcNow.Date.AddDays(-340),
                ExpiryDate = DateTime.UtcNow.Date.AddDays(25), IsVerified = true,
                Notes = "Contract renewal due within 30 days."
            },
            new HrisEmployeeDocument
            {
                Id = Guid.NewGuid(), CompanyId = nadia.CompanyId, EmployeeId = nadia.Id, DocumentTypeId = docKtp.Id,
                DocumentNo = "3174055208920002", Title = "e-KTP — Nadia Kusuma",
                FileName = "KTP_Nadia_Kusuma.pdf", IssueDate = new DateTime(2019, 5, 10),
                ExpiryDate = null, IsVerified = true, Notes = "Verified during onboarding."
            },
            new HrisEmployeeDocument
            {
                Id = Guid.NewGuid(), CompanyId = ayu.CompanyId, EmployeeId = ayu.Id, DocumentTypeId = docCert.Id,
                DocumentNo = "AZ-204-2024-8821", Title = "Microsoft Certified: Azure Developer Associate",
                FileName = "Azure_AZ204_Ayu.pdf", IssueDate = DateTime.UtcNow.Date.AddDays(-200),
                ExpiryDate = DateTime.UtcNow.Date.AddDays(165), IsVerified = true
            });

        await db.SaveChangesAsync(ct);
        logger.LogInformation("Seeded HRIS Phase 4 Talent data: Recruitment Pipeline & Candidates, Appraisal Cycles & KPIs, Training LMS & Document Vault.");
    }
}
