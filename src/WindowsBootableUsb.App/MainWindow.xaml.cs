using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Security.Principal;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using WindowsBootableUsb.App.Models;
using WindowsBootableUsb.App.Services;
using WindowsBootableUsb.Core;

namespace WindowsBootableUsb.App;

public partial class MainWindow : Window
{
    private readonly IsoLibrary _library;
    private readonly WmiUsbDeviceService _deviceService;
    private readonly UsbManagerService _manager;
    private readonly ArchiveService _archiveService;
    private CancellationTokenSource? _operationCancellation;
    private bool _isBusy;

    public MainWindow()
    {
        InitializeComponent();
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        var libraryDirectory = Path.Combine(appData, "WindowsUsbManager");
        var libraryPath = Path.Combine(libraryDirectory, "iso-library.json");
        var previousLibraryPath = Path.Combine(appData, "WindowsBootableUsb", "iso-library.json");
        if (!File.Exists(libraryPath) && File.Exists(previousLibraryPath))
        {
            Directory.CreateDirectory(libraryDirectory);
            File.Copy(previousLibraryPath, libraryPath);
        }

        _library = new IsoLibrary(libraryPath);
        _deviceService = new WmiUsbDeviceService();
        _manager = new UsbManagerService();
        _archiveService = new ArchiveService();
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
        var filePaths = SelectIsoFiles(multiSelect: true);
        if (filePaths.Length > 0)
        {
            await AddManyToLibraryAsync(filePaths);
        }
    }

