namespace SocialMediaAssistant.Core.Models;

public sealed class ChannelRecord
{
    public string Name { get; set; } = "";
    public string Address { get; set; } = "";
    public string AddedAt { get; set; } = "";
    public string Status { get; set; } = "";
    public int FollowerCount { get; set; }
    public int PostCount { get; set; }
    public int FollowerGained { get; set; }
    public int FollowerLost { get; set; }
    public int RelevanceScore { get; set; } = -1;
    public string ReviewNotes { get; set; } = "";
}