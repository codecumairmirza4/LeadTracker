using Microsoft.EntityFrameworkCore;

namespace LeadTrack.Data;

internal static class DepartmentUpgrade
{
    // Upgrade the original EnsureCreated schema without replacing the existing database.
    public static async Task ApplyAsync(TrackerDb db)
    {
        await db.Database.ExecuteSqlRawAsync("""
            CREATE TABLE IF NOT EXISTS Departments (
                DepartmentId INT NOT NULL AUTO_INCREMENT PRIMARY KEY,
                Name VARCHAR(100) NOT NULL UNIQUE
            )
            """);
        await db.Database.ExecuteSqlRawAsync("""
            CREATE TABLE IF NOT EXISTS CapturePages (
                CapturePageId INT NOT NULL AUTO_INCREMENT PRIMARY KEY,
                Slug VARCHAR(48) NOT NULL UNIQUE,
                Title VARCHAR(120) NOT NULL,
                Description VARCHAR(400) NOT NULL,
                Style VARCHAR(20) NOT NULL,
                DepartmentId INT NULL,
                CreatedByUserId INT NOT NULL,
                IsPublished TINYINT(1) NOT NULL,
                CreatedAt DATETIME(6) NOT NULL,
                CONSTRAINT FK_CapturePages_Departments_DepartmentId FOREIGN KEY (DepartmentId) REFERENCES Departments (DepartmentId),
                CONSTRAINT FK_CapturePages_Users_CreatedByUserId FOREIGN KEY (CreatedByUserId) REFERENCES Users (UserId)
            )
            """);
        if (!await HasColumnAsync(db, "Users", "DepartmentId"))
            await db.Database.ExecuteSqlRawAsync("""
                ALTER TABLE Users ADD COLUMN DepartmentId INT NULL,
                ADD CONSTRAINT FK_Users_Departments_DepartmentId FOREIGN KEY (DepartmentId) REFERENCES Departments (DepartmentId)
                """);
        if (!await HasColumnAsync(db, "Leads", "DepartmentId"))
            await db.Database.ExecuteSqlRawAsync("""
                ALTER TABLE Leads ADD COLUMN DepartmentId INT NULL,
                ADD INDEX IX_Leads_DepartmentId_ArchivedAt (DepartmentId, ArchivedAt),
                ADD CONSTRAINT FK_Leads_Departments_DepartmentId FOREIGN KEY (DepartmentId) REFERENCES Departments (DepartmentId)
                """);
        if (!await HasColumnAsync(db, "Leads", "CapturePageId"))
            await db.Database.ExecuteSqlRawAsync("""
                ALTER TABLE Leads ADD COLUMN CapturePageId INT NULL,
                ADD CONSTRAINT FK_Leads_CapturePages_CapturePageId FOREIGN KEY (CapturePageId) REFERENCES CapturePages (CapturePageId)
                """);
        if (!await HasColumnAsync(db, "Leads", "AdminReviewOnly"))
            await db.Database.ExecuteSqlRawAsync("ALTER TABLE Leads ADD COLUMN AdminReviewOnly TINYINT(1) NOT NULL DEFAULT 0");
    }

    private static async Task<bool> HasColumnAsync(TrackerDb db, string table, string column)
    {
        var counts = await db.Database.SqlQuery<int>($"""
            SELECT COUNT(*) AS Value FROM information_schema.COLUMNS
            WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = {table} AND COLUMN_NAME = {column}
            """).ToListAsync();
        return counts[0] > 0;
    }
}
