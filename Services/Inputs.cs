using System.ComponentModel.DataAnnotations;
using LeadTrack.Data;

namespace LeadTrack.Services;

public class LeadInput
{
    [Required, StringLength(120)] public string FullName { get; set; } = "";
    [EmailAddress, StringLength(191)] public string? Email { get; set; }
    [StringLength(40)] public string? Phone { get; set; }
    [StringLength(150)] public string? Company { get; set; }
    [Range(1, int.MaxValue)] public int SourceId { get; set; }
    [Range(1, int.MaxValue)] public int StatusId { get; set; }
    [EnumDataType(typeof(Priority))] public Priority Priority { get; set; } = Priority.Normal;
    [Range(typeof(decimal), "0", "9999999999.99")] public decimal? EstimatedValue { get; set; }
    [Range(typeof(decimal), "0", "9999999999.99")] public decimal? Revenue { get; set; }
    [StringLength(4000)] public string? Notes { get; set; }
}

public class TaskInput
{
    [Range(1, long.MaxValue)] public long LeadId { get; set; }
    [Required, StringLength(120)] public string Title { get; set; } = "";
    [StringLength(4000)] public string? Description { get; set; }
    public int OwnerId { get; set; }
    [Required] public DateTime? DueAt { get; set; }
    [EnumDataType(typeof(Priority))] public Priority Priority { get; set; } = Priority.Normal;
}

public class EmployeeInput
{
    [Required, StringLength(120)] public string FullName { get; set; } = "";
    [Required, EmailAddress, StringLength(191)] public string Email { get; set; } = "";
    [StringLength(40)] public string? Phone { get; set; }
    [Range(1, int.MaxValue)] public int RoleId { get; set; }
    public int? DepartmentId { get; set; }
    [StringLength(128, MinimumLength = 10)] public string? Password { get; set; }
    public bool IsActive { get; set; } = true;
}

public static class Inputs
{
    public static void Validate(object value)
    {
        var errors = new List<ValidationResult>();
        if (!Validator.TryValidateObject(value, new ValidationContext(value), errors, true))
            throw new WorkspaceException(errors[0].ErrorMessage ?? "Check the form fields.");
    }

    public static string? Optional(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}
