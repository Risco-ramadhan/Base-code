using EnterpriseBase.Application.Common.CQRS;
using EnterpriseBase.Application.Features.Hris;
using EnterpriseBase.Domain.Entities.Hris;
using EnterpriseBase.Domain.Exceptions;
using EnterpriseBase.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EnterpriseBase.Infrastructure.Handlers;

public sealed class HrisOrgHandlers(AppDbContext dbContext) :
    IQueryHandler<GetHrisLookupsQuery, HrisLookupsDto>,
    IQueryHandler<GetOrganizationOverviewQuery, OrganizationOverviewDto>,
    ICommandHandler<CreateCompanyCommand, CompanyDto>,
    ICommandHandler<CreateLegalEntityCommand, LegalEntityDto>,
    ICommandHandler<CreateBusinessUnitCommand, OrgUnitDto>,
    ICommandHandler<CreateDivisionCommand, OrgUnitDto>,
    ICommandHandler<CreateDepartmentCommand, DepartmentDto>,
    ICommandHandler<CreateSectionCommand, OrgUnitDto>,
    ICommandHandler<CreateCostCenterCommand, CostCenterDto>,
    ICommandHandler<CreateWorkLocationCommand, WorkLocationDto>,
    IQueryHandler<GetJobPositionOverviewQuery, JobPositionOverviewDto>,
    ICommandHandler<CreateJobFamilyCommand, LookupItemDto>,
    ICommandHandler<CreateJobCommand, JobDto>,
    ICommandHandler<CreateGradeCommand, GradeDto>,
    ICommandHandler<CreateGradeStepCommand, GradeStepDto>,
    ICommandHandler<CreatePositionCommand, PositionDto>,
    IQueryHandler<GetPositionHierarchyQuery, PositionHierarchyOverviewDto>,
    ICommandHandler<UpdatePositionHierarchyParentCommand, PositionDto>
{
    public async Task<HrisLookupsDto> HandleAsync(GetHrisLookupsQuery query, CancellationToken ct = default)
    {
        return new HrisLookupsDto(
            await dbContext.HrisCountries.AsNoTracking().OrderBy(x => x.Name).Select(x => new LookupItemDto(x.Id, x.Code, x.Name, null, null)).ToListAsync(ct),
            await dbContext.HrisProvinces.AsNoTracking().OrderBy(x => x.Name).Select(x => new LookupItemDto(x.Id, x.Code, x.Name, x.CountryId, null)).ToListAsync(ct),
            await dbContext.HrisCities.AsNoTracking().OrderBy(x => x.Name).Select(x => new LookupItemDto(x.Id, x.Code, x.Name, x.ProvinceId, null)).ToListAsync(ct),
            await dbContext.HrisCurrencies.AsNoTracking().OrderBy(x => x.Code).Select(x => new LookupItemDto(x.Id, x.Code, x.Name, null, x.Symbol)).ToListAsync(ct),
            await dbContext.HrisReligions.AsNoTracking().OrderBy(x => x.Name).Select(x => new LookupItemDto(x.Id, x.Code, x.Name, null, null)).ToListAsync(ct),
            await dbContext.HrisMaritalStatuses.AsNoTracking().OrderBy(x => x.Code).Select(x => new LookupItemDto(x.Id, x.Code, x.Name, null, null)).ToListAsync(ct),
            await dbContext.HrisAddressTypes.AsNoTracking().OrderBy(x => x.Name).Select(x => new LookupItemDto(x.Id, x.Code, x.Name, null, null)).ToListAsync(ct),
            await dbContext.HrisEmploymentTypes.AsNoTracking().OrderBy(x => x.Name).Select(x => new LookupItemDto(x.Id, x.Code, x.Name, null, x.Description)).ToListAsync(ct),
            await dbContext.HrisEmploymentStatuses.AsNoTracking().OrderBy(x => x.Name).Select(x => new LookupItemDto(x.Id, x.Code, x.Name, null, null)).ToListAsync(ct),
            await dbContext.HrisResignReasons.AsNoTracking().OrderBy(x => x.Name).Select(x => new LookupItemDto(x.Id, x.Code, x.Name, null, x.Description)).ToListAsync(ct));
    }

    public async Task<OrganizationOverviewDto> HandleAsync(GetOrganizationOverviewQuery query, CancellationToken ct = default)
    {
        var companyId = query.CompanyId;

        var empCounts = await dbContext.HrisEmployees.AsNoTracking()
            .GroupBy(e => e.CompanyId)
            .Select(g => new { CompanyId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.CompanyId, x => x.Count, ct);

        var deptCounts = await dbContext.HrisEmployments.AsNoTracking()
            .Where(e => e.IsPrimary)
            .GroupBy(e => e.DepartmentId)
            .Select(g => new { DepartmentId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.DepartmentId, x => x.Count, ct);

        var companies = await dbContext.HrisCompanies.AsNoTracking()
            .Include(c => c.LegalEntities)
            .OrderBy(c => c.Code)
            .ToListAsync(ct);

        var companyDtos = companies.Select(c => new CompanyDto(
            c.Id, c.Code, c.Name, c.TaxId, c.Industry, c.Address, c.Phone, c.Email, c.IsActive,
            empCounts.GetValueOrDefault(c.Id), c.LegalEntities.Count)).ToList();

        var leQuery = dbContext.HrisLegalEntities.AsNoTracking().Include(x => x.Company).Include(x => x.Country).AsQueryable();
        if (companyId.HasValue) leQuery = leQuery.Where(x => x.CompanyId == companyId.Value);
        var legalEntities = await leQuery.OrderBy(x => x.Code)
            .Select(x => new LegalEntityDto(x.Id, x.CompanyId, x.Company.Name, x.Code, x.Name, x.TaxId, x.Country != null ? x.Country.Name : null, x.IsActive))
            .ToListAsync(ct);

        var buQuery = dbContext.HrisBusinessUnits.AsNoTracking().Include(x => x.LegalEntity).ThenInclude(l => l.Company).AsQueryable();
        if (companyId.HasValue) buQuery = buQuery.Where(x => x.LegalEntity.CompanyId == companyId.Value);
        var businessUnits = await buQuery.OrderBy(x => x.Code)
            .Select(x => new OrgUnitDto(x.Id, x.LegalEntityId, x.LegalEntity.Name, x.LegalEntity.CompanyId, x.LegalEntity.Company.Name, x.Code, x.Name, x.IsActive))
            .ToListAsync(ct);

        var divQuery = dbContext.HrisDivisions.AsNoTracking().Include(x => x.BusinessUnit).ThenInclude(bu => bu.LegalEntity).ThenInclude(l => l.Company).AsQueryable();
        if (companyId.HasValue) divQuery = divQuery.Where(x => x.BusinessUnit.LegalEntity.CompanyId == companyId.Value);
        var divisions = await divQuery.OrderBy(x => x.Code)
            .Select(x => new OrgUnitDto(x.Id, x.BusinessUnitId, x.BusinessUnit.Name, x.BusinessUnit.LegalEntity.CompanyId, x.BusinessUnit.LegalEntity.Company.Name, x.Code, x.Name, x.IsActive))
            .ToListAsync(ct);

        var deptQuery = dbContext.HrisDepartments.AsNoTracking()
            .Include(x => x.Division).ThenInclude(d => d.BusinessUnit).ThenInclude(bu => bu.LegalEntity).ThenInclude(l => l.Company)
            .Include(x => x.CostCenter)
            .AsQueryable();
        if (companyId.HasValue) deptQuery = deptQuery.Where(x => x.Division.BusinessUnit.LegalEntity.CompanyId == companyId.Value);
        var deptList = await deptQuery.OrderBy(x => x.Code).ToListAsync(ct);
        var departments = deptList.Select(x => new DepartmentDto(
            x.Id, x.DivisionId, x.Division.Name,
            x.Division.BusinessUnit.LegalEntity.CompanyId, x.Division.BusinessUnit.LegalEntity.Company.Name,
            x.CostCenterId, x.CostCenter?.Code, x.Code, x.Name, x.IsActive,
            deptCounts.GetValueOrDefault(x.Id))).ToList();

        var secQuery = dbContext.HrisSections.AsNoTracking()
            .Include(x => x.Department).ThenInclude(d => d.Division).ThenInclude(dv => dv.BusinessUnit).ThenInclude(bu => bu.LegalEntity).ThenInclude(l => l.Company)
            .AsQueryable();
        if (companyId.HasValue) secQuery = secQuery.Where(x => x.Department.Division.BusinessUnit.LegalEntity.CompanyId == companyId.Value);
        var sections = await secQuery.OrderBy(x => x.Code)
            .Select(x => new OrgUnitDto(x.Id, x.DepartmentId, x.Department.Name, x.Department.Division.BusinessUnit.LegalEntity.CompanyId, x.Department.Division.BusinessUnit.LegalEntity.Company.Name, x.Code, x.Name, x.IsActive))
            .ToListAsync(ct);

        var ccQuery = dbContext.HrisCostCenters.AsNoTracking().Include(x => x.Company).AsQueryable();
        if (companyId.HasValue) ccQuery = ccQuery.Where(x => x.CompanyId == companyId.Value);
        var costCenters = await ccQuery.OrderBy(x => x.Code)
            .Select(x => new CostCenterDto(x.Id, x.CompanyId, x.Company.Name, x.Code, x.Name, x.IsActive))
            .ToListAsync(ct);

        var locQuery = dbContext.HrisWorkLocations.AsNoTracking().Include(x => x.Company).Include(x => x.City).AsQueryable();
        if (companyId.HasValue) locQuery = locQuery.Where(x => x.CompanyId == companyId.Value);
        var workLocations = await locQuery.OrderBy(x => x.Code)
            .Select(x => new WorkLocationDto(x.Id, x.CompanyId, x.Company.Name, x.Code, x.Name, x.Address, x.City != null ? x.City.Name : null, x.Latitude, x.Longitude, x.GeofenceRadiusMeters, x.IsActive))
            .ToListAsync(ct);

        return new OrganizationOverviewDto(companyDtos, legalEntities, businessUnits, divisions, departments, sections, costCenters, workLocations);
    }

    public async Task<CompanyDto> HandleAsync(CreateCompanyCommand command, CancellationToken ct = default)
    {
        var code = command.Code.Trim().ToUpperInvariant();
        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(command.Name))
            throw new ValidationException("Company Code and Name are required.");
        if (await dbContext.HrisCompanies.IgnoreQueryFilters().AnyAsync(x => x.Code == code, ct))
            throw new ConflictException($"Company code '{code}' already exists.");

        var entity = new HrisCompany
        {
            Id = Guid.NewGuid(),
            Code = code,
            Name = command.Name.Trim(),
            TaxId = command.TaxId?.Trim(),
            Industry = command.Industry?.Trim(),
            Address = command.Address?.Trim(),
            Phone = command.Phone?.Trim(),
            Email = command.Email?.Trim()
        };
        dbContext.HrisCompanies.Add(entity);
        await dbContext.SaveChangesAsync(ct);
        return new CompanyDto(entity.Id, entity.Code, entity.Name, entity.TaxId, entity.Industry, entity.Address, entity.Phone, entity.Email, entity.IsActive, 0, 0);
    }

    public async Task<LegalEntityDto> HandleAsync(CreateLegalEntityCommand command, CancellationToken ct = default)
    {
        var code = command.Code.Trim().ToUpperInvariant();
        var company = await dbContext.HrisCompanies.FirstOrDefaultAsync(x => x.Id == command.CompanyId, ct)
            ?? throw new NotFoundException("Company not found.");
        if (await dbContext.HrisLegalEntities.IgnoreQueryFilters().AnyAsync(x => x.Code == code, ct))
            throw new ConflictException($"Legal Entity code '{code}' already exists.");

        var entity = new HrisLegalEntity { Id = Guid.NewGuid(), CompanyId = company.Id, Code = code, Name = command.Name.Trim(), TaxId = command.TaxId?.Trim(), CountryId = command.CountryId };
        dbContext.HrisLegalEntities.Add(entity);
        await dbContext.SaveChangesAsync(ct);
        return new LegalEntityDto(entity.Id, company.Id, company.Name, entity.Code, entity.Name, entity.TaxId, null, entity.IsActive);
    }

    public async Task<OrgUnitDto> HandleAsync(CreateBusinessUnitCommand command, CancellationToken ct = default)
    {
        var code = command.Code.Trim().ToUpperInvariant();
        var le = await dbContext.HrisLegalEntities.Include(x => x.Company).FirstOrDefaultAsync(x => x.Id == command.LegalEntityId, ct)
            ?? throw new NotFoundException("Legal Entity not found.");
        if (await dbContext.HrisBusinessUnits.IgnoreQueryFilters().AnyAsync(x => x.Code == code, ct))
            throw new ConflictException($"Business Unit code '{code}' already exists.");

        var entity = new HrisBusinessUnit { Id = Guid.NewGuid(), LegalEntityId = le.Id, Code = code, Name = command.Name.Trim() };
        dbContext.HrisBusinessUnits.Add(entity);
        await dbContext.SaveChangesAsync(ct);
        return new OrgUnitDto(entity.Id, le.Id, le.Name, le.CompanyId, le.Company.Name, entity.Code, entity.Name, entity.IsActive);
    }

    public async Task<OrgUnitDto> HandleAsync(CreateDivisionCommand command, CancellationToken ct = default)
    {
        var code = command.Code.Trim().ToUpperInvariant();
        var bu = await dbContext.HrisBusinessUnits.Include(x => x.LegalEntity).ThenInclude(l => l.Company).FirstOrDefaultAsync(x => x.Id == command.BusinessUnitId, ct)
            ?? throw new NotFoundException("Business Unit not found.");
        if (await dbContext.HrisDivisions.IgnoreQueryFilters().AnyAsync(x => x.Code == code, ct))
            throw new ConflictException($"Division code '{code}' already exists.");

        var entity = new HrisDivision { Id = Guid.NewGuid(), BusinessUnitId = bu.Id, Code = code, Name = command.Name.Trim() };
        dbContext.HrisDivisions.Add(entity);
        await dbContext.SaveChangesAsync(ct);
        return new OrgUnitDto(entity.Id, bu.Id, bu.Name, bu.LegalEntity.CompanyId, bu.LegalEntity.Company.Name, entity.Code, entity.Name, entity.IsActive);
    }

    public async Task<DepartmentDto> HandleAsync(CreateDepartmentCommand command, CancellationToken ct = default)
    {
        var code = command.Code.Trim().ToUpperInvariant();
        var div = await dbContext.HrisDivisions.Include(x => x.BusinessUnit).ThenInclude(b => b.LegalEntity).ThenInclude(l => l.Company).FirstOrDefaultAsync(x => x.Id == command.DivisionId, ct)
            ?? throw new NotFoundException("Division not found.");
        if (await dbContext.HrisDepartments.IgnoreQueryFilters().AnyAsync(x => x.Code == code, ct))
            throw new ConflictException($"Department code '{code}' already exists.");

        var entity = new HrisDepartment { Id = Guid.NewGuid(), DivisionId = div.Id, CostCenterId = command.CostCenterId, Code = code, Name = command.Name.Trim() };
        dbContext.HrisDepartments.Add(entity);
        await dbContext.SaveChangesAsync(ct);
        return new DepartmentDto(entity.Id, div.Id, div.Name, div.BusinessUnit.LegalEntity.CompanyId, div.BusinessUnit.LegalEntity.Company.Name, entity.CostCenterId, null, entity.Code, entity.Name, entity.IsActive, 0);
    }

    public async Task<OrgUnitDto> HandleAsync(CreateSectionCommand command, CancellationToken ct = default)
    {
        var code = command.Code.Trim().ToUpperInvariant();
        var dept = await dbContext.HrisDepartments.Include(x => x.Division).ThenInclude(d => d.BusinessUnit).ThenInclude(b => b.LegalEntity).ThenInclude(l => l.Company).FirstOrDefaultAsync(x => x.Id == command.DepartmentId, ct)
            ?? throw new NotFoundException("Department not found.");
        if (await dbContext.HrisSections.IgnoreQueryFilters().AnyAsync(x => x.Code == code, ct))
            throw new ConflictException($"Section code '{code}' already exists.");

        var entity = new HrisSection { Id = Guid.NewGuid(), DepartmentId = dept.Id, Code = code, Name = command.Name.Trim() };
        dbContext.HrisSections.Add(entity);
        await dbContext.SaveChangesAsync(ct);
        return new OrgUnitDto(entity.Id, dept.Id, dept.Name, dept.Division.BusinessUnit.LegalEntity.CompanyId, dept.Division.BusinessUnit.LegalEntity.Company.Name, entity.Code, entity.Name, entity.IsActive);
    }

    public async Task<CostCenterDto> HandleAsync(CreateCostCenterCommand command, CancellationToken ct = default)
    {
        var code = command.Code.Trim().ToUpperInvariant();
        var company = await dbContext.HrisCompanies.FirstOrDefaultAsync(x => x.Id == command.CompanyId, ct)
            ?? throw new NotFoundException("Company not found.");
        if (await dbContext.HrisCostCenters.IgnoreQueryFilters().AnyAsync(x => x.Code == code, ct))
            throw new ConflictException($"Cost Center code '{code}' already exists.");

        var entity = new HrisCostCenter { Id = Guid.NewGuid(), CompanyId = company.Id, Code = code, Name = command.Name.Trim() };
        dbContext.HrisCostCenters.Add(entity);
        await dbContext.SaveChangesAsync(ct);
        return new CostCenterDto(entity.Id, company.Id, company.Name, entity.Code, entity.Name, entity.IsActive);
    }

    public async Task<WorkLocationDto> HandleAsync(CreateWorkLocationCommand command, CancellationToken ct = default)
    {
        var code = command.Code.Trim().ToUpperInvariant();
        var company = await dbContext.HrisCompanies.FirstOrDefaultAsync(x => x.Id == command.CompanyId, ct)
            ?? throw new NotFoundException("Company not found.");
        if (await dbContext.HrisWorkLocations.IgnoreQueryFilters().AnyAsync(x => x.Code == code, ct))
            throw new ConflictException($"Work Location code '{code}' already exists.");

        var entity = new HrisWorkLocation
        {
            Id = Guid.NewGuid(),
            CompanyId = company.Id,
            Code = code,
            Name = command.Name.Trim(),
            Address = command.Address?.Trim(),
            CityId = command.CityId,
            Latitude = command.Latitude,
            Longitude = command.Longitude,
            GeofenceRadiusMeters = command.GeofenceRadiusMeters > 0 ? command.GeofenceRadiusMeters : 150
        };
        dbContext.HrisWorkLocations.Add(entity);
        await dbContext.SaveChangesAsync(ct);
        return new WorkLocationDto(entity.Id, company.Id, company.Name, entity.Code, entity.Name, entity.Address, null, entity.Latitude, entity.Longitude, entity.GeofenceRadiusMeters, entity.IsActive);
    }

    // =========================================================================
    // JOB, GRADE & POSITION
    // =========================================================================
    public async Task<JobPositionOverviewDto> HandleAsync(GetJobPositionOverviewQuery query, CancellationToken ct = default)
    {
        var families = await dbContext.HrisJobFamilies.AsNoTracking().OrderBy(x => x.Code)
            .Select(x => new LookupItemDto(x.Id, x.Code, x.Name, null, null)).ToListAsync(ct);
        var functions = await dbContext.HrisJobFunctions.AsNoTracking().OrderBy(x => x.Code)
            .Select(x => new LookupItemDto(x.Id, x.Code, x.Name, null, null)).ToListAsync(ct);

        var jobs = await dbContext.HrisJobs.AsNoTracking()
            .Include(x => x.JobFamily)
            .Include(x => x.JobFunction)
            .OrderBy(x => x.Code)
            .Select(x => new JobDto(x.Id, x.Code, x.Title, x.JobFamilyId, x.JobFamily != null ? x.JobFamily.Name : null, x.JobFunctionId, x.JobFunction != null ? x.JobFunction.Name : null, x.Description, x.IsActive))
            .ToListAsync(ct);

        var gradesRaw = await dbContext.HrisGrades.AsNoTracking().Include(g => g.Steps).OrderBy(g => g.Level).ToListAsync(ct);
        var grades = gradesRaw.Select(g => new GradeDto(
            g.Id, g.Code, g.Name, g.Level, g.Band, g.IsActive,
            g.Steps.OrderBy(s => s.StepNo).Select(s => new GradeStepDto(s.Id, s.GradeId, s.StepNo, s.MinSalary, s.MidSalary, s.MaxSalary)).ToList())).ToList();

        var filledCounts = await dbContext.HrisEmployments.AsNoTracking()
            .Where(e => e.IsPrimary)
            .GroupBy(e => e.PositionId)
            .Select(g => new { PositionId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.PositionId, x => x.Count, ct);

        var posQuery = dbContext.HrisPositions.AsNoTracking()
            .Include(p => p.Company)
            .Include(p => p.Department)
            .Include(p => p.Job)
            .Include(p => p.Grade)
            .Include(p => p.ParentPosition)
            .AsQueryable();
        if (query.CompanyId.HasValue) posQuery = posQuery.Where(p => p.CompanyId == query.CompanyId.Value);

        var posList = await posQuery.OrderBy(p => p.Company.Code).ThenBy(p => p.Code).ToListAsync(ct);
        var positions = posList.Select(p => new PositionDto(
            p.Id, p.CompanyId, p.Company.Name, p.DepartmentId, p.Department?.Name,
            p.Code, p.Name, p.JobId, p.Job.Title, p.GradeId, p.Grade.Code, p.Grade.Name,
            p.ParentPositionId, p.ParentPosition?.Name, p.BudgetHeadcount,
            filledCounts.GetValueOrDefault(p.Id), p.IsActive)).ToList();

        return new JobPositionOverviewDto(families, functions, jobs, grades, positions);
    }

    public async Task<LookupItemDto> HandleAsync(CreateJobFamilyCommand command, CancellationToken ct = default)
    {
        var code = command.Code.Trim().ToUpperInvariant();
        if (await dbContext.HrisJobFamilies.IgnoreQueryFilters().AnyAsync(x => x.Code == code, ct))
            throw new ConflictException($"Job Family code '{code}' already exists.");

        var entity = new HrisJobFamily { Id = Guid.NewGuid(), Code = code, Name = command.Name.Trim() };
        dbContext.HrisJobFamilies.Add(entity);
        await dbContext.SaveChangesAsync(ct);
        return new LookupItemDto(entity.Id, entity.Code, entity.Name);
    }

    public async Task<JobDto> HandleAsync(CreateJobCommand command, CancellationToken ct = default)
    {
        var code = command.Code.Trim().ToUpperInvariant();
        if (await dbContext.HrisJobs.IgnoreQueryFilters().AnyAsync(x => x.Code == code, ct))
            throw new ConflictException($"Job code '{code}' already exists.");

        var entity = new HrisJob
        {
            Id = Guid.NewGuid(),
            Code = code,
            Title = command.Title.Trim(),
            JobFamilyId = command.JobFamilyId,
            JobFunctionId = command.JobFunctionId,
            Description = command.Description?.Trim()
        };
        dbContext.HrisJobs.Add(entity);
        await dbContext.SaveChangesAsync(ct);
        return new JobDto(entity.Id, entity.Code, entity.Title, entity.JobFamilyId, null, entity.JobFunctionId, null, entity.Description, entity.IsActive);
    }

    public async Task<GradeDto> HandleAsync(CreateGradeCommand command, CancellationToken ct = default)
    {
        var code = command.Code.Trim().ToUpperInvariant();
        if (await dbContext.HrisGrades.IgnoreQueryFilters().AnyAsync(x => x.Code == code, ct))
            throw new ConflictException($"Grade code '{code}' already exists.");

        var entity = new HrisGrade { Id = Guid.NewGuid(), Code = code, Name = command.Name.Trim(), Level = command.Level, Band = command.Band?.Trim() };
        dbContext.HrisGrades.Add(entity);
        await dbContext.SaveChangesAsync(ct);
        return new GradeDto(entity.Id, entity.Code, entity.Name, entity.Level, entity.Band, entity.IsActive, []);
    }

    public async Task<GradeStepDto> HandleAsync(CreateGradeStepCommand command, CancellationToken ct = default)
    {
        if (command.MinSalary > command.MidSalary || command.MidSalary > command.MaxSalary)
            throw new ValidationException("Salary range must satisfy MinSalary <= MidSalary <= MaxSalary.");

        var entity = new HrisGradeStep
        {
            Id = Guid.NewGuid(),
            GradeId = command.GradeId,
            StepNo = command.StepNo,
            MinSalary = command.MinSalary,
            MidSalary = command.MidSalary,
            MaxSalary = command.MaxSalary
        };
        dbContext.HrisGradeSteps.Add(entity);
        await dbContext.SaveChangesAsync(ct);
        return new GradeStepDto(entity.Id, entity.GradeId, entity.StepNo, entity.MinSalary, entity.MidSalary, entity.MaxSalary);
    }

    public async Task<PositionDto> HandleAsync(CreatePositionCommand command, CancellationToken ct = default)
    {
        var code = command.Code.Trim().ToUpperInvariant();
        var company = await dbContext.HrisCompanies.FirstOrDefaultAsync(x => x.Id == command.CompanyId, ct) ?? throw new NotFoundException("Company not found.");
        var job = await dbContext.HrisJobs.FirstOrDefaultAsync(x => x.Id == command.JobId, ct) ?? throw new NotFoundException("Job not found.");
        var grade = await dbContext.HrisGrades.FirstOrDefaultAsync(x => x.Id == command.GradeId, ct) ?? throw new NotFoundException("Grade not found.");

        if (await dbContext.HrisPositions.IgnoreQueryFilters().AnyAsync(x => x.CompanyId == company.Id && x.Code == code, ct))
            throw new ConflictException($"Position code '{code}' already exists in {company.Name}.");

        var entity = new HrisPosition
        {
            Id = Guid.NewGuid(),
            CompanyId = company.Id,
            DepartmentId = command.DepartmentId,
            Code = code,
            Name = command.Name.Trim(),
            JobId = job.Id,
            GradeId = grade.Id,
            ParentPositionId = command.ParentPositionId,
            BudgetHeadcount = command.BudgetHeadcount > 0 ? command.BudgetHeadcount : 1
        };
        dbContext.HrisPositions.Add(entity);
        if (entity.ParentPositionId.HasValue)
        {
            dbContext.HrisPositionHierarchies.Add(new HrisPositionHierarchy
            {
                Id = Guid.NewGuid(),
                PositionId = entity.Id,
                ParentPositionId = entity.ParentPositionId.Value,
                StartDate = DateTime.UtcNow.Date,
                IsActive = true
            });
        }
        await dbContext.SaveChangesAsync(ct);
        return new PositionDto(entity.Id, company.Id, company.Name, entity.DepartmentId, null, entity.Code, entity.Name, job.Id, job.Title, grade.Id, grade.Code, grade.Name, entity.ParentPositionId, null, entity.BudgetHeadcount, 0, entity.IsActive);
    }

    public async Task<PositionHierarchyOverviewDto> HandleAsync(GetPositionHierarchyQuery query, CancellationToken ct = default)
    {
        var posQ = dbContext.HrisPositions.AsNoTracking()
            .Include(p => p.Company)
            .Include(p => p.Department)
            .Include(p => p.Job)
            .Include(p => p.Grade)
            .AsQueryable();

        if (query.CompanyId.HasValue) posQ = posQ.Where(p => p.CompanyId == query.CompanyId.Value);
        if (query.DepartmentId.HasValue) posQ = posQ.Where(p => p.DepartmentId == query.DepartmentId.Value);

        var positions = await posQ
            .OrderBy(p => p.Company.Code)
            .ThenByDescending(p => p.Grade.Level)
            .ThenBy(p => p.Code)
            .ToListAsync(ct);

        var posIds = positions.Select(p => p.Id).ToHashSet();

        var activeEmployments = await dbContext.HrisEmployments.AsNoTracking()
            .Include(e => e.Employee)
            .Include(e => e.EmploymentType)
            .Where(e => e.IsPrimary && e.ResignDate == null && posIds.Contains(e.PositionId) && e.Employee.IsActive)
            .OrderBy(e => e.Employee.EmployeeNo)
            .ToListAsync(ct);

        var occupantsByPos = activeEmployments
            .GroupBy(e => e.PositionId)
            .ToDictionary(
                g => g.Key,
                g => (IReadOnlyList<PositionOccupantDto>)g.Select(e => new PositionOccupantDto(
                    e.EmployeeId,
                    e.Employee.EmployeeNo,
                    e.Employee.FullName,
                    e.EmploymentType?.Name,
                    e.JoinDate)).ToList());

        var childrenByParent = positions
            .Where(p => p.ParentPositionId.HasValue && posIds.Contains(p.ParentPositionId.Value))
            .GroupBy(p => p.ParentPositionId!.Value)
            .ToDictionary(
                g => g.Key,
                g => g.OrderByDescending(c => c.Grade.Level).ThenBy(c => c.Code).ToList());

        var visited = new HashSet<Guid>();
        PositionHierarchyNodeDto BuildNode(HrisPosition p)
        {
            if (!visited.Add(p.Id))
            {
                return new PositionHierarchyNodeDto(
                    p.Id, p.CompanyId, p.Company.Name, p.DepartmentId, p.Department?.Name,
                    p.Code, p.Name, p.Job.Title, p.Grade.Code, p.Grade.Name, p.Grade.Level,
                    p.ParentPositionId, p.BudgetHeadcount,
                    occupantsByPos.GetValueOrDefault(p.Id)?.Count ?? 0, p.IsActive,
                    occupantsByPos.GetValueOrDefault(p.Id) ?? [], []);
            }

            var occ = occupantsByPos.GetValueOrDefault(p.Id) ?? [];
            var childEntities = childrenByParent.GetValueOrDefault(p.Id) ?? [];
            var childNodes = childEntities.Select(BuildNode).ToList();

            return new PositionHierarchyNodeDto(
                p.Id, p.CompanyId, p.Company.Name, p.DepartmentId, p.Department?.Name,
                p.Code, p.Name, p.Job.Title, p.Grade.Code, p.Grade.Name, p.Grade.Level,
                p.ParentPositionId, p.BudgetHeadcount, occ.Count, p.IsActive, occ, childNodes);
        }

        var roots = positions
            .Where(p => !p.ParentPositionId.HasValue || !posIds.Contains(p.ParentPositionId.Value))
            .OrderBy(p => p.Company.Code)
            .ThenByDescending(p => p.Grade.Level)
            .ThenBy(p => p.Code)
            .Select(BuildNode)
            .ToList();

        var histQ = dbContext.HrisPositionHierarchies.AsNoTracking()
            .Include(h => h.Position)
            .Include(h => h.ParentPosition)
            .AsQueryable();
        if (query.CompanyId.HasValue)
            histQ = histQ.Where(h => h.Position.CompanyId == query.CompanyId.Value);

        var histories = await histQ
            .OrderByDescending(h => h.IsActive)
            .ThenByDescending(h => h.StartDate)
            .Take(30)
            .Select(h => new PositionHierarchyHistoryDto(
                h.Id, h.Position.Code, h.Position.Name,
                h.ParentPosition.Code, h.ParentPosition.Name,
                h.StartDate, h.EndDate, h.IsActive))
            .ToListAsync(ct);

        var totalBudget = positions.Sum(p => p.BudgetHeadcount);
        var totalFilled = positions.Sum(p => occupantsByPos.GetValueOrDefault(p.Id)?.Count ?? 0);
        var vacant = Math.Max(0, totalBudget - totalFilled);

        return new PositionHierarchyOverviewDto(
            roots,
            positions.Count,
            totalBudget,
            totalFilled,
            vacant,
            histories);
    }

    public async Task<PositionDto> HandleAsync(UpdatePositionHierarchyParentCommand command, CancellationToken ct = default)
    {
        var position = await dbContext.HrisPositions
            .Include(p => p.Company).Include(p => p.Department).Include(p => p.Job).Include(p => p.Grade)
            .FirstOrDefaultAsync(p => p.Id == command.PositionId, ct)
            ?? throw new NotFoundException("Position not found.");

        HrisPosition? newParent = null;
        if (command.NewParentPositionId.HasValue)
        {
            if (command.NewParentPositionId.Value == position.Id)
                throw new ValidationException("A position cannot report to itself.");

            newParent = await dbContext.HrisPositions.FirstOrDefaultAsync(p => p.Id == command.NewParentPositionId.Value, ct)
                ?? throw new NotFoundException("Target parent position not found.");

            if (newParent.CompanyId != position.CompanyId)
                throw new ValidationException("Parent position must belong to the same company.");

            // Circular reference guard: walk ancestors of newParent
            var parentMap = await dbContext.HrisPositions.AsNoTracking()
                .Where(p => p.CompanyId == position.CompanyId)
                .ToDictionaryAsync(p => p.Id, p => p.ParentPositionId, ct);

            Guid? cursor = newParent.Id;
            var guard = 0;
            while (cursor.HasValue && guard++ < 100)
            {
                if (cursor.Value == position.Id)
                    throw new ConflictException($"Circular position hierarchy detected: '{newParent.Name}' already reports under '{position.Name}'.");
                cursor = parentMap.GetValueOrDefault(cursor.Value);
            }
        }

        var effDate = command.EffectiveDate.Date;

        // Close any active hierarchy history rows
        var activeRows = await dbContext.HrisPositionHierarchies
            .Where(h => h.PositionId == position.Id && h.IsActive)
            .ToListAsync(ct);
        foreach (var row in activeRows)
        {
            row.EndDate = effDate.AddDays(-1) < row.StartDate ? row.StartDate : effDate.AddDays(-1);
            row.IsActive = false;
        }

        position.ParentPositionId = newParent?.Id;

        if (newParent is not null)
        {
            dbContext.HrisPositionHierarchies.Add(new HrisPositionHierarchy
            {
                Id = Guid.NewGuid(),
                PositionId = position.Id,
                ParentPositionId = newParent.Id,
                StartDate = effDate,
                IsActive = true
            });
        }

        await dbContext.SaveChangesAsync(ct);

        var filled = await dbContext.HrisEmployments.AsNoTracking()
            .CountAsync(e => e.IsPrimary && e.ResignDate == null && e.PositionId == position.Id, ct);

        return new PositionDto(
            position.Id, position.CompanyId, position.Company.Name, position.DepartmentId, position.Department?.Name,
            position.Code, position.Name, position.JobId, position.Job.Title, position.GradeId, position.Grade.Code, position.Grade.Name,
            position.ParentPositionId, newParent?.Name, position.BudgetHeadcount, filled, position.IsActive);
    }
}
