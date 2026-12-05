# تصمیم‌ها — gozar | گذر

سند اصلی نیازمندی‌ها: `GOZAR-CLAUDE-CODE-MASTER-PROMPT.fa.md` (خارج از ریپو؛ مسیر مطلق در کد استفاده نمی‌شود).

## قطعی (از سند)
- برند: gozartahrim / gozar / گذر / «gozar | گذر»؛ سبز #00634B، زمینهٔ روشن #FAF8F0.
- پلتفرم: Android و Windows. زبان اصلی فارسی RTL؛ منابع متنی قابل‌ترجمه.
- دریافت اشتراک با لینک Subscription؛ بدون حساب کاربری/OTP/پرداخت در v1.
- لینک‌های تلگرام: @gozartahrim (کانال)، @mehrzero (ادمین)، @gozartahrimbot (خرید/پشتیبانی).
- سایفون فقط برای دریافت ساب ثبت‌شده و تلگرام؛ هرگز پراکسی/VPN عمومی.
- لوگوها بازطراحی نمی‌شوند.

## ثبت‌شده توسط Claude (بررسی محیط، ۲۰۲۶-۰۹-۲۴)
| مورد | مقدار |
|---|---|
| v2rayNG (مبنای اندروید) | commit `bd21bbc3f9ccad349e48bad580e4125ff36a1969` (2026-09-22)، نسخهٔ 2.3.9 / versionCode 749، AGP 9.4.1، Kotlin 2.4.20، compileSdk/targetSdk 37، minSdk 24، JVM 17، NDK CI: 29.0.14206865؛ هسته: `libv2ray.aar` از AndroidLibXrayLite + `hev-socks5-tunnel` (submodule) |
| v2rayN (مبنای ویندوز) | commit `e1cb99cd6ec1c134ea8260814d2a27e8b0ab862e` (2026-09-23)، نسخهٔ 7.25.2، .NET 10 (`net10.0-windows10.0.19041.0` برای WPF؛ Avalonia برای Desktop) |
| مجوز | هر دو GPL-3.0 |

## در انتظار تأیید مالک
به `OPEN-QUESTIONS.md` مراجعه شود.

## پاسخ‌های مالک — ۲۰۲۶-۰۹-۲۴
- سورس نباید منتشر شود (کد بسته). ⚠️ با فورک GPL سازگار نیست؛ مسیر مجوز در OPEN-QUESTIONS (L1) منتظر تصمیم است.
- دیسک: حدود ۴۰GB آزاد شد.
- دامنه لازم نیست.
- اندروید: APK مستقیم، Android 7+ (minSdk 24)، arm64-v8a + armeabi-v7a.
- ویندوز: Windows 10/11 x64؛ برای تست portable، بعد از تأیید installer.
- چند اشتراک پشتیبانی شود (اشتراک خود کسب‌وکار + لینک‌های دیگر). اتصال چند اشتراک اختیاری است.
- آیکون اصلی: نشانهٔ انگلیسی (پرنده).
- صفحهٔ شروع: موشن بسیار سبک فارسی/انگلیسی، ≤ ۳ ثانیه.
- اصل کلی: بهینه‌بودن (حجم، باتری، حافظه، شبکه).
- سایفون: فهرست سرورها مداوم از منبع اصلی سایفون به‌روز شود. هدف: کاربری که وصل نمی‌شود، از مسیر سایفون در تلگرام به پشتیبان پیام بدهد.
- لینک تست دریافت شد (محرمانه؛ در ریپو ثبت نمی‌شود). دریافت آزمایشی ۲۰۲۶-۰۹-۲۴: HTTP 200، text/plain، Base64، ۵ کانفیگ VLESS/WS/TLS، هدرهای userinfo/title/interval موجود.

## پاسخ‌های مالک — دور دوم
- **L1 حل شد:** توزیع GPL پذیرفته شد؛ سورس به هر مشتری که بخواهد داده می‌شود. مسیر: فورک v2rayNG (اندروید) و v2rayN (ویندوز).
- ویندوز: TUN و System Proxy هر دو موجود؛ پیش‌فرض همان حالتی است که کاربر انتخاب کرده و ذخیره می‌شود (در اولین اجرا از کاربر پرسیده می‌شود).
- تلگرام از مسیر کمکی: خود اپ تلگرامِ نصب‌شده روی دستگاه باید از مسیر کمکی کار کند تا کاربر به پشتیبان پیام بدهد.

