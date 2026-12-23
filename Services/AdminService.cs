using LeadTrack.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace LeadTrack.Services;

public sealed class AdminService(IDbContextFactory<TrackerDb> factory, Access access, IPasswordHasher<User> passwords)
{
    public async Task<(Actor Actor, List<User> Users, List<Role> Roles, List<Department> Departments)> EmployeesAsync()
    {
        await using var db = await factory.CreateDbContextAsync();
        var actor = await access.RequireAsync(db, admin: true);
        var users = await db.Users.AsNoTracking().OrderBy(u => u.FullName).Select(u => new User
        {
            UserId = u.UserId, RoleId = u.RoleId, Role = u.Role, FullName = u.FullName,
            Email = u.Email, Phone = u.Phone, IsActive = u.IsActive, Department = u.Department, DepartmentId = u.DepartmentId
        }).ToListAsync();
        return (actor, users, await db.Roles.AsNoTracking().OrderBy(r => r.RoleId).ToListAsync(),
            await db.Departments.AsNoTracking().OrderBy(d => d.Name).ToListAsync());
    }

    public async Task SaveEmployeeAsync(int? id, EmployeeInput input)
    {
        Inputs.Validate(input);
        await using var db = await factory.CreateDbContextAsync();
        var actor = await access.RequireAsync(db, admin: true);
        var role = await db.Roles.FindAsync(input.RoleId) ?? throw new WorkspaceException("Choose an account role.");
        var email = input.Email.Trim().ToLowerInvariant();
        if (await db.Users.AnyAsync(u => u.Email == email && u.UserId != id))
            throw new WorkspaceException("This email address is already in use.");
        var user = id is null ? new User() :
            await db.Users.FindAsync(id) ?? throw new WorkspaceException("This account is unavailable.");
        if (user.UserId == actor.Id && (!input.IsActive || role.RoleName != Roles.Admin))
            throw new WorkspaceException("Your own administrator account must stay active.");
        if (id is null && string.IsNullOrWhiteSpace(input.Password))
            throw new WorkspaceException("Choose a password of at least 10 characters.");
        var department = role.RoleName == Roles.Admin ? null : input.DepartmentId;
        if (role.RoleName != Roles.Admin && (department is null || !await db.Departments.AnyAsync(d => d.DepartmentId == department)))
            throw new WorkspaceException("Choose a department for this manager or employee.");
        if (id is int existingId && (user.DepartmentId != department || user.RoleId != role.RoleId) &&
            await db.Leads.AnyAsync(l => l.AssignedToUserId == existingId && l.ArchivedAt == null))
            throw new WorkspaceException("Reassign this employee's active leads before changing their department or role.");
        if (id is int deactivatedId && user.IsActive && !input.IsActive &&
            await db.Leads.AnyAsync(l => l.AssignedToUserId == deactivatedId && l.ArchivedAt == null))
            throw new WorkspaceException("Reassign this employee's active leads before deactivating their account.");
        user.FullName = input.FullName.Trim();
        user.Email = email;
        user.Phone = Inputs.Optional(input.Phone);
        user.Role = role;
        user.DepartmentId = department;
        user.IsActive = input.IsActive;
        if (!string.IsNullOrWhiteSpace(input.Password))
            user.PasswordHash = passwords.HashPassword(user, input.Password);
        if (id is null) db.Users.Add(user);
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException e) when (e.InnerException is MySql.Data.MySqlClient.MySqlException { Number: 1062 })
        {
            throw new WorkspaceException("This email address is already in use.");
        }
    }

    public async Task<List<DepartmentSummary>> DepartmentsAsync()
    {
        await using var db = await factory.CreateDbContextAsync();
        await access.RequireAsync(db, admin: true);
        return await db.Departments.AsNoTracking().OrderBy(d => d.Name).Select(d => new DepartmentSummary(d.DepartmentId, d.Name,
            db.Users.Count(u => u.DepartmentId == d.DepartmentId && u.IsActive && u.Role.RoleName == Roles.Manager),
            db.Users.Count(u => u.DepartmentId == d.DepartmentId && u.IsActive && u.Role.RoleName == Roles.Employee),
            db.Leads.Count(l => l.DepartmentId == d.DepartmentId && l.ArchivedAt == null))).ToListAsync();
    }

    public async Task SaveDepartmentAsync(int? id, string name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > 100)
            throw new WorkspaceException("Enter a department name of up to 100 characters.");
        await using var db = await factory.CreateDbContextAsync();
        await access.RequireAsync(db, admin: true);
        var department = id is null ? new Department() :
            await db.Departments.FindAsync(id) ?? throw new WorkspaceException("This department is unavailable.");
        department.Name = name.Trim();
        if (id is null) db.Departments.Add(department);
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException e) when (e.InnerException is MySql.Data.MySqlClient.MySqlException { Number: 1062 })
        {
            throw new WorkspaceException("A department with this name already exists.");
        }
    }

    public async Task<CompanySettings> SettingsAsync()
    {
        await using var db = await factory.CreateDbContextAsync();
        await access.RequireAsync(db);
        return await db.CompanySettings.AsNoTracking().FirstAsync();
    }

    public async Task SaveSettingsAsync(string name, string? logo)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > 120)
            throw new WorkspaceException("Enter a company name of up to 120 characters.");
        logo = Inputs.Optional(logo);
        if (logo is not null && (logo.Length > 500 ||
            !Uri.TryCreate(logo, UriKind.Absolute, out var url) || url.Scheme != Uri.UriSchemeHttps))
            throw new WorkspaceException("Use an HTTPS image URL for the logo.");
        await using var db = await factory.CreateDbContextAsync();
        await access.RequireAsync(db, admin: true);
        var settings = await db.CompanySettings.FirstAsync();
        settings.CompanyName = name.Trim();
        settings.LogoPath = logo;
        await db.SaveChangesAsync();
    }
}

public sealed record DepartmentSummary(int Id, string Name, int Heads, int Employees, int Leads);
