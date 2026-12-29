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

public partial class WarehouseWindow : Window
{
    private readonly JsonListRepository<ProductItem, string> _productRepository =
        new(WindowsDataDirectoryProvider.CreateStore(), "product_catalog.json", item => item.Id, StringComparer.Ordinal);
    private readonly JsonListRepository<WarehouseRecord, string> _recordRepository =
        new(WindowsDataDirectoryProvider.CreateStore(), "warehouse_records.json", item => item.Id, StringComparer.Ordinal);
    private readonly string _catalogFile = Path.Combine(WindowsDataDirectoryProvider.DataDirectory, "product_catalog.json");
    private readonly string _recordsFile = Path.Combine(WindowsDataDirectoryProvider.DataDirectory, "warehouse_records.json");
    private readonly ObservableCollection<WarehouseStockRow> _stockRows = new();
    private readonly ObservableCollection<WarehouseRecord> _returns = new();
    private readonly ObservableCollection<WarehouseRecord> _shortages = new();
    private List<ProductItem> _products = new();
    private bool _catalogLoadFailed;
    private bool _recordsLoadFailed;

    public WarehouseWindow()
    {
        InitializeComponent();
        ProductsGrid.ItemsSource = _stockRows;
        ReturnsGrid.ItemsSource = _returns;
        ShortagesGrid.ItemsSource = _shortages;
        LoadProducts();
        LoadRecords();
        ReturnProductBox.ItemsSource = _products;
        ShortageProductBox.ItemsSource = _products;
        if (_products.Count > 0)
        {
            ReturnProductBox.SelectedIndex = 0;
            ShortageProductBox.SelectedIndex = 0;
        }
        UpdateCounts();
        var canRecord = _products.Count > 0 && !_catalogLoadFailed && !_recordsLoadFailed;
        SaveReturnButton.IsEnabled = canRecord;
        SaveShortageButton.IsEnabled = canRecord;
    }

