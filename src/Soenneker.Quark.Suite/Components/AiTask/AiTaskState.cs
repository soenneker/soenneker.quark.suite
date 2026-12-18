namespace Soenneker.Quark;

/// <summary>Execution state shared by tasks, queued work and tool calls.</summary>
public enum AiTaskState
{
    Pending,
    Running,
    AwaitingApproval,
    Completed,
    Failed,
    Cancelled
}
