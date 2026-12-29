using SocialMediaAssistant.Core.Models;
using SocialMediaAssistant.Core.Storage;
namespace SocialMediaAssistant.Mobile;
public class ChannelsPage : MobilePageBase
{
    private readonly JsonListRepository<ChannelRecord,string> _repo;
    private readonly Entry _name=Field("نام کانال");
    private readonly Entry _address=Field("شناسه یا نشانی کانال");
    private readonly Label _status=Note("");
    private readonly VerticalStackLayout _items=new() { Spacing=8 };
    public ChannelsPage()
    {
        Title="کانال‌ها";
        _repo=new JsonListRepository<ChannelRecord,string>(Store,"channels.json",x=>x.Address,StringComparer.OrdinalIgnoreCase);
        var add=Action("ثبت کانال");
        add.Clicked+=async (_,_)=>await AddAsync();
        var refresh=Action("به‌روزرسانی فهرست");
        refresh.Clicked+=async (_,_)=>await LoadAsync();
        Content=new ScrollView { Content=Layout(Heading("مدیریت کانال‌ها"),_name,_address,add,_status,refresh,_items) };
    }
    protected override async void OnAppearing() { base.OnAppearing(); await LoadAsync(); }
    private async Task AddAsync()
    {
        if(string.IsNullOrWhiteSpace(_name.Text)||string.IsNullOrWhiteSpace(_address.Text)){_status.Text="نام و نشانی کانال را وارد کنید.";return;}
        try
        {
            await _repo.AddAsync(new ChannelRecord { Name=_name.Text.Trim(),Address=_address.Text.Trim(),AddedAt=DateTime.Now.ToString("yyyy/MM/dd HH:mm"),Status="ثبت محلی" });
            _name.Text="";_address.Text="";_status.Text="کانال ذخیره شد.";await LoadAsync();
        }
        catch(Exception ex){_status.Text=$"ثبت انجام نشد: {ex.Message}";}
    }
    private async Task LoadAsync()
    {
        _items.Children.Clear();
        try
        {
            foreach(var item in await _repo.GetAllAsync())
            {
                var row=new HorizontalStackLayout { Spacing=8,FlowDirection=FlowDirection.RightToLeft };
                row.Children.Add(new Label { Text=$"{item.Name}\n{item.Address}",VerticalOptions=LayoutOptions.Center,HorizontalOptions=LayoutOptions.FillAndExpand });
                var remove=new Button { Text="حذف",TextColor=Colors.White,BackgroundColor=Color.FromArgb("#A83248") };
                remove.Clicked+=async (_,_)=>{if(await _repo.DeleteAsync(item.Address)) await LoadAsync();};
                row.Children.Add(remove);_items.Children.Add(new Border { Padding=10,Stroke=Color.FromArgb("#DDD4E7"),StrokeShape=new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius=10 },Content=row });
            }
            if(_items.Children.Count==0)_items.Children.Add(Note("هنوز کانالی ثبت نشده است."));
        }
        catch(Exception ex){_status.Text=$"خواندن فهرست ناموفق بود: {ex.Message}";}
    }
}