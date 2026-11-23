using EnterpriseBase.Domain.Entities.Hris;
using Microsoft.EntityFrameworkCore;

namespace EnterpriseBase.Infrastructure.Persistence.Configurations;

internal static class HrisTimeLeaveModelConfiguration
{
    public static void ApplyHrisTimeLeaveConfigurations(this ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<HrisShift>(b =>
        {
            b.ToTable("MST_Shift");
            b.HasKey(x => x.Id);
            b.Property(x => x.Code).HasMaxLength(40).IsRequired();
            b.Property(x => x.Name).HasMaxLength(150).IsRequired();
            b.HasIndex(x => new { x.CompanyId, x.Code }).IsUnique();
            b.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
            b.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<HrisWorkPattern>(b =>
        {
            b.ToTable("MST_WorkPattern");
            b.HasKey(x => x.Id);
            b.Property(x => x.Code).HasMaxLength(40).IsRequired();
            b.Property(x => x.Name).HasMaxLength(150).IsRequired();
            b.HasIndex(x => new { x.CompanyId, x.Code }).IsUnique();
            b.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.DefaultShift).WithMany().HasForeignKey(x => x.DefaultShiftId).OnDelete(DeleteBehavior.Restrict);
            b.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<HrisHolidayCalendar>(b =>
        {
            b.ToTable("MST_HolidayCalendar");
            b.HasKey(x => x.Id);
            b.Property(x => x.Name).HasMaxLength(180).IsRequired();
            b.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
            b.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<HrisHoliday>(b =>
        {
            b.ToTable("MST_Holiday");
            b.HasKey(x => x.Id);
            b.Property(x => x.Name).HasMaxLength(180).IsRequired();
            b.Property(x => x.HolidayType).HasMaxLength(40).IsRequired();
            b.HasIndex(x => new { x.HolidayCalendarId, x.HolidayDate }).IsUnique();
            b.HasOne(x => x.HolidayCalendar).WithMany(c => c.Holidays).HasForeignKey(x => x.HolidayCalendarId).OnDelete(DeleteBehavior.Restrict);
            b.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<HrisAttendanceDevice>(b =>
        {
            b.ToTable("MST_AttendanceDevice");
            b.HasKey(x => x.Id);
            b.Property(x => x.Code).HasMaxLength(50).IsRequired();
            b.Property(x => x.Name).HasMaxLength(150).IsRequired();
            b.Property(x => x.DeviceType).HasMaxLength(40).IsRequired();
            b.HasIndex(x => x.Code).IsUnique();
            b.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.WorkLocation).WithMany().HasForeignKey(x => x.WorkLocationId).OnDelete(DeleteBehavior.Restrict);
            b.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<HrisEmployeeSchedule>(b =>
        {
            b.ToTable("TRX_EmployeeSchedule");
            b.HasKey(x => x.Id);
            b.HasIndex(x => new { x.EmployeeId, x.WorkDate }).IsUnique();
            b.HasOne(x => x.Employee).WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.Shift).WithMany().HasForeignKey(x => x.ShiftId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.WorkLocation).WithMany().HasForeignKey(x => x.WorkLocationId).OnDelete(DeleteBehavior.Restrict);
            b.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<HrisAttendanceLog>(b =>
        {
            b.ToTable("TRX_AttendanceLog");
            b.HasKey(x => x.Id);
            b.Property(x => x.LogType).HasMaxLength(20).IsRequired();
            b.Property(x => x.Source).HasMaxLength(40).IsRequired();
            b.Property(x => x.Latitude).HasPrecision(9, 6);
            b.Property(x => x.Longitude).HasPrecision(9, 6);
            b.Property(x => x.Notes).HasMaxLength(500);
            b.HasIndex(x => new { x.EmployeeId, x.LogTime });
            b.HasOne(x => x.Employee).WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<HrisDailyAttendance>(b =>
        {
            b.ToTable("TRX_DailyAttendance");
            b.HasKey(x => x.Id);
            b.Property(x => x.AttendanceStatus).HasMaxLength(30).IsRequired();
            b.Property(x => x.Notes).HasMaxLength(500);
            b.HasIndex(x => new { x.EmployeeId, x.WorkDate }).IsUnique();
            b.HasIndex(x => new { x.CompanyId, x.WorkDate });
            b.HasOne(x => x.Employee).WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.Shift).WithMany().HasForeignKey(x => x.ShiftId).OnDelete(DeleteBehavior.Restrict);
            b.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<HrisOvertimeRequest>(b =>
        {
            b.ToTable("TRX_OvertimeRequest");
            b.HasKey(x => x.Id);
            b.Property(x => x.DocumentNumber).HasMaxLength(80).IsRequired();
            b.Property(x => x.DurationHours).HasPrecision(6, 2);
            b.Property(x => x.OvertimeType).HasMaxLength(30).IsRequired();
            b.Property(x => x.Reason).HasMaxLength(800).IsRequired();
            b.Property(x => x.SubmittedBy).HasMaxLength(180);
            b.Property(x => x.FinalizedBy).HasMaxLength(180);
            b.Property(x => x.StatusRemarks).HasMaxLength(1000);
            b.HasIndex(x => x.DocumentNumber).IsUnique();
            b.HasOne(x => x.Employee).WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
            b.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<HrisAttendanceCorrection>(b =>
        {
            b.ToTable("TRX_AttendanceCorrection");
            b.HasKey(x => x.Id);
            b.Property(x => x.DocumentNumber).HasMaxLength(80).IsRequired();
            b.Property(x => x.Reason).HasMaxLength(800).IsRequired();
            b.Property(x => x.SubmittedBy).HasMaxLength(180);
            b.Property(x => x.FinalizedBy).HasMaxLength(180);
            b.Property(x => x.StatusRemarks).HasMaxLength(1000);
            b.HasIndex(x => x.DocumentNumber).IsUnique();
            b.HasOne(x => x.Employee).WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
            b.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<HrisLeaveType>(b =>
        {
            b.ToTable("MST_LeaveType");
            b.HasKey(x => x.Id);
            b.Property(x => x.Code).HasMaxLength(40).IsRequired();
            b.Property(x => x.Name).HasMaxLength(150).IsRequired();
            b.Property(x => x.Category).HasMaxLength(40).IsRequired();
            b.Property(x => x.DefaultQuotaDays).HasPrecision(6, 2);
            b.HasIndex(x => x.Code).IsUnique();
            b.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<HrisLeavePolicy>(b =>
        {
            b.ToTable("MST_LeavePolicy");
            b.HasKey(x => x.Id);
            b.Property(x => x.QuotaDays).HasPrecision(6, 2);
            b.Property(x => x.MaxCarryForwardDays).HasPrecision(6, 2);
            b.HasIndex(x => new { x.CompanyId, x.LeaveTypeId }).IsUnique();
            b.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.LeaveType).WithMany().HasForeignKey(x => x.LeaveTypeId).OnDelete(DeleteBehavior.Restrict);
            b.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<HrisLeaveBalance>(b =>
        {
            b.ToTable("TRX_LeaveBalance");
            b.HasKey(x => x.Id);
            b.Property(x => x.Entitlement).HasPrecision(6, 2);
            b.Property(x => x.CarryForward).HasPrecision(6, 2);
            b.Property(x => x.Taken).HasPrecision(6, 2);
            b.Property(x => x.PendingReserved).HasPrecision(6, 2);
            b.Ignore(x => x.AvailableBalance);
            b.HasIndex(x => new { x.EmployeeId, x.LeaveTypeId, x.PeriodYear }).IsUnique();
            b.HasOne(x => x.Employee).WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.LeaveType).WithMany().HasForeignKey(x => x.LeaveTypeId).OnDelete(DeleteBehavior.Restrict);
            b.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<HrisLeaveLedger>(b =>
        {
            b.ToTable("TRX_LeaveLedger");
            b.HasKey(x => x.Id);
            b.Property(x => x.EntryType).HasMaxLength(40).IsRequired();
            b.Property(x => x.DaysDelta).HasPrecision(6, 2);
            b.Property(x => x.BalanceAfter).HasPrecision(6, 2);
            b.Property(x => x.Notes).HasMaxLength(500);
            b.Property(x => x.ActorName).HasMaxLength(150).IsRequired();
            b.HasIndex(x => new { x.LeaveBalanceId, x.CreatedAt });
            b.HasOne(x => x.LeaveBalance).WithMany().HasForeignKey(x => x.LeaveBalanceId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<HrisLeaveRequest>(b =>
        {
            b.ToTable("TRX_LeaveRequest");
            b.HasKey(x => x.Id);
            b.Property(x => x.DocumentNumber).HasMaxLength(80).IsRequired();
            b.Property(x => x.DayPortion).HasMaxLength(30).IsRequired();
            b.Property(x => x.TotalDays).HasPrecision(6, 2);
            b.Property(x => x.Reason).HasMaxLength(800).IsRequired();
            b.Property(x => x.AttachmentUrl).HasMaxLength(500);
            b.Property(x => x.SubmittedBy).HasMaxLength(180);
            b.Property(x => x.FinalizedBy).HasMaxLength(180);
            b.Property(x => x.StatusRemarks).HasMaxLength(1000);
            b.HasIndex(x => x.DocumentNumber).IsUnique();
            b.HasOne(x => x.Employee).WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.LeaveType).WithMany().HasForeignKey(x => x.LeaveTypeId).OnDelete(DeleteBehavior.Restrict);
            b.HasQueryFilter(x => !x.IsDeleted);
        });
    }
}
