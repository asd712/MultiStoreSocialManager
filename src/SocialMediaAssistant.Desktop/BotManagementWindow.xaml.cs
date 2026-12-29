using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using SocialMediaAssistant.Core.Storage;

namespace SocialMediaAssistant.Desktop;

public partial class BotManagementWindow : Window
{
    private readonly JsonListRepository<BotProfile, string> _botRepository = new(WindowsDataDirectoryProvider.CreateStore(), "bots.json", bot => bot.Id, StringComparer.Ordinal);
    private readonly string _botsFile = Path.Combine(WindowsDataDirectoryProvider.DataDirectory, "bots.json");
    private readonly string _channelsFile = Path.Combine(WindowsDataDirectoryProvider.DataDirectory, "channels.json");
    private readonly ObservableCollection<BotProfile> _bots = new();
    private bool _loadFailed;

    public BotManagementWindow()
    {
        InitializeComponent();
        BotsGrid.ItemsSource = _bots;
        LoadChannels();
        LoadBots();
    }

    private void LoadChannels()
    {
        var names = new List<string> { "بدون کانال" };
        try
        {
            if (File.Exists(_channelsFile))
            {
                using var document = JsonDocument.Parse(File.ReadAllText(_channelsFile));
                names.AddRange(document.RootElement.EnumerateArray()
                    .Where(x => x.ValueKind == JsonValueKind.Object &&
                                x.TryGetProperty("Name", out var value) &&
                                value.ValueKind == JsonValueKind.String &&
                                !string.IsNullOrWhiteSpace(value.GetString()))
                    .Select(x => x.GetProperty("Name").GetString()!.Trim())
                    .Distinct(StringComparer.OrdinalIgnoreCase));
            }

            ChannelComboBox.ItemsSource = names;
            ChannelComboBox.SelectedIndex = 0;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException)
        {
            ChannelComboBox.ItemsSource = new[] { "بدون کانال" };
            ChannelComboBox.SelectedIndex = 0;
            StatusText.Text = "خواندن کانال‌ها ناموفق بود.";
        }
    }

    private void LoadBots()
    {
        try
        {
            if (!File.Exists(_botsFile))
                return;

            var loaded = _botRepository.GetAllAsync().GetAwaiter().GetResult().ToList()
                ?? throw new InvalidDataException("فهرست پروفایل‌ها نامعتبر است.");

            foreach (var bot in loaded)
            {
                if (string.IsNullOrWhiteSpace(bot.Id) ||
                    string.IsNullOrWhiteSpace(bot.Name) ||
                    bot.Platform is not ("Rubika" or "Telegram" or "Other"))
                    throw new InvalidDataException("یکی از پروفایل‌ها ساختار معتبر ندارد.");

                bot.ConnectionStatus = "تعریف‌شده؛ بدون اتصال API";
                _bots.Add(bot);
            }

            SortBots();
            StatusText.Text = $"{_bots.Count} پروفایل بارگذاری شد.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException)
        {
            _loadFailed = true;
            MessageBox.Show(this,
                "فایل پروفایل‌ها قابل خواندن نیست. برای جلوگیری از بازنویسی اطلاعات، ذخیره‌سازی غیرفعال شد.\n\n" + ex.Message,
                "خطا در اطلاعات ربات‌ها", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void AddBot_Click(object sender, RoutedEventArgs e)
    {
        var name = BotNameBox.Text.Trim();
        if (name.Length < 2)
        {
            MessageBox.Show(this, "برای پروفایل یک نام معتبر وارد کنید.", "نام لازم است",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            BotNameBox.Focus();
            return;
        }

        if (PlatformComboBox.SelectedItem is not ComboBoxItem platformItem ||
            platformItem.Tag is not string platform)
        {
            MessageBox.Show(this, "سکوی هدف را انتخاب کنید.", "انتخاب سکو",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (_bots.Any(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase) &&
                           x.Platform == platform))
        {
            MessageBox.Show(this, "پروفایلی با همین نام و سکو قبلاً ثبت شده است.", "پروفایل تکراری",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var channel = ChannelComboBox.SelectedItem as string;
        _bots.Add(new BotProfile
        {
            Id = Guid.NewGuid().ToString("N"),
            Name = name,
            Platform = platform,
            ChannelName = channel == "بدون کانال" ? "" : channel ?? "",
            Description = DescriptionBox.Text.Trim(),
            ConnectionStatus = "تعریف‌شده؛ بدون اتصال API"
        });

        SortBots();
        BotNameBox.Clear();
        DescriptionBox.Clear();
        StatusText.Text = "پروفایل به فهرست محلی اضافه شد؛ برای ماندگاری ذخیره کنید.";
    }

    private void RemoveBot_Click(object sender, RoutedEventArgs e)
    {
        if (BotsGrid.SelectedItem is not BotProfile selected)
        {
            MessageBox.Show(this, "ابتدا یک پروفایل را انتخاب کنید.", "انتخاب پروفایل",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        if (MessageBox.Show(this, $"پروفایل «{selected.Name}» حذف شود؟", "تأیید حذف",
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;

        _bots.Remove(selected);
        StatusText.Text = "پروفایل از فهرست حذف شد؛ برای ثبت نهایی ذخیره کنید.";
    }

    private void ToggleBot_Click(object sender, RoutedEventArgs e)
    {
        if (BotsGrid.SelectedItem is not BotProfile selected)
        {
            MessageBox.Show(this, "ابتدا یک پروفایل را انتخاب کنید.", "انتخاب پروفایل",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        selected.IsEnabled = !selected.IsEnabled;
        BotsGrid.Items.Refresh();
        StatusText.Text = selected.IsEnabled
            ? $"پروفایل «{selected.Name}» فعال شد؛ برای ثبت نهایی ذخیره کنید."
            : $"پروفایل «{selected.Name}» غیرفعال شد؛ برای ثبت نهایی ذخیره کنید.";
    }
    private void SaveBots_Click(object sender, RoutedEventArgs e)
    {
        if (_loadFailed)
        {
            MessageBox.Show(this, "به دلیل خطا در بارگذاری فایل قبلی، ذخیره‌سازی متوقف است.",
                "ذخیره‌سازی متوقف شد", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        try
        {
            _botRepository.ReplaceAllAsync(_bots.ToList()).GetAwaiter().GetResult();
            StatusText.Text = "Bot profiles saved: " + _bots.Count + ".";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException or AggregateException)
        {
            var cause = ex is AggregateException aggregate ? aggregate.GetBaseException() : ex;
            MessageBox.Show(this, cause.Message, "Bot profile save error", MessageBoxButton.OK, MessageBoxImage.Error);
            StatusText.Text = "Bot profile save failed.";
        }
    }

    private void SortBots()
    {
        var sorted = _bots.OrderBy(x => x.Name, StringComparer.CurrentCulture).ToList();
        _bots.Clear();
        foreach (var bot in sorted)
            _bots.Add(bot);
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}

public sealed class BotProfile
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "";
    public string Platform { get; set; } = "Rubika";
    public string PlatformLabel => Platform switch
    {
        "Rubika" => "روبیکا",
        "Telegram" => "تلگرام",
        _ => "سایر"
    };
    public string ChannelName { get; set; } = "";
    public string Description { get; set; } = "";
    public bool IsEnabled { get; set; } = true;
    public string ActivationStatus => IsEnabled ? "فعال" : "غیرفعال";
    public string ConnectionStatus { get; set; } = "تعریف‌شده؛ بدون اتصال API";
}
