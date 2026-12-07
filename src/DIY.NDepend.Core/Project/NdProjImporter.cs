using System.Xml.Linq;

namespace DIY.NDepend.Core.Project;

/// <summary>
/// Imports legacy NDepend (.ndproj) XML project files into DiyNDependProject.
/// </summary>
public static class NdProjImporter
{
    public static DiyNDependProject Import(string ndprojPath)
    {
        var fullPath = Path.GetFullPath(ndprojPath);
        var baseDir = Path.GetDirectoryName(fullPath) ?? Directory.GetCurrentDirectory();
        var doc = XDocument.Load(fullPath);
        var root = doc.Root ?? throw new InvalidDataException($"Invalid .ndproj XML file: {ndprojPath}");

        var project = new DiyNDependProject
        {
            Name = root.Attribute("AppName")?.Value
                   ?? Path.GetFileNameWithoutExtension(fullPath)
        };

        // 1. IDEFiles / Visual Studio solutions & projects
        foreach (var ideFile in root.Descendants("IDEFile"))
        {
            var rawPath = ideFile.Attribute("FilePath")?.Value;
            if (!string.IsNullOrWhiteSpace(rawPath))
            {
                var resolved = ResolveNdPath(rawPath, baseDir);
                if (resolved is not null && !project.TargetPaths.Contains(resolved, StringComparer.OrdinalIgnoreCase))
                {
                    project.TargetPaths.Add(resolved);
                }
            }
        }

        // 2. Explicit Assemblies if no IDEFiles found
        if (project.TargetPaths.Count == 0)
        {
            var dirs = root.Descendants("Dir").Select(d => ResolveNdPath(d.Value, baseDir)).Where(d => d is not null).ToList();
            foreach (var asmNode in root.Descendants("Assembly"))
            {
                var asmName = asmNode.Attribute("Name")?.Value;
                if (string.IsNullOrWhiteSpace(asmName)) continue;

                foreach (var dir in dirs)
                {
                    if (dir is null) continue;
                    var dll = Path.Combine(dir, asmName + ".dll");
                    var exe = Path.Combine(dir, asmName + ".exe");
                    if (File.Exists(dll)) { project.TargetPaths.Add(dll); break; }
                    if (File.Exists(exe)) { project.TargetPaths.Add(exe); break; }
                }
            }
        }

        // 3. OutputDir
        var outputDir = root.Element("OutputDir")?.Value;
        if (!string.IsNullOrWhiteSpace(outputDir))
        {
            project.OutputDirectory = ResolveNdPath(outputDir, baseDir) ?? project.OutputDirectory;
        }

        // 4. Coverage files
        foreach (var cov in root.Descendants("CoverageFile"))
        {
            var covPath = cov.Attribute("FilePath")?.Value ?? cov.Value;
            var resolved = ResolveNdPath(covPath, baseDir);
            if (resolved is not null) project.CoverageFiles.Add(resolved);
        }

        // 5. Embedded CQLinq Queries (extract valid query strings)
        foreach (var q in root.Descendants("Query"))
        {
            var activeAttr = q.Attribute("IsActive")?.Value;
            if (string.Equals(activeAttr, "False", StringComparison.OrdinalIgnoreCase)) continue;
            var queryText = q.Value?.Trim();
            if (!string.IsNullOrWhiteSpace(queryText) &&
                (queryText.Contains("from ", StringComparison.Ordinal) || queryText.Contains("warnif ", StringComparison.Ordinal)))
            {
                project.InlineCustomQueries.Add(queryText);
            }
        }

        return project;
    }

    private static string? ResolveNdPath(string rawPath, string baseDir)
    {
        if (string.IsNullOrWhiteSpace(rawPath)) return null;
        var expanded = Environment.ExpandEnvironmentVariables(rawPath.Trim());
        // Strip NDepend-style $(var) placeholders if unresolved
        if (expanded.StartsWith(".\\", StringComparison.Ordinal) || expanded.StartsWith("./", StringComparison.Ordinal) || !Path.IsPathRooted(expanded))
        {
            return Path.GetFullPath(Path.Combine(baseDir, expanded));
        }
        return Path.GetFullPath(expanded);
    }
}
