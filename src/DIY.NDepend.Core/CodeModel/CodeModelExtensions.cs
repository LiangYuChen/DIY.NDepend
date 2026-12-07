using System.Text.RegularExpressions;

namespace DIY.NDepend.Core.CodeModel;

public static class CodeModelExtensions
{
    public static IEnumerable<T> WithNameLike<T>(this IEnumerable<T> source, string regexPattern, bool ignoreCase = true)
        where T : ICodeElement
    {
        var options = ignoreCase ? RegexOptions.IgnoreCase : RegexOptions.None;
        var regex = new Regex(regexPattern, options);
        return source.Where(e => regex.IsMatch(e.Name) || regex.IsMatch(e.FullName));
    }

    public static IEnumerable<T> WithNameNotLike<T>(this IEnumerable<T> source, string regexPattern, bool ignoreCase = true)
        where T : ICodeElement
    {
        var options = ignoreCase ? RegexOptions.IgnoreCase : RegexOptions.None;
        var regex = new Regex(regexPattern, options);
        return source.Where(e => !regex.IsMatch(e.Name) && !regex.IsMatch(e.FullName));
    }

    public static IEnumerable<T> WithNameWildcardMatch<T>(this IEnumerable<T> source, string wildcardPattern)
        where T : ICodeElement
    {
        var escaped = "^" + Regex.Escape(wildcardPattern).Replace("\\*", ".*").Replace("\\?", ".") + "$";
        var regex = new Regex(escaped, RegexOptions.IgnoreCase);
        return source.Where(e => regex.IsMatch(e.Name) || regex.IsMatch(e.FullName));
    }

    public static IEnumerable<T> WithFullName<T>(this IEnumerable<T> source, string fullName)
        where T : ICodeElement
        => source.Where(e => string.Equals(e.FullName, fullName, StringComparison.Ordinal));

    public static IEnumerable<T> WithName<T>(this IEnumerable<T> source, string name)
        where T : ICodeElement
        => source.Where(e => string.Equals(e.Name, name, StringComparison.Ordinal));

    public static IEnumerable<T> JustMyCode<T>(this IEnumerable<T> source)
        where T : ICodeElement
        => source.Where(e => !e.IsThirdParty && !e.IsGeneratedByCompiler);

    public static IEnumerable<T> UsingAny<T>(this IEnumerable<T> source, IEnumerable<T> targets)
        where T : class, ICodeElement
    {
        var set = targets as HashSet<T> ?? targets.ToHashSet();
        if (set.Count == 0) return [];

        return source.Where(item => item switch
        {
            IAssembly a => a.AssembliesUsed.Any(u => u is T t && set.Contains(t)),
            INamespace n => n.NamespacesUsed.Any(u => u is T t && set.Contains(t)),
            IType ty => ty.TypesUsed.Any(u => u is T t && set.Contains(t)),
            IMethod m => m.MethodsCalled.Any(u => u is T t && set.Contains(t)),
            _ => false
        });
    }

    public static IEnumerable<T> UsedByAny<T>(this IEnumerable<T> source, IEnumerable<T> users)
        where T : class, ICodeElement
    {
        var set = users as HashSet<T> ?? users.ToHashSet();
        if (set.Count == 0) return [];

        return source.Where(item => item switch
        {
            IAssembly a => a.AssembliesUsingMe.Any(u => u is T t && set.Contains(t)),
            INamespace n => n.NamespacesUsingMe.Any(u => u is T t && set.Contains(t)),
            IType ty => ty.TypesUsingMe.Any(u => u is T t && set.Contains(t)),
            IMethod m => m.MethodsCallingMe.Any(u => u is T t && set.Contains(t)),
            _ => false
        });
    }

    public static IEnumerable<IType> DeriveFrom(this IEnumerable<IType> types, string baseTypeFullName)
        => types.Where(t => t.DeriveFrom(baseTypeFullName));

    public static IEnumerable<IType> DeriveFrom(this IEnumerable<IType> types, IType baseType)
        => types.Where(t => t.DeriveFrom(baseType));

    public static IEnumerable<IType> Implement(this IEnumerable<IType> types, string interfaceFullName)
        => types.Where(t => t.Implement(interfaceFullName));

    public static IEnumerable<IType> Implement(this IEnumerable<IType> types, IType interfaceType)
        => types.Where(t => t.Implement(interfaceType));

    public static IReadOnlyDictionary<T, int> FillIterative<T>(
        this IEnumerable<T> initialElements,
        Func<IEnumerable<T>, IEnumerable<T>> nextStep)
        where T : notnull
    {
        var result = new Dictionary<T, int>();
        var currentWave = new List<T>();
        foreach (var item in initialElements)
        {
            if (result.TryAdd(item, 0))
            {
                currentWave.Add(item);
            }
        }

        var depth = 1;
        while (currentWave.Count > 0)
        {
            var nextWave = new List<T>();
            foreach (var candidate in nextStep(result.Keys))
            {
                if (result.TryAdd(candidate, depth))
                {
                    nextWave.Add(candidate);
                }
            }

            currentWave = nextWave;
            depth++;
        }

        return result;
    }

    public static IReadOnlyDictionary<IType, int> DepthOfIsUsing(this IType root)
    {
        return new[] { root }.FillIterative(current =>
        {
            var set = current.ToHashSet();
            return set.SelectMany(t => t.TypesUsed).Where(t => !set.Contains(t));
        });
    }

    public static IReadOnlyDictionary<IType, int> DepthOfIsUsedBy(this IType root)
    {
        return new[] { root }.FillIterative(current =>
        {
            var set = current.ToHashSet();
            return set.SelectMany(t => t.TypesUsingMe).Where(t => !set.Contains(t));
        });
    }

    public static IReadOnlyDictionary<IAssembly, int> DepthOfIsUsing(this IAssembly root)
    {
        return new[] { root }.FillIterative(current =>
        {
            var set = current.ToHashSet();
            return set.SelectMany(a => a.AssembliesUsed).Where(a => !set.Contains(a));
        });
    }

    public static IReadOnlyDictionary<IAssembly, int> DepthOfIsUsedBy(this IAssembly root)
    {
        return new[] { root }.FillIterative(current =>
        {
            var set = current.ToHashSet();
            return set.SelectMany(a => a.AssembliesUsingMe).Where(a => !set.Contains(a));
        });
    }

    public static IReadOnlyDictionary<IMethod, int> DepthOfIsCalling(this IMethod root)
    {
        return new[] { root }.FillIterative(current =>
        {
            var set = current.ToHashSet();
            return set.SelectMany(m => m.MethodsCalled).Where(m => !set.Contains(m));
        });
    }

    public static IReadOnlyDictionary<IMethod, int> DepthOfIsCalledBy(this IMethod root)
    {
        return new[] { root }.FillIterative(current =>
        {
            var set = current.ToHashSet();
            return set.SelectMany(m => m.MethodsCallingMe).Where(m => !set.Contains(m));
        });
    }

    public static HashSet<T> ToHashSetEx<T>(this IEnumerable<T> source) => [.. source];
}
