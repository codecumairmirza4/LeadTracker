using LeadTrack.Data;
using Microsoft.EntityFrameworkCore;

namespace LeadTrack.Services;

public interface ILeadReader
{
    Task<LeadOptions> OptionsAsync();
    Task<List<Lead>> ListAsync(string? search = null, int status = 0, int source = 0, int owner = 0,
        string? queue = null, int department = 0);
    Task<LeadDetail> DetailAsync(long id);
}

public interface ILeadWriter
{
    Task<long> SaveAsync(long? id, LeadInput input);
    Task MoveAsync(long id, int status);
    Task ArchiveAsync(long id);
    Task LogAsync(long id, ActivityType type, string outcome, string? notes);
    Task RouteAsync(long id, int departmentId);
    Task AssignAsync(long id, int? ownerId);
}

public sealed record LeadOptions(Actor Actor, List<LeadSource> Sources, List<LeadStatus> Statuses, List<User> Owners,
    List<Department> Departments);
public sealed record LeadDetail(Lead Lead, List<Activity> Activities, List<FollowUp> Tasks);

public sealed class LeadService(IDbContextFactory<TrackerDb> factory, Access access) : ILeadReader, ILeadWriter
{
    public async Task<LeadOptions> OptionsAsync()
    {
        await using var db = await factory.CreateDbContextAsync();
        var actor = await access.RequireAsync(db);
        var owners = await actor.Employees(db).AsNoTracking()
            .OrderBy(u => u.FullName).Select(u => new User { UserId = u.UserId, FullName = u.FullName, DepartmentId = u.DepartmentId }).ToListAsync();
        var departments = await db.Departments.AsNoTracking().Where(d => actor.IsAdmin || d.DepartmentId == actor.DepartmentId)
            .OrderBy(d => d.Name).ToListAsync();
        return new(actor, await db.LeadSources.AsNoTracking().OrderBy(s => s.SourceName).ToListAsync(),
            await db.LeadStatuses.AsNoTracking().OrderBy(s => s.SortOrder).ToListAsync(), owners, departments);
    }

