using AtomUI;
using AtomUI.DesignLanguages.AntDesign;
using AtomUI.Desktop.Controls;
using AtomUI.Fonts.AlibabaSans;
using AtomUI.Localization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using AvaloniaNotificationType = Avalonia.Controls.Notifications.NotificationType;
using AvaloniaNotification = Avalonia.Controls.Notifications.Notification;
using AvaloniaWindowNotificationManager = Avalonia.Controls.Notifications.WindowNotificationManager;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using IoTMate.Contracts;
using IoTMate.Core;
using AButton = Avalonia.Controls.Button;
using AListBox = Avalonia.Controls.ListBox;
using AScrollViewer = Avalonia.Controls.ScrollViewer;
using ATextBlock = Avalonia.Controls.TextBlock;
using ATextBox = Avalonia.Controls.TextBox;
using AWindow = Avalonia.Controls.Window;

namespace IoTMate.ClientApp;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args)
        => BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);

    private static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UseAtomUIPlatformDetect()
            .WithAtomUIDefaultOptions()
            .WithFontAlibabaSans()
            .UseAtomUI(builder =>
            {
                builder.UseLanguages(
                    LanguageTags.EnUS,
                    [LanguageTags.EnUS, LanguageTags.ZhCN, LanguageTags.ZhTW]);
                builder.UseDesktopControls();
                builder.UseAntDesign(static ant => ant.WithDefaultTheme(AntDesignThemes.DaybreakBlue));
            })
            .LogToTrace();
}

public partial class App : Application
{
    private readonly IntegrationProbeService _probes = new();
    private readonly GitWorkspaceService _git = new();
    private readonly WorkspaceService _workspace = new();
    private readonly GitWorkspaceDetailsService _gitDetails = new();
    private readonly WorkspaceTaskService _tasks = new();
    private readonly ClientPreferencesStore _preferencesStore = new();
    private readonly ClientTrayCoordinator _tray = new();
    private readonly Dictionary<string, AButton> _navigationButtons = new(StringComparer.Ordinal);
    private ClientPreferences _preferences;
    private AWindow? _mainWindow;
    private AvaloniaWindowNotificationManager? _notificationManager;
    private ContentControl? _contentHost;
    private AListBox? _workspaceItems;
    private AListBox? _projectItems;
    private AListBox? _taskItems;
    private ATextBox? _fileEditor;
    private ATextBox? _gitPreviewViewer;
    private ATextBox? _commitMessageEditor;
    private ATextBlock? _fileEditorState;
    private ATextBlock? _workspaceState;
    private ATextBlock? _runtimeState;
    private ATextBlock? _statusBar;
    private string? _workspacePath;
    private string? _editedRelativePath;
    private string? _editedSha256;
    private bool _isExiting;
    private readonly List<string> _taskHistory = [];

    public App()
    {
        _preferences = _preferencesStore.Load();
        _workspacePath = _preferences.WorkspacePath;
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            _mainWindow = new AWindow
            {
                Title = ProductIdentity.Name,
                Width = 1480,
                Height = 940,
                MinWidth = 1120,
                MinHeight = 720,
                Background = Brush("#0B1016"),
                Content = BuildShell(desktop),
            };
            desktop.MainWindow = _mainWindow;
            _notificationManager = new AvaloniaWindowNotificationManager(_mainWindow);
            _tray.Initialize(_mainWindow, RestoreFromTray);
            _mainWindow.Closing += (_, eventArgs) =>
            {
                if (!_isExiting && _preferences.MinimizeToTray && _tray.IsAvailable)
                {
                    eventArgs.Cancel = true;
                    _mainWindow.Hide();
                    Notify("IoTMate", "工作台已隐藏到系统托盘。", AvaloniaNotificationType.Information);
                }
            };
            SwitchSection(string.IsNullOrWhiteSpace(_preferences.ActiveSection) ? "workspace" : _preferences.ActiveSection);
        }