    private async void AddFolderButton_Click(object sender, RoutedEventArgs e)
    {
        var folderPath = SelectFolder();
        if (folderPath is not null)
        {
            StatusText.Text = "در حال بررسی پوشه و محاسبه حجم...";
            await AddToLibraryAsync(folderPath);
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
        var filePath = SelectBootableFile();
        if (filePath is null)
        {
            return;
        }

        var extension = Path.GetExtension(filePath);
        if (string.Equals(extension, ".iso", StringComparison.OrdinalIgnoreCase))
        {
            var image = await AddToLibraryAsync(filePath);
            if (image is not null)
            {
                await CreateBootableAsync(image);
            }

            return;
        }

        if (string.Equals(extension, ".zip", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(extension, ".rar", StringComparison.OrdinalIgnoreCase))
        {
            var tempFolder = Path.Combine(
                Path.GetTempPath(),
                "WindowsUsbManager",
                Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempFolder);
            var image = new IsoImage
            {
                Id = Guid.NewGuid(),
                Name = Path.GetFileNameWithoutExtension(filePath),
                FilePath = tempFolder,
                AddedAtUtc = DateTimeOffset.UtcNow,
                SourceType = IsoSourceType.WindowsFolder
            };
            try
            {
                await CreateBootableAsync(image, preparePlan: async (device, cancellationToken) =>
                {
                    StatusText.Text = "در حال استخراج آرشیو...";
                    await _archiveService.ExtractAsync(filePath, tempFolder, cancellationToken);
                    return await _manager.PrepareAsync(image, device, cancellationToken);
                });
            }
            finally
            {
                TryDeleteDirectory(tempFolder);
            }

            return;
        }

        ShowError(new NotSupportedException("فقط فایل‌های ISO، ZIP و RAR پشتیبانی می‌شوند."));
    }

    private async void TransferSelectedButton_Click(object sender, RoutedEventArgs e)
    {
        if (IsoDataGrid.SelectedItem is not IsoImageItem selected)
        {
            MessageBox.Show(this, "ابتدا ویندوزی را که می‌خواهید به فلش منتقل شود انتخاب کنید.",
                "انتخاب ویندوز", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        await CreateBootableAsync(selected.Image);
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
        _operationCancellation?.Cancel();
        StatusText.Text = "در حال لغو عملیات...";
    }

    private string? SelectFolder()
    {
        var dialog = new OpenFolderDialog
        {
            Title = "انتخاب پوشه ویندوز",
            Multiselect = false
        };
        return dialog.ShowDialog(this) == true ? dialog.FolderName : null;
    }

    private string? SelectBootableFile()
    {
        var dialog = new OpenFileDialog
        {
            Title = "انتخاب ویندوز یا آرشیو",
            Filter = "Windows sources (*.iso;*.zip;*.rar)|*.iso;*.zip;*.rar|All files (*.*)|*.*",
            CheckFileExists = true,
            Multiselect = false
        };
        return dialog.ShowDialog(this) == true ? dialog.FileName : null;
    }

    private string[] SelectIsoFiles(bool multiSelect)
    {
        var dialog = new OpenFileDialog
        {
            Title = "انتخاب فایل ISO ویندوز",
            Filter = "Windows ISO files (*.iso)|*.iso|All files (*.*)|*.*",
            CheckFileExists = true,
            Multiselect = multiSelect
        };
        return dialog.ShowDialog(this) == true ? dialog.FileNames : [];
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

    private async Task AddManyToLibraryAsync(IReadOnlyList<string> filePaths)
    {
        var added = 0;
        foreach (var filePath in filePaths)
        {
            try
            {
                await _library.AddAsync(filePath);
                added++;
            }
            catch (Exception ex)
            {
                ShowError(ex);
            }
        }

        await RefreshLibraryAsync();
        StatusText.Text = $"{added} فایل ISO به کتابخانه اضافه شد.";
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
        UpdateDeviceDetails();
        StatusText.Text = devices.Count == 0
            ? "هیچ فلش USB شناسایی نشد. فلش را متصل کنید و فهرست را به‌روزرسانی کنید."
            : "آماده";
    }

    private void DevicesComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        UpdateDeviceDetails();
    }

    private void UpdateDeviceDetails()
    {
        if (DevicesComboBox.SelectedItem is UsbDevice device)
        {
            var serial = string.IsNullOrWhiteSpace(device.SerialNumber) ? "نامشخص" : device.SerialNumber;
            DeviceDetailsText.Text = $"دیسک {device.PhysicalDriveNumber} • {device.SizeText} • سریال: {serial}";
        }
        else
        {
            DeviceDetailsText.Text = "فلشی انتخاب نشده است.";
        }
    }

    private async Task CreateBootableAsync(
        IsoImage image,
        Func<UsbDevice, CancellationToken, Task<BootableUsbPlan>>? preparePlan = null)
    {
        if (_isBusy)
        {
            return;
        }

        var sourceExists = image.SourceType == IsoSourceType.WindowsFolder
            ? Directory.Exists(image.FilePath)
            : File.Exists(image.FilePath);
        if (!sourceExists)
        {
            MessageBox.Show(this, "منبع انتخاب‌شده روی دیسک وجود ندارد.", "منبع پیدا نشد",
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
            MessageBox.Show(this, "فایل ISO روی همان فلشی قرار دارد که می‌خواهید بازنویسی شود.",
                "مبدا و مقصد یکسان", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (!IsAdministrator())
        {
            MessageBox.Show(this, "برای مدیریت دیسک، اپ را با دسترسی Administrator باز کنید.",
                "دسترسی Administrator", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        SetBusy(true);
        WriteProgressBar.Value = 0;
        var cancellation = new CancellationTokenSource();
        _operationCancellation = cancellation;
        var progress = new Progress<UsbOperationProgress>(value =>
        {
            WriteProgressBar.Value = value.Percentage;
            StatusText.Text = $"{GetStageText(value.Stage)}... {value.Percentage:0}%";
        });

        try
        {
            StatusText.Text = "در حال بررسی ISO و ظرفیت فلش...";
            var plan = preparePlan is null
                ? await _manager.PrepareAsync(image, device, cancellation.Token)
                : await preparePlan(device, cancellation.Token);
            var layoutText = plan.Layout == BootableUsbLayout.Fat32WithDataPartition
                ? "پارتیشن اصلی FAT32 و در صورت فضای کافی، پارتیشن DATA با NTFS"
                : "پارتیشن EFI با FAT32 و پارتیشن اصلی ویندوز با NTFS";
            var wimText = plan.RequiresWimSplit
                ? "\ninstall.wim به فایل‌های تقسیم‌شده SWM تبدیل می‌شود."
                : string.Empty;
            var confirmation = MessageBox.Show(this,
                $"فلش: {device.DisplayName}\nویندوز: {image.Name}\nطرح: {layoutText}\n" +
                $"فرمت اصلی: {plan.MainFileSystem}{wimText}\n\n" +
                "تمام پارتیشن‌ها و اطلاعات در دسترس فلش پاک می‌شوند. آیا ادامه می‌دهید؟",
                "تأیید ساخت فلش بوتیبل", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
            if (confirmation != MessageBoxResult.Yes)
            {
                StatusText.Text = "عملیات لغو شد.";
                return;
            }

            await _manager.ExecuteAsync(image, device, plan, progress, cancellation.Token);
            WriteProgressBar.Value = 100;
            StatusText.Text = "ساخت فلش بوتیبل با موفقیت انجام شد. فلش را با Safely Remove ایمن خارج کنید.";
        }
        catch (OperationCanceledException)
        {
            StatusText.Text = "عملیات لغو شد. ممکن است فلش قابل بوت نباشد.";
        }
        catch (UnauthorizedAccessException)
        {
            StatusText.Text = "دسترسی به دیسک ممکن نشد.";
            MessageBox.Show(this, "اپ باید با دسترسی Administrator اجرا شود و فلش در استفاده نباشد.",
                "خطای دسترسی", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        catch (Exception ex)
        {
            StatusText.Text = "عملیات ساخت فلش انجام نشد.";
            MessageBox.Show(this, ex.Message, "خطا در ساخت فلش", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            cancellation.Dispose();
            _operationCancellation = null;
            SetBusy(false);
        }
    }

    private static string GetStageText(UsbOperationStage stage)
    {
        return stage switch
        {
            UsbOperationStage.Inspecting => "در حال بررسی ISO",
            UsbOperationStage.Validating => "در حال بررسی دوباره فلش",
            UsbOperationStage.Formatting => "در حال پارتیشن‌بندی و فرمت",
            UsbOperationStage.CopyingFiles => "در حال کپی فایل‌های ویندوز",
            UsbOperationStage.SplittingWim => "در حال تقسیم install.wim",
            UsbOperationStage.ConfiguringBoot => "در حال آماده‌سازی بوت UEFI و Legacy",
            UsbOperationStage.Completed => "تکمیل شد",
            _ => "در حال پردازش"
        };
    }

    private void SetBusy(bool busy)
    {
        _isBusy = busy;
        AddIsoButton.IsEnabled = !busy;
        AddFolderButton.IsEnabled = !busy;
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

    private static void TryDeleteDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, true);
            }
        }
        catch
        {
        }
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
            _operationCancellation?.Cancel();
            e.Cancel = true;
            StatusText.Text = "ابتدا عملیات را لغو کنید و پس از اتمام، پنجره را ببندید.";
            return;
        }

        base.OnClosing(e);
    }
}
