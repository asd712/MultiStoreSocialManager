using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using SocialMediaAssistant.Core.Storage;

namespace SocialMediaAssistant.Desktop;

public partial class ScheduleWindow : Window
{
    private readonly string _channelsFile = Path.Combine(WindowsDataDirectoryProvider.DataDirectory, "channels.json");
    private readonly JsonListRepository<ScheduleItem, string> _scheduleRepository =
        new(WindowsDataDirectoryProvider.CreateStore(), "scheduled_posts.json", item => item.Id, StringComparer.Ordinal);
    private readonly string _scheduleFile = Path.Combine(WindowsDataDirectoryProvider.DataDirectory, "scheduled_posts.json");
    private readonly ObservableCollection<ScheduleItem> _items = new();
    private bool _loadFailed;

    public ScheduleWindow()
    {
        InitializeComponent();
        PublishDatePicker.SelectedDate = DateTime.Today;
        PublishDatePicker.DisplayDateStart = DateTime.Today;
        SchedulesGrid.ItemsSource = _items;
        LoadChannels();
        LoadSchedules();
    }

    private void LoadChannels()
    {
        try
        {
            if (!File.Exists(_channelsFile))
            {
                StatusText.Text = "ابتدا دست‌کم یک کانال ثبت کنید.";
                ChannelComboBox.IsEnabled = false;
                return;
            }

            using var document = JsonDocument.Parse(File.ReadAllText(_channelsFile));
            var names = document.RootElement.EnumerateArray()
                .Where(x => x.ValueKind == JsonValueKind.Object &&
                            x.TryGetProperty("Name", out var name) &&
                            name.ValueKind == JsonValueKind.String &&
                            !string.IsNullOrWhiteSpace(name.GetString()))
                .Select(x => x.GetProperty("Name").GetString()!.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(x => x, StringComparer.CurrentCulture)
                .ToList();

            ChannelComboBox.ItemsSource = names;
            if (names.Count > 0)
                ChannelComboBox.SelectedIndex = 0;
            else
            {
                ChannelComboBox.IsEnabled = false;
                StatusText.Text = "فهرست کانال‌ها خالی است؛ ابتدا یک کانال ثبت کنید.";
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException)
        {
            ChannelComboBox.IsEnabled = false;
            StatusText.Text = "خواندن فهرست کانال‌ها ناموفق بود.";
            MessageBox.Show(this, ex.Message, "خطا در خواندن کانال‌ها", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void LoadSchedules()
    {
        try
        {
            if (!File.Exists(_scheduleFile))
                return;
            var items = _scheduleRepository.GetAllAsync().GetAwaiter().GetResult()
                ?? throw new InvalidDataException("فهرست زمان‌بندی خالی یا نامعتبر است.");

            foreach (var item in items)
            {
                if (string.IsNullOrWhiteSpace(item.Id) ||
                    string.IsNullOrWhiteSpace(item.ChannelName) ||
                    string.IsNullOrWhiteSpace(item.ContentTitle))
                    throw new InvalidDataException("یکی از برنامه‌ها اطلاعات ضروری ندارد.");

                _items.Add(item);
            }

            RefreshGrid();
            StatusText.Text = $"{_items.Count.ToString(CultureInfo.GetCultureInfo("fa-IR"))} برنامه بارگذاری شد.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException)
        {
            _loadFailed = true;
            MessageBox.Show(this,
                "فایل زمان‌بندی قابل خواندن نیست. برای جلوگیری از بازنویسی اطلاعات، ذخیره‌سازی تا رفع مشکل غیرفعال شد.\n\n" + ex.Message,
                "خطا در اطلاعات زمان‌بندی", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void AddSchedule_Click(object sender, RoutedEventArgs e)
    {
        if (ChannelComboBox.SelectedItem is not string channel)
        {
            MessageBox.Show(this, "ابتدا یک کانال انتخاب کنید.", "انتخاب کانال", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        if (PublishDatePicker.SelectedDate is not DateTime date)
        {
            MessageBox.Show(this, "تاریخ انتشار را انتخاب کنید.", "تاریخ نامعتبر", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (!TimeSpan.TryParseExact(PublishTimeBox.Text.Trim(), @"hh\:mm",
                CultureInfo.InvariantCulture, out var time) || time < TimeSpan.Zero || time >= TimeSpan.FromDays(1))
        {
            MessageBox.Show(this, "ساعت را با قالب ۲۴ ساعته HH:mm وارد کنید؛ مانند 18:30.", "ساعت نامعتبر", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var title = ContentTitleBox.Text.Trim();
        if (title.Length < 2)
        {
            MessageBox.Show(this, "عنوان یا موضوع محتوا را وارد کنید.", "عنوان لازم است", MessageBoxButton.OK, MessageBoxImage.Warning);
            ContentTitleBox.Focus();
            return;
        }

        var plannedAt = date.Date.Add(time);
        if (plannedAt < DateTime.Now)
        {
            MessageBox.Show(this, "زمان برنامه‌ریزی باید در آینده باشد.", "زمان گذشته", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        _items.Add(new ScheduleItem
        {
            Id = Guid.NewGuid().ToString("N"),
            ChannelName = channel,
            PlannedAt = plannedAt,
            ContentTitle = title,
            Notes = NotesBox.Text.Trim(),
            Status = "برنامه‌ریزی‌شده؛ بدون ارسال خودکار"
        });

        RefreshGrid();
        ContentTitleBox.Clear();
        NotesBox.Clear();
        StatusText.Text = "برنامه به فهرست محلی اضافه شد؛ برای ماندگاری، ذخیره تغییرات را بزنید.";
    }

    private void RemoveSchedule_Click(object sender, RoutedEventArgs e)
    {
        if (SchedulesGrid.SelectedItem is not ScheduleItem selected)
        {
            MessageBox.Show(this, "یک برنامه را از فهرست انتخاب کنید.", "انتخاب برنامه", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        if (MessageBox.Show(this, $"برنامه «{selected.ContentTitle}» حذف شود؟",
                "تأیید حذف", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;

        _items.Remove(selected);
        RefreshGrid();
        StatusText.Text = "مورد از فهرست حذف شد؛ برای ثبت نهایی، ذخیره تغییرات را بزنید.";
    }

    private void SaveSchedules_Click(object sender, RoutedEventArgs e)
    {
        if (_loadFailed)
        {
            MessageBox.Show(this, "به دلیل خطا در بارگذاری فایل قبلی، ذخیره‌سازی برای جلوگیری از ازدست‌رفتن داده‌ها متوقف است.",
                "ذخیره‌سازی متوقف شد", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        try
        {
            _scheduleRepository.ReplaceAllAsync(_items.ToList()).GetAwaiter().GetResult();
            StatusText.Text = "Schedules saved: " + _items.Count.ToString(CultureInfo.GetCultureInfo("fa-IR")) + ".";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException or AggregateException)
        {
            var cause = ex is AggregateException aggregate ? aggregate.GetBaseException() : ex;
            MessageBox.Show(this, cause.Message, "Schedule save error", MessageBoxButton.OK, MessageBoxImage.Error);
            StatusText.Text = "Schedule save failed.";
        }
    }

    private void RefreshGrid()
    {
        var ordered = _items.OrderBy(x => x.PlannedAt).ToList();
        _items.Clear();
        foreach (var item in ordered)
            _items.Add(item);
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}

public sealed class ScheduleItem
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string ChannelName { get; set; } = "";
    public DateTime PlannedAt { get; set; }
    public string ContentTitle { get; set; } = "";
    public string Notes { get; set; } = "";
    public string Status { get; set; } = "";
}
