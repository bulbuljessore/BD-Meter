using System.Runtime.InteropServices;

namespace BDMeter;

/// <summary>
/// The app's languages. Text is written in English in the code; T() swaps it for the chosen language.
/// Anything without a translation simply stays in English.
/// </summary>
public static class Lang
{
    /// <summary>Codes in the same order as the translation columns.</summary>
    static readonly string[] Codes = { "bn", "es", "zh", "de" };
    public static readonly (string code, string name)[] Choices =
        { ("auto", "System default"), ("en", "English"), ("bn", "বাংলা"), ("es", "Español"), ("zh", "中文 (简体)"), ("de", "Deutsch") };

    public static string Current { get; private set; } = "en";
    static int _col = -1;

    [DllImport("kernel32.dll")] static extern ushort GetUserDefaultUILanguage();

    /// <summary>"auto" follows the Windows display language when we have it, otherwise English.</summary>
    public static void Set(string? code)
    {
        if (string.IsNullOrEmpty(code) || code == "auto")
        {
            int primary = 0;
            try { primary = GetUserDefaultUILanguage() & 0x3FF; } catch { }
            code = primary switch { 0x45 => "bn", 0x0A => "es", 0x04 => "zh", 0x07 => "de", _ => "en" };
        }
        Current = code;
        _col = Array.IndexOf(Codes, code);
    }

    public static string T(string en)
    {
        if (_col < 0 || en == null) return en!;
        return Table.TryGetValue(en, out var t) ? t[_col] : en;
    }

    public static string F(string en, params object[] args) => string.Format(T(en), args);

    /// <summary>Bangla and Chinese need fonts with those letters: use one when the chosen font is a Latin-only built-in one.</summary>
    public static string ScriptFont(string chosen)
    {
        bool builtInLatin = Array.IndexOf(FontManager.Bundled, chosen) >= 0 && chosen != "Hind Siliguri";
        if (Current == "bn" && (builtInLatin || chosen.StartsWith("Segoe UI"))) return "Hind Siliguri";
        if (Current == "zh" && (builtInLatin || chosen == "Hind Siliguri" || chosen.StartsWith("Segoe UI")) && FontManager.IsInstalled("Microsoft YaHei UI")) return "Microsoft YaHei UI";
        return chosen;
    }

