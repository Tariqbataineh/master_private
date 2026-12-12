namespace Wusool.Domain.Profiles;

public sealed class UserProfile
{
    public string UserId { get; set; } = "";
    public string Name { get; set; } = "";
    public string ContactPhone { get; set; } = "";
    // Server-generated aggregate concurrency token; changed for career and CV mutations too.
    public Guid Version { get; set; }
    public UserCareerProfile Career { get; set; } = new();
    // Phase A scalar facades: ignored by the current runtime model.
    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public bool CareerPresent { get; set; }
    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public string? CareerCity { get => Career.City; set => Career.City = value; }
    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public string? CareerEducationLevel { get => Career.EducationLevel; set => Career.EducationLevel = value; }
    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public string? CareerUniversity { get => Career.University; set => Career.University = value; }
    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public string? CareerMajor { get => Career.Major; set => Career.Major = value; }
    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public string? CareerGraduationYear { get => Career.GraduationYear; set => Career.GraduationYear = value; }
    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public string? CareerGpa { get => Career.Gpa; set => Career.Gpa = value; }
    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public string? CareerEmploymentStatus { get => Career.EmploymentStatus; set => Career.EmploymentStatus = value; }
    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public string? CareerYearsExperience { get => Career.YearsExperience; set => Career.YearsExperience = value; }
    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public string? CareerSkills { get => Career.Skills; set => Career.Skills = value; }
    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public string? CareerLinkedinUrl { get => Career.LinkedinUrl; set => Career.LinkedinUrl = value; }
    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public string? CareerPortfolioUrl { get => Career.PortfolioUrl; set => Career.PortfolioUrl = value; }
    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public string? CareerProfessionalSummary { get => Career.ProfessionalSummary; set => Career.ProfessionalSummary = value; }

}

public sealed class UserCareerProfile
{
    public string UserId { get; set; } = "";
    public string? City { get; set; }
    public string? EducationLevel { get; set; }
    public string? University { get; set; }
    public string? Major { get; set; }
    public string? GraduationYear { get; set; }
    public string? Gpa { get; set; }
    public string? EmploymentStatus { get; set; }
    public string? YearsExperience { get; set; }
    public string? Skills { get; set; }
    public string? LinkedinUrl { get; set; }
    public string? PortfolioUrl { get; set; }
    public string? ProfessionalSummary { get; set; }
}

public sealed class UserCvDocument
{
    public Guid Id { get; set; }
    public string UserId { get; set; } = "";
    public string StorageKey { get; set; } = "";
    public string OriginalName { get; set; } = "";
    public string MediaType { get; set; } = "";
    public long Size { get; set; }
    public byte[] Sha256 { get; set; } = [];
    public DateTimeOffset CreatedAt { get; set; }
    public bool IsCurrent { get; set; }
    // Retired files remain SQL-tracked until exact-key physical deletion succeeds.
    public bool DeletionPending { get; set; }
}
