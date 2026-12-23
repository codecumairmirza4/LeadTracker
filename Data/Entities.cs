using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace LeadTrack.Data;

public static class Roles
{
    public const string Admin = "Administrator";
    public const string Manager = "Marketing Manager";
    public const string Employee = "Marketing Employee";
    public const string Leadership = Admin + "," + Manager;
}

public enum Priority { Low, Normal, High }
public enum FollowUpStatus { Pending, Completed }
public enum ActivityType { Call, Email, Meeting, Note, StatusChanged, DepartmentRouted, EmployeeAssigned }
public enum MessageType { Team, Customer }
public enum ConversationStatus { Open, Closed }
public enum CaptureStyle { WebsitePopup, SocialAd }

public class Department
{
    public int DepartmentId { get; set; }
    [MaxLength(100)] public string Name { get; set; } = "";
}

public class CapturePage
{
    public int CapturePageId { get; set; }
    [MaxLength(48)] public string Slug { get; set; } = "";
    [MaxLength(120)] public string Title { get; set; } = "";
    [MaxLength(400)] public string Description { get; set; } = "";
    public CaptureStyle Style { get; set; }
    public int? DepartmentId { get; set; }
    public Department? Department { get; set; }
    public int CreatedByUserId { get; set; }
    public User CreatedBy { get; set; } = null!;
    public bool IsPublished { get; set; } = true;
    public DateTime CreatedAt { get; set; }
}

public class Role
{
    public int RoleId { get; set; }
    [MaxLength(40)] public string RoleName { get; set; } = "";
}

public class User
{
    public int UserId { get; set; }
    public int RoleId { get; set; }
    public Role Role { get; set; } = null!;
    public int? DepartmentId { get; set; }
    public Department? Department { get; set; }
    [MaxLength(120)] public string FullName { get; set; } = "";
    [MaxLength(191)] public string Email { get; set; } = "";
    [MaxLength(255)] public string PasswordHash { get; set; } = "";
    [MaxLength(40)] public string? Phone { get; set; }
    public bool IsActive { get; set; } = true;
}

public class LeadSource
{
    public int SourceId { get; set; }
    [MaxLength(60)] public string SourceName { get; set; } = "";
}

public class LeadStatus
{
    public int StatusId { get; set; }
    [MaxLength(40)] public string StatusName { get; set; } = "";
    public int SortOrder { get; set; }
}

public class Lead
{
    public long LeadId { get; set; }
    public int? DepartmentId { get; set; }
    public Department? Department { get; set; }
    public int? CapturePageId { get; set; }
    public CapturePage? CapturePage { get; set; }
    public bool AdminReviewOnly { get; set; }
    public int? AssignedToUserId { get; set; }
    public User? AssignedTo { get; set; }
    public int CreatedByUserId { get; set; }
    public User CreatedBy { get; set; } = null!;
    public int SourceId { get; set; }
    public LeadSource Source { get; set; } = null!;
    public int StatusId { get; set; }
    public LeadStatus Status { get; set; } = null!;
    [MaxLength(120)] public string FullName { get; set; } = "";
    [MaxLength(191)] public string? Email { get; set; }
    [MaxLength(40)] public string? Phone { get; set; }
    [MaxLength(150)] public string? Company { get; set; }
    public Priority Priority { get; set; }
    [Precision(12,2)] public decimal? EstimatedValue { get; set; }
    [Precision(12,2)] public decimal? Revenue { get; set; }
    public string? Notes { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public DateTime? ArchivedAt { get; set; }
}

public class Activity
{
    public long ActivityId { get; set; }
    public long LeadId { get; set; }
    public Lead Lead { get; set; } = null!;
    public int UserId { get; set; }
    public User User { get; set; } = null!;
    public ActivityType ActivityType { get; set; }
    [MaxLength(150)] public string Outcome { get; set; } = "";
    public string? Notes { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class FollowUp
{
    public long FollowUpId { get; set; }
    public long LeadId { get; set; }
    public Lead Lead { get; set; } = null!;
    public int AssignedToUserId { get; set; }
    public User AssignedTo { get; set; } = null!;
    [MaxLength(120)] public string Title { get; set; } = "";
    public string? Description { get; set; }
    public DateTime DueAt { get; set; }
    public Priority Priority { get; set; }
    public FollowUpStatus Status { get; set; }
    public DateTime? CompletedAt { get; set; }
}

public class Conversation
{
    public long ConversationId { get; set; }
    public long LeadId { get; set; }
    public Lead Lead { get; set; } = null!;
    public ConversationStatus Status { get; set; }
    public DateTime CreatedAt { get; set; }
    public List<Message> Messages { get; set; } = [];
}

public class Message
{
    public long MessageId { get; set; }
    public long ConversationId { get; set; }
    public Conversation Conversation { get; set; } = null!;
    public int? SenderUserId { get; set; }
    public User? Sender { get; set; }
    public MessageType MessageType { get; set; }
    public string Body { get; set; } = "";
    public DateTime CreatedAt { get; set; }
}

public class CompanySettings
{
    public int SettingsId { get; set; }
    [MaxLength(120)] public string CompanyName { get; set; } = "LeadTrack";
    [MaxLength(500)] public string? LogoPath { get; set; }
}
