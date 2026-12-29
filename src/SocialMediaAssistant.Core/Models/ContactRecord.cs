namespace SocialMediaAssistant.Core.Models;

public sealed class ContactRecord
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "";
    public string Address { get; set; } = "";
    public string Notes { get; set; } = "";
    public bool HasConsent { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.Now;
}