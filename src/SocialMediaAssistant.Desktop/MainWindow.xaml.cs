using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Globalization;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using Microsoft.Win32;
using System.Xml.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using SocialMediaAssistant.Core.Storage;

namespace SocialMediaAssistant.Desktop;

public partial class MainWindow : Window
{
    private readonly JsonFileStore _store = WindowsDataDirectoryProvider.CreateStore();
    private readonly ObservableCollection<ChannelItem> _channels = new();
    private readonly ObservableCollection<RelatedChannelResult> _searchResults = new();
    private readonly ObservableCollection<ContactItem> _contacts = new();
    private readonly ObservableCollection<InteractionRecord> _history = new();
    private bool _channelsLoadFailed;
    private bool _contactsLoadFailed;
    private bool _historyLoadFailed;
    private bool _searchResultsLoadFailed;
    private Window? _rubikaBrowserWindow;
    private Window? _rubikaChannelPickerWindow;
    private readonly string _historyFile = Path.Combine(WindowsDataDirectoryProvider.DataDirectory, "interaction_history.json");
    private readonly string _searchResultsFile = Path.Combine(WindowsDataDirectoryProvider.DataDirectory, "search_results.json");
    private readonly string _productsFile = Path.Combine(WindowsDataDirectoryProvider.DataDirectory, "product_catalog.json");
    private ICollectionView _contactsView = null!;
    private readonly string _contactsFile = Path.Combine(WindowsDataDirectoryProvider.DataDirectory, "contacts.json");
    private static readonly HttpClient SearchHttpClient = new()
    {
        Timeout = TimeSpan.FromSeconds(20)
    };
    private ICollectionView _channelsView = null!;
    private readonly string _dataFile = Path.Combine(WindowsDataDirectoryProvider.DataDirectory, "channels.json");

    public MainWindow()
    {
        InitializeComponent();
        _channelsView = CollectionViewSource.GetDefaultView(_channels);
        _channelsView.Filter = FilterChannels;
        ChannelsGrid.ItemsSource = _channelsView;
        SearchResultsGrid.ItemsSource = _searchResults;
        LoadSearchResults();
        _contactsView = CollectionViewSource.GetDefaultView(_contacts);
        _contactsView.Filter = FilterContacts;
        ContactsGrid.ItemsSource = _contactsView;
        HistoryGrid.ItemsSource = _history;
        LoadChannels();
        LoadContacts();
        LoadHistory();
        Closed += (_, _) =>
        {
            if (_rubikaBrowserWindow is { IsVisible: true })
                _rubikaBrowserWindow.Close();
            if (_rubikaChannelPickerWindow is { IsVisible: true })
                _rubikaChannelPickerWindow.Close();
        };
    }

    private void HideContentSections()
    {
        ChannelManagementSection.Visibility = Visibility.Collapsed;
        ToolsSection.Visibility = Visibility.Collapsed;
        ContactsSection.Visibility = Visibility.Collapsed;
        HistorySection.Visibility = Visibility.Collapsed;
        MarketingSection.Visibility = Visibility.Collapsed;
        AdminSection.Visibility = Visibility.Collapsed;
    }

