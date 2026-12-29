using SocialMediaAssistant.Core.Models;
using SocialMediaAssistant.Core.Storage;
namespace SocialMediaAssistant.Mobile;
public class BotsPage : MobilePageBase
{
    private readonly JsonListRepository<BotProfileRecord,string> _repo;
    private readonly Entry _name=Field("نام ربات");
    private readonly Entry _channel=Field("نام کانال مرتبط");
    private readonly Label _status=Note("");
    private readonly VerticalStackLayout _items=new() { Spacing=8 };
    public BotsPage()
    {
        Title="ربات‌ها";_repo=new JsonListRepository<BotProfileRecord,string>(Store,"bots.json",x=>x.Id);
        var add=Action("ثبت ربات محلی");add.Clicked+=async (_,_)=>await AddAsync();
        var refresh=Action("به‌روزرسانی");refresh.Clicked+=async (_,_)=>await LoadAsync();
        Content=new ScrollView { Content=Layout(Heading("مدیریت ربات‌ها"),_name,_channel,add,_status,Note("ثبت مشخصات انجام می‌شود؛ اتصال واقعی API هنوز پیکربندی نشده است."),refresh,_items) };
    }
    protected override async void OnAppearing(){base.OnAppearing();await LoadAsync();}
    private async Task AddAsync()
    {
        if(string.IsNullOrWhiteSpace(_name.Text)){_status.Text="نام ربات را وارد کنید.";return;}
        try{await _repo.AddAsync(new BotProfileRecord { Name=_name.Text.Trim(),ChannelName=_channel.Text?.Trim()??"",IsEnabled=false,ConnectionStatus="DefinedWithoutApiConnection" });_name.Text="";_channel.Text="";_status.Text="مشخصات ربات ذخیره شد؛ هنوز متصل نیست.";await LoadAsync();}
        catch(Exception ex){_status.Text=$"ثبت ناموفق: {ex.Message}";}
    }
    private async Task LoadAsync()
    {
        _items.Children.Clear();
        try
        {
            foreach(var item in await _repo.GetAllAsync())
            {
                var row=new HorizontalStackLayout { FlowDirection=FlowDirection.RightToLeft,Spacing=8 };
                row.Children.Add(new Label { Text=$"{item.Name}\n{item.ChannelName}\n{(item.IsEnabled?"فعال محلی":"غیرفعال")} — بدون اتصال API",VerticalOptions=LayoutOptions.Center,HorizontalOptions=LayoutOptions.FillAndExpand });
                var toggle=new Button { Text=item.IsEnabled?"غیرفعال":"فعال" };
                toggle.Clicked+=async (_,_)=>{item.IsEnabled=!item.IsEnabled;await _repo.UpdateAsync(item);await LoadAsync();};
                var remove=new Button { Text="حذف",TextColor=Colors.White,BackgroundColor=Color.FromArgb("#A83248") };
                remove.Clicked+=async (_,_)=>{await _repo.DeleteAsync(item.Id);await LoadAsync();};
                row.Children.Add(toggle);row.Children.Add(remove);_items.Children.Add(new Border { Padding=10,Stroke=Color.FromArgb("#DDD4E7"),StrokeShape=new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius=10 },Content=row });
            }
            if(_items.Children.Count==0)_items.Children.Add(Note("هنوز رباتی ثبت نشده است."));
        }catch(Exception ex){_status.Text=$"خواندن فهرست ناموفق بود: {ex.Message}";}
    }
}