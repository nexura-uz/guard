using System;
using System.Collections.Generic;
using System.Globalization;

namespace NexuraGuard
{
    /// <summary>UI text in English (fallback), Uzbek (Latin) and Russian.</summary>
    public static class Strings
    {
        public const int En = 0, Uz = 1, Ru = 2;

        /// <summary>The app starts in Uzbek whatever the Windows language is; the user can switch in the window.</summary>
        public static int Lang = Uz;

        static readonly Dictionary<string, string[]> T_ = new Dictionary<string, string[]>();

        public static string T(string key)
        {
            string[] v;
            if (!T_.TryGetValue(key, out v)) return key;
            string s = Lang < v.Length ? v[Lang] : null;
            return string.IsNullOrEmpty(s) ? v[En] : s;
        }

        public static string F(string key, params object[] args)
        {
            try { return string.Format(T(key), args); } catch (FormatException) { return T(key); }
        }

        public static string Reason(Finding f)
        {
            object[] a = f.ReasonArgs == null ? new object[0] : Array.ConvertAll(f.ReasonArgs, x => (object)x);
            return F(f.ReasonKey, a);
        }

        static void A(string key, string en, string uz, string ru)
        {
            T_[key] = new[] { en, uz, ru };
        }

        static Strings()
        {
            // ----- window -----
            A("app_sub", "Shortcut (.lnk) virus cleaner", "Yorliq (.lnk) virusini tozalash", "Очистка от вируса ярлыков (.lnk)");
            A("btn_scan", "Scan", "Tekshirish", "Проверить");
            A("btn_clean", "Clean", "Tozalash", "Очистить");
            A("btn_restore", "Restore", "Tiklash", "Восстановить");
            A("btn_open", "Open folder", "Papkani ochish", "Открыть папку");
            A("col_item", "Item", "Element", "Объект");
            A("col_reason", "Reason", "Sabab", "Причина");
            A("col_conf", "Confidence", "Ishonch", "Уверенность");
            A("conf_high", "High", "Yuqori", "Высокая");
            A("conf_low", "Low", "Past", "Низкая");
            A("cat_process", "Processes", "Jarayonlar", "Процессы");
            A("cat_startup", "Startup / registry", "Ishga tushirish / reyestr", "Автозагрузка / реестр");
            A("cat_task", "Scheduled tasks", "Rejalashtirilgan vazifalar", "Планировщик заданий");
            A("cat_pcfile", "Files on PC", "Kompyuterdagi fayllar", "Файлы на компьютере");
            A("cat_usb", "USB drive", "USB disk", "USB-диск");
            A("set_title", "Settings", "Sozlamalar", "Настройки");
            A("set_theme", "Theme", "Mavzu", "Тема");
            A("theme_light", "Light", "Yorug'", "Светлая");
            A("theme_dark", "Dark", "Tungi", "Тёмная");
            A("set_lang", "Language", "Til", "Язык");
            A("set_showlog", "Show the log panel", "Jurnal panelini ko'rsatish", "Показывать панель журнала");
            A("set_autoscan", "Scan automatically when the app starts",
                "Dastur ochilganda avtomatik tekshirish",
                "Проверять автоматически при запуске");
            A("set_about", "Nexura Guard {0} - free tool from Nexura",
                "Nexura Guard {0} - Nexura'ning bepul dasturi",
                "Nexura Guard {0} - бесплатная программа от Nexura");
            A("set_shortcut", "Create desktop shortcut", "Ish stoliga yorliq chiqarish", "Создать ярлык на рабочем столе");
            A("shortcut_done", "Shortcut created:\n{0}", "Yorliq yaratildi:\n{0}", "Ярлык создан:\n{0}");
            A("shortcut_fail", "Could not create the shortcut.", "Yorliqni yaratib bo'lmadi.", "Не удалось создать ярлык.");
            A("btn_close", "Close", "Yopish", "Закрыть");
            A("tip_settings", "Settings", "Sozlamalar", "Настройки");
            A("empty_ready_t", "Ready to scan", "Tekshirishga tayyor", "Готово к проверке");
            A("empty_ready_h", "Press \"Scan\". Scanning never deletes anything.",
                "\"Tekshirish\" tugmasini bosing. Tekshiruv hech narsani o'chirmaydi.",
                "Нажмите «Проверить». Проверка ничего не удаляет.");
            A("empty_scanning_t", "Scanning...", "Tekshirilmoqda...", "Идёт проверка...");
            A("empty_none_t", "All clean", "Hammasi toza", "Всё чисто");
            A("lbl_scope", "What to scan:", "Nimani tekshirish:", "Что проверять:");
            A("sc_pc", "Computer", "Kompyuter", "Компьютер");
            A("sc_usb", "Flash drive", "Fleshka", "Флешка");
            A("sc_both", "Both", "Ikkalasi", "Оба");
            A("usb_none", "No flash drive plugged in", "Fleshka ulanmagan", "Флешка не подключена");
            A("usb_found", "Found:", "Topildi:", "Найдено:");
            A("scan_usb", "Scanning flash drives...", "Fleshkalar tekshirilmoqda...", "Проверка флешек...");
            A("scope_all", "PC + all USB drives", "Kompyuter + barcha fleshkalar", "Компьютер + все флешки");
            A("scope_pc", "PC only", "Faqat kompyuter", "Только компьютер");
            A("scope_drive", "Only drive {0} ({1})", "Faqat {0} disk ({1})", "Только диск {0} ({1})");
            A("scope_usb", "USB flash drive", "fleshka", "флешка");
            A("scope_disk", "external or hard disk", "tashqi yoki qattiq disk", "внешний или жёсткий диск");

            // ----- status and dialogs -----
            A("status_ready", "Ready. Press \"Scan\".", "Tayyor. \"Tekshirish\" tugmasini bosing.", "Готово. Нажмите «Проверить».");
            A("scan_pc", "Scanning PC...", "Kompyuter tekshirilmoqda...", "Проверка компьютера...");
            A("scan_drive", "Scanning drive {0}...", "{0} disk tekshirilmoqda...", "Проверка диска {0}...");
            A("status_found", "Found {0} item(s). Review the list, then press Clean.",
                "{0} ta element topildi. Ro'yxatni ko'rib chiqing va \"Tozalash\" ni bosing.",
                "Найдено элементов: {0}. Проверьте список и нажмите «Очистить».");
            A("status_none", "Nothing found. The PC and USB drives look clean.",
                "Hech narsa topilmadi. Kompyuter va fleshkalar toza.",
                "Ничего не найдено. Компьютер и флешки чистые.");
            A("status_cleaning", "Cleaning...", "Tozalanmoqda...", "Очистка...");
            A("confirm_title", "Confirm", "Tasdiqlash", "Подтверждение");
            A("confirm_clean",
                "{0} item(s) will be removed (moved to quarantine). Your files will be unhidden and moved back. Continue?",
                "{0} ta element olib tashlanadi (karantinga ko'chiriladi). Fayllaringiz yashirinlikdan chiqarilib, joyiga qaytariladi. Davom etasizmi?",
                "Будет удалено элементов: {0} (перемещены в карантин). Ваши файлы будут показаны и возвращены на место. Продолжить?");
            A("nothing_checked", "Nothing is checked.", "Hech narsa belgilanmagan.", "Ничего не выбрано.");
            A("summary",
                "Done.\nRemoved: {0}\nFiles recovered: {1}\nErrors: {2}\nBackup and log: {3}",
                "Tayyor.\nOlib tashlandi: {0}\nTiklangan fayllar: {1}\nXatolar: {2}\nZaxira va jurnal: {3}",
                "Готово.\nУдалено: {0}\nВосстановлено файлов: {1}\nОшибок: {2}\nКопия и журнал: {3}");
            A("restore_none", "Nothing to restore.", "Tiklash uchun hech narsa yo'q.", "Нечего восстанавливать.");
            A("restore_confirm", "Undo the last clean ({0})?", "Oxirgi tozalash bekor qilinsinmi ({0})?", "Отменить последнюю очистку ({0})?");
            A("restore_done", "Restored: {0}, errors: {1}.", "Tiklandi: {0}, xatolar: {1}.", "Восстановлено: {0}, ошибок: {1}.");
            A("need_admin", "Run as administrator for a full scan.",
                "To'liq tekshirish uchun administrator sifatida ishga tushiring.",
                "Для полной проверки запустите от имени администратора.");

            // ----- reasons -----
            A("r_scripthost", "Runs a Windows script host (wscript / cscript / mshta)",
                "Skript xostini (wscript / cscript / mshta) ishga tushiradi",
                "Запускает скрипт-хост (wscript / cscript / mshta)");
            A("r_scriptfile", "Launches a script file (.vbs / .vbe / .jse / .wsf)",
                "Skript faylni (.vbs / .vbe / .jse / .wsf) ishga tushiradi",
                "Запускает файл скрипта (.vbs / .vbe / .jse / .wsf)");
            A("r_psenc", "PowerShell with an encoded command", "Shifrlangan buyruqli PowerShell", "PowerShell с закодированной командой");
            A("r_jsfile", "Launches or is a .js file", ".js faylni ishga tushiradi yoki o'zi .js fayl", "Запускает .js файл или сам является им");
            A("r_userroot", "Program placed directly in a user-writable folder",
                "Foydalanuvchi papkasining o'zida turgan dastur",
                "Программа лежит прямо в пользовательской папке");
            A("r_proc_script", "Script host is running a script from a user or removable folder: {0}",
                "Skript xosti foydalanuvchi yoki USB papkasidagi skriptni ishlatmoqda: {0}",
                "Скрипт-хост запускает скрипт из пользовательской или съёмной папки: {0}");
            A("r_pcscript", "Script file in a user folder", "Foydalanuvchi papkasidagi skript fayl", "Файл скрипта в пользовательской папке");
            A("r_pcexe", "Program placed directly in AppData / ProgramData",
                "AppData / ProgramData ichida to'g'ridan-to'g'ri turgan dastur",
                "Программа лежит прямо в AppData / ProgramData");
            A("r_startup_script", "Script in the Startup folder", "Startup papkasidagi skript", "Скрипт в папке автозагрузки");
            A("r_startup_lnk", "Startup shortcut launches: {0}", "Startup yorlig'i ishga tushiradi: {0}", "Ярлык автозагрузки запускает: {0}");
            A("r_usbscript", "Script file in the drive root", "Disk ildizidagi skript fayl", "Файл скрипта в корне диска");
            A("r_usbjs", ".js file in the drive root", "Disk ildizidagi .js fayl", ".js файл в корне диска");
            A("r_usbexe_hidden", "Hidden program in the drive root", "Disk ildizidagi yashirin dastur", "Скрытая программа в корне диска");
            A("r_autorun", "autorun.inf starts a program", "autorun.inf dasturni ishga tushiradi", "autorun.inf запускает программу");
            A("r_autorun_plain", "autorun.inf without a launch command", "Ishga tushirish buyrug'i yo'q autorun.inf", "autorun.inf без команды запуска");
            A("r_lnk_host", "Shortcut runs a program instead of opening a file: {0}",
                "Yorliq faylni ochish o'rniga dastur ishga tushiradi: {0}",
                "Ярлык запускает программу вместо открытия файла: {0}");
            A("r_lnk_script", "Shortcut runs a script on the drive: {0}", "Yorliq diskdagi skriptni ishga tushiradi: {0}", "Ярлык запускает скрипт с диска: {0}");
            A("r_lnk_exe", "Shortcut runs a program on the same drive: {0}",
                "Yorliq shu diskdagi dasturni ishga tushiradi: {0}",
                "Ярлык запускает программу с этого же диска: {0}");
            A("r_payload_ref", "Started by shortcut {0}", "{0} yorlig'i tomonidan ishga tushiriladi", "Запускается ярлыком {0}");
            A("r_restore",
                "Hidden files will be unhidden and moved back ({0} hidden folder(s), {1} hidden item(s) in the root)",
                "Yashirin fayllar ko'rsatiladi va joyiga qaytariladi (yashirin papkalar: {0}, ildizdagi yashirin elementlar: {1})",
                "Скрытые файлы будут показаны и возвращены на место (скрытых папок: {0}, скрытых элементов в корне: {1})");
            A("r_explorer", "Windows is set to hide hidden files; it will be set to show them",
                "Windows yashirin fayllarni ko'rsatmaydi; ko'rsatadigan qilib o'zgartiriladi",
                "Windows не показывает скрытые файлы; будет включён показ");
        }
    }
}
