using System.Security.Claims;
using LeadTrack.Data;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.EntityFrameworkCore;

namespace LeadTrack.Services;

public sealed record Actor(int Id, string Name, string Role, int? DepartmentId, string? DepartmentName)
{
    public bool IsAdmin => Role == Roles.Admin;
    public bool LeadsTeam => IsAdmin || Role == Roles.Manager;

    public IQueryable<Lead> Leads(TrackerDb db) => db.Leads.Where(l =>
        l.ArchivedAt == null && (IsAdmin || (DepartmentId != null && l.DepartmentId == DepartmentId &&
        (LeadsTeam || l.AssignedToUserId == Id))));

    public IQueryable<User> Employees(TrackerDb db) => db.Users.Where(u =>
        u.IsActive && u.Role.RoleName == Roles.Employee && (IsAdmin ||
        (DepartmentId != null && u.DepartmentId == DepartmentId && (LeadsTeam || u.UserId == Id))));

    public IQueryable<FollowUp> Tasks(TrackerDb db) => db.FollowUps.Where(t =>
        t.Lead.ArchivedAt == null &&
        (IsAdmin || (DepartmentId != null && t.Lead.DepartmentId == DepartmentId &&
        (LeadsTeam || (t.AssignedToUserId == Id && t.Lead.AssignedToUserId == Id)))));
}

public sealed class WorkspaceException(string message) : Exception(message);

public sealed class Access(AuthenticationStateProvider authentication)
{
    public async Task<Actor> RequireAsync(TrackerDb db, bool leadership = false, bool admin = false)
    {
        var principal = (await authentication.GetAuthenticationStateAsync()).User;
        var account = await FindAccountAsync(db, principal);
        if (account is null)
            throw new WorkspaceException("Your session has changed. Sign in again to continue.");
        var actor = new Actor(account.UserId, account.FullName, account.Role.RoleName,
            account.DepartmentId, account.Department?.Name);
        if ((leadership && !actor.LeadsTeam) || (admin && !actor.IsAdmin))
            throw new WorkspaceException("You do not have access to this action.");
        return actor;
    }

    public static Task<User?> FindAccountAsync(TrackerDb db, ClaimsPrincipal principal)
    {
        if (!int.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var id))
            return Task.FromResult<User?>(null);
        var role = principal.FindFirstValue(ClaimTypes.Role);
        return db.Users.AsNoTracking().Include(u => u.Role).Include(u => u.Department)
            .SingleOrDefaultAsync(u => u.UserId == id && u.IsActive && u.Role.RoleName == role);
    }
}
