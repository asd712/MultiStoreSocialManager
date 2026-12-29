using Microsoft.Win32;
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

public partial class ProductCatalogWindow : Window
{
    private readonly ObservableCollection<ProductItem> _products = new();
    private readonly JsonListRepository<ProductItem, string> _productRepository =
        new(WindowsDataDirectoryProvider.CreateStore(), "product_catalog.json", item => item.Id, StringComparer.Ordinal);
    private readonly string _dataFile = Path.Combine(WindowsDataDirectoryProvider.DataDirectory, "product_catalog.json");
    private bool _loadFailed;
    private bool _isUpdatingSelection;

    private static readonly string[] AllowedCategories =
    {
        "شکلات و شیرینی",
        "تنقلات",
        "آبمیوه",
        "نوشیدنی‌های بدون الکل",
        "نوشیدنی انرژی‌زا",
        "قهوه و نسکافه",
        "سایر خوراکی‌های بسته‌بندی‌شده"
    };

    private static readonly string[] RestrictedTerms =
    {
        "دخانیات", "سیگار", "تنباکو", "قلیان", "ویپ", "نیکوتین",
        "فندک", "گاز فندک", "کبریت", "lighter", "tobacco", "cigarette",
        "nicotine", "vape", "matchstick", "matches"
    };

    public ProductCatalogWindow()
    {
        InitializeComponent();
        ProductsGrid.ItemsSource = _products;
        CategoryBox.ItemsSource = AllowedCategories;
        CategoryBox.SelectedIndex = 0;
        UnitBox.ItemsSource = new[] { "عدد", "بسته", "کارتن", "بطری", "قوطی", "کیلوگرم", "گرم" };
        UnitBox.SelectedIndex = 0;
        CurrencyBox.ItemsSource = new[] { "تومان", "ریال" };
        CurrencyBox.SelectedIndex = 0;
        LoadProducts();
    }

