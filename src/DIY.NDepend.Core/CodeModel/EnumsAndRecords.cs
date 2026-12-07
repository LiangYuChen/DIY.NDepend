namespace DIY.NDepend.Core.CodeModel;

public enum Visibility
{
    Public = 0,
    Internal = 1,
    ProtectedOrInternal = 2,
    Protected = 3,
    ProtectedAndInternal = 4,
    Private = 5
}

public interface ISourceDecl
{
    string FilePath { get; }
    int Line { get; }
    int EndLine { get; }
    int Column { get; }
}

public sealed record SourceDecl(string FilePath, int Line, int EndLine = 0, int Column = 1) : ISourceDecl
{
    public int EndLine { get; } = EndLine >= Line ? EndLine : Line;
}

public sealed record SuppressMessageInfo(
    string CheckId,
    string? Category = null,
    string? Scope = null,
    string? Target = null,
    string? Justification = null);

public enum AnalysisLogSeverity
{
    Info,
    Warning,
    Error
}

public sealed record AnalysisLogEntry(
    AnalysisLogSeverity Severity,
    string Message,
    string? Source = null);
