# گزارش تست‌ها

قاعده: «build»، «تست واحد» و «تست دستگاه» جدا گزارش می‌شوند. هر موردی که اینجا نیامده، تست نشده است.

## 2026-09-25 — اندروید، نسخهٔ debug 0.1.0 (flavor gozar)
دستگاه: RTSP-B124ML، Android 15 (SDK 35)، arm64-v8a، Wi-Fi خانگی ایران (خروجی مستقیم: IR).

| آزمون | روش | نتیجه |
|---|---|---|
| نصب و اجرا | adb install + launcher | ✅ بدون crash |
| افزودن ساب تست | deep link `install-sub` + «Update subscription» | ✅ ۵ کانفیگ VLESS/WS/TLS |
| مجوز VPN | دیالوگ سیستم (توسط مالک تأیید شد) | ✅ |
| اتصال واقعی | درخواست HTTP از shell دستگاه به ip-api.com | ✅ کشور خروجی BG (بدون VPN: IR) |
| قطع/وصل ۳ بار | دکمهٔ اصلی | ✅ هر بار IR↔BG درست |
| تعویض سرور حین اتصال (۵ سرور) | لمس سرور | ✅ خروجی BG پس از هر تعویض |
| نبود لینک ساب/UUID در لاگ اپ | grep logcat پس از به‌روزرسانی ساب | ✅ بدون نشت (پس از رفع؛ قبل از رفع، `AngConfigManager` لینک را لاگ می‌کرد) |
| تست واحد | `testGozarDebugUnitTest` | ✅ 101 تست (98 upstream + 3 LogRedactor) |

تست نشده: تعویض Wi-Fi/دیتا، sleep/resume، DNS/IPv6 (Wi-Fi فعلی IPv6 سراسری ندارد)، Always-on، اعلان‌ها، armeabi-v7a روی دستگاه.

## 2026-09-24 — ویندوز
- build و 125 تست واحد ✅. تست تونل فقط با هستهٔ Xray (نه GUI): ۵/۵ سرور، خروجی BG.
- اجرای GUI، System Proxy، TUN: **تست نشده**.

## 2026-09-25 — رابط جدید اندروید (همان دستگاه)
| آزمون | نتیجه |
|---|---|
| موشن شروع گذر ← gozar پس از cold start | ✅ دیده شد (حدود ۱.۲ ثانیه صفحهٔ خالی cold start قبل از آن) |
| فارسی/RTL، تقویم شمسی، ارقام فارسی | ✅ |
| به‌روزرسانی ساب از خانه: عنوان، حجم (1.7MB از 20GB)، انقضا (۲۹ روز) از هدرها | ✅ |
| اتصال از خانه: «در حال اتصال» ← «متصل · 1680 ms» پس از بررسی واقعی؛ خروجی BG | ✅ |
| قطع از خانه: خروجی IR | ✅ |
| تست واحد | ✅ 110 تست |

تست نشده: تم روشن روی دستگاه (گوشی در حالت تیره است و تنظیم سیستمی را تغییر ندادیم)، TalkBack، فونت بزرگ، افزودن ساب از رابط جدید، QR، حالت «NoInternet».

## 2026-09-25 — انتخاب خودکار، تم، راهنما (همان دستگاه)
| آزمون | نتیجه |
|---|---|
| تم روشن داخل اپ (گوشی در حالت تیره) + آیکون‌های نوار وضعیت | ✅ |
| فعال‌کردن «انتخاب خودکار» از تنظیمات؛ نمایش «خودکار · نام سرور» | ✅ |
| اتصال خودکار: «در حال یافتن بهترین سرور…» ← انتخاب Rightel ← «متصل»، تأخیر واقعی 904ms، پینگ 49ms، خروجی BG | ✅ |
| راهنما: باز شدن از تنظیمات، مراحل ۱ و ۳، دکمهٔ ربات | ✅ ظاهر |
| منطق تعویض سرور (AutoSelect) | ✅ تست واحد (4 تست)؛ **تعویض واقعی حین افت کیفیت روی دستگاه تست نشده** (نیاز به خراب‌کردن کنترل‌شدهٔ یک سرور) |
| تست واحد کل | ✅ 114 |

