using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using IoTMate.Contracts;

namespace IoTMate.ClientApp;

internal sealed record ClientLogin(string Email, string Password);
internal sealed record Challenge([property: JsonPropertyName("temp_token")] string Ticket,
    [property: JsonPropertyName("totp_code")] string Code);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(ClientLogin))]
[JsonSerializable(typeof(Challenge))]
internal partial class ClientLoginJson : JsonSerializerContext;

public partial class App
{
    private HttpClient? _online;
    private AccountView? _account;
    private string? _challenge;
    private bool _sending;

    private static HttpClient CreateSession()
    {
        var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
        {
            BaseAddress = new Uri("https://iotmate.net/"),
            Timeout = TimeSpan.FromSeconds(120),
            MaxResponseContentBufferSize = 20 * 1024 * 1024
        };
        client.DefaultRequestHeaders.Add("X-IoTMate-Request", "1");
        client.DefaultRequestHeaders.Add("X-Tibo-Request", "1");
        return client;
    }

    private static async Task Check(HttpResponseMessage response)
    {
        if (response.IsSuccessStatusCode) return;
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var error = json.RootElement.TryGetProperty("message", out var field) ? field.GetString() : null;
        throw new InvalidOperationException(error ?? "请核对账户和平台配置。");
    }

    private async Task SignIn(string email, string password, string code)
    {
        if (_challenge == null)
        {
            _online?.Dispose();
            _online = CreateSession();
        }
        var client = _online!;
        using var response = _challenge == null
            ? await client.PostAsJsonAsync("api/sonnet/auth/login", new ClientLogin(email, password), ClientLoginJson.Default.ClientLogin)
            : await client.PostAsJsonAsync("api/sonnet/auth/login/2fa", new Challenge(_challenge, code), ClientLoginJson.Default.Challenge);
        await Check(response);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var data = json.RootElement.GetProperty("data");
        if (data.TryGetProperty("requires_2fa", out var required) && required.GetBoolean())
        {
            _challenge = data.GetProperty("temp_token").GetString();
            return;
        }
        _challenge = null;
        using var connect = await client.PostAsync("api/platform/connect", null);
        await Check(connect);
        _account = await connect.Content.ReadFromJsonAsync(IoTMateJsonContext.Default.AccountView)
            ?? throw new InvalidDataException("未返回用户信息。");
        _preferences = _preferences with { DefaultDomain = _account.User.Domain };
        _preferencesStore.Save(_preferences);
    }

