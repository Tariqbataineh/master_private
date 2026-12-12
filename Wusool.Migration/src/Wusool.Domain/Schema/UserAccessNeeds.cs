namespace Wusool.Domain.Schema.Profiles;

/// <summary>
/// One row of self-owned preferences per user (table UserPreferences, migration MergeUserPreferences).
/// It holds three independently saved sections — display, accessibility and access needs — that used
/// to be separate tables. Each section has its own version: null means the user never saved that
/// section, and saving one section never changes another section's version (separate ETags).
/// Not an IVersionedSchemaRecord on purpose: a single row version would make one section's save
/// invalidate the other sections' open pages.
/// </summary>
public sealed class UserPreferences
{
 public string UserId {get;set;}="";
 // Display (language, theme)
 public string? Language {get;set;}
 public string? Theme {get;set;}
 public Guid? DisplayVersion {get;set;}
 // Accessibility (text size and visual aids)
 public string? Size {get;set;}
 public bool Contrast {get;set;}
 public bool Motion {get;set;}
 public bool Focus {get;set;}
 public bool Magnify {get;set;}
 public Guid? AccessibilityVersion {get;set;}
 // Access needs (guidance method; selected needs and routes are UserAccessNeedSelection rows).
 // Explicit self-owned preferences, not diagnoses or claims about any building.
 public string? GuidanceMethod {get;set;}
 public Guid? NeedsVersion {get;set;}
 public DateTimeOffset CreatedAt {get;set;}
 public DateTimeOffset UpdatedAt {get;set;}
}
public sealed class UserAccessNeedSelection
{
 public string UserId {get;set;}="";
 public string Kind {get;set;}="";
 public string Code {get;set;}="";
}
