using DIY.NDepend.Core.Algorithms;
using DIY.NDepend.Core.CodeModel;
using DIY.NDepend.Core.Issues;
using DIY.NDepend.Core.Snapshots;
using DIY.NDepend.Core.TechnicalDebt;

namespace DIY.NDepend.CQLinq;

public sealed class CqlinqContext
{
    public required ICodeBase CodeBase { get; init; }
    public CompareContext? CompareContext { get; init; }
    public DebtSettings DebtSettings { get; init; } = new();
    public IssuesSet? Issues { get; set; }
    public IssuesSetDiff? IssuesDiff { get; set; }

    private IReadOnlyDictionary<IType, int>? _deadTypes;
    private IReadOnlyDictionary<IMethod, int>? _deadMethods;
    private IReadOnlyList<IField>? _deadFields;

    public IReadOnlyDictionary<IType, int> GetDeadTypes() => _deadTypes ??= DeadCodeAnalyzer.FindDeadTypes(CodeBase);
    public IReadOnlyDictionary<IMethod, int> GetDeadMethods() => _deadMethods ??= DeadCodeAnalyzer.FindDeadMethods(CodeBase);
    public IReadOnlyList<IField> GetDeadFields() => _deadFields ??= DeadCodeAnalyzer.FindDeadFields(CodeBase);
}

/// <summary>
/// Base class inherited by Roslyn-compiled CQLinq query containers so all NDepend globals
/// and helper methods are naturally in scope inside every query expression.
/// </summary>
public abstract class CqlinqExecutionBase
{
    internal CqlinqContext Context { get; set; } = null!;

    protected ICodeBase CodeBase => Context.CodeBase;
    protected ICodeBaseView Application => Context.CodeBase.Application;
    protected ICodeBaseView ThirdParty => Context.CodeBase.ThirdParty;
    protected ICodeBaseView JustMyCode => Context.CodeBase.JustMyCode;

    protected IReadOnlyList<IAssembly> Assemblies => Context.CodeBase.Application.Assemblies;
    protected IReadOnlyList<INamespace> Namespaces => Context.CodeBase.Application.Namespaces;
    protected IReadOnlyList<IType> Types => Context.CodeBase.Application.Types;
    protected IReadOnlyList<IMethod> Methods => Context.CodeBase.Application.Methods;
    protected IReadOnlyList<IField> Fields => Context.CodeBase.Application.Fields;

    protected CompareContext? CompareContext => Context.CompareContext;
    protected DebtSettings DebtSettings => Context.DebtSettings;
    protected IssuesSet? Issues => Context.Issues;
    protected IssuesSetDiff? IssuesDiff => Context.IssuesDiff;

    protected bool IsBaselineAvailable => Context.CompareContext is not null;
    protected bool IsCoverageAvailable => Context.CodeBase.CoverageDataAvailable;
    protected int TotalLoc => Context.CodeBase.Application.Assemblies.Sum(a => a.NbLinesOfCode);

    protected bool WasAdded(IAssembly assembly) => Context.CompareContext?.WasAdded(assembly) ?? false;
    protected bool WasAdded(IType type) => Context.CompareContext?.WasAdded(type) ?? false;
    protected bool WasAdded(IMethod method) => Context.CompareContext?.WasAdded(method) ?? false;

    protected bool WasChanged(IType type) => Context.CompareContext?.WasChanged(type) ?? false;
    protected bool WasChanged(IMethod method) => Context.CompareContext?.WasChanged(method) ?? false;
    protected bool CodeWasChanged(IMethod method) => Context.CompareContext?.CodeWasChanged(method) ?? false;

    protected SnapshotAssembly? OlderVersion(IAssembly assembly) => Context.CompareContext?.OlderVersion(assembly);
    protected SnapshotType? OlderVersion(IType type) => Context.CompareContext?.OlderVersion(type);
    protected SnapshotMethod? OlderVersion(IMethod method) => Context.CompareContext?.OlderVersion(method);

    protected IReadOnlyList<SnapshotType> PublicTypesRemoved() => Context.CompareContext?.PublicTypesRemoved() ?? [];
    protected IReadOnlyList<SnapshotMethod> PublicMethodsRemoved() => Context.CompareContext?.PublicMethodsRemoved() ?? [];

    protected IReadOnlyDictionary<IType, int> DeadTypes() => Context.GetDeadTypes();
    protected IReadOnlyDictionary<IMethod, int> DeadMethods() => Context.GetDeadMethods();
    protected IReadOnlyList<IField> DeadFields() => Context.GetDeadFields();
}