## مسیر کمکی — دور سوم
- همکاری با Psiphon Inc. ممکن نیست. استفاده از شناسه‌های کپی‌شده/ناشناس سایفون ممنوع است (بند ۸.۳ سند).
- پیشنهاد جایگزین (منتظر تأیید): پراکسی MTProto اختصاصی (fake-TLS) برای تلگرام + آینه‌های محدودشدهٔ ساب روی زیرساخت مالک + فهرست امضاشدهٔ endpointها از چند منبع.
- مالک خواست بدون همکاری از سایفون داخل اپ استفاده شود. Claude: جاسازی هسته بدون شناسهٔ معتبر = استخراج/کپی شناسهٔ اپ‌های دیگر؛ انجام نمی‌شود. پیشنهاد مجاز: همکاری با اپ رسمی نصب‌شدهٔ سایفون (منتظر تأیید، P3).
- ایدهٔ مالک: tg-ws-proxy (Flowseal, MIT) به‌عنوان مسیر کمکی تلگرام بدون سرور. بررسی Claude: فقط MTProto تلگرام را به endpointهای WebSocket خود تلگرام می‌برد (ذاتاً فقط تلگرام). کارکرد در شبکهٔ ایران تست نشده (این دستگاه از طریق پراکسی با خروجی لهستان به اینترنت می‌رود). فایل exe دانلودشده اجرا نمی‌شود؛ در صورت تأیید از سورس ساخته می‌شود. نیاز به PoC در شبکهٔ ایران (P4).

## مسیر کمکی — تصمیم نهایی (دور چهارم)
- مالک tg-ws-proxy را روی ویندوز در اینترنت ایران تست کرده و کار کرده است (گزارش مالک؛ اندروید هنوز تست نشده).
- مسیر کمکی **تلگرام**: ۱) tg-ws-proxy داخلی (ساخته‌شده از سورس، فقط روی loopback) ۲) راهنمای اپ رسمی سایفون با حالت «فقط برنامه‌های انتخاب‌شده».
- مسیر کمکی **دریافت ساب**: ۱) مسیر عادی ۲) تونل فعال گذر ۳) پراکسی محلی اپ رسمی سایفون (در صورت فعال‌بودن؛ فقط مقصد ساب ثبت‌شده). tg-ws-proxy برای ساب قابل استفاده نیست (فقط پروتکل تلگرام).
- هستهٔ سایفون داخل گذر قرار نمی‌گیرد؛ به‌روزرسانی سرورهای سایفون توسط خود اپ رسمی انجام می‌شود.

## دور پنجم — شناسه و برند (۲۰۲۶-۰۹-۲۴)
- applicationId اندروید: `com.gozartahrim.gozar` (تأیید مالک). نام ناشر ویندوز: `gozartahrim`.
- اندروید: flavor جدید `gozar` (versionName 0.1.0) با منابع جدا در `src/gozar/res`؛ کد upstream تقریباً دست‌نخورده (فقط `Utils.isXray`). ABIها: arm64-v8a و armeabi-v7a.
- ویندوز: AppName=gozar (پوشهٔ داده و User-Agent)، exe=gozar.exe، آیکون gozar-en.ico، نسخهٔ 0.1.0.
- ساختار ریپو: `android/` و `windows/` کپی بدون تغییر upstream در commit اول؛ تغییرات ما commitهای بعدی.
- کارهای بعدی ثبت‌شده: غیرفعال‌کردن به‌روزرسانی خودکار upstream (به release‌های v2rayN/v2rayNG اشاره می‌کند)؛ حذف هسته‌های غیرلازم (mihomo و ...) از بستهٔ ویندوز (اکنون 403MB)؛ فقط fa/en در localeFilters.
- امنیت لاگ (۲۰۲۶-۰۹-۲۵): همهٔ لاگ‌های اپ اندروید از `LogUtil` → `LogRedactor` عبور می‌کنند (URLها و UUIDها حذف). مشابهش برای ویندوز در صف است.
- یافته‌های UX برای مرحلهٔ ۴: اپ روی گروه خالی «Default» باز می‌شود؛ deep link `v2rayng://` بدون تأیید کاربر ساب اضافه می‌کند و با v2rayNG نصب‌شده تداخل دارد؛ متن «Connected» پیش از بررسی واقعی نمایش داده می‌شود.

