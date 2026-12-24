# Windows USB Manager

اپ دسکتاپ واقعی ویندوز با رابط فارسی و راست‌چین برای مدیریت فایل‌های ISO ویندوز و ساخت فلش بوتیبل.

## قابلیت‌ها

- رابط دسکتاپ WPF کاملاً آفلاین و راست‌چین
- افزودن چند فایل ISO یا پوشه استخراج‌شده ویندوز به کتابخانه و نمایش نام، حجم، مسیر و تاریخ
- ذخیره کتابخانه در `AppData/WindowsUsbManager/iso-library.json` و حفظ منبع اصلی بدون تغییر
- شناسایی فلش‌های USB با WMI و نمایش مدل، شماره دیسک و ظرفیت
- حذف دیسک سیستمی از فهرست و جلوگیری از انتخاب مبدا و مقصد یکسان
- بررسی ISO و ظرفیت قبل از هر عملیات مخرب
- پارتیشن‌بندی و فرمت هوشمند با `diskpart`
- کپی بهینه فایل‌های ویندوز با بافر بزرگ، گزارش پیشرفت کم‌هزینه و امکان لغو
- بررسی صحت حجم فایل‌ها بعد از کپی
- تم تیره حرفه‌ای با accent لیزری و نمایش جزئیات فلش انتخاب‌شده
- پشتیبانی از ISO، ZIP و RAR در دکمه **ویندوز کردن**؛ برای RAR به WinRAR یا unrar نصب‌شده نیاز است
- استخراج آرشیو در پوشه موقت، بررسی محتوای ویندوز و سپس کپی روی فلش
- آماده‌سازی بوت UEFI و Legacy با فایل‌های بوت ISO و `bootsect`
- تقسیم `install.wim` بزرگ با `Dism` برای سازگاری با FAT32
- استفاده از NTFS و پارتیشن EFI برای ISOهای با `install.esd` بزرگ
- استفاده از فضای باقی‌مانده فلش به‌عنوان پارتیشن DATA یا پارتیشن اصلی NTFS
- تأیید نهایی قبل از فرمت و بررسی دوباره دیسک قبل از عملیات

## نیازمندی‌ها

- ویندوز 10 یا 11
- دسترسی Administrator برای مدیریت دیسک
- برای build از منبع: .NET 8 SDK
- نسخه self-contained منتشرشده به نصب .NET نیاز ندارد

## نسخه اجرایی ویندوز

Workflow موجود در `.github/workflows/build-windows.yml` روی `windows-latest` اپ را به‌صورت self-contained و تک‌فایل برای `win-x64` build می‌کند. artifact با نام `WindowsUsbManager-win-x64` شامل `WindowsUsbManager.exe` و README است. پس از اتمام موفقیت‌آمیز Actions، artifact را دانلود کنید و exe را با دسترسی Administrator اجرا کنید.

## build از منبع

```powershell
dotnet restore WindowsBootableUsb.sln
dotnet build WindowsBootableUsb.sln --configuration Release
dotnet run --project src/WindowsBootableUsb.App/WindowsBootableUsb.App.csproj
```

برای ساخت تک‌فایل self-contained:

```powershell
dotnet publish src/WindowsBootableUsb.App/WindowsBootableUsb.App.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -o artifacts/publish
```

## تست

```powershell
dotnet test WindowsBootableUsb.sln --configuration Release
```

## استفاده

1. با **افزودن چند ISO** فایل‌های `.iso` را اضافه کنید، یا با **افزودن پوشه ویندوز** پوشه‌ای را انتخاب کنید که `bootmgr` و پوشه `sources` داخل آن باشد.
2. فلش را متصل کنید و **به‌روزرسانی فهرست فلش‌ها** را بزنید.
3. فلش مقصد و ویندوز موردنظر را انتخاب کنید.
4. **ویندوز کردن** را برای انتخاب ISO، ZIP یا RAR جدید بزنید، یا **انتقال ویندوز به فلش** را برای ویندوز انتخاب‌شده در کتابخانه استفاده کنید. آرشیو ابتدا در پوشه موقت استخراج و بررسی می‌شود و سپس روی فلش کپی می‌شود.
5. طرح پارتیشن‌بندی و فرمت را در پنجره تأیید بررسی کنید.
6. پس از تأیید، منتظر پایان عملیات بمانید. در صورت نیاز می‌توانید عملیات را لغو کنید.
7. فلش را با **Safely Remove** ایمن خارج کنید، سیستم را restart کنید و فلش را از منوی Boot انتخاب کنید.

## هشدار جدی

قبل از فرمت، پارتیشن‌ها و اطلاعات در دسترس فلش پاک می‌شوند. همیشه شماره دیسک، مدل و ظرفیت فلش را در پنجره تأیید بررسی کنید. اپ تنها دیسک‌های USB را فهرست می‌کند و دیسک سیستمی را حذف می‌کند، اما مسئولیت بررسی نهایی با کاربر است. منبع ISO یا پوشه ویندوز نباید روی همان فلش مقصد قرار داشته باشد. نتیجه نهایی به سازگاری ISO، فلش و BIOS/UEFI بستگی دارد و باید روی ویندوز و با فلش واقعی آزمایش شود.