## 2026-09-25 — جلوگیری از خروجی (همان دستگاه)
| آزمون | نتیجه |
|---|---|
| ردیف سرورها در بخش پیشرفته: فقط «ویرایش/حذف»، بدون اشتراک‌گذاری | ✅ |
| منوی کناری: بدون Backup، Check update، Promotion | ✅ |
| ویرایش سرور ساب ← پیام «سرورهای اشتراک قابل مشاهده یا ویرایش نیستند» | ✅ |
| فهرست و ویرایشگر اشتراک: لینک ساب نمایش داده نمی‌شود | ✅ (در UI tree صفر مورد) |
| تست واحد: gozar 116 (4 تست upstream منوی اشتراک به‌عمد skip)، playstore 107 | ✅ |

## 2026-09-25 — بخش پیشرفتهٔ ساده (همان دستگاه)
| آزمون | نتیجه |
|---|---|
| حالت فنی خاموش: منوی کناری = اشتراک‌ها، Per-app، Logcat، درباره | ✅ |
| روشن‌کردن حالت فنی با دیالوگ هشدار | ✅ |
| حالت فنی روشن: + مسیریابی، فایل‌های geo، تنظیمات | ✅ |
| تست واحد: gozar 116 (4 skip)، playstore 107 | ✅ |
تست نشده: تغییر زبان به English از تنظیمات گذر.

## 2026-09-25 — ویندوز، build debug (همین کامپیوتر؛ v2rayN کاربر هم‌زمان روی 10808 در حال اجرا)
| آزمون | نتیجه |
|---|---|
| اجرای گذر بدون دست‌زدن به پراکسی ویندوز (قبل و بعد: 127.0.0.1:10808) | ✅ |
| افزودن ساب از UI: عنوان، 20.4MB از 20GB، ۲۹ روز، تاریخ شمسی | ✅ |
| تونل گذر از پورت محلی: 3/3 درخواست 204، ~0.9s، خروجی BG | ✅ |
| پورت محلی فقط روی 127.0.0.1 (LISTENING 127.0.0.1:20808) | ✅ |
| عدم نمایش پورت در پنجرهٔ گذر (UI Automation) | ✅ |
| تست واحد ServiceLib | ✅ 136 |

**تست نشده:** دکمهٔ اتصال در حالت System Proxy و بازگرداندن پراکسی قبلی (نیاز به تغییر تنظیمات ویندوز این کامپیوتر؛ اسکریپت ایمنی بازگردانی با محدودیت دسترسی رد شد)، حالت TUN (نیاز به Administrator)، رنگ آیکون در حالت متصل، منوی tray و پنجرهٔ تنظیمات پیشرفته بعد از مخفی‌کردن پورت (فقط build شده).

## 2026-09-25 — ویندوز، حالت پراکسی سیستم (`scripts/test-windows-proxy.ps1`)
| آزمون | نتیجه |
|---|---|
| نمایش «پراکسی محلی: 127.0.0.1:20808» | ✅ |
| تغییر پورت به 20818 از UI: هسته روی 20818، خروجی BG؛ بازگشت به 20808 | ✅ |
| اتصال پراکسی سیستم: ویندوز = 127.0.0.1:20808 فعال؛ «متصل»، تأخیر واقعی ۱۹۰ms، پینگ ۳۹ms؛ خروجی BG | ✅ |
| قطع: پراکسی ویندوز دقیقاً به حالت قبل (127.0.0.1:10808، غیرفعال) | ✅ (پس از رفع باگ؛ نسخهٔ قبلی متن آدرس قبلی را برنمی‌گرداند) |
| تست واحد | ✅ 138 |
یادداشت: در اجرای اول، بازگردانی ایمنی اسکریپت تست به‌اشتباه پراکسی کاربر را «فعال» کرد؛ فوراً به حالت اصلی (غیرفعال) برگردانده و اسکریپت اصلاح شد.
تست نشده: TUN (نیاز به تأیید UAC توسط کاربر)، خروج از برنامه در حالت متصل، رنگ آیکون tray.

