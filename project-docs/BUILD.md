# ساخت از محیط تمیز — وضعیت مرحلهٔ ۲ (ساخت پایهٔ بدون تغییر)

تاریخ: 2026-09-24، ماشین: Windows 11 x64.

## ابزارها
| ابزار | نسخه | مسیر |
|---|---|---|
| JDK | Temurin 21.0.12 (مانند CI بالادست) | C:\Android\jdk-21.0.12.1+1 |
| Android SDK | build-tools 37.0.0، NDK 29.0.14206865 | C:\Android\sdk |
| .NET SDK | 10.0.302 | سیستم |
| Git Bash | 2.40.1 | سیستم |

## اندروید (v2rayNG @ bd21bbc)
1. `git submodule update --init` و در hev-socks5-tunnel: `git submodule update --init --recursive`
2. `bash scripts/resolve-git-symlinks.sh upstream/v2rayNG/hev-socks5-tunnel` (symlinkهای git روی ویندوز متن می‌شوند)
3. `NDK_HOME=... HEV_ROOT=upstream/v2rayNG bash scripts/compile-hevtun-windows.sh` و کپی `libs` به `V2rayNG/app/libs`
4. `libv2ray.aar` از release تگ AndroidLibXrayLite **v26.9.9** (commit d0c6c4a)، SHA-256 `9ecf4c921568d8f4cb8550d3bafe08ff6f1d1984f45a6ad183dcdf52ee9302de`
5. `local.properties`: `sdk.dir=C:/Android/sdk` (با اسلش رو به جلو)
6. `gradlew.bat assembleDebug testPlaystoreDebugUnitTest`

نتیجه: BUILD SUCCESSFUL؛ APKهای debug برای arm64-v8a/armeabi-v7a/x86/x86_64/universal (~41MB هر ABI). تست واحد: **98 تست، 0 شکست**. روی دستگاه اجرا **نشده**.

## ویندوز (v2rayN @ e1cb99c)
`dotnet publish v2rayN/v2rayN.csproj -c Release -r win-x64 -p:SelfContained=true` → موفق (191MB بدون هسته).
`dotnet test ServiceLib.Tests` → **125 تست، 0 شکست**.
هسته‌ها: 2dust/v2rayN-core-bin @ 89f634c6ac26d77b641718deb9b4e7945e7d0e1c Sun Sep 20 21:15:54 2026 +0000، پوشهٔ v2rayN-windows-64/bin
- Xray 26.9.9 (Xray, Penetrates Everything.) 52a412d (go1.27.1 windows/amd64)
- sing-box version 1.14.0
اجرای برنامه و اتصال واقعی **هنوز تست نشده**.

## مرحلهٔ ۲ب — ساخت برند gozar
- اندروید: `NDK_HOME=/c/Android/sdk/ndk/29.0.14206865 bash scripts/android-deps.sh` سپس در `android/V2rayNG`: `gradlew.bat assembleGozarDebug testGozarDebugUnitTest -PABI_FILTERS="arm64-v8a;armeabi-v7a"` → موفق؛ 98 تست بدون شکست؛ APK arm64 حدود 41MB.
- نصب روی گوشی RTSP-B124ML (Android 15, SDK 35, arm64): نصب موفق، پروسه بدون crash اجرا شد. صفحه قفل بود؛ رابط دیده نشده.
- ویندوز: `dotnet publish v2rayN/v2rayN.csproj -c Release -r win-x64 -p:SelfContained=true -o build/gozar-win` + کپی `bin` هسته‌ها → موفق؛ 125 تست بدون شکست. اجرای GUI تست نشده.
- تست تونل واقعی (فقط هسته، نه اپ): Xray 26.9.9 با هر ۵ کانفیگ ساب تست، SOCKS محلی → `generate_204` = 204 در ~1.1s، کشور خروجی BG در برابر PL مستقیم. هر ۵ سرور سالم.

## Android release signing (round 11)
- Release key: `C:\Users\root\gozar-signing\gozar-release.jks` (PKCS12, RSA 4096, alias `gozar`, valid 100 years), password in `keystore.properties` next to it. **Outside the repo — never commit it.**
- SHA-256 of the signing certificate: `5F:C2:22:C1:98:C6:0D:77:00:EE:41:27:68:C4:0C:17:31:B9:DB:19:37:FA:23:36:38:FB:6B:17:8C:5A:5B:B1`
- Build: `GOZAR_SIGNING=C:/Users/root/gozar-signing/keystore.properties ./gradlew :app:assembleGozarRelease`
  (without `GOZAR_SIGNING` the release APK is built unsigned).
- Losing this folder means no customer can ever update gozar again: keep two offline backups.
