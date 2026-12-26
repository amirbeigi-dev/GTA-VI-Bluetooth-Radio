# VODKA · Bluetooth Radio Manager

This Windows helper targets VODKA with GTA VI 1.0.2.1 and includes Bluetooth Radio 0.1.0-alpha.2. Manager version 0.1.0-alpha.2 fixes launch on downloaded ZIPs. Game compatibility is experimental. Keep the game offline for testing.

**Upgrading from Manager alpha.1** — Extract `Launcher-Fix-0.1.0-alpha.2.zip` and replace only `Radio-Manager.cmd` beside the existing `Manager.ps1`. The PowerShell script and radio package are unchanged. No prior install or backup is needed to apply the fix.

**First launch** — The script is unsigned. If Windows marks it as downloaded, the launcher first checks its SHA-256 and asks whether to remove that mark for this one file. Only enter Y if you trust the release and recognize the displayed path. N cancels. The check detects a mismatched script, and is not a digital signature for the launcher. No folder-wide unblock or persistent execution policy change is used. A managed computer may require signed scripts. Follow the administrator's policy in that case.

1. Extract the outer ZIP to its own writable directory outside VODKA. Leave the inner ZIP intact. Exit the game and launcher. Open **Radio-Manager.cmd** and select the actual **vodka.exe** file. This only checks files until you choose an operation.
2. Optional **1** copies a save folder you select to a new local directory. Verify the actual location in the launcher first. No automatic save detection, cloud sync or save restore. For manual recovery, exit the game, preserve newer saves elsewhere and copy your chosen snapshot back to the correct save location.
3. **2** checks the runner and asks you to type **INSTALL**. Existing Custom Radio files are copied, verified with SHA-256 and moved aside before the new radio is placed. The original radio's music library may be large. Allow sufficient free disk space. A clean setup may need internet access for the official VISE archive.
4. Run **Start-Radio.cmd** in the extracted folder. Select the phone, play music, press Enter when audible, wait for Live and start VODKA. Test the Bluetooth station. Press Q to end capture.
5. With the game, receiver and launcher closed, run the manager again. **3** toggles the radio by renaming its plugin. **4** with **RESTORE** reinstates the previous radio files, including any previous radio plugin. Keep the same runner folder and avoid mixing manual changes with the manager. **5** opens your backups.

## Recovery boundaries

The manager never writes to the game executable, runner executable, saves or launcher profiles. It targets only the radio files under plugins, its own .bt-radio history and, if absent and approved, five VISE files. It does not make a whole-device backup. Game and mod runtime writes are separate. Keep an independent copy of saves before testing. The Native mods switch is separate from VISE.

On a clean installation the manager downloads [VISE 0.9.10](https://github.com/letilav0/VISE/releases/tag/v0.9.10) and checks the pinned archive SHA-256 before extracting. It stages only xinput1_4.dll, vise_core.dll, vise.ini and both profiles for 1.0.2.1. It never runs the downloaded installer. No menu, extra keyboard plugin or trainer is installed. Existing VISE is kept. File presence alone cannot prove a compatible loader. A conflicting or partial installation stops setup.

Keep both **%LOCALAPPDATA%\GTAVIBluetoothRadio** and **.bt-radio** beside vodka.exe. Local backups may contain private settings, music and save data. Never upload these directories. Originals are held in .bt-radio under the receipt ID in old, and restored from there after verification against Backups. Newly created radio files are preserved in after on restore. The manager leaves runtime logs, caches, backups and empty directories. It keeps the added VISE files if another enabled plugin or an external loader toggle is detected. If installation was interrupted, close VODKA and try **4**. On an integrity or conflict error, preserve both copies and inspect the reported paths before continuing. No files are force-deleted.

## راهنمای کوتاه

اگر نسخهٔ قبلی را داری، از بستهٔ Launcher-Fix فقط Radio-Manager.cmd را کنار Manager.ps1 جایگزین کن. موقع اجرا اگر فایل مطابق نسخهٔ منتشرشده بود و منبع آن را می‌شناسی، با Y فقط علامت دانلود از اینترنت را از روی همان اسکریپت بردار. با N می‌توانی لغو کنی.

فایل اصلی را بیرون از پوشهٔ بازی استخراج کن. فایل ZIP داخلش را دست‌نخورده بگذار. بازی و لانچر را ببند و Radio-Manager.cmd را باز کن. فایل vodka.exe را انتخاب کن. گزینهٔ ۱ برای کپی جداگانهٔ پوشهٔ سیو، ۲ برای نصب همراه با بکاپ، ۳ برای روشن و خاموش کردن رادیو، ۴ برای برگرداندن فایل‌های قبلی و ۵ برای دیدن بکاپ‌هاست. برای نصب INSTALL و برای بازگردانی RESTORE بنویس. بکاپ سیو را باید جداگانه با گزینهٔ ۱ بگیری. پوشه‌های بکاپ را پاک نکن. اگر خطا دیدی فایل‌ها را دستی جایگزین نکن.
