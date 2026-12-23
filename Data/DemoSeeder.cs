using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace LeadTrack.Data;

public static class DemoSeeder
{
    public static async Task InitializeAsync(TrackerDb db, bool demo)
    {
        await db.Database.EnsureCreatedAsync();
        await DepartmentUpgrade.ApplyAsync(db);
        if (!await db.Roles.AnyAsync()) await InitializeBaseAsync(db, demo);
        await InitializeDepartmentsAsync(db, demo);
    }

    private static async Task InitializeBaseAsync(TrackerDb db, bool demo)
    {
        await using var tx = await db.Database.BeginTransactionAsync();
        var roles = new[] { Roles.Admin, Roles.Manager, Roles.Employee }
            .Select(name => new Role { RoleName = name }).ToArray();
        var statuses = new[] { "New", "Contacted", "Qualified", "Converted", "Lost" }
            .Select((name, i) => new LeadStatus { StatusName = name, SortOrder = i }).ToArray();
        var sources = new[] { "Website", "Referral", "Social Media", "Campaign", "Event" }
            .Select(name => new LeadSource { SourceName = name }).ToArray();
        db.AddRange(roles);
        db.AddRange(statuses);
        db.AddRange(sources);
        db.CompanySettings.Add(new CompanySettings { CompanyName = "LeadTrack" });
        if (demo) AddSampleData(db, roles, statuses, sources);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }

    private static async Task InitializeDepartmentsAsync(TrackerDb db, bool demo)
    {
        if (await db.Departments.AnyAsync()) return;
        var staff = await db.Users.Include(u => u.Role).Where(u => u.Role.RoleName != Roles.Admin).ToListAsync();
        if (!demo && staff.Count == 0) return;

        await using var tx = await db.Database.BeginTransactionAsync();
        var digital = new Department { Name = demo ? "Digital Marketing" : "General Marketing" };
        db.Departments.Add(digital);
        var field = demo ? new Department { Name = "Field Marketing" } : digital;
        if (demo) db.Departments.Add(field);
        foreach (var user in staff)
            user.Department = user.Email == "noor@leadtrack.demo" ? field : digital;

        if (demo)
        {
            var role = await db.Roles.SingleAsync(r => r.RoleName == Roles.Manager);
            var hasher = new PasswordHasher<User>();
            foreach (var (name, email, dept) in new[]
            {
                ("Sana Javed", "manager2@leadtrack.demo", digital),
                ("Omar Qureshi", "fieldmanager@leadtrack.demo", field)
            })
            {
                if (await db.Users.AnyAsync(u => u.Email == email)) continue;
                var user = new User { FullName = name, Email = email, Role = role, Department = dept };
                user.PasswordHash = hasher.HashPassword(user, "LeadTrack!2026");
                db.Users.Add(user);
            }
        }
        await db.SaveChangesAsync();
        var ownedLeads = await db.Leads.Include(l => l.AssignedTo).ThenInclude(u => u!.Role)
            .Where(l => l.DepartmentId == null && l.AssignedToUserId != null).ToListAsync();
        foreach (var lead in ownedLeads)
        {
            lead.DepartmentId = lead.AssignedTo?.DepartmentId ?? digital.DepartmentId;
            if (lead.AssignedTo?.Role.RoleName != Roles.Employee) lead.AssignedToUserId = null;
        }

        if (demo)
        {
            var admin = await db.Users.SingleOrDefaultAsync(u => u.Email == "admin@leadtrack.demo");
            var manager = await db.Users.SingleOrDefaultAsync(u => u.Email == "manager@leadtrack.demo");
            if (admin is not null)
            {
                var source = await db.LeadSources.SingleAsync(s => s.SourceName == "Referral");
                var stage = await db.LeadStatuses.SingleAsync(s => s.StatusName == "New");
                db.Leads.Add(new Lead { FullName = "Iman Sheikh", Company = "Juniper & Finch", Email = "iman@example.test",
                    Source = source, Status = stage, CreatedBy = admin, Priority = Priority.Normal,
                    CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow });
                db.CapturePages.Add(new CapturePage { Slug = "general-website", Title = "Request a marketing consultation",
                    Description = "Tell us what you're working on and our team will get in touch.",
                    Style = CaptureStyle.WebsitePopup, CreatedBy = admin, CreatedAt = DateTime.UtcNow });
            }
            if (manager is not null)
                db.CapturePages.Add(new CapturePage { Slug = "digital-social", Title = "Get a digital campaign plan",
                    Description = "Leave your details to hear from the Digital Marketing team about a campaign for your business.",
                    Style = CaptureStyle.SocialAd, CreatedBy = manager, Department = digital, CreatedAt = DateTime.UtcNow });
        }
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }

