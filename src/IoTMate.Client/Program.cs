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
    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.MainWindow = new AWindow
            {
                Title = ProductIdentity.Name,
                Width = 1440,
                Height = 920,
                MinWidth = 1080,
                MinHeight = 680,
                Content = BuildHome()
            };
        }

        base.OnFrameworkInitializationCompleted();
    }

    private static Control BuildHome()
    {
        ProductInfo product = ProductMetadata.Current;
        var root = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,*,Auto"),
            ColumnDefinitions = new ColumnDefinitions("260,*,320"),
            Margin = new Thickness(24)
        };

        Add(root, new ATextBlock
        {
            Text = "IoTMate",
            FontSize = 26,
            FontWeight = FontWeight.SemiBold,
            VerticalAlignment = VerticalAlignment.Center
        }, 0, 0);

        Add(root, new ATextBlock
        {
            Text = "本地优先的 IoT 工程工作台",
            FontSize = 16,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(22, 0)
        }, 1, 0);

        Add(root, new ATextBlock
        {
            Text = "Tomur 本地 AI · Couplet 代码知识 · SonnetDB 工程数据",
            FontSize = 13,
            Foreground = Brushes.Gray,
            VerticalAlignment = VerticalAlignment.Center
        }, 2, 0);

        Add(root, CreatePanel("工作区", "项目、设备、协议和 HMI 将在这里展开。"), 0, 1);
        Add(root, CreateStartPanel(), 1, 1);
        Add(root, CreateRuntimePanel(), 2, 1);

        Add(root, new ATextBlock
        {
            Text = $"{product.Name} {product.Version} · {product.Domain}",
            FontSize = 12,
            Foreground = Brushes.Gray,
            Margin = new Thickness(0, 18, 0, 0)
        }, 0, 2, 3);

        return root;
    }

    private static Control CreateStartPanel()
    {
        var panel = new StackPanel { Spacing = 12 };
        panel.Children.Add(new ATextBlock
        {
            Text = "开始工作",
            FontSize = 20,
            FontWeight = FontWeight.SemiBold
        });
        panel.Children.Add(new ATextBlock
        {
            Text = "IoTMate Client 是主工程环境。官网负责下载、文档和同步控制。",
            TextWrapping = TextWrapping.Wrap,
            Foreground = Brushes.Gray
        });
        panel.Children.Add(new AButton { Content = "选择本地项目", HorizontalAlignment = HorizontalAlignment.Left });
        panel.Children.Add(new AButton { Content = "检查 Tomur 本地 AI", HorizontalAlignment = HorizontalAlignment.Left });
        panel.Children.Add(new AButton { Content = "连接 GitCandy 工程仓库", HorizontalAlignment = HorizontalAlignment.Left });
        return CreatePanel("", panel);
    }

    private static Control CreateRuntimePanel()
    {
        var panel = new StackPanel { Spacing = 8 };
        panel.Children.Add(new ATextBlock { Text = "客户端原生 UI · AtomUI" });
        panel.Children.Add(new ATextBlock { Text = "本地 AI · 待连接 Tomur" });
        panel.Children.Add(new ATextBlock { Text = "代码知识 · 待连接 Couplet" });
        panel.Children.Add(new ATextBlock { Text = "云端同步 · 用户确认后启用" });
        return CreatePanel("当前运行时", panel);
    }

    private static Border CreatePanel(string title, string body)
    {
        var panel = new StackPanel { Spacing = 12 };
        if (!string.IsNullOrWhiteSpace(title))
            panel.Children.Add(new ATextBlock { Text = title, FontSize = 20, FontWeight = FontWeight.SemiBold });
        panel.Children.Add(new ATextBlock { Text = body, TextWrapping = TextWrapping.Wrap, Foreground = Brushes.Gray });
        return CreatePanel(title, panel);
    }

    private static Border CreatePanel(string title, Control content)
    {
        var panel = new StackPanel { Spacing = 12 };
        if (!string.IsNullOrWhiteSpace(title))
            panel.Children.Add(new ATextBlock { Text = title, FontSize = 20, FontWeight = FontWeight.SemiBold });
        panel.Children.Add(content);
        return new Border
        {
            Margin = new Thickness(8),
            Padding = new Thickness(20),
            CornerRadius = new CornerRadius(12),
            Background = new SolidColorBrush(Color.Parse("#F5F7FA")),
            Child = panel
        };
    }

    private static void Add(Grid grid, Control control, int column, int row, int columnSpan = 1)
    {
        Grid.SetColumn(control, column);
        Grid.SetRow(control, row);
        Grid.SetColumnSpan(control, columnSpan);
        grid.Children.Add(control);
    }
}
