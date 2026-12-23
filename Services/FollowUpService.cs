using LeadTrack.Data;
using Microsoft.EntityFrameworkCore;

namespace LeadTrack.Services;

public sealed class FollowUpService(IDbContextFactory<TrackerDb> factory, Access access)
{
    public async Task<List<FollowUp>> ListAsync()
    {
        await using var db = await factory.CreateDbContextAsync();
        var actor = await access.RequireAsync(db);
        return await actor.Tasks(db).AsNoTracking().Include(t => t.Lead).Include(t => t.AssignedTo)
            .OrderBy(t => t.DueAt).ToListAsync();
    }

    public async Task SaveAsync(long? id, TaskInput input)
    {
        Inputs.Validate(input);
        await using var db = await factory.CreateDbContextAsync();
        var actor = await access.RequireAsync(db);
        var lead = await LeadService.FindVisibleAsync(db, actor, input.LeadId)
            ?? throw new WorkspaceException("Choose a lead you can access.");
        var owner = actor.LeadsTeam ? input.OwnerId : actor.Id;
        if (owner == 0)
            owner = await actor.Employees(db).AnyAsync(u => u.UserId == lead.AssignedToUserId && u.DepartmentId == lead.DepartmentId)
                ? lead.AssignedToUserId!.Value : actor.Id;
        var task = id is null ? new FollowUp() : await FindAsync(db, actor, id.Value);
        if (task.Status == FollowUpStatus.Completed)
            throw new WorkspaceException("This follow-up is already completed.");
        if (owner != actor.Id && (owner != lead.AssignedToUserId ||
            !await actor.Employees(db).AnyAsync(u => u.UserId == owner && u.DepartmentId == lead.DepartmentId)))
            throw new WorkspaceException("Choose the lead's assigned employee or yourself.");

        task.LeadId = lead.LeadId;
        task.AssignedToUserId = owner;
        task.Title = input.Title.Trim();
        task.Description = Inputs.Optional(input.Description);
        task.DueAt = WorkTime.Utc(input.DueAt!.Value);
        task.Priority = input.Priority;
        if (id is null) db.FollowUps.Add(task);
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new WorkspaceException("This follow-up has changed. Refresh the list before editing it.");
        }
    }

    public async Task CompleteAsync(long id)
    {
        await using var db = await factory.CreateDbContextAsync();
        var actor = await access.RequireAsync(db);
        var task = await FindAsync(db, actor, id);
        if (task.Status == FollowUpStatus.Completed) return;
        task.Status = FollowUpStatus.Completed;
        task.CompletedAt = DateTime.UtcNow;
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            // Another request completed this task before our update.
        }
    }

    private static async Task<FollowUp> FindAsync(TrackerDb db, Actor actor, long id) =>
        await actor.Tasks(db).SingleOrDefaultAsync(t => t.FollowUpId == id)
        ?? throw new WorkspaceException("This follow-up is unavailable.");
}