    private void LoadProducts()
    {
        try
        {
            if (!File.Exists(_dataFile))
                return;

            var json = File.ReadAllText(_dataFile);
            ValidateCatalogJson(json);
            var items = _productRepository.GetAllAsync().GetAwaiter().GetResult();

            foreach (var item in items)
            {
                ValidateProduct(item);
                _products.Add(item);
            }
            RefreshProducts();
        }
        catch (Exception ex)
        {
            _loadFailed = true;
            MessageBox.Show(this,
                "فایل کاتالوگ بارگذاری نشد؛ برای جلوگیری از بازنویسی اطلاعات، ذخیره غیرفعال شد. ابتدا فایل را بررسی یا از نسخه پشتیبان بازیابی کنید.\n\n" + ex.Message,
                "خطا در بارگذاری کاتالوگ", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    public static void ValidateCatalogJson(string json)
    {
        var items = JsonSerializer.Deserialize<List<ProductItem>>(json)
            ?? throw new InvalidDataException("ساختار فایل کاتالوگ معتبر نیست.");
        if (items.Any(item => item is null))
            throw new InvalidDataException("فایل کاتالوگ دارای رکورد خالی است.");
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var skus = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in items)
        {
            ValidateProduct(item);
            if (string.IsNullOrWhiteSpace(item.Id) || !ids.Add(item.Id))
                throw new InvalidDataException("شناسه خالی یا تکراری در کاتالوگ وجود دارد.");
            if (!string.IsNullOrWhiteSpace(item.Sku) && !skus.Add(item.Sku))
                throw new InvalidDataException("کد کالای تکراری در کاتالوگ وجود دارد.");
        }
    }

    private static void ValidateProduct(ProductItem item)
    {
        if (string.IsNullOrWhiteSpace(item.Name))
            throw new InvalidDataException("نام کالا نمی‌تواند خالی باشد.");
        if (!AllowedCategories.Contains(item.Category, StringComparer.Ordinal))
            throw new InvalidDataException("گروه کالای ثبت‌شده مجاز نیست.");
        if (ContainsRestrictedTerms(item.Name) || ContainsRestrictedTerms(item.Category) ||
            ContainsRestrictedTerms(item.Notes))
            throw new InvalidDataException("این کالا در گروه‌های قابل مدیریت این بخش قرار نمی‌گیرد.");
        if (item.UnitPrice < 0 || item.Stock < 0)
            throw new InvalidDataException("قیمت و موجودی نمی‌توانند منفی باشند.");
        if (item.Currency is not ("تومان" or "ریال"))
            throw new InvalidDataException("واحد پول معتبر نیست.");
        if (string.IsNullOrWhiteSpace(item.Unit))
            throw new InvalidDataException("واحد شمارش باید مشخص باشد.");
    }

    private static bool ContainsRestrictedTerms(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return false;
        return RestrictedTerms.Any(term => value.Contains(term, StringComparison.OrdinalIgnoreCase));
    }

    private bool TryReadForm(out ProductItem item)
    {
        item = new ProductItem();
        var name = NameBox.Text.Trim();
        var category = CategoryBox.SelectedItem as string ?? "";
        var unit = UnitBox.SelectedItem as string ?? "";
        var currency = CurrencyBox.SelectedItem as string ?? "";
        if (string.IsNullOrWhiteSpace(name))
        {
            MessageBox.Show(this, "نام کالا را وارد کنید.", "اطلاعات ناقص", MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }
        if (ContainsRestrictedTerms(name) || ContainsRestrictedTerms(NotesBox.Text))
        {
            MessageBox.Show(this, "این بخش فقط برای گروه‌های کالایی مجاز تعریف شده است.", "گروه کالا پشتیبانی نمی‌شود", MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }
        if (!decimal.TryParse(PriceBox.Text.Trim(), NumberStyles.Number, CultureInfo.CurrentCulture, out var price) &&
            !decimal.TryParse(PriceBox.Text.Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out price))
        {
            MessageBox.Show(this, "قیمت را به‌صورت عدد معتبر وارد کنید.", "قیمت نامعتبر", MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }
        if (!decimal.TryParse(StockBox.Text.Trim(), NumberStyles.Number, CultureInfo.CurrentCulture, out var stock) &&
            !decimal.TryParse(StockBox.Text.Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out stock))
        {
            MessageBox.Show(this, "موجودی را به‌صورت عدد معتبر وارد کنید.", "موجودی نامعتبر", MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }
        item = new ProductItem
        {
            Id = ProductsGrid.SelectedItem is ProductItem selected ? selected.Id : Guid.NewGuid().ToString("N"),
            Name = name,
            Sku = SkuBox.Text.Trim(),
            Category = category,
            Unit = unit,
            UnitPrice = price,
            Currency = currency,
            Stock = stock,
            Notes = NotesBox.Text.Trim(),
            UpdatedAt = DateTimeOffset.Now
        };
        try { ValidateProduct(item); }
        catch (InvalidDataException ex)
        {
            MessageBox.Show(this, ex.Message, "اطلاعات نامعتبر", MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }
        var candidate = item;
        if (!string.IsNullOrWhiteSpace(candidate.Sku) &&
            _products.Any(existing => existing.Sku.Equals(candidate.Sku, StringComparison.OrdinalIgnoreCase) && existing.Id != candidate.Id))
        {
            MessageBox.Show(this, "این کد کالا قبلاً ثبت شده است.", "کد تکراری", MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }
        return true;
    }

    private void SaveProducts()
    {
        if (_loadFailed)
        {
            MessageBox.Show(this, "به‌دلیل خطای بارگذاری، ذخیره متوقف شده تا اطلاعات قبلی بازنویسی نشود.",
                "ذخیره محافظت‌شده", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        try
        {
            var items = _products.ToList();
            var json = JsonSerializer.Serialize(items, new JsonSerializerOptions { WriteIndented = true });
            ValidateCatalogJson(json);
            _productRepository.ReplaceAllAsync(items).GetAwaiter().GetResult();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Product catalog save error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void RefreshProducts()
    {
        var query = SearchBox.Text.Trim();
        var filtered = _products.Where(item =>
            string.IsNullOrWhiteSpace(query) ||
            item.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
            item.Sku.Contains(query, StringComparison.OrdinalIgnoreCase) ||
            item.Category.Contains(query, StringComparison.OrdinalIgnoreCase)).ToList();
        _isUpdatingSelection = true;
        ProductsGrid.ItemsSource = filtered;
        _isUpdatingSelection = false;
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e) => RefreshProducts();

    private void ProductsGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isUpdatingSelection || ProductsGrid.SelectedItem is not ProductItem item)
            return;
        NameBox.Text = item.Name;
        SkuBox.Text = item.Sku;
        CategoryBox.SelectedItem = item.Category;
        UnitBox.SelectedItem = item.Unit;
        PriceBox.Text = item.UnitPrice.ToString(CultureInfo.CurrentCulture);
        CurrencyBox.SelectedItem = item.Currency;
        StockBox.Text = item.Stock.ToString(CultureInfo.CurrentCulture);
        NotesBox.Text = item.Notes;
    }

    private void AddProduct_Click(object sender, RoutedEventArgs e)
    {
        if (_loadFailed)
        {
            SaveProducts();
            return;
        }
        if (!TryReadForm(out var item))
            return;
        if (_products.Any(existing => existing.Name.Equals(item.Name, StringComparison.OrdinalIgnoreCase) &&
                                      existing.Category == item.Category))
        {
            MessageBox.Show(this, "این کالا در همین گروه قبلاً ثبت شده است.", "کالای تکراری", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        _products.Add(item);
        SaveProducts();
        RefreshProducts();
        ClearForm();
    }

    private void UpdateProduct_Click(object sender, RoutedEventArgs e)
    {
        if (_loadFailed) { SaveProducts(); return; }
        if (ProductsGrid.SelectedItem is not ProductItem selected)
        {
            MessageBox.Show(this, "ابتدا یک کالا را از فهرست انتخاب کنید.", "انتخاب کالا", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        if (!TryReadForm(out var updated))
            return;
        var index = _products.IndexOf(selected);
        if (index < 0)
            return;
        _products[index] = updated;
        SaveProducts();
        RefreshProducts();
    }

    private void DeleteProduct_Click(object sender, RoutedEventArgs e)
    {
        if (_loadFailed) { SaveProducts(); return; }
        if (ProductsGrid.SelectedItem is not ProductItem selected)
        {
            MessageBox.Show(this, "ابتدا یک کالا را انتخاب کنید.", "انتخاب کالا", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        if (MessageBox.Show(this, $"کالای «{selected.Name}» حذف شود؟", "تأیید حذف", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;
        _products.Remove(selected);
        SaveProducts();
        RefreshProducts();
        ClearForm();
    }

    private void ClearForm_Click(object sender, RoutedEventArgs e) => ClearForm();

    private void ClearForm()
    {
        ProductsGrid.SelectedItem = null;
        NameBox.Clear();
        SkuBox.Clear();
        CategoryBox.SelectedIndex = 0;
        UnitBox.SelectedIndex = 0;
        PriceBox.Clear();
        CurrencyBox.SelectedIndex = 0;
        StockBox.Clear();
        NotesBox.Clear();
    }

    private static string CsvCell(string? value) => "\"" + (value ?? "").Replace("\"", "\"\"") + "\"";

    private void ExportPriceList_Click(object sender, RoutedEventArgs e)
    {
        if (_loadFailed)
        {
            MessageBox.Show(this, "به‌دلیل خطای بارگذاری، خروجی فهرست قیمت متوقف شد تا اطلاعات ناقص صادر نشود.",
                "خروجی محافظت‌شده", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        var dialog = new SaveFileDialog
        {
            Title = "ذخیره فهرست قیمت کالاهای مجاز",
            Filter = "CSV UTF-8 (*.csv)|*.csv",
            FileName = "product-price-list.csv"
        };
        if (dialog.ShowDialog(this) != true)
            return;
        var lines = new List<string>
        {
            string.Join(",", new[] { "کد کالا", "نام کالا", "گروه", "واحد", "قیمت واحد", "واحد پول", "موجودی" }.Select(CsvCell))
        };
        foreach (var item in _products.OrderBy(item => item.Category).ThenBy(item => item.Name))
        {
            lines.Add(string.Join(",", new[]
            {
                CsvCell(item.Sku), CsvCell(item.Name), CsvCell(item.Category), CsvCell(item.Unit),
                CsvCell(item.UnitPrice.ToString(CultureInfo.InvariantCulture)),
                CsvCell(item.Currency), CsvCell(item.Stock.ToString(CultureInfo.InvariantCulture))
            }));
        }
        File.WriteAllText(dialog.FileName, string.Join(Environment.NewLine, lines), new UTF8Encoding(true));
        MessageBox.Show(this, "فهرست قیمت در مسیر انتخابی ذخیره شد. هیچ پیامی ارسال نشده است.",
            "خروجی آماده است", MessageBoxButton.OK, MessageBoxImage.Information);
    }
}

public class ProductItem
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Sku { get; set; } = "";
    public string Name { get; set; } = "";
    public string Category { get; set; } = "";
    public string Unit { get; set; } = "عدد";
    public decimal UnitPrice { get; set; }
    public string Currency { get; set; } = "تومان";
    public decimal Stock { get; set; }
    public string Notes { get; set; } = "";
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.Now;
    public string PriceLabel => $"{UnitPrice.ToString("N0", CultureInfo.CurrentCulture)} {Currency}";
    public string StockLabel => Stock.ToString("N2", CultureInfo.CurrentCulture) + " " + Unit;
    public string UpdatedAtLabel => UpdatedAt.ToLocalTime().ToString("yyyy/MM/dd HH:mm");
}