## مرحلهٔ ۴ — رابط اندروید نسخهٔ اول (۲۰۲۶-۰۹-۲۵)
- صفحهٔ خانهٔ جدید گذر (`GozarHomeActivity`, Compose) فقط در flavor `gozar`؛ صفحهٔ upstream به‌عنوان «تنظیمات و بخش پیشرفته» در دسترس است.
- زبان پیش‌فرض فارسی (یک‌بار؛ بعداً از تنظیمات قابل تغییر)، فونت Vazirmatn v33.003 (OFL، در `third_party/vazirmatn`).
- لوگوها با `scripts/svg2vector.py` از SVG تأییدشده به VectorDrawable تبدیل شدند (بدون تغییر فرم).
- موشن شروع: گذر ← gozar، حدود ۱.۸ ثانیه پس از اولین فریم، با لمس رد می‌شود.
- «متصل» فقط پس از بررسی واقعی HTTP از داخل تونل؛ در غیر این صورت «تونل برقرار است اما اینترنت در دسترس نیست».
- حجم/انقضا/عنوان از هدرهای ساب (`SubscriptionMeta`)؛ total صفر/نامشخص = «سقفی اعلام نشده»؛ تاریخ با تقویم شمسی در فارسی.
- افزودن ساب: فقط https؛ اگر دریافت اول موفق نباشد چیزی ذخیره نمی‌شود. کلیپ‌بورد فقط با دکمهٔ «چسباندن».
- انتخاب سرور پس از به‌روزرسانی ساب با (نام، آدرس، پورت) حفظ می‌شود (upstream برای هر به‌روزرسانی GUID جدید می‌سازد).
- User-Agent دریافت ساب: `gozar/<version>`.
- تم پیشنهادی روشن/تیره پیاده شد ولی **هنوز تأیید مالک نگرفته**. حالت خودکار انتخاب سرور هنوز پیاده نشده (فقط انتخاب دستی).

## دور ششم — انتخاب خودکار، تم، تأخیر، راهنما (۲۰۲۶-۰۹-۲۵)
- گزینهٔ «روشن / تیره / مطابق سیستم» داخل اپ (تم پیشنهادی توسط مالک تأیید شد).
- نمایش هم‌زمان «تأخیر واقعی» (درخواست HTTP از داخل تونل) و «پینگ» خام (زمان اتصال TCP به سرور، بیرون از تونل).
- انتخاب خودکار سرور: **اختیاری** (پیش‌فرض خاموش)، از تنظیمات یا ردیف «خودکار» در فهرست سرورها.
  - قبل از اتصال: آزمون تأخیر واقعی هستهٔ Xray روی همهٔ سرورهای اشتراک فعال؛ کمترین تأخیر مثبت انتخاب می‌شود.
  - حین اتصال (فقط وقتی اپ باز است): هر ۵ دقیقه و هنگام باز شدن اپ دوباره بررسی می‌شود؛ اگر سرور فعلی از کار افتاده باشد فوراً، و اگر سرور دیگری حداقل ۳۰٪ و ۱۵۰ms بهتر باشد (حداکثر یک‌بار در ۱۰ دقیقه) سرور عوض می‌شود.
  - انتخاب دستی یک سرور، حالت خودکار را خاموش می‌کند.
  - محدودیت: وقتی اپ بسته است بررسی کیفیت انجام نمی‌شود (در صورت نیاز، بعداً در سرویس پس‌زمینه).
- راهنمای ۴ مرحله‌ای (خرید، افزودن اشتراک، اتصال، استفادهٔ روزمره)؛ بار اول خودکار، بعداً از تنظیمات. **متن مرحلهٔ خرید بر اساس برداشت کلی نوشته شده و باید با مراحل واقعی ربات تطبیق داده شود.**

