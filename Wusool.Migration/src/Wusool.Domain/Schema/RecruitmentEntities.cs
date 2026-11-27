namespace Wusool.Domain.Schema.Recruitment;

// Persistence only. No state defaults, seeded records, permission grants or provider success.

public sealed class JobVacancy : IVersionedSchemaRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OrganizationId { get; set; }
    public Guid? BranchId { get; set; }
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public string? Responsibilities { get; set; }
    public string Qualifications { get; set; } = "";
    public string? Skills { get; set; }
    public string EmploymentType { get; set; } = "";
    public string WorkArrangement { get; set; } = "";
    public int Positions { get; set; }
    public DateOnly ClosingDate { get; set; }
    public string? Accommodations { get; set; }
    public string? BranchNameSnapshot { get; set; }
    public string? BranchAddressSnapshot { get; set; }
    public string? BranchCitySnapshot { get; set; }
    public string State { get; set; } = "";
    public string? ReviewReason { get; set; }
    public string? ReviewedById { get; set; }
    public DateTimeOffset? ReviewedAt { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class JobApplication : IVersionedSchemaRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid VacancyId { get; set; }
    public Guid OrganizationId { get; set; }
    public string UserId { get; set; } = "";
    public string? TitleSnapshot { get; set; }
    public DateTimeOffset? ConsentConfirmedAt { get; set; }
    public byte[]? ProfileFingerprint { get; set; }
    public string Decision { get; set; } = "";
    public string? CandidateMessage { get; set; }
    public string? PrivateNotes { get; set; }
    public string? EmploymentStatus { get; set; }
    public DateTimeOffset? EmploymentStartAt { get; set; }
    public DateTimeOffset? StartedAt { get; set; }
    public DateTimeOffset? AcceptedAt { get; set; }
    public DateTimeOffset? RejectedAt { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class ApplicationProfileSnapshot : IVersionedSchemaRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ApplicationId { get; set; }
    public string DisplayName { get; set; } = "";
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public string Email { get; set; } = "";
    public string? Phone { get; set; }
    public string? City { get; set; }
    public string? EducationLevel { get; set; }
    public string? University { get; set; }
    public string? Major { get; set; }
    public string? GraduationYear { get; set; }
    public string? Gpa { get; set; }
    public string? EmploymentStatus { get; set; }
    public string? YearsExperience { get; set; }
    public string? Skills { get; set; }
    public string? LinkedInUrl { get; set; }
    public string? PortfolioUrl { get; set; }
    public string? ProfessionalSummary { get; set; }
    public Guid? CvMediaId { get; set; }
    public string? CvVersionReference { get; set; }
    public string? CvOriginalName { get; set; }
    public byte[]? CvContentHash { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class RecruitmentApplicationEvent : ActivityEvent
{
    public Guid ApplicationId { get; set; }
    public string Action { get; set; } = "";
    public string? CandidateMessage { get; set; }
    public string? PrivateDetail { get; set; }
}

public sealed class RecruitmentExam : IVersionedSchemaRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ApplicationId { get; set; }
    public string Title { get; set; } = "";
    public DateTimeOffset StartsAt { get; set; }
    public DateTimeOffset DeadlineAt { get; set; }
    public int DurationMinutes { get; set; }
    public int MaxScore { get; set; }
    public int PassScore { get; set; }
    public string State { get; set; } = "";
    public decimal? Score { get; set; }
    public bool RevealScore { get; set; }
    public DateTimeOffset? StartedAt { get; set; }
    public DateTimeOffset? SubmittedAt { get; set; }
    public DateTimeOffset? ReviewedAt { get; set; }
    public DateTimeOffset? PublishedAt { get; set; }
    public bool TimedOut { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class ExamQuestion : IVersionedSchemaRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ExamId { get; set; }
    public int Position { get; set; }
    public string Kind { get; set; } = "";
    public string Text { get; set; } = "";
    public decimal Points { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class ExamOption : IVersionedSchemaRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid QuestionId { get; set; }
    public int Position { get; set; }
    public string Text { get; set; } = "";
    public bool IsCorrect { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class ExamAnswer : IVersionedSchemaRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid QuestionId { get; set; }
    public Guid? OptionId { get; set; }
    public DateTimeOffset SavedAt { get; set; }
    public DateTimeOffset? SubmittedAt { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class ExamEvent : ActivityEvent
{
    public Guid ExamId { get; set; }
    public string Action { get; set; } = "";
    public string? Detail { get; set; }
}

public sealed class JobInterview : IVersionedSchemaRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ApplicationId { get; set; }
    public Guid OrganizationId { get; set; }
    public string UserId { get; set; } = "";
    public string? InterviewerId { get; set; }
    public string? InterviewerNameSnapshot { get; set; }
    public bool RequiresAssistant { get; set; }
    public string? BranchNameSnapshot { get; set; }
    public string? BranchAddressSnapshot { get; set; }
    public string? BranchCitySnapshot { get; set; }
    public string? AccessibilitySnapshotJson { get; set; }
    public int Round { get; set; }
    public DateTimeOffset StartsAt { get; set; }
    public DateTimeOffset EndsAt { get; set; }
    public string Mode { get; set; } = "";
    public Guid? BranchId { get; set; }
    public Guid? BookingId { get; set; }
    public string? Location { get; set; }
    public string State { get; set; } = "";
    public string Confirmation { get; set; } = "";
    public string? CandidateMessage { get; set; }
    public string? PrivateEvaluation { get; set; }
    public string? Outcome { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class InterviewSupport : IVersionedSchemaRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid InterviewId { get; set; }
    public string Kind { get; set; } = "";
    public Guid Version { get; set; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class InterviewEvent : ActivityEvent
{
    public Guid InterviewId { get; set; }
    public string Action { get; set; } = "";
    public string? CandidateMessage { get; set; }
    public string? PrivateDetail { get; set; }
}

public sealed class JobOffer : IVersionedSchemaRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ApplicationId { get; set; }
    public string Terms { get; set; } = "";
    public string State { get; set; } = "";
    public string EmploymentStatus { get; set; } = "";
    public DateTimeOffset? StartedAt { get; set; }
    public DateTimeOffset? RespondedAt { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class JobOfferEvent : ActivityEvent
{
    public Guid OfferId { get; set; }
    public string Action { get; set; } = "";
}

public sealed class VacancyQuestion : IVersionedSchemaRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid VacancyId { get; set; }
    public int Position { get; set; }
    public string Label { get; set; } = "";
    public bool Required { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class ApplicationAnswer : IVersionedSchemaRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ApplicationId { get; set; }
    public Guid VacancyId { get; set; }
    public Guid QuestionId { get; set; }
    public string Answer { get; set; } = "";
    public string? QuestionLabelSnapshot { get; set; }
    public bool? RequiredSnapshot { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
