using SocialMediaAssistant.Core.Models;
using SocialMediaAssistant.Core.Storage;
namespace SocialMediaAssistant.Mobile;
public class SchedulePage : MobilePageBase
{
    private readonly JsonListRepository<ScheduleRecord,string> _repo;
    private readonly Entry _channel=Field("نام کانال");
    private readonly Entry _title=Field("عنوان محتوا");
    private readonly DatePicker _date=new() { Date=DateTime.Today,Format="yyyy/MM/dd" };
    private readonly TimePicker _time=new() { Time=DateTime.Now.TimeOfDay };
    private readonly Label _status=Note("");
    private readonly VerticalStackLayout _items=new() { Spacing=8 };
    public SchedulePage()
    {
        Title="زمان‌بندی";_repo=new JsonListRepository<ScheduleRecord,string>(Store,"schedules.json",x=>x.Id);
        var add=Action("ثبت برنامه");add.Clicked+=async (_,_)=>await AddAsync();
        var refresh=Action("به‌روزرسانی");refresh.Clicked+=async (_,_)=>await LoadAsync();
        Content=new ScrollView { Content=Layout(Heading("زمان‌بندی محتوا"),_channel,_title,Note("تاریخ"),_date,Note("ساعت"),_time,add,_status,Note("این بخش برنامه را محلی ذخیره می‌کند؛ انتشار خودکار هنوز فعال نیست."),refresh,_items) };
    }
    protected override async void OnAppearing(){base.OnAppearing();await LoadAsync();}
    private async Task AddAsync()
    {
        if(string.IsNullOrWhiteSpace(_channel.Text)||string.IsNullOrWhiteSpace(_title.Text)){_status.Text="نام کانال و عنوان محتوا لازم است.";return;}
        try{var planned=_date.Date+_time.Time;await _repo.AddAsync(new ScheduleRecord { ChannelName=_channel.Text.Trim(),ContentTitle=_title.Text.Trim(),PlannedAt=planned,Status="برنامه‌ریزی محلی" });_title.Text="";_status.Text="برنامه ذخیره شد.";await LoadAsync();}
        catch(Exception ex){_status.Text=$"ثبت ناموفق: {ex.Message}";}
    }
    private async Task LoadAsync()
    {
        _items.Children.Clear();
        try
        {
            foreach(var item in (await _repo.GetAllAsync()).OrderBy(x=>x.PlannedAt))
            {
                var row=new HorizontalStackLayout { FlowDirection=FlowDirection.RightToLeft,Spacing=8 };
                row.Children.Add(new Label { Text=$"{item.ContentTitle}\n{item.ChannelName} — {item.PlannedAt:yyyy/MM/dd HH:mm}",VerticalOptions=LayoutOptions.Center,HorizontalOptions=LayoutOptions.FillAndExpand });
                var remove=new Button { Text="حذف",TextColor=Colors.White,BackgroundColor=Color.FromArgb("#A83248") };
                remove.Clicked+=async (_,_)=>{await _repo.DeleteAsync(item.Id);await LoadAsync();};
                row.Children.Add(remove);_items.Children.Add(new Border { Padding=10,Stroke=Color.FromArgb("#DDD4E7"),StrokeShape=new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius=10 },Content=row });
            }
            if(_items.Children.Count==0)_items.Children.Add(Note("برنامه‌ای ثبت نشده است."));
        }catch(Exception ex){_status.Text=$"خواندن فهرست ناموفق بود: {ex.Message}";}
    }
}