using SocialMediaAssistant.Core.Models;
using SocialMediaAssistant.Core.Storage;
namespace SocialMediaAssistant.Mobile;
public class WarehousePage : MobilePageBase
{
    private readonly JsonListRepository<WarehouseRecord,string> _repo;
    private readonly Entry _product=Field("نام کالا");
    private readonly Entry _sku=Field("کد کالا");
    private readonly Entry _quantity=Field("تعداد");
    private readonly Picker _type=new() { Title="نوع عملیات",ItemsSource=new List<string>{"موجودی اولیه","ورود کالا","خروج کالا","مرجوعی"} };
    private readonly Label _status=Note("");
    private readonly VerticalStackLayout _items=new() { Spacing=8 };
    public WarehousePage()
    {
        Title="انبار";_repo=new JsonListRepository<WarehouseRecord,string>(Store,"warehouse.json",x=>x.Id);
        var add=Action("ثبت گردش انبار");add.Clicked+=async (_,_)=>await AddAsync();
        var refresh=Action("به‌روزرسانی");refresh.Clicked+=async (_,_)=>await LoadAsync();
        Content=new ScrollView { Content=Layout(Heading("مدیریت انبار"),_product,_sku,_quantity,_type,add,_status,refresh,_items) };
    }
    protected override async void OnAppearing(){base.OnAppearing();await LoadAsync();}
    private async Task AddAsync()
    {
        if(string.IsNullOrWhiteSpace(_product.Text)||!decimal.TryParse(_quantity.Text,out var quantity)||quantity<=0||_type.SelectedItem is not string type){_status.Text="نام کالا، تعداد معتبر و نوع عملیات را وارد کنید.";return;}
        try{await _repo.AddAsync(new WarehouseRecord { ProductName=_product.Text.Trim(),Sku=_sku.Text?.Trim()??"",Quantity=quantity,Type=type,Unit="عدد" });_product.Text="";_sku.Text="";_quantity.Text="";_status.Text="گردش انبار ذخیره شد.";await LoadAsync();}
        catch(Exception ex){_status.Text=$"ثبت ناموفق: {ex.Message}";}
    }
    private async Task LoadAsync()
    {
        _items.Children.Clear();
        try
        {
            foreach(var item in (await _repo.GetAllAsync()).OrderByDescending(x=>x.CreatedAt))
            {
                var row=new HorizontalStackLayout { FlowDirection=FlowDirection.RightToLeft,Spacing=8 };
                row.Children.Add(new Label { Text=$"{item.ProductName} ({item.Sku})\n{item.Type}: {item.Quantity} {item.Unit}",VerticalOptions=LayoutOptions.Center,HorizontalOptions=LayoutOptions.FillAndExpand });
                var remove=new Button { Text="حذف",TextColor=Colors.White,BackgroundColor=Color.FromArgb("#A83248") };
                remove.Clicked+=async (_,_)=>{await _repo.DeleteAsync(item.Id);await LoadAsync();};
                row.Children.Add(remove);_items.Children.Add(new Border { Padding=10,Stroke=Color.FromArgb("#DDD4E7"),StrokeShape=new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius=10 },Content=row });
            }
            if(_items.Children.Count==0)_items.Children.Add(Note("گردشی ثبت نشده است."));
        }catch(Exception ex){_status.Text=$"خواندن فهرست ناموفق بود: {ex.Message}";}
    }
}