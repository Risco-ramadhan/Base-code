using EnterpriseBase.Application.Common.CQRS;
using EnterpriseBase.Application.Common.Models;
using EnterpriseBase.Application.Features.Hris;
using EnterpriseBase.Domain.Entities;
using EnterpriseBase.Domain.Entities.Hris;
using EnterpriseBase.Domain.Exceptions;
using EnterpriseBase.Infrastructure.Persistence;
using EnterpriseBase.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;

namespace EnterpriseBase.Infrastructure.Handlers;

public sealed class HrisEmployeeHandlers(
    AppDbContext dbContext,
    ApprovalWorkflowService workflowService) :
    IQueryHandler<GetEmployeesQuery, PagedResponse<EmployeeListItemDto>>,
    IQueryHandler<GetEmployee360Query, Employee360Dto>,
    ICommandHandler<CreateEmployeeCommand, Employee360Dto>,
    ICommandHandler<UpdateEmployeeCoreCommand, Employee360Dto>,
    ICommandHandler<UpsertPersonalDetailCommand, PersonalDetailDto>,
    ICommandHandler<UpsertContactCommand, EmployeeContactDto>,
    ICommandHandler<AddEmployeeDependentCommand, EmployeeDependentDto>,
    ICommandHandler<DeleteEmployeeDependentCommand, bool>,
    ICommandHandler<AddEmployeeEducationCommand, EmployeeEducationDto>,
    ICommandHandler<DeleteEmployeeEducationCommand, bool>,
    ICommandHandler<AddEmployeeExperienceCommand, EmployeeExperienceDto>,
    ICommandHandler<DeleteEmployeeExperienceCommand, bool>,
    ICommandHandler<DeleteEmployeeCommand, bool>,
    IQueryHandler<GetEmployeeMovementsQuery, EmployeeMovementListResultDto>,
    ICommandHandler<CreateEmployeeMovementCommand, EmployeeMovementItemDto>,
    ICommandHandler<UpdateEmployeeMovementCommand, EmployeeMovementItemDto>,
    ICommandHandler<DeleteEmployeeMovementCommand, bool>,
    ICommandHandler<SubmitEmployeeMovementCommand, EmployeeMovementItemDto>,
    ICommandHandler<ApproveEmployeeMovementCommand, EmployeeMovementItemDto>,
    ICommandHandler<RejectEmployeeMovementCommand, EmployeeMovementItemDto>,
    ICommandHandler<VoidEmployeeMovementCommand, EmployeeMovementItemDto>
{
    public const string MovementsMenuCode = "HR_MOVEMENTS";

    // =========================================================================
    // EMPLOYEE DIRECTORY & 360 PROFILE
    // =========================================================================
    public async Task<PagedResponse<EmployeeListItemDto>> HandleAsync(GetEmployeesQuery query, CancellationToken ct = default)
    {
        var page = query.Page < 1 ? 1 : query.Page;
        var pageSize = Math.Clamp(query.PageSize, 1, 100);

        var q = dbContext.HrisEmployees
            .AsNoTracking()
            .Include(e => e.Company)
            .Include(e => e.PersonalDetail)
            .Include(e => e.Contacts)
            .Include(e => e.Employments.Where(emp => emp.IsPrimary)).ThenInclude(emp => emp.Department)
            .Include(e => e.Employments.Where(emp => emp.IsPrimary)).ThenInclude(emp => emp.Position).ThenInclude(p => p.Grade)
            .Include(e => e.Employments.Where(emp => emp.IsPrimary)).ThenInclude(emp => emp.EmploymentType)
            .Include(e => e.Employments.Where(emp => emp.IsPrimary)).ThenInclude(emp => emp.EmploymentStatus)
            .Include(e => e.Employments.Where(emp => emp.IsPrimary)).ThenInclude(emp => emp.WorkLocation)
            .AsQueryable();

        if (query.CompanyId.HasValue)
            q = q.Where(e => e.CompanyId == query.CompanyId.Value);

        if (query.DepartmentId.HasValue)
            q = q.Where(e => e.Employments.Any(emp => emp.IsPrimary && emp.DepartmentId == query.DepartmentId.Value));

        if (query.EmploymentStatusId.HasValue)
            q = q.Where(e => e.Employments.Any(emp => emp.IsPrimary && emp.EmploymentStatusId == query.EmploymentStatusId.Value));

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLowerInvariant();
            q = q.Where(e =>
                e.EmployeeNo.ToLower().Contains(term) ||
                e.FullName.ToLower().Contains(term) ||
                e.Company.Name.ToLower().Contains(term) ||
                e.Contacts.Any(c => (c.EmailCompany != null && c.EmailCompany.ToLower().Contains(term)) ||
                                    (c.MobileNo != null && c.MobileNo.ToLower().Contains(term))));
        }

        var total = await q.CountAsync(ct);
        var list = await q
            .OrderBy(e => e.Company.Code)
            .ThenBy(e => e.EmployeeNo)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        var items = list.Select(e =>
        {
            var emp = e.Employments.FirstOrDefault(x => x.IsPrimary);
            var contact = e.Contacts.FirstOrDefault(c => c.IsPrimary) ?? e.Contacts.FirstOrDefault();
            return new EmployeeListItemDto(
                e.Id, e.CompanyId, e.Company.Code, e.Company.Name,
                e.EmployeeNo, e.FullName, e.Gender,
                contact?.EmailCompany, contact?.MobileNo,
                emp?.Department.Name, emp?.Position.Name, emp?.Position.Grade.Code,
                emp?.EmploymentType.Name, emp?.EmploymentStatus.Name, emp?.WorkLocation?.Name,
                e.PersonalDetail?.TaxStatus ?? "TK/0",
                e.HireDate, e.UserId.HasValue, e.IsActive);
        }).ToList();

        return new PagedResponse<EmployeeListItemDto>
        {
            Items = items,
            Page = page,
            PageSize = pageSize,
            TotalCount = total
        };
    }

    public async Task<Employee360Dto> HandleAsync(GetEmployee360Query query, CancellationToken ct = default)
    {
        var e = await dbContext.HrisEmployees
            .AsNoTracking()
            .Include(x => x.Company)
            .Include(x => x.User)
            .Include(x => x.Nationality)
            .Include(x => x.Religion)
            .Include(x => x.MaritalStatus)
            .Include(x => x.PersonalDetail)
            .Include(x => x.Contacts)
            .Include(x => x.Addresses).ThenInclude(a => a.AddressType)
            .Include(x => x.Addresses).ThenInclude(a => a.City)
            .Include(x => x.Addresses).ThenInclude(a => a.Province)
            .Include(x => x.Addresses).ThenInclude(a => a.Country)
            .Include(x => x.Dependents)
            .Include(x => x.Educations)
            .Include(x => x.Experiences)
            .Include(x => x.Employments).ThenInclude(emp => emp.Company)
            .Include(x => x.Employments).ThenInclude(emp => emp.EmploymentType)
            .Include(x => x.Employments).ThenInclude(emp => emp.EmploymentStatus)
            .Include(x => x.Employments).ThenInclude(emp => emp.Department)
            .Include(x => x.Employments).ThenInclude(emp => emp.Position).ThenInclude(p => p.Grade)
            .Include(x => x.Employments).ThenInclude(emp => emp.WorkLocation)
            .Include(x => x.Movements).ThenInclude(m => m.ToCompany)
            .Include(x => x.Movements).ThenInclude(m => m.ToDepartment)
            .Include(x => x.Movements).ThenInclude(m => m.ToPosition)
            .FirstOrDefaultAsync(x => x.Id == query.Id, ct)
            ?? throw new NotFoundException("Employee not found.");

        var activeEmp = e.Employments.FirstOrDefault(x => x.IsPrimary) ?? e.Employments.OrderByDescending(x => x.JoinDate).FirstOrDefault();
        var primaryContact = e.Contacts.FirstOrDefault(c => c.IsPrimary) ?? e.Contacts.FirstOrDefault();

        var pd = e.PersonalDetail;
        var personalDto = new PersonalDetailDto(
            pd?.KtpNumber, pd?.PassportNo, pd?.PassportExpiry, pd?.Npwp,
            pd?.BpjsKesehatanNo, pd?.BpjsTkNo, pd?.DrivingLicenseNo, pd?.VisaNo, pd?.KitasNo,
            pd?.TaxStatus ?? "TK/0");

        var contactDto = primaryContact is null
            ? null
            : new EmployeeContactDto(primaryContact.Id, primaryContact.EmailPersonal, primaryContact.EmailCompany,
                primaryContact.MobileNo, primaryContact.EmergencyContactName, primaryContact.EmergencyRelation,
                primaryContact.EmergencyPhone, primaryContact.IsPrimary);

        var empDto = activeEmp is null
            ? null
            : new EmploymentSummaryDto(
                activeEmp.Id, activeEmp.CompanyId, activeEmp.Company.Name,
                activeEmp.EmploymentTypeId, activeEmp.EmploymentType.Name,
                activeEmp.EmploymentStatusId, activeEmp.EmploymentStatus.Name,
                activeEmp.DepartmentId, activeEmp.Department.Name,
                activeEmp.PositionId, activeEmp.Position.Name, activeEmp.Position.Grade.Code,
                activeEmp.WorkLocationId, activeEmp.WorkLocation?.Name,
                activeEmp.JoinDate, activeEmp.ContractStartDate, activeEmp.ContractEndDate, activeEmp.IsPrimary);

        var movementDtos = await MapMovementsListAsync(e.Movements.OrderByDescending(m => m.CreatedAt).ToList(), ct);

        return new Employee360Dto(
            e.Id, e.CompanyId, e.Company.Name, e.UserId, e.User?.Username,
            e.EmployeeNo, e.FullName, e.NickName, e.Gender, e.DateOfBirth, e.PlaceOfBirth,
            e.NationalityId, e.Nationality?.Name, e.ReligionId, e.Religion?.Name,
            e.MaritalStatusId, e.MaritalStatus?.Name, e.BloodType, e.HireDate, e.IsActive,
            personalDto,
            contactDto,
            e.Addresses.Select(a => new EmployeeAddressDto(a.Id, a.AddressType.Name, a.AddressLine1, a.AddressLine2, a.City?.Name, a.Province?.Name, a.Country?.Name, a.PostalCode, a.IsPrimary)).ToList(),
            e.Dependents.OrderBy(d => d.Relationship).Select(d => new EmployeeDependentDto(d.Id, d.FullName, d.Relationship, d.Gender, d.DateOfBirth, d.NationalIdNo, d.IsTaxDependent, d.IsBpjsCovered)).ToList(),
            e.Educations.OrderByDescending(ed => ed.GraduationYear).Select(ed => new EmployeeEducationDto(ed.Id, ed.Degree, ed.InstitutionName, ed.Major, ed.StartYear, ed.GraduationYear, ed.Gpa)).ToList(),
            e.Experiences.OrderByDescending(ex => ex.StartDate).Select(ex => new EmployeeExperienceDto(ex.Id, ex.CompanyName, ex.JobTitle, ex.StartDate, ex.EndDate, ex.Summary)).ToList(),
            empDto,
            movementDtos);
    }

    public async Task<Employee360Dto> HandleAsync(CreateEmployeeCommand command, CancellationToken ct = default)
    {
        var empNo = command.EmployeeNo.Trim().ToUpperInvariant();
        if (string.IsNullOrWhiteSpace(empNo) || string.IsNullOrWhiteSpace(command.FullName))
            throw new ValidationException("Employee No and Full Name are required.");

        if (await dbContext.HrisEmployees.IgnoreQueryFilters().AnyAsync(e => e.CompanyId == command.CompanyId && e.EmployeeNo == empNo, ct))
            throw new ConflictException($"Employee No '{empNo}' already exists in the selected company.");

        var employee = new HrisEmployee
        {
            Id = Guid.NewGuid(),
            CompanyId = command.CompanyId,
            EmployeeNo = empNo,
            FullName = command.FullName.Trim(),
            NickName = command.NickName?.Trim(),
            Gender = string.IsNullOrWhiteSpace(command.Gender) ? "Male" : command.Gender.Trim(),
            DateOfBirth = command.DateOfBirth,
            PlaceOfBirth = command.PlaceOfBirth?.Trim(),
            NationalityId = command.NationalityId,
            ReligionId = command.ReligionId,
            MaritalStatusId = command.MaritalStatusId,
            BloodType = command.BloodType?.Trim(),
            HireDate = command.HireDate == default ? DateTime.UtcNow.Date : command.HireDate.Date,
            UserId = command.UserId,
            IsActive = true
        };

        dbContext.HrisEmployees.Add(employee);
        dbContext.HrisPersonalDetails.Add(new HrisPersonalDetail
        {
            Id = Guid.NewGuid(),
            EmployeeId = employee.Id,
            KtpNumber = command.KtpNumber?.Trim(),
            Npwp = command.Npwp?.Trim(),
            BpjsKesehatanNo = command.BpjsKesehatanNo?.Trim(),
            BpjsTkNo = command.BpjsTkNo?.Trim(),
            TaxStatus = string.IsNullOrWhiteSpace(command.TaxStatus) ? "TK/0" : command.TaxStatus.Trim().ToUpperInvariant()
        });

        dbContext.HrisEmployeeContacts.Add(new HrisEmployeeContact
        {
            Id = Guid.NewGuid(),
            EmployeeId = employee.Id,
            EmailCompany = command.EmailCompany?.Trim(),
            EmailPersonal = command.EmailPersonal?.Trim(),
            MobileNo = command.MobileNo?.Trim(),
            IsPrimary = true
        });

        dbContext.HrisEmployments.Add(new HrisEmployment
        {
            Id = Guid.NewGuid(),
            EmployeeId = employee.Id,
            CompanyId = command.CompanyId,
            EmploymentTypeId = command.EmploymentTypeId,
            EmploymentStatusId = command.EmploymentStatusId,
            DepartmentId = command.DepartmentId,
            PositionId = command.PositionId,
            WorkLocationId = command.WorkLocationId,
            JoinDate = employee.HireDate,
            ContractStartDate = command.ContractStartDate,
            ContractEndDate = command.ContractEndDate,
            IsPrimary = true
        });

        await dbContext.SaveChangesAsync(ct);
        return await HandleAsync(new GetEmployee360Query(employee.Id), ct);
    }

    public async Task<Employee360Dto> HandleAsync(UpdateEmployeeCoreCommand command, CancellationToken ct = default)
    {
        var employee = await dbContext.HrisEmployees.FirstOrDefaultAsync(x => x.Id == command.Id, ct)
            ?? throw new NotFoundException("Employee not found.");

        employee.FullName = command.FullName.Trim();
        employee.NickName = command.NickName?.Trim();
        employee.Gender = command.Gender.Trim();
        employee.DateOfBirth = command.DateOfBirth;
        employee.PlaceOfBirth = command.PlaceOfBirth?.Trim();
        employee.NationalityId = command.NationalityId;
        employee.ReligionId = command.ReligionId;
        employee.MaritalStatusId = command.MaritalStatusId;
        employee.BloodType = command.BloodType?.Trim();
        employee.UserId = command.UserId;
        employee.IsActive = command.IsActive;

        await dbContext.SaveChangesAsync(ct);
        return await HandleAsync(new GetEmployee360Query(employee.Id), ct);
    }

    public async Task<PersonalDetailDto> HandleAsync(UpsertPersonalDetailCommand command, CancellationToken ct = default)
    {
        var detail = await dbContext.HrisPersonalDetails.FirstOrDefaultAsync(x => x.EmployeeId == command.EmployeeId, ct);
        if (detail is null)
        {
            detail = new HrisPersonalDetail { Id = Guid.NewGuid(), EmployeeId = command.EmployeeId };
            dbContext.HrisPersonalDetails.Add(detail);
        }

        detail.KtpNumber = command.KtpNumber?.Trim();
        detail.PassportNo = command.PassportNo?.Trim();
        detail.PassportExpiry = command.PassportExpiry;
        detail.Npwp = command.Npwp?.Trim();
        detail.BpjsKesehatanNo = command.BpjsKesehatanNo?.Trim();
        detail.BpjsTkNo = command.BpjsTkNo?.Trim();
        detail.DrivingLicenseNo = command.DrivingLicenseNo?.Trim();
        detail.VisaNo = command.VisaNo?.Trim();
        detail.KitasNo = command.KitasNo?.Trim();
        detail.TaxStatus = string.IsNullOrWhiteSpace(command.TaxStatus) ? "TK/0" : command.TaxStatus.Trim().ToUpperInvariant();

        await dbContext.SaveChangesAsync(ct);
        return new PersonalDetailDto(detail.KtpNumber, detail.PassportNo, detail.PassportExpiry, detail.Npwp, detail.BpjsKesehatanNo, detail.BpjsTkNo, detail.DrivingLicenseNo, detail.VisaNo, detail.KitasNo, detail.TaxStatus);
    }

    public async Task<EmployeeContactDto> HandleAsync(UpsertContactCommand command, CancellationToken ct = default)
    {
        var contact = await dbContext.HrisEmployeeContacts.FirstOrDefaultAsync(x => x.EmployeeId == command.EmployeeId && x.IsPrimary, ct);
        if (contact is null)
        {
            contact = new HrisEmployeeContact { Id = Guid.NewGuid(), EmployeeId = command.EmployeeId, IsPrimary = true };
            dbContext.HrisEmployeeContacts.Add(contact);
        }

        contact.EmailPersonal = command.EmailPersonal?.Trim();
        contact.EmailCompany = command.EmailCompany?.Trim();
        contact.MobileNo = command.MobileNo?.Trim();
        contact.EmergencyContactName = command.EmergencyContactName?.Trim();
        contact.EmergencyRelation = command.EmergencyRelation?.Trim();
        contact.EmergencyPhone = command.EmergencyPhone?.Trim();

        await dbContext.SaveChangesAsync(ct);
        return new EmployeeContactDto(contact.Id, contact.EmailPersonal, contact.EmailCompany, contact.MobileNo, contact.EmergencyContactName, contact.EmergencyRelation, contact.EmergencyPhone, contact.IsPrimary);
    }

    public async Task<EmployeeDependentDto> HandleAsync(AddEmployeeDependentCommand command, CancellationToken ct = default)
    {
        var dep = new HrisEmployeeDependent
        {
            Id = Guid.NewGuid(),
            EmployeeId = command.EmployeeId,
            FullName = command.FullName.Trim(),
            Relationship = command.Relationship.Trim(),
            Gender = command.Gender.Trim(),
            DateOfBirth = command.DateOfBirth,
            NationalIdNo = command.NationalIdNo?.Trim(),
            IsTaxDependent = command.IsTaxDependent,
            IsBpjsCovered = command.IsBpjsCovered
        };
        dbContext.HrisEmployeeDependents.Add(dep);
        await dbContext.SaveChangesAsync(ct);
        return new EmployeeDependentDto(dep.Id, dep.FullName, dep.Relationship, dep.Gender, dep.DateOfBirth, dep.NationalIdNo, dep.IsTaxDependent, dep.IsBpjsCovered);
    }

    public async Task<bool> HandleAsync(DeleteEmployeeDependentCommand command, CancellationToken ct = default)
    {
        var dep = await dbContext.HrisEmployeeDependents.FirstOrDefaultAsync(x => x.Id == command.DependentId && x.EmployeeId == command.EmployeeId, ct)
            ?? throw new NotFoundException("Dependent not found.");
        dbContext.HrisEmployeeDependents.Remove(dep);
        await dbContext.SaveChangesAsync(ct);
        return true;
    }

    public async Task<EmployeeEducationDto> HandleAsync(AddEmployeeEducationCommand command, CancellationToken ct = default)
    {
        var edu = new HrisEmployeeEducation
        {
            Id = Guid.NewGuid(),
            EmployeeId = command.EmployeeId,
            Degree = command.Degree.Trim(),
            InstitutionName = command.InstitutionName.Trim(),
            Major = command.Major?.Trim(),
            StartYear = command.StartYear,
            GraduationYear = command.GraduationYear,
            Gpa = command.Gpa
        };
        dbContext.HrisEmployeeEducations.Add(edu);
        await dbContext.SaveChangesAsync(ct);
        return new EmployeeEducationDto(edu.Id, edu.Degree, edu.InstitutionName, edu.Major, edu.StartYear, edu.GraduationYear, edu.Gpa);
    }

    public async Task<bool> HandleAsync(DeleteEmployeeEducationCommand command, CancellationToken ct = default)
    {
        var edu = await dbContext.HrisEmployeeEducations.FirstOrDefaultAsync(x => x.Id == command.EducationId && x.EmployeeId == command.EmployeeId, ct)
            ?? throw new NotFoundException("Education record not found.");
        dbContext.HrisEmployeeEducations.Remove(edu);
        await dbContext.SaveChangesAsync(ct);
        return true;
    }

    public async Task<EmployeeExperienceDto> HandleAsync(AddEmployeeExperienceCommand command, CancellationToken ct = default)
    {
        var exp = new HrisEmployeeExperience
        {
            Id = Guid.NewGuid(),
            EmployeeId = command.EmployeeId,
            CompanyName = command.CompanyName.Trim(),
            JobTitle = command.JobTitle.Trim(),
            StartDate = command.StartDate,
            EndDate = command.EndDate,
            Summary = command.Summary?.Trim()
        };
        dbContext.HrisEmployeeExperiences.Add(exp);
        await dbContext.SaveChangesAsync(ct);
        return new EmployeeExperienceDto(exp.Id, exp.CompanyName, exp.JobTitle, exp.StartDate, exp.EndDate, exp.Summary);
    }

    public async Task<bool> HandleAsync(DeleteEmployeeExperienceCommand command, CancellationToken ct = default)
    {
        var exp = await dbContext.HrisEmployeeExperiences.FirstOrDefaultAsync(x => x.Id == command.ExperienceId && x.EmployeeId == command.EmployeeId, ct)
            ?? throw new NotFoundException("Experience record not found.");
        dbContext.HrisEmployeeExperiences.Remove(exp);
        await dbContext.SaveChangesAsync(ct);
        return true;
    }

    public async Task<bool> HandleAsync(DeleteEmployeeCommand command, CancellationToken ct = default)
    {
        var emp = await dbContext.HrisEmployees.FirstOrDefaultAsync(x => x.Id == command.Id, ct)
            ?? throw new NotFoundException("Employee not found.");
        dbContext.HrisEmployees.Remove(emp);
        await dbContext.SaveChangesAsync(ct);
        return true;
    }

    // =========================================================================
    // APPROVABLE CAREER MOVEMENTS (HR_MOVEMENTS)
    // =========================================================================
    public async Task<EmployeeMovementListResultDto> HandleAsync(GetEmployeeMovementsQuery query, CancellationToken ct = default)
    {
        var page = query.Page < 1 ? 1 : query.Page;
        var pageSize = Math.Clamp(query.PageSize, 1, 100);

        var menu = await dbContext.Menus.AsNoTracking().Include(m => m.ApprovalSteps)
            .FirstOrDefaultAsync(m => m.Code == MovementsMenuCode, ct);

        var baseQuery = dbContext.HrisEmployeeMovements.AsNoTracking().AsQueryable();
        if (query.CompanyId.HasValue)
            baseQuery = baseQuery.Where(m => m.ToCompanyId == query.CompanyId.Value || m.FromCompanyId == query.CompanyId.Value);

        var countsRaw = await baseQuery
            .GroupBy(m => m.ApprovalStatus)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync(ct);

        var counts = new EmployeeMovementSummaryCountsDto(
            countsRaw.FirstOrDefault(x => x.Status == ApprovalStatus.Draft)?.Count ?? 0,
            countsRaw.FirstOrDefault(x => x.Status == ApprovalStatus.Pending)?.Count ?? 0,
            countsRaw.FirstOrDefault(x => x.Status == ApprovalStatus.Approved)?.Count ?? 0,
            countsRaw.FirstOrDefault(x => x.Status == ApprovalStatus.Rejected)?.Count ?? 0,
            countsRaw.FirstOrDefault(x => x.Status == ApprovalStatus.Void)?.Count ?? 0);

        var q = dbContext.HrisEmployeeMovements
            .AsNoTracking()
            .Include(m => m.Employee)
            .Include(m => m.ToCompany)
            .Include(m => m.ToDepartment)
            .Include(m => m.ToPosition)
            .AsQueryable();

        if (query.CompanyId.HasValue)
            q = q.Where(m => m.ToCompanyId == query.CompanyId.Value || m.FromCompanyId == query.CompanyId.Value);

        if (query.Status.HasValue)
            q = q.Where(m => m.ApprovalStatus == query.Status.Value);

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLowerInvariant();
            q = q.Where(m =>
                m.DocumentNumber.ToLower().Contains(term) ||
                m.Employee.FullName.ToLower().Contains(term) ||
                m.Employee.EmployeeNo.ToLower().Contains(term) ||
                m.MovementType.ToLower().Contains(term));
        }

        var total = await q.CountAsync(ct);
        var list = await q
            .OrderByDescending(m => m.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        var dtos = await MapMovementsListAsync(list, ct);

        return new EmployeeMovementListResultDto(
            new PagedResponse<EmployeeMovementItemDto>
            {
                Items = dtos,
                Page = page,
                PageSize = pageSize,
                TotalCount = total
            },
            counts,
            menu?.RequiresApproval ?? false,
            menu?.ApprovalSteps.Count ?? 0);
    }

    public async Task<EmployeeMovementItemDto> HandleAsync(CreateEmployeeMovementCommand command, CancellationToken ct = default)
    {
        var employee = await dbContext.HrisEmployees
            .Include(e => e.Employments.Where(emp => emp.IsPrimary))
            .FirstOrDefaultAsync(e => e.Id == command.EmployeeId, ct)
            ?? throw new NotFoundException("Employee not found.");

        var activeEmp = employee.Employments.FirstOrDefault();
        var count = await dbContext.HrisEmployeeMovements.IgnoreQueryFilters().CountAsync(ct);
        var docNo = $"MOV-{DateTime.UtcNow:yyyyMM}-{(count + 1):D4}";

        var movement = new HrisEmployeeMovement
        {
            Id = Guid.NewGuid(),
            DocumentNumber = docNo,
            EmployeeId = employee.Id,
            MovementType = string.IsNullOrWhiteSpace(command.MovementType) ? "Promotion" : command.MovementType.Trim(),
            EffectiveDate = command.EffectiveDate.Date,
            FromCompanyId = activeEmp?.CompanyId ?? employee.CompanyId,
            ToCompanyId = command.ToCompanyId,
            FromDepartmentId = activeEmp?.DepartmentId,
            ToDepartmentId = command.ToDepartmentId,
            FromPositionId = activeEmp?.PositionId,
            ToPositionId = command.ToPositionId,
            ToEmploymentTypeId = command.ToEmploymentTypeId,
            ToWorkLocationId = command.ToWorkLocationId,
            NewContractEndDate = command.NewContractEndDate,
            Reason = command.Reason?.Trim(),
            ApprovalStatus = ApprovalStatus.Draft
        };

        dbContext.HrisEmployeeMovements.Add(movement);

        if (command.SubmitImmediately)
        {
            var toPos = await dbContext.HrisPositions.AsNoTracking().FirstOrDefaultAsync(p => p.Id == movement.ToPositionId, ct);
            var summary = $"{employee.FullName} ({employee.EmployeeNo}) • {movement.MovementType} → {toPos?.Name} (Eff: {movement.EffectiveDate:yyyy-MM-dd})";
            await workflowService.SubmitAsync(movement, MovementsMenuCode, $"{movement.MovementType}: {employee.FullName}", summary, movement.Reason, ct);
            if (movement.ApprovalStatus == ApprovalStatus.Approved)
            {
                await ApplyMovementToEmploymentAsync(dbContext, movement, ct);
            }
        }

        await dbContext.SaveChangesAsync(ct);
        return await LoadAndMapMovementAsync(movement.Id, ct);
    }

    public async Task<EmployeeMovementItemDto> HandleAsync(UpdateEmployeeMovementCommand command, CancellationToken ct = default)
    {
        var movement = await dbContext.HrisEmployeeMovements.FirstOrDefaultAsync(m => m.Id == command.Id, ct)
            ?? throw new NotFoundException("Career movement not found.");
        if (!movement.IsEditable)
            throw new ConflictException($"Only 'Draft' movements can be edited. Current status: {movement.ApprovalStatus}.");

        movement.MovementType = command.MovementType.Trim();
        movement.EffectiveDate = command.EffectiveDate.Date;
        movement.ToCompanyId = command.ToCompanyId;
        movement.ToDepartmentId = command.ToDepartmentId;
        movement.ToPositionId = command.ToPositionId;
        movement.ToEmploymentTypeId = command.ToEmploymentTypeId;
        movement.ToWorkLocationId = command.ToWorkLocationId;
        movement.NewContractEndDate = command.NewContractEndDate;
        movement.Reason = command.Reason?.Trim();

        await dbContext.SaveChangesAsync(ct);
        return await LoadAndMapMovementAsync(movement.Id, ct);
    }

    public async Task<bool> HandleAsync(DeleteEmployeeMovementCommand command, CancellationToken ct = default)
    {
        var movement = await dbContext.HrisEmployeeMovements.FirstOrDefaultAsync(m => m.Id == command.Id, ct)
            ?? throw new NotFoundException("Career movement not found.");
        if (!movement.IsEditable)
            throw new ConflictException($"Only 'Draft' movements can be deleted. Current status: {movement.ApprovalStatus}.");

        dbContext.HrisEmployeeMovements.Remove(movement);
        await dbContext.SaveChangesAsync(ct);
        return true;
    }

    public async Task<EmployeeMovementItemDto> HandleAsync(SubmitEmployeeMovementCommand command, CancellationToken ct = default)
    {
        var movement = await dbContext.HrisEmployeeMovements
            .Include(m => m.Employee)
            .Include(m => m.ToPosition)
            .FirstOrDefaultAsync(m => m.Id == command.Id, ct)
            ?? throw new NotFoundException("Career movement not found.");

        var summary = $"{movement.Employee.FullName} ({movement.Employee.EmployeeNo}) • {movement.MovementType} → {movement.ToPosition.Name} (Eff: {movement.EffectiveDate:yyyy-MM-dd})";
        await workflowService.SubmitAsync(movement, MovementsMenuCode, $"{movement.MovementType}: {movement.Employee.FullName}", summary, command.Notes ?? movement.Reason, ct);

        if (movement.ApprovalStatus == ApprovalStatus.Approved)
        {
            await ApplyMovementToEmploymentAsync(dbContext, movement, ct);
        }

        await dbContext.SaveChangesAsync(ct);
        return await LoadAndMapMovementAsync(movement.Id, ct);
    }

    public async Task<EmployeeMovementItemDto> HandleAsync(ApproveEmployeeMovementCommand command, CancellationToken ct = default)
    {
        var movement = await dbContext.HrisEmployeeMovements.FirstOrDefaultAsync(m => m.Id == command.Id, ct)
            ?? throw new NotFoundException("Career movement not found.");
        if (!movement.ApprovalInstanceId.HasValue)
            throw new ConflictException("Movement does not have an active workflow instance.");

        var instance = await dbContext.ApprovalInstances
            .Include(i => i.Steps)
            .FirstOrDefaultAsync(i => i.Id == movement.ApprovalInstanceId.Value, ct)
            ?? throw new NotFoundException("Approval instance not found.");

        await workflowService.ApproveAsync(instance, movement, command.Comments, ct);

        if (movement.ApprovalStatus == ApprovalStatus.Approved)
        {
            await ApplyMovementToEmploymentAsync(dbContext, movement, ct);
        }

        await dbContext.SaveChangesAsync(ct);
        return await LoadAndMapMovementAsync(movement.Id, ct);
    }

    public async Task<EmployeeMovementItemDto> HandleAsync(RejectEmployeeMovementCommand command, CancellationToken ct = default)
    {
        var movement = await dbContext.HrisEmployeeMovements.FirstOrDefaultAsync(m => m.Id == command.Id, ct)
            ?? throw new NotFoundException("Career movement not found.");
        if (!movement.ApprovalInstanceId.HasValue)
            throw new ConflictException("Movement does not have an active workflow instance.");

        var instance = await dbContext.ApprovalInstances
            .Include(i => i.Steps)
            .FirstOrDefaultAsync(i => i.Id == movement.ApprovalInstanceId.Value, ct)
            ?? throw new NotFoundException("Approval instance not found.");

        await workflowService.RejectAsync(instance, movement, command.Comments, ct);
        await dbContext.SaveChangesAsync(ct);
        return await LoadAndMapMovementAsync(movement.Id, ct);
    }

    public async Task<EmployeeMovementItemDto> HandleAsync(VoidEmployeeMovementCommand command, CancellationToken ct = default)
    {
        var movement = await dbContext.HrisEmployeeMovements.FirstOrDefaultAsync(m => m.Id == command.Id, ct)
            ?? throw new NotFoundException("Career movement not found.");

        await workflowService.VoidAsync(movement, command.Reason, ct);
        await dbContext.SaveChangesAsync(ct);
        return await LoadAndMapMovementAsync(movement.Id, ct);
    }

    public static async Task ApplyMovementToEmploymentAsync(AppDbContext db, HrisEmployeeMovement movement, CancellationToken ct = default)
    {
        if (movement.IsAppliedToEmployment) return;

        var employee = await db.HrisEmployees
            .Include(e => e.Employments)
            .FirstOrDefaultAsync(e => e.Id == movement.EmployeeId, ct);
        if (employee is null) return;

        employee.CompanyId = movement.ToCompanyId;

        var activeEmp = employee.Employments.FirstOrDefault(x => x.IsPrimary);
        if (activeEmp is not null)
        {
            activeEmp.CompanyId = movement.ToCompanyId;
            activeEmp.DepartmentId = movement.ToDepartmentId;
            activeEmp.PositionId = movement.ToPositionId;
            if (movement.ToEmploymentTypeId.HasValue) activeEmp.EmploymentTypeId = movement.ToEmploymentTypeId.Value;
            if (movement.ToWorkLocationId.HasValue) activeEmp.WorkLocationId = movement.ToWorkLocationId.Value;
            if (movement.NewContractEndDate.HasValue) activeEmp.ContractEndDate = movement.NewContractEndDate.Value;
        }

        movement.IsAppliedToEmployment = true;
    }

    private async Task<EmployeeMovementItemDto> LoadAndMapMovementAsync(Guid id, CancellationToken ct)
    {
        var m = await dbContext.HrisEmployeeMovements
            .AsNoTracking()
            .Include(x => x.Employee)
            .Include(x => x.ToCompany)
            .Include(x => x.ToDepartment)
            .Include(x => x.ToPosition)
            .FirstAsync(x => x.Id == id, ct);

        return (await MapMovementsListAsync([m], ct))[0];
    }

    private async Task<List<EmployeeMovementItemDto>> MapMovementsListAsync(List<HrisEmployeeMovement> list, CancellationToken ct)
    {
        if (list.Count == 0) return [];

        ActorContext? actor = null;
        try { actor = await workflowService.GetCurrentActorAsync(ct); } catch { /* unauthenticated/seed */ }

        var companies = await dbContext.HrisCompanies.AsNoTracking().ToDictionaryAsync(c => c.Id, c => c.Name, ct);
        var depts = await dbContext.HrisDepartments.AsNoTracking().ToDictionaryAsync(d => d.Id, d => d.Name, ct);
        var positions = await dbContext.HrisPositions.AsNoTracking().ToDictionaryAsync(p => p.Id, p => p.Name, ct);

        var pendingInstanceIds = list
            .Where(m => m.ApprovalStatus == ApprovalStatus.Pending && m.ApprovalInstanceId.HasValue)
            .Select(m => m.ApprovalInstanceId!.Value)
            .ToList();

        var instancesById = pendingInstanceIds.Count > 0
            ? await dbContext.ApprovalInstances.AsNoTracking().Include(i => i.Steps)
                .Where(i => pendingInstanceIds.Contains(i.Id))
                .ToDictionaryAsync(i => i.Id, ct)
            : new Dictionary<Guid, ApprovalInstance>();

        return list.Select(m =>
        {
            var canApprove = false;
            if (actor is not null && m.ApprovalStatus == ApprovalStatus.Pending &&
                m.ApprovalInstanceId.HasValue && instancesById.TryGetValue(m.ApprovalInstanceId.Value, out var inst))
            {
                var step = inst.Steps.FirstOrDefault(s => s.StepOrder == inst.CurrentStepOrder);
                canApprove = workflowService.CanActorActOnStep(actor, step);
            }

            return new EmployeeMovementItemDto(
                m.Id, m.DocumentNumber, m.EmployeeId,
                m.Employee?.EmployeeNo ?? string.Empty, m.Employee?.FullName ?? string.Empty,
                m.MovementType, m.EffectiveDate,
                m.FromCompanyId.HasValue ? companies.GetValueOrDefault(m.FromCompanyId.Value) : null,
                m.ToCompanyId, m.ToCompany?.Name ?? companies.GetValueOrDefault(m.ToCompanyId) ?? string.Empty,
                m.FromDepartmentId.HasValue ? depts.GetValueOrDefault(m.FromDepartmentId.Value) : null,
                m.ToDepartmentId, m.ToDepartment?.Name ?? depts.GetValueOrDefault(m.ToDepartmentId) ?? string.Empty,
                m.FromPositionId.HasValue ? positions.GetValueOrDefault(m.FromPositionId.Value) : null,
                m.ToPositionId, m.ToPosition?.Name ?? positions.GetValueOrDefault(m.ToPositionId) ?? string.Empty,
                m.Reason, m.IsAppliedToEmployment,
                m.ApprovalStatus, m.CurrentStepOrder, m.TotalSteps, m.ApprovalInstanceId,
                m.SubmittedBy, m.FinalizedBy, m.StatusRemarks, m.CreatedAt, canApprove);
        }).ToList();
    }
}
