# Contributing · مشارکت

**English** · [فارسی](#فارسی)

Thanks for helping. Everyone is welcome.

1. **Issues**: describe what you did, what you expected and what happened. Include your Windows version, monitor layout and scaling (e.g. "2 × 1920×1080, 100 % / 150 %"), and the last lines of `%APPDATA%\SecondTaskbarClock\log.txt`.
2. **Pull requests**:
   - Keep one topic per PR, and make the change small enough to review.
   - Run `.\build.ps1 -Test` before you push. CI runs the same command.
   - The project builds with the C# compiler that ships with Windows, which only understands **C# 5**. That means no `$"…"` string interpolation, no `?.`, no `=>` members, no `nameof`, no `out var`, no tuples.
   - Never change Windows settings from the app. The app only reads them.
   - Add or extend tests in `tests/CoreTests.cs` for calendar or time logic.
3. Be kind and constructive in all discussions.

By contributing, you agree that your contribution is licensed under the MIT License of this project.

---

<div dir="rtl">

## فارسی

از همراهی شما ممنونیم. همه خوش آمده‌اند.

1. **Issue**: بنویسید چه کاری کردید، چه انتظاری داشتید و چه اتفاقی افتاد. نسخه‌ی ویندوز، چیدمان و مقیاس مانیتورها، و چند خط آخر فایل `%APPDATA%\SecondTaskbarClock\log.txt` را هم بفرستید.
2. **Pull Request**:
   - هر PR فقط یک موضوع داشته باشد و آن‌قدر کوچک باشد که بشود بررسی‌اش کرد.
   - پیش از push، دستور `.\build.ps1 -Test` را اجرا کنید. CI هم همین دستور را اجرا می‌کند.
   - کد باید با **C# 5** سازگار باشد، چون کامپایلر داخلی ویندوز فقط همین نسخه را می‌شناسد.
   - برنامه هرگز نباید تنظیمات ویندوز را تغییر دهد و فقط آن‌ها را می‌خواند.
   - برای منطق تقویم و زمان، در `tests/CoreTests.cs` تست اضافه کنید.
3. در گفتگوها محترم و سازنده باشید.

با ارسال مشارکت، می‌پذیرید که مشارکت شما تحت مجوز MIT همین پروژه منتشر شود.

</div>