    private static void AddSampleData(TrackerDb db, Role[] roles, LeadStatus[] statuses, LeadSource[] sources)
    {
        var people = new[]
        {
            ("Ayesha Malik", "admin", roles[0]), ("Usman Tariq", "manager", roles[1]),
            ("Sara Iqbal", "employee", roles[2]), ("Hamza Khan", "hamza", roles[2]),
            ("Noor Fatima", "noor", roles[2])
        };
        var hasher = new PasswordHasher<User>();
        var users = people.Select(person =>
        {
            var user = new User { FullName = person.Item1, Email = person.Item2 + "@leadtrack.demo", Role = person.Item3 };
            user.PasswordHash = hasher.HashPassword(user, "LeadTrack!2026");
            return user;
        }).ToArray();
        db.Users.AddRange(users);
        var samples = new[]
        {
            ("Sara Ahmed", "Nexora Technologies", 0, 2, 5400m), ("Bilal Khan", "OptiTech", 1, 1, 3200m),
            ("Fatima Noor", "DataCore", 3, 0, 6800m), ("Hassan Ali", "Nova Labs", 2, 2, 2400m),
            ("Maham Sajid", "CloudWare", 0, 0, 4700m), ("Ali Raza", "TechNova", 1, 3, 5200m),
            ("Areeba Khan", "Bright Co.", 0, 0, 2100m), ("Zain Abbas", "Frame Studio", 4, 2, 4200m),
            ("Amna Shah", "Hybritech", 2, 4, 1900m), ("Iqra Ahmed", "Core Labs", 1, 3, 3800m),
            ("Daniyal Asif", "Studio North", 3, 1, 2700m), ("Rida Shah", "Blue Orbit", 0, 3, 6100m),
            ("Arham Mir", "Pine Digital", 2, 1, 2200m), ("Wania Akram", "Greenline", 0, 0, 2500m),
            ("Sana Javed", "Cedar & Co.", 4, 3, 4400m), ("Saad Ilyas", "Fieldwork", 1, 2, 2900m),
            ("Hiba Khan", "Daylight Studio", 0, 0, 1800m), ("Omar Nadeem", "Alto Systems", 3, 4, 3100m)
        };
        var now = DateTime.UtcNow;
        var leads = samples.Select((s, i) => new Lead
        {
            FullName = s.Item1, Company = s.Item2, Source = sources[s.Item3], Status = statuses[s.Item4],
            EstimatedValue = s.Item5, Revenue = s.Item4 == 3 ? s.Item5 : null,
            Email = s.Item1.ToLowerInvariant().Replace(' ', '.') + "@example.test",
            Phone = "+92 300 555 " + (2100 + i), Priority = (Priority)((i + 2) % 3),
            AssignedTo = users[2 + i % 3], CreatedBy = users[1],
            CreatedAt = now.AddDays(-(i * 7 % 26)).AddHours(-i), UpdatedAt = now.AddHours(-i * 5),
            Notes = i % 2 == 0 ? "Interested in a short discovery call and a tailored proposal." : null
        }).ToArray();
        db.Leads.AddRange(leads);
        var outcomes = new[] { "Discovery call completed", "Product overview emailed", "Next steps confirmed", "Requirements noted" };
        db.Activities.AddRange(leads.Take(12).Select((lead, i) => new Activity
        {
            Lead = lead, User = lead.AssignedTo!, ActivityType = (ActivityType)(i % 4), Outcome = outcomes[i % 4],
            Notes = "Discussed the timeline and agreed on a next step.", CreatedAt = now.AddHours(-i * 5)
        }));
        var titles = new[] { "Send pricing proposal", "Check in on initial email", "Book discovery call", "Share case studies", "Confirm meeting time", "Review onboarding requirements", "Send recap", "Schedule product walkthrough" };
        db.FollowUps.AddRange(titles.Select((title, i) => new FollowUp
        {
            Lead = leads[i], AssignedTo = leads[i].AssignedTo!, Title = title,
            DueAt = WorkTime.Today.AddDays((i + 1) / 2 - 1).AddHours(10 + i % 5),
            Priority = i % 2 == 0 ? Priority.High : Priority.Normal,
            Status = i == 7 ? FollowUpStatus.Completed : FollowUpStatus.Pending,
            CompletedAt = i == 7 ? now.AddHours(-2) : null
        }));
        var thread = new Conversation { Lead = leads[0], CreatedAt = now.AddDays(-1) };
        db.Conversations.Add(thread);
        db.Messages.AddRange(
            new Message { Conversation = thread, MessageType = MessageType.Team, Sender = users[2], Body = "Hi Sara! Thanks for reaching out. Would you like to see a walkthrough this week?", CreatedAt = now.AddDays(-1) },
            new Message { Conversation = thread, MessageType = MessageType.Customer, Body = "Yes, please. Could you include a breakdown of the pricing?", CreatedAt = now.AddHours(-9) });
    }
}
