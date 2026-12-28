# Ron'nRun — پچ نهایی هماهنگ با Commit فعلی

این پچ از روی فایل `Ron-nRun-current.diff` و بسته `Ron-nRun-current-state.zip` ارسالی کاربر ساخته شده و برای اعمال روی یک درخت تمیز از Commit زیر طراحی شده است:

`7100c1ad36153fbc4cdb655e38e4f55475cfd66f`

## نکته مهم

پچ، تغییرات فعلی کاربر نسبت به Commit بالا را نیز در خود دارد و سپس تغییرات popup atlas را روی آن ادغام می‌کند. بنابراین آن را روی working tree فعلی که ۹ فایل تغییرکرده دارد اجرا نکنید؛ ابتدا یک worktree تمیز بسازید.

## روش پیشنهادی — بدون از دست دادن تغییرات فعلی

از PowerShell در ریشه پروژه فعلی اجرا کنید:

```powershell
git worktree add -b complete-v3 ..\Ron-nRun-complete 7100c1ad36153fbc4cdb655e38e4f55475cfd66f
```

فایل `Ron-nRun-Complete-FINAL.patch` را در پوشه جدید `Ron-nRun-complete` کپی کنید، سپس:

```powershell
cd ..\Ron-nRun-complete
git apply --check Ron-nRun-Complete-FINAL.patch
```

اگر check بدون خطا تمام شد:

```powershell
git apply Ron-nRun-Complete-FINAL.patch
git status --short
```

سپس پروژه جدید را در Unity باز کنید و اجازه دهید Assets مجدداً Import شوند.

## اگر git worktree در دسترس نبود

از پوشه پروژه فعلی یک clone محلی از commit بسازید، یا یک کپی کامل از پروژه تهیه کنید و روی کپی تمیز پچ را اعمال کنید. تغییرات فعلی را حذف یا reset نکنید.

## اعتبارسنجی

پچ روی یک درخت پایه بازسازی‌شده از diff و فایل‌های ارسالی ساخته شد. `git apply --check` و سپس `git apply` روی همان درخت بازسازی‌شده موفق بودند. به دلیل نبود دسترسی شبکه در محیط ساخت، کلون واقعی commit از GitHub در این محیط انجام نشد. کامپایل Unity و Play Mode نیز باید روی سیستم شما انجام شود.