## 2026-09-25 — ویندوز، حالت TUN (همین کامپیوتر، UAC توسط مالک تأیید شد)
| آزمون | نتیجه |
|---|---|
| انتخاب TUN + اتصال ← درخواست UAC ← اجرای دوبارهٔ گذر با دسترسی مدیر و اتصال خودکار | ✅ |
| کارت شبکهٔ `singbox_tun` فعال | ✅ |
| ترافیک بدون هیچ پراکسی (curl --noproxy) از تونل: خروجی BG (دو بار)، generate_204 = 204 | ✅ |
| پراکسی ویندوز در حالت TUN خاموش ماند | ✅ |
| DNS: resolver دیده‌شده توسط سرور = Cloudflare بلغارستان (نشت DNS به ISP مشاهده نشد) | ✅ |
| IPv6 | ⚪ قابل تست نیست (این کامپیوتر IPv6 عمومی ندارد) |
| پاک‌سازی پس از قطع/خروج توسط مالک: بدون پروسهٔ gozar/sing-box، کارت `singbox_tun` و مسیرهای آن حذف، پراکسی ویندوز بدون تغییر (10808، غیرفعال)، اینترنت مستقیم (IR) و generate_204 = 204 | ✅ |
| وضعیت UI و رنگ آبی tray در حالت TUN | ⚪ مشاهده‌نشده توسط Claude (پنجرهٔ admin قابل عکس‌برداری نیست) |

## 2026-09-25 — دور دهم
| آزمون | محیط | نتیجه |
|---|---|---|
| قوانین مسیریابی ایران در کانفیگ هستهٔ ویندوز | build + فایل کانفیگ | ✅ |
| پیام‌های کانال اندروید: اتصال ← ۱۰ پیام، اعلان «۱۰ پیام جدید»، صندوق با تاریخ شمسی و «مشاهده در تلگرام» | گوشی | ✅ |
| پیام‌های کانال ویندوز: ۱۰ پیام از داخل تونل | این کامپیوتر | ✅ (اعلان tray دیده نشد) |
| تجزیهٔ صفحهٔ کانال، پیام تکراری، فقط پیام جدید | تست واحد (اندروید/ویندوز) | ✅ |
| پروتکل tg-ws-proxy: handshake، relay init، splitter | تست واحد | ✅ |
| **req_pq_multi واقعی به DC2 تلگرام از مسیر پراکسی گذر ← Worker محلی شبیه‌سازی‌شده** | این کامپیوتر | ✅ resPQ دریافت شد |
| allow-list Worker (فقط IP تلگرام) | node | ✅ |
| WebSocket مستقیم تلگرام از اینترنت ایران | این کامپیوتر | ❌ مسدود (نیاز به Worker) |
| سرویس مسیر کمکی اندروید فقط روی loopback:21443، خاموش‌کردن آزاد می‌کند | گوشی | ✅ |
| خاموش/روشن صفحه ۹۰ ثانیه حین اتصال | گوشی | ✅ خروجی BG قبل/حین/بعد |
| installer: نصب ۸s، فایل‌ها، autorun با `--autostart`، عدم اجرای باقی‌مانده | این کامپیوتر | ✅ |
| uninstaller: حذف autorun، میان‌برها، فایل‌ها (به‌جز guiConfigs) | این کامپیوتر | ✅ |
| **تست نشده:** فونت بزرگ و TalkBack (گوشی قفل است)، اتصال واقعی تلگرام با مسیر کمکی (نیاز به Worker مالک)، اعلان tray ویندوز، اجرای خودکار پس از ری‌استارت واقعی ویندوز. | | |
یادداشت حادثه: هنگام build چند بار gozar را با kill بستم در حالی که پراکسی سیستم آن روشن بود؛ پراکسی ویندوز به پورت بستهٔ 20808 ماند. به حالت اصلی کاربر (10808، خاموش) برگردانده شد و ترمیم خودکار هنگام اجرای بعدی اضافه شد.

