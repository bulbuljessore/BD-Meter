<div align="center">

<img src="packaging/msix/Assets/Square150x150Logo.scale-200.png" width="96" alt="BD Meter logo">

# BD Meter

**See your internet speed on the taskbar. Keep your data use under control.**

A free network speed and data usage meter for Windows 10 and 11, made in Bangladesh.

[![Latest release](https://img.shields.io/github/v/release/bulbuljessore/BD-Meter?color=006A4E&label=download)](https://github.com/bulbuljessore/BD-Meter/releases/latest)
[![License: MIT](https://img.shields.io/badge/license-MIT-F42A41)](LICENSE)
![Windows 10 and 11](https://img.shields.io/badge/Windows-10%20%7C%2011-006A4E)

**English** · [বাংলায় পড়ুন](#বাংলায়)

<img src="packaging/store-screenshots/light-overview.png" width="860" alt="BD Meter overview, light theme">

</div>

## Why BD Meter

Windows 11 has no built-in taskbar speed meter, and most meters either show only the speed or only the history. BD Meter does both: the live number on your taskbar, and a clear record of how much data you have used against your monthly limit. That matters on a capped plan, a mobile hotspot or a shared connection.

## Features

**See it**
- Live download and upload speed on the taskbar, next to the clock or anywhere you drag it (hold Ctrl)
- A live graph, a floating meter that stays on top, a hover pop-up and a details flyout

**Track it**
- Daily, weekly and monthly reports, with the apps that used the most data
- Per-app traffic and live connections (needs administrator rights, because Windows only shares these with admin apps)
- Count only one connection, for example your phone's hotspot

**Stay in control**
- Monthly and daily limits, a forecast for the billing period, a warning, and an optional automatic disconnect

**Make it yours**
- Light, dark or system theme, with a liquid-glass look
- Eight built-in Google fonts, and any colour for download and upload (the defaults are the green and red of the Bangladesh flag)
- English, বাংলা, Español, 中文 and Deutsch
- Tells you when a new version is out

<table>
<tr>
<td><img src="packaging/store-screenshots/dark-overview.png" alt="Overview, dark theme"></td>
<td><img src="packaging/store-screenshots/light-reports.png" alt="Reports"></td>
</tr>
<tr>
<td><img src="packaging/store-screenshots/dark-limits.png" alt="Limits and forecast"></td>
<td><img src="packaging/store-screenshots/light-settings.png" alt="Settings"></td>
</tr>
</table>

## Download

| Get | For |
|---|---|
| **Installer** `BDMeter-x.y.z-setup-win-x64.exe` | Normal install with a Start menu entry and an uninstaller. No administrator rights needed. |
| **Portable** `BDMeter-x.y.z-portable-win-x64.zip` | Unzip anywhere and run `BDMeter.exe`. Nothing is installed. |
| **Microsoft Store** | Automatic updates. Link coming once the listing is live. |

Get them from the [Releases page](https://github.com/bulbuljessore/BD-Meter/releases/latest). You don't need to install .NET; it is included.

> **SmartScreen:** Windows may say "Windows protected your PC" for a new app that is not code-signed yet. Choose **More info → Run anyway**. The Store version doesn't show this.

## How it fits next to similar tools

These are the usual choices, as they describe themselves and as reviews describe them. Check their own pages for current details.

| | Live speed on taskbar | Usage history and limits | Per-app usage | Free and open source |
|---|:-:|:-:|:-:|:-:|
| **BD Meter** | yes | yes, with forecast and disconnect | yes (admin mode) | yes |
| [TrafficMonitor](https://github.com/zhongyang219/TrafficMonitor) | yes | history statistics | not checked | yes |
| DU Meter | floating graph | reports | not checked | no |
| NetWorx | no | yes, data caps | not checked | no |
| GlassWire | no | yes | yes | free tier |

TrafficMonitor is a good choice if you also want CPU and memory in the same window; BD Meter only measures the network.

## Updates

The GitHub versions check once a day whether a newer release exists. If it does, a notice appears in the tray and at the bottom of the sidebar; click it to open the download page. Nothing is downloaded or installed without you. Turn it off in **Settings → General**. The Store version is updated by the Store.

## Admin mode

Windows only gives per-app traffic and live connections to programs running as administrator. In **Settings → General**, "Always start in admin mode" asks Windows for permission once and then starts BD Meter as administrator by itself. Everything else works without it.

## Privacy

No account, no ads, no tracking. Settings and usage history stay on your PC in `%AppData%\BDMeter`. The only network request BD Meter makes itself is the once-a-day update check to GitHub (GitHub versions only, can be turned off). See [PRIVACY.md](PRIVACY.md).

## Build it yourself

You need the [.NET 8 SDK](https://dotnet.microsoft.com/download). For the MSIX you also need the Windows 10/11 SDK, and for the installer [Inno Setup 6](https://jrsoftware.org/isinfo.php).

```powershell
dotnet build -c Release
.\build-release.ps1 -Version 1.0.0     # installer, zip and MSIX into .\release
```

## Publishing a new version

1. Add the changes to [CHANGELOG.md](CHANGELOG.md).
2. Run:
   ```powershell
   git tag v1.1.0
   git push origin v1.1.0
   ```
3. GitHub Actions builds the installer, zip and MSIX and publishes the release. People already using BD Meter see "Update available" within a day.

Before the first release, set your repository in [`UpdateCheck.cs`](UpdateCheck.cs) (`Repo = "bulbuljessore/BD-Meter"`).

## Contributing

Bug reports and ideas are welcome in [Issues](https://github.com/bulbuljessore/BD-Meter/issues). Pull requests too: keep changes small, and say what you tested.

## Licence

BD Meter is released under the [MIT licence](LICENSE).

The bundled fonts (Inter, Fira Sans, Manrope, Plus Jakarta Sans, DM Sans, Figtree, Poppins, Hind Siliguri) are under the SIL Open Font License 1.1; their licence files are in [`fonts`](fonts). In DM Sans the STAT table was removed so Windows reports the family name correctly, and in all fonts the unique ID string names BD Meter.

---

## বাংলায়

**BD Meter** হলো Windows 10 ও 11-এর জন্য একটি ফ্রি নেটওয়ার্ক স্পিড আর ডেটা ব্যবহারের মিটার। টাস্কবারে ডাউনলোড আর আপলোডের গতি দেখায়, কত ডেটা খরচ হলো তার হিসাব রাখে, আর মাসিক সীমা পার হওয়ার আগে সতর্ক করে। ডিফল্ট রং বাংলাদেশের পতাকা থেকে নেওয়া (সবুজ আর লাল); চাইলে যেকোনো রং বেছে নিতে পারবেন। অ্যাপের ভাষা বাংলা, English, Español, 中文, Deutsch।

**কী কী পাবেন**
- টাস্কবারে লাইভ গতি, ভাসমান মিটার আর লাইভ গ্রাফ
- দৈনিক, সাপ্তাহিক ও মাসিক রিপোর্ট, আর কোন অ্যাপ বেশি ডেটা খরচ করছে
- মাসিক ও দৈনিক সীমা, পূর্বাভাস, সতর্কবার্তা, আর চাইলে নিজে থেকে নেটওয়ার্ক বন্ধ
- শুধু হটস্পটের ডেটা গোনার সুবিধা (মোবাইল ডেটা বা শেয়ার করা সংযোগে কাজের)
- লাইট, ডার্ক বা সিস্টেম থিম, আর ৮টি ফন্ট

**কোনটা নামাবেন:** সাধারণভাবে ইনস্টল করতে `setup` ফাইল নিন (অ্যাডমিন অনুমতি লাগে না)। ইনস্টল না করে চালাতে `portable` zip খুলে `BDMeter.exe` চালান। নামাবেন [Releases](https://github.com/bulbuljessore/BD-Meter/releases/latest) পেজ থেকে।

**নতুন ভার্সন:** নতুন ভার্সন এলে অ্যাপ নিজেই ট্রেতে জানাবে। ক্লিক করলে ডাউনলোড পেজ খুলবে।

**অ্যাপভিত্তিক হিসাব:** কোন অ্যাপ কত ডেটা খরচ করছে তা দেখতে অ্যাডমিন অনুমতি লাগে, কারণ Windows এই তথ্য শুধু অ্যাডমিন অ্যাপকে দেয়।

**গোপনীয়তা:** BD Meter কোনো তথ্য সংগ্রহ বা বিক্রি করে না। সব তথ্য আপনার PC-তেই থাকে। শুধু দিনে একবার GitHub-এ নতুন ভার্সন আছে কিনা দেখে (বন্ধ করা যায়)।