    private void NavigateToElement(FrameworkElement element, string message, Button activeButton)
    {
        MainContentScrollViewer.UpdateLayout();
        element.UpdateLayout();
        var position = element.TransformToAncestor(MainContentScrollViewer)
            .Transform(new System.Windows.Point(0, 0));
        MainContentScrollViewer.ScrollToVerticalOffset(
            Math.Max(0, MainContentScrollViewer.VerticalOffset + position.Y - 12));

        foreach (var button in new[] { DashboardNavButton, ChannelsNavButton, ProductsNavButton, WarehouseNavButton, BotsNavButton,
                     SendMessageNavButton, ScheduleNavButton, SettingsNavButton, SeoNavButton, AdminNavButton })
        {
            button.Background = new System.Windows.Media.SolidColorBrush(
                System.Windows.Media.Color.FromRgb(41, 57, 67));
            button.Foreground = System.Windows.Media.Brushes.White;
        }

        activeButton.Background = new System.Windows.Media.SolidColorBrush(
            System.Windows.Media.Color.FromRgb(112, 132, 143));
        activeButton.Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(247, 250, 252));
        StatusText.Text = message;
    }

    private void NavigateDashboard_Click(object sender, RoutedEventArgs e)
    {
        HideContentSections();
        DashboardStatsPanel.Visibility = Visibility.Visible;
        MainContentScrollViewer.ScrollToTop();
        UpdateDashboardStats();
        foreach (var button in new[] { DashboardNavButton, ChannelsNavButton, ProductsNavButton, WarehouseNavButton, BotsNavButton,
                     SendMessageNavButton, ScheduleNavButton, SettingsNavButton, SeoNavButton, AdminNavButton })
        {
            button.Background = new System.Windows.Media.SolidColorBrush(
                System.Windows.Media.Color.FromRgb(41, 57, 67));
            button.Foreground = System.Windows.Media.Brushes.White;
        }
        DashboardNavButton.Background = new System.Windows.Media.SolidColorBrush(
            System.Windows.Media.Color.FromRgb(112, 132, 143));
        DashboardNavButton.Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(247, 250, 252));
        StatusText.Text = "داشبورد: نمای کلی و آمار ثبت‌شده برنامه.";
    }

    private void NavigateChannels_Click(object sender, RoutedEventArgs e)
    {
        HideContentSections();
        DashboardStatsPanel.Visibility = Visibility.Collapsed;
        ChannelManagementSection.Visibility = Visibility.Visible;
        NavigateToElement(ChannelManagementSection, "مدیریت کانال‌ها: افزودن، ویرایش، حذف، جست‌وجو و آمار.", ChannelsNavButton);
    }

    private void NavigateProducts_Click(object sender, RoutedEventArgs e)
    {
        HideContentSections();
        DashboardStatsPanel.Visibility = Visibility.Collapsed;
        foreach (var button in new[] { DashboardNavButton, ChannelsNavButton, ProductsNavButton,
                     BotsNavButton, SendMessageNavButton, ScheduleNavButton, SettingsNavButton, SeoNavButton, AdminNavButton })
        {
            button.Background = new System.Windows.Media.SolidColorBrush(
                System.Windows.Media.Color.FromRgb(41, 57, 67));
            button.Foreground = System.Windows.Media.Brushes.White;
        }
        ProductsNavButton.Background = new System.Windows.Media.SolidColorBrush(
            System.Windows.Media.Color.FromRgb(112, 132, 143));
        ProductsNavButton.Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(247, 250, 252));
        StatusText.Text = "کاتالوگ کالاها باز شد؛ اطلاعات در فایل مستقل ذخیره می‌شود.";
        var window = new ProductCatalogWindow { Owner = this };
        window.ShowDialog();
    }

    private void NavigateWarehouse_Click(object sender, RoutedEventArgs e)
    {
        foreach (var button in new[] { DashboardNavButton, ChannelsNavButton, ProductsNavButton, WarehouseNavButton,
                     BotsNavButton, SendMessageNavButton, ScheduleNavButton, SettingsNavButton, SeoNavButton, AdminNavButton })
        {
            button.Background = new System.Windows.Media.SolidColorBrush(
                System.Windows.Media.Color.FromRgb(41, 57, 67));
            button.Foreground = System.Windows.Media.Brushes.White;
        }
        WarehouseNavButton.Background = new System.Windows.Media.SolidColorBrush(
            System.Windows.Media.Color.FromRgb(112, 132, 143));
        WarehouseNavButton.Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(247, 250, 252));
        var window = new WarehouseWindow { Owner = this };
        window.ShowDialog();
    }

    private void NavigateBots_Click(object sender, RoutedEventArgs e)
    {
        foreach (var button in new[] { DashboardNavButton, ChannelsNavButton, ProductsNavButton, WarehouseNavButton, BotsNavButton,
                     SendMessageNavButton, ScheduleNavButton, SettingsNavButton, SeoNavButton, AdminNavButton })
        {
            button.Background = new System.Windows.Media.SolidColorBrush(
                System.Windows.Media.Color.FromRgb(41, 57, 67));
            button.Foreground = System.Windows.Media.Brushes.White;
        }

        BotsNavButton.Background = new System.Windows.Media.SolidColorBrush(
            System.Windows.Media.Color.FromRgb(112, 132, 143));
        BotsNavButton.Foreground = new System.Windows.Media.SolidColorBrush(
            System.Windows.Media.Color.FromRgb(247, 250, 252));

        StatusText.Text = "مدیریت پروفایل‌های ربات باز شد؛ اتصال API هنوز پیکربندی نشده است.";
        var window = new BotManagementWindow { Owner = this };
        window.ShowDialog();
    }

    private void NavigateSendMessage_Click(object sender, RoutedEventArgs e)
    {
        HideContentSections();
        DashboardStatsPanel.Visibility = Visibility.Collapsed;
        ContactsSection.Visibility = Visibility.Visible;
        HistorySection.Visibility = Visibility.Visible;
        NavigateToElement(ContactsSection, "مدیریت مخاطبین و تاریخچه تعاملات در یک بخش مستقل قرار دارد.", SendMessageNavButton);
    }

    private void NavigateSchedule_Click(object sender, RoutedEventArgs e)
    {
        foreach (var button in new[] { DashboardNavButton, ChannelsNavButton, ProductsNavButton, WarehouseNavButton, BotsNavButton,
                     SendMessageNavButton, ScheduleNavButton, SettingsNavButton, SeoNavButton, AdminNavButton })
        {
            button.Background = new System.Windows.Media.SolidColorBrush(
                System.Windows.Media.Color.FromRgb(41, 57, 67));
            button.Foreground = System.Windows.Media.Brushes.White;
        }

        ScheduleNavButton.Background = new System.Windows.Media.SolidColorBrush(
            System.Windows.Media.Color.FromRgb(112, 132, 143));
        ScheduleNavButton.Foreground = new System.Windows.Media.SolidColorBrush(
            System.Windows.Media.Color.FromRgb(247, 250, 252));

        StatusText.Text = "پنجره زمان‌بندی محتوا باز شد.";
        var window = new ScheduleWindow { Owner = this };
        window.ShowDialog();
    }
    private void NavigateSeo_Click(object sender, RoutedEventArgs e)
    {
        HideContentSections();
        DashboardStatsPanel.Visibility = Visibility.Collapsed;
        MarketingSection.Visibility = Visibility.Visible;
        NavigateToElement(MarketingSection, "بخش سئو و بازاریابی برای موضوعات مجاز.", SeoNavButton);
    }

    private void NavigateAdmin_Click(object sender, RoutedEventArgs e)
    {
        HideContentSections();
        DashboardStatsPanel.Visibility = Visibility.Collapsed;
        AdminSection.Visibility = Visibility.Visible;
        UpdateDashboardStats();
        NavigateToElement(AdminSection, "پنل مدیر کل محلی: آمار کلی، بررسی سلامت داده‌ها و پشتیبان‌گیری.", AdminNavButton);
    }

    private void NavigateSettings_Click(object sender, RoutedEventArgs e)
    {
        HideContentSections();
        DashboardStatsPanel.Visibility = Visibility.Collapsed;
        ToolsSection.Visibility = Visibility.Visible;
        NavigateToElement(ToolsSection, "تنظیمات و نگهداری: اعتبارسنجی، گزارش CSV، پشتیبان‌گیری و بازیابی.", SettingsNavButton);
    }

    private void MinimizeWindow_Click(object sender, RoutedEventArgs e)
    {
        WindowState = WindowState.Minimized;
    }

    private void ToggleMaximizeWindow_Click(object sender, RoutedEventArgs e)
    {
        WindowState = WindowState == WindowState.Maximized
            ? WindowState.Normal
            : WindowState.Maximized;
        UpdateMaximizeButton();
    }

    private void MainWindow_StateChanged(object? sender, EventArgs e)
    {
        UpdateMaximizeButton();
    }

    private void UpdateMaximizeButton()
    {
        if (MaximizeButton is null) return;
        var maximized = WindowState == WindowState.Maximized;
        MaximizeButton.Content = maximized ? "❐" : "□";
        MaximizeButton.ToolTip = maximized ? "بازگردانی اندازه" : "بزرگ‌نمایی";
    }

    private void CloseWindow_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }

    private static List<T> DeserializeRequiredList<T>(string json, string fileName) where T : class
    {
        var items = JsonSerializer.Deserialize<List<T>>(json)
            ?? throw new InvalidDataException($"محتوای {fileName} باید یک آرایه JSON معتبر باشد.");

        if (items.Any(item => item is null))
            throw new InvalidDataException($"محتوای {fileName} شامل رکورد خالی است.");

        return items;
    }

    private static string ReadBackupJson(string path, string fileName)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException($"فایل {fileName} در نسخه پشتیبان پیدا نشد.", path);

        var info = new FileInfo(path);
        if (info.Length == 0)
            throw new InvalidDataException($"فایل {fileName} در نسخه پشتیبان خالی است.");

        var json = File.ReadAllText(path);
        if (string.IsNullOrWhiteSpace(json))
            throw new InvalidDataException($"فایل {fileName} فقط شامل فاصله یا نویسه خالی است.");

        return json;
    }

    private static string FormatRestoreFailure(Exception exception)
    {
        if (exception is AggregateException aggregate)
        {
            var details = string.Join("؛ ", aggregate.Flatten().InnerExceptions
                .Select(item => item.Message).Where(message => !string.IsNullOrWhiteSpace(message)));
            return "بازیابی با خطا روبه‌رو شد و بازگردانی کامل اطلاعات قبلی تأیید نشد. " +
                "نسخه اضطراری را حفظ کنید و پیش از هر تلاش دوباره، وضعیت فایل‌ها را بررسی کنید. " + details;
        }

        if (exception is IOException && exception.Message.StartsWith(
            "بازیابی انجام نشد؛ فایل‌های قبلی", StringComparison.Ordinal))
            return "بازیابی انجام نشد؛ فایل‌های قبلی با موفقیت به وضعیت پیشین بازگردانده شدند.";

        return exception switch
        {
            FileNotFoundException => "یکی از فایل‌های لازم نسخه پشتیبان پیدا نشد. فایل‌ها و manifest را بررسی کنید.",
            DirectoryNotFoundException => "پوشه نسخه پشتیبان یا مسیر داده در دسترس نیست.",
            UnauthorizedAccessException => "دسترسی خواندن یا نوشتن فایل‌های بازیابی وجود ندارد.",
            JsonException => "ساختار JSON یکی از فایل‌های نسخه پشتیبان معتبر نیست.",
            InvalidDataException => exception.Message,
            IOException => "هنگام خواندن یا نوشتن فایل‌های بازیابی خطای ورودی/خروجی رخ داد. " + exception.Message,
            _ => "خطای پیش‌بینی‌نشده هنگام بازیابی رخ داد. " + exception.Message
        };
    }

    private static void ValidateRestoredData(
        IReadOnlyList<ChannelItem>? channels,
        IReadOnlyList<ContactItem>? contacts,
        IReadOnlyList<InteractionRecord>? history,
        IReadOnlyList<RelatedChannelResult>? searchResults)
    {
        if (channels is not null)
        {
            foreach (var item in channels)
            {
                if (string.IsNullOrWhiteSpace(item.Name))
                    throw new InvalidDataException("در channels.json کانالی بدون نام وجود دارد.");
                if (item.RelevanceScore < -1 || item.RelevanceScore > 100)
                    throw new InvalidDataException($"امتیاز ارتباط کانال «{item.Name}» خارج از محدوده مجاز است.");
                if (item.Name is null || item.Address is null || item.Status is null || item.AddedAt is null || item.ReviewNotes is null)
                    throw new InvalidDataException("یکی از فیلدهای کانال مقدار null دارد.");
            }
        }

        if (contacts is not null)
        {
            foreach (var item in contacts)
            {
                if (string.IsNullOrWhiteSpace(item.Name) || string.IsNullOrWhiteSpace(item.Address))
                    throw new InvalidDataException("هر مخاطب بازیابی‌شده باید نام و شناسه/نشانی داشته باشد.");
                if (item.HasConsent && string.IsNullOrWhiteSpace(item.Address))
                    throw new InvalidDataException("مخاطب دارای رضایت ثبت‌شده باید شناسه معتبر داشته باشد.");
                if (item.Name is null || item.Address is null || item.Notes is null || item.AddedAt is null)
                    throw new InvalidDataException("یکی از فیلدهای مخاطب مقدار null دارد.");
            }
        }

        if (history is not null)
        {
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var item in history)
            {
                if (string.IsNullOrWhiteSpace(item.Id) || !ids.Add(item.Id))
                    throw new InvalidDataException("شناسه خالی یا تکراری در تاریخچه تعاملات وجود دارد.");
                if (string.IsNullOrWhiteSpace(item.ContactName) || string.IsNullOrWhiteSpace(item.ContactAddress))
                    throw new InvalidDataException("هر رویداد تاریخچه باید نام و شناسه مخاطب داشته باشد.");
                if (item.Type is not ("DraftPrepared" or "Approved" or "Sent"))
                    throw new InvalidDataException($"نوع رویداد تاریخچه معتبر نیست: {item.Type}");
                if (item.CreatedAt == default || item.CreatedAt == DateTimeOffset.MinValue || item.CreatedAt == DateTimeOffset.MaxValue)
                    throw new InvalidDataException("زمان یکی از رویدادهای تاریخچه معتبر نیست.");
                if (item.CooldownDays < 0 || item.CooldownDays > 30)
                    throw new InvalidDataException("فاصله ارتباط در تاریخچه باید بین صفر تا ۳۰ روز باشد.");
                if (item.ContactName is null || item.ContactAddress is null || item.Details is null)
                    throw new InvalidDataException("یکی از فیلدهای تاریخچه مقدار null دارد.");
            }

            foreach (var group in history.GroupBy(
                item => item.ContactAddress.Trim(), StringComparer.OrdinalIgnoreCase))
            {
                var hasDraft = false;
                var hasApproval = false;
                foreach (var item in group.OrderBy(item => item.CreatedAt))
                {
                    switch (item.Type)
                    {
                        case "DraftPrepared":
                            hasDraft = true;
                            hasApproval = false;
                            break;
                        case "Approved":
                            if (!hasDraft || hasApproval)
                                throw new InvalidDataException("تأیید تاریخچه بدون پیش‌نویس تازه یا با تأیید تکراری ثبت شده است.");
                            hasApproval = true;
                            break;
                        case "Sent":
                            if (!hasDraft || !hasApproval)
                                throw new InvalidDataException("رویداد ارسال در تاریخچه، پیش‌نویس و تأیید معتبر قبلی ندارد.");
                            hasDraft = false;
                            hasApproval = false;
                            break;
                    }
                }
            }
        }

        if (searchResults is not null)
        {
            var urls = new HashSet<string>(StringComparer.Ordinal);
            foreach (var item in searchResults)
            {
                if (string.IsNullOrWhiteSpace(item.Url) ||
                    !Uri.TryCreate(item.Url, UriKind.Absolute, out var uri) ||
                    uri.Scheme != Uri.UriSchemeHttps ||
                    (uri.Host != "rubika.ir" && !uri.Host.EndsWith(".rubika.ir", StringComparison.OrdinalIgnoreCase)))
                    throw new InvalidDataException("نشانی یکی از نتایج جست‌وجو HTTPS معتبر از دامنه روبیکا نیست.");
                if (!urls.Add(NormalizeRubikaAddress(item.Url)))
                    throw new InvalidDataException("نشانی تکراری در نتایج جست‌وجوی پشتیبان وجود دارد.");
                if (item.Score < -1 || item.Score > 100)
                    throw new InvalidDataException("امتیاز یکی از نتایج جست‌وجو خارج از محدوده مجاز است.");
                if (item.Title is null || item.Description is null || item.Relevance is null || item.Topic is null || item.ReviewNotes is null)
                    throw new InvalidDataException("یکی از فیلدهای نتیجه جست‌وجو مقدار null دارد.");
            }
        }
    }

    private void LoadChannels()
    {
        try
        {
            if (File.Exists(_dataFile))
            {
                var json = File.ReadAllText(_dataFile);
                _ = DeserializeRequiredList<ChannelItem>(json, "channels.json");
                var items = _store.ReadListAsync<ChannelItem>("channels.json").GetAwaiter().GetResult();
                foreach (var item in items)
                    _channels.Add(item);
            }

            UpdateCount();
            StatusText.Text = "فهرست کانال‌ها بارگذاری شد.";
        }
        catch (Exception ex)
        {
            _channelsLoadFailed = true;
            MessageBox.Show(this,
                "فایل اصلی کانال‌ها قابل خواندن نیست. برای جلوگیری از ازدست‌رفتن اطلاعات، ذخیره روی این فایل تا بازیابی یا اصلاح دستی غیرفعال می‌ماند.\n\n" + ex.Message,
                "خطا در خواندن اطلاعات", MessageBoxButton.OK, MessageBoxImage.Error);
            StatusText.Text = "بارگذاری کانال‌ها ناموفق بود؛ ذخیره محافظت‌شده است.";
        }
    }

    private static void WriteAtomically(string path, string content)
    {
        // اعتبارسنجی قبل از ایجاد فایل موقت؛ محتوای نامعتبر نباید به فایل اصلی برسد.
        using (JsonDocument.Parse(content))
        {
        }

        var directory = Path.GetDirectoryName(path)
            ?? throw new InvalidOperationException("مسیر پوشه فایل مشخص نیست.");
        Directory.CreateDirectory(directory);

        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(
                temp, FileMode.CreateNew, FileAccess.Write, FileShare.None,
                4096, FileOptions.WriteThrough))
            {
                using (var writer = new StreamWriter(stream, new UTF8Encoding(false), 4096, true))
                {
                    writer.Write(content);
                    writer.Flush();
                }
                stream.Flush(true);
            }

            // فایل موقت پس از نوشتن دوباره خوانده و parse می‌شود؛ سپس commit انجام می‌گیرد.
            using (JsonDocument.Parse(File.ReadAllText(temp)))
            {
            }

            File.Move(temp, path, true);
        }
        finally
        {
            if (File.Exists(temp))
                File.Delete(temp);
        }
    }

    private void SaveChannels()
    {
        if (_channelsLoadFailed)
        {
            MessageBox.Show(this,
                "ذخیره کانال‌ها متوقف شد؛ ابتدا فایل خراب را از نسخه پشتیبان معتبر بازیابی کنید. فایل اصلی عمداً بازنویسی نمی‌شود.",
                "حفاظت از اطلاعات", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        try
        {
            var options = new JsonSerializerOptions { WriteIndented = true };
            var json = JsonSerializer.Serialize(_channels, options);
            _store.WriteListAsync("channels.json", _channels.ToList()).GetAwaiter().GetResult();

            UpdateCount();
            StatusText.Text = "اطلاعات کانال‌ها ذخیره شد.";
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "خطا در ذخیره اطلاعات",
                MessageBoxButton.OK, MessageBoxImage.Error);
            StatusText.Text = "ذخیره اطلاعات ناموفق بود.";
        }
    }

    private void UpdateCount()
    {
        ChannelCountText.Text = _channels.Count.ToString("N0", CultureInfo.GetCultureInfo("fa-IR"));
        UpdateDashboardStats();
    }

    private void UpdateDashboardStats()
    {
        if (ReviewedChannelCountText is null) return;

        var culture = CultureInfo.GetCultureInfo("fa-IR");
        ReviewedChannelCountText.Text = _channels.Sum(x => x.FollowerCount).ToString("N0", culture);
        HighRelevanceCountText.Text = _channels.Sum(x => x.PostCount).ToString("N0", culture);
        ConsentedContactsCountText.Text = _channels.Sum(x => x.FollowerGained).ToString("N0", culture);
        SentInteractionsCountText.Text = _channels.Sum(x => x.FollowerLost).ToString("N0", culture);
        NetFollowersText.Text = _channels.Sum(x => x.FollowerNet).ToString("+N0;-N0;0", culture);
        if (AdminChannelsCountText is not null)
            AdminChannelsCountText.Text = _channels.Count.ToString("N0", culture);
        if (AdminContactsCountText is not null)
            AdminContactsCountText.Text = _contacts.Count.ToString("N0", culture);
        if (AdminHistoryCountText is not null)
            AdminHistoryCountText.Text = _history.Count.ToString("N0", culture);
    }

    private bool FilterChannels(object item)
    {
        if (item is not ChannelItem channel)
            return false;

        var query = ChannelSearchBox.Text.Trim();
        var matchesSearch = string.IsNullOrEmpty(query)
            || channel.Name.Contains(query, StringComparison.OrdinalIgnoreCase)
            || channel.Address.Contains(query, StringComparison.OrdinalIgnoreCase);
        if (!matchesSearch) return false;

        var statusFilter = (ChannelStatusFilterComboBox?.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "all";
        var matchesStatus = statusFilter switch
        {
            "local" => channel.Status == "ثبت محلی",
            "review" => channel.Status == "نیازمند بررسی",
            "reviewed" => channel.Status == "بررسی‌شده",
            "active" => channel.Status == "فعال",
            "inactive" => channel.Status == "غیرفعال",
            _ => true
        };
        if (!matchesStatus) return false;

        var scoreFilter = (ChannelScoreFilterComboBox?.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "all";
        return scoreFilter switch
        {
            "high" => channel.RelevanceScore >= 70,
            "medium" => channel.RelevanceScore >= 40 && channel.RelevanceScore < 70,
            "low" => channel.RelevanceScore >= 0 && channel.RelevanceScore < 40,
            "unreviewed" => channel.RelevanceScore < 0,
            _ => true
        };
    }

    private void ChannelSearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_channelsView is not null)
            _channelsView.Refresh();
    }

    private void ChannelViewOptions_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_channelsView is null) return;
        _channelsView.SortDescriptions.Clear();
        var sort = (ChannelSortComboBox?.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "date";
        if (sort == "score")
            _channelsView.SortDescriptions.Add(new SortDescription(nameof(ChannelItem.RelevanceScore), ListSortDirection.Descending));
        else if (sort == "name")
            _channelsView.SortDescriptions.Add(new SortDescription(nameof(ChannelItem.Name), ListSortDirection.Ascending));
        else
            _channelsView.SortDescriptions.Add(new SortDescription(nameof(ChannelItem.AddedAt), ListSortDirection.Descending));
        _channelsView.Refresh();
    }

    private void ApplyDialogTheme(Window window)
    {
        window.Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(17, 26, 34));
        window.Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(242, 244, 239));

        foreach (var key in new object[]
        {
            typeof(TextBlock), typeof(TextBox), typeof(ComboBox), typeof(ComboBoxItem),
            typeof(Button), typeof(DataGrid), typeof(System.Windows.Controls.Primitives.DataGridColumnHeader),
            "FieldBackground", "FieldBorder", "SteelEdgeBrush", "SteelHatchBrush", "ButtonBlueBrush",
            "Muted", "Accent", "AccentGold", "Panel"
        })
        {
            if (TryFindResource(key) is { } resource)
                window.Resources[key] = resource;
        }
    }
    private void AddChannel_Click(object sender, RoutedEventArgs e)
    {
        if (_rubikaChannelPickerWindow is { IsVisible: true })
        {
            _rubikaChannelPickerWindow.Activate();
            return;
        }

        var picker = new Window
        {
            Title = "\u0627\u0646\u062a\u062e\u0627\u0628 \u06a9\u0627\u0646\u0627\u0644 \u0627\u0632 \u0631\u0648\u0628\u06cc\u06a9\u0627",
            Width = 1180,
            Height = 820,
            MinWidth = 850,
            MinHeight = 600,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Owner = this,
            FlowDirection = FlowDirection.LeftToRight,
            Background = System.Windows.Media.Brushes.White
        };
        ApplyDialogTheme(picker);

        var root = new Grid { FlowDirection = FlowDirection.RightToLeft };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var toolbar = new DockPanel { Margin = new Thickness(10), LastChildFill = true };
        var actions = new StackPanel { Orientation = Orientation.Horizontal };
        var backButton = new Button { Content = "\u0628\u0627\u0632\u06af\u0634\u062a", Margin = new Thickness(3), Padding = new Thickness(12, 7, 12, 7) };
        var reloadButton = new Button { Content = "\u062a\u0627\u0632\u0647\u200c\u0633\u0627\u0632\u06cc", Margin = new Thickness(3), Padding = new Thickness(12, 7, 12, 7) };
        var importButton = new Button
        {
            Content = "\u062b\u0628\u062a \u0627\u06cc\u0646 \u06a9\u0627\u0646\u0627\u0644 \u062f\u0631 \u0628\u0631\u0646\u0627\u0645\u0647",
            Margin = new Thickness(3),
            Padding = new Thickness(14, 7, 14, 7),
            Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(92, 83, 132))
        };
        actions.Children.Add(backButton);
        actions.Children.Add(reloadButton);
        actions.Children.Add(importButton);
        DockPanel.SetDock(actions, Dock.Right);
        toolbar.Children.Add(actions);

        var addressBox = new TextBox
        {
            IsReadOnly = true,
            MinWidth = 250,
            Height = 36,
            VerticalContentAlignment = VerticalAlignment.Center,
            Margin = new Thickness(4),
            FlowDirection = FlowDirection.LeftToRight
        };
        toolbar.Children.Add(addressBox);
        Grid.SetRow(toolbar, 0);
        root.Children.Add(toolbar);

        var profilePath = Path.Combine(WindowsDataDirectoryProvider.DataDirectory, "WebView2Profile");
        Directory.CreateDirectory(profilePath);
        var browser = new Microsoft.Web.WebView2.Wpf.WebView2
        {
            CreationProperties = new Microsoft.Web.WebView2.Wpf.CoreWebView2CreationProperties
            {
                UserDataFolder = profilePath,
                Language = "fa-IR"
            }
        };
        Grid.SetRow(browser, 1);
        root.Children.Add(browser);

        var status = new TextBlock
        {
            Text = "\u0631\u0648\u0628\u06cc\u06a9\u0627 \u062f\u0631 \u062d\u0627\u0644 \u0628\u0627\u0632 \u0634\u062f\u0646 \u0627\u0633\u062a...",
            Margin = new Thickness(12, 7, 12, 9),
            Foreground = System.Windows.Media.Brushes.DimGray,
            TextTrimming = TextTrimming.CharacterEllipsis,
            FlowDirection = FlowDirection.RightToLeft
        };
        Grid.SetRow(status, 2);
        root.Children.Add(status);
        picker.Content = root;

        backButton.Click += (_, _) =>
        {
            if (browser.CanGoBack) browser.GoBack();
        };
        reloadButton.Click += (_, _) => browser.Reload();

        browser.NavigationStarting += (_, args) =>
        {
            addressBox.Text = args.Uri;
            status.Text = "\u062f\u0631 \u062d\u0627\u0644 \u0628\u0627\u0632 \u06a9\u0631\u062f\u0646 \u0635\u0641\u062d\u0647...";
        };
        browser.NavigationCompleted += (_, args) =>
        {
            if (browser.Source is not null) addressBox.Text = browser.Source.ToString();
            status.Text = args.IsSuccess
                ? "\u0631\u0648\u0628\u06cc\u06a9\u0627 \u0622\u0645\u0627\u062f\u0647 \u0627\u0633\u062a. \u0648\u0627\u0631\u062f \u062d\u0633\u0627\u0628 \u0634\u0648\u060c \u06a9\u0627\u0646\u0627\u0644 \u0645\u0648\u0631\u062f\u0646\u0638\u0631 \u0631\u0627 \u0628\u0627\u0632 \u06a9\u0646 \u0648 \u0633\u067e\u0633 \u062b\u0628\u062a \u06a9\u0646."
                : "\u0628\u0627\u0632 \u06a9\u0631\u062f\u0646 \u0635\u0641\u062d\u0647 \u0645\u0648\u0641\u0642 \u0646\u0628\u0648\u062f: " + args.WebErrorStatus;
        };
        browser.CoreWebView2InitializationCompleted += (_, args) =>
        {
            if (!args.IsSuccess)
                status.Text = "\u062e\u0637\u0627 \u062f\u0631 \u0622\u0645\u0627\u062f\u0647\u200c\u0633\u0627\u0632\u06cc \u0645\u0631\u0648\u0631\u06af\u0631: " +
                    (args.InitializationException?.Message ?? "WebView2");
        };

        importButton.Click += (_, _) =>
        {
            if (!Uri.TryCreate(browser.Source?.ToString(), UriKind.Absolute, out var selectedUri) ||
                selectedUri.Scheme != Uri.UriSchemeHttps ||
                (selectedUri.Host != "rubika.ir" &&
                 !selectedUri.Host.EndsWith(".rubika.ir", StringComparison.OrdinalIgnoreCase)))
            {
                MessageBox.Show(picker,
                    "\u0627\u0648\u0644 \u062f\u0631 \u0631\u0648\u0628\u06cc\u06a9\u0627 \u0648\u0627\u0631\u062f \u0635\u0641\u062d\u0647 \u06a9\u0627\u0646\u0627\u0644 \u0645\u0648\u0631\u062f\u0646\u0638\u0631 \u0634\u0648.",
                    "\u0627\u0646\u062a\u062e\u0627\u0628 \u06a9\u0627\u0646\u0627\u0644", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var hasChannelRoute = selectedUri.AbsolutePath.Trim('/').Length > 0 ||
                selectedUri.Query.Length > 0 ||
                selectedUri.Fragment.Contains("c=", StringComparison.OrdinalIgnoreCase) ||
                selectedUri.Fragment.Contains("channel", StringComparison.OrdinalIgnoreCase);
            if (!hasChannelRoute)
            {
                MessageBox.Show(picker,
                    "\u0647\u0646\u0648\u0632 \u0635\u0641\u062d\u0647 \u062e\u0627\u0635 \u06a9\u0627\u0646\u0627\u0644 \u0628\u0627\u0632 \u0646\u0634\u062f\u0647. \u0627\u0632 \u0641\u0647\u0631\u0633\u062a \u0631\u0648\u0628\u06cc\u06a9\u0627 \u06cc\u06a9 \u06a9\u0627\u0646\u0627\u0644 \u0631\u0627 \u0627\u0646\u062a\u062e\u0627\u0628 \u0648 \u0628\u0627\u0632 \u06a9\u0646.",
                    "\u0627\u0646\u062a\u062e\u0627\u0628 \u06a9\u0627\u0646\u0627\u0644", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var existing = _channels.FirstOrDefault(x =>
                string.Equals(NormalizeRubikaChannelAddress(x.Address), NormalizeRubikaChannelAddress(selectedUri.ToString()), StringComparison.Ordinal));
            if (existing is not null)
            {
                MessageBox.Show(picker,
                    "\u0627\u06cc\u0646 \u06a9\u0627\u0646\u0627\u0644 \u0642\u0628\u0644\u0627\u064b \u062b\u0628\u062a \u0634\u062f\u0647 \u0627\u0633\u062a.",
                    "\u06a9\u0627\u0646\u0627\u0644 \u062a\u06a9\u0631\u0627\u0631\u06cc", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var nameDialog = new Window
            {
                Title = "\u062a\u0623\u06cc\u06cc\u062f \u0646\u0627\u0645 \u06a9\u0627\u0646\u0627\u0644",
                Width = 460,
                Height = 220,
                ResizeMode = ResizeMode.NoResize,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Owner = picker,
                FlowDirection = FlowDirection.RightToLeft
            };
            ApplyDialogTheme(nameDialog);
            var form = new StackPanel { Margin = new Thickness(20), FlowDirection = FlowDirection.RightToLeft };
            form.Children.Add(new TextBlock
            {
                Text = "\u0646\u0627\u0645 \u06a9\u0627\u0646\u0627\u0644 \u0631\u0627 \u0628\u0631\u0627\u06cc \u062b\u0628\u062a \u062f\u0631 \u0641\u0647\u0631\u0633\u062a \u0628\u0631\u0646\u0627\u0645\u0647 \u062a\u0623\u06cc\u06cc\u062f \u06a9\u0646:",
                Margin = new Thickness(0, 0, 0, 8)
            });
            var nameBox = new TextBox { Height = 36, Padding = new Thickness(9), FontSize = 14 };
            var pageTitle = browser.CoreWebView2?.DocumentTitle;
            if (!string.IsNullOrWhiteSpace(pageTitle) &&
                !pageTitle.Contains("Rubika", StringComparison.OrdinalIgnoreCase) &&
                !pageTitle.Contains("\u0631\u0648\u0628\u06cc\u06a9\u0627", StringComparison.Ordinal))
                nameBox.Text = pageTitle.Trim();
            form.Children.Add(nameBox);
            var save = new Button { Content = "\u062b\u0628\u062a \u06a9\u0627\u0646\u0627\u0644", Width = 120, HorizontalAlignment = HorizontalAlignment.Left };
            save.Click += (_, _) =>
            {
                if (string.IsNullOrWhiteSpace(nameBox.Text))
                {
                    MessageBox.Show(nameDialog, "\u0646\u0627\u0645 \u06a9\u0627\u0646\u0627\u0644 \u0631\u0627 \u0648\u0627\u0631\u062f \u06a9\u0646.");
                    return;
                }
                nameDialog.DialogResult = true;
            };
            form.Children.Add(save);
            nameDialog.Content = form;

            if (nameDialog.ShowDialog() != true) return;

            _channels.Add(new ChannelItem
            {
                Name = nameBox.Text.Trim(),
                Address = selectedUri.ToString(),
                AddedAt = DateTime.Now.ToString("yyyy/MM/dd HH:mm", CultureInfo.InvariantCulture),
                Status = "\u062b\u0628\u062a \u0645\u062d\u0644\u06cc"
            });
            SaveChannels();
            _channelsView.Refresh();
            StatusText.Text = "\u06a9\u0627\u0646\u0627\u0644 \u0628\u0627 \u0645\u0648\u0641\u0642\u06cc\u062a \u0627\u0632 \u0631\u0648\u0628\u06cc\u06a9\u0627 \u062f\u0631 \u0641\u0647\u0631\u0633\u062a \u062b\u0628\u062a \u0634\u062f.";
            picker.Close();
        };

        picker.Closed += (_, _) => _rubikaChannelPickerWindow = null;
        _rubikaChannelPickerWindow = picker;
        picker.Content = root;
        picker.Show();
        browser.Source = new Uri("https://web.rubika.ir");
    }

    private void EditChannel_Click(object sender, RoutedEventArgs e)
    {
        if (ChannelsGrid.SelectedItem is not ChannelItem selected)
        {
            MessageBox.Show(this, "ابتدا یک کانال را انتخاب کنید.",
                "انتخاب کانال", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var dialog = new Window
        {
            Title = "ویرایش کانال روبیکا",
            Width = 430,
            Height = 570,
            ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Owner = this,
            FlowDirection = FlowDirection.LeftToRight,
            Background = System.Windows.Media.Brushes.White,
            Foreground = System.Windows.Media.Brushes.Black
        };

        ApplyDialogTheme(dialog);
        var layout = new StackPanel { Margin = new Thickness(22), FlowDirection = FlowDirection.RightToLeft };
        layout.Children.Add(new TextBlock { Text = "نام کانال", Margin = new Thickness(0, 5, 0, 6) });
        var nameBox = new TextBox { Height = 34, Padding = new Thickness(7), FontSize = 14, Text = selected.Name };
        layout.Children.Add(nameBox);
        layout.Children.Add(new TextBlock { Text = "شناسه یا لینک کانال (اختیاری)", Margin = new Thickness(0, 15, 0, 6) });
        var addressBox = new TextBox { Height = 34, Padding = new Thickness(7), FontSize = 14, Text = selected.Address };
        layout.Children.Add(addressBox);
        layout.Children.Add(new TextBlock { Text = "وضعیت کانال", Margin = new Thickness(0, 15, 0, 6) });
        var statusBox = new ComboBox { Height = 34, Padding = new Thickness(7), FontSize = 14 };
        foreach (var status in new[] { "ثبت محلی", "نیازمند بررسی", "بررسی‌شده", "فعال", "غیرفعال" })
            statusBox.Items.Add(status);
        statusBox.SelectedItem = statusBox.Items.Contains(selected.Status) ? selected.Status : "نیازمند بررسی";
        layout.Children.Add(statusBox);

        TextBox AddMetric(string caption, int value)
        {
            layout.Children.Add(new TextBlock { Text = caption, Margin = new Thickness(0, 9, 0, 4) });
            var box = new TextBox { Height = 32, Padding = new Thickness(7), Text = value.ToString(CultureInfo.InvariantCulture) };
            layout.Children.Add(box);
            return box;
        }
        var followerCountBox = AddMetric("تعداد دنبال‌کننده فعلی", selected.FollowerCount);
        var postCountBox = AddMetric("تعداد کل پست‌ها", selected.PostCount);
        var followerGainedBox = AddMetric("ورودی دنبال‌کننده در دوره گزارش", selected.FollowerGained);
        var followerLostBox = AddMetric("خروجی دنبال‌کننده در دوره گزارش", selected.FollowerLost);

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(0, 20, 0, 0)
        };
        var saveButton = new Button { Content = "ذخیره تغییرات", Width = 120, Background = System.Windows.Media.Brushes.DarkSlateBlue };
        var cancelButton = new Button { Content = "انصراف", Width = 90, Margin = new Thickness(8, 5, 0, 5) };

        saveButton.Click += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(nameBox.Text))
            {
                MessageBox.Show(dialog, "نام کانال را وارد کنید.",
                    "اطلاعات ناقص", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (!int.TryParse(followerCountBox.Text, out var followerCount) || followerCount < 0 ||
                !int.TryParse(postCountBox.Text, out var postCount) || postCount < 0 ||
                !int.TryParse(followerGainedBox.Text, out var followerGained) || followerGained < 0 ||
                !int.TryParse(followerLostBox.Text, out var followerLost) || followerLost < 0)
            {
                MessageBox.Show(dialog, "آمار باید عدد صحیح و نامنفی باشد.", "آمار نامعتبر",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            dialog.DialogResult = true;
        };
        cancelButton.Click += (_, _) => dialog.DialogResult = false;
        buttons.Children.Add(saveButton);
        buttons.Children.Add(cancelButton);
        layout.Children.Add(buttons);
        dialog.Content = layout;

        if (dialog.ShowDialog() != true)
            return;

        selected.Name = nameBox.Text.Trim();
        selected.Address = addressBox.Text.Trim();
        selected.Status = statusBox.SelectedItem?.ToString() ?? "نیازمند بررسی";
        selected.FollowerCount = int.Parse(followerCountBox.Text, CultureInfo.InvariantCulture);
        selected.PostCount = int.Parse(postCountBox.Text, CultureInfo.InvariantCulture);
        selected.FollowerGained = int.Parse(followerGainedBox.Text, CultureInfo.InvariantCulture);
        selected.FollowerLost = int.Parse(followerLostBox.Text, CultureInfo.InvariantCulture);
        ChannelsGrid.Items.Refresh();
        SaveChannels();
        StatusText.Text = "اطلاعات کانال ویرایش شد.";
    }

    private void RemoveChannel_Click(object sender, RoutedEventArgs e)
    {
        if (ChannelsGrid.SelectedItem is not ChannelItem selected)
        {
            MessageBox.Show(this, "ابتدا یک کانال را انتخاب کنید.",
                "انتخاب کانال", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var result = MessageBox.Show(this,
            $"آیا از حذف کانال «{selected.Name}» مطمئن هستید؟",
            "تأیید حذف", MessageBoxButton.YesNo, MessageBoxImage.Question);

        if (result != MessageBoxResult.Yes)
            return;

        _channels.Remove(selected);
        SaveChannels();
    }

    private void LoadContacts()
    {
        try
        {
            if (File.Exists(_contactsFile))
            {
                var json = File.ReadAllText(_contactsFile);
                _ = DeserializeRequiredList<ContactItem>(json, "contacts.json");
                var items = _store.ReadListAsync<ContactItem>("contacts.json").GetAwaiter().GetResult();
                foreach (var item in items) _contacts.Add(item);
            }
            UpdateDashboardStats();
            StatusText.Text = "مخاطبین محلی بارگذاری شدند.";
        }
        catch (Exception ex)
        {
            _contactsLoadFailed = true;
            MessageBox.Show(this,
                "فایل مخاطبین قابل خواندن نیست. ذخیره روی این فایل تا بازیابی یا اصلاح دستی متوقف می‌ماند تا اطلاعات قبلی حفظ شود.\n\n" + ex.Message,
                "خطا در بارگذاری مخاطبین", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void SaveContacts()
    {
        if (_contactsLoadFailed)
        {
            MessageBox.Show(this,
                "ذخیره مخاطبین متوقف شد؛ ابتدا فایل را از نسخه پشتیبان معتبر بازیابی کنید. فایل اصلی بازنویسی نمی‌شود.",
                "حفاظت از اطلاعات", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        try
        {
            var json = JsonSerializer.Serialize(_contacts, new JsonSerializerOptions { WriteIndented = true });
            _store.WriteListAsync("contacts.json", _contacts.ToList()).GetAwaiter().GetResult();
            UpdateDashboardStats();
            StatusText.Text = "فهرست مخاطبین ذخیره شد.";
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "خطا در ذخیره مخاطبین",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private bool FilterContacts(object item)
    {
        if (item is not ContactItem contact) return false;
        var query = ContactSearchBox?.Text?.Trim() ?? "";
        return string.IsNullOrWhiteSpace(query)
            || contact.Name.Contains(query, StringComparison.OrdinalIgnoreCase)
            || contact.Address.Contains(query, StringComparison.OrdinalIgnoreCase);
    }

    private void ContactSearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_contactsView is not null) _contactsView.Refresh();
    }

    private ContactItem? ShowContactDialog(ContactItem? existing)
    {
        var dialog = new Window
        {
            Title = existing is null ? "افزودن مخاطب" : "ویرایش مخاطب",
            Width = 500, Height = 430, ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, Owner = this,
            FlowDirection = FlowDirection.LeftToRight,
            Background = System.Windows.Media.Brushes.White,
            Foreground = System.Windows.Media.Brushes.Black
        };

        ApplyDialogTheme(dialog);

        var panel = new StackPanel { Margin = new Thickness(20), FlowDirection = FlowDirection.RightToLeft };
        TextBox AddField(string caption, string value, double height = 34)
        {
            panel.Children.Add(new TextBlock { Text = caption, Margin = new Thickness(0, 7, 0, 4) });
            var box = new TextBox { Text = value, Height = height, Padding = new Thickness(8),
                AcceptsReturn = height > 34, TextWrapping = TextWrapping.Wrap };
            panel.Children.Add(box);
            return box;
        }

        var name = AddField("نام مخاطب", existing?.Name ?? "");
        var address = AddField("شناسه یا لینک روبیکا", existing?.Address ?? "");
        var notes = AddField("یادداشت", existing?.Notes ?? "", 65);
        var consent = new CheckBox
        {
            Content = "این مخاطب صریحاً برای دریافت پیام/اطلاع‌رسانی مرتبط رضایت داده است.",
            IsChecked = existing?.HasConsent ?? false,
            Margin = new Thickness(0, 14, 0, 8)
        };
        panel.Children.Add(consent);
        panel.Children.Add(new TextBlock
        {
            Text = "در نبود رضایت روشن، گزینه را فعال نکنید. رضایت را فقط بر اساس اعلام واقعی مخاطب ثبت کنید.",
            TextWrapping = TextWrapping.Wrap,
            Foreground = System.Windows.Media.Brushes.DimGray,
            FontSize = 11
        });
        var buttons = new StackPanel { Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 15, 0, 0) };
        var save = new Button { Content = "ذخیره", Width = 100, IsDefault = true };
        var cancel = new Button { Content = "انصراف", Width = 100, Margin = new Thickness(8, 5, 0, 5), IsCancel = true };
        ContactItem? result = null;
        save.Click += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(name.Text))
            {
                MessageBox.Show(dialog, "نام مخاطب را وارد کنید.", "اطلاعات ناقص",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            result = new ContactItem
            {
                Name = name.Text.Trim(), Address = address.Text.Trim(),
                Notes = notes.Text.Trim(), HasConsent = consent.IsChecked == true,
                AddedAt = existing?.AddedAt ?? DateTime.Now.ToString("yyyy/MM/dd HH:mm")
            };
            dialog.DialogResult = true;
        };
        buttons.Children.Add(save);
        buttons.Children.Add(cancel);
        panel.Children.Add(buttons);
        dialog.Content = panel;
        return dialog.ShowDialog() == true ? result : null;
    }

    private void AddContact_Click(object sender, RoutedEventArgs e)
    {
        var contact = ShowContactDialog(null);
        if (contact is null) return;
        _contacts.Add(contact);
        SaveContacts();
        _contactsView.Refresh();
    }

    private void EditContact_Click(object sender, RoutedEventArgs e)
    {
        if (ContactsGrid.SelectedItem is not ContactItem selected)
        {
            MessageBox.Show(this, "ابتدا یک مخاطب را انتخاب کنید.");
            return;
        }
        var updated = ShowContactDialog(selected);
        if (updated is null) return;
        selected.Name = updated.Name;
        selected.Address = updated.Address;
        selected.Notes = updated.Notes;
        selected.HasConsent = updated.HasConsent;
        ContactsGrid.Items.Refresh();
        SaveContacts();
    }

    private void RemoveContact_Click(object sender, RoutedEventArgs e)
    {
        if (ContactsGrid.SelectedItem is not ContactItem selected)
        {
            MessageBox.Show(this, "ابتدا یک مخاطب را انتخاب کنید.");
            return;
        }
        if (MessageBox.Show(this, $"مخاطب «{selected.Name}» حذف شود؟", "تأیید حذف",
            MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        _contacts.Remove(selected);
        SaveContacts();
    }

    private void LoadSearchResults()
    {
        try
        {
            if (!File.Exists(_searchResultsFile)) return;
            var items = DeserializeRequiredList<RelatedChannelResult>(File.ReadAllText(_searchResultsFile), "search_results.json");
            foreach (var item in items)
            {
                if (Uri.TryCreate(item.Url, UriKind.Absolute, out var savedUri) &&
                    savedUri.Scheme == Uri.UriSchemeHttps &&
                    (savedUri.Host == "rubika.ir" || savedUri.Host.EndsWith(".rubika.ir", StringComparison.OrdinalIgnoreCase)) &&
                    !_searchResults.Any(x => string.Equals(NormalizeRubikaAddress(x.Url), NormalizeRubikaAddress(item.Url), StringComparison.Ordinal)))
                    _searchResults.Add(item);
            }
            StatusText.Text = $"تعداد {_searchResults.Count} نتیجه ذخیره‌شده بازیابی شد.";
        }
        catch (Exception ex)
        {
            _searchResultsLoadFailed = true;
            MessageBox.Show(this,
                "فایل نتایج ذخیره‌شده قابل خواندن نیست. برای جلوگیری از بازنویسی اطلاعات، ذخیره این فایل متوقف شد.\n\n" + ex.Message,
                "خطا در بارگذاری نتایج جست‌وجو", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void SaveSearchResults()
    {
        if (_searchResultsLoadFailed)
        {
            MessageBox.Show(this,
                "ذخیره نتایج متوقف شد؛ ابتدا فایل را از نسخه پشتیبان معتبر بازیابی کنید. فایل اصلی بازنویسی نمی‌شود.",
                "حفاظت از اطلاعات", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        try
        {
            var json = JsonSerializer.Serialize(_searchResults.ToList(), new JsonSerializerOptions { WriteIndented = true });
            WriteAtomically(_searchResultsFile, json);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "خطا در ذخیره نتایج جست‌وجو", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void LoadHistory()
    {
        try
        {
            if (File.Exists(_historyFile))
            {
                var items = DeserializeRequiredList<InteractionRecord>(File.ReadAllText(_historyFile), "interaction_history.json");
                foreach (var item in items.OrderByDescending(x => x.CreatedAt)) _history.Add(item);
            }
            UpdateDashboardStats();
            StatusText.Text = "تاریخچه تعاملات بارگذاری شد.";
        }
        catch (Exception ex)
        {
            _historyLoadFailed = true;
            MessageBox.Show(this,
                "فایل تاریخچه قابل خواندن نیست. ذخیره روی این فایل تا بازیابی یا اصلاح دستی متوقف می‌ماند تا سوابق قبلی حفظ شوند.\n\n" + ex.Message,
                "خطا در بارگذاری تاریخچه", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void SaveHistory()
    {
        if (_historyLoadFailed)
        {
            MessageBox.Show(this,
                "ذخیره تاریخچه متوقف شد؛ ابتدا فایل را از نسخه پشتیبان معتبر بازیابی کنید. فایل اصلی بازنویسی نمی‌شود.",
                "حفاظت از اطلاعات", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var json = JsonSerializer.Serialize(_history.OrderBy(x => x.CreatedAt).ToList(),
            new JsonSerializerOptions { WriteIndented = true });
        WriteAtomically(_historyFile, json);
        HistoryGrid.Items.Refresh();
        UpdateDashboardStats();
    }

    private ContactItem? GetEligibleSelectedContact()
    {
        if (ContactsGrid.SelectedItem is not ContactItem contact)
        {
            MessageBox.Show(this, "ابتدا مخاطب موردنظر را در جدول مدیریت مخاطبین انتخاب کنید.");
            return null;
        }
        if (!contact.HasConsent)
        {
            MessageBox.Show(this, "برای این مخاطب رضایت صریح ثبت نشده است؛ هیچ رویدادی برای ارتباط ثبت نمی‌شود.",
                "رضایت لازم است", MessageBoxButton.OK, MessageBoxImage.Warning);
            return null;
        }
        if (string.IsNullOrWhiteSpace(contact.Address))
        {
            MessageBox.Show(this, "برای ثبت تعامل، شناسه یا لینک مشخص مخاطب لازم است.");
            return null;
        }
        return contact;
    }

    private int SelectedCooldownDays =>
        int.TryParse((CooldownComboBox.SelectedItem as ComboBoxItem)?.Tag?.ToString(), out var days) ? days : 3;

    private DateTimeOffset? GetCooldownUntil(string address)
    {
        var latestSent = _history
            .Where(x => x.Type == "Sent" && string.Equals(x.ContactAddress.Trim(), address.Trim(), StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(x => x.CreatedAt)
            .FirstOrDefault();
        return latestSent is null ? null : latestSent.CreatedAt.AddDays(latestSent.CooldownDays > 0 ? latestSent.CooldownDays : 3);
    }

    private bool IsInCooldown(string address, out DateTimeOffset until)
    {
        var limit = GetCooldownUntil(address);
        until = limit ?? DateTimeOffset.MinValue;
        return limit.HasValue && DateTimeOffset.Now < limit.Value;
    }

    private void RecordDraft_Click(object sender, RoutedEventArgs e)
    {
        var contact = GetEligibleSelectedContact();
        if (contact is null) return;
        if (IsInCooldown(contact.Address, out var until))
        {
            MessageBox.Show(this, $"برای این مخاطب تا {until.ToLocalTime():yyyy/MM/dd HH:mm} فاصله ارتباط فعال است. پیش‌نویس جدید ثبت نشد.",
                "محدودیت فاصله ارتباط", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        if (string.IsNullOrWhiteSpace(InteractionDetailsBox.Text))
        {
            MessageBox.Show(this, "عنوان کمپین یا جزئیات پیش‌نویس را وارد کنید.");
            return;
        }
        _history.Add(new InteractionRecord
        {
            ContactName = contact.Name, ContactAddress = contact.Address.Trim(),
            Type = "DraftPrepared", CreatedAt = DateTimeOffset.Now,
            Details = InteractionDetailsBox.Text.Trim()
        });
        SaveHistory();
        StatusText.Text = "پیش‌نویس در تاریخچه ثبت شد؛ هیچ پیامی ارسال نشده است.";
    }

    private void RecordApproval_Click(object sender, RoutedEventArgs e)
    {
        var contact = GetEligibleSelectedContact();
        if (contact is null) return;
        if (IsInCooldown(contact.Address, out var until))
        {
            MessageBox.Show(this, $"فاصله ارتباط تا {until.ToLocalTime():yyyy/MM/dd HH:mm} فعال است؛ تأیید ثبت نشد.");
            return;
        }
        var address = contact.Address.Trim();
        var latestDraft = _history.Where(x => x.Type == "DraftPrepared" &&
            string.Equals(x.ContactAddress.Trim(), address, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(x => x.CreatedAt).FirstOrDefault();
        if (latestDraft is null)
        {
            MessageBox.Show(this, "برای این مخاطب پیش‌نویس ثبت‌شده‌ای وجود ندارد.");
            return;
        }
        var latestSent = _history.Where(x => x.Type == "Sent" &&
            string.Equals(x.ContactAddress.Trim(), address, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(x => x.CreatedAt).FirstOrDefault();
        if (latestSent is not null && latestSent.CreatedAt > latestDraft.CreatedAt)
        {
            MessageBox.Show(this, "این پیش‌نویس مربوط به قبل از آخرین ارسال است؛ برای تعامل جدید، پیش‌نویس تازه بسازید.");
            return;
        }
        var alreadyApproved = _history.Any(x => x.Type == "Approved" &&
            string.Equals(x.ContactAddress.Trim(), address, StringComparison.OrdinalIgnoreCase) &&
            x.CreatedAt > latestDraft.CreatedAt);
        if (alreadyApproved)
        {
            MessageBox.Show(this, "این پیش‌نویس قبلاً تأیید شده است.");
            return;
        }
        _history.Add(new InteractionRecord
        {
            ContactName = contact.Name, ContactAddress = address,
            Type = "Approved", CreatedAt = DateTimeOffset.Now,
            Details = "تأیید دستی پیش‌نویس توسط کاربر"
        });
        SaveHistory();
        StatusText.Text = "تأیید دستی ثبت شد؛ هنوز هیچ پیامی ارسال نشده است.";
    }

    private void RecordSent_Click(object sender, RoutedEventArgs e)
    {
        var contact = GetEligibleSelectedContact();
        if (contact is null) return;
        var address = contact.Address.Trim();
        if (IsInCooldown(address, out var until))
        {
            MessageBox.Show(this, $"فاصله ارتباط فعال است و تا {until.ToLocalTime():yyyy/MM/dd HH:mm} امکان ثبت ارسال جدید وجود ندارد.");
            return;
        }
        var latestDraft = _history.Where(x => x.Type == "DraftPrepared" &&
            string.Equals(x.ContactAddress.Trim(), address, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(x => x.CreatedAt).FirstOrDefault();
        var latestSent = _history.Where(x => x.Type == "Sent" &&
            string.Equals(x.ContactAddress.Trim(), address, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(x => x.CreatedAt).FirstOrDefault();
        var hasApproval = latestDraft is not null && _history.Any(x => x.Type == "Approved" &&
            string.Equals(x.ContactAddress.Trim(), address, StringComparison.OrdinalIgnoreCase) &&
            x.CreatedAt > latestDraft.CreatedAt &&
            (latestSent is null || x.CreatedAt > latestSent.CreatedAt));
        if (!hasApproval)
        {
            MessageBox.Show(this, "ابتدا باید پیش‌نویس مربوط به همین مخاطب ثبت و دستی تأیید شود.");
            return;
        }
        if (MessageBox.Show(this,
            "آیا شخصاً همین پیام را در محیط رسمی روبیکا برای این مخاطب ارسال کرده‌اید؟ این دکمه فقط سابقه را ثبت می‌کند و هیچ پیامی نمی‌فرستد.",
            "تأیید ارسال واقعی", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
            return;
        _history.Add(new InteractionRecord
        {
            ContactName = contact.Name, ContactAddress = address,
            Type = "Sent", CreatedAt = DateTimeOffset.Now,
            Details = "ارسال دستی توسط کاربر تأیید شد",
            CooldownDays = SelectedCooldownDays
        });
        SaveHistory();
        StatusText.Text = $"ارسال دستی ثبت شد؛ فاصله بعدی {SelectedCooldownDays} روزه اعمال شد.";
    }

    private bool TryGetMarketingInput(out string topic, out string details)
    {
        topic = MarketingTopicBox.Text.Trim();
        details = MarketingDetailsBox.Text.Trim();

        if (string.IsNullOrWhiteSpace(topic))
        {
            MarketingOutputBox.Text = "ابتدا موضوع کانال یا محصول را وارد کنید.";
            return false;
        }

        var combined = topic + " " + details;
        string[] restrictedTerms =
        {
            "سیگار", "دخانیات", "تنباکو", "قلیان", "ویپ", "نیکوتین",
            "الکل", "مشروبات", "مواد مخدر", "ماری‌جوانا", "ماریجوانا",
            "کوکائین", "هروئین", "قمار", "شرط‌بندی",
            "cigarette", "tobacco", "vape", "nicotine", "alcohol",
            "drug", "cannabis", "gambling", "betting", "casino"
        };

        if (restrictedTerms.Any(term => combined.Contains(term, StringComparison.OrdinalIgnoreCase)))
        {
            MarketingOutputBox.Text = "برای این موضوع امکان تولید تبلیغ یا جست‌وجوی مخاطب و کانال مرتبط وجود ندارد. این بخش فقط برای کالاها و خدمات عمومی و ایمن فعال است.";
            return false;
        }

        string[] supportedTopics =
        {
            "پوشاک", "لباس", "مد", "لوازم جانبی موبایل", "لوازم جانبی",
            "موبایل", "کتاب", "کتاب‌فروشی", "آموزش", "هنر",
            "صنایع دستی", "لوازم تحریر", "گل و گیاه", "دکوراسیون", "لوازم خانه"
        };

        var topicValue = topic;
        if (!supportedTopics.Any(term => topicValue.Contains(term, StringComparison.OrdinalIgnoreCase)))
        {
            MarketingOutputBox.Text = "در نسخه فعلی، این بخش برای موضوعات عمومی مانند پوشاک، کتاب، لوازم جانبی موبایل، آموزش، هنر، صنایع دستی و لوازم تحریر فعال است.";
            return false;
        }

        return true;
    }

    private void AnalyzeSeo_Click(object sender, RoutedEventArgs e)
    {
        if (!TryGetMarketingInput(out var topic, out var details))
            return;

        var description = string.IsNullOrWhiteSpace(details)
            ? $"در این کانال، مطالب و محصولات مرتبط با {topic} معرفی می‌شوند. برای آشنایی بیشتر، تازه‌ترین مطالب کانال را دنبال کنید."
            : details;

        var keywords = new[]
        {
            topic,
            $"خرید {topic}",
            $"قیمت {topic}",
            $"مدل‌های {topic}",
            $"معرفی {topic}"
        };

        MarketingOutputBox.Text =
            $"پیشنهاد عنوان:\n{topic} | معرفی و مطالب مرتبط\n\n" +
            $"پیشنهاد توضیحات:\n{description}\n\n" +
            $"کلمات کلیدی پیشنهادی:\n• {string.Join("\n• ", keywords)}\n\n" +
            "نکات بهینه‌سازی:\n" +
            "• موضوع اصلی را طبیعی در عنوان و ابتدای توضیحات بیاورید.\n" +
            "• از تکرار مصنوعی کلمات کلیدی خودداری کنید.\n" +
            "• برای هر پست عنوان روشن و توضیح اختصاصی بنویسید.\n" +
            "• اطلاعات تماس و لینک‌های واقعی کانال را کامل و به‌روز نگه دارید.";
    }

    private void CreateAdDraft_Click(object sender, RoutedEventArgs e)
    {
        if (!TryGetMarketingInput(out var topic, out var details))
            return;

        var fields = new (string Key, string Title, string Hint)[]
        {
            ("price", "قیمت", "مثلاً قیمت فعلی و واحد پول؛ در صورت عدم تمایل خالی بگذارید"),
            ("discount", "تخفیف یا پیشنهاد ویژه", "درصد یا شرایط واقعی تخفیف را وارد کنید"),
            ("features", "ویژگی‌ها و مزیت‌ها", "چند ویژگی مهم محصول یا خدمت"),
            ("address", "نشانی یا محدوده فعالیت", "فقط اطلاعاتی که مایل به انتشار عمومی آن هستید"),
            ("contact", "راه ارتباطی", "راه ارتباطی عمومی و مورد تأیید خودتان"),
            ("extra", "اطلاعات تکمیلی", "هر متن دیگری که باید در تبلیغ درج شود"),
            ("cta", "دعوت به اقدام", "مثلاً برای دیدن نمونه‌ها وارد کانال شوید")
        };

        var answers = new Dictionary<string, string>();
        foreach (var field in fields)
        {
            var answer = AskAdField(field.Title, field.Hint);
            if (answer is null)
            {
                StatusText.Text = "ساخت پیش‌نویس لغو شد.";
                return;
            }
            answers[field.Key] = answer.Trim();
        }

        var tone = (AdToneComboBox.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "دوستانه و صمیمی";
        var style = (AdStyleComboBox.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "رنگی و آیکون‌دار";
        var opening = tone switch
        {
            "رسمی و حرفه‌ای" => $"معرفی {topic}",
            "پرانرژی و جذاب" => $"🌟 با {topic} بیشتر آشنا شوید!",
            _ => $"✨ به دنیای {topic} خوش آمدید!"
        };
        var visual = style switch
        {
            "ساده و مینیمال" => $"• {topic}\n\n",
            "فروشگاهی و برجسته" => $"🛍️ ** {topic} ** 🛍️\n\n",
            _ => $"🌟 {topic} 🌟\n\n"
        };

        var sections = new List<string>();
        if (!string.IsNullOrWhiteSpace(details)) sections.Add(details);
        AddAdSection(sections, "💰 قیمت", answers["price"]);
        AddAdSection(sections, "🎁 پیشنهاد ویژه", answers["discount"]);
        AddAdSection(sections, "⭐ ویژگی‌ها", answers["features"]);
        AddAdSection(sections, "📍 نشانی", answers["address"]);
        AddAdSection(sections, "☎️ راه ارتباطی", answers["contact"]);
        var extraText = string.Join(Environment.NewLine, new[] { AdRequiredTextBox.Text.Trim(), answers["extra"] }
            .Where(value => !string.IsNullOrWhiteSpace(value)));
        AddAdSection(sections, "📌 توضیحات تکمیلی", extraText);

        var action = !string.IsNullOrWhiteSpace(answers["cta"])
            ? answers["cta"]
            : !string.IsNullOrWhiteSpace(AdCallToActionBox.Text)
                ? AdCallToActionBox.Text.Trim()
                : "برای آشنایی بیشتر، کانال را مشاهده کنید.";
        var separator = style == "ساده و مینیمال" ? "──────────────" : "✨ ━━━━━━━━━━━ ✨";
        var body = sections.Count == 0
            ? $"مطالب و اطلاعات مرتبط با {topic} را در کانال دنبال کنید."
            : string.Join("\n\n", sections);

        MarketingOutputBox.Text =
            $"{visual}{opening}\n\n{body}\n\n{separator}\n📣 {action}\n\n" +
            "🔗 لینک کانال: [لینک واقعی کانال را اینجا قرار دهید]\n\n" +
            "پیش از انتشار، صحت قیمت، تخفیف، نشانی و اطلاعات تماس را بررسی کنید. این متن فقط پیش‌نویس است و خودکار ارسال نمی‌شود.";
        StatusText.Text = "پیش‌نویس تبلیغ ساخته شد؛ آماده بازبینی و ویرایش است.";
    }

    private string? AskAdField(string title, string hint)
    {
        var dialog = new Window
        {
            Title = $"تبلیغ‌ساز مرحله‌ای — {title}",
            Width = 520,
            Height = 300,
            MinWidth = 460,
            MinHeight = 260,
            ResizeMode = ResizeMode.CanResize,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Owner = this,
            FlowDirection = FlowDirection.LeftToRight,
            Background = System.Windows.Media.Brushes.White,
            Foreground = System.Windows.Media.Brushes.Black
        };

        ApplyDialogTheme(dialog);
        var layout = new StackPanel { Margin = new Thickness(22), FlowDirection = FlowDirection.RightToLeft };
        layout.Children.Add(new TextBlock
        {
            Text = $"اطلاعات «{title}» را وارد کنید",
            FontSize = 18,
            FontWeight = FontWeights.Bold,
            Margin = new Thickness(0, 0, 0, 10)
        });
        layout.Children.Add(new TextBlock
        {
            Text = hint,
            Foreground = System.Windows.Media.Brushes.DimGray,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 10)
        });

        var input = new TextBox
        {
            Height = 90,
            Padding = new Thickness(9),
            FontSize = 14,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto
        };
        layout.Children.Add(input);

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(0, 18, 0, 0)
        };
        var next = new Button { Content = "ادامه", Width = 100, IsDefault = true };
        var skip = new Button { Content = "رد کردن", Width = 100, Margin = new Thickness(8, 5, 0, 5) };
        var cancel = new Button { Content = "لغو ساخت", Width = 100, Margin = new Thickness(8, 5, 0, 5) };
        next.Click += (_, _) => dialog.DialogResult = true;
        skip.Click += (_, _) => { input.Clear(); dialog.DialogResult = true; };
        cancel.Click += (_, _) => dialog.DialogResult = false;
        buttons.Children.Add(next);
        buttons.Children.Add(skip);
        buttons.Children.Add(cancel);
        layout.Children.Add(buttons);
        dialog.Content = layout;

        return dialog.ShowDialog() == true ? input.Text : null;
    }

    private static void AddAdSection(List<string> sections, string heading, string value)
    {
        if (!string.IsNullOrWhiteSpace(value))
            sections.Add($"{heading}: {value}");
    }

    private void SearchRelatedChannels_Click(object sender, RoutedEventArgs e)
    {
        if (!TryGetMarketingInput(out var topic, out _))
            return;

        if (_rubikaBrowserWindow is { IsVisible: true })
        {
            _rubikaBrowserWindow.Activate();
            return;
        }

        var browserWindow = new Window
        {
            Title = "مرورگر داخلی روبیکا — جست‌وجوی دستی",
            Width = 1180,
            Height = 820,
            MinWidth = 850,
            MinHeight = 600,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Owner = this,
            FlowDirection = FlowDirection.LeftToRight,
            Background = System.Windows.Media.Brushes.White
        };

        ApplyDialogTheme(browserWindow);
        var root = new Grid { FlowDirection = FlowDirection.RightToLeft };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var toolbar = new DockPanel { Margin = new Thickness(8), LastChildFill = true };
        var actions = new StackPanel { Orientation = Orientation.Horizontal };
        var backButton = new Button { Content = "قبلی", Margin = new Thickness(2), Padding = new Thickness(10, 6, 10, 6) };
        var forwardButton = new Button { Content = "بعدی", Margin = new Thickness(2), Padding = new Thickness(10, 6, 10, 6) };
        var reloadButton = new Button { Content = "بارگذاری مجدد", Margin = new Thickness(2), Padding = new Thickness(10, 6, 10, 6) };
        var copyQueryButton = new Button { Content = "کپی عبارت جست‌وجو", Margin = new Thickness(2), Padding = new Thickness(10, 6, 10, 6) };
        var addPageButton = new Button { Content = "ثبت صفحه فعلی در فهرست بررسی", Margin = new Thickness(2), Padding = new Thickness(10, 6, 10, 6) };
        var addressBox = new TextBox { MinWidth = 250, Height = 34, VerticalContentAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 2, 4, 2), Text = "https://web.rubika.ir" };
        var goButton = new Button { Content = "برو", Margin = new Thickness(2), Padding = new Thickness(14, 6, 14, 6) };

        actions.Children.Add(backButton);
        actions.Children.Add(forwardButton);
        actions.Children.Add(reloadButton);
        actions.Children.Add(copyQueryButton);
        actions.Children.Add(addPageButton);
        DockPanel.SetDock(actions, Dock.Right);
        toolbar.Children.Add(actions);
        var addressPanel = new DockPanel { LastChildFill = true, Margin = new Thickness(4, 0, 4, 0) };
        DockPanel.SetDock(goButton, Dock.Left);
        addressPanel.Children.Add(goButton);
        addressPanel.Children.Add(addressBox);
        toolbar.Children.Add(addressPanel);
        Grid.SetRow(toolbar, 0);
        root.Children.Add(toolbar);

        var webViewProfile = Path.Combine(WindowsDataDirectoryProvider.DataDirectory, "WebView2Profile");
        Directory.CreateDirectory(webViewProfile);
        var browser = new Microsoft.Web.WebView2.Wpf.WebView2
        {
            CreationProperties = new Microsoft.Web.WebView2.Wpf.CoreWebView2CreationProperties
            {
                UserDataFolder = webViewProfile,
                Language = "fa-IR"
            }
        };
        Grid.SetRow(browser, 1);
        root.Children.Add(browser);
        var browserStatus = new TextBlock
        {
            Text = "در حال راه‌اندازی مرورگر داخلی…",
            Margin = new Thickness(10, 6, 10, 8),
            Foreground = System.Windows.Media.Brushes.DimGray,
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        Grid.SetRow(browserStatus, 2);
        root.Children.Add(browserStatus);
        browserWindow.Content = root;

        backButton.Click += (_, _) => { if (browser.CanGoBack) browser.GoBack(); };
        forwardButton.Click += (_, _) => { if (browser.CanGoForward) browser.GoForward(); };
        reloadButton.Click += (_, _) => browser.Reload();
        copyQueryButton.Click += (_, _) =>
        {
            Clipboard.SetText(topic);
            StatusText.Text = "عبارت جست‌وجو کپی شد؛ آن را در کادر جست‌وجوی خود روبیکا وارد کنید.";
        };
        goButton.Click += (_, _) => NavigateAddress();
        addressBox.KeyDown += (_, args) =>
        {
            if (args.Key == System.Windows.Input.Key.Enter) NavigateAddress();
        };

        void NavigateAddress()
        {
            var entered = addressBox.Text.Trim();
            if (!Uri.TryCreate(entered, UriKind.Absolute, out var uri) ||
                uri.Scheme != Uri.UriSchemeHttps)
            {
                MessageBox.Show(browserWindow, "فقط نشانی معتبر HTTPS قابل باز کردن است.");
                return;
            }
            browser.Source = uri;
        }

        addPageButton.Click += (_, _) =>
        {
            if (!Uri.TryCreate(browser.Source?.ToString(), UriKind.Absolute, out var uri) ||
                uri.Scheme != Uri.UriSchemeHttps ||
                (uri.Host != "rubika.ir" && !uri.Host.EndsWith(".rubika.ir", StringComparison.OrdinalIgnoreCase)))
            {
                MessageBox.Show(browserWindow, "برای ثبت در فهرست، ابتدا یک صفحه از دامنه رسمی روبیکا باز کنید.");
                return;
            }

            var currentUrl = uri.ToString();
            if (_searchResults.Any(x => string.Equals(
                NormalizeRubikaAddress(x.Url), NormalizeRubikaAddress(currentUrl), StringComparison.Ordinal)))
            {
                MessageBox.Show(browserWindow, "این صفحه قبلاً به فهرست بررسی اضافه شده است.");
                return;
            }

            var limit = int.TryParse((TargetLimitComboBox.SelectedItem as ComboBoxItem)?.Tag?.ToString(), out var max) ? max : 5;
            if (_searchResults.Count >= limit)
            {
                MessageBox.Show(browserWindow, $"سقف انتخاب‌شده ({limit}) تکمیل شده است.");
                return;
            }

            var pageTitle = browser.CoreWebView2?.DocumentTitle;
            if (string.IsNullOrWhiteSpace(pageTitle)) pageTitle = "صفحه روبیکا — بررسی دستی";
            _searchResults.Add(new RelatedChannelResult
            {
                Title = pageTitle,
                Url = currentUrl,
                Description = "صفحه فعلی توسط کاربر از مرورگر داخلی اضافه شده؛ محتوا و ارتباط موضوعی باید دستی بررسی شود.",
                Topic = topic,
                Relevance = "بررسی دستی"
            });
            SaveSearchResults();
            StatusText.Text = "صفحه فعلی روبیکا به فهرست بررسی اضافه شد.";
        };

        browser.CoreWebView2InitializationCompleted += (_, args) =>
        {
            if (!args.IsSuccess)
            {
                browserStatus.Text = "راه‌اندازی WebView2 ناموفق بود: " + (args.InitializationException?.Message ?? "خطای نامشخص");
                StatusText.Text = "مرورگر داخلی راه‌اندازی نشد؛ WebView2 Runtime را بررسی کنید.";
                MessageBox.Show(browserWindow,
                    "مرورگر داخلی آماده نشد. مطمئن شوید WebView2 Runtime نصب است.\n\n" +
                    (args.InitializationException?.Message ?? "خطای نامشخص"),
                    "خطای راه‌اندازی مرورگر", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }
            browserStatus.Text = "مرورگر داخلی آماده است؛ برای جست‌وجو از کادر جست‌وجوی روبیکا استفاده کنید.";
        };
        browser.NavigationStarting += (_, args) =>
        {
            addressBox.Text = args.Uri;
            browserStatus.Text = "در حال بارگذاری صفحه…";
        };
        browser.NavigationCompleted += (_, args) =>
        {
            if (browser.Source is not null) addressBox.Text = browser.Source.ToString();
            browserStatus.Text = args.IsSuccess
                ? "صفحه بارگذاری شد. برای ثبت، دکمه «ثبت صفحه فعلی» را بزنید."
                : $"بارگذاری صفحه ناموفق بود: {args.WebErrorStatus}";
        };
        browserWindow.Closed += (_, _) => _rubikaBrowserWindow = null;
        _rubikaBrowserWindow = browserWindow;
        browser.Source = new Uri("https://web.rubika.ir");
        browserWindow.Show();

        MarketingOutputBox.Text =
            $"مرورگر داخلی روبیکا باز شد. عبارت پیشنهادی جست‌وجو: «{topic}»\n" +
            "وارد حساب خودتان شوید، عبارت را در جست‌وجوی خود روبیکا وارد کنید و پس از باز کردن صفحه موردنظر، با دکمه «ثبت صفحه فعلی در فهرست بررسی» آن را دستی اضافه کنید.\n\n" +
            "این نسخه نتایج را از صفحه خصوصی استخراج نمی‌کند و ارسال خودکار یا انبوه ندارد؛ انتخاب و بررسی نتایج با شماست.";
        StatusText.Text = "مرورگر داخلی روبیکا باز شد؛ جست‌وجو و انتخاب نتایج به‌صورت دستی انجام می‌شود.";
    }

    private static string NormalizeRubikaAddress(string? address)
    {
        if (string.IsNullOrWhiteSpace(address)) return "";
        if (!Uri.TryCreate(address.Trim(), UriKind.Absolute, out var uri))
            return address.Trim();

        var builder = new UriBuilder(uri)
        {
            Host = uri.Host.ToLowerInvariant(),
            Fragment = ""
        };
        if (builder.Path.Length > 1)
            builder.Path = builder.Path.TrimEnd('/');
        return builder.Uri.AbsoluteUri.TrimEnd('/');
    }

    private static string NormalizeRubikaChannelAddress(string? address)
    {
        if (string.IsNullOrWhiteSpace(address)) return "";
        if (!Uri.TryCreate(address.Trim(), UriKind.Absolute, out var uri))
            return address.Trim();

        var builder = new UriBuilder(uri)
        {
            Host = uri.Host.ToLowerInvariant()
        };
        if (builder.Path.Length > 1)
            builder.Path = builder.Path.TrimEnd('/');
        return builder.Uri.AbsoluteUri;
    }
    private void ReviewSelectedSearchResult_Click(object sender, RoutedEventArgs e)
    {
        if (SearchResultsGrid.SelectedItem is not RelatedChannelResult selected)
        {
            MessageBox.Show(this, "ابتدا یک نتیجه را انتخاب کنید.");
            return;
        }

        var dialog = new Window
        {
            Title = "ارزیابی دستی ارتباط موضوعی",
            Width = 560, Height = 390, MinWidth = 480, MinHeight = 330,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Owner = this, FlowDirection = FlowDirection.LeftToRight,
            Background = System.Windows.Media.Brushes.White,
            Foreground = System.Windows.Media.Brushes.Black
        };

        ApplyDialogTheme(dialog);

        var panel = new StackPanel { Margin = new Thickness(20), FlowDirection = FlowDirection.RightToLeft };
        panel.Children.Add(new TextBlock
        {
            Text = $"موضوع جست‌وجو: {selected.Topic}\nصفحه: {selected.Title}",
            FontWeight = FontWeights.Bold, TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 10)
        });
        panel.Children.Add(new TextBlock
        {
            Text = "خلاصه‌ای از موضوع و محتوایی که خودتان در صفحه عمومی مشاهده کرده‌اید بنویسید. امتیاز فقط بر اساس همین متن و عنوان محاسبه می‌شود؛ محتوای صفحه به‌طور خودکار خوانده نمی‌شود.",
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 10)
        });
        var notes = new TextBox
        {
            Height = 150, Padding = new Thickness(9), AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Text = selected.ReviewNotes
        };
        panel.Children.Add(notes);
        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(0, 14, 0, 0)
        };
        var save = new Button { Content = "محاسبه و ثبت ارزیابی", Width = 160, IsDefault = true };
        var cancel = new Button { Content = "انصراف", Width = 100, Margin = new Thickness(8, 5, 0, 5), IsCancel = true };
        save.Click += (_, _) => dialog.DialogResult = true;
        buttons.Children.Add(save);
        buttons.Children.Add(cancel);
        panel.Children.Add(buttons);
        dialog.Content = panel;
        if (dialog.ShowDialog() != true) return;

        selected.ReviewNotes = notes.Text.Trim();
        selected.Score = CalculateRelevanceScore(selected.Topic, selected.Title + " " + selected.ReviewNotes);
        selected.Relevance = selected.Score >= 70 ? "مرتبط" : selected.Score >= 40 ? "نسبتاً مرتبط" : "ارتباط کم";
        SaveSearchResults();
        SearchResultsGrid.Items.Refresh();
        StatusText.Text = $"ارزیابی دستی ثبت شد: {selected.Score} از ۱۰۰ — {selected.Relevance}. این امتیاز تخمینی است.";
    }

    private static int CalculateRelevanceScore(string topic, string observedText)
    {
        static HashSet<string> Tokens(string value)
        {
            var normalized = (value ?? "").Trim().ToLowerInvariant()
                .Replace('ي', 'ی').Replace('ك', 'ک').Replace('ة', 'ه');
            var stopWords = new HashSet<string>(StringComparer.Ordinal)
                { "و", "در", "از", "به", "با", "برای", "یا", "را", "این", "آن", "the", "and", "of", "for" };
            return normalized.Split(new[] { ' ', '\t', '\r', '\n', '-', '_', '/', '\\', ',', '،', '.', ':', '؛', ';', '!', '?', '؟', '(', ')', '[', ']' },
                    StringSplitOptions.RemoveEmptyEntries)
                .Where(token => token.Length > 1 && !stopWords.Contains(token))
                .ToHashSet(StringComparer.Ordinal);
        }

        var terms = Tokens(topic);
        if (terms.Count == 0) return 0;
        var observed = Tokens(observedText);
        var matches = terms.Count(observed.Contains);
        return (int)Math.Round(matches * 100.0 / terms.Count, MidpointRounding.AwayFromZero);
    }

    private void RemoveSelectedSearchResult_Click(object sender, RoutedEventArgs e)
    {
        if (SearchResultsGrid.SelectedItem is not RelatedChannelResult selected)
        {
            MessageBox.Show(this, "ابتدا یک نتیجه را انتخاب کنید.");
            return;
        }
        if (MessageBox.Show(this, $"نتیجه «{selected.Title}» از فهرست نتایج ذخیره‌شده حذف شود؟\nاین کار کانال‌های ثبت‌شده در فهرست اصلی را حذف نمی‌کند.",
            "حذف نتیجه جست‌وجو", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
        _searchResults.Remove(selected);
        SaveSearchResults();
        StatusText.Text = "نتیجه از فهرست ذخیره‌شده حذف شد؛ فهرست کانال‌ها تغییری نکرد.";
    }

    private void SaveSelectedSearchResult_Click(object sender, RoutedEventArgs e)
    {
        if (SearchResultsGrid.SelectedItem is not RelatedChannelResult selected ||
            !Uri.TryCreate(selected.Url, UriKind.Absolute, out var resultUri) ||
            resultUri.Scheme != Uri.UriSchemeHttps ||
            (resultUri.Host != "rubika.ir" && !resultUri.Host.EndsWith(".rubika.ir", StringComparison.OrdinalIgnoreCase)))
        {
            MessageBox.Show(this, "ابتدا یک صفحه معتبر روبیکا را از فهرست بررسی انتخاب کنید.");
            return;
        }

        var existing = _channels.FirstOrDefault(x =>
            string.Equals(NormalizeRubikaAddress(x.Address), NormalizeRubikaAddress(resultUri.ToString()), StringComparison.Ordinal));
        if (existing is not null)
        {
            MessageBox.Show(this, "این نشانی قبلاً در فهرست کانال‌ها ثبت شده است.");
            return;
        }

        if (MessageBox.Show(this,
            $"صفحه «{selected.Title}» به فهرست کانال‌ها اضافه شود؟\n\nاین مورد با وضعیت «نیازمند بررسی» ذخیره می‌شود و هنوز اعتبار کانال بودن آن تأیید نشده است.",
            "تأیید افزودن نتیجه", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;

        _channels.Add(new ChannelItem
        {
            Name = selected.Title,
            Address = resultUri.ToString(),
            AddedAt = DateTime.Now.ToString("yyyy/MM/dd HH:mm", CultureInfo.InvariantCulture),
            Status = "نیازمند بررسی",
            RelevanceScore = selected.Score,
            ReviewNotes = selected.ReviewNotes
        });
        SaveChannels();
        _channelsView.Refresh();
        StatusText.Text = "صفحه انتخاب‌شده به فهرست کانال‌ها اضافه شد؛ بررسی نهایی لازم است.";
    }

    private void OpenSelectedSearchResult_Click(object sender, RoutedEventArgs e)
    {
        if (SearchResultsGrid.SelectedItem is not RelatedChannelResult selected ||
            !Uri.TryCreate(selected.Url, UriKind.Absolute, out var resultUri) ||
            resultUri.Scheme != Uri.UriSchemeHttps ||
            (resultUri.Host != "rubika.ir" && !resultUri.Host.EndsWith(".rubika.ir", StringComparison.OrdinalIgnoreCase)))
        {
            StatusText.Text = "ابتدا یک نتیجه معتبر را انتخاب کنید.";
            return;
        }

        Process.Start(new ProcessStartInfo
        {
            FileName = resultUri.ToString(),
            UseShellExecute = true
        });
    }


    private void ValidateChannels_Click(object sender, RoutedEventArgs e)
    {
        var issues = new List<string>();
        var duplicateAddresses = _channels
            .Where(x => !string.IsNullOrWhiteSpace(x.Address))
            .GroupBy(x => x.Address.Trim(), StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Count() > 1)
            .ToDictionary(g => g.Key, g => g.Count(), StringComparer.OrdinalIgnoreCase);

        var missingName = 0;
        var missingAddress = 0;
        var invalidUrl = 0;
        var manualIds = 0;
        var duplicateCount = 0;
        var invalidScore = 0;
        var missingStatus = 0;

        foreach (var channel in _channels)
        {
            var label = string.IsNullOrWhiteSpace(channel.Name) ? "(بدون نام)" : channel.Name.Trim();
            var problems = new List<string>();

            if (string.IsNullOrWhiteSpace(channel.Name))
            {
                missingName++;
                problems.Add("نام خالی است");
            }

            var address = channel.Address?.Trim() ?? "";
            if (string.IsNullOrWhiteSpace(address))
            {
                missingAddress++;
                problems.Add("شناسه/لینک ثبت نشده");
            }
            else if (Uri.TryCreate(address, UriKind.Absolute, out var uri) &&
                     (uri.Scheme.Equals(Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase) ||
                      uri.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)))
            {
                if (!uri.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) ||
                    !(uri.Host.Equals("rubika.ir", StringComparison.OrdinalIgnoreCase) ||
                      uri.Host.EndsWith(".rubika.ir", StringComparison.OrdinalIgnoreCase)))
                {
                    invalidUrl++;
                    problems.Add("لینک باید HTTPS و متعلق به دامنه rubika.ir باشد");
                }
            }
            else
            {
                if (address.Any(char.IsWhiteSpace) || address.Contains("://", StringComparison.Ordinal))
                {
                    invalidUrl++;
                    problems.Add("ساختار آدرس نامعتبر است");
                }
                else
                {
                    manualIds++;
                }
            }

            if (!string.IsNullOrWhiteSpace(address) && duplicateAddresses.TryGetValue(address, out var copies))
            {
                duplicateCount++;
                problems.Add($"آدرس تکراری است (در {copies} رکورد)");
            }

            if (channel.RelevanceScore < -1 || channel.RelevanceScore > 100)
            {
                invalidScore++;
                problems.Add($"امتیاز خارج از بازه مجاز: {channel.RelevanceScore}");
            }

            if (string.IsNullOrWhiteSpace(channel.Status))
            {
                missingStatus++;
                problems.Add("وضعیت ثبت نشده");
            }

            if (problems.Count > 0)
                issues.Add($"• {label}: {string.Join("؛ ", problems)}");
        }

        var clean = _channels.Count - issues.Count;
        var report = new StringBuilder();
        report.AppendLine($"تاریخ بررسی: {DateTime.Now:yyyy/MM/dd HH:mm}");
        report.AppendLine($"کل رکوردها: {_channels.Count} | بدون هشدار: {clean} | دارای هشدار: {issues.Count}");
        report.AppendLine($"نام خالی: {missingName} | شناسه/لینک خالی: {missingAddress}");
        report.AppendLine($"لینک نامعتبر/دامنه غیرروبیکا: {invalidUrl} | شناسه‌های متنی نیازمند بررسی دستی: {manualIds}");
        report.AppendLine($"رکوردهای دارای آدرس تکراری: {duplicateCount} | امتیاز خارج از بازه: {invalidScore} | وضعیت خالی: {missingStatus}");
        report.AppendLine();
        report.AppendLine("جزئیات موارد نیازمند بررسی:");
        report.AppendLine(issues.Count == 0 ? "موردی پیدا نشد." : string.Join(Environment.NewLine, issues));
        report.AppendLine();
        report.Append("این گزارش فقط‌خواندنی است؛ هیچ داده‌ای تغییر نکرده است.");

        ChannelValidationOutput.Text = report.ToString();
        StatusText.Text = $"اعتبارسنجی تمام شد؛ {issues.Count} رکورد دارای هشدار است.";
    }

    private void CheckDataHealth_Click(object sender, RoutedEventArgs e)
    {
        var files = new (string Name, string Path, bool Required)[]
        {
            ("channels.json", _dataFile, true),
            ("contacts.json", _contactsFile, false),
            ("interaction_history.json", _historyFile, false),
            ("search_results.json", _searchResultsFile, false),
            ("product_catalog.json", _productsFile, false)
        };

        var report = new StringBuilder();
        var healthy = 0;
        var missingOptional = 0;
        var failed = 0;
        report.AppendLine($"زمان بررسی: {DateTime.Now:yyyy/MM/dd HH:mm:ss}");
        report.AppendLine("بررسی فقط‌خواندنی فایل‌های داده محلی");
        report.AppendLine(new string('-', 52));

        foreach (var item in files)
        {
            if (!File.Exists(item.Path))
            {
                if (item.Required)
                {
                    failed++;
                    report.AppendLine($"[خطا] {item.Name}: فایل اصلی پیدا نشد.");
                }
                else
                {
                    missingOptional++;
                    report.AppendLine($"[اختیاری/موجود نیست] {item.Name}: هنوز داده‌ای برای این بخش ذخیره نشده است.");
                }
                continue;
            }

            try
            {
                var info = new FileInfo(item.Path);
                var content = File.ReadAllText(item.Path);
                using var document = JsonDocument.Parse(content);
                if (document.RootElement.ValueKind != JsonValueKind.Array)
                    throw new InvalidDataException("ساختار ریشه JSON باید آرایه باشد.");

                var count = document.RootElement.GetArrayLength();
                if (document.RootElement.EnumerateArray().Any(element => element.ValueKind == JsonValueKind.Null))
                    throw new InvalidDataException("حداقل یک رکورد تهی در آرایه وجود دارد.");

                var hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(item.Path)));
                healthy++;
                report.AppendLine($"[سالم] {item.Name}: JSON معتبر، {count} رکورد، {info.Length:N0} بایت");
                report.AppendLine($"        آخرین تغییر: {info.LastWriteTime:yyyy/MM/dd HH:mm:ss}");
                report.AppendLine($"        SHA-256: {hash}");
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException)
            {
                failed++;
                report.AppendLine($"[خطا] {item.Name}: {ex.Message}");
            }
        }

        report.AppendLine(new string('-', 52));
        report.AppendLine($"فایل‌های سالم: {healthy} | فایل‌های اختیاری موجود نیست: {missingOptional} | خطاها: {failed}");
        report.AppendLine("هیچ فایل یا رکوردی در این بررسی تغییر، اصلاح یا حذف نشد.");
        ChannelValidationOutput.Text = report.ToString();
        StatusText.Text = failed == 0
            ? $"بررسی سلامت داده‌ها تمام شد؛ {healthy} فایل سالم و {missingOptional} فایل اختیاری موجود نیست."
            : $"بررسی سلامت داده‌ها تمام شد؛ {failed} مورد نیازمند بررسی است.";
    }

    private static string CsvCell(string? value)
    {
        var safe = (value ?? "").Replace("\"", "\"\"");
        return $"\"{safe}\"";
    }

    private string CreateDataBackup(string prefix)
    {
        var backupRoot = Path.Combine(WindowsDataDirectoryProvider.DataDirectory, "Backups");
        Directory.CreateDirectory(backupRoot);

        var uniqueId = Guid.NewGuid().ToString("N");
        var folderName = prefix + "_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + "_" + uniqueId[..8];
        var finalFolder = Path.Combine(backupRoot, folderName);
        var stagingFolder = Path.Combine(backupRoot, ".creating_" + uniqueId);
        Directory.CreateDirectory(stagingFolder);

        try
        {
            var files = new[] { _dataFile, _contactsFile, _historyFile, _searchResultsFile, _productsFile };
            var manifest = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var source in files)
            {
                if (!File.Exists(source)) continue;

                var name = Path.GetFileName(source);
                var destination = Path.Combine(stagingFolder, name);
                File.Copy(source, destination, false);

                var sourceHash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(source)));
                var copiedHash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(destination)));
                if (!string.Equals(sourceHash, copiedHash, StringComparison.OrdinalIgnoreCase))
                    throw new IOException($"اعتبارسنجی نسخه کپی‌شده {name} ناموفق بود.");

                manifest[name] = copiedHash;
            }

            if (!manifest.ContainsKey("channels.json"))
                throw new InvalidDataException("فایل اصلی کانال‌ها برای تهیه نسخه پشتیبان پیدا نشد.");

            var manifestPath = Path.Combine(stagingFolder, "manifest.json");
            var manifestTemp = manifestPath + ".tmp";
            File.WriteAllText(manifestTemp,
                JsonSerializer.Serialize(new
                {
                    SchemaVersion = 1,
                    AppVersion = typeof(MainWindow).Assembly.GetName().Version?.ToString() ?? "unknown",
                    CreatedAt = DateTimeOffset.Now,
                    Files = manifest
                }, new JsonSerializerOptions { WriteIndented = true }), new UTF8Encoding(true));
            File.Move(manifestTemp, manifestPath, false);

            using (var verification = JsonDocument.Parse(File.ReadAllText(manifestPath)))
            {
                var listedFiles = verification.RootElement.GetProperty("Files");
                foreach (var entry in listedFiles.EnumerateObject())
                {
                    var path = Path.Combine(stagingFolder, entry.Name);
                    var hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(path)));
                    if (!string.Equals(hash, entry.Value.GetString(), StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException($"بررسی نهایی نسخه پشتیبان برای {entry.Name} ناموفق بود.");
                }
            }

            Directory.Move(stagingFolder, finalFolder);
            return finalFolder;
        }
        catch
        {
            try
            {
                if (Directory.Exists(stagingFolder))
                    Directory.Delete(stagingFolder, true);
            }
            catch { }
            throw;
        }
    }

    private void BackupData_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var folder = CreateDataBackup("SocialMediaAssistant");
            StatusText.Text = "نسخه پشتیبان با موفقیت ساخته شد.";
            MessageBox.Show(this, $"پشتیبان اطلاعات ساخته شد:\n{folder}", "پشتیبان‌گیری",
                MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "خطا در پشتیبان‌گیری", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void OpenBackupFolder_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var backupRoot = Path.Combine(WindowsDataDirectoryProvider.DataDirectory, "Backups");
            Directory.CreateDirectory(backupRoot);
            Process.Start(new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = $"\"{backupRoot}\"",
                UseShellExecute = true
            });
            StatusText.Text = "پوشه نسخه‌های پشتیبان باز شد.";
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "خطا در باز کردن پوشه پشتیبان‌ها",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private static List<(string Source, string Destination)> ValidateBackupManifest(
        string manifestPath, IReadOnlyDictionary<string, string> allowed)
    {
        manifestPath = Path.GetFullPath(manifestPath);
        var backupFolder = Path.GetFullPath(Path.GetDirectoryName(manifestPath)
            ?? throw new InvalidDataException("پوشه نسخه پشتیبان مشخص نیست."));
        var backupPrefix = backupFolder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            + Path.DirectorySeparatorChar;
        if (!manifestPath.StartsWith(backupPrefix, StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(Path.GetFileName(manifestPath), "manifest.json", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("مسیر فایل manifest معتبر نیست.");

        if ((File.GetAttributes(backupFolder) & FileAttributes.ReparsePoint) != 0)
            throw new InvalidDataException("پوشه نسخه پشتیبان نمی‌تواند پیوند نمادین یا مسیر بازهدایت‌شده باشد.");
        if ((File.GetAttributes(manifestPath) & FileAttributes.ReparsePoint) != 0)
            throw new InvalidDataException("فایل manifest نمی‌تواند پیوند نمادین یا مسیر بازهدایت‌شده باشد.");
        var manifestJson = ReadBackupJson(manifestPath, "manifest.json");
        using var manifestDoc = JsonDocument.Parse(manifestJson);
        if (manifestDoc.RootElement.ValueKind != JsonValueKind.Object)
            throw new InvalidDataException("ساختار اصلی manifest معتبر نیست.");
        var rootPropertyNames = new HashSet<string>(StringComparer.Ordinal);
        foreach (var property in manifestDoc.RootElement.EnumerateObject())
        {
            if (!rootPropertyNames.Add(property.Name))
                throw new InvalidDataException($"فیلد تکراری در manifest پیدا شد: {property.Name}");
        }
        if (manifestDoc.RootElement.TryGetProperty("AppVersion", out var appVersionElement) &&
            appVersionElement.ValueKind != JsonValueKind.String)
            throw new InvalidDataException("فیلد نسخه برنامه در manifest معتبر نیست.");
        if (manifestDoc.RootElement.TryGetProperty("SchemaVersion", out var schemaElement) &&
            (schemaElement.ValueKind != JsonValueKind.Number ||
             !schemaElement.TryGetInt32(out var schemaVersion) || schemaVersion != 1))
            throw new InvalidDataException("نسخه ساختار پشتیبان با این برنامه سازگار نیست.");
        if (!manifestDoc.RootElement.TryGetProperty("Files", out var filesElement) ||
            filesElement.ValueKind != JsonValueKind.Object || !filesElement.EnumerateObject().Any())
            throw new InvalidDataException("ساختار فایل پشتیبان معتبر نیست.");

        var validated = new List<(string Source, string Destination)>();
        var seenNames = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entry in filesElement.EnumerateObject())
        {
            if (!seenNames.Add(entry.Name))
                throw new InvalidDataException($"نام فایل در manifest تکراری است: {entry.Name}");
            if (!allowed.TryGetValue(entry.Name, out var destination) ||
                !string.Equals(Path.GetFileName(entry.Name), entry.Name, StringComparison.Ordinal))
                throw new InvalidDataException($"نام فایل غیرمجاز در پشتیبان: {entry.Name}");
            if (entry.Value.ValueKind != JsonValueKind.String)
                throw new InvalidDataException($"هش فایل {entry.Name} باید متن باشد.");
            var expectedHash = entry.Value.GetString() ?? "";
            if (expectedHash.Length != 64 || !expectedHash.All(Uri.IsHexDigit))
                throw new InvalidDataException($"قالب هش فایل {entry.Name} معتبر نیست.");

            var source = Path.GetFullPath(Path.Combine(backupFolder, entry.Name));
            if (!source.StartsWith(backupPrefix, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException($"مسیر فایل {entry.Name} خارج از پوشه پشتیبان است.");
            if (!File.Exists(source)) throw new FileNotFoundException("فایل پشتیبان پیدا نشد.", source);
            if ((File.GetAttributes(source) & FileAttributes.ReparsePoint) != 0)
                throw new InvalidDataException($"فایل پشتیبان {entry.Name} نمی‌تواند پیوند نمادین یا مسیر بازهدایت‌شده باشد.");
            var actualHash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(source)));
            if (!string.Equals(expectedHash, actualHash, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException($"اعتبارسنجی فایل {entry.Name} ناموفق بود.");
            validated.Add((source, destination));
        }

        if (validated.Count == 0)
            throw new InvalidDataException("نسخه پشتیبان هیچ فایل داده‌ای ندارد.");
        if (!validated.Any(x => string.Equals(Path.GetFileName(x.Destination), "channels.json", StringComparison.Ordinal)))
            throw new InvalidDataException("فایل اصلی کانال‌ها در این نسخه پشتیبان وجود ندارد.");
        return validated;
    }

    private static void CommitRestoreFiles(
        IReadOnlyList<(string Source, string Destination)> validated,
        Action? afterFilesCommitted = null)
    {
        var originals = validated.ToDictionary(
            item => item.Destination,
            item => File.Exists(item.Destination) ? File.ReadAllBytes(item.Destination) : null);
        var staged = new List<(string Temp, string Destination)>();
        try
        {
            foreach (var item in validated)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(item.Destination)!);
                var temp = item.Destination + ".restore." + Guid.NewGuid().ToString("N") + ".tmp";
                File.Copy(item.Source, temp, false);
                staged.Add((temp, item.Destination));
            }
            foreach (var item in staged)
                File.Move(item.Temp, item.Destination, true);
            afterFilesCommitted?.Invoke();
        }
        catch (Exception restoreException)
        {
            var rollbackErrors = new List<string>();
            foreach (var item in staged)
            {
                try { if (File.Exists(item.Temp)) File.Delete(item.Temp); }
                catch (Exception cleanupException)
                {
                    rollbackErrors.Add($"پاک‌سازی فایل موقت {item.Temp}: {cleanupException.Message}");
                }
            }
            foreach (var original in originals)
            {
                string? rollbackTemp = null;
                try
                {
                    if (original.Value is null)
                    {
                        if (File.Exists(original.Key)) File.Delete(original.Key);
                    }
                    else
                    {
                        rollbackTemp = original.Key + ".rollback." + Guid.NewGuid().ToString("N") + ".tmp";
                        File.WriteAllBytes(rollbackTemp, original.Value);
                        File.Move(rollbackTemp, original.Key, true);
                        rollbackTemp = null;
                    }
                }
                catch (Exception rollbackException)
                {
                    rollbackErrors.Add($"بازگردانی {original.Key}: {rollbackException.Message}");
                    if (rollbackTemp is not null)
                    {
                        try { if (File.Exists(rollbackTemp)) File.Delete(rollbackTemp); }
                        catch (Exception cleanupException)
                        {
                            rollbackErrors.Add($"پاک‌سازی فایل موقت بازگردانی {rollbackTemp}: {cleanupException.Message}");
                        }
                    }
                }
            }
            if (rollbackErrors.Count > 0)
                throw new AggregateException(
                    $"بازیابی ناموفق بود: {restoreException.Message}{Environment.NewLine}بازگردانی کامل اطلاعات قبلی تأیید نشد:{Environment.NewLine}{string.Join(Environment.NewLine, rollbackErrors)}",
                    restoreException);
            throw new IOException("بازیابی انجام نشد؛ فایل‌های قبلی با موفقیت به وضعیت پیشین بازگردانده شدند.", restoreException);
        }
    }
    private void RestoreData_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "انتخاب فایل manifest نسخه پشتیبان",
            Filter = "Backup manifest (manifest.json)|manifest.json",
            CheckFileExists = true
        };
        if (dialog.ShowDialog(this) != true) return;

        try
        {
            var allowed = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["channels.json"] = _dataFile,
                ["contacts.json"] = _contactsFile,
                ["interaction_history.json"] = _historyFile,
                ["search_results.json"] = _searchResultsFile,
                ["product_catalog.json"] = _productsFile
            };
            var validated = ValidateBackupManifest(dialog.FileName, allowed);
            List<ChannelItem>? restoredChannels = null;
            List<ContactItem>? restoredContacts = null;
            List<InteractionRecord>? restoredHistory = null;
            List<RelatedChannelResult>? restoredSearchResults = null;

            foreach (var item in validated)
            {
                var fileName = Path.GetFileName(item.Destination);
                var json = ReadBackupJson(item.Source, fileName);
                switch (fileName)
                {
                    case "channels.json":
                        restoredChannels = DeserializeRequiredList<ChannelItem>(json, fileName);
                        break;
                    case "contacts.json":
                        restoredContacts = DeserializeRequiredList<ContactItem>(json, fileName);
                        break;
                    case "interaction_history.json":
                        restoredHistory = DeserializeRequiredList<InteractionRecord>(json, fileName);
                        break;
                    case "search_results.json":
                        restoredSearchResults = DeserializeRequiredList<RelatedChannelResult>(json, fileName);
                        break;
                    case "product_catalog.json":
                        ProductCatalogWindow.ValidateCatalogJson(json);
                        break;
                }
            }
            ValidateRestoredData(restoredChannels, restoredContacts, restoredHistory, restoredSearchResults);

            if (MessageBox.Show(this,
                $"قرار است {validated.Count} فایل داده از نسخه پشتیبان بازیابی شود. قبل از جایگزینی، از اطلاعات فعلی نسخه پشتیبان اضطراری ساخته می‌شود. ادامه می‌دهید؟",
                "تأیید بازیابی", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;

            var safetyFolder = CreateDataBackup("BeforeRestore");
            CommitRestoreFiles(validated, () =>
            {
                var previousChannels = _channels.ToList();
                var previousContacts = _contacts.ToList();
                var previousHistory = _history.ToList();
                var previousSearchResults = _searchResults.ToList();
                try
                {
                    _channels.Clear();
                    foreach (var item in restoredChannels!) _channels.Add(item);
                    if (restoredContacts is not null)
                    {
                        _contacts.Clear();
                        foreach (var item in restoredContacts) _contacts.Add(item);
                    }
                    if (restoredHistory is not null)
                    {
                        _history.Clear();
                        foreach (var item in restoredHistory.OrderByDescending(x => x.CreatedAt))
                            _history.Add(item);
                    }
                    if (restoredSearchResults is not null)
                    {
                        _searchResults.Clear();
                        foreach (var item in restoredSearchResults)
                        {
                            if (Uri.TryCreate(item.Url, UriKind.Absolute, out var savedUri) &&
                                savedUri.Scheme == Uri.UriSchemeHttps &&
                                (savedUri.Host == "rubika.ir" ||
                                 savedUri.Host.EndsWith(".rubika.ir", StringComparison.OrdinalIgnoreCase)) &&
                                !_searchResults.Any(x => string.Equals(
                                    NormalizeRubikaAddress(x.Url), NormalizeRubikaAddress(item.Url),
                                    StringComparison.Ordinal)))
                                _searchResults.Add(item);
                        }
                    }
                    _channelsView.Refresh();
                    _contactsView.Refresh();
                    SearchResultsGrid.Items.Refresh();
                    UpdateCount();
                    UpdateDashboardStats();
                }
                catch
                {
                    _channels.Clear();
                    foreach (var item in previousChannels) _channels.Add(item);
                    _contacts.Clear();
                    foreach (var item in previousContacts) _contacts.Add(item);
                    _history.Clear();
                    foreach (var item in previousHistory) _history.Add(item);
                    _searchResults.Clear();
                    foreach (var item in previousSearchResults) _searchResults.Add(item);
                    throw;
                }
            });
            StatusText.Text = "بازیابی اطلاعات با موفقیت انجام شد.";
            MessageBox.Show(this, $"بازیابی انجام شد. نسخه اضطراری اطلاعات قبلی نیز اینجاست:\n{safetyFolder}",
                "بازیابی کامل شد", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            var message = FormatRestoreFailure(ex);
            StatusText.Text = "بازیابی ناموفق بود؛ اطلاعات فعلی حفظ شدند مگر اینکه پیام خلاف آن را اعلام کند.";
            MessageBox.Show(this, message, "خطا در بازیابی اطلاعات", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void ExportReport_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog
        {
            Title = "ذخیره گزارش محلی",
            Filter = "فایل CSV اکسل (*.csv)|*.csv",
            DefaultExt = ".csv",
            AddExtension = true,
            FileName = $"Rubika_Report_{DateTime.Now:yyyyMMdd_HHmm}.csv",
            OverwritePrompt = true
        };

        if (dialog.ShowDialog(this) != true) return;

        try
        {
            var lines = new List<string>
            {
                CsvCell("گزارش محلی مدیریت روبیکا"),
                CsvCell("تاریخ تهیه") + "," + CsvCell(DateTime.Now.ToString("yyyy/MM/dd HH:mm")),
                "",
                CsvCell("خلاصه آماری"),
                CsvCell("شاخص") + "," + CsvCell("تعداد"),
                CsvCell("کل کانال‌ها") + "," + _channels.Count,
                CsvCell("ارزیابی‌شده") + "," + _channels.Count(x => x.RelevanceScore >= 0),
                CsvCell("ارزیابی‌نشده") + "," + _channels.Count(x => x.RelevanceScore < 0),
                CsvCell("مرتبط") + "," + _channels.Count(x => x.RelevanceScore >= 70),
                CsvCell("نسبتاً مرتبط") + "," + _channels.Count(x => x.RelevanceScore >= 40 && x.RelevanceScore < 70),
                CsvCell("ارتباط کم") + "," + _channels.Count(x => x.RelevanceScore >= 0 && x.RelevanceScore < 40),
                CsvCell("دارای لینک معتبر روبیکا") + "," + _channels.Count(x => Uri.TryCreate(x.Address, UriKind.Absolute, out var u) && u.Scheme == Uri.UriSchemeHttps && (u.Host == "rubika.ir" || u.Host.EndsWith(".rubika.ir", StringComparison.OrdinalIgnoreCase))),
                CsvCell("نیازمند بررسی") + "," + _channels.Count(x => x.Status.Contains("نیازمند بررسی", StringComparison.OrdinalIgnoreCase)),
                CsvCell("مخاطبین دارای رضایت ثبت‌شده") + "," + _contacts.Count(x => x.HasConsent),
                CsvCell("رویدادهای ارسال تأییدشده دستی") + "," + _history.Count(x => x.Type == "Sent"),
                "",
                CsvCell("فهرست کانال‌ها"),
                string.Join(",", new[] { "نام کانال", "شناسه یا لینک", "تاریخ ثبت", "وضعیت", "امتیاز ارتباط", "یادداشت بررسی" }.Select(CsvCell))
            };

            foreach (var channel in _channels)
            {
                lines.Add(string.Join(",", new[]
                {
                    CsvCell(channel.Name), CsvCell(channel.Address), CsvCell(channel.AddedAt),
                    CsvCell(channel.Status), CsvCell(channel.RelevanceScore < 0 ? "ارزیابی‌نشده" : channel.RelevanceScore.ToString(CultureInfo.InvariantCulture)),
                    CsvCell(channel.ReviewNotes)
                }));
            }

            lines.Add("");
            lines.Add(CsvCell("نتایج جست‌وجوی روبیکا"));
            lines.Add(string.Join(",", new[] { "عنوان نتیجه", "نشانی", "موضوع", "وضعیت ارتباط", "امتیاز", "یادداشت ارزیابی" }.Select(CsvCell)));
            foreach (var result in _searchResults)
            {
                lines.Add(string.Join(",", new[]
                {
                    CsvCell(result.Title), CsvCell(result.Url), CsvCell(result.Topic),
                    CsvCell(result.Relevance), CsvCell(result.Score < 0 ? "ارزیابی‌نشده" : result.Score.ToString(CultureInfo.InvariantCulture)),
                    CsvCell(result.ReviewNotes)
                }));
            }

            lines.Add("");
            lines.Add(CsvCell("تاریخچه تعاملات"));
            lines.Add(string.Join(",", new[] { "نام مخاطب", "نوع رویداد", "زمان", "جزئیات", "فاصله روزانه" }.Select(CsvCell)));
            foreach (var record in _history.OrderBy(x => x.CreatedAt))
            {
                lines.Add(string.Join(",", new[]
                {
                    CsvCell(record.ContactName), CsvCell(record.TypeLabel),
                    CsvCell(record.CreatedAt.ToLocalTime().ToString("yyyy/MM/dd HH:mm")),
                    CsvCell(record.Details), CsvCell(record.CooldownDays.ToString(CultureInfo.InvariantCulture))
                }));
            }

            File.WriteAllText(dialog.FileName, string.Join(Environment.NewLine, lines), new UTF8Encoding(true));
            StatusText.Text = "گزارش CSV با موفقیت در مسیر انتخابی ذخیره شد.";
            MessageBox.Show(this, "گزارش ذخیره شد. فایل شامل آمار، فهرست کانال‌ها و تاریخچه تعاملات است.", "خروجی موفق",
                MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "خطا در تهیه گزارش", MessageBoxButton.OK, MessageBoxImage.Error);
            StatusText.Text = "تهیه گزارش ناموفق بود.";
        }
    }

    private void CopyMarketingOutput_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(MarketingOutputBox.Text))
        {
            MarketingOutputBox.Text = "ابتدا یکی از بخش‌های تحلیل سئو یا ساخت پیش‌نویس را اجرا کنید.";
            return;
        }

        Clipboard.SetText(MarketingOutputBox.Text);
        StatusText.Text = "خروجی بازاریابی کپی شد.";
    }
}

public class RelatedChannelResult
{
    public string Title { get; set; } = "";
    public string Url { get; set; } = "";
    public string Description { get; set; } = "";
    public string Relevance { get; set; } = "";
    public string Topic { get; set; } = "";
    public string ReviewNotes { get; set; } = "";
    public int Score { get; set; } = -1;
    public string ScoreLabel => Score < 0 ? "ارزیابی نشده" : $"{Score} از ۱۰۰";
}

public class ContactItem
{
    public string Name { get; set; } = "";
    public string Address { get; set; } = "";
    public string Notes { get; set; } = "";
    public bool HasConsent { get; set; }
    public string AddedAt { get; set; } = "";
    public string ConsentLabel => HasConsent ? "رضایت ثبت‌شده" : "بدون رضایت";
}

public class InteractionRecord
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string ContactName { get; set; } = "";
    public string ContactAddress { get; set; } = "";
    public string Type { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
    public string Details { get; set; } = "";
    public int CooldownDays { get; set; }
    public string TypeLabel => Type switch
    {
        "DraftPrepared" => "پیش‌نویس",
        "Approved" => "تأیید دستی",
        "Sent" => "ارسال تأییدشده",
        _ => Type
    };
    public string CreatedAtLocal => CreatedAt.ToLocalTime().ToString("yyyy/MM/dd HH:mm");
}

public class ChannelItem
{
    public string Name { get; set; } = "";
    public string Address { get; set; } = "";
    public string AddedAt { get; set; } = "";
    public string AddedAtPersian
    {
        get
        {
            if (!DateTime.TryParseExact(AddedAt, "yyyy/MM/dd HH:mm",
                    CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
                return AddedAt;

            var calendar = new PersianCalendar();
            return string.Format(CultureInfo.InvariantCulture, "{0:0000}/{1:00}/{2:00} {3:HH:mm}",
                calendar.GetYear(date), calendar.GetMonth(date), calendar.GetDayOfMonth(date), date);
        }
    }
    public string Status { get; set; } = "";
    public int FollowerCount { get; set; }
    public int PostCount { get; set; }
    public int FollowerGained { get; set; }
    public int FollowerLost { get; set; }
    public int FollowerNet => FollowerGained - FollowerLost;
    public int RelevanceScore { get; set; } = -1;
    public string ReviewNotes { get; set; } = "";
    public string ReviewScoreLabel => RelevanceScore < 0 ? "ارزیابی نشده" : $"{RelevanceScore} از ۱۰۰";
}
