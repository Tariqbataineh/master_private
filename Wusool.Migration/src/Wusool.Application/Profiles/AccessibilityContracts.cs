namespace Wusool.Application.Profiles;

public sealed record AccessibilitySettings(string Size,bool Contrast,bool Motion,bool Focus,bool Magnify);
public sealed record AccessibilityData(bool Exists,AccessibilitySettings Settings,Guid? Version);
public interface IAccessibilityPreferences
{
    Task<AccessibilityData> GetAsync(string owner,CancellationToken ct);
    Task<AccessibilityData> SaveAsync(string owner,AccessibilitySettings value,bool create,Guid? expected,CancellationToken ct);
}
