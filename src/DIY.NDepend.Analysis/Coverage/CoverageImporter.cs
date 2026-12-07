using System.Globalization;
using System.Xml.Linq;
using DIY.NDepend.Core.CodeModel;

namespace DIY.NDepend.Analysis.Coverage;

public static class CoverageImporter
{
    public static int ImportCoverageFiles(CodeBaseModel codeBase, IEnumerable<string> coverageFilePaths, List<AnalysisLogEntry>? logs = null)
    {
        var importedMethods = 0;
        var methodsByClassAndName = codeBase.AssembliesList
            .Where(a => !a.IsThirdParty)
            .SelectMany(a => a.NamespacesList)
            .SelectMany(n => n.TypesList)
            .SelectMany(t => t.MethodsList)
            .GroupBy(m => $"{NormalizeTypeName(m.ParentType?.FullName ?? string.Empty)}::{NormalizeMethodName(m.Name)}", StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.Ordinal);

        foreach (var path in coverageFilePaths)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            {
                logs?.Add(new AnalysisLogEntry(AnalysisLogSeverity.Warning, $"Coverage file not found: {path}", nameof(CoverageImporter)));
                continue;
            }

            try
            {
                var doc = XDocument.Load(path);
                var rootName = doc.Root?.Name.LocalName ?? string.Empty;
                if (rootName.Equals("coverage", StringComparison.OrdinalIgnoreCase))
                {
                    importedMethods += ImportCobertura(doc, methodsByClassAndName);
                }
                else if (rootName.Equals("CoverageSession", StringComparison.OrdinalIgnoreCase))
                {
                    importedMethods += ImportOpenCover(doc, methodsByClassAndName);
                }
                else if (rootName.Equals("CoverageDSPriv", StringComparison.OrdinalIgnoreCase))
                {
                    importedMethods += ImportVisualStudioCoverageXml(doc, methodsByClassAndName);
                }
                else
                {
                    logs?.Add(new AnalysisLogEntry(AnalysisLogSeverity.Warning, $"Unrecognized coverage XML format '{rootName}' in {path}", nameof(CoverageImporter)));
                }
            }
            catch (Exception ex)
            {
                logs?.Add(new AnalysisLogEntry(AnalysisLogSeverity.Warning, $"Failed to parse coverage file '{path}': {ex.Message}", nameof(CoverageImporter)));
            }
        }

        return importedMethods;
    }

    private static int ImportCobertura(XDocument doc, Dictionary<string, List<MethodModel>> lookup)
    {
        var count = 0;
        foreach (var cls in doc.Descendants("class"))
        {
            var className = NormalizeTypeName(cls.Attribute("name")?.Value ?? string.Empty);
            foreach (var m in cls.Descendants("method"))
            {
                var methodName = NormalizeMethodName(m.Attribute("name")?.Value ?? string.Empty);
                var lines = m.Descendants("line").ToList();
                int covered = 0, uncovered = 0;
                if (lines.Count > 0)
                {
                    foreach (var line in lines)
                    {
                        var hits = int.TryParse(line.Attribute("hits")?.Value, out var h) ? h : 0;
                        if (hits > 0) covered++;
                        else uncovered++;
                    }
                }
                else if (double.TryParse(m.Attribute("line-rate")?.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var rate))
                {
                    covered = (int)Math.Round(rate * 10);
                    uncovered = 10 - covered;
                }

                double? branchPct = null;
                if (double.TryParse(m.Attribute("branch-rate")?.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var br))
                {
                    branchPct = Math.Round(br * 100.0, 2);
                }

                if (ApplyToMatchedMethods(lookup, className, methodName, covered, uncovered, branchPct))
                {
                    count++;
                }
            }
        }
        return count;
    }

    private static int ImportOpenCover(XDocument doc, Dictionary<string, List<MethodModel>> lookup)
    {
        var count = 0;
        foreach (var cls in doc.Descendants("Class"))
        {
            var className = NormalizeTypeName(cls.Element("FullName")?.Value ?? string.Empty);
            foreach (var m in cls.Descendants("Method"))
            {
                var fullMethodName = m.Element("Name")?.Value ?? string.Empty;
                // OpenCover method name format: "ReturnType Namespace.Type::MethodName(Params)"
                var doubleColon = fullMethodName.IndexOf("::", StringComparison.Ordinal);
                var paren = fullMethodName.IndexOf('(');
                var methodName = doubleColon >= 0
                    ? fullMethodName[(doubleColon + 2)..(paren > doubleColon ? paren : fullMethodName.Length)]
                    : fullMethodName;
                methodName = NormalizeMethodName(methodName);

                var sps = m.Descendants("SequencePoint").ToList();
                var covered = sps.Count(sp => int.TryParse(sp.Attribute("vc")?.Value, out var vc) && vc > 0);
                var uncovered = sps.Count - covered;
                if (sps.Count > 0 && ApplyToMatchedMethods(lookup, className, methodName, covered, uncovered, null))
                {
                    count++;
                }
            }
        }
        return count;
    }

    private static int ImportVisualStudioCoverageXml(XDocument doc, Dictionary<string, List<MethodModel>> lookup)
    {
        var count = 0;
        foreach (var nsNode in doc.Descendants("NamespaceTable"))
        {
            var nsName = nsNode.Element("NamespaceName")?.Value ?? string.Empty;
            foreach (var cls in nsNode.Elements("Class"))
            {
                var clsName = cls.Element("ClassName")?.Value ?? string.Empty;
                var fullCls = NormalizeTypeName(string.IsNullOrEmpty(nsName) ? clsName : $"{nsName}.{clsName}");
                foreach (var m in cls.Elements("Method"))
                {
                    var mName = m.Element("MethodName")?.Value ?? string.Empty;
                    var paren = mName.IndexOf('(');
                    if (paren > 0) mName = mName[..paren];
                    mName = NormalizeMethodName(mName);

                    var lines = m.Elements("Lines").ToList();
                    var covered = lines.Count(l => l.Element("Coverage")?.Value is "0" or "Covered");
                    var uncovered = lines.Count - covered;
                    if (lines.Count > 0 && ApplyToMatchedMethods(lookup, fullCls, mName, covered, uncovered, null))
                    {
                        count++;
                    }
                }
            }
        }
        return count;
    }

    private static bool ApplyToMatchedMethods(
        Dictionary<string, List<MethodModel>> lookup,
        string className,
        string methodName,
        int covered,
        int uncovered,
        double? branchPct)
    {
        if (!lookup.TryGetValue($"{className}::{methodName}", out var matches))
        {
            return false;
        }

        foreach (var method in matches)
        {
            method.CoverageDataAvailable = true;
            method.NbLinesOfCodeCovered += covered;
            method.NbLinesOfCodeNotCovered += uncovered;
            if (branchPct.HasValue)
            {
                method.PercentageBranchCoverage = branchPct.Value;
            }
            else if (covered + uncovered > 0)
            {
                method.PercentageBranchCoverage = Math.Round(100.0 * covered / (covered + uncovered), 2);
            }
        }
        return true;
    }

    private static string NormalizeTypeName(string name)
    {
        var slash = name.IndexOf('/');
        if (slash > 0) name = name.Replace('/', '.');
        name = name.Replace('+', '.');
        var tick = name.IndexOf('`');
        if (tick > 0) name = name[..tick];
        return name.Trim();
    }

    private static string NormalizeMethodName(string name)
    {
        var tick = name.IndexOf('`');
        if (tick > 0) name = name[..tick];
        return name.Trim();
    }
}
