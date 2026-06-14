namespace Minerva.Core.DTOs;

public class AppSettings
{
    public GitSettings Git { get; set; } = new();
    public ClickUpSettings ClickUp { get; set; } = new();
    public SlackSettings Slack { get; set; } = new();
    public AiSettings Ai { get; set; } = new();
    public UiSettings Ui { get; set; } = new();
    public SulisSettings Sulis { get; set; } = new();
}

public class SulisSettings
{
    /// <summary>
    /// Override SQL Server endpoint for Docker/remote instances.
    /// Format: "host,port" e.g. "localhost,14333". Leave empty to use Windows service detection.
    /// </summary>
    public string? SqlServerEndpoint { get; set; }
}

public class GitSettings
{
    public List<string> WatchedRepoPaths { get; set; } = [];
    public int PollIntervalSeconds { get; set; } = 30;
    public int StalebranchDays { get; set; } = 14;
    public int ReviewNudgeAfterHours { get; set; } = 4;
    public bool ReviewNudgeEnabled { get; set; } = false;
    public string? ReviewerSlackHandle { get; set; }
    public string? GitHubToken { get; set; }
    public string? GitHubUsername { get; set; }
    public string? AzureDevOpsToken { get; set; }
    public string? AzureDevOpsOrg { get; set; }
    public string? AzureDevOpsProject { get; set; }
    public string? AzureDevOpsUsername { get; set; }
    public int PrPollIntervalSeconds { get; set; } = 120;
}

public class ClickUpSettings
{
    public string? PersonalApiToken { get; set; }
    public string? TeamId { get; set; }
    public string? AssigneeId { get; set; }
    public int PollIntervalSeconds { get; set; } = 60;
    /// <summary>Branch ticket prefix that maps to ClickUp (e.g. "ENG"). Numeric-only IDs go to ADO.</summary>
    public string? TaskIdPrefix { get; set; }
}

public class SlackSettings
{
    public string? WebhookUrl { get; set; }
    public string? DefaultChannel { get; set; }
    public string? BotToken { get; set; }
}

public class AiSettings
{
    public string? OpenAiApiKey { get; set; }
    public string ModelId { get; set; } = "gpt-4o";
    public int MaxTokens { get; set; } = 2048;
}

public class UiSettings
{
    public bool ShowMythologyTooltips { get; set; } = true;
    public bool MinimizeToTray { get; set; } = true;
    public bool StartMinimized { get; set; } = false;
    public string Theme { get; set; } = "Dark";
}
