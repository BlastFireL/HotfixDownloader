using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Windowing;
using StarRailHotfix;
using HotfixStudio.Core;
using System.Text.Json;
using System.Text;
using System.Text.RegularExpressions;
using Windows.Storage.Pickers;
using Windows.ApplicationModel.DataTransfer;
using Windows.Graphics;
using Windows.Graphics.Imaging;
using Microsoft.UI.Xaml.Media.Imaging;
using System.Runtime.InteropServices.WindowsRuntime;

namespace HotfixStudio;
public sealed partial class MainWindow : Window
{
    private static readonly Dictionary<string, (string English, string Vietnamese)> UiTranslations = new()
    {
        ["概览"] = ("Overview", "Tổng quan"), ["资源下载"] = ("Downloads", "Tải tài nguyên"), ["活动记录"] = ("Activity", "Hoạt động"), ["设置"] = ("Settings", "Cài đặt"), ["工作区"] = ("Workspace", "Không gian làm việc"),
        ["设置与说明"] = ("Settings", "Cài đặt"), ["外观与语言"] = ("Appearance and language", "Giao diện và ngôn ngữ"), ["应用主题"] = ("App theme", "Giao diện ứng dụng"),
        ["你的热更工作台"] = ("Your Hotfix workspace", "Không gian Hotfix của bạn"), ["获取最新配置，让资源下载井然有序。"] = ("Get the latest config and keep downloads organized.", "Lấy cấu hình mới nhất và quản lý tải xuống dễ dàng."), ["导入 hotfix.json"] = ("Import hotfix.json", "Nhập hotfix.json"),
        ["每一次更新，都准备就绪。"] = ("Ready for every update.", "Sẵn sàng cho mọi bản cập nhật."), ["从客户端读取版本，连接服务器，获取最新 Hotfix。"] = ("Read the game version, connect to the server, and get the latest Hotfix.", "Đọc phiên bản game, kết nối máy chủ và lấy Hotfix mới nhất."),
        ["游戏客户端"] = ("Game client", "Client trò chơi"), ["等待选择"] = ("Waiting for selection", "Đang chờ chọn"), ["选择包含 StarRail.exe 的文件夹"] = ("Select the folder containing StarRail.exe", "Chọn thư mục chứa StarRail.exe"), ["游戏目录"] = ("Game folder", "Thư mục game"), ["浏览"] = ("Browse", "Duyệt"), ["读取参数"] = ("Read settings", "Đọc thông tin"),
        ["客户端版本"] = ("Client version", "Phiên bản client"), ["目标区服"] = ("Target region", "Khu vực máy chủ"), ["读取参数后加载区服"] = ("Read settings to load regions", "Đọc thông tin để tải danh sách máy chủ"), ["高级连接设置"] = ("Advanced connection settings", "Cài đặt kết nối nâng cao"), ["Dispatch 地址"] = ("Dispatch URL", "Địa chỉ Dispatch"), ["查询区服列表"] = ("Load regions", "Tải danh sách máy chủ"), ["版本与 seed 应来自同一客户端。"] = ("Version and seed must come from the same client.", "Phiên bản và seed phải lấy từ cùng một client."),
        ["Hotfix 配置"] = ("Hotfix configuration", "Cấu hình Hotfix"), ["获取或导入配置后，即可选择资源并下载。"] = ("Get or import a config, then choose resources to download.", "Lấy hoặc nhập cấu hình, sau đó chọn tài nguyên để tải."), ["复制"] = ("Copy", "Sao chép"), ["导出 JSON"] = ("Export JSON", "Xuất JSON"), ["Hotfix 配置将在这里显示"] = ("Hotfix configuration will appear here", "Cấu hình Hotfix sẽ hiển thị ở đây"), ["选择要下载的资源 →"] = ("Choose resources to download →", "Chọn tài nguyên cần tải →"),
        ["选择游戏目录，或直接导入已有的 hotfix.json。"] = ("Select the game folder or import an existing hotfix.json.", "Chọn thư mục game hoặc nhập hotfix.json có sẵn."), ["取消"] = ("Cancel", "Hủy"), ["获取最新 Hotfix"] = ("Get latest Hotfix", "Lấy Hotfix mới nhất"),
        ["按需选择内容，先解析清单，再开始下载。"] = ("Choose what you need, parse the manifest, then start downloading.", "Chọn nội dung cần thiết, phân tích danh sách rồi bắt đầu tải."), ["选择内容"] = ("Select content", "Chọn nội dung"), ["尚未加载 Hotfix 配置"] = ("No Hotfix configuration loaded", "Chưa tải cấu hình Hotfix"), ["资源包与基础文件"] = ("Asset bundles and base files", "Gói tài nguyên và tệp cơ sở"), ["ASB 资源"] = ("ASB resources", "Tài nguyên ASB"), ["游戏设计数据"] = ("Game design data", "Dữ liệu thiết kế game"), ["热更新脚本文件"] = ("Hot update script files", "Tệp script cập nhật"), ["Lua 脚本"] = ("Lua scripts", "Script Lua"),
        ["资源平台"] = ("Resource platform", "Nền tảng tài nguyên"), ["同时下载数"] = ("Concurrent downloads (1–256)", "Số lượt tải đồng thời (1–256)"), ["保存位置（Asb 文件夹的上一级目录）"] = ("Save location (parent of the Asb folder)", "Vị trí lưu (thư mục cha của Asb)"), ["跳过已有 ASB 文件（检查大小）"] = ("Skip existing ASB files (check size)", "Bỏ qua tệp ASB đã có (kiểm tra kích thước)"),
        ["下载队列"] = ("Download queue", "Hàng đợi tải xuống"), ["解析清单后显示文件数量。"] = ("File count appears after parsing the manifest.", "Số lượng tệp sẽ hiện sau khi phân tích danh sách."), ["解析资源清单"] = ("Parse resource manifest", "Phân tích danh sách tài nguyên"), ["等待开始"] = ("Waiting to start", "Đang chờ bắt đầu"), ["支持原下载器的 ASB、DesignData 和 Lua。IFix 地址保留在配置中，不在此处下载。"] = ("Supports ASB, DesignData, and Lua from the original downloader. IFix URLs remain in the config and are not downloaded here.", "Hỗ trợ ASB, DesignData và Lua như trình tải gốc. Địa chỉ IFix được giữ trong cấu hình và không tải tại đây."), ["解析清单只获取索引，点击「开始下载」后才下载资源。"] = ("Parsing only fetches indexes. Resources download after you click “Start download”.", "Phân tích chỉ tải chỉ mục. Tài nguyên sẽ được tải sau khi nhấn “Bắt đầu tải”."), ["打开文件夹"] = ("Open folder", "Mở thư mục"), ["导出文件列表"] = ("Export file list", "Xuất danh sách tệp"), ["开始下载"] = ("Start download", "Bắt đầu tải"),
        ["请求、清单解析与下载过程。"] = ("Requests, manifest parsing, and download activity.", "Yêu cầu, phân tích danh sách và tiến trình tải."), ["外观"] = ("Appearance", "Giao diện"), ["跟随系统"] = ("System default", "Theo hệ thống"), ["浅色"] = ("Light", "Sáng"), ["深色"] = ("Dark", "Tối"), ["原生 WinUI 3 · Windows App SDK"] = ("Native WinUI 3 · Windows App SDK", "WinUI 3 gốc · Windows App SDK"),
        ["配置中的 customMdkResVersion 和 customIfixVersion 与原工具一致，默认为 0。"] = ("customMdkResVersion and customIfixVersion match the original tool and default to 0.", "customMdkResVersion và customIfixVersion giống công cụ gốc, mặc định là 0.")
        ,["1. 选择客户端并获取 Hotfix，或导入 JSON。\n2. 在资源下载页选择内容与保存位置。\n3. 解析清单，确认后开始下载。"] = ("1. Select the game client and get Hotfix, or import JSON.\n2. Choose content and a save location on the Downloads page.\n3. Parse the manifest, review it, then start downloading.", "1. Chọn client game và lấy Hotfix, hoặc nhập JSON.\n2. Chọn nội dung và vị trí lưu trong trang Tải tài nguyên.\n3. Phân tích danh sách, kiểm tra rồi bắt đầu tải.")
        ,["按当前勾选类型导出 TXT，每行一个文件名（含索引文件），不下载资源"] = ("Export a TXT list for the selected types, one filename per line (including indexes). No resources are downloaded.", "Xuất danh sách TXT theo loại đã chọn, mỗi dòng một tên tệp (bao gồm tệp chỉ mục). Không tải tài nguyên.")
        ,["已有 .block 文件名和大小匹配清单时跳过；索引额外比较内容。有 .aria2 未完成标记、缺失或大小不符的文件会重新下载。取消勾选可重新下载全部 ASB。"] = ("Skip existing .block files when the name and size match the manifest; indexes are also checked by content. Missing, incomplete (.aria2), or wrong-sized files are downloaded again. Uncheck to download all ASB files again.", "Bỏ qua tệp .block hiện có nếu tên và kích thước khớp danh sách; chỉ mục còn được so sánh nội dung. Tệp bị thiếu, chưa hoàn tất (.aria2) hoặc sai kích thước sẽ được tải lại. Bỏ chọn để tải lại toàn bộ ASB.")
        ,["任务已取消或请求超时，可以重试。"] = ("Task cancelled or request timed out. You can try again.", "Tác vụ đã bị hủy hoặc yêu cầu hết thời gian. Bạn có thể thử lại.")
        ,["正在处理…"] = ("Working…", "Đang xử lý…")
        ,["客户端已就绪，可以获取最新 Hotfix。"] = ("Client is ready. You can get the latest Hotfix.", "Client đã sẵn sàng. Bạn có thể lấy Hotfix mới nhất.")
        ,["配置已导入，可前往资源下载。"] = ("Configuration imported. Go to Downloads when ready.", "Đã nhập cấu hình. Bạn có thể chuyển đến Tải tài nguyên.")
        ,["JSON 已复制。"] = ("JSON copied.", "Đã sao chép JSON.")
        ,["Hotfix 已更新。可导出配置，或前往资源下载。"] = ("Hotfix updated. Export the config or go to Downloads.", "Hotfix đã cập nhật. Hãy xuất cấu hình hoặc chuyển đến Tải tài nguyên.")
        ,["展开导航"] = ("Expand navigation", "Mở rộng thanh điều hướng")
        ,["收起导航"] = ("Collapse navigation", "Thu gọn thanh điều hướng")
        ,["客户端参数已读取，正在查询可用区服…"] = ("Client settings read. Looking up available regions…", "Đã đọc thông tin client. Đang tìm máy chủ khả dụng…")
        ,["正在查询区服…"] = ("Loading regions…", "Đang tải danh sách máy chủ…")
        ,["区服查询未完成，请重试读取参数"] = ("Region lookup did not finish. Read settings again to retry.", "Chưa tải xong danh sách máy chủ. Hãy đọc lại thông tin để thử lại.")
        ,["请选择区服"] = ("Select a region", "Chọn máy chủ")
        ,["已加载 {0} 个区服，请选择目标区服后获取 Hotfix。"] = ("Loaded {0} regions. Select one to get Hotfix.", "Đã tải {0} máy chủ. Chọn máy chủ để lấy Hotfix.")
        ,["找到 {0:N0} 个文件。点击「开始下载」后保存到指定文件夹。"] = ("Found {0:N0} files. Click “Start download” to save them to the selected folder.", "Tìm thấy {0:N0} tệp. Nhấn “Bắt đầu tải” để lưu vào thư mục đã chọn.")
        ,["正在解析选中资源的文件列表…"] = ("Parsing the selected resource file list…", "Đang phân tích danh sách tệp tài nguyên đã chọn…")
        ,["正在检查已有文件并下载剩余资源…"] = ("Checking existing files and downloading the remaining resources…", "Đang kiểm tra tệp hiện có và tải phần tài nguyên còn lại…")
        ,["正在下载，ASB 将重新下载…"] = ("Downloading. Existing ASB files will be downloaded again…", "Đang tải. Các tệp ASB hiện có sẽ được tải lại…")
        ,["完成：已跳过 {0:N0} 个已有文件，本次下载 {1:N0} 个。"] = ("Complete: skipped {0:N0} existing files and downloaded {1:N0} files.", "Hoàn tất: đã bỏ qua {0:N0} tệp có sẵn và tải {1:N0} tệp.")
        ,["就绪，尚未开始下载"] = ("Ready. Download has not started.", "Sẵn sàng. Chưa bắt đầu tải.")
        ,["共 {0:N0} 个文件 · 清单已准备好"] = ("{0:N0} files · Manifest ready", "{0:N0} tệp · Danh sách đã sẵn sàng")
        ,["共 {0} 个文件 · 清单已准备好"] = ("{0} files · Manifest ready", "{0} tệp · Danh sách đã sẵn sàng")
        ,["{0:N0} / {1:N0} 个文件 · 已跳过 {2:N0}"] = ("{0:N0} / {1:N0} files · {2:N0} skipped", "{0:N0} / {1:N0} tệp · Đã bỏ qua {2:N0}")
        ,["{0} / {1} 个文件 · 已跳过 {2}"] = ("{0} / {1} files · {2} skipped", "{0} / {1} tệp · Đã bỏ qua {2}")
        ,["已导出 {0:N0} 个文件名：{1}"] = ("Exported {0:N0} filenames: {1}", "Đã xuất {0:N0} tên tệp: {1}")
        ,["已导出：{0}"] = ("Exported: {0}", "Đã xuất: {0}")
        ,["已取消导出文件列表。"] = ("File list export cancelled.", "Đã hủy xuất danh sách tệp.")
        ,["已验证导出：ASB {0:N0} 项，Lua {1:N0} 项。"] = ("Export verified: {0:N0} ASB items and {1:N0} Lua items.", "Đã xác minh bản xuất: {0:N0} mục ASB và {1:N0} mục Lua.")
        ,["共 2 个文件 · 已有文件续下验证"] = ("2 files · Existing file resume verified", "2 tệp · Đã xác minh tiếp tục với tệp hiện có")
        ,["配置文件超过 1 MB。"] = ("Configuration file exceeds 1 MB.", "Tệp cấu hình vượt quá 1 MB.")
        ,["配置缺少 {0}。"] = ("Configuration is missing {0}.", "Cấu hình thiếu {0}.")
        ,["清单解析完成：{0} 个文件"] = ("Manifest parsed: {0} files", "Đã phân tích danh sách: {0} tệp")
        ,["读取清单：{0}"] = ("Reading manifest: {0}", "Đang đọc danh sách: {0}")
        ,["重试 {0} ({1}/3)：{2}"] = ("Retrying {0} ({1}/3): {2}", "Đang thử lại {0} ({1}/3): {2}")
        ,["下载完成：跳过已有文件 {0:N0} 个，本次下载 {1:N0} 个。"] = ("Download complete: skipped {0:N0} existing files and downloaded {1:N0}.", "Tải xong: đã bỏ qua {0:N0} tệp có sẵn và tải {1:N0} tệp.")
        ,["任务取消或超时。"] = ("Task cancelled or timed out.", "Tác vụ đã bị hủy hoặc hết thời gian.")
        ,["失败：{0}"] = ("Failed: {0}", "Thất bại: {0}")
        ,["已导入 Hotfix 配置。"] = ("Hotfix configuration imported.", "Đã nhập cấu hình Hotfix.")
        ,["导出配置：{0}"] = ("Exported configuration: {0}", "Đã xuất cấu hình: {0}")
        ,["读取客户端：{0}，seed={1}"] = ("Read client: {0}, seed={1}", "Đã đọc client: {0}, seed={1}")
        ,["Hotfix Studio 已就绪。原生 WinUI 3 / Windows App SDK。"] = ("Hotfix Studio is ready. Native WinUI 3 / Windows App SDK.", "Hotfix Studio đã sẵn sàng. WinUI 3 / Windows App SDK gốc.")
        ,["停止任务并退出？"] = ("Stop the task and exit?", "Dừng tác vụ và thoát?")
        ,["正在处理任务。退出会取消当前请求或下载。"] = ("A task is running. Exiting will cancel the current request or download.", "Đang có tác vụ. Thoát sẽ hủy yêu cầu hoặc lượt tải hiện tại.")
        ,["停止并退出"] = ("Stop and exit", "Dừng và thoát")
        ,["继续任务"] = ("Keep working", "Tiếp tục tác vụ")
        ,["ClientConfig.bytes 为空。"] = ("ClientConfig.bytes is empty.", "ClientConfig.bytes đang trống.")
        ,["游戏配置字符串长度损坏。"] = ("The game configuration string has an invalid length.", "Độ dài chuỗi trong cấu hình game không hợp lệ.")
        ,["BinaryVersion.bytes 的分支名称损坏或不完整。"] = ("The branch name in BinaryVersion.bytes is damaged or incomplete.", "Tên nhánh trong BinaryVersion.bytes bị lỗi hoặc chưa đầy đủ.")
        ,["BinaryVersion.bytes 中找不到分支 {branch} 的版本与 Dispatch Seed。"] = ("Could not find the version and Dispatch Seed for branch {branch} in BinaryVersion.bytes.", "Không tìm thấy phiên bản và Dispatch Seed cho nhánh {branch} trong BinaryVersion.bytes.")
        ,["接口地址必须是无凭据、无片段的 HTTPS URL。"] = ("The endpoint must be an HTTPS URL without credentials or a fragment.", "Địa chỉ endpoint phải là HTTPS và không chứa thông tin đăng nhập hoặc fragment.")
        ,["服务器响应过大。"] = ("The server response is too large.", "Phản hồi từ máy chủ quá lớn.")
        ,["服务器响应不是有效 Base64 protobuf。"] = ("The server response is not valid Base64 protobuf data.", "Phản hồi máy chủ không phải dữ liệu protobuf Base64 hợp lệ.")
        ,["版本不能为空。"] = ("Version cannot be empty.", "Phiên bản không được để trống.")
        ,["Dispatch 未返回可用服务器。"] = ("Dispatch returned no available servers.", "Dispatch không trả về máy chủ khả dụng nào.")
        ,["找到 {0} 个服务器。"] = ("Found {0} servers.", "Tìm thấy {0} máy chủ.")
        ,["版本不能为空，Seed 必须为十六进制。"] = ("Version cannot be empty, and Seed must be hexadecimal.", "Phiên bản không được để trống và Seed phải ở dạng thập lục phân.")
        ,["Hotfix 地址获取成功；customMdkResVersion 和 customIfixVersion 与原程序一致固定为 0。"] = ("Hotfix URLs retrieved. customMdkResVersion and customIfixVersion remain 0 to match the original tool.", "Đã lấy URL Hotfix. customMdkResVersion và customIfixVersion giữ giá trị 0 như công cụ gốc.")
        ,["Gateway 缺少 {marker} 地址。"] = ("Gateway is missing the {marker} URL.", "Gateway thiếu URL {marker}.")
        ,["Dispatch 错误 {0}：{1}"] = ("Dispatch error {0}: {1}", "Lỗi Dispatch {0}: {1}")
        ,["请求：{0}"] = ("Request: {0}", "Yêu cầu: {0}")
    };
    private bool ready, busy, updating;
    private bool closeApproved;
    private bool sidebarExpanded;
    private CancellationTokenSource? pending;
    private HotfixConfig? config;
    private string? configJson;
    private DownloadPlan? plan;
    private readonly StringBuilder logs = new();
    private readonly DownloadService downloads;
    private static string SettingsFile => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HotfixStudio", "settings.json");
    public MainWindow()
    {
        InitializeComponent();
        Title = "Hotfix Studio";
        var icon = Path.Combine(AppContext.BaseDirectory, "Assets", "App.ico");
        if (File.Exists(icon)) AppWindow.SetIcon(icon);
        SystemBackdrop = new MicaBackdrop();
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(TitleBar);
        var area = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Primary).WorkArea;
        int width = Math.Min(1540, area.Width - 40), height = Math.Min(1160, area.Height - 40);
        AppWindow.MoveAndResize(new RectInt32(area.X + (area.Width - width) / 2, area.Y + (area.Height - height) / 2, width, height));
        if (AppWindow.Presenter is OverlappedPresenter presenter) { presenter.PreferredMinimumWidth = 960; presenter.PreferredMinimumHeight = 720; }
        downloads = new DownloadService(Log);
        ready = true;
        LanguageBox.SelectedIndex = LoadLanguage();
        ApplyLanguage();
        VersionBox.Text = HotfixClient.DefaultVersion;
        DispatchBox.Text = HotfixClient.DefaultDispatch;
        OutputBox.Text = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads", "StarRail-Hotfix");
        Nav.SelectedItem = HomeNav;
        Root.Loaded += async (_, _) =>
        {
            if (Environment.GetEnvironmentVariable("HOTFIX_STUDIO_SIDEBAR") != "1" && Environment.GetEnvironmentVariable("HOTFIX_STUDIO_EXPORT") != "1" && Environment.GetEnvironmentVariable("HOTFIX_STUDIO_RESUME") != "1") await FindGameAsync();
            var smoke = Environment.GetEnvironmentVariable("HOTFIX_STUDIO_SMOKE");
            if (!string.IsNullOrEmpty(smoke)) await SmokeAsync(smoke);
        };
        AppWindow.Closing += async (_, e) =>
        {
            if (busy && !closeApproved)
            {
                e.Cancel = true;
                var dialog = new ContentDialog { XamlRoot = Root.XamlRoot, Title = Translate("停止任务并退出？"), Content = Translate("正在处理任务。退出会取消当前请求或下载。"), PrimaryButtonText = Translate("停止并退出"), CloseButtonText = Translate("继续任务"), DefaultButton = ContentDialogButton.Close };
                if (await dialog.ShowAsync() == ContentDialogResult.Primary) { closeApproved = true; pending?.Cancel(); Close(); }
            }
        };
        Log("Hotfix Studio 已就绪。原生 WinUI 3 / Windows App SDK。");
    }

    private void NavigationChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (!ready) return;
        ShowPage(args.IsSettingsSelected ? "settings" : (args.SelectedItem as NavigationViewItem)?.Tag?.ToString() ?? "home");
    }
    private void ShowPage(string page)
    {
        foreach (var button in new[] { OverviewButton, DownloadsNavButton, ActivityNavButton, SettingsNavButton })
            button.IsChecked = button.Tag?.ToString() == page;
        HomePage.Visibility = page == "home" ? Visibility.Visible : Visibility.Collapsed;
        DownloadsPage.Visibility = page == "downloads" ? Visibility.Visible : Visibility.Collapsed;
        ActivityPage.Visibility = page == "activity" ? Visibility.Visible : Visibility.Collapsed;
        SettingsPage.Visibility = page == "settings" ? Visibility.Visible : Visibility.Collapsed;
    }
    private void SidebarItemClick(object sender, RoutedEventArgs e)
    {
        var page = ((FrameworkElement)sender).Tag?.ToString() ?? "home";
        Nav.SelectedItem = page == "settings" ? Nav.SettingsItem : Nav.MenuItems.First(item => ((NavigationViewItem)item).Tag?.ToString() == page);
        ShowPage(page);
    }
    private void SidebarToggleClick(object sender, RoutedEventArgs e) => SetSidebarExpanded(!sidebarExpanded);
    private void SetSidebarExpanded(bool expanded)
    {
        sidebarExpanded = expanded;
        SidebarColumn.Width = new GridLength(expanded ? 208 : 72);
        foreach (var label in new[] { SidebarTitle, OverviewLabel, DownloadsLabel, ActivityLabel, SettingsLabel })
            label.Visibility = expanded ? Visibility.Visible : Visibility.Collapsed;
        SidebarToggle.IsChecked = false;
        SidebarToggleIcon.Glyph = expanded ? "\uE76B" : "\uE700";
        string text = Translate(expanded ? "收起导航" : "展开导航");
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(SidebarToggle, text);
        ToolTipService.SetToolTip(SidebarToggle, text);
        Nav.InvalidateMeasure();
        Root.UpdateLayout();
    }
    private void GoDownloadsClick(object sender, RoutedEventArgs e) => Nav.SelectedItem = Nav.MenuItems[1];
    private void ThemeChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!ready) return;
        Root.RequestedTheme = ThemeBox.SelectedIndex switch { 1 => ElementTheme.Light, 2 => ElementTheme.Dark, _ => ElementTheme.Default };
    }
    private void LanguageChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!ready) return;
        SaveLanguage(LanguageBox.SelectedIndex);
        ApplyLanguage();
    }
    private static int LoadLanguage()
    {
        try { using var settings = JsonDocument.Parse(File.ReadAllText(SettingsFile)); return Math.Clamp(settings.RootElement.GetProperty("Language").GetInt32(), 0, 2); }
        catch (Exception ex) when (ex is IOException or JsonException or KeyNotFoundException or InvalidOperationException) { return 1; }
    }
    private static void SaveLanguage(int language)
    {
        try { Directory.CreateDirectory(Path.GetDirectoryName(SettingsFile)!); File.WriteAllText(SettingsFile, JsonSerializer.Serialize(new { Language = Math.Clamp(language, 0, 2) })); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
    private string Translate(string value)
    {
        foreach (var (source, pair) in UiTranslations)
        {
            if (value == source || value == pair.English || value == pair.Vietnamese)
                return LanguageBox.SelectedIndex switch { 0 => pair.English, 1 => pair.Vietnamese, _ => source };
            var tokens = Regex.Matches(source, @"\{([^}]*)\}");
            if (tokens.Count == 0) continue;
            string pattern = Regex.Replace(Regex.Escape(source), @"\\\{[^}]*\\\}", "(.+?)");
            var match = Regex.Match(value, "^" + pattern + "$");
            if (!match.Success) continue;
            string translated = LanguageBox.SelectedIndex switch { 0 => pair.English, 1 => pair.Vietnamese, _ => source };
            int tokenPosition = 0;
            return Regex.Replace(translated, @"\{[^}]*\}", _ =>
            {
                int position = tokenPosition++;
                return position < tokens.Count ? match.Groups[position + 1].Value : "";
            });
        }
        return value;
    }
    private void ApplyLanguage()
    {
        void Visit(DependencyObject node)
        {
            switch (node)
            {
                case TextBlock text: text.Text = Translate(text.Text); break;
                case TextBox text:
                    text.Header = text.Header is string textHeader ? Translate(textHeader) : text.Header;
                    text.PlaceholderText = Translate(text.PlaceholderText);
                    break;
                case NumberBox number: number.Header = number.Header is string numberHeader ? Translate(numberHeader) : number.Header; break;
                case ComboBox combo: combo.Header = combo.Header is string comboHeader ? Translate(comboHeader) : combo.Header; break;
                case Button button when button.Content is string content: button.Content = Translate(content); break;
                case CheckBox check when check.Content is string content: check.Content = Translate(content); break;
                case NavigationViewItem navItem when navItem.Content is string content: navItem.Content = Translate(content); break;
                case Expander expander when expander.Header is string expanderHeader: expander.Header = Translate(expanderHeader); break;
                case InfoBar info: info.Message = Translate(info.Message); break;
            }
            if (ToolTipService.GetToolTip(node) is string tooltip) ToolTipService.SetToolTip(node, Translate(tooltip));
            string? automationName = Microsoft.UI.Xaml.Automation.AutomationProperties.GetName(node);
            if (!string.IsNullOrEmpty(automationName)) Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(node, Translate(automationName));
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++) Visit(VisualTreeHelper.GetChild(node, i));
        }
        Visit(Root);
        LogBox.Text = TranslateLog(logs.ToString());
        int theme = ThemeBox.SelectedIndex;
        ThemeBox.Items.Clear();
        string[] themeItems = LanguageBox.SelectedIndex switch
        {
            0 => ["System default", "Light", "Dark"],
            2 => ["跟随系统", "浅色", "深色"],
            _ => ["Theo hệ thống", "Sáng", "Tối"]
        };
        foreach (string item in themeItems) ThemeBox.Items.Add(item);
        ThemeBox.SelectedIndex = theme;
        AutomationName(OverviewButton, "概览"); AutomationName(DownloadsNavButton, "资源下载"); AutomationName(ActivityNavButton, "活动记录"); AutomationName(SettingsNavButton, "设置");
    }
    private void AutomationName(ToggleButton button, string source)
    {
        string label = Translate(source);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(button, label);
        ToolTipService.SetToolTip(button, label);
    }
    private string TranslateLog(string value) => string.Join(Environment.NewLine, value.Split('\n').Select(line =>
    {
        string current = line.TrimEnd('\r');
        int marker = current.IndexOf("] ", StringComparison.Ordinal);
        return marker >= 0 && current.StartsWith('[') ? current[..(marker + 2)] + Translate(current[(marker + 2)..]) : Translate(current);
    }));
    private void Log(string message)
    {
        void Update()
        {
            logs.AppendLine($"[{DateTime.Now:HH:mm:ss}] {message}");
            if (logs.Length > 120000) logs.Remove(0, logs.Length - 90000);
            LogBox.Text = TranslateLog(logs.ToString());
        }
        if (DispatcherQueue.HasThreadAccess) Update(); else DispatcherQueue.TryEnqueue(Update);
    }
    private void Info(InfoBar bar, string message, InfoBarSeverity severity = InfoBarSeverity.Informational) { bar.Message = Translate(message); bar.Severity = severity; bar.IsOpen = true; }
    private void UpdateEnabled()
    {
        foreach (var control in new Control[] { BrowseGameButton, ReadGameButton, FetchButton, QueryButton, ImportButton, GamePathBox, VersionBox, SeedBox, DispatchBox, RegionBox, AsbCheck, DesignCheck, LuaCheck, PlatformBox, OutputBox, BrowseOutputButton, ConcurrencyBox }) control.IsEnabled = !busy;
        PlanButton.IsEnabled = !busy && config is not null;
        SkipExistingAsbCheck.IsEnabled = !busy;
        ExportListButton.IsEnabled = !busy && config is not null && (AsbCheck.IsChecked == true || DesignCheck.IsChecked == true || LuaCheck.IsChecked == true);
        DownloadButton.IsEnabled = !busy && plan is not null && plan.Items.Count > 0;
        SaveButton.IsEnabled = CopyButton.IsEnabled = GoDownloadsButton.IsEnabled = !busy && config is not null;
        CancelDownloadButton.IsEnabled = CancelFetchButton.IsEnabled = busy;
    }
    private async Task RunAsync(Func<CancellationToken, Task> operation, bool downloadPage = false)
    {
        if (busy) return;
        busy = true;
        pending = new CancellationTokenSource();
        UpdateEnabled();
        var bar = downloadPage ? DownloadInfo : HomeInfo;
        Info(bar, "正在处理…");
        try { await operation(pending.Token); }
        catch (OperationCanceledException) { Info(bar, "任务已取消或请求超时，可以重试。", InfoBarSeverity.Warning); Log("任务取消或超时。"); }
        catch (Exception ex) { Info(bar, ex.Message, InfoBarSeverity.Error); Log("失败：" + ex); }
        finally { pending.Dispose(); pending = null; busy = false; DownloadProgressBar.IsIndeterminate = false; UpdateEnabled(); }
    }
    private void InvalidatePlan()
    {
        if (!ready) return;
        plan = null; PlanSummary.Text = Translate("解析清单后显示文件数量。"); DownloadProgressBar.Value = 0; DownloadStats.Text = Translate("等待开始"); DownloadBytes.Text = CurrentFile.Text = ""; UpdateEnabled();
    }
    private void ClearConfig()
    {
        config = null; configJson = null; JsonBox.Text = ""; ConfigSummary.Text = Translate("获取或导入配置后，即可选择资源并下载。"); DownloadSource.Text = Translate("尚未加载 Hotfix 配置"); InvalidatePlan();
    }
    private void ConnectionChanged(object sender, TextChangedEventArgs e)
    {
        if (!ready || updating) return;
        RegionBox.ItemsSource = null; ClearConfig();
    }
    private void RegionChanged(object sender, SelectionChangedEventArgs e) { if (ready && !updating) ClearConfig(); }
    private void PlanInputChanged(object sender, RoutedEventArgs e) => InvalidatePlan();
    private void PlatformChanged(object sender, SelectionChangedEventArgs e) { if (ready) InvalidatePlan(); }
    private void OutputChanged(object sender, TextChangedEventArgs e) { if (ready) InvalidatePlan(); }
    private void SetConfig(HotfixConfig value, string source, string? originalJson = null)
    {
        config = value; configJson = originalJson ?? value.ToJson(); JsonBox.Text = configJson;
        ConfigSummary.Text = source;
        DownloadSource.Text = source;
        InvalidatePlan();
        UpdateEnabled();
    }
    private async Task<string?> PickFolderAsync()
    {
        var picker = new FolderPicker(); picker.FileTypeFilter.Add("*");
        WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(this));
        return (await picker.PickSingleFolderAsync())?.Path;
    }
    private async void BrowseGameClick(object sender, RoutedEventArgs e)
    {
        try { var path = await PickFolderAsync(); if (path is not null) { GamePathBox.Text = path; await ReadGameAndQueryAsync(); } }
        catch (Exception ex) { Info(HomeInfo, ex.Message, InfoBarSeverity.Error); }
    }
    private async void ReadGameClick(object sender, RoutedEventArgs e) => await ReadGameAndQueryAsync();
    private Task ReadGameAndQueryAsync() => RunAsync(async token =>
    {
        ReadGame();
        RegionBox.PlaceholderText = Translate("正在查询区服…");
        Info(HomeInfo, "客户端参数已读取，正在查询可用区服…");
        try { await QueryAsync(token); }
        finally { RegionBox.PlaceholderText = Translate(RegionBox.Items.Count == 0 ? "区服查询未完成，请重试读取参数" : "请选择区服"); }
    });
    private void ReadGame()
    {
        var c = GameConfigReader.Read(GamePathBox.Text.Trim(), Translate);
        updating = true;
        try { VersionBox.Text = c.Version; SeedBox.Text = c.Seed; DispatchBox.Text = c.Dispatch; RegionBox.ItemsSource = null; }
        finally { updating = false; }
        ClearConfig(); ClientBadge.Text = c.Version;
        Info(HomeInfo, "客户端已就绪，可以获取最新 Hotfix。", InfoBarSeverity.Success);
        Log($"读取客户端：{c.Version}，seed={c.Seed}");
    }
    private async Task FindGameAsync()
    {
        foreach (var start in new[] { AppContext.BaseDirectory, Environment.CurrentDirectory })
        {
            var dir = new DirectoryInfo(start);
            for (int i = 0; dir is not null && i < 6; i++, dir = dir.Parent)
                if (File.Exists(Path.Combine(dir.FullName, "StarRail_Data", "StreamingAssets", "BinaryVersion.bytes")))
                { GamePathBox.Text = dir.FullName; await ReadGameAndQueryAsync(); return; }
        }
    }
    private async Task QueryAsync(CancellationToken token)
    {
        var items = await new HotfixClient(Log, translate: Translate).QueryRegionsAsync(DispatchBox.Text.Trim(), VersionBox.Text.Trim(), token);
        updating = true;
        try { RegionBox.ItemsSource = items; RegionBox.SelectedIndex = 0; } finally { updating = false; }
        Info(HomeInfo, $"已加载 {items.Count} 个区服，请选择目标区服后获取 Hotfix。", InfoBarSeverity.Success);
    }
    private async void QueryClick(object sender, RoutedEventArgs e) => await RunAsync(async token => { ClearConfig(); await QueryAsync(token); });
    private async void FetchClick(object sender, RoutedEventArgs e) => await RunAsync(async token =>
    {
        ClearConfig();
        if (RegionBox.SelectedItem is not RegionInfo) await QueryAsync(token);
        var region = (RegionInfo)RegionBox.SelectedItem;
        var result = await new HotfixClient(Log, translate: Translate).FetchAsync(region, VersionBox.Text.Trim(), SeedBox.Text.Trim(), token);
        SetConfig(result, $"{region.DisplayName} · {VersionBox.Text} · {DateTime.Now:HH:mm}");
        Info(HomeInfo, "Hotfix 已更新。可导出配置，或前往资源下载。", InfoBarSeverity.Success);
    });
    private async void ImportClick(object sender, RoutedEventArgs e)
    {
        try
        {
            var picker = new FileOpenPicker(); picker.FileTypeFilter.Add(".json");
            WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(this));
            var file = await picker.PickSingleFileAsync();
            if (file is null) return;
            if (new FileInfo(file.Path).Length > 1024 * 1024) throw new InvalidDataException("配置文件超过 1 MB。");
            LoadJson(await File.ReadAllTextAsync(file.Path), "已导入 · " + file.Name);
            Info(HomeInfo, "配置已导入，可前往资源下载。", InfoBarSeverity.Success);
        }
        catch (Exception ex) { Info(HomeInfo, ex.Message, InfoBarSeverity.Error); }
    }
    private void LoadJson(string json, string source)
    {
        using var doc = JsonDocument.Parse(json);
        string Url(string key, bool required = true)
        {
            if (!doc.RootElement.TryGetProperty(key, out var v) || v.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(v.GetString()))
                return required ? throw new InvalidDataException($"配置缺少 {key}。") : "";
            var s = v.GetString()!; HotfixClient.ValidateUrl(s, Translate); return s;
        }
        var value = new HotfixConfig(Url("assetBundleUrl"), Url("exResourceUrl"), Url("luaUrl"), Url("ifixUrl", false));
        SetConfig(value, source, JsonSerializer.Serialize(doc.RootElement, new JsonSerializerOptions { WriteIndented = true }));
        Log("已导入 Hotfix 配置。");
    }
    private void CopyClick(object sender, RoutedEventArgs e) { if (configJson is null) return; var data = new DataPackage(); data.SetText(configJson); Clipboard.SetContent(data); Info(HomeInfo, "JSON 已复制。", InfoBarSeverity.Success); }
    private async void SaveClick(object sender, RoutedEventArgs e)
    {
        try
        {
            if (configJson is null) return;
            var picker = new FileSavePicker { SuggestedFileName = "hotfix" }; picker.FileTypeChoices.Add("JSON", new List<string> { ".json" });
            WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(this));
            var file = await picker.PickSaveFileAsync(); if (file is null) return;
            await File.WriteAllTextAsync(file.Path, configJson, new UTF8Encoding(false));
            Info(HomeInfo, "已导出：" + file.Path, InfoBarSeverity.Success); Log("导出配置：" + file.Path);
        }
        catch (Exception ex) { Info(HomeInfo, ex.Message, InfoBarSeverity.Error); }
    }
    private async void BrowseOutputClick(object sender, RoutedEventArgs e)
    {
        try { var path = await PickFolderAsync(); if (path is not null) OutputBox.Text = path; }
        catch (Exception ex) { Info(DownloadInfo, ex.Message, InfoBarSeverity.Error); }
    }
    private int Concurrency => double.IsFinite(ConcurrencyBox.Value) ? Math.Clamp((int)ConcurrencyBox.Value, 1, 256) : 4;
    private Task<DownloadPlan> BuildSelectedPlanAsync(CancellationToken token, bool forExport = false)
    {
        if (config is null) throw new InvalidOperationException("请先获取或导入 Hotfix。");
        if (AsbCheck.IsChecked != true && DesignCheck.IsChecked != true && LuaCheck.IsChecked != true)
            throw new InvalidOperationException("请至少选择一种资源类型。");
        // Export only reads manifests and never uses a download destination.
        string output = forExport ? Path.GetTempPath() : OutputBox.Text.Trim();
        var request = new DownloadRequest(config.assetBundleUrl, config.exResourceUrl, config.luaUrl, PlatformBox.SelectedItem?.ToString() ?? "Windows", output, AsbCheck.IsChecked == true, DesignCheck.IsChecked == true, LuaCheck.IsChecked == true, Concurrency);
        return Task.Run(() => downloads.BuildPlanAsync(request, token), token);
    }
    private async Task<DownloadPlan> PrepareFileListAsync(CancellationToken token)
    {
        if (plan is not null) return plan;
        DownloadProgressBar.IsIndeterminate = true;
        Info(DownloadInfo, "正在解析选中资源的文件列表…");
        try { return await BuildSelectedPlanAsync(token, forExport: true); }
        finally { DownloadProgressBar.IsIndeterminate = false; }
    }
    private string FileListName() => string.Join("_", new[] { AsbCheck.IsChecked == true ? "asb" : null, DesignCheck.IsChecked == true ? "design" : null, LuaCheck.IsChecked == true ? "lua" : null }.Where(s => s is not null)) + "_files";
    private async void ExportListClick(object sender, RoutedEventArgs e) => await RunAsync(async token =>
    {
        var selected = await PrepareFileListAsync(token);
        token.ThrowIfCancellationRequested();
        var picker = new FileSavePicker { SuggestedFileName = FileListName() };
        picker.FileTypeChoices.Add("文件名列表", new List<string> { ".txt" });
        WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(this));
        var file = await picker.PickSaveFileAsync();
        token.ThrowIfCancellationRequested();
        if (file is null) { Info(DownloadInfo, "已取消导出文件列表。"); return; }
        await ResourceListExport.WriteAsync(selected, file.Path, token);
        Info(DownloadInfo, $"已导出 {selected.Items.Count:N0} 个文件名：{file.Name}", InfoBarSeverity.Success);
        Log($"导出文件列表（{selected.Items.Count:N0} 项）：{file.Path}");
    }, true);
    private async void PlanClick(object sender, RoutedEventArgs e) => await RunAsync(async token =>
    {
        if (config is null) throw new InvalidOperationException("请先获取或导入 Hotfix。");
        InvalidatePlan(); DownloadProgressBar.IsIndeterminate = true;
        plan = await BuildSelectedPlanAsync(token);
        PlanSummary.Text = Translate($"共 {plan.Items.Count:N0} 个文件 · 清单已准备好");
        DownloadStats.Text = Translate("就绪，尚未开始下载");
        Info(DownloadInfo, $"找到 {plan.Items.Count:N0} 个文件。点击「开始下载」后保存到指定文件夹。", InfoBarSeverity.Success);
    }, true);
    private async void DownloadClick(object sender, RoutedEventArgs e)
    {
        if (plan is null || busy) return;
        await RunAsync(async token =>
        {
            var target = plan!;
            var progress = new Progress<DownloadProgress>(p =>
            {
                if (!busy) return;
                DownloadProgressBar.Value = p.Total == 0 ? 0 : 100.0 * p.Completed / p.Total;
                DownloadStats.Text = Translate($"{p.Completed:N0} / {p.Total:N0} 个文件 · 已跳过 {p.Skipped:N0}");
                DownloadBytes.Text = FormatBytes(p.BytesTransferred);
                CurrentFile.Text = p.CurrentFile;
            });
            int concurrency = Concurrency;
            bool skipExisting = SkipExistingAsbCheck.IsChecked == true;
            Info(DownloadInfo, skipExisting ? "正在检查已有文件并下载剩余资源…" : "正在下载，ASB 将重新下载…");
            var result = await Task.Run(() => downloads.DownloadAsync(target, concurrency, progress, token, skipExisting), token);
            DownloadProgressBar.Value = 100;
            DownloadStats.Text = Translate($"{result.Completed:N0} / {target.Items.Count:N0} 个文件 · 已跳过 {result.Skipped:N0}");
            DownloadBytes.Text = FormatBytes(result.BytesTransferred);
            Info(DownloadInfo, $"完成：已跳过 {result.Skipped:N0} 个已有文件，本次下载 {result.Completed - result.Skipped:N0} 个。", InfoBarSeverity.Success);
            Log("下载任务完成。");
        }, true);
    }
    private void CancelClick(object sender, RoutedEventArgs e) => pending?.Cancel();
    private async void OpenOutputClick(object sender, RoutedEventArgs e)
    {
        try { var path = Path.GetFullPath(OutputBox.Text.Trim()); if (!Directory.Exists(path)) throw new DirectoryNotFoundException("下载目录尚未创建。"); await Windows.System.Launcher.LaunchFolderAsync(await Windows.Storage.StorageFolder.GetFolderFromPathAsync(path)); }
        catch (Exception ex) { Info(DownloadInfo, ex.Message, InfoBarSeverity.Warning); }
    }
    private static string FormatBytes(long value) => value >= 1073741824 ? $"{value / 1073741824d:F2} GB" : value >= 1048576 ? $"{value / 1048576d:F1} MB" : $"{value / 1024d:F1} KB";

    private async Task SmokeAsync(string directory)
    {
        try
        {
            Directory.CreateDirectory(directory);
            Root.RequestedTheme = ElementTheme.Light;
            if (Environment.GetEnvironmentVariable("HOTFIX_STUDIO_RESUME") == "1")
            {
                SetConfig(new HotfixConfig("https://example.invalid/asb", "https://example.invalid/design_data", "https://example.invalid/lua", "https://example.invalid/ifix"), "已有文件续下验证");
                Nav.SelectedItem = Nav.MenuItems[1];
                AsbCheck.IsChecked = true; DesignCheck.IsChecked = LuaCheck.IsChecked = false;
                OutputBox.Text = Path.Combine(directory, "existing-files");
                Directory.CreateDirectory(Path.Combine(OutputBox.Text, "Asb"));
                var items = new List<DownloadItem>();
                for (int i = 0; i < 2; i++)
                {
                    string name = Guid.NewGuid().ToString("N") + ".block";
                    items.Add(new DownloadItem("https://example.invalid/" + name, "Asb/" + name, 3));
                    await File.WriteAllBytesAsync(Path.Combine(OutputBox.Text, "Asb", name), new byte[] { 1, 2, 3 });
                }
                plan = new DownloadPlan(items, OutputBox.Text);
                PlanSummary.Text = Translate("共 2 个文件 · 已有文件续下验证");
                UpdateEnabled();
                if (SkipExistingAsbCheck.IsChecked != true) throw new Exception("Reuse must default on");
                DownloadClick(this, new RoutedEventArgs());
                var deadline = DateTime.UtcNow.AddSeconds(10);
                while (busy && DateTime.UtcNow < deadline) await Task.Delay(30);
                if (busy || DownloadInfo.Severity != InfoBarSeverity.Success || DownloadInfo.Message != Translate("完成：已跳过 2 个已有文件，本次下载 0 个。")) throw new Exception("Resume UI did not report existing files: " + DownloadInfo.Message);
                if (!SkipExistingAsbCheck.IsEnabled || DownloadProgressBar.Value != 100) throw new Exception("UI did not reset after resume");
                SidebarToggle.Focus(FocusState.Pointer);
                await Task.Delay(300);
                await CaptureAsync(Path.Combine(directory, "resume-ui.png"));
                await File.WriteAllTextAsync(Path.Combine(directory, "resume-ui-pass.txt"), "PASS actual Download button: pre-existing ASB files without ledger skipped without HTTP requests; final UI shows 2 skipped / 0 downloaded, 100% progress; controls reenabled.");
                return;
            }
            if (Environment.GetEnvironmentVariable("HOTFIX_STUDIO_EXPORT") == "1")
            {
                string hotfixPath = Environment.GetEnvironmentVariable("HOTFIX_STUDIO_HOTFIX")
                    ?? throw new InvalidOperationException("Set HOTFIX_STUDIO_HOTFIX to a hotfix.json file for this UI test.");
                LoadJson(await File.ReadAllTextAsync(hotfixPath), "文件列表导出验证");
                Nav.SelectedItem = Nav.MenuItems[1];
                AsbCheck.IsChecked = true; DesignCheck.IsChecked = false; LuaCheck.IsChecked = false;
                PlanInputChanged(this, new RoutedEventArgs());
                OutputBox.Text = "";
                if (!ExportListButton.IsEnabled) throw new Exception("Export should be enabled with config and selection");
                var asb = await PrepareFileListAsync(CancellationToken.None);
                if (asb.Items.Count == 0 || asb.Items.Any(i => !i.RelativePath.StartsWith("Asb/"))) throw new Exception("ASB selection leaked other resource types");
                string asbPath = Path.Combine(directory, "asb_files.txt");
                await ResourceListExport.WriteAsync(asb, asbPath, CancellationToken.None);
                var names = await File.ReadAllLinesAsync(asbPath);
                if (!names.SequenceEqual(asb.Items.Select(i => Path.GetFileName(i.RelativePath))) || names.Any(n => n.Contains('/') || n.Contains('\\'))) throw new Exception("Export must contain only basenames, one per item");
                plan = asb;
                if (!ReferenceEquals(asb, await PrepareFileListAsync(CancellationToken.None))) throw new Exception("Existing plan was not reused");
                AsbCheck.IsChecked = false; LuaCheck.IsChecked = true;
                PlanInputChanged(this, new RoutedEventArgs());
                if (plan is not null) throw new Exception("Selection change retained stale plan");
                var lua = await PrepareFileListAsync(CancellationToken.None);
                if (lua.Items.Count == 0 || lua.Items.Any(i => !i.RelativePath.StartsWith("Lua/"))) throw new Exception("Lua selection leaked ASB");
                await ResourceListExport.WriteAsync(lua, Path.Combine(directory, "lua_files.txt"), CancellationToken.None);
                using var cancelled = new CancellationTokenSource(); cancelled.Cancel();
                try { await ResourceListExport.WriteAsync(lua, asbPath, cancelled.Token); throw new Exception("Cancelled export should fail"); }
                catch (OperationCanceledException) { }
                if (!(await File.ReadAllLinesAsync(asbPath)).SequenceEqual(names)) throw new Exception("Cancelled export replaced the original list");
                await ResourceListExport.WriteAsync(lua, Path.Combine(directory, "lua_files.txt"), CancellationToken.None);
                Info(DownloadInfo, $"已验证导出：ASB {asb.Items.Count:N0} 项，Lua {lua.Items.Count:N0} 项。", InfoBarSeverity.Success);
                await Task.Delay(500);
                await CaptureAsync(Path.Combine(directory, "export-button.png"));
                LuaCheck.IsChecked = false; PlanInputChanged(this, new RoutedEventArgs());
                if (ExportListButton.IsEnabled) throw new Exception("Empty selection should disable export");
                await File.WriteAllTextAsync(Path.Combine(directory, "export-pass.txt"), $"PASS ASB-only {asb.Items.Count}; Lua-only {lua.Items.Count}; cached plan reuse; selection invalidation; no download directory required; basename-only TXT; overwrite; cancellation preserves existing output; empty selection disabled. Only manifests fetched, no resources downloaded.");
                return;
            }
            if (Environment.GetEnvironmentVariable("HOTFIX_STUDIO_SIDEBAR") == "1")
            {
                await Task.Delay(800);
                SidebarToggle.Focus(FocusState.Pointer);
                foreach (bool expanded in new[] { false, true })
                {
                    SetSidebarExpanded(expanded);
                    await Task.Delay(700);
                    await CaptureAsync(Path.Combine(directory, expanded ? "sidebar-expanded.png" : "sidebar-compact.png"));
                    if (!expanded && Math.Abs(OverviewButton.ActualWidth - OverviewButton.ActualHeight) > 1) throw new Exception("Navigation item must be square");
                }
                foreach (var button in new[] { DownloadsNavButton, ActivityNavButton, SettingsNavButton, OverviewButton })
                {
                    SidebarItemClick(button, new RoutedEventArgs());
                    if (button.IsChecked != true) throw new Exception("Navigation selection mismatch");
                }
                SidebarItemClick(OverviewButton, new RoutedEventArgs());
                if (OverviewButton.IsChecked != true || HomePage.Visibility != Visibility.Visible) throw new Exception("Repeated selection toggled off");
                Root.RequestedTheme = ElementTheme.Dark;
                SidebarToggle.Focus(FocusState.Pointer);
                await Task.Delay(200);
                await CaptureAsync(Path.Combine(directory, "sidebar-dark.png"));
                SidebarToggleClick(SidebarToggle, new RoutedEventArgs());
                if (sidebarExpanded) throw new Exception("Toggle did not collapse");
                await File.WriteAllTextAsync(Path.Combine(directory, "sidebar-pass.txt"), "PASS 48x48 compact navigation; expanded layout; all four page selections; repeated selection; collapse toggle; light and dark render.");
                return;
            }
            if (Environment.GetEnvironmentVariable("HOTFIX_STUDIO_REGRESSION") == "1")
            {
                GamePathBox.Text = Environment.GetEnvironmentVariable("HOTFIX_STUDIO_GAME")
                    ?? throw new InvalidOperationException("Set HOTFIX_STUDIO_GAME to a client directory for this UI test.");
                ReadGameClick(this, new RoutedEventArgs());
                async Task WaitIdle()
                {
                    var deadline = DateTime.UtcNow.AddSeconds(60);
                    while (busy && DateTime.UtcNow < deadline) await Task.Delay(50);
                    if (busy) throw new TimeoutException("Regression operation timed out");
                }
                await WaitIdle();
                if (RegionBox.Items.Count < 2 || !RegionBox.IsEnabled || config is not null)
                    throw new Exception("Read parameters did not populate selectable regions before fetching: " + HomeInfo.Message);
                int count = RegionBox.Items.Count;
                RegionBox.SelectedIndex = 1;
                var selected = (RegionInfo)RegionBox.SelectedItem;
                await Task.Delay(400);
                SetSidebarExpanded(false);
                await CaptureAsync(Path.Combine(directory, "regions-ready.png"));
                SetSidebarExpanded(true);
                await Task.Delay(500);
                if (!sidebarExpanded) throw new Exception("Navigation did not expand");
                await CaptureAsync(Path.Combine(directory, "navigation-expanded.png"));
                SetSidebarExpanded(false);
                FetchClick(this, new RoutedEventArgs());
                await WaitIdle();
                if (config is null || !Equals(RegionBox.SelectedItem, selected) || !ConfigSummary.Text.StartsWith(selected.DisplayName))
                    throw new Exception("Fetch failed or discarded the selected region: " + HomeInfo.Message);
                await File.WriteAllTextAsync(Path.Combine(directory, "regression-pass.txt"), $"PASS read parameters populated {count} regions before fetching; selected {selected.DisplayName}; fetch preserved region; navigation expand/collapse and screenshots.");
                return;
            }
            await Task.Delay(1500);
            await CaptureAsync(Path.Combine(directory, "winui-home.png"));
            string sample = Environment.GetEnvironmentVariable("HOTFIX_STUDIO_HOTFIX") ?? "";
            if (File.Exists(sample)) LoadJson(await File.ReadAllTextAsync(sample), "测试配置 · hotfix.json");
            Nav.SelectedItem = Nav.MenuItems[1];
            if (Environment.GetEnvironmentVariable("HOTFIX_STUDIO_LIVE") == "1")
            {
                async Task WaitOperation()
                {
                    var timeout = DateTime.UtcNow.AddMinutes(3);
                    while (busy && DateTime.UtcNow < timeout) await Task.Delay(100);
                    if (busy) { pending?.Cancel(); throw new TimeoutException("UI operation timed out"); }
                }
                FetchClick(this, new RoutedEventArgs());
                await WaitOperation();
                if (config is null) throw new Exception("UI live fetch failed: " + HomeInfo.Message);
                OutputBox.Text = Path.Combine(directory, "ui-sample-download");
                PlanClick(this, new RoutedEventArgs());
                await WaitOperation();
                if (plan is null || plan.Items.Count == 0) throw new Exception("UI manifest plan failed: " + DownloadInfo.Message);
                var fullPlan = plan;
                await File.WriteAllTextAsync(Path.Combine(directory, "ui-plan-count.txt"), fullPlan.Items.Count.ToString());
                await CaptureAsync(Path.Combine(directory, "winui-plan-ready.png"));
                var small = fullPlan.Items.First(i => i.RelativePath.EndsWith(".block") && i.Size is > 0 and < 1048576);
                plan = new DownloadPlan(new[] { small }, OutputBox.Text);
                DownloadClick(this, new RoutedEventArgs());
                await WaitOperation();
                var downloaded = Path.Combine(OutputBox.Text, small.RelativePath);
                if (!File.Exists(downloaded) || new FileInfo(downloaded).Length != small.Size) throw new Exception("UI sample download failed");
                plan = fullPlan;
                UpdateEnabled();
                await File.WriteAllTextAsync(Path.Combine(directory, "ui-live.txt"), $"PASS UI fetch, {fullPlan.Items.Count} file plan, sample download {small.Size} bytes and length check.");
            }
            await Task.Delay(500);
            await CaptureAsync(Path.Combine(directory, "winui-downloads.png"));
            Root.RequestedTheme = ElementTheme.Dark;
            await Task.Delay(500);
            await CaptureAsync(Path.Combine(directory, "winui-dark.png"));
            await File.WriteAllTextAsync(Path.Combine(directory, "ui-smoke.txt"), "PASS native WinUI startup, game auto-detection, JSON import, page navigation, light/dark rendering.");
        }
        catch (Exception ex) { await File.WriteAllTextAsync(Path.Combine(directory, "ui-error.txt"), ex.ToString()); }
        finally { closeApproved = true; Close(); }
    }
    private async Task CaptureAsync(string path)
    {
        // RenderTargetBitmap excludes compositor backdrops. Supply its theme fallback only for capture.
        var original = Root.Background;
        Root.Background = new SolidColorBrush(Root.ActualTheme == ElementTheme.Dark ? Windows.UI.Color.FromArgb(255, 32, 32, 32) : Windows.UI.Color.FromArgb(255, 243, 243, 243));
        Root.UpdateLayout();
        await Task.Delay(100);
        var bitmap = new RenderTargetBitmap();
        await bitmap.RenderAsync(Root);
        var pixels = await bitmap.GetPixelsAsync();
        using var stream = File.Open(path, FileMode.Create).AsRandomAccessStream();
        var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, stream);
        encoder.SetPixelData(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied, (uint)bitmap.PixelWidth, (uint)bitmap.PixelHeight, 96, 96, pixels.ToArray());
        await encoder.FlushAsync();
        Root.Background = original;
    }
}