    private Control BuildEngineeringView()
    {
        var project = EngineeringCatalog.Current(_preferences);
        var types = EngineeringCatalog.ProjectTypes.ToArray();
        var domains = _account?.Domains ?? EngineeringCatalog.Domains.ToArray();
        var panel = new StackPanel { Spacing = 18, Margin = new Thickness(42, 32, 42, 24) };
        var status = SettingLine("", "请先在工作区授权目录。工程配置保存在本机，无需登录。");
        var name = new TextBox { Text = project?.Name, PlaceholderText = "项目名称", MaxLength = 80 };
        var projectType = Choices(types.Select(x => x.Name), Array.FindIndex(types, x => x.Id == project?.ProjectType));
        var projectDomain = Choices(["跟随账户默认领域", ..domains.Select(x => x.Name)],
            1 + Array.FindIndex(domains, x => x.Id == project?.Domain));
        var save = ActionButton(project == null ? "创建项目" : "保存项目设置", "#B8F36B", "#101720");
        save.Click += (_, _) =>
        {
            try
            {
                var value = EngineeringCatalog.SaveProject(_preferences, name.Text ?? "", types[projectType.SelectedIndex].Id,
                    projectDomain.SelectedIndex > 0 ? domains[projectDomain.SelectedIndex - 1].Id : null, domains);
                _preferencesStore.Save(value);
                _preferences = value;
                project = EngineeringCatalog.Current(value);
                save.Content = "保存项目设置";
                status.Text = $"已保存 · {project?.Name} · {types[projectType.SelectedIndex].Guidance}";
            }
            catch (Exception e) when (e is ArgumentException or IOException or UnauthorizedAccessException) { status.Text = e.Message; }
        };
        panel.Children.Add(new TextBlock { Text = "工程项目", FontSize = 34, FontWeight = FontWeight.Bold, Foreground = Brush("#E8F0EA") });
        panel.Children.Add(SectionCard("本地项目 · 每个授权目录对应一个项目", new StackPanel
        {
            Spacing = 10, Children =
            {
                SettingLine("目录", _workspacePath ?? "未授权，请返回工作区选择"), name,
                SettingLine("工程类型", "决定专业方向与操作规范"), projectType,
                SettingLine("行业领域", "可以跟随账户，也可固定到本项目"), projectDomain, save, status
            }
        }));

        var feedback = SettingLine("", "");
        var user = new StackPanel { Spacing = 10 };
        if (_account == null)
        {
            var email = new TextBox { PlaceholderText = "在线账户邮箱" };
            var pass = new TextBox { PlaceholderText = "密码", PasswordChar = '●', MaxLength = 128 };
            var code = new TextBox { PlaceholderText = "双因素验证码", IsVisible = _challenge != null };
            var login = ActionButton("登录 IoTMate", "#1E3B40", "#E8F0EA");
            login.Click += async (_, _) => await Run(async () =>
            {
                var password = pass.Text ?? "";
                pass.Text = "";
                await SignIn(email.Text?.Trim() ?? "", password, code.Text ?? "");
                code.Text = "";
                if (_challenge == null) SwitchSection("engineering");
                else { code.IsVisible = true; feedback.Text = "请输入验证码，再次点击登录。"; }
            });
            user.Children.Add(SettingLine("在线账户", "沿用 sub2api 身份与双因素验证，不保存密码或令牌到配置。"));
            user.Children.Add(email);
            user.Children.Add(pass);
            user.Children.Add(code);
            user.Children.Add(login);
            var reset = ActionButton("重新登录", "#17232B", "#E8F0EA");
            reset.Click += (_, _) => { if (!_sending) { _challenge = null; SwitchSection("engineering"); } };
            user.Children.Add(reset);
        }
        else
        {
            var account = _account;
            var preferred = Choices(domains.Select(d => d.Name), Array.FindIndex(domains, d => d.Id == account.User.Domain));
            var set = ActionButton("保存账户默认领域", "#17232B", "#E8F0EA");
            set.Click += async (_, _) => await Run(async () =>
            {
                var selected = domains[preferred.SelectedIndex].Id;
                using var response = await _online!.PostAsJsonAsync("api/platform/domain", new DomainChoice(selected),
                    IoTMateJsonContext.Default.DomainChoice);
                await Check(response);
                _account = account with { User = account.User with { Domain = selected } };
                _preferences = _preferences with { DefaultDomain = selected };
                _preferencesStore.Save(_preferences);
                feedback.Text = "默认领域已保存。";
            });
            var logout = ActionButton("退出当前客户端会话", "#17232B", "#E8F0EA");
            logout.Click += async (_, _) => await Run(async () =>
            {
                try { using var response = await _online!.PostAsync("api/platform/logout", null); }
                finally
                {
                    _online?.Dispose();
                    _online = null;
                    _account = null;
                    SwitchSection("engineering");
                }
            });
            user.Children.Add(SettingLine("已登录", account.User.Email));
            user.Children.Add(preferred);
            user.Children.Add(set);
            user.Children.Add(logout);
            var purpose = Choices(["工程建议", "问答", "写作", "作图"], 0);
            var temporary = Choices(["本次沿用项目或账户领域", ..domains.Select(d => d.Name)], 0);
            var prompt = new TextBox { PlaceholderText = "描述需求，请勿包含设备凭据或现场敏感资料", AcceptsReturn = true,
                MaxLength = 8192, Height = 100, TextWrapping = TextWrapping.Wrap };
            var output = new TextBox { IsReadOnly = true, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, Height = 210 };
            var image = new Image { MaxHeight = 480, Stretch = Stretch.Uniform };
            image.DetachedFromVisualTree += (_, _) => (image.Source as Bitmap)?.Dispose();
            var send = ActionButton("发送到在线模型", "#B8F36B", "#101720");
            send.Click += async (_, _) => await Run(async () =>
            {
                if (project == null || string.IsNullOrWhiteSpace(prompt.Text)) throw new InvalidOperationException("请先创建项目并填写需求。");
                string[] modes = ["engineering", "chat", "write", "image"];
                var request = new AssistantQuery(prompt.Text, modes[purpose.SelectedIndex],
                    temporary.SelectedIndex > 0 ? domains[temporary.SelectedIndex - 1].Id : null,
                    project.ProjectType, project.Domain);
                temporary.SelectedIndex = 0;
                using var response = await _online!.PostAsJsonAsync("api/platform/assist", request,
                    IoTMateJsonContext.Default.AssistantQuery);
                await Check(response);
                var reply = await response.Content.ReadFromJsonAsync(IoTMateJsonContext.Default.AssistantReply)
                    ?? throw new InvalidDataException("空模型响应。");
                feedback.Text = $"{domains.FirstOrDefault(d => d.Id == reply.Domain)?.Name} · 参考 {reply.References} 条资料";
                output.Text = reply.Output;
                (image.Source as Bitmap)?.Dispose();
                image.Source = null;
                if (reply.ImageBase64 != null)
                {
                    using var stream = new MemoryStream(Convert.FromBase64String(reply.ImageBase64));
                    image.Source = new Bitmap(stream);
                }
            });
            user.Children.Add(SettingLine("仅发送", "下方输入、用途、已保存的项目类型与领域。不会读取项目文件。"));
            user.Children.Add(purpose);
            user.Children.Add(temporary);
            user.Children.Add(prompt);
            user.Children.Add(send);
            user.Children.Add(output);
            user.Children.Add(image);
        }
        user.Children.Add(feedback);
        panel.Children.Add(SectionCard("领域助手", user));
        return new ScrollViewer { Content = panel };

        async Task Run(Func<Task> action)
        {
            if (_sending) return;
            _sending = true;
            feedback.Text = "正在请求在线服务…";
            try { await action(); }
            catch (Exception e) { feedback.Text = e is InvalidOperationException ? e.Message : "未确认结果，请先核对账户及网络，避免重复生成。"; }
            finally { _sending = false; }
        }

        static ComboBox Choices(IEnumerable<string> options, int index) => new()
        {
            ItemsSource = options.ToArray(), SelectedIndex = Math.Max(0, index), HorizontalAlignment = HorizontalAlignment.Stretch
        };
    }
}