## دور هفتم — جلوگیری از خروجی کانفیگ (۲۰۲۶-۰۹-۲۵)
- مالک: مشتری نباید بتواند از کانفیگ‌ها خروجی بگیرد.
- پیاده‌سازی (`GozarPolicy`، فقط flavor gozar): توابع share/QR/clipboard در `AngConfigManager` خودشان رد می‌کنند؛ منوهای اشتراک‌گذاری، «خروجی همه»، Backup & Restore، آیکون اشتراک ساب و نمایش URL ساب (در فهرست و ویرایشگر) حذف شد؛ ویرایشگر سرورهای ساب (که UUID را نشان می‌دهد) باز نمی‌شود. Check for update و Promotion (مربوط به v2rayNG) هم حذف شدند.
- مرز تضمین: این محدودیت فقط در اپ رسمی است. روی دستگاه روت‌شده، با استخراج دادهٔ اپ یا ساخت نسخهٔ تغییریافته (سورس GPL) قابل دور زدن است. محدودیت واقعی مصرف باید سمت سرور/پنل باشد (مثلاً محدودیت تعداد دستگاه/IP هم‌زمان).
- سؤال باز: گزینهٔ الف/ب/ج برای ساده‌سازی بخش پیشرفته.

## دور هشتم — ساده‌سازی بخش پیشرفته (گزینهٔ الف) (۲۰۲۶-۰۹-۲۵)
- پیش‌فرض مشتری در بخش پیشرفته: اشتراک‌ها، تنظیمات به تفکیک برنامه (Per-app)، Logcat، درباره.
- «حالت فنی» (در تنظیمات گذر، با هشدار): مسیریابی، فایل‌های geo و تنظیمات کامل هسته را هم نشان می‌دهد؛ برای استفاده با راهنمایی پشتیبان.
- انتخاب زبان فارسی/English به تنظیمات گذر اضافه شد.

## دور نهم — پورت پراکسی محلی ویندوز (۲۰۲۶-۰۹-۲۵)
- مالک: پورت پراکسی محلی (پیش‌فرض 127.0.0.1:20808) باید در بخش پراکسی سیستم به کاربر نشان داده شود و کاربر بتواند آن را تغییر دهد.
- پیاده‌سازی: نمایش «پراکسی محلی: 127.0.0.1:پورت» زیر انتخاب حالت (در حالت پراکسی سیستم) + «تغییر پورت» (۱۰۲۴–۶۵۵۳۵، باید آزاد باشد؛ هسته و پراکسی ویندوز به‌روز می‌شوند). کپی دستور پراکسی و نمایش پورت در پنجرهٔ پیشرفته هم فعال ماند.
- اشتراک در LAN و پورت دوم خاموش و پنهان (فقط loopback).
- گزینه‌های حالت پراکسی upstream در منوی tray پنهان‌اند تا بازگردانی پراکسی قبلی کاربر به‌هم نخورد.

## دور دهم — (۲۰۲۶-۰۹-۲۵)
- **مسیریابی:** گزینهٔ کاربر «سایت‌های ایرانی مستقیم» (پیش‌فرض روشن) یا «همه از سرور» در هر دو اپ. ویندوز: قوانین gozar روی geosite:category-ir، `.ir` و geoip:ir؛ فایل‌های srs ایران برای TUN همراه بسته.
- **راهنما:** مرحلهٔ اتصال دقیق‌تر و مرحلهٔ جدید «اگر وصل نشد» (۵ مرحله).
- **ویندوز پیشرفته:** بستن خروجی کانفیگ/ساب، قفل ویرایشگر سرورهای ساب، حالت فنی برای مسیریابی/DNS/تنظیمات، حذف به‌روزرسانی و Promotion و Backup.
- **پیام‌های کانال (بدون سرور جدا، تصمیم مالک):** خواندن `t.me/s/gozartahrim` از داخل تونل، فقط وقتی VPN وصل است: هر بار اتصال + هر ۱۵ دقیقه. ۱۰ پیام آخر در صندوق، اعلان فقط برای پیام‌های جدید (بار اول یک اعلان خلاصه). متن پیام دادهٔ غیرقابل‌اعتماد است: فقط متن ساده. رسانه نمایش داده نمی‌شود («در تلگرام ببینید»). آیکون وضعیت اندروید به پرندهٔ گذر تغییر کرد.
- **مسیر کمکی تلگرام (tg-ws-proxy، تصمیم مالک):** پیاده‌سازی مستقل پروتکل در C# و Kotlin (بر پایهٔ پروژهٔ MIT)، فقط روی 127.0.0.1 و با secret تصادفی هر نصب. ترتیب: WebSocket مستقیم تلگرام ← Worker کلادفلر **متعلق به مالک** ← TCP مستقیم.
  - فهرست رله‌های کلادفلر ناشناس upstream (دامنه‌های پنهان‌شده) عمداً استفاده **نشد**.
  - Worker نمونهٔ upstream مقصد دلخواه را قبول می‌کند (پراکسی عمومی)؛ `relay/gozar-telegram-worker.js` فقط به رنج‌های رسمی IP تلگرام اجازه می‌دهد (محدودیت سمت سرور).
  - از اینترنت ایرانِ این کامپیوتر، WebSocket تلگرام مسدود است؛ پس بدون Worker مالک این قابلیت در ایران کار نمی‌کند (منتظر ساخت Worker توسط مالک).
