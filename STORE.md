# BD Meter: GitHub আর Microsoft Store-এ প্রকাশ করার নিয়ম

## কোন পথে কী যাচ্ছে

| কোথায় | ফাইল | কেন |
|---|---|---|
| Microsoft Store | `BDMeter-x.y.z-x64.msix` | Store নিজেই প্যাকেজ সাইন করে, তাই SmartScreen সতর্কবার্তা আসে না; আপডেট নিজে থেকে যায়; ইনস্টল-আনইনস্টল পরিষ্কার। |
| GitHub Releases | `BDMeter-x.y.z-setup-win-x64.exe` | যারা Store ব্যবহার করে না তাদের জন্য সাধারণ ইনস্টলার। শুধু বর্তমান ইউজারের জন্য ইনস্টল হয়, অ্যাডমিন অনুমতি লাগে না। |
| GitHub Releases | `BDMeter-x.y.z-portable-win-x64.zip` | ইনস্টল ছাড়া চালানোর জন্য। |

তিনটাই একটা কমান্ডে তৈরি হয়:

```powershell
.\build-release.ps1 -Version 1.0.0
```

ফাইলগুলো `release\` ফোল্ডারে আসে। ইনস্টলারের জন্য PC-তে Inno Setup 6 থাকতে হবে (ফ্রি)। না থাকলে zip আর MSIX তবুও তৈরি হয়।

.NET অ্যাপের ভেতরেই দেওয়া আছে, তাই ইউজারকে আলাদা করে কিছু ইনস্টল করতে হবে না। এজন্য ফাইলের আকার প্রায় ৬৫ MB।

## GitHub

1. GitHub-এ একটা নতুন public repository খুলুন, যেমন `bd-meter`।
2. এই ফোল্ডারটা (`DHKMeter`) push করুন। `.gitignore` আগেই আছে, তাই `bin`, `obj`, `release`, `dist-*` যাবে না।
3. **Releases → Draft a new release**, ট্যাগ `v1.0.0` দিন, তারপর `release\` থেকে setup, zip আর msix তিনটা ফাইল আপলোড করুন।
4. `LICENSE` ফাইলে "BD Meter contributors"-এর জায়গায় চাইলে নিজের নাম দিন।

**SmartScreen:** কোড-সাইনিং সার্টিফিকেট ছাড়া GitHub থেকে নামানো setup চালালে Windows "Windows protected your PC" দেখাতে পারে। ইউজার **More info → Run anyway** চাপলে চলবে। এটা দূর করতে কোড-সাইনিং সার্টিফিকেট লাগে, যেটার খরচ আছে। শুরুতে দরকার নেই; Store ভার্সনে এই সমস্যা নেই।

## Microsoft Store

1. **ডেভেলপার অ্যাকাউন্ট:** https://storedeveloper.microsoft.com থেকে Individual হিসেবে রেজিস্টার করুন। আগে এককালীন একটা ছোট ফি ছিল; ২০২৫ সালে Microsoft ব্যক্তিগত ডেভেলপারদের জন্য রেজিস্ট্রেশন ফ্রি করার কথা জানিয়েছে। রেজিস্ট্রেশনের পেজে যা দেখায় সেটাই ঠিক ধরবেন।
2. **নাম রিজার্ভ:** Partner Center → Apps and games → New product → **MSIX or PWA app**, নাম দিন `BD Meter`। নামটা অন্য কেউ নিয়ে থাকলে যেমন `BD Meter - Network Speed` দিন।
3. **Identity কপি করুন:** Product management → **Product identity** থেকে তিনটা মান নিন: `Package/Identity/Name`, `Package/Identity/Publisher`, `Package/Properties/PublisherDisplayName`।
4. **Store-এর প্যাকেজ বানান:**
   ```powershell
   .\build-release.ps1 -Version 1.0.0 -IdentityName "<Name>" -Publisher "<Publisher>" -PublisherDisplay "<PublisherDisplayName>"
   ```
5. **Submission পূরণ করুন:**
   - **Pricing:** Free, সব দেশ।
   - **Properties:** Category *Utilities & tools*। Privacy policy URL হিসেবে GitHub-এ রাখা `PRIVACY.md`-এর লিংক দিন।
   - **Age ratings:** প্রশ্নগুলোর উত্তর দিন (কোনো আপত্তিকর কনটেন্ট নেই, ইউজারের মধ্যে যোগাযোগ নেই)।
   - **Packages:** `release\BDMeter-1.0.0-x64.msix` আপলোড করুন।
   - **Store listing:** নিচের লেখা আর `packaging\store-screenshots\` থেকে ছবি (১৬১৬×৯৩৯, Store-এর নিয়ম অনুযায়ী ১৩৬৬×৭৬৮-এর বেশি)।
   - **Submission options → restricted capabilities:** নিচের ব্যাখ্যাটা দিন।
6. **Submit.** Microsoft পরীক্ষা করে; সাধারণত কয়েক দিন লাগে।

### Restricted capability-র ব্যাখ্যা (কপি করে দিন)

> **runFullTrust:** BD Meter is a Win32 desktop app (WinForms). It reads network adapter counters and shows a meter on the taskbar.
>
> **allowElevation:** Per-app traffic and the live connections list use Windows kernel network events (ETW), which Windows only provides to processes running as administrator. BD Meter asks for elevation only when the user presses "Turn on admin mode" on the Apps page; everything else works without it. No data leaves the PC.

`allowElevation` একটা restricted capability। Microsoft এটা মঞ্জুর না-ও করতে পারে। না করলে manifest থেকে ওই লাইন সরিয়ে আবার জমা দিলেই হবে। তখন Store ভার্সনে গতি, রিপোর্ট আর সীমা সব চলবে, শুধু অ্যাপভিত্তিক হিসাব থাকবে না (GitHub ভার্সনে থাকবে)।

### Store ভার্সনে যা আলাদা

- **Windows চালু হলে চালু হওয়া:** Store অ্যাপে এটা Windows নিজে নিয়ন্ত্রণ করে (Settings → Apps → Startup)। সেটিংসে "Open Startup apps" বোতাম আছে। Windows-এ সাইন-ইনের পরপরই চালু হলে BD Meter জানালা না খুলে সরাসরি ট্রেতে চলে যায়।
- **অ্যাডমিন মোড:** scheduled task Store অ্যাপের সাথে চলে না। তাই অ্যাপ পেজের বোতাম চাপলে BD Meter অ্যাডমিন হিসেবে আবার চালু হয়, আর Windows প্রতিবার অনুমতি চায়।
- সেটিংস আর হিসাব অ্যাপের নিজস্ব ফোল্ডারে থাকে; আনইনস্টল করলে মুছে যায়।

## Store listing-এর লেখা

**Short description (English):**
See your internet speed on the taskbar and keep your data use under control.

**Description (English):**
BD Meter shows your download and upload speed right on the Windows taskbar and keeps an honest record of how much data you use.

• Live speed on the taskbar, a live graph and an optional floating meter
• Daily, weekly and monthly reports, with the apps that used the most data
• Monthly and daily limits with a forecast, a warning and an optional disconnect
• Count only one connection, such as your phone's hotspot
• Light, dark or system theme, built-in Google fonts and your own colours
• English, বাংলা, Español, 中文 and Deutsch

Per-app usage and live connections need administrator rights, because Windows only shares that information with admin apps.
BD Meter keeps everything on your PC. No account, no ads, no tracking.

**Features (Store-এর আলাদা ঘর):** Live speed on the taskbar · Data usage reports · Monthly and daily limits · Per-app usage · Light and dark themes · 5 languages

**Keywords:** network meter, internet speed, data usage, bandwidth monitor, taskbar speed, data limit, hotspot

**বাংলা listing (চাইলে bn-BD ভাষায় যোগ করুন):**
BD Meter টাস্কবারেই আপনার ইন্টারনেটের ডাউনলোড আর আপলোডের গতি দেখায়, আর কত ডেটা খরচ হলো তার সঠিক হিসাব রাখে। দৈনিক, সাপ্তাহিক আর মাসিক রিপোর্ট, কোন অ্যাপ বেশি ডেটা খরচ করছে, মাসিক সীমা আর পূর্বাভাস, সীমা পার হওয়ার আগে সতর্কবার্তা, শুধু হটস্পটের ডেটা গোনার সুবিধা, লাইট/ডার্ক থিম, আর নিজের পছন্দের রং। সব তথ্য আপনার PC-তেই থাকে।
