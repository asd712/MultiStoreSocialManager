using SocialMediaAssistant.Core.Models;
using SocialMediaAssistant.Core.Storage;

namespace SocialMediaAssistant.Mobile;

public class ContactsPage : MobilePageBase
{
    private readonly JsonListRepository<ContactRecord, string> _repo;
    private readonly Entry _name = Field("نام مخاطب");
    private readonly Entry _address = Field("شناسه یا راه ارتباطی");
    private readonly Entry _notes = Field("یادداشت اختیاری");
    private readonly Switch _consent = new();
    private readonly Label _status = Note("");
    private readonly VerticalStackLayout _items = new() { Spacing = 8 };

    public ContactsPage()
    {
        Title = "مخاطبان";
        _repo = new JsonListRepository<ContactRecord, string>(Store, "contacts.json", x => x.Id);
        var add = Action("ثبت مخاطب");
        add.Clicked += async (_, _) => await AddAsync();
        var refresh = Action("به‌روزرسانی فهرست");
        refresh.Clicked += async (_, _) => await LoadAsync();
        var consentRow = new HorizontalStackLayout
        {
            FlowDirection = FlowDirection.RightToLeft,
            Spacing = 10,
            Children = { _consent, Note("رضایت مخاطب برای ذخیره اطلاعات دریافت شده است") }
        };
        Content = new ScrollView
        {
            Content = Layout(
                Heading("مدیریت مخاطبان"),
                _name, _address, _notes, consentRow,
                add, _status,
                Note("فقط اطلاعات ضروری را ذخیره کنید و بدون رضایت مخاطب، اطلاعات او را ثبت نکنید."),
                refresh, _items)
        };
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await LoadAsync();
    }

    private async Task AddAsync()
    {
        if (string.IsNullOrWhiteSpace(_name.Text) ||
            string.IsNullOrWhiteSpace(_address.Text) ||
            !_consent.IsToggled)
        {
            _status.Text = "نام، راه ارتباطی و تأیید دریافت رضایت لازم است.";
            return;
        }

        try
        {
            await _repo.AddAsync(new ContactRecord
            {
                Name = _name.Text.Trim(),
                Address = _address.Text.Trim(),
                Notes = _notes.Text?.Trim() ?? "",
                HasConsent = true,
                CreatedAt = DateTimeOffset.Now
            });
            _name.Text = "";
            _address.Text = "";
            _notes.Text = "";
            _consent.IsToggled = false;
            _status.Text = "مخاطب ذخیره شد.";
            await LoadAsync();
        }
        catch (Exception ex)
        {
            _status.Text = $"ثبت مخاطب ناموفق بود: {ex.Message}";
        }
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
                    Text = $"{item.Name}\n{item.Address}\nرضایت ثبت‌شده: {(item.HasConsent ? "بله" : "خیر")}",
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
                    var confirmed = await DisplayAlert(
                        "حذف مخاطب",
                        $"مخاطب «{item.Name}» حذف شود؟",
                        "حذف",
                        "انصراف");
                    if (!confirmed)
                        return;

                    try
                    {
                        await _repo.DeleteAsync(item.Id);
                        _status.Text = "مخاطب حذف شد.";
                        await LoadAsync();
                    }
                    catch (Exception ex)
                    {
                        _status.Text = $"حذف مخاطب ناموفق بود: {ex.Message}";
                    }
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
                _items.Children.Add(Note("مخاطبی ثبت نشده است."));
        }
        catch (Exception ex)
        {
            _status.Text = $"خواندن مخاطبان ناموفق بود: {ex.Message}";
        }
    }
}
