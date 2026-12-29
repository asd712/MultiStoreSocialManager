using System.Globalization;
using SocialMediaAssistant.Core.Models;
using SocialMediaAssistant.Core.Storage;

namespace SocialMediaAssistant.Mobile;

public class ProductsPage : MobilePageBase
{
    private readonly JsonListRepository<ProductRecord, string> _repo;
    private readonly Entry _name = Field("نام کالا");
    private readonly Entry _sku = Field("کد کالا");
    private readonly Entry _category = Field("دسته‌بندی");
    private readonly Entry _price = Field("قیمت واحد");
    private readonly Entry _stock = Field("موجودی فعلی");
    private readonly Label _status = Note("");
    private readonly VerticalStackLayout _items = new() { Spacing = 8 };

    public ProductsPage()
    {
        Title = "کالاها";
        _repo = new JsonListRepository<ProductRecord, string>(Store, "products.json", x => x.Id);
        var add = Action("ثبت کالا");
        add.Clicked += async (_, _) => await AddAsync();
        var refresh = Action("به‌روزرسانی فهرست");
        refresh.Clicked += async (_, _) => await LoadAsync();
        Content = new ScrollView
        {
            Content = Layout(
                Heading("فهرست کالاها"),
                _name, _sku, _category, _price, _stock,
                add, _status, refresh, _items)
        };
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await LoadAsync();
    }

    private async Task AddAsync()
    {
        var name = _name.Text?.Trim() ?? "";
        if (string.IsNullOrWhiteSpace(name) ||
            !TryNumber(_price.Text, out var price) || price < 0 ||
            !TryNumber(_stock.Text, out var stock) || stock < 0)
        {
            _status.Text = "نام کالا و مقادیر معتبر و غیرمنفی قیمت و موجودی را وارد کنید.";
            return;
        }

        try
        {
            await _repo.AddAsync(new ProductRecord
            {
                Name = name,
                Sku = _sku.Text?.Trim() ?? "",
                Category = _category.Text?.Trim() ?? "",
                UnitPrice = price,
                Stock = stock,
                Unit = "عدد",
                Currency = "تومان",
                UpdatedAt = DateTimeOffset.Now
            });
            _name.Text = "";
            _sku.Text = "";
            _category.Text = "";
            _price.Text = "";
            _stock.Text = "";
            _status.Text = "کالا ذخیره شد.";
            await LoadAsync();
        }
        catch (Exception ex)
        {
            _status.Text = $"ثبت کالا ناموفق بود: {ex.Message}";
        }
    }

    private static bool TryNumber(string? value, out decimal result)
    {
        return decimal.TryParse(value, NumberStyles.Number, CultureInfo.CurrentCulture, out result) ||
               decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out result);
    }

    private async Task LoadAsync()
    {
        _items.Children.Clear();
        try
        {
            foreach (var item in (await _repo.GetAllAsync()).OrderBy(x => x.Name))
            {
                var row = new HorizontalStackLayout
                {
                    FlowDirection = FlowDirection.RightToLeft,
                    Spacing = 8
                };
                row.Children.Add(new Label
                {
                    Text = $"{item.Name}\nکد: {item.Sku} | {item.Category}\nموجودی: {item.Stock} {item.Unit} | قیمت: {item.UnitPrice:N0} {item.Currency}",
                    VerticalOptions = LayoutOptions.Center,
                    HorizontalOptions = LayoutOptions.FillAndExpand
                });
                var remove = new Button
                {
                    Text = "حذف",
                    TextColor = Colors.White,
                    BackgroundColor = Color.FromArgb("#A83248")
                };
                remove.Clicked += async (_, _) =>
                {
                    await _repo.DeleteAsync(item.Id);
                    await LoadAsync();
                };
                row.Children.Add(remove);
                _items.Children.Add(new Border
                {
                    Padding = 10,
                    Stroke = Color.FromArgb("#DDD4E7"),
                    StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 10 },
                    Content = row
                });
            }

            if (_items.Children.Count == 0)
                _items.Children.Add(Note("هنوز کالایی ثبت نشده است."));
        }
        catch (Exception ex)
        {
            _status.Text = $"خواندن فهرست کالاها ناموفق بود: {ex.Message}";
        }
    }
}
