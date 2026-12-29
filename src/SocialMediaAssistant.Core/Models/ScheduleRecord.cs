namespace SocialMediaAssistant.Core.Models;

public sealed class ScheduleRecord
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string ChannelName { get; set; } = "";
    public DateTime PlannedAt { get; set; }
    public string ContentTitle { get; set; } = "";
    public string Notes { get; set; } = "";
    public string Status { get; set; } = "";
}