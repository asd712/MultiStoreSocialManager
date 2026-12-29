namespace SocialMediaAssistant.Core.Models;

public sealed class BotProfileRecord
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "";
    public string Platform { get; set; } = "Rubika";
    public string ChannelName { get; set; } = "";
    public string Description { get; set; } = "";
    public bool IsEnabled { get; set; } = true;
    public string ConnectionStatus { get; set; } = "DefinedWithoutApiConnection";
}