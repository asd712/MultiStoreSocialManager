using SocialMediaAssistant.Core.Models;
namespace SocialMediaAssistant.Mobile;
public class MainPage : MobilePageBase
{
    private readonly Label _channels=Note("در حال خواندن...");
    private readonly Label _bots=Note("در حال خواندن...");
    private readonly Label _schedules=Note("در حال خواندن...");
    private readonly Label _products=Note("در حال خواندن...");
    private readonly Label _contacts=Note("در حال خواندن...");
    public MainPage()
    {
        Title="خانه";
        Content=new ScrollView { Content=Layout(Heading("دستیار مدیریت روبیکا"), Note("مدیریت کانال‌ها، کالاها، مخاطبان، ربات‌ها، زمان‌بندی و موجودی"), Heading("وضعیت اطلاعات"), _channels, _products, _contacts, _bots, _schedules, Note("اتصال زنده به روبیکا تا زمان پیکربندی API غیرفعال است.")) };
    }
    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await ShowCountAsync<ChannelRecord>(_channels,"channels.json");
        await ShowCountAsync<BotProfileRecord>(_bots,"bots.json");
        await ShowCountAsync<ScheduleRecord>(_schedules,"schedules.json");
        await ShowCountAsync<ProductRecord>(_products,"products.json");
        await ShowCountAsync<ContactRecord>(_contacts,"contacts.json");
    }
}