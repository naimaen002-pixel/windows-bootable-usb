using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Security.Principal;
using System.Windows;
using Microsoft.Win32;
using WindowsBootableUsb.App.Models;
using WindowsBootableUsb.App.Services;
using WindowsBootableUsb.Core;

namespace WindowsBootableUsb.App;

public partial class MainWindow : Window
{
    private readonly IsoLibrary _library;
    private readonly WmiUsbDeviceService _deviceService;
    private readonly DiskPartService _diskPartService;
    private readonly BootableUsbWriter _writer;
    private CancellationTokenSource? _writeCancellation;
    private bool _isBusy;

    public MainWindow()
    {
        InitializeComponent();
        var libraryDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "WindowsBootableUsb");
        _library = new IsoLibrary(Path.Combine(libraryDirectory, "iso-library.json"));
        _deviceService = new WmiUsbDeviceService();
        _diskPartService = new DiskPartService();
        _writer = new BootableUsbWriter();
        IsoDataGrid.ItemsSource = IsoImages;
        Loaded += MainWindow_Loaded;
    }

    public ObservableCollection<IsoImageItem> IsoImages { get; } = [];

    private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        try
        {
            await RefreshLibraryAsync();
            await RefreshDevicesAsync();
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
    }

    private async void AddIsoButton_Click(object sender, RoutedEventArgs e)
    {
        var filePath = SelectIsoFile();
        if (filePath is not null)
        {
            await AddToLibraryAsync(filePath);
        }
    }

    private async void RemoveIsoButton_Click(object sender, RoutedEventArgs e)
    {
        if (IsoDataGrid.SelectedItem is not IsoImageItem selected)
        {
            MessageBox.Show(this, "ابتدا یک ویندوز را از لیست انتخاب کنید.", "انتخاب لازم است",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var confirmation = MessageBox.Show(this,
            $"«{selected.Name}» از کتابخانه حذف شود؟ فایل ISO از دیسک پاک نمی‌شود.",
            "حذف از کتابخانه", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);
        if (confirmation != MessageBoxResult.Yes)
        {
            return;
        }

        try
        {
            await _library.RemoveAsync(selected.Image.Id);
            await RefreshLibraryAsync();
            StatusText.Text = "آیتم از کتابخانه حذف شد.";
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
    }

    private async void BootFlashButton_Click(object sender, RoutedEventArgs e)
    {
        var filePath = SelectIsoFile();
        if (filePath is null)
        {
            return;
        }

        var image = await AddToLibraryAsync(filePath);
        if (image is not null)
        {
            await WriteToUsbAsync(image);
        }
    }

    private async void TransferSelectedButton_Click(object sender, RoutedEventArgs e)
    {
        if (IsoDataGrid.SelectedItem is not IsoImageItem selected)
        {
            MessageBox.Show(this, "ابتدا ویندوزی را که می‌خواهید به فلش منتقل شود انتخاب کنید.",
                "انتخاب ویندوز", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        await WriteToUsbAsync(selected.Image);
    }

    private async void RefreshDevicesButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            await RefreshDevicesAsync();
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
    }

    private void CancelWriteButton_Click(object sender, RoutedEventArgs e)
    {
        _writeCancellation?.Cancel();
        StatusText.Text = "در حال لغو عملیات...";
    }

    private string? SelectIsoFile()
    {
        var dialog = new OpenFileDialog
        {
            Title = "انتخاب فایل ISO ویندوز",
            Filter = "Windows ISO files (*.iso)|*.iso|All files (*.*)|*.*",
            CheckFileExists = true,
            Multiselect = false
        };
        return dialog.ShowDialog(this) == true ? dialog.FileName : null;
    }

    private async Task<IsoImage?> AddToLibraryAsync(string filePath)
    {
        try
        {
            var image = await _library.AddAsync(filePath);
            await RefreshLibraryAsync();
            StatusText.Text = $"«{image.Name}» به کتابخانه اضافه شد.";
            return image;
        }
        catch (Exception ex)
        {
            ShowError(ex);
            return null;
        }
    }

    private async Task RefreshLibraryAsync()
    {
        var images = await _library.LoadAsync();
        IsoImages.Clear();
        foreach (var image in images)
        {
            IsoImages.Add(new IsoImageItem(image));
        }

        LibraryEmptyText.Visibility = IsoImages.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private async Task RefreshDevicesAsync()
    {
        var devices = await _deviceService.GetUsbDevicesAsync();
        DevicesComboBox.ItemsSource = devices;
        DevicesComboBox.SelectedIndex = devices.Count == 1 ? 0 : -1;
        StatusText.Text = devices.Count == 0
            ? "هیچ فلش USB شناسایی نشد. فلش را متصل کنید و فهرست را به‌روزرسانی کنید."
            : "آماده";
    }

    private async Task WriteToUsbAsync(IsoImage image)
    {
        if (_isBusy)
        {
            return;
        }

        if (!File.Exists(image.FilePath))
        {
            MessageBox.Show(this, "فایل ISO انتخاب‌شده روی دیسک وجود ندارد.", "فایل پیدا نشد",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (DevicesComboBox.SelectedItem is not UsbDevice device)
        {
            MessageBox.Show(this, "ابتدا فلش USB موردنظر را از لیست انتخاب کنید.", "انتخاب فلش",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        if (device.ContainsPath(image.FilePath))
        {
            MessageBox.Show(this, "فایل ISO روی همان فلشی قرار دارد که می‌خواهید بازنویسی شود. ابتدا آن را به درایو دیگری منتقل کنید.",
                "مبدا و مقصد یکسان", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (device.SizeBytes > 0 && image.SizeBytes > device.SizeBytes)
        {
            MessageBox.Show(this, "حجم فایل ISO از ظرفیت فلش انتخاب‌شده بیشتر است.", "ظرفیت کافی نیست",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (!IsAdministrator())
        {
            MessageBox.Show(this, "برای دسترسی به دیسک فیزیکی، اپ را با دسترسی Administrator باز کنید.",
                "دسترسی Administrator", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var confirmation = MessageBox.Show(this,
            $"فلش «{device.DisplayName}» با فایل «{image.Name}» بازنویسی می‌شود.\n\n" +
            "تمام پارتیشن‌ها و اطلاعات در دسترس فلش پاک می‌شوند. آیا ادامه می‌دهید؟",
            "تأیید نوشتن روی فلش", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
        if (confirmation != MessageBoxResult.Yes)
        {
            return;
        }

        SetBusy(true);
        WriteProgressBar.Value = 0;
        var cancellation = new CancellationTokenSource();
        _writeCancellation = cancellation;
        var progress = new Progress<UsbWriteProgress>(value =>
        {
            WriteProgressBar.Value = value.Percentage;
            StatusText.Text = $"در حال نوشتن روی فلش... {value.Percentage:0}%";
        });

        try
        {
            StatusText.Text = "در حال حذف پارتیشن‌های فلش...";
            await _diskPartService.PrepareDeviceAsync(device.PhysicalDriveNumber, cancellation.Token);
            StatusText.Text = "در حال نوشتن تصویر روی فلش...";
            await _writer.WriteAsync(image, device, progress, cancellation.Token);
            WriteProgressBar.Value = 100;
            StatusText.Text = "نوشتن با موفقیت انجام شد. فلش را با Safely Remove ایمن خارج کنید.";
        }
        catch (OperationCanceledException)
        {
            StatusText.Text = "عملیات لغو شد. ممکن است فلش قابل بوت نباشد.";
        }
        catch (UnauthorizedAccessException)
        {
            StatusText.Text = "دسترسی به دیسک فیزیکی ممکن نشد.";
            MessageBox.Show(this, "اپ باید با دسترسی Administrator اجرا شود و فلش در استفاده نباشد.",
                "خطای دسترسی", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        catch (Exception ex)
        {
            StatusText.Text = "نوشتن روی فلش انجام نشد.";
            MessageBox.Show(this, ex.Message, "خطا در نوشتن فلش", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            cancellation.Dispose();
            _writeCancellation = null;
            SetBusy(false);
        }
    }

    private void SetBusy(bool busy)
    {
        _isBusy = busy;
        AddIsoButton.IsEnabled = !busy;
        RemoveIsoButton.IsEnabled = !busy;
        BootFlashButton.IsEnabled = !busy;
        TransferSelectedButton.IsEnabled = !busy;
        RefreshDevicesButton.IsEnabled = !busy;
        DevicesComboBox.IsEnabled = !busy;
        IsoDataGrid.IsEnabled = !busy;
        CancelWriteButton.IsEnabled = busy;
    }

    private static bool IsAdministrator()
    {
        using var identity = WindowsIdentity.GetCurrent();
        return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
    }

    private void ShowError(Exception ex)
    {
        StatusText.Text = "خطایی رخ داد.";
        MessageBox.Show(this, ex.Message, "خطا", MessageBoxButton.OK, MessageBoxImage.Error);
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (_isBusy)
        {
            _writeCancellation?.Cancel();
            e.Cancel = true;
            StatusText.Text = "ابتدا عملیات نوشتن را لغو کنید و پس از اتمام، پنجره را ببندید.";
            return;
        }

        base.OnClosing(e);
    }
}