    private void LoadProducts()
    {
        try
        {
            if (!File.Exists(_catalogFile))
            {
                InventorySummaryText.Text = "هنوز کالایی در کاتالوگ ثبت نشده است؛ ابتدا از بخش «کاتالوگ کالاها» کالاهای مجاز را ثبت کنید.";
                return;
            }

            var json = File.ReadAllText(_catalogFile);
            ProductCatalogWindow.ValidateCatalogJson(json);
            _products = _productRepository.GetAllAsync().GetAwaiter().GetResult().ToList();
            foreach (var product in _products)
            {
                _stockRows.Add(new WarehouseStockRow
                {
                    Name = product.Name,
                    Sku = product.Sku,
                    Category = product.Category,
                    Stock = product.Stock,
                    Unit = product.Unit,
                    Status = product.Stock > 0 ? "موجود" : "ناموجود"
                });
            }
            var available = _products.Count(x => x.Stock > 0);
            var unavailable = _products.Count - available;
            InventorySummaryText.Text = "تعداد کالاها: " + _products.Count.ToString("N0", CultureInfo.CurrentCulture)
                + " | موجود: " + available.ToString("N0", CultureInfo.CurrentCulture)
                + " | ناموجود: " + unavailable.ToString("N0", CultureInfo.CurrentCulture);
        }
        catch (Exception ex)
        {
            _catalogLoadFailed = true;
            InventorySummaryText.Text = "خطا در خواندن کاتالوگ؛ ثبت انبار تا بررسی فایل غیرفعال است.";
            MessageBox.Show(this, "کاتالوگ کالاها بارگذاری نشد و فقط برای جلوگیری از تغییر ناخواسته، ثبت انبار غیرفعال شد.\n\n" + ex.Message,
                "خطا در بارگذاری کاتالوگ", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void LoadRecords()
    {
        try
        {
            if (!File.Exists(_recordsFile))
                return;

            var json = File.ReadAllText(_recordsFile);
            ValidateRecordsJson(json);
            var records = _recordRepository.GetAllAsync().GetAwaiter().GetResult();
            foreach (var record in records.OrderByDescending(x => x.CreatedAt))
            {
                if (record.Type == "Returned")
                    _returns.Add(record);
                else
                    _shortages.Add(record);
            }
        }
        catch (Exception ex)
        {
            _recordsLoadFailed = true;
            MessageBox.Show(this, "سوابق انبار بارگذاری نشد؛ برای جلوگیری از بازنویسی، ثبت و حذف غیرفعال شد.\n\n" + ex.Message,
                "خطا در سوابق انبار", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private static void ValidateRecordsJson(string json)
    {
        var records = JsonSerializer.Deserialize<List<WarehouseRecord>>(json)
            ?? throw new InvalidDataException("ساختار فایل سوابق انبار معتبر نیست.");
        ValidateRecords(records);
    }

    private static void ValidateRecords(List<WarehouseRecord> records)
    {
        if (records.Any(x => x is null))
            throw new InvalidDataException("فایل سوابق انبار دارای رکورد خالی است.");
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var record in records)
        {
            if (string.IsNullOrWhiteSpace(record.Id) || !ids.Add(record.Id))
                throw new InvalidDataException("شناسه خالی یا تکراری در سوابق انبار وجود دارد.");
            if (record.Type is not ("Returned" or "Shortage"))
                throw new InvalidDataException("نوع رکورد انبار معتبر نیست.");
            if (string.IsNullOrWhiteSpace(record.ProductId) || string.IsNullOrWhiteSpace(record.ProductName)
                || string.IsNullOrWhiteSpace(record.Unit) || record.Quantity <= 0)
                throw new InvalidDataException("اطلاعات کالا یا مقدار رکورد انبار معتبر نیست.");
            if (record.Notes?.Length > 1000)
                throw new InvalidDataException("یادداشت رکورد بیش از حد مجاز است.");
        }
    }

    private void SaveReturn_Click(object sender, RoutedEventArgs e)
    {
        AddRecord("Returned", ReturnProductBox, ReturnQuantityBox, ReturnNotesBox, _returns);
    }

    private void SaveShortage_Click(object sender, RoutedEventArgs e)
    {
        AddRecord("Shortage", ShortageProductBox, ShortageQuantityBox, ShortageNotesBox, _shortages);
    }

    private void AddRecord(string type, ComboBox productBox, TextBox quantityBox, TextBox notesBox,
        ObservableCollection<WarehouseRecord> target)
    {
        if (_catalogLoadFailed || _recordsLoadFailed)
        {
            MessageBox.Show(this, "به دلیل خطای بارگذاری اطلاعات، ثبت جدید غیرفعال است.", "ثبت انبار",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (productBox.SelectedItem is not ProductItem product)
        {
            MessageBox.Show(this, "ابتدا یک کالا انتخاب کنید.", "ثبت انبار",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var rawQuantity = quantityBox.Text.Trim();
        if ((!decimal.TryParse(rawQuantity, NumberStyles.Number, CultureInfo.CurrentCulture, out var quantity)
            && !decimal.TryParse(rawQuantity, NumberStyles.Number, CultureInfo.InvariantCulture, out quantity))
            || quantity <= 0)
        {
            MessageBox.Show(this, "مقدار باید عددی بزرگ‌تر از صفر باشد.", "مقدار نامعتبر",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var notes = notesBox.Text.Trim();
        if (notes.Length > 1000)
        {
            MessageBox.Show(this, "توضیحات نباید بیشتر از ۱۰۰۰ نویسه باشد.", "توضیحات نامعتبر",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var record = new WarehouseRecord
        {
            Id = Guid.NewGuid().ToString("N"),
            ProductId = product.Id,
            Sku = product.Sku,
            ProductName = product.Name,
            Type = type,
            Quantity = quantity,
            Unit = product.Unit,
            Notes = notes,
            CreatedAt = DateTimeOffset.Now
        };
        var candidate = _returns.Concat(_shortages).Append(record).ToList();
        if (!PersistRecords(candidate))
            return;

        target.Insert(0, record);
        quantityBox.Clear();
        notesBox.Clear();
        UpdateCounts();
    }

    private void DeleteReturn_Click(object sender, RoutedEventArgs e)
    {
        DeleteRecord(ReturnsGrid, _returns);
    }

    private void DeleteShortage_Click(object sender, RoutedEventArgs e)
    {
        DeleteRecord(ShortagesGrid, _shortages);
    }

    private void DeleteRecord(DataGrid grid, ObservableCollection<WarehouseRecord> target)
    {
        if (grid.SelectedItem is not WarehouseRecord selected)
        {
            MessageBox.Show(this, "ابتدا یک رکورد را انتخاب کنید.", "حذف رکورد",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        if (MessageBox.Show(this, "این رکورد از سوابق انبار حذف شود؟", "تأیید حذف",
            MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
            return;

        var candidate = _returns.Concat(_shortages).Where(x => x.Id != selected.Id).ToList();
        if (!PersistRecords(candidate))
            return;

        target.Remove(selected);
        UpdateCounts();
    }

    private bool PersistRecords(List<WarehouseRecord> records)
    {
        try
        {
            ValidateRecords(records);
            if (File.Exists(_recordsFile))
                ValidateRecordsJson(File.ReadAllText(_recordsFile));
            _recordRepository.ReplaceAllAsync(records).GetAwaiter().GetResult();
            return true;
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Warehouse record save error",
                MessageBoxButton.OK, MessageBoxImage.Error);
            return false;
        }
    }

    private void UpdateCounts()
    {
        ReturnCountText.Text = "ثبت‌های برگشتی: " + _returns.Count.ToString("N0", CultureInfo.CurrentCulture);
        ShortageCountText.Text = "ثبت‌های کسری: " + _shortages.Count.ToString("N0", CultureInfo.CurrentCulture);
    }
}

public class WarehouseStockRow
{
    public string Name { get; set; } = "";
    public string Sku { get; set; } = "";
    public string Category { get; set; } = "";
    public decimal Stock { get; set; }
    public string Unit { get; set; } = "";
    public string StockLabel => Stock.ToString("N2", CultureInfo.CurrentCulture) + " " + Unit;
    public string Status { get; set; } = "";
}

public class WarehouseRecord
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string ProductId { get; set; } = "";
    public string Sku { get; set; } = "";
    public string ProductName { get; set; } = "";
    public string Type { get; set; } = "";
    public decimal Quantity { get; set; }
    public string Unit { get; set; } = "";
    public string Notes { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.Now;
    public string QuantityLabel => Quantity.ToString("N2", CultureInfo.CurrentCulture) + " " + Unit;
    public string CreatedAtLabel => CreatedAt.ToLocalTime().ToString("yyyy/MM/dd HH:mm");
}
