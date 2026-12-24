using Aprillz.MewUI;
using Aprillz.MewUI.Controls;
using IoTMate.Client;
using IoTMate.Contracts;
using IoTMate.Core;

namespace IoTMate.ClientApp;

internal static class Program
{
    public static void Main()
    {
        var product = ProductMetadata.Current;
        var window = new Window()
            .Title(product.Name)
            .Size(1440, 920)
            .Padding(24)
            .Content(
                new Grid()
                    .Columns("260,*,320")
                    .Rows("Auto,*,Auto")
                    .Children(
                        new Label()
                            .Text("IoTMate")
                            .FontSize(26)
                            .Bold()
                            .Column(0)
                            .Row(0),
                        new Label()
                            .Text("本地优先的 IoT 工程工作台")
                            .FontSize(16)
                            .Column(1)
                            .Row(0),
                        new Label()
                            .Text("Tomur 本地 AI · Couplet 代码知识 · SonnetDB 工程数据")
                            .FontSize(13)
                            .Column(2)
                            .Row(0),
                        new GroupBox()
                            .Header("工作区")
                            .Content(new Label().Text("项目、设备、协议和 HMI 将在这里展开。"))
                            .Column(0)
                            .Row(1),
                        new GroupBox()
                            .Header("开始工作")
                            .Content(
                                new StackPanel()
                                    .Spacing(12)
                                    .Children(
                                        new Label().Text("IoTMate Client 是主工程环境。官网负责下载、文档和同步控制。"),
                                        new Button().Content("选择本地项目"),
                                        new Button().Content("检查 Tomur 本地 AI"),
                                        new Button().Content("连接 GitCandy 工程仓库")
                                    ))
                            .Column(1)
                            .Row(1),
                        new GroupBox()
                            .Header("当前运行时")
                            .Content(
                                new StackPanel()
                                    .Spacing(8)
                                    .Children(
                                        new Label().Text("客户端原生 UI · MewUI"),
                                        new Label().Text("本地 AI · 待连接 Tomur"),
                                        new Label().Text("代码知识 · 待连接 Couplet"),
                                        new Label().Text("云端同步 · 用户确认后启用")
                                    ))
                            .Column(2)
                            .Row(1),
                        new Label()
                            .Text($"{product.Name} {product.Version} · {product.Domain}")
                            .FontSize(12)
                            .Column(0)
                            .ColumnSpan(3)
                            .Row(2)
                    ));

        Application.Run(window);
    }
}
