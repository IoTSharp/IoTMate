using AtomUI;
using AtomUI.DesignLanguages.AntDesign;
using AtomUI.Desktop.Controls;
using AtomUI.Fonts.AlibabaSans;
using AtomUI.Localization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Layout;
using Avalonia.Media;
using IoTMate.Contracts;
using IoTMate.Core;
using AButton = Avalonia.Controls.Button;
using AScrollViewer = Avalonia.Controls.ScrollViewer;
using ATextBlock = Avalonia.Controls.TextBlock;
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

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.MainWindow = new AWindow
            {
                Title = ProductIdentity.Name,
                Width = 1480,
                Height = 940,
                MinWidth = 1120,
                MinHeight = 720,
                Background = new SolidColorBrush(Color.Parse("#0B1016")),
                Content = BuildHome(),
            };
        }

        base.OnFrameworkInitializationCompleted();
    }

    private Control BuildHome()
    {
        ProductInfo product = ProductMetadata.Current;
        var activity = new ATextBlock
        {
            Text = "准备就绪 · 尚未连接外部运行时",
            FontSize = 13,
            Foreground = Brush("#9BA8B4"),
            TextWrapping = TextWrapping.Wrap,
        };
        var runtimeState = new ATextBlock
        {
            Text = "等待检查",
            FontSize = 13,
            Foreground = Brush("#B8F36B"),
        };

        var root = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("260,*,330"),
            RowDefinitions = new RowDefinitions("*,Auto"),
            Background = Brush("#0B1016"),
        };
        Add(root, CreateSidebar(), 0, 0);
        Add(root, CreateWorkspaceSurface(activity, runtimeState), 1, 0);
        Add(root, CreateRuntimeRail(runtimeState), 2, 0);
        Add(root, new ATextBlock
        {
            Text = $"IoTMate {product.Version} · {product.Domain} · AtomUI/Avalonia desktop client",
            FontSize = 11,
            Foreground = Brush("#65717D"),
            Margin = new Thickness(24, 10, 24, 18),
        }, 0, 1, 3);
        return root;
    }

    private Control CreateSidebar()
    {
        var navigation = new StackPanel { Spacing = 8 };
        navigation.Children.Add(NavItem("⌂", "工作区", true));
        navigation.Children.Add(NavItem("⌁", "设备与协议", false));
        navigation.Children.Add(NavItem("◇", "代码知识", false));
        navigation.Children.Add(NavItem("▦", "工程资料", false));
        navigation.Children.Add(NavItem("↗", "同步与备份", false));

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

    private Control CreateWorkspaceSurface(ATextBlock activity, ATextBlock runtimeState)
    {
        var content = new StackPanel { Spacing = 24, Margin = new Thickness(42, 38, 42, 18) };
        content.Children.Add(new StackPanel
        {
            Spacing = 12,
            Children =
            {
                new ATextBlock { Text = "ENGINEERING WORKSPACE / 01", FontSize = 11, Foreground = Brush("#B8F36B"), LetterSpacing = 2 },
                new ATextBlock { Text = "把设备、代码和资料\n放进同一条证据链。", FontSize = 42, FontWeight = FontWeight.Bold, Foreground = Brush("#F2F5F0"), LineHeight = 48 },
                new ATextBlock { Text = "IoTMate 是本地优先的 IoT 工程客户端。AtomUI/Avalonia 负责桌面工作台，Tomur、Couplet、SonnetDB 和 GitCandy 通过稳定合同协作。", FontSize = 15, Foreground = Brush("#A6B2BC"), MaxWidth = 720, TextWrapping = TextWrapping.Wrap },
            },
        });

        var actionRow = new WrapPanel { Orientation = Orientation.Horizontal };
        AButton checkTomur = ActionButton("检查 Tomur", "#B8F36B", "#16220D");
        checkTomur.Click += async (_, _) => await ProbeTomurAsync(checkTomur, activity, runtimeState);
        AButton checkCouplet = ActionButton("检查 Couplet", "#1A2732", "#E8F0EA");
        checkCouplet.Click += async (_, _) => await ProbeCoupletAsync(checkCouplet, activity, runtimeState);
        AButton checkSonnetDb = ActionButton("检查 SonnetDB", "#1A2732", "#E8F0EA");
        checkSonnetDb.Click += async (_, _) => await ProbeSonnetDbAsync(checkSonnetDb, activity, runtimeState);
        AButton previewGit = ActionButton("生成 Git 预览", "#1A2732", "#E8F0EA");
        previewGit.Click += async (_, _) => await PreviewGitAsync(previewGit, activity, runtimeState);
        actionRow.Children.Add(checkTomur);
        actionRow.Children.Add(checkCouplet);
        actionRow.Children.Add(checkSonnetDb);
        actionRow.Children.Add(previewGit);
        content.Children.Add(actionRow);

        var cards = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,*"),
            RowDefinitions = new RowDefinitions("Auto,Auto"),
            ColumnSpacing = 14,
            RowSpacing = 14,
        };
        Add(cards, FeatureCard("01", "代码知识", "Couplet MCP\nworkspace_status · code_search · symbol_get", "PREVIEW", "#B8F36B"), 0, 0);
        Add(cards, FeatureCard("02", "本地 AI", "Tomur loopback\nmodels · chat completions · embeddings", "LOCAL", "#8CC8FF"), 1, 0);
        Add(cards, FeatureCard("03", "工程资料", "SonnetDB RAG\nDocument · FullText · Vector · Hybrid", "RAG", "#FFB86B"), 0, 1);
        Add(cards, FeatureCard("04", "版本同步", "GitCandy via Git\npreview · excluded paths · commit receipt", "EXPLICIT", "#D39BFF"), 1, 1);
        content.Children.Add(cards);

        content.Children.Add(new Border
        {
            Background = Brush("#111C25"),
            BorderBrush = Brush("#203440"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(18),
            Child = new StackPanel
            {
                Spacing = 7,
                Children =
                {
                    new ATextBlock { Text = "CURRENT HANDOFF", FontSize = 10, Foreground = Brush("#65717D"), LetterSpacing = 1.6 },
                    activity,
                    new ATextBlock { Text = "PDF / DOCX 文档解析由 SonnetDB #481 跟踪。当前知识库切片只接受 Markdown 和纯文本。", FontSize = 12, Foreground = Brush("#A6B2BC"), TextWrapping = TextWrapping.Wrap },
                },
            },
        });
        return new AScrollViewer { Content = content };
    }

    private Control CreateRuntimeRail(ATextBlock runtimeState)
    {
        var stack = new StackPanel { Spacing = 18, Margin = new Thickness(20, 38, 24, 18) };
        stack.Children.Add(new ATextBlock { Text = "RUNTIME", FontSize = 11, Foreground = Brush("#65717D"), LetterSpacing = 2 });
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
                    new ATextBlock { Text = "跨平台原生桌面 UI\nNative AOT 路线", FontSize = 12, Foreground = Brush("#30411D") },
                },
            },
        });
        stack.Children.Add(CreateRuntimeRow("Tomur", "本地 AI", "loopback /v1", "#8CC8FF"));
        stack.Children.Add(CreateRuntimeRow("Couplet", "代码知识", "typed MCP v1", "#B8F36B"));
        stack.Children.Add(CreateRuntimeRow("SonnetDB", "工程资料", "RAG + Vector", "#FFB86B"));
        stack.Children.Add(CreateRuntimeRow("GitCandy", "工程同步", "Git protocol", "#D39BFF"));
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
                    runtimeState,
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

    private static Control FeatureCard(string number, string title, string body, string tag, string accent)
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
                    new Grid
                    {
                        ColumnDefinitions = new ColumnDefinitions("*,Auto"),
                        Children =
                        {
                            new ATextBlock { Text = number, FontSize = 11, Foreground = Brush(accent), LetterSpacing = 1.3 },
                            CreateTag(tag, accent),
                        },
                    },
                    new ATextBlock { Text = title, FontSize = 20, Foreground = Brush("#F2F5F0"), FontWeight = FontWeight.SemiBold },
                    new ATextBlock { Text = body, FontSize = 12, Foreground = Brush("#9BA8B4"), TextWrapping = TextWrapping.Wrap },
                },
            },
        };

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

    private static Control CreateTag(string text, string accent)
    {
        var tag = new Border
        {
            Background = Brush("#17232B"),
            CornerRadius = new CornerRadius(5),
            Padding = new Thickness(7, 3),
            Child = new ATextBlock { Text = text, FontSize = 9, Foreground = Brush(accent), LetterSpacing = 1 },
        };
        Grid.SetColumn(tag, 1);
        return tag;
    }

    private async Task ProbeTomurAsync(AButton button, ATextBlock activity, ATextBlock runtimeState)
        => await RunProbeAsync(button, activity, runtimeState, "Tomur", _probes.CheckTomurAsync);

    private async Task ProbeCoupletAsync(AButton button, ATextBlock activity, ATextBlock runtimeState)
    {
        string workspace = Environment.GetEnvironmentVariable("IOTMATE_WORKSPACE") ?? Environment.CurrentDirectory;
        string database = Environment.GetEnvironmentVariable("IOTMATE_COUPLET_DB")
            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "IoTMate", "couplet");
        await RunProbeAsync(button, activity, runtimeState, "Couplet", token => _probes.CheckCoupletAsync(workspace, database, token));
    }

    private async Task ProbeSonnetDbAsync(AButton button, ATextBlock activity, ATextBlock runtimeState)
        => await RunProbeAsync(button, activity, runtimeState, "SonnetDB", _probes.CheckSonnetDbAsync);

    private async Task PreviewGitAsync(AButton button, ATextBlock activity, ATextBlock runtimeState)
    {
        string workspace = Environment.GetEnvironmentVariable("IOTMATE_WORKSPACE") ?? Environment.CurrentDirectory;
        button.Content = "读取 Git…";
        try
        {
            GitSyncPreview preview = await _git.PreviewAsync(workspace);
            activity.Text = preview.Detail ?? preview.State;
            runtimeState.Text = preview.State == "ready"
                ? $"Git 预览 · {preview.PendingChanges} 个待同步路径"
                : "Git 不可用";
        }
        finally
        {
            button.Content = "生成 Git 预览";
        }
    }

    private static async Task RunProbeAsync(
        AButton button,
        ATextBlock activity,
        ATextBlock runtimeState,
        string provider,
        Func<CancellationToken, Task<IntegrationStatus>> probe)
    {
        button.Content = $"检查 {provider}…";
        try
        {
            IntegrationStatus status = await probe(CancellationToken.None);
            activity.Text = status.Detail ?? status.State;
            runtimeState.Text = $"{status.Provider} · {status.State}";
        }
        finally
        {
            button.Content = $"检查 {provider}";
        }
    }

    private static SolidColorBrush Brush(string color) => new(Color.Parse(color));

    private static void Add(Grid grid, Control control, int column, int row, int columnSpan = 1)
    {
        Grid.SetColumn(control, column);
        Grid.SetRow(control, row);
        Grid.SetColumnSpan(control, columnSpan);
        grid.Children.Add(control);
    }
}
