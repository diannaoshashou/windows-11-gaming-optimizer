namespace Windows11GamingOptimizer;

internal enum OptimizationRiskLevel
{
    Low,
    Medium,
    High,
    SecurityReducing,
    Manual
}

internal enum RollbackAvailability
{
    Reversible,
    PartiallyReversible,
    ManualOnly,
    NotApplicable
}

internal sealed class OptimizationTaskInfo
{
    public OptimizationTaskInfo(
        string id,
        string name,
        string functionName,
        OptimizationRiskLevel riskLevel,
        string expectedBenefit,
        RollbackAvailability rollbackAvailability,
        bool selectedByDefault,
        bool conservative,
        bool requiresConfirmation,
        Func<string> getStatus,
        Func<Task> runAsync)
    {
        Id = id;
        Name = name;
        FunctionName = functionName;
        RiskLevel = riskLevel;
        ExpectedBenefit = expectedBenefit;
        RollbackAvailability = rollbackAvailability;
        SelectedByDefault = selectedByDefault;
        Conservative = conservative;
        RequiresConfirmation = requiresConfirmation;
        GetStatus = getStatus;
        RunAsync = runAsync;
    }

    public string Id { get; }
    public string Name { get; }
    public string FunctionName { get; }
    public OptimizationRiskLevel RiskLevel { get; }
    public string ExpectedBenefit { get; }
    public RollbackAvailability RollbackAvailability { get; }
    public bool SelectedByDefault { get; }
    public bool Conservative { get; }
    public bool RequiresConfirmation { get; }
    public Func<string> GetStatus { get; }
    public Func<Task> RunAsync { get; }

    public string RiskLabel => RiskLevel switch
    {
        OptimizationRiskLevel.Low => "Low（低）",
        OptimizationRiskLevel.Medium => "Medium（中）",
        OptimizationRiskLevel.High => "High（高）",
        OptimizationRiskLevel.SecurityReducing => "Security-reducing（降低安全性）",
        OptimizationRiskLevel.Manual => "Manual（手动）",
        _ => RiskLevel.ToString()
    };

    public string RollbackLabel => RollbackAvailability switch
    {
        RollbackAvailability.Reversible => "Reversible（可还原）",
        RollbackAvailability.PartiallyReversible => "Partially reversible（部分可还原）",
        RollbackAvailability.ManualOnly => "Manual only（仅手动）",
        RollbackAvailability.NotApplicable => "Not applicable（不适用）",
        _ => RollbackAvailability.ToString()
    };
}
