# Second Taskbar Clock · ساعت دوم

**English** · [فارسی](#فارسی)

A second clock, in any time zone, on the taskbar of your second monitor (Windows 11).
Shows the time and date of a city you choose (with a Persian/Jalali or Gregorian date) right next to,
or exactly on top of, the Windows clock. Your Windows time zone and settings are never touched.

![Screenshot](docs/screenshot.png)

Free and open source (MIT). Contributions are welcome.

## Features

- **Any time zone**: every zone Windows knows (Tehran, New York, Tokyo, …), with real daylight-saving rules and no fixed offsets.
- **Calendar**: Persian/Jalali (`یکشنبه ۱۵ آذر ۱۴۰۵`) or Gregorian (`Sunday 6 December 2026`). The Jalali conversion is exact and tested day by day for 1900–2100.
- **Persian or Latin digits**, optional seconds, adjustable text size and colour (automatic colour follows the taskbar theme).
- **Placement**: *beside* the Windows clock, or *exactly over* it, which hides it behind a background that matches the taskbar colour.
- **Background**: fully transparent, or the taskbar's own colour sampled live from the screen, so it blends in with the light or dark theme and the acrylic tint.
- **Multi-monitor aware**: pick the target monitor. The clock follows changes in resolution, DPI scaling (Per-Monitor-V2), monitor layout, plugging and unplugging, taskbar auto-hide and Explorer restarts. It hides itself during full-screen apps.
- **Unobtrusive**: no border, no shadow, click-through (clicks still open the Windows calendar), never steals focus, not in Alt+Tab.
- Tiny (~50 KB). No installer and no runtime to install: it uses .NET Framework 4.8, which ships with Windows 10/11.

## Install

1. Download `SecondTaskbarClock.exe` from [Releases](../../releases) and put it in a permanent folder (e.g. `%LOCALAPPDATA%\SecondTaskbarClock`).
2. Run it. A blue clock icon appears in the notification area.
   - **Left-click** opens Settings. **Right-click** opens a menu with *Settings*, *Reposition* and *Exit*.
3. In Settings, choose the time zone, calendar, monitor and placement, then tick **Start with Windows** if you want it to run at sign-in.

Settings and log: `%APPDATA%\SecondTaskbarClock\`.
Uninstall: untick *Start with Windows*, exit, and delete the exe and that folder.

> On a secondary monitor the taskbar must be enabled:
> *Settings → Personalization → Taskbar → Taskbar behaviors → Show my taskbar on all displays*.

## Build from source

```powershell
.\build.ps1 -Test
```

The build uses the C# compiler that ships with Windows (`%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe`), so no SDK or download is needed.
The output is `bin\SecondTaskbarClock.exe`. `-Test` also builds and runs the calendar and time-zone tests.
The code is written for C# 5, the version that compiler supports.

## How it works

| File | Responsibility |
|---|---|
| `src/Core/Jalali.cs` | Gregorian → Jalali conversion (jalaali-js / Borkowski break table), Persian names and digits |
| `src/Core/ZoneClock.cs` | Current time in the chosen Windows time zone, plus the two display lines |
| `src/Core/Settings.cs` | Settings file, automatic text colour from the taskbar theme, start-with-Windows, log |
| `src/Platform/Monitors.cs` | Monitor enumeration (primary/secondary, per-monitor DPI) |
| `src/Platform/Taskbar.cs` | Finds the taskbar on the target monitor (`Shell_SecondaryTrayWnd`). UI Automation, on a background thread, locates the Windows clock button, because the Windows 11 taskbar is XAML and its buttons are not windows |
| `src/UI/ClockOverlay.cs` | Layered window with per-pixel alpha (`UpdateLayeredWindow`), taskbar-colour sampling, z-order |
| `src/UI/ClockController.cs` | A 200 ms loop that chooses the monitor and taskbar, sets visibility, computes the position and draws |
| `src/UI/SettingsForm.cs` | Settings window (Persian, right-to-left) with live preview |

## Contributing

Bug reports, ideas and pull requests are welcome. See [CONTRIBUTING.md](CONTRIBUTING.md).
Good first contributions:

- an English (or other language) settings UI
- more calendars (Hijri, …)
- a vertical taskbar (via third-party tools)
- several clocks at once

## License

[MIT](LICENSE). Free for everyone to use, change and share.

---

<div dir="rtl">

## فارسی

**ساعت دوم** ساعتی است با منطقه‌ی زمانی دلخواه، روی Taskbar مانیتور دوم در ویندوز ۱۱.
ساعت و تاریخ شهر انتخابی را، با تاریخ شمسی یا میلادی، کنار ساعت ویندوز یا دقیقاً روی آن نشان می‌دهد.
به Time Zone و تنظیمات ویندوز دست نمی‌زند.

رایگان و متن‌باز (MIT) است و همه می‌توانند در آن مشارکت کنند.

### امکانات

- **هر منطقه‌ی زمانی**: همه‌ی Time Zoneهای ویندوز (تهران، نیویورک، توکیو و …)، با قوانین واقعی ساعت تابستانی و بدون اختلاف ثابت.
- **تقویم**: شمسی (`یکشنبه ۱۵ آذر ۱۴۰۵`) یا میلادی (`Sunday 6 December 2026`). تبدیل شمسی دقیق است و برای سال‌های ۱۹۰۰ تا ۲۱۰۰ روز به روز تست شده است.
- **ارقام فارسی یا انگلیسی**، نمایش اختیاری ثانیه، و اندازه و رنگ متن قابل تنظیم. رنگ خودکار با تم Taskbar هماهنگ می‌شود.
- **محل نمایش**: *کنار* ساعت ویندوز، یا *دقیقاً روی* آن با پس‌زمینه‌ی همرنگ Taskbar، به‌طوری که ساعت ویندوز کاملاً پوشیده شود.
- **پس‌زمینه**: کاملاً شفاف، یا همرنگ Taskbar. این رنگ مستقیماً از خود Taskbar برداشته و هر ثانیه به‌روز می‌شود.
- **پشتیبانی کامل از چند مانیتور**: انتخاب مانیتور مقصد، و تطبیق خودکار با تغییر رزولوشن، DPI، چیدمان، اتصال و قطع مانیتور، Auto-hide و ری‌استارت Explorer. هنگام اجرای برنامه‌ی تمام‌صفحه پنهان می‌شود.
- **بی‌مزاحمت**: بدون کادر و سایه و بدون گرفتن فوکوس. کلیک از آن عبور می‌کند و تقویم ویندوز همچنان باز می‌شود.
- حجم حدود ۵۰ کیلوبایت. به نصب‌کننده یا نصب runtime نیازی ندارد و فقط از .NET Framework 4.8 استفاده می‌کند که در ویندوز ۱۰ و ۱۱ از قبل هست.

### نصب

1. فایل `SecondTaskbarClock.exe` را از بخش [Releases](../../releases) دانلود کنید و در یک پوشه‌ی دائمی بگذارید، مثلاً `%LOCALAPPDATA%\SecondTaskbarClock`.
2. اجرایش کنید. آیکون آبی ساعت در Notification Area ظاهر می‌شود. با کلیک چپ تنظیمات باز می‌شود و منوی کلیک راست شامل «تنظیمات»، «جای‌گذاری مجدد» و «خروج» است.
3. در تنظیمات، منطقه‌ی زمانی، تقویم، مانیتور و محل نمایش را انتخاب کنید. اگر می‌خواهید برنامه با ویندوز اجرا شود، تیک «اجرا هنگام ورود به ویندوز» را بزنید.

محل تنظیمات و لاگ: `%APPDATA%\SecondTaskbarClock\`

> برای مانیتور دوم، Taskbar باید روی همه‌ی نمایشگرها روشن باشد:
> *Settings → Personalization → Taskbar → Taskbar behaviors → Show my taskbar on all displays*

### ساخت از سورس

```powershell
.\build.ps1 -Test
```

از کامپایلر C# داخلی ویندوز استفاده می‌کند و به SDK یا دانلود نیازی ندارد.

### مشارکت

گزارش باگ، پیشنهاد و Pull Request را با کمال میل می‌پذیریم. راهنما در [CONTRIBUTING.md](CONTRIBUTING.md) است.

### مجوز

[MIT](LICENSE). استفاده، تغییر و انتشار آن برای همه آزاد و رایگان است.

</div>
