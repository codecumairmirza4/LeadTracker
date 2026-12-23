using LeadTrack.Data;
using Microsoft.EntityFrameworkCore;

namespace LeadTrack.Services;

public sealed record ReportData(List<Lead> Leads, List<FollowUp> Tasks, List<Activity> Activities)
{
    public int Converted => Leads.Count(IsConverted);
    public int New => Leads.Count(l => l.Status.StatusName == "New");
    public int Open => Tasks.Count(t => t.Status == FollowUpStatus.Pending);
    public int Overdue => Tasks.Count(t => t.Status == FollowUpStatus.Pending && t.DueAt < DateTime.UtcNow);
    public decimal Revenue => RevenueOf(Leads);
    // Only converted leads count, so revenue left on a lead that moved to another stage is ignored.
    public static decimal RevenueOf(IEnumerable<Lead> leads) => leads.Where(IsConverted).Sum(l => l.Revenue ?? 0);
    private static bool IsConverted(Lead lead) => lead.Status.StatusName == "Converted";
    public double Conversion => Leads.Count == 0 ? 0 : 100.0 * Converted / Leads.Count;
}

public sealed class ReportService(IDbContextFactory<TrackerDb> factory, Access access)
{
    public Task<ReportData> DashboardAsync() => LoadAsync(false, null, null, 0, 0);

    public Task<ReportData> ReportAsync(DateTime? from, DateTime? through, int source, int owner) =>
        LoadAsync(true, from, through, source, owner);

    private async Task<ReportData> LoadAsync(bool report, DateTime? from, DateTime? through, int source, int owner)
    {
        await using var db = await factory.CreateDbContextAsync();
        var actor = await access.RequireAsync(db, leadership: report);
        var scope = actor.Leads(db);
        if (from is not null)
        {
            var start = WorkTime.Utc(from.Value.Date);
            scope = scope.Where(l => l.CreatedAt >= start);
        }
        if (through is not null)
        {
            var end = WorkTime.Utc(through.Value.Date.AddDays(1));
            scope = scope.Where(l => l.CreatedAt < end);
        }
        if (source != 0) scope = scope.Where(l => l.SourceId == source);
        if (owner != 0) scope = scope.Where(l => l.AssignedToUserId == owner);
        var ids = scope.Select(l => l.LeadId);
        var leads = await scope.AsNoTracking().Include(l => l.Status).Include(l => l.Source)
            .Include(l => l.AssignedTo).OrderByDescending(l => l.CreatedAt).ToListAsync();
        var tasks = await actor.Tasks(db).AsNoTracking().Where(t => ids.Contains(t.LeadId))
            .Include(t => t.Lead).OrderBy(t => t.DueAt).ToListAsync();
        var activities = await db.Activities.AsNoTracking().Where(a => ids.Contains(a.LeadId))
            .Include(a => a.Lead).Include(a => a.User).OrderByDescending(a => a.CreatedAt).Take(6).ToListAsync();
        return new(leads, tasks, activities);
    }
}