    static readonly Dictionary<string, string[]> Table = new()
    {
        ["Overview"] = new[] { "সারসংক্ষেপ", "Resumen", "概览", "Übersicht" },
        ["Apps"] = new[] { "অ্যাপ", "Aplicaciones", "应用", "Apps" },
        ["Connections"] = new[] { "সংযোগ", "Conexiones", "连接", "Verbindungen" },
        ["Reports"] = new[] { "রিপোর্ট", "Informes", "报告", "Berichte" },
        ["Limits"] = new[] { "সীমা", "Límites", "流量限额", "Limits" },
        ["Settings"] = new[] { "সেটিংস", "Ajustes", "设置", "Einstellungen" },
        ["↓  DOWNLOAD"] = new[] { "↓  ডাউনলোড", "↓  DESCARGA", "↓  下载", "↓  DOWNLOAD" },
        ["↑  UPLOAD"] = new[] { "↑  আপলোড", "↑  SUBIDA", "↑  上传", "↑  UPLOAD" },
        ["TODAY"] = new[] { "আজ", "HOY", "今天", "HEUTE" },
        ["THIS PERIOD"] = new[] { "এই বিলিং সময়", "ESTE PERIODO", "本计费周期", "DIESER ZEITRAUM" },
        ["THIS SESSION"] = new[] { "এই সেশন", "ESTA SESIÓN", "本次会话", "DIESE SITZUNG" },
        ["LAN TODAY"] = new[] { "আজকের LAN", "LAN HOY", "今日局域网", "LAN HEUTE" },
        ["Area"] = new[] { "এরিয়া", "Área", "面积图", "Fläche" },
        ["Bars"] = new[] { "বার", "Barras", "柱状图", "Balken" },
        ["Together"] = new[] { "একসাথে", "Juntos", "合并", "Zusammen" },
        ["Separate"] = new[] { "আলাদা", "Separados", "分开", "Getrennt" },
        ["Turn on admin mode"] = new[] { "অ্যাডমিন মোড চালু করুন", "Activar modo administrador", "开启管理员模式", "Admin-Modus einschalten" },
        ["Per-app tracking is switched off in Settings."] = new[] { "সেটিংসে অ্যাপভিত্তিক হিসাব বন্ধ করা আছে।", "El seguimiento por aplicación está desactivado en Ajustes.", "已在设置中关闭按应用统计。", "Die Messung pro App ist in den Einstellungen ausgeschaltet." },
        ["Per-app details and connections need administrator rights."] = new[] { "অ্যাপভিত্তিক তথ্য আর সংযোগ দেখতে অ্যাডমিন অনুমতি লাগে।", "Los detalles por aplicación y las conexiones requieren permisos de administrador.", "查看各应用详情和连接需要管理员权限。", "Details pro App und Verbindungen brauchen Administratorrechte." },
        ["Tracking error: {0}"] = new[] { "হিসাব রাখতে সমস্যা: {0}", "Error de seguimiento: {0}", "统计出错：{0}", "Messfehler: {0}" },
        ["Show usage for:"] = new[] { "ব্যবহার দেখান:", "Mostrar uso de:", "显示用量：", "Verbrauch für:" },
        ["Last 24 hours"] = new[] { "গত ২৪ ঘণ্টা", "Últimas 24 horas", "最近 24 小时", "Letzte 24 Stunden" },
        ["Today"] = new[] { "আজ", "Hoy", "今天", "Heute" },
        ["Last 7 days"] = new[] { "গত ৭ দিন", "Últimos 7 días", "最近 7 天", "Letzte 7 Tage" },
        ["This billing period"] = new[] { "এই বিলিং সময়", "Este periodo de facturación", "本计费周期", "Dieser Abrechnungszeitraum" },
        ["Last 30 days"] = new[] { "গত ৩০ দিন", "Últimos 30 días", "最近 30 天", "Letzte 30 Tage" },
        ["Application"] = new[] { "অ্যাপ", "Aplicación", "应用", "Anwendung" },
        ["↓ Now"] = new[] { "↓ এখন", "↓ Ahora", "↓ 当前", "↓ Jetzt" },
        ["↑ Now"] = new[] { "↑ এখন", "↑ Ahora", "↑ 当前", "↑ Jetzt" },
        ["↓ Total"] = new[] { "↓ মোট", "↓ Total", "↓ 合计", "↓ Gesamt" },
        ["↑ Total"] = new[] { "↑ মোট", "↑ Total", "↑ 合计", "↑ Gesamt" },
        ["Show:"] = new[] { "দেখান:", "Mostrar:", "显示：", "Anzeigen:" },
        ["Active in the last 30 seconds"] = new[] { "গত ৩০ সেকেন্ডে সক্রিয়", "Activas en los últimos 30 segundos", "最近 30 秒内活动", "In den letzten 30 Sekunden aktiv" },
        ["Everything this session"] = new[] { "এই সেশনের সব", "Todo en esta sesión", "本次会话全部", "Alles in dieser Sitzung" },
        ["Remote server"] = new[] { "দূরের সার্ভার", "Servidor remoto", "远程服务器", "Server" },
        ["Port"] = new[] { "পোর্ট", "Puerto", "端口", "Port" },
        ["↓ Received"] = new[] { "↓ এসেছে", "↓ Recibido", "↓ 接收", "↓ Empfangen" },
        ["↑ Sent"] = new[] { "↑ গেছে", "↑ Enviado", "↑ 发送", "↑ Gesendet" },
        ["Last active"] = new[] { "শেষ সক্রিয়", "Última actividad", "最后活动", "Zuletzt aktiv" },
        ["Last 12 weeks"] = new[] { "গত ১২ সপ্তাহ", "Últimas 12 semanas", "最近 12 周", "Letzte 12 Wochen" },
        ["Last 12 months"] = new[] { "গত ১২ মাস", "Últimos 12 meses", "最近 12 个月", "Letzte 12 Monate" },
        ["↓  DOWNLOADED"] = new[] { "↓  ডাউনলোড হয়েছে", "↓  DESCARGADO", "↓  已下载", "↓  HERUNTERGELADEN" },
        ["↑  UPLOADED"] = new[] { "↑  আপলোড হয়েছে", "↑  SUBIDO", "↑  已上传", "↑  HOCHGELADEN" },
        ["AVERAGE"] = new[] { "গড়", "PROMEDIO", "平均", "DURCHSCHNITT" },
        ["BUSIEST"] = new[] { "সবচেয়ে বেশি", "DÍA CON MÁS USO", "用量最高", "SPITZENTAG" },
        ["Share"] = new[] { "ভাগ", "Proporción", "占比", "Anteil" },
        ["↓ Down"] = new[] { "↓ ডাউন", "↓ Bajada", "↓ 下载", "↓ Down" },
        ["↑ Up"] = new[] { "↑ আপ", "↑ Subida", "↑ 上传", "↑ Up" },
        ["Total"] = new[] { "মোট", "Total", "合计", "Gesamt" },
        ["Top apps"] = new[] { "শীর্ষ অ্যাপ", "Aplicaciones principales", "用量最多的应用", "Top-Apps" },
        ["per hour"] = new[] { "প্রতি ঘণ্টায়", "por hora", "每小时", "pro Stunde" },
        ["per day"] = new[] { "প্রতিদিন", "por día", "每天", "pro Tag" },
        ["per week"] = new[] { "প্রতি সপ্তাহে", "por semana", "每周", "pro Woche" },
        ["per month"] = new[] { "প্রতি মাসে", "por mes", "每月", "pro Monat" },
        ["Monthly limit"] = new[] { "মাসিক সীমা", "Límite mensual", "每月限额", "Monatslimit" },
        ["Monthly limit (GB, 0 = off)"] = new[] { "মাসিক সীমা (GB, 0 = বন্ধ)", "Límite mensual (GB, 0 = desactivado)", "每月限额（GB，0 = 关闭）", "Monatslimit (GB, 0 = aus)" },
        ["Billing period starts on day"] = new[] { "মাসের যে তারিখে বিলিং শুরু", "El periodo de facturación empieza el día", "计费周期开始日", "Abrechnung beginnt am Tag" },
        ["All connections"] = new[] { "সব সংযোগ", "Todas las conexiones", "所有连接", "Alle Verbindungen" },
        ["Count only data from"] = new[] { "শুধু এই সংযোগের ডেটা গুনুন", "Contar solo los datos de", "仅统计此连接的流量", "Nur Daten zählen von" },
        ["Pick your hotspot or mobile connection to count only its data. Everything else is still measured."] = new[] { "শুধু হটস্পট বা মোবাইল সংযোগের ডেটা গুনতে সেটি বেছে নিন। বাকি সবকিছুর হিসাবও রাখা হবে।", "Elige tu punto de acceso o conexión móvil para contar solo sus datos. Todo lo demás se sigue midiendo.", "选择你的热点或移动网络，只统计它的流量。其他流量仍会被记录。", "Wähle deinen Hotspot oder deine Mobilverbindung, um nur deren Daten zu zählen. Alles andere wird weiterhin gemessen." },
        ["Daily limit"] = new[] { "দৈনিক সীমা", "Límite diario", "每日限额", "Tageslimit" },
        ["Daily limit (GB, 0 = off)"] = new[] { "দৈনিক সীমা (GB, 0 = বন্ধ)", "Límite diario (GB, 0 = desactivado)", "每日限额（GB，0 = 关闭）", "Tageslimit (GB, 0 = aus)" },
        ["When a limit is reached"] = new[] { "সীমা পার হলে", "Al alcanzar un límite", "达到限额时", "Wenn ein Limit erreicht ist" },
        ["Show a notification"] = new[] { "নোটিফিকেশন দেখান", "Mostrar una notificación", "显示通知", "Benachrichtigung anzeigen" },
        ["Warn me early if I am on track to go over the monthly limit"] = new[] { "মাসিক সীমা পার হওয়ার দিকে গেলে আগেই জানান", "Avisarme antes si voy camino de superar el límite mensual", "预计将超出每月限额时提前提醒我", "Früh warnen, wenn ich das Monatslimit voraussichtlich überschreite" },
        ["Disconnect the network (with a 30-second warning, needs admin mode)"] = new[] { "নেটওয়ার্ক বন্ধ করে দিন (৩০ সেকেন্ড আগে সতর্ক করে, অ্যাডমিন মোড লাগে)", "Desconectar la red (con 30 segundos de aviso, requiere modo administrador)", "断开网络（提前 30 秒警告，需要管理员模式）", "Netzwerk trennen (30 Sekunden Vorwarnung, braucht Admin-Modus)" },
        ["Reconnect network now"] = new[] { "এখনই নেটওয়ার্ক আবার চালু করুন", "Reconectar la red ahora", "立即重新连接网络", "Netzwerk jetzt wieder verbinden" },
        ["Billing period {0} – {1}"] = new[] { "বিলিং সময় {0} – {1}", "Periodo de facturación {0} – {1}", "计费周期 {0} – {1}", "Abrechnungszeitraum {0} – {1}" },
        ["{0} days left"] = new[] { "আর {0} দিন বাকি", "quedan {0} días", "剩余 {0} 天", "noch {0} Tage" },
        ["1 day left"] = new[] { "আর ১ দিন বাকি", "queda 1 día", "剩余 1 天", "noch 1 Tag" },
        ["At this pace: about {0} by {1}"] = new[] { "এই হারে চললে {1} নাগাদ প্রায় {0}", "A este ritmo: unos {0} para el {1}", "按此速度：到 {1} 约 {0}", "Bei diesem Tempo: etwa {0} bis {1}" },
        ["may exceed your limit"] = new[] { "সীমা পার হতে পারে", "puede superar tu límite", "可能超出限额", "Limit wird evtl. überschritten" },
        ["on track"] = new[] { "সীমার মধ্যে আছে", "dentro del límite", "在限额内", "im Rahmen" },
        ["Set a monthly limit below to see your forecast."] = new[] { "পূর্বাভাস দেখতে নিচে মাসিক সীমা ঠিক করুন।", "Define un límite mensual abajo para ver tu previsión.", "在下方设置每月限额即可查看预测。", "Lege unten ein Monatslimit fest, um die Prognose zu sehen." },
        ["{0} of {1}"] = new[] { "{1}-এর মধ্যে {0}", "{0} de {1}", "{0} / {1}", "{0} von {1}" },
        ["{0} used"] = new[] { "{0} ব্যবহার হয়েছে", "{0} usados", "已用 {0}", "{0} verbraucht" },
        ["Appearance"] = new[] { "চেহারা", "Apariencia", "外观", "Darstellung" },
        ["Window theme"] = new[] { "উইন্ডোর থিম", "Tema de la ventana", "窗口主题", "Fensterdesign" },
        ["System default"] = new[] { "সিস্টেম অনুযায়ী", "Según el sistema", "跟随系统", "Wie System" },
        ["Light"] = new[] { "লাইট", "Claro", "浅色", "Hell" },
        ["Dark"] = new[] { "ডার্ক", "Oscuro", "深色", "Dunkel" },
        ["Font"] = new[] { "ফন্ট", "Fuente", "字体", "Schriftart" },
        ["Language"] = new[] { "ভাষা", "Idioma", "语言", "Sprache" },
        ["Inter, Fira Sans, Manrope, Plus Jakarta Sans, DM Sans, Figtree, Poppins and Hind Siliguri are Google fonts built into BD Meter. Fonts installed on your PC are listed after them."] = new[] { "Inter, Fira Sans, Manrope, Plus Jakarta Sans, DM Sans, Figtree, Poppins আর Hind Siliguri হলো BD Meter-এর ভেতরে থাকা Google ফন্ট। আপনার PC-তে ইনস্টল করা ফন্টগুলো এদের পরে আছে। বাংলা লেখা সুন্দর দেখাতে Hind Siliguri নিজে থেকেই ব্যবহার হয়।", "Inter, Fira Sans, Manrope, Plus Jakarta Sans, DM Sans, Figtree, Poppins y Hind Siliguri son fuentes de Google incluidas en BD Meter. Las fuentes instaladas en tu PC aparecen después.", "Inter、Fira Sans、Manrope、Plus Jakarta Sans、DM Sans、Figtree、Poppins 和 Hind Siliguri 是 BD Meter 内置的 Google 字体，电脑上已安装的字体列在其后。中文界面使用 Microsoft YaHei UI 显示。", "Inter, Fira Sans, Manrope, Plus Jakarta Sans, DM Sans, Figtree, Poppins und Hind Siliguri sind Google-Schriftarten, die in BD Meter enthalten sind. Auf deinem PC installierte Schriftarten folgen danach." },
        ["Taskbar"] = new[] { "টাস্কবার", "Barra de tareas", "任务栏", "Taskleiste" },
        ["Show speed on the taskbar"] = new[] { "টাস্কবারে গতি দেখান", "Mostrar la velocidad en la barra de tareas", "在任务栏显示网速", "Geschwindigkeit in der Taskleiste anzeigen" },
        ["Where to show it"] = new[] { "কোথায় দেখাবে", "Dónde mostrarla", "显示位置", "Position" },
        ["Next to the system tray"] = new[] { "সিস্টেম ট্রের পাশে", "Junto a la bandeja del sistema", "系统托盘旁", "Neben dem Infobereich" },
        ["Left end of the taskbar"] = new[] { "টাস্কবারের বাঁ দিকে", "Extremo izquierdo de la barra", "任务栏最左侧", "Linkes Ende der Taskleiste" },
        ["Middle of the taskbar"] = new[] { "টাস্কবারের মাঝখানে", "Centro de la barra", "任务栏中间", "Mitte der Taskleiste" },
        ["Hold Ctrl and drag the speed on the taskbar to put it anywhere you like."] = new[] { "Ctrl চেপে ধরে টাস্কবারের গতি টেনে যেখানে খুশি রাখুন।", "Mantén pulsado Ctrl y arrastra la velocidad en la barra de tareas para colocarla donde quieras.", "按住 Ctrl 拖动任务栏上的网速，可放到任意位置。", "Halte Strg gedrückt und ziehe die Anzeige in der Taskleiste an eine beliebige Stelle." },
        ["Reset position"] = new[] { "আগের জায়গায় ফেরান", "Restablecer posición", "恢复默认位置", "Position zurücksetzen" },
        ["Small"] = new[] { "ছোট", "Pequeño", "小", "Klein" },
        ["Medium"] = new[] { "মাঝারি", "Mediano", "中", "Mittel" },
        ["Large"] = new[] { "বড়", "Grande", "大", "Groß" },
        ["Extra large"] = new[] { "অনেক বড়", "Muy grande", "特大", "Sehr groß" },
        ["Text size"] = new[] { "লেখার আকার", "Tamaño del texto", "文字大小", "Textgröße" },
        ["Exact size (pt)"] = new[] { "নির্দিষ্ট আকার (pt)", "Tamaño exacto (pt)", "精确大小 (pt)", "Genaue Größe (pt)" },
        ["Bold numbers"] = new[] { "মোটা সংখ্যা", "Números en negrita", "数字加粗", "Fette Zahlen" },
        ["Text colour"] = new[] { "লেখার রং", "Color del texto", "文字颜色", "Textfarbe" },
        ["Auto"] = new[] { "স্বয়ংক্রিয়", "Automático", "自动", "Automatisch" },
        ["Move left / right (px)"] = new[] { "বাঁয়ে / ডানে সরান (px)", "Mover izquierda / derecha (px)", "左右移动 (px)", "Nach links / rechts (px)" },
        ["Move up / down (px)"] = new[] { "ওপরে / নিচে সরান (px)", "Mover arriba / abajo (px)", "上下移动 (px)", "Nach oben / unten (px)" },
        ["Show graph behind the text"] = new[] { "লেখার পেছনে গ্রাফ দেখান", "Mostrar gráfico detrás del texto", "在文字后显示图表", "Diagramm hinter dem Text zeigen" },
        ["Graph strength (%)"] = new[] { "গ্রাফ কতটা গাঢ় (%)", "Intensidad del gráfico (%)", "图表浓度 (%)", "Diagrammstärke (%)" },
        ["Graph length (seconds)"] = new[] { "গ্রাফের সময় (সেকেন্ড)", "Duración del gráfico (segundos)", "图表时长（秒）", "Diagrammlänge (Sekunden)" },
        ["Floating meter"] = new[] { "ভাসমান মিটার", "Medidor flotante", "悬浮窗", "Schwebende Anzeige" },
        ["Show a floating speed meter (stays on top, also over full-screen apps)"] = new[] { "ভাসমান গতি মিটার দেখান (সবার ওপরে থাকে, ফুল-স্ক্রিন অ্যাপের ওপরেও)", "Mostrar un medidor flotante (siempre visible, también sobre apps a pantalla completa)", "显示悬浮网速窗（始终置顶，全屏应用上方也可见）", "Schwebende Anzeige zeigen (immer im Vordergrund, auch über Vollbild-Apps)" },
        ["Opacity (%)"] = new[] { "কতটা দেখা যাবে (%)", "Opacidad (%)", "不透明度 (%)", "Deckkraft (%)" },
        ["Click-through (mouse clicks go to the window behind it)"] = new[] { "ক্লিক পার হয়ে যাবে (মাউস ক্লিক পেছনের উইন্ডোতে যাবে)", "Clic a través (los clics van a la ventana de detrás)", "鼠标穿透（点击会传到后面的窗口）", "Durchklicken (Klicks gehen an das Fenster dahinter)" },
        ["Live graph"] = new[] { "লাইভ গ্রাফ", "Gráfico en vivo", "实时图表", "Live-Diagramm" },
        ["Style"] = new[] { "ধরন", "Estilo", "样式", "Stil" },
        ["Show download and upload in separate graphs"] = new[] { "ডাউনলোড আর আপলোড আলাদা গ্রাফে দেখান", "Mostrar descarga y subida en gráficos separados", "下载和上传分开显示", "Download und Upload in getrennten Diagrammen zeigen" },
        ["Colours"] = new[] { "রং", "Colores", "颜色", "Farben" },
        ["Download colour"] = new[] { "ডাউনলোডের রং", "Color de descarga", "下载颜色", "Download-Farbe" },
        ["Upload colour"] = new[] { "আপলোডের রং", "Color de subida", "上传颜色", "Upload-Farbe" },
        ["Reset colours"] = new[] { "আগের রং ফেরান", "Restablecer colores", "恢复默认颜色", "Farben zurücksetzen" },
        ["Pick any colour you like. The default green and red come from the Bangladesh flag."] = new[] { "যেকোনো রং বেছে নিন। শুরুর সবুজ আর লাল রং বাংলাদেশের পতাকা থেকে নেওয়া।", "Elige el color que quieras. El verde y el rojo por defecto vienen de la bandera de Bangladés.", "可以选择任意颜色。默认的绿色和红色来自孟加拉国国旗。", "Wähle jede Farbe, die dir gefällt. Das Standard-Grün und -Rot stammen aus der Flagge von Bangladesch." },
        ["Units"] = new[] { "একক", "Unidades", "单位", "Einheiten" },
        ["Show speed as"] = new[] { "গতি দেখাবে", "Mostrar velocidad en", "网速单位", "Geschwindigkeit in" },
        ["Bits per second (kbps, Mbps)"] = new[] { "বিট প্রতি সেকেন্ড (kbps, Mbps)", "Bits por segundo (kbps, Mbps)", "比特每秒 (kbps, Mbps)", "Bit pro Sekunde (kbps, Mbps)" },
        ["Bytes per second (KB/s, MB/s)"] = new[] { "বাইট প্রতি সেকেন্ড (KB/s, MB/s)", "Bytes por segundo (KB/s, MB/s)", "字节每秒 (KB/s, MB/s)", "Byte pro Sekunde (KB/s, MB/s)" },
        ["Network"] = new[] { "নেটওয়ার্ক", "Red", "网络", "Netzwerk" },
        ["Network to measure"] = new[] { "কোন নেটওয়ার্ক মাপবে", "Red que se mide", "统计的网络", "Gemessenes Netzwerk" },
        ["Track traffic per app (needs admin mode)"] = new[] { "প্রতিটি অ্যাপের ডেটা আলাদা হিসাব করুন (অ্যাডমিন মোড লাগে)", "Seguir el tráfico por aplicación (requiere modo administrador)", "按应用统计流量（需要管理员模式）", "Datenverkehr pro App messen (braucht Admin-Modus)" },
        ["General"] = new[] { "সাধারণ", "General", "常规", "Allgemein" },
        ["Start BD Meter with Windows"] = new[] { "Windows চালু হলে BD Meter চালু করুন", "Iniciar BD Meter con Windows", "开机时启动 BD Meter", "BD Meter mit Windows starten" },
        ["Always start in admin mode, without prompts (needed for per-app details)"] = new[] { "সবসময় অ্যাডমিন মোডে চালু করুন, বারবার অনুমতি না চেয়ে (অ্যাপভিত্তিক তথ্যের জন্য দরকার)", "Iniciar siempre en modo administrador, sin avisos (necesario para los detalles por aplicación)", "始终以管理员模式启动，不再询问（按应用统计需要）", "Immer im Admin-Modus starten, ohne Nachfrage (nötig für Details pro App)" },
        ["Windows asks for permission once. After that BD Meter starts as administrator by itself."] = new[] { "Windows একবার অনুমতি চাইবে। এরপর BD Meter নিজেই অ্যাডমিন হিসেবে চালু হবে।", "Windows pide permiso una vez. Después, BD Meter se inicia como administrador por sí solo.", "Windows 只会询问一次权限，之后 BD Meter 会自动以管理员身份启动。", "Windows fragt einmal nach der Erlaubnis. Danach startet BD Meter von selbst als Administrator." },
        ["Admin mode: on"] = new[] { "অ্যাডমিন মোড: চালু", "Modo administrador: activado", "管理员模式：开", "Admin-Modus: an" },
        ["Admin mode: off"] = new[] { "অ্যাডমিন মোড: বন্ধ", "Modo administrador: desactivado", "管理员模式：关", "Admin-Modus: aus" },
        ["Needs admin mode"] = new[] { "অ্যাডমিন মোড লাগে", "Requiere modo administrador", "需要管理员模式", "Braucht Admin-Modus" },
        ["Dark taskbar"] = new[] { "ডার্ক টাস্কবার", "Barra oscura", "深色任务栏", "Dunkle Taskleiste" },
        ["Light taskbar"] = new[] { "লাইট টাস্কবার", "Barra clara", "浅色任务栏", "Helle Taskleiste" },
        ["USING THE NETWORK NOW"] = new[] { "এখন নেটওয়ার্ক ব্যবহার করছে", "USANDO LA RED AHORA", "正在使用网络", "NUTZEN GERADE DAS NETZ" },
        ["No app traffic right now"] = new[] { "এই মুহূর্তে কোনো অ্যাপ নেটওয়ার্ক ব্যবহার করছে না", "Ninguna aplicación usa la red ahora", "目前没有应用在使用网络", "Gerade nutzt keine App das Netzwerk" },
        ["Per-app details need administrator rights"] = new[] { "অ্যাপভিত্তিক তথ্যের জন্য অ্যাডমিন অনুমতি লাগে", "Los detalles por aplicación requieren permisos de administrador", "查看各应用详情需要管理员权限", "Details pro App brauchen Administratorrechte" },
        ["This period"] = new[] { "এই বিলিং সময়", "Este periodo", "本周期", "Dieser Zeitraum" },
        ["Apps & connections"] = new[] { "অ্যাপ ও সংযোগ", "Aplicaciones y conexiones", "应用和连接", "Apps und Verbindungen" },
        ["May exceed limit"] = new[] { "সীমা পার হতে পারে", "Puede superar el límite", "可能超出限额", "Limit evtl. überschritten" },
        ["On track"] = new[] { "সীমার মধ্যে", "Dentro del límite", "在限额内", "Im Rahmen" },
        ["about {0} by {1}"] = new[] { "{1} নাগাদ প্রায় {0}", "unos {0} para el {1}", "到 {1} 约 {0}", "etwa {0} bis {1}" },
        ["Others ({0})"] = new[] { "অন্যান্য ({0})", "Otras ({0})", "其他 ({0})", "Andere ({0})" },
        ["This month"] = new[] { "এই মাস", "Este mes", "本月", "Dieser Monat" },
        ["Open BD Meter"] = new[] { "BD Meter খুলুন", "Abrir BD Meter", "打开 BD Meter", "BD Meter öffnen" },
        ["Show floating meter"] = new[] { "ভাসমান মিটার দেখান", "Mostrar medidor flotante", "显示悬浮窗", "Schwebende Anzeige zeigen" },
        ["Reconnect network"] = new[] { "নেটওয়ার্ক আবার চালু করুন", "Reconectar la red", "重新连接网络", "Netzwerk wieder verbinden" },
        ["Exit"] = new[] { "বন্ধ করুন", "Salir", "退出", "Beenden" },
        ["You have used your daily limit of {0} GB."] = new[] { "আপনার {0} GB দৈনিক সীমা শেষ হয়েছে।", "Has usado tu límite diario de {0} GB.", "你已用完 {0} GB 的每日限额。", "Du hast dein Tageslimit von {0} GB verbraucht." },
        ["You have used your limit of {0} GB for this period."] = new[] { "এই বিলিং সময়ের {0} GB সীমা শেষ হয়েছে।", "Has usado tu límite de {0} GB de este periodo.", "你已用完本周期 {0} GB 的限额。", "Du hast dein Limit von {0} GB für diesen Zeitraum verbraucht." },
        ["At this pace you will use about {0} by {1}, over your {2} GB limit."] = new[] { "এই হারে চললে {1} নাগাদ প্রায় {0} খরচ হবে, যা আপনার {2} GB সীমার বেশি।", "A este ritmo usarás unos {0} para el {1}, por encima de tu límite de {2} GB.", "按此速度，到 {1} 你将使用约 {0}，超出 {2} GB 的限额。", "Bei diesem Tempo verbrauchst du bis {1} etwa {0}, mehr als dein Limit von {2} GB." },
        ["Cannot disconnect: turn on admin mode first."] = new[] { "নেটওয়ার্ক বন্ধ করা যায়নি: আগে অ্যাডমিন মোড চালু করুন।", "No se puede desconectar: activa primero el modo administrador.", "无法断开网络：请先开启管理员模式。", "Trennen nicht möglich: Schalte zuerst den Admin-Modus ein." },
        ["Cancel"] = new[] { "বাতিল", "Cancelar", "取消", "Abbrechen" },
        ["Cut now"] = new[] { "এখনই বন্ধ করুন", "Cortar ahora", "立即断开", "Jetzt trennen" },
        ["The network will be disconnected in {0} s."] = new[] { "{0} সেকেন্ড পরে নেটওয়ার্ক বন্ধ হয়ে যাবে।", "La red se desconectará en {0} s.", "网络将在 {0} 秒后断开。", "Das Netzwerk wird in {0} s getrennt." },
        ["Windows decides which apps start with it. Turn BD Meter on or off in Startup apps."] = new[] { "Windows চালু হলে কোন অ্যাপ চালু হবে তা Windows ঠিক করে। Startup apps-এ গিয়ে BD Meter চালু বা বন্ধ করুন।", "Windows decide qué aplicaciones se inician con él. Activa o desactiva BD Meter en Aplicaciones de inicio.", "由 Windows 决定哪些应用随系统启动。请在“启动应用”中开启或关闭 BD Meter。", "Windows legt fest, welche Apps mitstarten. Schalte BD Meter unter Autostart-Apps ein oder aus." },
        ["Open Startup apps"] = new[] { "Startup apps খুলুন", "Abrir aplicaciones de inicio", "打开启动应用", "Autostart-Apps öffnen" },
        ["Per-app details need administrator rights. Use the button at the top of the Apps page; Windows asks each time."] = new[] { "অ্যাপভিত্তিক তথ্যের জন্য অ্যাডমিন অনুমতি লাগে। অ্যাপ পেজের ওপরের বোতামটি ব্যবহার করুন; Windows প্রতিবার অনুমতি চাইবে।", "Los detalles por aplicación requieren permisos de administrador. Usa el botón de la parte superior de la página Aplicaciones; Windows lo pedirá cada vez.", "按应用统计需要管理员权限。请使用“应用”页顶部的按钮，Windows 每次都会询问。", "Details pro App brauchen Administratorrechte. Nutze die Schaltfläche oben auf der Seite Apps; Windows fragt jedes Mal." },
        ["Update available: version {0}. Click to download."] = new[] { "নতুন ভার্সন {0} এসেছে। ডাউনলোড করতে ক্লিক করুন।", "Hay una versión nueva: {0}. Haz clic para descargarla.", "有新版本 {0}。点击下载。", "Neue Version {0} verfügbar. Zum Herunterladen klicken." },
        ["Tell me when a new version is available"] = new[] { "নতুন ভার্সন এলে জানান", "Avisarme cuando haya una versión nueva", "有新版本时通知我", "Bei neuer Version benachrichtigen" },
        ["You have version {0}. Checking asks GitHub once a day; nothing else is sent."] = new[] { "আপনার ভার্সন {0}। দিনে একবার GitHub-কে জিজ্ঞেস করা হয়; আর কিছু পাঠানো হয় না।", "Tienes la versión {0}. Se consulta a GitHub una vez al día; no se envía nada más.", "当前版本 {0}。每天向 GitHub 查询一次，不发送其他信息。", "Du hast Version {0}. Es wird einmal täglich bei GitHub nachgefragt; sonst wird nichts gesendet." },
    };
}