    public async Task<List<Lead>> ListAsync(string? search = null, int status = 0, int source = 0, int owner = 0,
        string? queue = null, int department = 0)
    {
        await using var db = await factory.CreateDbContextAsync();
        var actor = await access.RequireAsync(db);
        var query = actor.Leads(db).AsNoTracking();
        var blind = actor.LeadsTeam && !actor.IsAdmin && queue == "shared";
        if (queue == "shared" && actor.LeadsTeam)
            query = db.Leads.AsNoTracking().Where(l => l.ArchivedAt == null && l.DepartmentId == null && !l.AdminReviewOnly);
        if (queue == "review" && actor.IsAdmin)
            query = query.Where(l => l.DepartmentId == null && l.AdminReviewOnly);
        if (department != 0 && actor.IsAdmin) query = query.Where(l => l.DepartmentId == department);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(l => l.FullName.Contains(term) || (l.Company != null && l.Company.Contains(term)) ||
                (!blind && ((l.Email != null && l.Email.Contains(term)) || (l.Phone != null && l.Phone.Contains(term)))));
        }
        if (status != 0) query = query.Where(l => l.StatusId == status);
        if (source != 0) query = query.Where(l => l.SourceId == source);
        if (owner != 0) query = query.Where(l => l.AssignedToUserId == owner);
        if (blind)
            return await query.OrderByDescending(l => l.UpdatedAt).Select(l => new Lead
            {
                LeadId = l.LeadId, FullName = l.FullName, Company = l.Company, Status = l.Status,
                Source = l.Source, Priority = l.Priority
            }).ToListAsync();
        return await WithReferences(query).OrderByDescending(l => l.UpdatedAt).ToListAsync();
    }

    public async Task<LeadDetail> DetailAsync(long id)
    {
        await using var db = await factory.CreateDbContextAsync();
        var actor = await access.RequireAsync(db);
        var lead = await WithReferences(actor.Leads(db).AsNoTracking()).SingleOrDefaultAsync(l => l.LeadId == id)
            ?? throw new WorkspaceException("This lead is unavailable.");
        var activities = await db.Activities.AsNoTracking().Include(a => a.User)
            .Where(a => a.LeadId == id).OrderByDescending(a => a.CreatedAt).ToListAsync();
        var tasks = await actor.Tasks(db).AsNoTracking().Include(t => t.AssignedTo)
            .Where(t => t.LeadId == id).OrderBy(t => t.DueAt).ToListAsync();
        return new(lead, activities, tasks);
    }

    public async Task<long> SaveAsync(long? id, LeadInput input)
    {
        await using var db = await factory.CreateDbContextAsync();
        var actor = await access.RequireAsync(db);
        var now = DateTime.UtcNow;
        Lead lead;
        if (id is null)
        {
            if (!actor.LeadsTeam) throw new WorkspaceException("Only administrators and managers can add leads.");
            if (!actor.IsAdmin && actor.DepartmentId is null)
                throw new WorkspaceException("Your account needs a department before you can add leads.");
            lead = new Lead { CreatedAt = now, CreatedByUserId = actor.Id, DepartmentId = actor.DepartmentId };
            db.Leads.Add(lead);
        }
        else
            lead = await FindAsync(db, actor, id.Value);

        if (actor.LeadsTeam)
        {
            Inputs.Validate(input);
            if (!await db.LeadSources.AnyAsync(s => s.SourceId == input.SourceId))
                throw new WorkspaceException("Choose a lead source.");
            lead.FullName = input.FullName.Trim();
            lead.Company = Inputs.Optional(input.Company);
            lead.Email = Inputs.Optional(input.Email);
            lead.Phone = Inputs.Optional(input.Phone);
            lead.SourceId = input.SourceId;
            lead.Priority = input.Priority;
            lead.EstimatedValue = input.EstimatedValue;
            lead.Revenue = input.Revenue;
        }
        if (input.Notes?.Length > 4000) throw new WorkspaceException("Keep notes within 4,000 characters.");
        lead.Notes = Inputs.Optional(input.Notes);
        await SetStatusAsync(db, actor, lead, input.StatusId);
        lead.UpdatedAt = now;
        await CommitAsync(db);
        return lead.LeadId;
    }

    public async Task MoveAsync(long id, int status)
    {
        await using var db = await factory.CreateDbContextAsync();
        var actor = await access.RequireAsync(db);
        var lead = await FindAsync(db, actor, id);
        await SetStatusAsync(db, actor, lead, status);
        await CommitAsync(db);
    }

    public async Task ArchiveAsync(long id)
    {
        await using var db = await factory.CreateDbContextAsync();
        var actor = await access.RequireAsync(db, leadership: true);
        var lead = await FindAsync(db, actor, id);
        lead.ArchivedAt = DateTime.UtcNow;
        await CommitAsync(db);
    }

    public async Task LogAsync(long id, ActivityType type, string outcome, string? notes)
    {
        if (string.IsNullOrWhiteSpace(outcome) || outcome.Length > 150 || notes?.Length > 4000 ||
            type is not (ActivityType.Call or ActivityType.Email or ActivityType.Meeting or ActivityType.Note))
            throw new WorkspaceException("Enter a valid activity type and a short outcome.");
        await using var db = await factory.CreateDbContextAsync();
        var actor = await access.RequireAsync(db);
        var lead = await FindAsync(db, actor, id);
        lead.UpdatedAt = DateTime.UtcNow;
        db.Activities.Add(new Activity { Lead = lead, UserId = actor.Id, ActivityType = type,
            Outcome = outcome.Trim(), Notes = Inputs.Optional(notes), CreatedAt = lead.UpdatedAt });
        await CommitAsync(db);
    }

    public async Task RouteAsync(long id, int departmentId)
    {
        await using var db = await factory.CreateDbContextAsync();
        var actor = await access.RequireAsync(db, leadership: true);
        if (!actor.IsAdmin && actor.DepartmentId != departmentId)
            throw new WorkspaceException("You can only claim leads for your own department.");
        var lead = await db.Leads.SingleOrDefaultAsync(l => l.LeadId == id && l.ArchivedAt == null &&
            (actor.IsAdmin || (l.DepartmentId == null && !l.AdminReviewOnly)))
            ?? throw new WorkspaceException("This lead is unavailable for routing.");
        var department = await db.Departments.FindAsync(departmentId)
            ?? throw new WorkspaceException("Choose a department.");
        if (lead.DepartmentId == departmentId) return;
        lead.DepartmentId = departmentId;
        lead.AdminReviewOnly = false;
        lead.AssignedToUserId = null;
        await ReassignPendingAsync(db, id, actor.Id);
        RecordAssignment(db, lead, actor, $"Routed to {department.Name}", ActivityType.DepartmentRouted);
        await CommitAsync(db);
    }

    public async Task AssignAsync(long id, int? ownerId)
    {
        await using var db = await factory.CreateDbContextAsync();
        var actor = await access.RequireAsync(db, leadership: true);
        var lead = await FindAsync(db, actor, id);
        if (lead.DepartmentId is null) throw new WorkspaceException("Route this lead to a department first.");
        if (lead.AssignedToUserId == ownerId) return;
        var employee = ownerId is null ? null : await actor.Employees(db)
            .SingleOrDefaultAsync(u => u.UserId == ownerId && u.DepartmentId == lead.DepartmentId);
        if (ownerId is not null && employee is null)
            throw new WorkspaceException("Choose an active marketing employee from this department.");
        lead.AssignedToUserId = ownerId;
        await ReassignPendingAsync(db, id, ownerId ?? actor.Id);
        RecordAssignment(db, lead, actor, employee is null ? "Employee assignment removed" : $"Assigned to {employee.FullName}",
            ActivityType.EmployeeAssigned);
        await CommitAsync(db);
    }

    private static async Task ReassignPendingAsync(TrackerDb db, long id, int assignee)
    {
        var tasks = await db.FollowUps.Where(t => t.LeadId == id && t.Status == FollowUpStatus.Pending).ToListAsync();
        foreach (var task in tasks) task.AssignedToUserId = assignee;
    }

    private static void RecordAssignment(TrackerDb db, Lead lead, Actor actor, string outcome, ActivityType type)
    {
        lead.UpdatedAt = DateTime.UtcNow;
        db.Activities.Add(new Activity { Lead = lead, UserId = actor.Id, ActivityType = type,
            Outcome = outcome, CreatedAt = lead.UpdatedAt });
    }

    private static async Task CommitAsync(TrackerDb db)
    {
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateConcurrencyException)
        {
            throw new WorkspaceException("This lead was routed, reassigned, or archived. Refresh and try again.");
        }
    }

    internal static Task<Lead?> FindVisibleAsync(TrackerDb db, Actor actor, long id) =>
        actor.Leads(db).SingleOrDefaultAsync(l => l.LeadId == id);

    private static async Task<Lead> FindAsync(TrackerDb db, Actor actor, long id) =>
        await FindVisibleAsync(db, actor, id) ?? throw new WorkspaceException("This lead is unavailable.");

    private static IQueryable<Lead> WithReferences(IQueryable<Lead> query) =>
        query.Include(l => l.Source).Include(l => l.Status).Include(l => l.AssignedTo)
            .Include(l => l.Department).Include(l => l.CapturePage);

    private static async Task SetStatusAsync(TrackerDb db, Actor actor, Lead lead, int nextId)
    {
        if (nextId == lead.StatusId) return;
        var next = await db.LeadStatuses.FindAsync(nextId) ?? throw new WorkspaceException("Choose a valid stage.");
        if (lead.LeadId != 0)
        {
            var previous = await db.LeadStatuses.FindAsync(lead.StatusId);
            db.Activities.Add(new Activity { Lead = lead, UserId = actor.Id, ActivityType = ActivityType.StatusChanged,
                Outcome = $"Moved from {previous?.StatusName} to {next.StatusName}", CreatedAt = DateTime.UtcNow });
        }
        lead.StatusId = nextId;
        lead.UpdatedAt = DateTime.UtcNow;
    }
}