- **ویندوز انتشار:** portable zip (124MB) و installer per-user با Inno Setup 6 (86.5MB). نصب «اجرا با روشن شدن ویندوز» را فعال می‌کند (در تنظیمات قابل خاموش شدن)؛ اجرای خودکار در tray پنهان شروع می‌شود. هسته‌های غیرلازم (mihomo و …) حذف شدند.
  - Inno Setup 7 فقط برای استفادهٔ غیرتجاری است؛ نسخهٔ 6.7.3 استفاده شد که مجوزش استفادهٔ تجاری را مجاز می‌داند (از 6.5 خرید لایسنس تجاری «درخواست» شده، نه الزام).

## Round 11 — Telegram helper Worker deployed (2026-09-25)
- Owner asked Claude to create the Worker on the owner's Cloudflare account (login approved by owner via `wrangler login`).
- Deployed `relay/gozar-telegram-worker.js` as `gozar-tg` on a neutral workers.dev subdomain: `gozar-tg.nimbus-lark-7431.workers.dev` (config: `relay/wrangler.toml`).
- Built in as the default Worker in both apps (Windows `GozarSettings.BuiltInTelegramWorker`, Android `TgHelperPrefs.BUILT_IN_WORKER`); extra Workers can still be added.
- Verified: Telegram IP → 101 Switching Protocols, 1.1.1.1 → 403; live req_pq_multi → resPQ through TgWsProxy with the real Worker (request seen in `wrangler tail`).
- Not yet verified from an Iranian network (workers.dev may itself be filtered there; a custom domain on Cloudflare is the fallback).

