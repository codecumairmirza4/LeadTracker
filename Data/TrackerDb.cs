using Microsoft.EntityFrameworkCore;

namespace LeadTrack.Data;

public sealed class TrackerDb(DbContextOptions<TrackerDb> options) : DbContext(options)
{
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<User> Users => Set<User>();
    public DbSet<Lead> Leads => Set<Lead>();
    public DbSet<LeadSource> LeadSources => Set<LeadSource>();
    public DbSet<LeadStatus> LeadStatuses => Set<LeadStatus>();
    public DbSet<Activity> Activities => Set<Activity>();
    public DbSet<FollowUp> FollowUps => Set<FollowUp>();
    public DbSet<Conversation> Conversations => Set<Conversation>();
    public DbSet<Message> Messages => Set<Message>();
    public DbSet<CompanySettings> CompanySettings => Set<CompanySettings>();
    public DbSet<Department> Departments => Set<Department>();
    public DbSet<CapturePage> CapturePages => Set<CapturePage>();

    protected override void OnModelCreating(ModelBuilder m)
    {
        m.Entity<LeadSource>().HasKey(x => x.SourceId);
        m.Entity<LeadStatus>().HasKey(x => x.StatusId);
        m.Entity<CompanySettings>().HasKey(x => x.SettingsId);
        m.Entity<Role>().HasIndex(x => x.RoleName).IsUnique();
        m.Entity<Department>().HasIndex(x => x.Name).IsUnique();
        m.Entity<CapturePage>().HasIndex(x => x.Slug).IsUnique();
        m.Entity<CapturePage>().Property(x => x.Style).HasConversion<string>().HasMaxLength(20);
        m.Entity<User>().HasIndex(x => x.Email).IsUnique();
        m.Entity<LeadSource>().HasIndex(x => x.SourceName).IsUnique();
        m.Entity<LeadStatus>().HasIndex(x => x.StatusName).IsUnique();
        m.Entity<Lead>().HasIndex(x => new { x.AssignedToUserId, x.ArchivedAt });
        m.Entity<Lead>().HasIndex(x => new { x.DepartmentId, x.ArchivedAt });
        m.Entity<Lead>().Property(x => x.DepartmentId).IsConcurrencyToken();
        m.Entity<Lead>().Property(x => x.AssignedToUserId).IsConcurrencyToken();
        m.Entity<Lead>().Property(x => x.ArchivedAt).IsConcurrencyToken();
        m.Entity<FollowUp>().HasIndex(x => new { x.Status, x.DueAt });
        m.Entity<Lead>().HasOne(x => x.CreatedBy).WithMany().HasForeignKey(x => x.CreatedByUserId);
        m.Entity<Lead>().HasOne(x => x.AssignedTo).WithMany().HasForeignKey(x => x.AssignedToUserId);
        m.Entity<FollowUp>().HasOne(x => x.AssignedTo).WithMany().HasForeignKey(x => x.AssignedToUserId);
        m.Entity<Message>().HasOne(x => x.Sender).WithMany().HasForeignKey(x => x.SenderUserId);
        m.Entity<Lead>().Property(x => x.Priority).HasConversion<string>().HasMaxLength(20);
        m.Entity<FollowUp>().Property(x => x.Priority).HasConversion<string>().HasMaxLength(20);
        m.Entity<FollowUp>().Property(x => x.Status).HasConversion<string>().HasMaxLength(20).IsConcurrencyToken();
        m.Entity<Activity>().Property(x => x.ActivityType).HasConversion<string>().HasMaxLength(30);
        m.Entity<Conversation>().Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        m.Entity<Message>().Property(x => x.MessageType).HasConversion<string>().HasMaxLength(20);
        foreach (var fk in m.Model.GetEntityTypes().SelectMany(x => x.GetForeignKeys()))
            fk.DeleteBehavior = DeleteBehavior.Restrict;
    }
}
