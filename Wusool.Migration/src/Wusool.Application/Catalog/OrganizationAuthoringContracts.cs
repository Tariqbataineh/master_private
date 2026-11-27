namespace Wusool.Application.Catalog;

public sealed record FloorDeclaration(Guid Id,string Name,int Level,IReadOnlyDictionary<string,string?> Accessibility,IReadOnlyDictionary<string,IReadOnlyList<Guid>> Media,bool Archived=false);
public sealed record AccessibilityDeclaration(IReadOnlyList<FloorDeclaration> Floors,string Notes,bool Completed);
public sealed record BranchMediaMetadata(Guid? FloorId,string? Title,string? Category,string? Notes,Guid? LinkedVideoId,decimal? VideoTimeSeconds,Guid? NodeId,Guid? DestinationId,bool Archived=false,IReadOnlyList<MediaReferenceFrame>? Frames=null,decimal? Latitude=null,decimal? Longitude=null);
public sealed record MediaReferenceFrame(Guid MediaId,decimal TimeSeconds);
public sealed record MediaMetadataCommand(BranchMediaMetadata Metadata);