## Round 11 — owner answers (2026-09-25)
- Tray menu: **option A**. Every way the system proxy is turned on (gozar Connect, tray "Set system proxy", tray "PAC") first remembers the user's own Windows proxy once; every way it is turned off (Disconnect, tray "Clear system proxy", exit) puts it back. Implemented centrally in `SysProxyHandler` via `ProxySnapshot.RememberBeforeChange/RestoreRemembered`; `GozarSettings.Load()` is now one shared instance so saves never overwrite each other.
- Uninstall: **keep settings** (`guiConfigs`, incl. subscriptions) so reinstalling is easy. (Already the installer's behaviour.)
- Android 2x font: add-subscription button text no longer truncated; subscription titles wrap to 2 lines.
- Telegram helper auto-off (owner decision): turns itself off after 30 min with no Telegram connection, and when the VPN connects; tells the user why (notification / tray balloon). Android detects the VPN by its tun interface (gozar's own UID bypasses its VPN and the core runs in `:daemon`).
- Android release key: owner asked Claude to create it. Created outside the repo (see BUILD.md); owner must back it up.
- Cloudflare: wrangler login stays on this PC so the Worker can be updated.

## Round 12 — support layout and Android UX (2026-09-25)
- Support (both apps): order = official channel, admin (@mehrzero), then one button "buy, renew and support bot" (@gozartahrimbot; buy and bot were the same account). Each row has an icon badge ("sticker" style: megaphone, support agent, robot). The Telegram helper route has its own button and panel.
- Telegram helper: no 30-minute idle stop any more; it turns off only when the VPN connects (or by the user).
- Server menu defaults to "Auto" on both apps.
- Android: one-page welcome; notification permission asked after the first successful connection; empty state = paste / scan / buy (clipboard is read only on the user's tap).
- Android: plain-language problem card with fix buttons (expired, data used up, phone offline, no servers, servers not responding, VPN permission, start failed).
- Android: reminders when 3 days are left, 90% of data is used, or it has run out (once per event, "Renew" opens the bot); checked every 6 h and on app open, using the last fetched subscription figures.
- Android: haptic confirm on connect, breathing animation while connecting; connect-on-boot switch (upstream start-on-boot); shortcut to Android's Always-on VPN setting; simple "apps outside the VPN" list (writes upstream bypass-mode per-app settings); quick-settings tile and widget use gozar name/colours.
- Deferred by owner: session speed/usage display, screen-reader pass.

## Round 13 (2026-09-25)
- Support rows use relevant icons in Telegram blue: Telegram logo (channel), person (admin), cart (buy/renew/bot); usernames aligned at the row end.
- Telegram helper route removed from Support; it has its own top-bar button next to Messages (both apps), with a dot/● when on. Wording (owner): «وقتی VPN وصل نمی‌شود، از طریق گذر پراکسی به پشتیبان تلگرام پیام دهید.»
- **Kill switch** (owner: very important, IP must not leak):
  - Android: the OS kill switch (Always-on VPN + Block connections without VPN). Apps cannot enable it; gozar explains the two taps and opens VPN settings. Chosen over an in-app block because it also covers crashes, reconnects and reboot, and needs no change to the upstream VPN service.
  - Windows: in TUN mode, Windows Firewall default-outbound = Block with allow rules only for gozar's TUN adapter (singbox_tun), gozar/xray/sing-box, LAN/loopback/DHCP. Engaged before the tunnel starts; kept on crash; released on Disconnect, leaving TUN, turning the switch off, or exiting gozar; previous per-profile outbound actions saved and restored exactly. If Windows Firewall is off, gozar says it cannot protect (does not turn the firewall on itself). "Restore internet" button (elevates) and the uninstaller release a leftover block. Default: on.
- Fixed a startup bug: applying routing raced the tray's routing read (SQLite savepoint error), aborting window load (empty Messages/helper buttons). Now retried and never blocks rendering.

## Round 14 — 0.2.0 (2026-12-05)
- Base for the merged product: the gozar code in this repo (owner). It goes to the `codedast` repos.
- One-tap connect and Auto server stay optional: the user picks the server or Auto.
- Windows, admin granted once at install: the installer is admin (`{autopf}\gozar`) and registers two elevated tasks (logon `--autostart`, on-demand `_open`). A normal launch runs the `_open` task, so there is no UAC later.
- Windows default mode is **TUN**; after a reboot gozar reconnects if it was connected (`ReconnectOnStart`; an intentional Disconnect turns it off).
- **Kill switch on WFP** (replaces the Windows Firewall default-outbound Block, which Windows' own allow rules bypassed in the VM test: svchost DNS and msedgewebview2 got out):
  - Persistent sublayer and filters on ALE connect/accept v4/v6. Permits (weight 15): gozar.exe, xray, sing-box, the TUN adapter (by LUID), loopback. Block DNS (port 53 TCP/UDP) to anywhere else (weight 12), so the LAN/router resolver cannot leak names. Permits (weight 10): LAN, link-local, multicast, DHCP. Block everything else (weight 0).
  - Persistent: stays across crash, shutdown (`SessionEnding` keeps it) and reboot, so nothing leaks before gozar starts.
  - Re-applied on every TUN up (the TUN LUID may change), in one transaction with no gap.
  - TCP connections opened before the block are reset (WFP only judges new connections).
  - Released on Disconnect, System Proxy mode, kill switch off, normal exit, uninstall (`--release-killswitch`).
- Direct DNS default is `1.1.1.1` (was the upstream Chinese `119.29.29.29` / `223.5.5.5`; existing configs are migrated). The core resolves the server's host name itself, which the kill switch allows; the Windows DNS client is blocked while the tunnel is down.
- Telegram helper: one built-in Cloudflare Worker plus one the user can enter (https/wss host, optional port), on both apps.
- Windows renewal reminders (3 days left, 90% used, expired, used up), once per event, tray notification; checked every 6 h.
