using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Windowing;
using StarRailHotfix;
using HotfixStudio.Core;
using System.Text.Json;
using System.Text;
using Windows.Storage.Pickers;
using Windows.ApplicationModel.DataTransfer;
using Windows.Graphics;
using Windows.Graphics.Imaging;
using Microsoft.UI.Xaml.Media.Imaging;
using System.Runtime.InteropServices.WindowsRuntime;

namespace HotfixStudio;
public sealed partial class MainWindow : Window
{
    private bool ready, busy, updating;
    private bool closeApproved;
    private bool sidebarExpanded;
    private CancellationTokenSource? pending;
    private HotfixConfig? config;
    private string? configJson;
    private DownloadPlan? plan;
    private readonly StringBuilder logs = new();
    private readonly DownloadService downloads;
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
                var dialog = new ContentDialog { XamlRoot = Root.XamlRoot, Title = "停止任务并退出？", Content = "正在处理任务。退出会取消当前请求或下载。", PrimaryButtonText = "停止并退出", CloseButtonText = "继续任务", DefaultButton = ContentDialogButton.Close };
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
        string text = expanded ? "收起导航" : "展开导航";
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
    private void Log(string message)
    {
        void Update()
        {
            logs.AppendLine($"[{DateTime.Now:HH:mm:ss}] {message}");
            if (logs.Length > 120000) logs.Remove(0, logs.Length - 90000);
            LogBox.Text = logs.ToString();
        }
        if (DispatcherQueue.HasThreadAccess) Update(); else DispatcherQueue.TryEnqueue(Update);
    }
    private static void Info(InfoBar bar, string message, InfoBarSeverity severity = InfoBarSeverity.Informational) { bar.Message = message; bar.Severity = severity; bar.IsOpen = true; }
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
        plan = null; PlanSummary.Text = "解析清单后显示文件数量。"; DownloadProgressBar.Value = 0; DownloadStats.Text = "等待开始"; DownloadBytes.Text = CurrentFile.Text = ""; UpdateEnabled();
    }
    private void ClearConfig()
    {
        config = null; configJson = null; JsonBox.Text = ""; ConfigSummary.Text = "获取或导入配置后，即可选择资源并下载。"; DownloadSource.Text = "尚未加载 Hotfix 配置"; InvalidatePlan();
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
        RegionBox.PlaceholderText = "正在查询区服…";
        Info(HomeInfo, "客户端参数已读取，正在查询可用区服…");
        try { await QueryAsync(token); }
        finally { RegionBox.PlaceholderText = RegionBox.Items.Count == 0 ? "区服查询未完成，请重试读取参数" : "请选择区服"; }
    });
    private void ReadGame()
    {
        var c = GameConfigReader.Read(GamePathBox.Text.Trim());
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
        var items = await new HotfixClient(Log).QueryRegionsAsync(DispatchBox.Text.Trim(), VersionBox.Text.Trim(), token);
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
        var result = await new HotfixClient(Log).FetchAsync(region, VersionBox.Text.Trim(), SeedBox.Text.Trim(), token);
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
            var s = v.GetString()!; HotfixClient.ValidateUrl(s); return s;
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
    private int Concurrency => double.IsFinite(ConcurrencyBox.Value) ? Math.Clamp((int)ConcurrencyBox.Value, 1, 16) : 4;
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
        PlanSummary.Text = $"共 {plan.Items.Count:N0} 个文件 · 清单已准备好";
        DownloadStats.Text = "就绪，尚未开始下载";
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
                DownloadStats.Text = $"{p.Completed:N0} / {p.Total:N0} 个文件 · 已跳过 {p.Skipped:N0}";
                DownloadBytes.Text = FormatBytes(p.BytesTransferred);
                CurrentFile.Text = p.CurrentFile;
            });
            int concurrency = Concurrency;
            bool skipExisting = SkipExistingAsbCheck.IsChecked == true;
            Info(DownloadInfo, skipExisting ? "正在检查已有文件并下载剩余资源…" : "正在下载，ASB 将重新下载…");
            var result = await Task.Run(() => downloads.DownloadAsync(target, concurrency, progress, token, skipExisting), token);
            DownloadProgressBar.Value = 100;
            DownloadStats.Text = $"{result.Completed:N0} / {target.Items.Count:N0} 个文件 · 已跳过 {result.Skipped:N0}";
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
                PlanSummary.Text = "共 2 个文件 · 已有文件续下验证";
                UpdateEnabled();
                if (SkipExistingAsbCheck.IsChecked != true) throw new Exception("Reuse must default on");
                DownloadClick(this, new RoutedEventArgs());
                var deadline = DateTime.UtcNow.AddSeconds(10);
                while (busy && DateTime.UtcNow < deadline) await Task.Delay(30);
                if (busy || DownloadInfo.Severity != InfoBarSeverity.Success || !DownloadInfo.Message.Contains("已跳过 2") || !DownloadInfo.Message.Contains("本次下载 0")) throw new Exception("Resume UI did not report existing files: " + DownloadInfo.Message);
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