        base.OnFrameworkInitializationCompleted();
    }

    private Control BuildShell(IClassicDesktopStyleApplicationLifetime desktop)
    {
        _contentHost = new ContentControl();
        _runtimeState = new ATextBlock
        {
            Text = "等待检查",
            FontSize = 13,
            Foreground = Brush("#B8F36B"),
            TextWrapping = TextWrapping.Wrap,
        };
        _statusBar = new ATextBlock
        {
            Text = "准备就绪 · 本地配置已加载",
            FontSize = 12,
            Foreground = Brush("#9BA8B4"),
            TextWrapping = TextWrapping.Wrap,
        };

        var root = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("260,*,330"),
            RowDefinitions = new RowDefinitions("*,Auto"),
            Background = Brush("#0B1016"),
        };
        Add(root, CreateSidebar(), 0, 0);
        Add(root, new Border
        {
            Background = Brush("#0B1016"),
            Child = _contentHost,
        }, 1, 0);
        Add(root, CreateToolRail(), 2, 0);
        Add(root, CreateStatusBar(desktop), 0, 1, 3);
        return root;
    }

    private Control CreateSidebar()
    {
        var navigation = new StackPanel { Spacing = 8 };
        AddNavigation(navigation, "⌂", "工作区", "workspace");
        AddNavigation(navigation, "▤", "工程项目", "engineering");
        AddNavigation(navigation, "⌁", "设备与协议", "devices");
        AddNavigation(navigation, "◇", "代码知识", "code");
        AddNavigation(navigation, "▦", "工程资料", "documents");
        AddNavigation(navigation, "↗", "同步与备份", "sync");
        AddNavigation(navigation, "⚙", "客户端设置", "settings");

        var content = new DockPanel { LastChildFill = true, Margin = new Thickness(24) };
        var footer = new StackPanel { Spacing = 8 };
        footer.Children.Add(new ATextBlock
        {
            Text = "LOCAL-FIRST ENGINEERING",
            FontSize = 10,
            Foreground = Brush("#65717D"),
            LetterSpacing = 1.8,
        });
        footer.Children.Add(new ATextBlock
        {
            Text = "敏感项目留在本机。\n同步需要用户明确启用。",
            FontSize = 12,
            Foreground = Brush("#9BA8B4"),
            TextWrapping = TextWrapping.Wrap,
        });
        DockPanel.SetDock(footer, Dock.Bottom);
        content.Children.Add(footer);
        content.Children.Add(new StackPanel
        {
            Spacing = 30,
            Children =
            {
                new StackPanel
                {
                    Spacing = 12,
                    Children =
                    {
                        new ATextBlock { Text = "IoT", FontSize = 13, Foreground = Brush("#B8F36B"), FontWeight = FontWeight.Bold },
                        new ATextBlock { Text = "MATE", FontSize = 32, Foreground = Brush("#F2F5F0"), FontWeight = FontWeight.Bold },
                        new ATextBlock { Text = "工程从现场开始。", FontSize = 13, Foreground = Brush("#9BA8B4") },
                    },
                },
                navigation,
            },
        });
        return new Border
        {
            Background = Brush("#101720"),
            BorderBrush = Brush("#1E2A35"),
            BorderThickness = new Thickness(0, 0, 1, 0),
            Child = content,
        };
    }

    private void AddNavigation(StackPanel navigation, string glyph, string label, string section)
    {
        AButton button = NavItem(glyph, label, false);
        button.Click += (_, _) => SwitchSection(section);
        _navigationButtons.Add(section, button);
        navigation.Children.Add(button);
    }

    private Control CreateToolRail()
    {
        var stack = new StackPanel { Spacing = 18, Margin = new Thickness(20, 38, 24, 18) };
        stack.Children.Add(new ATextBlock { Text = "TOOL PANEL", FontSize = 11, Foreground = Brush("#65717D"), LetterSpacing = 2 });
        stack.Children.Add(new Border
        {
            Background = Brush("#B8F36B"),
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(18),
            Child = new StackPanel
            {
                Spacing = 8,
                Children =
                {
                    new ATextBlock { Text = "CLIENT CORE", FontSize = 10, Foreground = Brush("#30411D"), LetterSpacing = 1.4 },
                    new ATextBlock { Text = "AtomUI / Avalonia", FontSize = 21, FontWeight = FontWeight.Bold, Foreground = Brush("#16220D") },
                    new ATextBlock { Text = "Windows · Linux · macOS\nNative AOT 路线", FontSize = 12, Foreground = Brush("#30411D") },
                },
            },
        });
        stack.Children.Add(CreateRuntimeRow("Tomur", "本地 AI", "loopback /v1", "#8CC8FF"));
        stack.Children.Add(CreateRuntimeRow("Couplet", "代码知识", "typed MCP v1", "#B8F36B"));
        stack.Children.Add(CreateRuntimeRow("SonnetDB", "工程资料", "RAG + Vector", "#FFB86B"));
        stack.Children.Add(CreateRuntimeRow("GitCandy", "工程同步", "Git protocol", "#D39BFF"));
        var probes = new StackPanel { Spacing = 8 };
        AButton checkTomur = ActionButton("检查 Tomur", "#17232B", "#E8F0EA");
        checkTomur.Click += async (_, _) => await ProbeTomurAsync(checkTomur);
        AButton checkCouplet = ActionButton("检查 Couplet", "#17232B", "#E8F0EA");
        checkCouplet.Click += async (_, _) => await ProbeCoupletAsync(checkCouplet);
        AButton previewGit = ActionButton("生成 Git 预览", "#17232B", "#E8F0EA");
        previewGit.Click += async (_, _) => await PreviewGitAsync(previewGit);
        probes.Children.Add(checkTomur);
        probes.Children.Add(checkCouplet);
        probes.Children.Add(previewGit);
        stack.Children.Add(new Border
        {
            Background = Brush("#101720"),
            BorderBrush = Brush("#1E2A35"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(12),
            Child = probes,
        });
        stack.Children.Add(new Border
        {
            Background = Brush("#101720"),
            BorderBrush = Brush("#1E2A35"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(16),
            Child = new StackPanel
            {
                Spacing = 8,
                Children =
                {
                    new ATextBlock { Text = "PROVIDER STATE", FontSize = 10, Foreground = Brush("#65717D"), LetterSpacing = 1.4 },
                    _runtimeState!,
                    new ATextBlock { Text = "外部能力只有在实际回执返回后才会变为 ready。", FontSize = 11, Foreground = Brush("#65717D"), TextWrapping = TextWrapping.Wrap },
                },
            },
        });
        return new Border
        {
            Background = Brush("#0E151D"),
            BorderBrush = Brush("#1E2A35"),
            BorderThickness = new Thickness(1, 0, 0, 0),
            Child = new AScrollViewer { Content = stack },
        };
    }

    private Control CreateStatusBar(IClassicDesktopStyleApplicationLifetime desktop)
    {
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        AButton notify = ActionButton("通知", "#17232B", "#E8F0EA");
        notify.Click += (_, _) => Notify("IoTMate", "这是一个本地窗口通知。", AvaloniaNotificationType.Information);
        AButton tray = ActionButton("隐藏到托盘", "#17232B", "#E8F0EA");
        tray.Click += (_, _) => HideToTray();
        AButton exit = ActionButton("退出", "#3A2028", "#FFB4C0");
        exit.Click += (_, _) => ExitApplication();
        actions.Children.Add(notify);
        actions.Children.Add(tray);
        actions.Children.Add(exit);

        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        Grid.SetColumn(_statusBar!, 0);
        Grid.SetColumn(actions, 1);
        grid.Children.Add(_statusBar!);
        grid.Children.Add(actions);
        return new Border
        {
            Background = Brush("#0E151D"),
            BorderBrush = Brush("#1E2A35"),
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(20, 10),
            Child = grid,
        };
    }

    private void SwitchSection(string section)
    {
        if (_contentHost is null)
            return;

        _preferences = _preferences with { ActiveSection = section };
        _preferencesStore.Save(_preferences);
        foreach ((string key, AButton button) in _navigationButtons)
        {
            bool active = string.Equals(key, section, StringComparison.Ordinal);
            button.Background = active ? Brush("#1A2A32") : Brushes.Transparent;
            button.Foreground = active ? Brush("#B8F36B") : Brush("#9BA8B4");
        }

        _contentHost.Content = section switch
        {
            "workspace" => BuildWorkspaceView(),
            "engineering" => BuildEngineeringView(),
            "settings" => BuildSettingsView(),
            "devices" => BuildPlaceholderView("设备与协议", "M6 将接入 MQTT、HTTP、Modbus、串口和协议帧工具。M1 保留导航和工具面板边界。"),
            "code" => BuildPlaceholderView("代码知识", "Couplet MCP v1 已有 Core 合同探针。M2 先提供本地工作区和项目识别。"),
            "documents" => BuildPlaceholderView("工程资料", "知识库文本摄取已接入 Core。PDF、DOC 和 DOCX 仍由 SonnetDB #481 跟踪。"),
            "sync" => BuildPlaceholderView("同步与备份", "Git 预览保持只读。远程 push、fetch 和 commit 回执需要用户明确触发。"),
            _ => BuildWorkspaceView(),
        };
    }

    private Control BuildWorkspaceView()
    {
        _workspaceState = new ATextBlock
        {
            Text = _workspacePath is null ? "尚未授权工作区目录" : $"已授权 · {_workspacePath}",
            FontSize = 13,
            Foreground = Brush("#9BA8B4"),
            TextWrapping = TextWrapping.Wrap,
        };
        _workspaceItems = new AListBox { Height = 230, Background = Brush("#0E151D") };
        _projectItems = new AListBox { Height = 150, Background = Brush("#0E151D") };
        _taskItems = new AListBox { Height = 170, Background = Brush("#0E151D") };
        _fileEditorState = new ATextBlock
        {
            Text = "选择工作区内的 UTF-8 文本文件后，内容会出现在这里。保存时要求原始 SHA-256 仍然匹配。",
            FontSize = 12,
            Foreground = Brush("#A6B2BC"),
            TextWrapping = TextWrapping.Wrap,
        };
        _fileEditor = new ATextBox
        {
            Height = 260,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            IsReadOnly = true,
            Background = Brush("#0E151D"),
            Foreground = Brush("#E8F0EA"),
            BorderBrush = Brush("#203440"),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(12),
        };
        _gitPreviewViewer = new ATextBox
        {
            Height = 220,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.NoWrap,
            IsReadOnly = true,
            Background = Brush("#0E151D"),
            Foreground = Brush("#A6B2BC"),
            BorderBrush = Brush("#203440"),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(12),
        };
        _commitMessageEditor = new ATextBox
        {
            PlaceholderText = "预览提交消息，不会创建 commit",
            Height = 42,
            Background = Brush("#0E151D"),
            Foreground = Brush("#E8F0EA"),
            BorderBrush = Brush("#203440"),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(12),
        };

        var actions = new WrapPanel { Orientation = Orientation.Horizontal };
        AButton chooseWorkspace = ActionButton("授权工作区目录", "#B8F36B", "#16220D");
        chooseWorkspace.Click += async (_, _) => await ChooseWorkspaceAsync(chooseWorkspace);
        AButton chooseFile = ActionButton("选择工程文件", "#17232B", "#E8F0EA");
        chooseFile.Click += async (_, _) => await ChooseFileAsync(chooseFile);
        AButton refresh = ActionButton("刷新工作区", "#17232B", "#E8F0EA");
        refresh.Click += async (_, _) => await RefreshWorkspaceAsync(refresh);
        AButton diff = ActionButton("读取 Git diff", "#17232B", "#E8F0EA");
        diff.Click += async (_, _) => await ShowGitDiffAsync(diff);
        AButton build = ActionButton("构建工程", "#17232B", "#E8F0EA");
        build.Click += async (_, _) => await RunWorkspaceTaskAsync(build, WorkspaceTaskKind.Build);
        AButton test = ActionButton("运行测试", "#17232B", "#E8F0EA");
        test.Click += async (_, _) => await RunWorkspaceTaskAsync(test, WorkspaceTaskKind.Test);
        AButton diagnostic = ActionButton("诊断任务", "#17232B", "#E8F0EA");
        diagnostic.Click += async (_, _) => await RunWorkspaceTaskAsync(diagnostic, WorkspaceTaskKind.Diagnostic);
        AButton saveFile = ActionButton("保存编辑内容", "#17232B", "#E8F0EA");
        saveFile.Click += async (_, _) => await SaveEditedFileAsync(saveFile);
        AButton previewCommit = ActionButton("预览 commit", "#17232B", "#E8F0EA");
        previewCommit.Click += async (_, _) => await PreviewCommitAsync(previewCommit);
        AButton blockedScript = ActionButton("C# Script 状态", "#3A2028", "#FFB4C0");
        blockedScript.Click += (_, _) => ShowBlockedScriptState(blockedScript);
        actions.Children.Add(chooseWorkspace);
        var projectSettings = ActionButton("创建或配置项目", "#17232B", "#E8F0EA");
        projectSettings.Click += (_, _) => SwitchSection("engineering");
        actions.Children.Add(projectSettings);
        actions.Children.Add(chooseFile);
        actions.Children.Add(refresh);
        actions.Children.Add(diff);
        actions.Children.Add(build);
        actions.Children.Add(test);
        actions.Children.Add(diagnostic);
        actions.Children.Add(saveFile);
        actions.Children.Add(previewCommit);
        actions.Children.Add(blockedScript);

        var content = new StackPanel { Spacing = 22, Margin = new Thickness(42, 38, 42, 24) };
        content.Children.Add(new StackPanel
        {
            Spacing = 12,
            Children =
            {
                new ATextBlock { Text = "ENGINEERING WORKSPACE / M1 → M2", FontSize = 11, Foreground = Brush("#B8F36B"), LetterSpacing = 2 },
                new ATextBlock { Text = "本地工作区，\n从一个授权目录开始。", FontSize = 42, FontWeight = FontWeight.Bold, Foreground = Brush("#F2F5F0"), LineHeight = 48 },
                new ATextBlock { Text = "工作区路径由用户通过原生文件夹选择器明确授权。M2 首个切片提供目录浏览、UTF-8 文本读取、哈希保护写入、Git 只读检查和 .NET 项目识别。", FontSize = 15, Foreground = Brush("#A6B2BC"), MaxWidth = 760, TextWrapping = TextWrapping.Wrap },
            },
        });
        content.Children.Add(actions);
        content.Children.Add(new Border
        {
            Background = Brush("#111C25"),
            BorderBrush = Brush("#203440"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(18),
            Child = new StackPanel
            {
                Spacing = 10,
                Children =
                {
                    new ATextBlock { Text = "WORKSPACE AUTHORIZATION", FontSize = 10, Foreground = Brush("#65717D"), LetterSpacing = 1.6 },
                    _workspaceState,
                    new ATextBlock { Text = "授权只保存在本机偏好设置。凭据、密钥、模型和构建目录不会由此步骤上传。", FontSize = 12, Foreground = Brush("#A6B2BC"), TextWrapping = TextWrapping.Wrap },
                },
            },
        });
        content.Children.Add(SectionCard("DIRECTORY BROWSER", _workspaceItems));
        content.Children.Add(SectionCard("PROJECT RECOGNITION", _projectItems));
        content.Children.Add(SectionCard("TEXT EDITOR", new StackPanel
        {
            Spacing = 10,
            Children = { _fileEditorState, _fileEditor },
        }));
        content.Children.Add(SectionCard("GIT DIFF / COMMIT PREVIEW", new StackPanel
        {
            Spacing = 10,
            Children = { _commitMessageEditor, _gitPreviewViewer },
        }));
        content.Children.Add(SectionCard("TASK RECEIPTS", _taskItems));
        return new AScrollViewer { Content = content };
    }

    private static Control SectionCard(string title, Control content)
        => new Border
        {
            Background = Brush("#111C25"),
            BorderBrush = Brush("#203440"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(18),
            Child = new StackPanel
            {
                Spacing = 10,
                Children =
                {
                    new ATextBlock { Text = title, FontSize = 10, Foreground = Brush("#65717D"), LetterSpacing = 1.6 },
                    content,
                },
            },
        };

    private Control BuildSettingsView()
    {
        ClientPlatformInfo platform = ClientPlatformMatrix.Current;
        var content = new StackPanel { Spacing = 20, Margin = new Thickness(42, 38, 42, 24) };
        content.Children.Add(new ATextBlock { Text = "CLIENT SETTINGS", FontSize = 11, Foreground = Brush("#B8F36B"), LetterSpacing = 2 });
        content.Children.Add(new ATextBlock { Text = "本地路径与平台矩阵", FontSize = 36, FontWeight = FontWeight.Bold, Foreground = Brush("#F2F5F0") });
        content.Children.Add(SectionCard("LOCAL DATA", new StackPanel
        {
            Spacing = 7,
            Children =
            {
                SettingLine("Config", _preferencesStore.Paths.ConfigDirectory),
                SettingLine("Data", _preferencesStore.Paths.DataDirectory),
                SettingLine("Cache", _preferencesStore.Paths.CacheDirectory),
                SettingLine("Logs", _preferencesStore.Paths.LogDirectory),
            },
        }));
        content.Children.Add(SectionCard("PLATFORM MATRIX", new StackPanel
        {
            Spacing = 7,
            Children =
            {
                SettingLine("OS", platform.OperatingSystem),
                SettingLine("Architecture", platform.Architecture),
                SettingLine("RID", platform.RuntimeIdentifier),
                SettingLine("Folder picker", platform.FolderPicker ? "available" : "unavailable"),
                SettingLine("Notifications", platform.InWindowNotifications ? "in-window" : "unavailable"),
                SettingLine("Native tray", platform.NativeTrayAdapter ? (_tray.IsAvailable ? "running" : "adapter unavailable") : "planned adapter"),
            },
        }));
        AButton trayPreference = ActionButton(
            _preferences.MinimizeToTray ? "关闭关闭窗口时隐藏到托盘" : "启用关闭窗口时隐藏到托盘",
            "#17232B",
            "#E8F0EA");
        trayPreference.Click += (_, _) =>
        {
            _preferences = _preferences with { MinimizeToTray = !_preferences.MinimizeToTray };
            _preferencesStore.Save(_preferences);
            SwitchSection("settings");
            Notify("IoTMate", _preferences.MinimizeToTray ? "已启用关闭窗口时隐藏到托盘。" : "已关闭关闭窗口时隐藏到托盘。", AvaloniaNotificationType.Information);
        };
        content.Children.Add(trayPreference);
        return new AScrollViewer { Content = content };
    }

    private static ATextBlock SettingLine(string name, string value)
        => new()
        {
            Text = $"{name}  {value}",
            FontSize = 12,
            Foreground = Brush("#A6B2BC"),
            TextWrapping = TextWrapping.Wrap,
        };

    private static Control BuildPlaceholderView(string title, string description)
        => new Border
        {
            Margin = new Thickness(42, 38),
            Background = Brush("#111C25"),
            BorderBrush = Brush("#203440"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(24),
            Child = new StackPanel
            {
                Spacing = 14,
                Children =
                {
                    new ATextBlock { Text = "FOUNDATION SURFACE", FontSize = 11, Foreground = Brush("#B8F36B"), LetterSpacing = 2 },
                    new ATextBlock { Text = title, FontSize = 34, FontWeight = FontWeight.Bold, Foreground = Brush("#F2F5F0") },
                    new ATextBlock { Text = description, FontSize = 15, Foreground = Brush("#A6B2BC"), TextWrapping = TextWrapping.Wrap },
                },
            },
        };

    private async Task ChooseWorkspaceAsync(AButton button)
    {
        if (_mainWindow is null)
            return;
        button.Content = "打开选择器…";
        try
        {
            IReadOnlyList<IStorageFolder> folders = await _mainWindow.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
            {
                AllowMultiple = false,
                Title = "选择 IoTMate 工作区",
            });
            IStorageFolder? folder = folders.FirstOrDefault();
            if (folder is null)
            {
                SetStatus("工作区授权已取消。");
                return;
            }

            string path = folder.Path.LocalPath;
            string? bookmark = folder.CanBookmark ? await folder.SaveBookmarkAsync() : null;
            WorkspaceGrant? grant = WorkspaceAuthorization.CreateGrant(path, bookmark);
            if (grant is null)
            {
                SetStatus("选择的路径不可用，未保存工作区授权。");
                Notify("IoTMate", "工作区目录不可用。", AvaloniaNotificationType.Warning);
                return;
            }

            _workspacePath = grant.RootPath;
            _preferences = _preferences with { WorkspacePath = grant.RootPath, WorkspaceBookmark = grant.Bookmark };
            _preferencesStore.Save(_preferences);
            SetStatus($"已授权工作区 · {grant.RootPath}");
            Notify("IoTMate", "工作区授权已保存到本机配置。", AvaloniaNotificationType.Success);
            await RefreshWorkspaceAsync(button);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            SetStatus("工作区选择失败 · " + exception.Message);
            Notify("IoTMate", "无法读取选择的工作区。", AvaloniaNotificationType.Error);
        }
        finally
        {
            button.Content = "授权工作区目录";
        }
    }

    private async Task ChooseFileAsync(AButton button)
    {
        if (_mainWindow is null)
            return;
        button.Content = "选择文件…";
        try
        {
            IReadOnlyList<IStorageFile> files = await _mainWindow.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                AllowMultiple = false,
                Title = "选择工程文件",
            });
            IStorageFile? file = files.FirstOrDefault();
            if (file is null)
            {
                SetStatus("文件选择已取消。");
                return;
            }

            string filePath = file.Path.LocalPath;
            if (_workspacePath is null || !WorkspaceAuthorization.Contains(
                    new WorkspaceGrant(_workspacePath, _preferences.WorkspaceBookmark, DateTimeOffset.MinValue),
                    filePath))
            {
                SetStatus("文件未落在已授权工作区内，未读取内容。");
                Notify("IoTMate", "文件选择超出工作区授权边界。", AvaloniaNotificationType.Warning);
                return;
            }

            string relativePath = Path.GetRelativePath(_workspacePath, filePath);
            WorkspaceFileSnapshot snapshot = await _workspace.ReadTextAsync(_workspacePath, relativePath);
            _editedRelativePath = snapshot.RelativePath;
            _editedSha256 = snapshot.Sha256;
            if (_fileEditor is not null)
            {
                _fileEditor.Text = snapshot.Text;
                _fileEditor.IsReadOnly = false;
            }
            if (_fileEditorState is not null)
                _fileEditorState.Text = $"编辑中 · {snapshot.RelativePath} · 原始 SHA-256 {snapshot.Sha256[..16]}…";
            SetStatus($"已读取 {snapshot.RelativePath} · SHA-256 {snapshot.Sha256[..16]}…");
            Notify("IoTMate", $"已读取 {snapshot.RelativePath}，内容保持在本机。", AvaloniaNotificationType.Success);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            SetStatus("文件读取失败 · " + exception.Message);
            Notify("IoTMate", "文件读取失败。", AvaloniaNotificationType.Error);
        }
        finally
        {
            button.Content = "选择工程文件";
        }
    }

    private async Task RefreshWorkspaceAsync(AButton button)
    {
        if (_workspacePath is null || _workspaceItems is null || _projectItems is null)
        {
            SetStatus("请先授权一个工作区目录。");
            return;
        }

        button.Content = "刷新中…";
        try
        {
            IReadOnlyList<WorkspaceItem> items = await _workspace.ListAsync(_workspacePath);
            _workspaceItems.ItemsSource = items.Select(static item => item.Kind == WorkspaceItemKind.Directory
                ? $"📁 {item.RelativePath}"
                : $"📄 {item.RelativePath}  ·  {item.SizeBytes} bytes").ToArray();
            IReadOnlyList<WorkspaceProjectInfo> projects = _workspace.DiscoverProjects(_workspacePath);
            _projectItems.ItemsSource = projects.Count == 0
                ? ["未发现 .NET solution、project 或 central package 文件。"]
                : projects.Select(static project => $"{project.ProjectType}  ·  {project.RelativePath}").ToArray();
            if (_workspaceState is not null)
                _workspaceState.Text = $"已授权 · {_workspacePath} · {items.Count} 个顶层项目 · {projects.Count} 个工程描述文件";

            GitWorkspaceDetails details = await _gitDetails.InspectAsync(_workspacePath);
            SetStatus(details.State == "ready"
                ? $"Git · {details.Branch ?? "detached"} · {details.ChangedPaths.Count} 个变更"
                : details.Detail ?? "Git 未连接");
            _runtimeState!.Text = details.State == "ready" ? $"Git · {details.Branch ?? "detached"}" : "工作区已读取 · Git 未连接";
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            SetStatus("工作区刷新失败 · " + exception.Message);
            Notify("IoTMate", "工作区刷新失败。", AvaloniaNotificationType.Error);
        }
        finally
        {
            button.Content = "刷新工作区";
        }
    }

    private async Task ShowGitDiffAsync(AButton button)
    {
        if (string.IsNullOrWhiteSpace(_workspacePath))
        {
            SetStatus("请先授权一个工作区目录。");
            return;
        }

        button.Content = "读取 diff…";
        try
        {
            WorkspaceGitDiff diff = await _gitDetails.DiffAsync(_workspacePath);
            string summary = diff.State == "ready"
                ? diff.Patch.Length == 0 ? "没有未提交的工作区 diff。" : $"Git diff 已读取 · {diff.Patch.Length} 个字符"
                : diff.Detail ?? "Git diff 不可用";
            SetStatus(summary);
            AddTaskHistory($"Git diff · {diff.State} · {summary}");
            Notify("Git diff", summary, diff.State == "ready" ? AvaloniaNotificationType.Success : AvaloniaNotificationType.Warning);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            SetStatus("Git diff 失败 · " + exception.Message);
            AddTaskHistory("Git diff · failed · " + exception.Message);
            Notify("Git diff", "读取 Git diff 失败。", AvaloniaNotificationType.Error);
        }
        finally
        {
            button.Content = "读取 Git diff";
        }
    }

    private async Task SaveEditedFileAsync(AButton button)
    {
        if (string.IsNullOrWhiteSpace(_workspacePath) || _fileEditor is null || string.IsNullOrWhiteSpace(_editedRelativePath) || string.IsNullOrWhiteSpace(_editedSha256))
        {
            SetStatus("请先选择一个工作区内的 UTF-8 文本文件。");
            return;
        }

        button.Content = "保存中…";
        try
        {
            WorkspaceFileSnapshot snapshot = await _workspace.WriteTextAsync(
                _workspacePath,
                _editedRelativePath,
                _fileEditor.Text ?? string.Empty,
                _editedSha256);
            _editedSha256 = snapshot.Sha256;
            if (_fileEditorState is not null)
                _fileEditorState.Text = $"已保存 · {snapshot.RelativePath} · 新 SHA-256 {snapshot.Sha256[..16]}…";
            SetStatus($"已保存 {snapshot.RelativePath} · SHA-256 {snapshot.Sha256[..16]}…");
            AddTaskHistory($"Write · succeeded · {snapshot.RelativePath}");
            Notify("Workspace", "文件已通过 hash protection 保存到本机工作区。", AvaloniaNotificationType.Success);
        }
        catch (InvalidOperationException exception)
        {
            SetStatus("保存被拒绝 · " + exception.Message);
            AddTaskHistory("Write · conflict · " + (_editedRelativePath ?? "unknown"));
            Notify("Workspace", "文件在编辑期间发生变化，保存被阻止。", AvaloniaNotificationType.Warning);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            SetStatus("保存失败 · " + exception.Message);
            AddTaskHistory("Write · failed · " + (_editedRelativePath ?? "unknown"));
            Notify("Workspace", "文件保存失败。", AvaloniaNotificationType.Error);
        }
        finally
        {
            button.Content = "保存编辑内容";
        }
    }

    private async Task PreviewCommitAsync(AButton button)
    {
        if (string.IsNullOrWhiteSpace(_workspacePath))
        {
            SetStatus("请先授权一个工作区目录。");
            return;
        }

        button.Content = "预览中…";
        try
        {
            string message = _commitMessageEditor?.Text ?? string.Empty;
            GitCommitPreview preview = await _gitDetails.CreateCommitPreviewAsync(_workspacePath, message);
            if (_gitPreviewViewer is not null)
            {
                _gitPreviewViewer.Text = string.Join(
                    Environment.NewLine,
                    $"state: {preview.State}",
                    $"branch: {preview.Branch ?? "(detached)"}",
                    $"head: {preview.HeadRevision ?? "(none)"}",
                    $"message: {preview.Message}",
                    $"included: {string.Join(", ", preview.IncludedPaths)}",
                    $"excluded: {string.Join(", ", preview.ExcludedPaths)}",
                    $"diff stat: {preview.DiffStat ?? "(none)"}",
                    preview.Detail ?? string.Empty);
            }
            SetStatus(preview.Detail ?? $"commit preview · {preview.State}");
            AddTaskHistory($"Commit preview · {preview.State} · {preview.PendingChanges} 个待提交路径");
            Notify("Git commit preview", preview.Detail ?? preview.State, preview.State == "ready" ? AvaloniaNotificationType.Success : AvaloniaNotificationType.Warning);
        }
        finally
        {
            button.Content = "预览 commit";
        }
    }

    private void ShowBlockedScriptState(AButton button)
    {
        WorkspaceTaskReceipt receipt = _tasks.CSharpScriptBlocked(_workspacePath ?? Environment.CurrentDirectory, null);
        SetStatus(receipt.Detail ?? "C# Script blocked");
        AddTaskHistory($"C# Script · {receipt.State}");
        Notify("C# Script", receipt.Detail ?? "执行已阻止。", AvaloniaNotificationType.Warning);
        button.Content = "C# Script 已阻止";
        _ = Task.Delay(TimeSpan.FromSeconds(2)).ContinueWith(_ => button.Content = "C# Script 状态", TaskScheduler.FromCurrentSynchronizationContext());
    }

    private async Task RunWorkspaceTaskAsync(AButton button, WorkspaceTaskKind kind)
    {
        if (string.IsNullOrWhiteSpace(_workspacePath))
        {
            SetStatus("请先授权一个工作区目录。");
            return;
        }

        string originalContent = button.Content?.ToString() ?? "任务";
        button.Content = kind switch
        {
            WorkspaceTaskKind.Build => "构建中…",
            WorkspaceTaskKind.Test => "测试中…",
            _ => "诊断中…",
        };
        try
        {
            string? target = FindPreferredDotnetTarget(_workspacePath);
            WorkspaceTaskReceipt receipt = kind switch
            {
                WorkspaceTaskKind.Build => await _tasks.BuildAsync(_workspacePath, target),
                WorkspaceTaskKind.Test => await _tasks.TestAsync(_workspacePath, target),
                WorkspaceTaskKind.Diagnostic => await _tasks.DiagnosticAsync(_workspacePath),
                _ => _tasks.CSharpScriptBlocked(_workspacePath, target),
            };
            string targetText = receipt.TargetPath is null ? string.Empty : $" · {receipt.TargetPath}";
            string summary = $"{receipt.Kind} · {receipt.State}{targetText}";
            SetStatus(receipt.Detail is { Length: > 0 } ? $"{summary} · {receipt.Detail}" : summary);
            _runtimeState!.Text = $"任务 · {receipt.State}";
            AddTaskHistory(summary);
            Notify("IoTMate task", summary, receipt.State == WorkspaceTaskState.Succeeded ? AvaloniaNotificationType.Success : AvaloniaNotificationType.Warning);
        }
        finally
        {
            button.Content = originalContent;
        }
    }

    private string? FindPreferredDotnetTarget(string workspacePath)
        => _workspace.DiscoverProjects(workspacePath)
            .OrderByDescending(static project => project.RelativePath.EndsWith(".slnx", StringComparison.OrdinalIgnoreCase))
            .ThenByDescending(static project => project.RelativePath.EndsWith(".sln", StringComparison.OrdinalIgnoreCase))
            .ThenBy(static project => project.RelativePath, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault(static project => project.ProjectType is "dotnet-solution" or "dotnet-csharp")
            ?.RelativePath;

    private void AddTaskHistory(string text)
    {
        _taskHistory.Insert(0, $"{DateTimeOffset.Now:HH:mm:ss}  {text}");
        if (_taskHistory.Count > 20)
            _taskHistory.RemoveAt(_taskHistory.Count - 1);
        if (_taskItems is not null)
            _taskItems.ItemsSource = _taskHistory.ToArray();
    }

    private async Task ProbeTomurAsync(AButton button)
        => await RunProbeAsync(button, "Tomur", _probes.CheckTomurAsync);

    private async Task ProbeCoupletAsync(AButton button)
    {
        string workspace = _workspacePath ?? Environment.CurrentDirectory;
        string database = Environment.GetEnvironmentVariable("IOTMATE_COUPLET_DB")
            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "IoTMate", "couplet");
        await RunProbeAsync(button, "Couplet", token => _probes.CheckCoupletAsync(workspace, database, token));
    }

    private async Task ProbeSonnetDbAsync(AButton button)
        => await RunProbeAsync(button, "SonnetDB", _probes.CheckSonnetDbAsync);

    private async Task PreviewGitAsync(AButton button)
    {
        string workspace = _workspacePath ?? Environment.CurrentDirectory;
        button.Content = "读取 Git…";
        try
        {
            GitSyncPreview preview = await _git.PreviewAsync(workspace);
            SetStatus(preview.Detail ?? preview.State);
            _runtimeState!.Text = preview.State == "ready"
                ? $"Git 预览 · {preview.PendingChanges} 个待同步路径"
                : "Git 不可用";
        }
        finally
        {
            button.Content = "生成 Git 预览";
        }
    }

    private async Task RunProbeAsync(AButton button, string provider, Func<CancellationToken, Task<IntegrationStatus>> probe)
    {
        button.Content = $"检查 {provider}…";
        try
        {
            IntegrationStatus status = await probe(CancellationToken.None);
            SetStatus(status.Detail ?? status.State);
            _runtimeState!.Text = $"{status.Provider} · {status.State}";
            Notify(provider, status.Detail ?? status.State, status.Available ? AvaloniaNotificationType.Success : AvaloniaNotificationType.Warning);
        }
        finally
        {
            button.Content = $"检查 {provider}";
        }
    }

    private void HideToTray()
    {
        if (_mainWindow is null)
            return;
        if (!_tray.IsAvailable)
        {
            SetStatus("当前平台没有可用的原生托盘适配器，窗口保持打开。");
            Notify("IoTMate", "当前平台没有可用的原生托盘适配器。", AvaloniaNotificationType.Warning);
            return;
        }

        _mainWindow.Hide();
        Notify("IoTMate", "工作台已隐藏到系统托盘。", AvaloniaNotificationType.Information);
    }

    private void RestoreFromTray()
    {
        if (_mainWindow is null)
            return;
        _mainWindow.Show();
        _mainWindow.Activate();
        SetStatus("已从系统托盘恢复工作台。");
    }

    private void ExitApplication()
    {
        _isExiting = true;
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            desktop.Shutdown();
    }

    private void Notify(string title, string message, AvaloniaNotificationType type)
    {
        if (!_preferences.NotificationsEnabled || _notificationManager is null)
            return;
        _notificationManager.Show(new AvaloniaNotification(title, message, type, TimeSpan.FromSeconds(4), null, null));
    }

    private void SetStatus(string message)
    {
        if (_statusBar is not null)
            _statusBar.Text = message;
    }

    private static Control CreateRuntimeRow(string name, string role, string contract, string accent)
        => new Border
        {
            Background = Brush("#101720"),
            BorderBrush = Brush("#1E2A35"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(14),
            Child = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"),
                Children =
                {
                    new Border { Width = 7, Height = 7, CornerRadius = new CornerRadius(4), Background = Brush(accent), Margin = new Thickness(0, 6, 10, 0) },
                    new StackPanel { Spacing = 3, Children = { new ATextBlock { Text = name, FontSize = 14, Foreground = Brush("#E9F0EB"), FontWeight = FontWeight.SemiBold }, new ATextBlock { Text = role, FontSize = 11, Foreground = Brush("#65717D") } } },
                    new ATextBlock { Text = contract, FontSize = 10, Foreground = Brush(accent), VerticalAlignment = VerticalAlignment.Center },
                },
            },
        };

    private static AButton NavItem(string glyph, string label, bool active)
        => new()
        {
            Content = $"{glyph}    {label}",
            HorizontalContentAlignment = HorizontalAlignment.Left,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Padding = new Thickness(14, 11),
            Background = active ? Brush("#1A2A32") : Brushes.Transparent,
            Foreground = active ? Brush("#B8F36B") : Brush("#9BA8B4"),
            BorderBrush = Brushes.Transparent,
            FontSize = 13,
        };

    private static AButton ActionButton(string text, string background, string foreground)
        => new()
        {
            Content = text,
            Padding = new Thickness(18, 11),
            Margin = new Thickness(0, 0, 10, 0),
            Background = Brush(background),
            Foreground = Brush(foreground),
            BorderBrush = Brush(background),
            CornerRadius = new CornerRadius(8),
            FontSize = 12,
        };

    private static SolidColorBrush Brush(string color) => new(Color.Parse(color));

    private static void Add(Grid grid, Control control, int column, int row, int columnSpan = 1)
    {
        Grid.SetColumn(control, column);
        Grid.SetRow(control, row);
        Grid.SetColumnSpan(control, columnSpan);
        grid.Children.Add(control);
    }
}
