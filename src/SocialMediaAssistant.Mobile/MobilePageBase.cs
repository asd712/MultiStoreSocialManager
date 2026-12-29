using SocialMediaAssistant.Core.Storage;
namespace SocialMediaAssistant.Mobile;
public class MobilePageBase : ContentPage
{
    protected readonly JsonFileStore Store = new(new MobileDataDirectoryProvider());
    protected static Label Heading(string value) => new() { Text=value, FontSize=23, FontAttributes=FontAttributes.Bold, TextColor=Color.FromArgb("#4F267E"), HorizontalTextAlignment=TextAlignment.End };
    protected static Label Note(string value) => new() { Text=value, FontSize=13, TextColor=Color.FromArgb("#6B6570"), HorizontalTextAlignment=TextAlignment.End };
    protected static Entry Field(string placeholder) => new() { Placeholder=placeholder, ClearButtonVisibility=ClearButtonVisibility.WhileEditing, FlowDirection=FlowDirection.RightToLeft };
    protected static Button Action(string text) => new() { Text=text, BackgroundColor=Color.FromArgb("#6B35A8"), TextColor=Colors.White, CornerRadius=12, HeightRequest=48 };
    protected static VerticalStackLayout Layout(params View[] views)
    {
        var layout = new VerticalStackLayout { Padding=new Thickness(18,24), Spacing=14, FlowDirection=FlowDirection.RightToLeft };
        foreach (var view in views) layout.Children.Add(view);
        return layout;
    }
    protected async Task ShowCountAsync<T>(Label target, string fileName)
    {
        try { var records=await Store.ReadListAsync<T>(fileName); target.Text=$"تعداد ثبت‌شده: {records.Count}"; }
        catch(Exception ex) { target.Text=$"خطا در خواندن اطلاعات: {ex.Message}"; }
    }
}