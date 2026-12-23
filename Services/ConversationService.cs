using LeadTrack.Data;
using Microsoft.EntityFrameworkCore;

namespace LeadTrack.Services;

public sealed class ConversationService(IDbContextFactory<TrackerDb> factory, Access access)
{
    public async Task<List<Conversation>> ListAsync(long leadId)
    {
        await using var db = await factory.CreateDbContextAsync();
        await CheckLeadAsync(db, leadId);
        return await db.Conversations.AsNoTracking().Where(c => c.LeadId == leadId)
            .Include(c => c.Messages.OrderBy(m => m.CreatedAt)).ThenInclude(m => m.Sender)
            .OrderByDescending(c => c.CreatedAt).ToListAsync();
    }

    public async Task<long> CreateAsync(long leadId)
    {
        await using var db = await factory.CreateDbContextAsync();
        await CheckLeadAsync(db, leadId);
        var conversation = new Conversation { LeadId = leadId, CreatedAt = DateTime.UtcNow };
        db.Conversations.Add(conversation);
        await db.SaveChangesAsync();
        return conversation.ConversationId;
    }

    public async Task SaveMessageAsync(long leadId, long id, MessageType type, string body)
    {
        if (string.IsNullOrWhiteSpace(body) || body.Length > 4000 || !Enum.IsDefined(type))
            throw new WorkspaceException("Enter a message of up to 4,000 characters.");
        await using var db = await factory.CreateDbContextAsync();
        var actor = await CheckLeadAsync(db, leadId);
        var conversation = await FindAsync(db, leadId, id);
        if (conversation.Status == ConversationStatus.Closed)
            throw new WorkspaceException("Reopen this conversation to add a message.");
        db.Messages.Add(new Message { ConversationId = id, MessageType = type,
            SenderUserId = type == MessageType.Team ? actor.Id : null, Body = body.Trim(), CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();
    }

    public async Task ToggleAsync(long leadId, long id)
    {
        await using var db = await factory.CreateDbContextAsync();
        await CheckLeadAsync(db, leadId);
        var conversation = await FindAsync(db, leadId, id);
        conversation.Status = conversation.Status == ConversationStatus.Open ? ConversationStatus.Closed : ConversationStatus.Open;
        await db.SaveChangesAsync();
    }

    private async Task<Actor> CheckLeadAsync(TrackerDb db, long leadId)
    {
        var actor = await access.RequireAsync(db);
        if (await LeadService.FindVisibleAsync(db, actor, leadId) is null)
            throw new WorkspaceException("This lead is unavailable.");
        return actor;
    }

    private static async Task<Conversation> FindAsync(TrackerDb db, long leadId, long id) =>
        await db.Conversations.SingleOrDefaultAsync(c => c.LeadId == leadId && c.ConversationId == id)
        ?? throw new WorkspaceException("This conversation is unavailable.");
}