## Round 11 (2026-09-25)
- Worker `gozar-tg.nimbus-lark-7431.workers.dev`: Telegram IP → 101, 1.1.1.1 → 403; live resPQ through TgWsProxy via the real Worker (seen in `wrangler tail`). Not yet tested from an Iranian network.
- Android, font scale 2.0 (RTSP-B124ML, Android 15): home, subscription card and settings readable and scrollable; one truncated button found and fixed, re-verified at 2.0. Font scale restored to 1.0.
- Android, TalkBack: all icon buttons have spoken labels (code check). Driving TalkBack by adb gestures was unreliable (focus did not move), so a full spoken walk-through is **not done**; needs a manual pass by a person. TalkBack turned off again; a test tap had changed the server to Irancell and it was set back to Auto.
- Windows option A: builds, 147 unit tests pass. Tray-item restore **not yet tested end-to-end**.
- Telegram helper auto-off, Android (phone): with VPN off, helper still on after 40 s; after connecting the VPN it turned off within 40 s and showed "مسیر کمکی تلگرام خاموش شد / VPN وصل شد…". The first implementation (activeNetwork) did NOT work — found by this test and fixed.
- 30-minute idle stop: **Not run** live (would take 30 min); Windows auto-stop builds but **not run** live.
- Release APKs signed with the new key (apksigner verify: CN=gozartahrim). Release APK **not yet installed** on a phone: switching from the debug build requires uninstalling it (deletes the phone's test data).
- **Bug found by owner's live test (Windows Telegram helper did not work):** AES-CTR counter overflowed under the solution-wide `CheckForOverflowUnderflow` → every Telegram connection died after 4 KB. Fixed (`unchecked`), regression test `AesCtr_LongStream_MatchesReference` fails before / passes after (148 tests). The earlier live test only exchanged one small message, so it missed this. Android uses javax AES/CTR and is not affected.
- Direct Telegram WebSocket is blocked here (SYN to 149.154.167.220 never answered), costing ~16 s per connection before the Worker; both apps now skip the direct route for 10 min after a failure.
- Telegram helper speed (owner saw ping 13203 ms on Windows). Measured per connection: direct WebSocket blocked → 12 s lost before the Worker; via Worker ~0.5 s. Now Windows races the routes (direct gets a 1 s head start, then Worker in parallel; loser cancelled; direct skipped 10 min after losing). Live measurement, 3 connections: 1547 / 473 / 449 ms (was 12683 / 528 / 597). Android: direct only first domain with 1.5 s open timeout (was up to 2×10 s); built, not yet measured on the phone.
- **Owner live test (2026-09-25): Telegram helper works on both apps.** Windows Telegram Desktop ping 870 ms (was 13203 ms). Android (phone, new build) connected, good ping, messages send/receive quickly. Route used here: Worker (direct Telegram WebSocket is blocked on this network). Earlier Android failure was the old build's ~20 s direct attempt.
- **Release APK on phone (fresh install, signed with release key):** first attempt could NOT connect — geo files (geoip-only-cn-private.dat etc.) were never copied: upstream copies them from its MainActivity, which gozar does not show, and the APK did not contain them. Every new customer would have been unable to connect (the debug phone only worked because old files were already there). Fixed: slim geo files bundled in `src/gozar/assets` (scripts/slim-geodata.py: 28 MB -> 3 MB, only categories the routing presets use) and copied by HomeViewModel before the first connect. Re-tested with uninstall + fresh install: connected first try (real delay 179 ms, ping 65 ms), Android marks the VPN network VALIDATED, disconnect/reconnect OK (187 ms), no crashes. Release APK arm64 ~26 MB.
- Found, not yet fixed: fresh install shows an empty "Default" subscription card ("1 other subscription"); subscription URL field renders RTL.

## Round 12 (2026-09-25)
- Android unit tests: 132 (4 skipped), incl. new DiagnoseTest and AccountAlertsTest. Windows: 148.
- Phone (release APK): new Support sheet order/icons, separate helper sheet, settings (boot, Always-on, apps outside VPN list with icons and search) shown correctly; connect with Auto: 199 ms.
- **Wi-Fi -> mobile data -> Wi-Fi while connected:** VPN stayed up and Android kept it VALIDATED in both directions (upstream NetworkMonitor handles the handover).
- Windows: Support panel order/icons and the separate helper panel checked via UI Automation; found and fixed missing accessible names on the new buttons; found and fixed a wrong theme key (would have crashed on opening Support).
- Not run: welcome screen and problem cards on a fresh install, expiry notification on a real near-expiry subscription, widget/tile placement on the home screen, connect-on-boot after a real reboot.

## Round 13 (2026-09-25)
- Android: 132 tests; Windows: 153 (5 new KillSwitchTests: rule order, quoting, exact restore incl. rejecting unknown values, firewall-off detection).
- Windows UI checked: top bar Messages / Telegram helper route / Support / Settings; Support rows with new icons, usernames aligned. Routing startup race observed in the log and now recovers on retry.
- Note: build-windows-release.ps1 recreates dist\gozar-0.1.0-win-x64, wiping test data there (the test subscription was re-added through the UI).
- **Not run:** Windows kill switch live (changes the PC's firewall; needs owner's OK and TUN/UAC); Android kill switch on the phone (OS setting; guide/dialog not yet viewed on device).

## Round 13b — Windows kill switch live test (2026-09-25, owner approved, UAC by owner)
- Before: firewall Domain/Private/Public outbound = Allow, no gozar rules; direct egress IR.
- Live attempts found two bugs, both fixed: (1) rule for the TUN adapter was created before the adapter existed; (2) the adapter reaches Windows Firewall a moment after it appears ("The specified interface was not found") -> the tunnel rule is now retried up to 15 s. Each failed attempt cleaned up after itself (firewall back to Allow, internet never blocked).
- **Engaged:** profiles Block/Block/Block + 7 allow rules (tunnel, LAN, DHCP, link-local, gozar/xray/sing-box). Egress through tunnel = BG (server), DNS works. Direct connection forced onto the physical NIC: **blocked**.
- **Tunnel killed (sing-box ended in Task Manager):** TUN adapter gone, internet fully **blocked** (no leak of the real IP).
- **Restore:** `gozar.exe --release-killswitch` (elevated, the same path as the "Restore internet" button and the uninstaller) returned the firewall exactly to Allow/Allow/Allow with 0 rules; direct egress IR again.
- Found a third bug: after the tunnel died, gozar ended up connecting in System Proxy mode and did not release the block. Fixed: leaving TUN / connecting in System Proxy always releases the kill switch. **Not re-run live** after this fix.
- Side effect during the test: Windows proxy was left pointing at gozar's port 20808 by that System Proxy connect (gozar was listening there, so traffic worked); gozar restores the user's 10808 on Disconnect.

## 2026-12-05 — 0.2.0 Windows, leak test in a VM
VM: VirtualBox, Windows 11 Enterprise Evaluation, user `tester` (not admin), NAT network. Real subscription (owner's test link, not stored in the repo). Installer 0.2.0 installed over 0.1.0 as an upgrade (settings and subscription kept).
Tool: `scripts/vm-leak-test.ps1` (pktmon on the physical NIC; only packets the VM sends count; WFP audit 5156 names the program).

| Test | Result |
|---|---|
| Install as admin, then normal launch without UAC (elevated `_open` task) | ✅ |
| Default TUN connect, egress | ✅ CH (server), not the VM's own IP |
| WFP kill switch engaged with TUN up | ✅ 108 filters |
| Phase **connected**: system DNS (new random names), DNS straight to 8.8.8.8/1.1.1.1/9.9.9.9, HTTPS, HTTP, ICMP, raw UDP, IPv6, NTP | ✅ nothing on the NIC except the server |
| Phase **cores killed** (xray + sing-box killed, TUN gone) | ✅ nothing gets out; DNS and HTTPS fail (blocked) |
| Phase **boot** (capture from Windows start as SYSTEM, before login and gozar) | ✅ only the server's own host-name lookup by the core (to 1.1.1.1) and the server connection; gozar reconnected by itself |
| Disconnect | ✅ all filters removed, normal internet back |

Found and fixed during this test:
- The Windows Firewall kill switch leaked (svchost DNS, msedgewebview2 HTTPS) when the cores died, so the kill switch was moved to WFP.
- Chinese default DNS (`119.29.29.29`) was being used for direct lookups. Replaced by `1.1.1.1`.
- The kill switch was not engaged when the engine itself brought TUN up at startup. It is now applied on every TUN up.
- Connections opened before the block kept flowing, so they are now reset.
- DNS to the router was allowed, so it is now blocked.
- Native bugs:
  - the LUID lookup failed on a TUN with IPv4 only;
  - an overflow occurred in the address mask.

Not tested:
- Graceful exit while connected (the release path is the same code as Disconnect).
- IPv6 on a network that has global IPv6 (the VM has none).
- A third-party firewall.
- Android 0.2.0 on the phone (Worker field).
