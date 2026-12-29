namespace IoTMate.Contracts;

/// <summary>Local project definition. The server only receives a type and a domain.</summary>
public sealed record EngineeringProject(string Name, string Root, string ProjectType, string? Domain);

/// <summary>Stable code and display name for an industry or project type.</summary>
public sealed record Specialty(string Id, string Name, string Guidance = "");

/// <summary>Shared selection lists. Industries and engineering tasks are independent axes.</summary>
public static class EngineeringCatalog
{
    /// <summary>Built-in industries. Extra industries can be created by the platform operator.</summary>
    public static IReadOnlyList<Specialty> Domains { get; } =
    [
        new("general", "通用"),
        new("iot", "物联网"),
        new("manufacturing", "工业制造"),
        new("transport", "交通与物流"),
        new("energy", "能源与电力"),
        new("water", "水务与环保"),
        new("buildings", "楼宇与园区"),
        new("agriculture", "农业与养殖"),
        new("health", "医疗与健康"),
        new("public", "政务与公共服务"),
        new("education", "教育与科研"),
        new("retail", "商业与零售"),
    ];

    /// <summary>Project types available when creating an engineering workspace.</summary>
    public static IReadOnlyList<Specialty> ProjectTypes { get; } =
    [
        new("hmi", "HMI 与 SCADA", "优先给出画面层次、点位绑定、报警等级、异常状态和操作确认。"),
        new("acquisition", "数据采集", "明确采样周期、时间戳、量程、单位、质量码和断点补传。"),
        new("device", "设备接入", "确认设备型号、接口、电气约束、身份、配网、在线状态和生命周期。"),
        new("protocol", "协议适配", "核对寄存器、字节序、报文示例、超时、重试和兼容性。"),
        new("edge", "边缘网关", "考虑协议汇聚、边缘计算、离线缓冲、资源预算和云边一致性。"),
        new("control", "自动控制与联动", "明确状态机、互锁、手自动切换、故障安全和仿真验证。"),
        new("analytics", "时序数据与分析", "说明数据模型、聚合窗口、异常检测、保留策略和查询性能。"),
        new("twin", "数字孪生与可视化", "说明资产层级、空间关系、实时映射和状态一致性。"),
        new("maintenance", "告警与运维", "明确告警去重、分级、诊断、工单流转、升级和回滚。"),
        new("integration", "平台与业务集成", "核对消息主题、接口合同、多租户权限、幂等和交付验收。"),
    ];

    /// <summary>Creates or updates a project in a previously authorized local workspace.</summary>
    public static ClientPreferences SaveProject(ClientPreferences preferences, string name, string projectType, string? domain,
        IReadOnlyList<Specialty>? domains = null)
    {
        if (preferences.WorkspacePath is not { Length: > 0 } root || !Directory.Exists(root))
            throw new ArgumentException("请先在工程工作区授权项目目录。");
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > 80 || name.Any(char.IsControl))
            throw new ArgumentException("项目名称须为 1 至 80 个可见字符。");
        if (!ProjectTypes.Any(x => x.Id == projectType) || domain != null && !(domains ?? Domains).Any(x => x.Id == domain))
            throw new ArgumentException("请选择有效的项目类型和行业。");
        var other = preferences.Projects.Where(x => !SameRoot(x.Root, root)).ToArray();
        if (other.Length >= 256) throw new ArgumentException("已达到本机项目数量上限。");
        return preferences with { Projects = [..other, new(name.Trim(), root, projectType, domain)] };
    }

    /// <summary>Resolves the definition for the currently granted directory.</summary>
    public static EngineeringProject? Current(ClientPreferences preferences) =>
        preferences.Projects.FirstOrDefault(x => SameRoot(x.Root, preferences.WorkspacePath));

    private static bool SameRoot(string root, string? current) =>
        string.Equals(root, current, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
}

/// <summary>Only fields intentionally sent to the server by a client.</summary>
public sealed record AssistantQuery(string Prompt, string Mode, string? Domain = null,
    string? ProjectType = null, string? ProjectDomain = null);

/// <summary>Model output and retrieval receipt. No knowledge source bodies or credentials.</summary>
public sealed record AssistantReply(string Output, string Domain, int References, string? ImageBase64 = null);

/// <summary>Shared account preferences for online and desktop sessions.</summary>
public sealed record MemberProfile(string Id, string Email, string Role, bool Enabled, string Domain, bool Linked);

/// <summary>Public preferences and fields the user can select.</summary>
public sealed record AccountView(MemberProfile User, Specialty[] Domains);

/// <summary>Sets a persistent preference. One-shot changes travel on AssistantQuery instead.</summary>
public sealed record DomainChoice(string Domain);
