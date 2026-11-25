using EnterpriseBase.Domain.Constants;
using EnterpriseBase.Domain.Entities;
using EnterpriseBase.Domain.Entities.Hris;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace EnterpriseBase.Infrastructure.Persistence;

internal static class HrisSeedExtensions
{
    public static async Task SeedHrisPhase1Async(
        this AppDbContext db,
        Dictionary<string, AppRole> roles,
        ILogger logger,
        CancellationToken ct = default)
    {
        // 1. Seed HRIS Phase 1 Navigation Menus idempotently
        var existingMenuCodes = (await db.Menus.IgnoreQueryFilters().Select(m => m.Code).ToListAsync(ct))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var hrisMenus = new List<AppMenu>
        {
            new()
            {
                Id = Guid.NewGuid(), Code = "HR_ORGANIZATION", Title = "Organization",
                SectionTitle = "HRIS CORE", Icon = "mdi-domain", RoutePath = "/hris/organization",
                PermissionCode = Permissions.Hris.OrgView, RequiredModule = ClientModules.HrisCore,
                BadgeText = "MULTI-PT", BadgeColor = "info", SortOrder = 11, IsVisible = true, IsSystemMenu = true
            },
            new()
            {
                Id = Guid.NewGuid(), Code = "HR_JOBS", Title = "Jobs & Positions",
                SectionTitle = "HRIS CORE", Icon = "mdi-briefcase-outline", RoutePath = "/hris/jobs",
                PermissionCode = Permissions.Hris.JobView, RequiredModule = ClientModules.HrisCore,
                SortOrder = 12, IsVisible = true, IsSystemMenu = true
            },
            new()
            {
                Id = Guid.NewGuid(), Code = "HR_EMPLOYEES", Title = "Employees",
                SectionTitle = "HRIS CORE", Icon = "mdi-badge-account-horizontal-outline", RoutePath = "/hris/employees",
                PermissionCode = Permissions.Hris.EmployeesView, RequiredModule = ClientModules.HrisCore,
                BadgeText = "360°", BadgeColor = "primary", SortOrder = 13, IsVisible = true, IsSystemMenu = true
            },
            new()
            {
                Id = Guid.NewGuid(), Code = "HR_MOVEMENTS", Title = "Career Movements",
                SectionTitle = "HRIS CORE", Icon = "mdi-account-arrow-up-outline", RoutePath = "/hris/movements",
                PermissionCode = Permissions.Hris.MovementsView, RequiredModule = ClientModules.HrisCore,
                BadgeText = "2-STEP", BadgeColor = "success", SortOrder = 14, IsVisible = true, IsSystemMenu = true,
                RequiresApproval = true
            },
            new()
            {
                Id = Guid.NewGuid(), Code = "HR_POSITION_HIERARCHY", Title = "Position Hierarchy",
                SectionTitle = "HRIS CORE", Icon = "mdi-sitemap-outline", RoutePath = "/hris/position-hierarchy",
                PermissionCode = Permissions.Hris.JobView, RequiredModule = ClientModules.HrisCore,
                BadgeText = "CHART", BadgeColor = "info", SortOrder = 15, IsVisible = true, IsSystemMenu = true
            }
        };

        var newMenus = hrisMenus.Where(m => !existingMenuCodes.Contains(m.Code)).ToList();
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
                if (roles.TryGetValue("STAFF", out var stf) && m.Code is "HR_EMPLOYEES" or "HR_MOVEMENTS")
                    db.RoleMenus.Add(new RoleMenu { RoleId = stf.Id, MenuId = m.Id });
            }

            // Grant HRIS permissions to Admin & Staff appropriately
            var allPerms = await db.Permissions.ToListAsync(ct);
            if (roles.TryGetValue("ADMIN", out var adminRole))
            {
                var existing = await db.RolePermissions.Where(rp => rp.RoleId == adminRole.Id).Select(rp => rp.PermissionId).ToListAsync(ct);
                var existingSet = existing.ToHashSet();
                foreach (var p in allPerms.Where(p => p.Code.StartsWith("Hris.") && !existingSet.Contains(p.Id)))
                    db.RolePermissions.Add(new RolePermission { RoleId = adminRole.Id, PermissionId = p.Id });
            }

            if (roles.TryGetValue("STAFF", out var staffRole))
            {
                var existing = await db.RolePermissions.Where(rp => rp.RoleId == staffRole.Id).Select(rp => rp.PermissionId).ToListAsync(ct);
                var existingSet = existing.ToHashSet();
                var staffHrisCodes = new HashSet<string> { Permissions.Hris.EmployeesView, Permissions.Hris.MovementsView, Permissions.Hris.MovementsCreate, Permissions.Hris.MovementsSubmit };
                foreach (var p in allPerms.Where(p => staffHrisCodes.Contains(p.Code) && !existingSet.Contains(p.Id)))
                    db.RolePermissions.Add(new RolePermission { RoleId = staffRole.Id, PermissionId = p.Id });
            }

