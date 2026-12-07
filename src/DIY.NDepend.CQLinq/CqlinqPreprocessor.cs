using System.Text;
using System.Text.RegularExpressions;

namespace DIY.NDepend.CQLinq;

public sealed class ParsedCqlinqQuery
{
    public string RawQuery { get; init; } = string.Empty;
    public string CSharpBody { get; init; } = string.Empty;
    public string? Name { get; init; }
    public string? Id { get; init; }
    public string? Category { get; init; }
    public string? Description { get; init; }
    public string? HowToFix { get; init; }
    public bool IsCritical { get; init; }
    public string? WarnIfCondition { get; init; }
    public string? FailIfCondition { get; init; }
    public string? TrendMetricName { get; init; }
    public string? TrendMetricUnit { get; init; }
}

public static partial class CqlinqPreprocessor
{
    [GeneratedRegex(@"^//\s*<(?<tag>[A-Za-z0-9_]+)(?:\s+Name=""(?<attrName>[^""]*)""\s+Unit=""(?<attrUnit>[^""]*)"")?\s*>(?<val>.*?)(?:</\k<tag>>)?\s*$")]
    private static partial Regex HeaderTagRegex();

    [GeneratedRegex(@"^\s*(?<kind>warnif|failif)\s+(?<cond>.+?)\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex GuardClauseRegex();

    [GeneratedRegex(@"^\s*let\s+(?<ident>[A-Za-z_][A-Za-z0-9_]*)\s*=\s*(?<expr>.+)$")]
    private static partial Regex TopLevelLetRegex();

    public static ParsedCqlinqQuery Parse(string rawQuery)
    {
        var lines = rawQuery.Replace("\r\n", "\n").Split('\n');
        string? name = null, id = null, category = null, desc = null, howToFix = null;
        string? warnIf = null, failIf = null, trendName = null, trendUnit = null;
        var isCritical = false;

        var descBuilder = new StringBuilder();
        var fixBuilder = new StringBuilder();
        string? activeMultilineTag = null;

        var codeLines = new List<string>();
        var enteredLinqQuery = false;

        foreach (var rawLine in lines)
        {
            var trimmed = rawLine.Trim();

            // Multi-line XML comment tag continuation (e.g. // <Description> ... // </Description>)
            if (activeMultilineTag is not null && trimmed.StartsWith("//", StringComparison.Ordinal))
            {
                var content = trimmed[2..].Trim();
                var closeTag = $"</{activeMultilineTag}>";
                if (content.EndsWith(closeTag, StringComparison.OrdinalIgnoreCase))
                {
                    var piece = content[..^closeTag.Length].Trim();
                    if (!string.IsNullOrEmpty(piece))
                    {
                        AppendTagContent(activeMultilineTag, piece, descBuilder, fixBuilder);
                    }
                    activeMultilineTag = null;
                }
                else
                {
                    AppendTagContent(activeMultilineTag, content, descBuilder, fixBuilder);
                }
                continue;
            }
            activeMultilineTag = null;

            if (trimmed.StartsWith("//", StringComparison.Ordinal))
            {
                var m = HeaderTagRegex().Match(trimmed);
                if (m.Success)
                {
                    var tag = m.Groups["tag"].Value;
                    var val = m.Groups["val"].Value.Trim();
                    var closedInline = trimmed.Contains($"</{tag}>", StringComparison.OrdinalIgnoreCase);

                    switch (tag.ToLowerInvariant())
                    {
                        case "name":
                            name = StripClosingTag(val, tag);
                            break;
                        case "id":
                            id = StripClosingTag(val, tag);
                            break;
                        case "category":
                            category = StripClosingTag(val, tag);
                            break;
                        case "iscritical":
                            isCritical = bool.TryParse(StripClosingTag(val, tag), out var b) && b;
                            break;
                        case "description":
                            if (!string.IsNullOrEmpty(val)) descBuilder.AppendLine(StripClosingTag(val, tag));
                            if (!closedInline) activeMultilineTag = tag;
                            break;
                        case "howtofix":
                            if (!string.IsNullOrEmpty(val)) fixBuilder.AppendLine(StripClosingTag(val, tag));
                            if (!closedInline) activeMultilineTag = tag;
                            break;
                        case "trendmetric":
                            trendName = m.Groups["attrName"].Value;
                            trendUnit = m.Groups["attrUnit"].Value;
                            break;
                    }
                    continue;
                }
                continue;
            }

            if (string.IsNullOrWhiteSpace(trimmed))
            {
                continue;
            }

            // warnif / failif directives at query start
            var guardMatch = GuardClauseRegex().Match(trimmed);
            if (guardMatch.Success && !enteredLinqQuery)
            {
                var kind = guardMatch.Groups["kind"].Value.ToLowerInvariant();
                var cond = guardMatch.Groups["cond"].Value.Trim();
                if (kind == "warnif") warnIf = cond;
                else failIf = cond;
                continue;
            }

            if (!enteredLinqQuery)
            {
                var letMatch = TopLevelLetRegex().Match(trimmed);
                if (letMatch.Success)
                {
                    var ident = letMatch.Groups["ident"].Value;
                    var expr = letMatch.Groups["expr"].Value.Trim();
                    if (!expr.EndsWith(';')) expr += ";";
                    codeLines.Add($"var {ident} = {expr}");
                    continue;
                }
            }

            if (trimmed.StartsWith("from ", StringComparison.Ordinal) ||
                trimmed.StartsWith("(from ", StringComparison.Ordinal) ||
                trimmed.StartsWith("return ", StringComparison.Ordinal))
            {
                enteredLinqQuery = true;
            }

            codeLines.Add(rawLine);
        }

        if (descBuilder.Length > 0) desc = descBuilder.ToString().Trim();
        if (fixBuilder.Length > 0) howToFix = fixBuilder.ToString().Trim();

        var body = BuildExecutableMethodBody(codeLines);

        return new ParsedCqlinqQuery
        {
            RawQuery = rawQuery,
            CSharpBody = body,
            Name = name,
            Id = id,
            Category = category,
            Description = desc,
            HowToFix = howToFix,
            IsCritical = isCritical,
            WarnIfCondition = warnIf,
            FailIfCondition = failIf,
            TrendMetricName = trendName,
            TrendMetricUnit = trendUnit
        };
    }

    private static string BuildExecutableMethodBody(List<string> codeLines)
    {
        if (codeLines.Count == 0)
        {
            return "return Array.Empty<object>();";
        }

        // Split statements: leading `var ... = ...;` statements remain statements; final expression gets `return (...);`
        var joined = string.Join("\n", codeLines).Trim();
        if (joined.StartsWith("return ", StringComparison.Ordinal))
        {
            return joined.EndsWith(';') ? joined : joined + ";";
        }

        // Find boundary of top-level `var x = ...;` statements before final expression
        var statements = new List<string>();
        var current = new StringBuilder();
        var parenDepth = 0;
        var braceDepth = 0;
        var bracketDepth = 0;
        var inString = false;
        var inChar = false;

        for (var i = 0; i < joined.Length; i++)
        {
            var c = joined[i];
            var prev = i > 0 ? joined[i - 1] : '\0';

            if (!inChar && c == '"' && prev != '\\') inString = !inString;
            else if (!inString && c == '\'' && prev != '\\') inChar = !inChar;
            else if (!inString && !inChar)
            {
                if (c == '(') parenDepth++;
                else if (c == ')') parenDepth = Math.Max(0, parenDepth - 1);
                else if (c == '{') braceDepth++;
                else if (c == '}') braceDepth = Math.Max(0, braceDepth - 1);
                else if (c == '[') bracketDepth++;
                else if (c == ']') bracketDepth = Math.Max(0, bracketDepth - 1);
                else if (c == ';' && parenDepth == 0 && braceDepth == 0 && bracketDepth == 0)
                {
                    var stmt = current.ToString().Trim();
                    if (!string.IsNullOrEmpty(stmt)) statements.Add(stmt);
                    current.Clear();
                    continue;
                }
            }
            current.Append(c);
        }

        var trailing = current.ToString().Trim();
        if (!string.IsNullOrEmpty(trailing))
        {
            statements.Add(trailing);
        }

        if (statements.Count == 0) return "return Array.Empty<object>();";

        var sb = new StringBuilder();
        for (var i = 0; i < statements.Count - 1; i++)
        {
            sb.AppendLine(statements[i] + ";");
        }

        var last = statements[^1];
        if (last.StartsWith("return ", StringComparison.Ordinal))
        {
            sb.AppendLine(last + ";");
        }
        else
        {
            sb.AppendLine($"return ({last});");
        }

        return sb.ToString();
    }

    private static string StripClosingTag(string val, string tag)
    {
        var close = $"</{tag}>";
        if (val.EndsWith(close, StringComparison.OrdinalIgnoreCase))
        {
            return val[..^close.Length].Trim();
        }
        return val;
    }

    private static void AppendTagContent(string tag, string text, StringBuilder descBuilder, StringBuilder fixBuilder)
    {
        if (tag.Equals("Description", StringComparison.OrdinalIgnoreCase)) descBuilder.AppendLine(text);
        else if (tag.Equals("HowToFix", StringComparison.OrdinalIgnoreCase)) fixBuilder.AppendLine(text);
    }
}
