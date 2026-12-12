namespace Wusool.Domain.Profiles;

public sealed class OrganizationRegistrationRequest
{
    public Guid Id { get; set; }
    public string UserId { get; set; }="";
    public string OrganizationType { get; set; }="";
    public string Category { get; set; }="";
    public string Name { get; set; }="";
    public string RegistrationNumber { get; set; }="";
    public string RepresentativeName { get; set; }="";
    public string JobTitle { get; set; }="";
    public string Phone { get; set; }="";
    public string Address { get; set; }="";
    public string DocumentName { get; set; }="";
    public string DocumentMime { get; set; }="";
    public byte[] DocumentContent { get; set; }=[];
    public string State { get; set; }="pending";
    public DateTimeOffset RequestedAt { get; set; }
    public Guid? OrganizationId { get; set; }
    public Guid Version { get; set; }
}