            await db.SaveChangesAsync(ct);
        }

        // 2. Seed 2-Step Approval Rule on HR_MOVEMENTS
        var movementMenu = await db.Menus.FirstOrDefaultAsync(m => m.Code == "HR_MOVEMENTS", ct);
        if (movementMenu is not null && !await db.MenuApprovalSteps.AnyAsync(s => s.MenuId == movementMenu.Id, ct))
        {
            movementMenu.RequiresApproval = true;
            db.MenuApprovalSteps.AddRange(
                new MenuApprovalStep
                {
                    Id = Guid.NewGuid(), MenuId = movementMenu.Id, StepOrder = 1,
                    StepName = "HR & Admin Review", ApproverRoleId = roles["ADMIN"].Id, IsMandatory = true
                },
                new MenuApprovalStep
                {
                    Id = Guid.NewGuid(), MenuId = movementMenu.Id, StepOrder = 2,
                    StepName = "Director / Executive Approval", ApproverRoleId = roles["SUPER_ADMIN"].Id, IsMandatory = true
                });
            await db.SaveChangesAsync(ct);
        }

        // 2B. Idempotent backfill for MST_PositionHierarchy from existing ParentPositionId links
        if (!await db.HrisPositionHierarchies.IgnoreQueryFilters().AnyAsync(ct))
        {
            var linkedPositions = await db.HrisPositions.Where(p => p.ParentPositionId != null).ToListAsync(ct);
            if (linkedPositions.Count > 0)
            {
                foreach (var lp in linkedPositions)
                {
                    db.HrisPositionHierarchies.Add(new HrisPositionHierarchy
                    {
                        Id = Guid.NewGuid(),
                        PositionId = lp.Id,
                        ParentPositionId = lp.ParentPositionId!.Value,
                        StartDate = new DateTime(2025, 1, 1),
                        IsActive = true
                    });
                }
                await db.SaveChangesAsync(ct);
            }
        }

        // 3. Seed Reference Data (Indonesian standard)
        if (await db.HrisCountries.IgnoreQueryFilters().AnyAsync(ct))
            return;

        var idCountry = new HrisCountry { Id = Guid.NewGuid(), Code = "ID", Name = "Indonesia" };
        var sgCountry = new HrisCountry { Id = Guid.NewGuid(), Code = "SG", Name = "Singapore" };
        db.HrisCountries.AddRange(idCountry, sgCountry);

        var provDki = new HrisProvince { Id = Guid.NewGuid(), CountryId = idCountry.Id, Code = "ID-JK", Name = "DKI Jakarta" };
        var provJabar = new HrisProvince { Id = Guid.NewGuid(), CountryId = idCountry.Id, Code = "ID-JB", Name = "Jawa Barat" };
        var provBanten = new HrisProvince { Id = Guid.NewGuid(), CountryId = idCountry.Id, Code = "ID-BT", Name = "Banten" };
        db.HrisProvinces.AddRange(provDki, provJabar, provBanten);

        var cityJaksel = new HrisCity { Id = Guid.NewGuid(), ProvinceId = provDki.Id, Code = "JKS", Name = "Jakarta Selatan" };
        var cityJakpus = new HrisCity { Id = Guid.NewGuid(), ProvinceId = provDki.Id, Code = "JKP", Name = "Jakarta Pusat" };
        var cityBandung = new HrisCity { Id = Guid.NewGuid(), ProvinceId = provJabar.Id, Code = "BDG", Name = "Bandung" };
        var cityTangerang = new HrisCity { Id = Guid.NewGuid(), ProvinceId = provBanten.Id, Code = "TNG", Name = "Tangerang Selatan" };
        db.HrisCities.AddRange(cityJaksel, cityJakpus, cityBandung, cityTangerang);

        db.HrisCurrencies.AddRange(
            new HrisCurrency { Id = Guid.NewGuid(), Code = "IDR", Name = "Indonesian Rupiah", Symbol = "Rp" },
            new HrisCurrency { Id = Guid.NewGuid(), Code = "USD", Name = "US Dollar", Symbol = "$" },
            new HrisCurrency { Id = Guid.NewGuid(), Code = "SGD", Name = "Singapore Dollar", Symbol = "S$" });

        db.HrisLanguages.AddRange(
            new HrisLanguage { Id = Guid.NewGuid(), Code = "id-ID", Name = "Bahasa Indonesia" },
            new HrisLanguage { Id = Guid.NewGuid(), Code = "en-US", Name = "English" });

        db.HrisTimezones.AddRange(
            new HrisTimezone { Id = Guid.NewGuid(), Code = "Asia/Jakarta", Name = "WIB (Western Indonesian Time)", Offset = "+07:00" },
            new HrisTimezone { Id = Guid.NewGuid(), Code = "Asia/Makassar", Name = "WITA (Central Indonesian Time)", Offset = "+08:00" },
            new HrisTimezone { Id = Guid.NewGuid(), Code = "Asia/Jayapura", Name = "WIT (Eastern Indonesian Time)", Offset = "+09:00" });

        var relIslam = new HrisReligion { Id = Guid.NewGuid(), Code = "ISLAM", Name = "Islam" };
        var relKristen = new HrisReligion { Id = Guid.NewGuid(), Code = "KRISTEN", Name = "Kristen Protestan" };
        var relKatolik = new HrisReligion { Id = Guid.NewGuid(), Code = "KATOLIK", Name = "Katolik" };
        var relHindu = new HrisReligion { Id = Guid.NewGuid(), Code = "HINDU", Name = "Hindu" };
        var relBuddha = new HrisReligion { Id = Guid.NewGuid(), Code = "BUDDHA", Name = "Buddha" };
        var relKonghucu = new HrisReligion { Id = Guid.NewGuid(), Code = "KONGHUCU", Name = "Konghucu" };
        db.HrisReligions.AddRange(relIslam, relKristen, relKatolik, relHindu, relBuddha, relKonghucu);

        var marSingle = new HrisMaritalStatus { Id = Guid.NewGuid(), Code = "SINGLE", Name = "Single / Belum Kawin" };
        var marMarried = new HrisMaritalStatus { Id = Guid.NewGuid(), Code = "MARRIED", Name = "Married / Kawin" };
        var marDivorced = new HrisMaritalStatus { Id = Guid.NewGuid(), Code = "DIVORCED", Name = "Divorced / Cerai Hidup" };
        var marWidowed = new HrisMaritalStatus { Id = Guid.NewGuid(), Code = "WIDOWED", Name = "Widowed / Cerai Mati" };
        db.HrisMaritalStatuses.AddRange(marSingle, marMarried, marDivorced, marWidowed);

        var addrKtp = new HrisAddressType { Id = Guid.NewGuid(), Code = "KTP", Name = "KTP / Permanent Address" };
        var addrDom = new HrisAddressType { Id = Guid.NewGuid(), Code = "DOMICILE", Name = "Current Domicile" };
        db.HrisAddressTypes.AddRange(addrKtp, addrDom);

        var empPermanent = new HrisEmploymentType { Id = Guid.NewGuid(), Code = "PKWTT", Name = "Permanent (PKWTT)", Description = "Perjanjian Kerja Waktu Tidak Tertentu" };
        var empContract = new HrisEmploymentType { Id = Guid.NewGuid(), Code = "PKWT", Name = "Contract (PKWT)", Description = "Perjanjian Kerja Waktu Tertentu" };
        var empProbation = new HrisEmploymentType { Id = Guid.NewGuid(), Code = "PROBATION", Name = "Probation", Description = "Masa Percobaan 3 Bulan" };
        var empIntern = new HrisEmploymentType { Id = Guid.NewGuid(), Code = "INTERN", Name = "Internship", Description = "Program Magang" };
        db.HrisEmploymentTypes.AddRange(empPermanent, empContract, empProbation, empIntern);

        var stActive = new HrisEmploymentStatus { Id = Guid.NewGuid(), Code = "ACTIVE", Name = "Active" };
        var stLeave = new HrisEmploymentStatus { Id = Guid.NewGuid(), Code = "ON_LEAVE", Name = "Long Leave" };
        var stResigned = new HrisEmploymentStatus { Id = Guid.NewGuid(), Code = "RESIGNED", Name = "Resigned" };
        var stTerminated = new HrisEmploymentStatus { Id = Guid.NewGuid(), Code = "TERMINATED", Name = "Terminated" };
        db.HrisEmploymentStatuses.AddRange(stActive, stLeave, stResigned, stTerminated);

        db.HrisResignReasons.AddRange(
            new HrisResignReason { Id = Guid.NewGuid(), Code = "CAREER", Name = "Better Career Opportunity" },
            new HrisResignReason { Id = Guid.NewGuid(), Code = "PERSONAL", Name = "Personal / Family Reason" },
            new HrisResignReason { Id = Guid.NewGuid(), Code = "CONTRACT_END", Name = "End of Contract (PKWT)" });

        // 4. Seed Multi-Company Organization Structure (2 Companies)
        var compHq = new HrisCompany
        {
            Id = Guid.NewGuid(), Code = "MTR-HQ", Name = "PT Materio Nusantara",
            TaxId = "01.234.567.8-011.000", Industry = "Holding & Enterprise Services",
            Address = "SCBD Tower Lt. 18, Jl. Jend. Sudirman Kav. 52-53, Jakarta Selatan",
            Phone = "+62 21 5550-1000", Email = "hr@materio-nusantara.co.id"
        };
        var compTech = new HrisCompany
        {
            Id = Guid.NewGuid(), Code = "MTR-TECH", Name = "PT Materio Teknologi Indonesia",
            TaxId = "02.987.654.3-012.000", Industry = "Software Engineering & Cloud SaaS",
            Address = "Dago Tech Park Blok B2, Bandung, Jawa Barat",
            Phone = "+62 22 4200-8899", Email = "people@materio-tech.co.id"
        };
        db.HrisCompanies.AddRange(compHq, compTech);

        var leHq = new HrisLegalEntity { Id = Guid.NewGuid(), CompanyId = compHq.Id, Code = "LE-MTR-HQ", Name = "PT Materio Nusantara (Holding)", TaxId = compHq.TaxId, CountryId = idCountry.Id };
        var leTech = new HrisLegalEntity { Id = Guid.NewGuid(), CompanyId = compTech.Id, Code = "LE-MTR-TECH", Name = "PT Materio Teknologi Indonesia (Subsidiary)", TaxId = compTech.TaxId, CountryId = idCountry.Id };
        db.HrisLegalEntities.AddRange(leHq, leTech);

        var buCorp = new HrisBusinessUnit { Id = Guid.NewGuid(), LegalEntityId = leHq.Id, Code = "BU-CORP", Name = "Corporate & Shared Services" };
        var buDigital = new HrisBusinessUnit { Id = Guid.NewGuid(), LegalEntityId = leTech.Id, Code = "BU-DIGI", Name = "Digital Product & Cloud" };
        db.HrisBusinessUnits.AddRange(buCorp, buDigital);

        var divPeople = new HrisDivision { Id = Guid.NewGuid(), BusinessUnitId = buCorp.Id, Code = "DIV-HC", Name = "Human Capital & Finance" };
        var divEng = new HrisDivision { Id = Guid.NewGuid(), BusinessUnitId = buDigital.Id, Code = "DIV-ENG", Name = "Technology & Engineering" };
        db.HrisDivisions.AddRange(divPeople, divEng);

        var ccHq = new HrisCostCenter { Id = Guid.NewGuid(), CompanyId = compHq.Id, Code = "CC-HQ-01", Name = "Corporate Operations HQ" };
        var ccTech = new HrisCostCenter { Id = Guid.NewGuid(), CompanyId = compTech.Id, Code = "CC-TECH-01", Name = "Product R&D Engineering" };
        db.HrisCostCenters.AddRange(ccHq, ccTech);

        var deptHr = new HrisDepartment { Id = Guid.NewGuid(), DivisionId = divPeople.Id, CostCenterId = ccHq.Id, Code = "DEPT-HR", Name = "Human Resources" };
        var deptFin = new HrisDepartment { Id = Guid.NewGuid(), DivisionId = divPeople.Id, CostCenterId = ccHq.Id, Code = "DEPT-FIN", Name = "Finance & Payroll" };
        var deptEng = new HrisDepartment { Id = Guid.NewGuid(), DivisionId = divEng.Id, CostCenterId = ccTech.Id, Code = "DEPT-ENG", Name = "Software Engineering" };
        var deptProd = new HrisDepartment { Id = Guid.NewGuid(), DivisionId = divEng.Id, CostCenterId = ccTech.Id, Code = "DEPT-PRD", Name = "Product Management" };
        db.HrisDepartments.AddRange(deptHr, deptFin, deptEng, deptProd);

        db.HrisSections.AddRange(
            new HrisSection { Id = Guid.NewGuid(), DepartmentId = deptHr.Id, Code = "SEC-HR-OPS", Name = "HR Operations & People Analytics" },
            new HrisSection { Id = Guid.NewGuid(), DepartmentId = deptEng.Id, Code = "SEC-ENG-PLAT", Name = "Core Platform & .NET Team" });

        var locScbd = new HrisWorkLocation { Id = Guid.NewGuid(), CompanyId = compHq.Id, Code = "LOC-JKT-HQ", Name = "Jakarta SCBD HQ", Address = compHq.Address, CityId = cityJaksel.Id, Latitude = -6.224800m, Longitude = 106.809100m, GeofenceRadiusMeters = 200 };
        var locBdg = new HrisWorkLocation { Id = Guid.NewGuid(), CompanyId = compTech.Id, Code = "LOC-BDG-HUB", Name = "Bandung Tech Hub", Address = compTech.Address, CityId = cityBandung.Id, Latitude = -6.885100m, Longitude = 107.613100m, GeofenceRadiusMeters = 200 };
        db.HrisWorkLocations.AddRange(locScbd, locBdg);

        // 5. Seed Job Families, Functions, Jobs, Grades, Grade Steps & Positions
        var famTech = new HrisJobFamily { Id = Guid.NewGuid(), Code = "JF-TECH", Name = "Technology & Engineering" };
        var famCorp = new HrisJobFamily { Id = Guid.NewGuid(), Code = "JF-CORP", Name = "Corporate & Human Capital" };
        db.HrisJobFamilies.AddRange(famTech, famCorp);

        var fnSwe = new HrisJobFunction { Id = Guid.NewGuid(), Code = "FN-SWE", Name = "Software Development" };
        var fnHr = new HrisJobFunction { Id = Guid.NewGuid(), Code = "FN-HR", Name = "People Operations" };
        db.HrisJobFunctions.AddRange(fnSwe, fnHr);

        var jobCto = new HrisJob { Id = Guid.NewGuid(), Code = "JOB-VP-TECH", Title = "VP of Engineering", JobFamilyId = famTech.Id, JobFunctionId = fnSwe.Id, Description = "Executive engineering leadership across subsidiaries." };
        var jobSe = new HrisJob { Id = Guid.NewGuid(), Code = "JOB-SR-SWE", Title = "Senior Software Engineer", JobFamilyId = famTech.Id, JobFunctionId = fnSwe.Id, Description = "Full-stack .NET 10 & Vue 3 platform engineering." };
        var jobHrm = new HrisJob { Id = Guid.NewGuid(), Code = "JOB-HR-MGR", Title = "HR Operations Manager", JobFamilyId = famCorp.Id, JobFunctionId = fnHr.Id, Description = "Leads employee lifecycle, compliance, and payroll." };
        var jobBa = new HrisJob { Id = Guid.NewGuid(), Code = "JOB-HR-ANA", Title = "HR & Business Analyst", JobFamilyId = famCorp.Id, JobFunctionId = fnHr.Id, Description = "HR analytics, reporting, and employee services." };
        db.HrisJobs.AddRange(jobCto, jobSe, jobHrm, jobBa);

        var g2 = new HrisGrade { Id = Guid.NewGuid(), Code = "G2", Name = "Officer / Analyst", Level = 2, Band = "Individual Contributor" };
        var g3 = new HrisGrade { Id = Guid.NewGuid(), Code = "G3", Name = "Senior Specialist", Level = 3, Band = "Senior IC" };
        var g4 = new HrisGrade { Id = Guid.NewGuid(), Code = "G4", Name = "Manager", Level = 4, Band = "Management" };
        var g5 = new HrisGrade { Id = Guid.NewGuid(), Code = "G5", Name = "VP / Director", Level = 5, Band = "Executive" };
        db.HrisGrades.AddRange(g2, g3, g4, g5);

        db.HrisGradeSteps.AddRange(
            new HrisGradeStep { Id = Guid.NewGuid(), GradeId = g2.Id, StepNo = 1, MinSalary = 8000000m, MidSalary = 10500000m, MaxSalary = 13000000m },
            new HrisGradeStep { Id = Guid.NewGuid(), GradeId = g3.Id, StepNo = 1, MinSalary = 14000000m, MidSalary = 18000000m, MaxSalary = 23000000m },
            new HrisGradeStep { Id = Guid.NewGuid(), GradeId = g4.Id, StepNo = 1, MinSalary = 24000000m, MidSalary = 30000000m, MaxSalary = 38000000m },
            new HrisGradeStep { Id = Guid.NewGuid(), GradeId = g5.Id, StepNo = 1, MinSalary = 45000000m, MidSalary = 60000000m, MaxSalary = 80000000m });

        var posVp = new HrisPosition { Id = Guid.NewGuid(), CompanyId = compTech.Id, DepartmentId = deptEng.Id, Code = "POS-TECH-001", Name = "VP of Engineering", JobId = jobCto.Id, GradeId = g5.Id, BudgetHeadcount = 1 };
        var posSrSwe = new HrisPosition { Id = Guid.NewGuid(), CompanyId = compTech.Id, DepartmentId = deptEng.Id, Code = "POS-TECH-002", Name = "Senior Software Engineer", JobId = jobSe.Id, GradeId = g3.Id, ParentPositionId = posVp.Id, BudgetHeadcount = 5 };
        var posHrMgr = new HrisPosition { Id = Guid.NewGuid(), CompanyId = compHq.Id, DepartmentId = deptHr.Id, Code = "POS-HQ-001", Name = "HR Operations Manager", JobId = jobHrm.Id, GradeId = g4.Id, BudgetHeadcount = 2 };
        var posHrAna = new HrisPosition { Id = Guid.NewGuid(), CompanyId = compHq.Id, DepartmentId = deptHr.Id, Code = "POS-HQ-002", Name = "HR & Business Analyst", JobId = jobBa.Id, GradeId = g2.Id, ParentPositionId = posHrMgr.Id, BudgetHeadcount = 4 };
        db.HrisPositions.AddRange(posVp, posSrSwe, posHrMgr, posHrAna);
        db.HrisPositionHierarchies.AddRange(
            new HrisPositionHierarchy { Id = Guid.NewGuid(), PositionId = posSrSwe.Id, ParentPositionId = posVp.Id, StartDate = new DateTime(2025, 1, 1), IsActive = true },
            new HrisPositionHierarchy { Id = Guid.NewGuid(), PositionId = posHrAna.Id, ParentPositionId = posHrMgr.Id, StartDate = new DateTime(2025, 1, 1), IsActive = true });

        // 6. Seed 4 Multi-Company Employees with full 360° profiles & ESS links
        var uSuper = await db.Users.FirstOrDefaultAsync(u => u.IsSystemUser, ct);
        var uAdmin = await db.Users.FirstOrDefaultAsync(u => u.Username == "ops.admin", ct);
        var uStaff = await db.Users.FirstOrDefaultAsync(u => u.Username == "budi.staff", ct);

        var emp1 = new HrisEmployee
        {
            Id = Guid.NewGuid(), CompanyId = compTech.Id, UserId = uSuper?.Id, EmployeeNo = "TECH-2023-001",
            FullName = "Risco Ramadhan", NickName = "Risco", Gender = "Male", DateOfBirth = new DateTime(1994, 5, 14),
            PlaceOfBirth = "Jakarta", NationalityId = idCountry.Id, ReligionId = relIslam.Id, MaritalStatusId = marMarried.Id,
            BloodType = "O", HireDate = new DateTime(2023, 1, 10)
        };
        var emp2 = new HrisEmployee
        {
            Id = Guid.NewGuid(), CompanyId = compHq.Id, UserId = uAdmin?.Id, EmployeeNo = "HQ-2023-002",
            FullName = "Nadia Kusuma", NickName = "Nadia", Gender = "Female", DateOfBirth = new DateTime(1992, 8, 22),
            PlaceOfBirth = "Bandung", NationalityId = idCountry.Id, ReligionId = relIslam.Id, MaritalStatusId = marMarried.Id,
            BloodType = "A", HireDate = new DateTime(2023, 3, 1)
        };
        var emp3 = new HrisEmployee
        {
            Id = Guid.NewGuid(), CompanyId = compHq.Id, UserId = uStaff?.Id, EmployeeNo = "HQ-2024-003",
            FullName = "Budi Santoso", NickName = "Budi", Gender = "Male", DateOfBirth = new DateTime(1997, 11, 5),
            PlaceOfBirth = "Surabaya", NationalityId = idCountry.Id, ReligionId = relKristen.Id, MaritalStatusId = marSingle.Id,
            BloodType = "B", HireDate = new DateTime(2024, 2, 15)
        };
        var emp4 = new HrisEmployee
        {
            Id = Guid.NewGuid(), CompanyId = compTech.Id, EmployeeNo = "TECH-2025-004",
            FullName = "Ayu Pratiwi", NickName = "Ayu", Gender = "Female", DateOfBirth = new DateTime(1998, 4, 19),
            PlaceOfBirth = "Yogyakarta", NationalityId = idCountry.Id, ReligionId = relIslam.Id, MaritalStatusId = marSingle.Id,
            BloodType = "AB", HireDate = new DateTime(2025, 1, 6)
        };
        db.HrisEmployees.AddRange(emp1, emp2, emp3, emp4);

        db.HrisPersonalDetails.AddRange(
            new HrisPersonalDetail { Id = Guid.NewGuid(), EmployeeId = emp1.Id, KtpNumber = "3174011405940001", Npwp = "89.123.456.7-011.000", BpjsKesehatanNo = "0001234567891", BpjsTkNo = "19023456789", TaxStatus = "K/1" },
            new HrisPersonalDetail { Id = Guid.NewGuid(), EmployeeId = emp2.Id, KtpNumber = "3273026208920002", Npwp = "78.234.567.8-012.000", BpjsKesehatanNo = "0001234567892", BpjsTkNo = "19023456790", TaxStatus = "K/2" },
            new HrisPersonalDetail { Id = Guid.NewGuid(), EmployeeId = emp3.Id, KtpNumber = "3578030511970003", Npwp = "67.345.678.9-013.000", BpjsKesehatanNo = "0001234567893", BpjsTkNo = "19023456791", TaxStatus = "TK/0" },
            new HrisPersonalDetail { Id = Guid.NewGuid(), EmployeeId = emp4.Id, KtpNumber = "3471045904980004", Npwp = "56.456.789.0-014.000", BpjsKesehatanNo = "0001234567894", BpjsTkNo = "19023456792", TaxStatus = "TK/0" });

        db.HrisEmployeeContacts.AddRange(
            new HrisEmployeeContact { Id = Guid.NewGuid(), EmployeeId = emp1.Id, EmailCompany = "risco@materio-tech.co.id", EmailPersonal = "risco.personal@mail.com", MobileNo = "+62 812-8800-0001", EmergencyContactName = "Putri Rahmawati", EmergencyRelation = "Spouse", EmergencyPhone = "+62 812-8800-0099", IsPrimary = true },
            new HrisEmployeeContact { Id = Guid.NewGuid(), EmployeeId = emp2.Id, EmailCompany = "nadia@materio-nusantara.co.id", MobileNo = "+62 812-8800-0002", EmergencyContactName = "Hendra Kusuma", EmergencyRelation = "Spouse", EmergencyPhone = "+62 812-8800-0088", IsPrimary = true },
            new HrisEmployeeContact { Id = Guid.NewGuid(), EmployeeId = emp3.Id, EmailCompany = "budi@materio-nusantara.co.id", MobileNo = "+62 812-8800-0003", EmergencyContactName = "Siti Santoso", EmergencyRelation = "Parent", EmergencyPhone = "+62 812-8800-0077", IsPrimary = true },
            new HrisEmployeeContact { Id = Guid.NewGuid(), EmployeeId = emp4.Id, EmailCompany = "ayu@materio-tech.co.id", MobileNo = "+62 812-8800-0004", IsPrimary = true });

        db.HrisEmployeeAddresses.AddRange(
            new HrisEmployeeAddress { Id = Guid.NewGuid(), EmployeeId = emp1.Id, AddressTypeId = addrDom.Id, AddressLine1 = "Jl. Kemang Raya No. 45", CityId = cityJaksel.Id, ProvinceId = provDki.Id, CountryId = idCountry.Id, PostalCode = "12730", IsPrimary = true },
            new HrisEmployeeAddress { Id = Guid.NewGuid(), EmployeeId = emp2.Id, AddressTypeId = addrDom.Id, AddressLine1 = "Jl. Senopati No. 18", CityId = cityJaksel.Id, ProvinceId = provDki.Id, CountryId = idCountry.Id, PostalCode = "12190", IsPrimary = true });

        db.HrisEmployeeDependents.AddRange(
            new HrisEmployeeDependent { Id = Guid.NewGuid(), EmployeeId = emp1.Id, FullName = "Putri Rahmawati", Relationship = "Spouse", Gender = "Female", DateOfBirth = new DateTime(1996, 3, 12), IsTaxDependent = true, IsBpjsCovered = true },
            new HrisEmployeeDependent { Id = Guid.NewGuid(), EmployeeId = emp2.Id, FullName = "Hendra Kusuma", Relationship = "Spouse", Gender = "Male", DateOfBirth = new DateTime(1991, 7, 10), IsTaxDependent = true, IsBpjsCovered = true },
            new HrisEmployeeDependent { Id = Guid.NewGuid(), EmployeeId = emp2.Id, FullName = "Raka Kusuma", Relationship = "Child", Gender = "Male", DateOfBirth = new DateTime(2020, 2, 14), IsTaxDependent = true, IsBpjsCovered = true });

        db.HrisEmployeeEducations.AddRange(
            new HrisEmployeeEducation { Id = Guid.NewGuid(), EmployeeId = emp1.Id, Degree = "S1", InstitutionName = "Institut Teknologi Bandung", Major = "Teknik Informatika", StartYear = 2012, GraduationYear = 2016, Gpa = 3.82m },
            new HrisEmployeeEducation { Id = Guid.NewGuid(), EmployeeId = emp2.Id, Degree = "S2", InstitutionName = "Universitas Indonesia", Major = "Human Resource Management", StartYear = 2016, GraduationYear = 2018, Gpa = 3.90m });

        db.HrisEmployeeExperiences.AddRange(
            new HrisEmployeeExperience { Id = Guid.NewGuid(), EmployeeId = emp1.Id, CompanyName = "Nusantara FinTech", JobTitle = "Principal Architect", StartDate = new DateTime(2019, 1, 1), EndDate = new DateTime(2022, 12, 31), Summary = "Led cloud-native .NET microservices & enterprise portals." });

        db.HrisEmployments.AddRange(
            new HrisEmployment { Id = Guid.NewGuid(), EmployeeId = emp1.Id, CompanyId = compTech.Id, EmploymentTypeId = empPermanent.Id, EmploymentStatusId = stActive.Id, DepartmentId = deptEng.Id, PositionId = posVp.Id, CostCenterId = ccTech.Id, WorkLocationId = locBdg.Id, JoinDate = emp1.HireDate, ConfirmationDate = emp1.HireDate.AddMonths(3), IsPrimary = true },
            new HrisEmployment { Id = Guid.NewGuid(), EmployeeId = emp2.Id, CompanyId = compHq.Id, EmploymentTypeId = empPermanent.Id, EmploymentStatusId = stActive.Id, DepartmentId = deptHr.Id, PositionId = posHrMgr.Id, CostCenterId = ccHq.Id, WorkLocationId = locScbd.Id, JoinDate = emp2.HireDate, ConfirmationDate = emp2.HireDate.AddMonths(3), IsPrimary = true },
            new HrisEmployment { Id = Guid.NewGuid(), EmployeeId = emp3.Id, CompanyId = compHq.Id, EmploymentTypeId = empContract.Id, EmploymentStatusId = stActive.Id, DepartmentId = deptHr.Id, PositionId = posHrAna.Id, CostCenterId = ccHq.Id, WorkLocationId = locScbd.Id, JoinDate = emp3.HireDate, ContractStartDate = emp3.HireDate, ContractEndDate = emp3.HireDate.AddYears(2), IsPrimary = true },
            new HrisEmployment { Id = Guid.NewGuid(), EmployeeId = emp4.Id, CompanyId = compTech.Id, EmploymentTypeId = empPermanent.Id, EmploymentStatusId = stActive.Id, DepartmentId = deptEng.Id, PositionId = posSrSwe.Id, CostCenterId = ccTech.Id, WorkLocationId = locBdg.Id, JoinDate = emp4.HireDate, IsPrimary = true });

        // 7. Seed Sample Career Movements (1 Draft + 1 Pending Cross-Company Promotion)
        var now = DateTime.UtcNow;
        var movDraft = new HrisEmployeeMovement
        {
            Id = Guid.NewGuid(), DocumentNumber = "MOV-202611-0001", EmployeeId = emp4.Id,
            MovementType = "ContractRenewal", EffectiveDate = now.Date.AddMonths(1),
            FromCompanyId = compTech.Id, ToCompanyId = compTech.Id,
            FromDepartmentId = deptEng.Id, ToDepartmentId = deptEng.Id,
            FromPositionId = posSrSwe.Id, ToPositionId = posSrSwe.Id,
            Reason = "Draft annual performance grade adjustment & renewal review.",
            ApprovalStatus = ApprovalStatus.Draft, CreatedAt = now.AddHours(-3)
        };

        var movPendingId = Guid.NewGuid();
        var movInstId = Guid.NewGuid();
        var movPending = new HrisEmployeeMovement
        {
            Id = movPendingId, DocumentNumber = "MOV-202611-0002", EmployeeId = emp3.Id,
            MovementType = "CompanyTransfer", EffectiveDate = now.Date.AddDays(15),
            FromCompanyId = compHq.Id, ToCompanyId = compTech.Id,
            FromDepartmentId = deptHr.Id, ToDepartmentId = deptEng.Id,
            FromPositionId = posHrAna.Id, ToPositionId = posSrSwe.Id,
            ToEmploymentTypeId = empPermanent.Id, ToWorkLocationId = locBdg.Id,
            Reason = "Transfer & Promotion from HQ Analyst to Subsidiary Senior Software Engineer.",
            ApprovalStatus = ApprovalStatus.Pending, CurrentStepOrder = 1, TotalSteps = 2,
            ApprovalInstanceId = movInstId, SubmittedAt = now.AddHours(-2), SubmittedBy = uAdmin?.FullName ?? "HR Admin",
            CreatedAt = now.AddHours(-2)
        };

        var movInstance = new ApprovalInstance
        {
            Id = movInstId, MenuCode = "HR_MOVEMENTS", MenuTitle = "Career Movements",
            EntityName = nameof(HrisEmployeeMovement), EntityId = movPendingId,
            DocumentNumber = movPending.DocumentNumber,
            DocumentTitle = $"CompanyTransfer: {emp3.FullName}",
            DocumentSummary = $"{emp3.FullName} ({emp3.EmployeeNo}) • PT Materio Nusantara → PT Materio Teknologi Indonesia",
            RoutePath = "/hris/movements", Status = ApprovalStatus.Pending,
            CurrentStepOrder = 1, TotalSteps = 2,
            RequestedByUserId = uAdmin?.Id ?? uSuper?.Id ?? Guid.NewGuid(),
            RequestedByName = uAdmin?.FullName ?? "Nadia Kusuma",
            RequestedAt = now.AddHours(-2),
            Steps =
            [
                new ApprovalInstanceStep
                {
                    Id = Guid.NewGuid(), ApprovalInstanceId = movInstId, StepOrder = 1,
                    StepName = "HR & Admin Review", ApproverRoleId = roles["ADMIN"].Id,
                    ApproverRoleCode = "ADMIN", ApproverRoleName = roles["ADMIN"].Name, StepStatus = ApprovalStatus.Pending
                },
                new ApprovalInstanceStep
                {
                    Id = Guid.NewGuid(), ApprovalInstanceId = movInstId, StepOrder = 2,
                    StepName = "Director / Executive Approval", ApproverRoleId = roles["SUPER_ADMIN"].Id,
                    ApproverRoleCode = "SUPER_ADMIN", ApproverRoleName = roles["SUPER_ADMIN"].Name, StepStatus = ApprovalStatus.Pending
                }
            ],
            ActionLogs =
            [
                new ApprovalActionLog
                {
                    Id = Guid.NewGuid(), ApprovalInstanceId = movInstId, StepOrder = 1, ActionType = "SUBMIT",
                    FromStatus = ApprovalStatus.Draft, ToStatus = ApprovalStatus.Pending,
                    ActorUserId = uAdmin?.Id, ActorName = uAdmin?.FullName ?? "Nadia Kusuma",
                    Comments = movPending.Reason, CreatedAt = now.AddHours(-2)
                }
            ]
        };

        db.HrisEmployeeMovements.AddRange(movDraft, movPending);
        db.ApprovalInstances.Add(movInstance);
        await db.SaveChangesAsync(ct);

        logger.LogInformation("Seeded HRIS Phase 1 Multi-Company data: 2 Companies, 4 Departments, 4 Positions, 4 Employees, and 2 Career Movements.");
    }
}
