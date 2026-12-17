# BD Meter

A network speed and data usage meter for Windows 10 and 11. It shows your download and upload speed on the taskbar, keeps a record of how much data you use, and warns you before you go over your monthly limit.

The colours come from the Bangladesh flag (green and red), and you can change them to anything you like.

## What it does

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
- Light, dark or system theme, eight built-in Google fonts, any colour for download and upload
- English, বাংলা, Español, 中文 and Deutsch
- Tells you when a new version is out (see Updates)

## How it fits next to similar tools

Windows 11 has no built-in taskbar speed meter, so people use small utilities. These are the usual ones, as they describe themselves and as reviews describe them; check their own pages for current details.

| | Live speed on taskbar | Usage history and limits | Per-app usage | Free and open source |
|---|:-:|:-:|:-:|:-:|
| **BD Meter** | yes | yes, with forecast and disconnect | yes (admin mode) | yes |
| [TrafficMonitor](https://github.com/zhongyang219/TrafficMonitor) | yes | history statistics | not checked | yes |
| DU Meter | floating graph | reports | not checked | no |
| NetWorx | no | yes, data caps | not checked | no |
| GlassWire | no | yes | yes | free tier |

BD Meter is for people who want both: the live number on the taskbar and a clear record of how much data they have used against a monthly limit. That is useful on a capped plan, a hotspot or a shared connection. TrafficMonitor is a good choice if you also want CPU and memory in the same window; BD Meter only measures the network.

## Download

| File | For |
|---|---|
| `BDMeter-x.y.z-setup-win-x64.exe` | Normal install with a Start menu entry and an uninstaller. No admin rights needed. |
| `BDMeter-x.y.z-portable-win-x64.zip` | Unzip anywhere and run `BDMeter.exe`. Nothing is installed. |
| Microsoft Store | Automatic updates. Link coming once the listing is live. |

You don't need to install .NET; it is included.

Windows SmartScreen may warn about a new app that isn't code-signed yet. Choose **More info → Run anyway**. The Store version doesn't show this warning.

## Updates

The GitHub versions check once a day whether a newer release exists. If it does, a notice appears in the tray and at the bottom of the sidebar; click it to open the download page. Nothing is downloaded or installed without you. Turn it off in Settings → General. The Store version is updated by the Store.

## Contributing and releasing

Bug reports and ideas are welcome in Issues. To publish a version, change nothing in the code except `CHANGELOG.md`, then:

```powershell
git tag v1.1.0
git push origin v1.1.0
```

GitHub Actions builds the installer, zip and MSIX and publishes the release. Before the first release, set your repository name in `UpdateCheck.cs` (`Repo = "owner/bd-meter"`).

## Build it yourself

You need the .NET 8 SDK. For the MSIX you also need the Windows 10/11 SDK, and for the installer, Inno Setup 6.

```powershell
dotnet build -c Release
.\build-release.ps1 -Version 1.0.0
```

The files land in `release\`.

## Privacy

BD Meter has no account, no ads and no tracking. Your settings and usage history stay on your PC in `%AppData%\BDMeter`. The only network request it makes itself is the once-a-day update check to GitHub (GitHub versions only, can be turned off). See [PRIVACY.md](PRIVACY.md).

## Licence

BD Meter is released under the [MIT licence](LICENSE).

The bundled fonts (Inter, Fira Sans, Manrope, Plus Jakarta Sans, DM Sans, Figtree, Poppins, Hind Siliguri) are under the SIL Open Font License 1.1; their licence files are in `fonts\`. In DM Sans the STAT table was removed so Windows reports the family name correctly, and in all fonts the unique ID string names BD Meter.

---

## বাংলায়

BD Meter হলো Windows-এর জন্য একটি নেটওয়ার্ক স্পিড আর ডেটা ব্যবহারের মিটার। টাস্কবারে ডাউনলোড আর আপলোডের গতি দেখায়, কত ডেটা খরচ হলো তার হিসাব রাখে, আর মাসিক সীমা পার হওয়ার আগে সতর্ক করে। রং নেওয়া হয়েছে বাংলাদেশের পতাকা থেকে, তবে আপনি নিজের পছন্দমতো বদলাতে পারবেন।

**কোনটা নামাবেন:** সাধারণভাবে ইনস্টল করতে `setup` ফাইলটি নিন (অ্যাডমিন অনুমতি লাগে না)। ইনস্টল না করে চালাতে `portable` zip খুলে `BDMeter.exe` চালান। Microsoft Store থেকে নিলে আপডেট নিজে থেকেই আসবে।

**অ্যাপভিত্তিক হিসাব:** কোন অ্যাপ কত ডেটা খরচ করছে তা দেখতে অ্যাডমিন অনুমতি লাগে, কারণ Windows এই তথ্য শুধু অ্যাডমিন অ্যাপকে দেয়।

**গোপনীয়তা:** BD Meter কোথাও কিছু পাঠায় না। সব তথ্য আপনার PC-তেই থাকে।
