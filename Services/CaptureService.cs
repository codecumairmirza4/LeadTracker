using System.ComponentModel.DataAnnotations;
using LeadTrack.Data;
using Microsoft.EntityFrameworkCore;

namespace LeadTrack.Services;

public sealed class CaptureInput
{
    [Required, StringLength(120)] public string Title { get; set; } = "";
    [Required, StringLength(400)] public string Description { get; set; } = "";
    [EnumDataType(typeof(CaptureStyle))] public CaptureStyle Style { get; set; }
    public int? DepartmentId { get; set; }
}

public sealed class EnquiryInput
{
    [Required, StringLength(120)] public string Name { get; set; } = "";
    [Required, EmailAddress, StringLength(191)] public string Email { get; set; } = "";
    [StringLength(40)] public string? Phone { get; set; }
    [StringLength(150)] public string? Company { get; set; }
    [StringLength(2000)] public string? Message { get; set; }
}

public sealed record PublicCapture(string Slug, string Title, string Description, CaptureStyle Style);
public sealed record CaptureSummary(CapturePage Page, int Submissions);

public sealed class CaptureService(IDbContextFactory<TrackerDb> factory, Access access)
{
    public async Task<List<CaptureSummary>> ListAsync()
    {
        await using var db = await factory.CreateDbContextAsync();
        var actor = await access.RequireAsync(db, leadership: true);
        return await Visible(db, actor).AsNoTracking().Include(p => p.Department)
            .OrderByDescending(p => p.CreatedAt)
            .Select(p => new CaptureSummary(p, db.Leads.Count(l => l.CapturePageId == p.CapturePageId))).ToListAsync();
    }

    public async Task SaveAsync(int? id, CaptureInput input)
    {
        Inputs.Validate(input);
        await using var db = await factory.CreateDbContextAsync();
        var actor = await access.RequireAsync(db, leadership: true);
        var destination = actor.IsAdmin ? input.DepartmentId : actor.DepartmentId
            ?? throw new WorkspaceException("Your account needs a department before you can publish a capture page.");
        if (destination is not null && !await db.Departments.AnyAsync(d => d.DepartmentId == destination))
            throw new WorkspaceException("Choose a valid department.");

        var page = id is null ? new CapturePage { Slug = Guid.NewGuid().ToString("N"), CreatedAt = DateTime.UtcNow,
            CreatedByUserId = actor.Id } : await FindAsync(db, actor, id.Value);
        page.Title = input.Title.Trim();
        page.Description = input.Description.Trim();
        page.Style = input.Style;
        page.DepartmentId = destination;
        if (id is null) db.CapturePages.Add(page);
        await db.SaveChangesAsync();
    }

    public async Task PublishAsync(int id, bool published)
    {
        await using var db = await factory.CreateDbContextAsync();
        var actor = await access.RequireAsync(db, leadership: true);
        var page = await FindAsync(db, actor, id);
        page.IsPublished = published;
        await db.SaveChangesAsync();
    }

    public async Task<PublicCapture?> PublicAsync(string slug)
    {
        await using var db = await factory.CreateDbContextAsync();
        return await db.CapturePages.AsNoTracking().Where(p => p.Slug == slug && p.IsPublished)
            .Select(p => new PublicCapture(p.Slug, p.Title, p.Description, p.Style)).SingleOrDefaultAsync();
    }

    public async Task<bool> ReceiveAsync(string slug, EnquiryInput input)
    {
        Inputs.Validate(input);
        await using var db = await factory.CreateDbContextAsync();
        var page = await db.CapturePages.AsNoTracking().SingleOrDefaultAsync(p => p.Slug == slug && p.IsPublished);
        if (page is null) return false;
        var sourceName = page.Style == CaptureStyle.WebsitePopup ? "Website" : "Social Media";
        var source = await db.LeadSources.SingleAsync(s => s.SourceName == sourceName);
        var stage = await db.LeadStatuses.SingleAsync(s => s.StatusName == "New");
        db.Leads.Add(new Lead
        {
            CapturePageId = page.CapturePageId, CreatedByUserId = page.CreatedByUserId,
            DepartmentId = page.DepartmentId, AdminReviewOnly = page.DepartmentId is null,
            FullName = input.Name.Trim(), Email = input.Email.Trim().ToLowerInvariant(),
            Phone = Inputs.Optional(input.Phone), Company = Inputs.Optional(input.Company), Notes = Inputs.Optional(input.Message),
            Priority = Priority.Normal, SourceId = source.SourceId, StatusId = stage.StatusId,
            CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();
        return true;
    }

    private static IQueryable<CapturePage> Visible(TrackerDb db, Actor actor) => db.CapturePages.Where(p =>
        actor.IsAdmin || (actor.DepartmentId != null && p.DepartmentId == actor.DepartmentId));

    private static async Task<CapturePage> FindAsync(TrackerDb db, Actor actor, int id) =>
        await Visible(db, actor).SingleOrDefaultAsync(p => p.CapturePageId == id)
        ?? throw new WorkspaceException("This capture page is unavailable.");
}
