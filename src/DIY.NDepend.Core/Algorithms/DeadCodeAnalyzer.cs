using DIY.NDepend.Core.CodeModel;

namespace DIY.NDepend.Core.Algorithms;

public static class DeadCodeAnalyzer
{
    public static IReadOnlyDictionary<IType, int> FindDeadTypes(ICodeBase codeBase)
    {
        static bool CanBeConsideredDead(IType t) =>
            !t.IsPublic &&
            !t.IsPubliclyVisible &&
            !t.IsGeneratedByCompiler &&
            t.Name != "Program" &&
            !t.HasAttribute("IsNotDeadCode") &&
            !t.HasAttribute("IsNotDeadCodeAttribute") &&
            !(t.IsStatic && t.NbMethods == 0 && t.Fields.All(f => f.IsLiteral)) &&
            t.MethodsAndConstructors.All(m => !m.IsEntryPoint);

        var initiallyUnused = codeBase.Application.Types
            .Where(t => t.NbTypesUsingMe == 0 && CanBeConsideredDead(t));

        return initiallyUnused.FillIterative(deadSoFar =>
        {
            var deadSet = deadSoFar.ToHashSet();
            return codeBase.Application.Types
                .Where(t => !deadSet.Contains(t) &&
                            CanBeConsideredDead(t) &&
                            t.TypesUsingMe.Count > 0 &&
                            t.TypesUsingMe.All(u => deadSet.Contains(u)));
        });
    }

    public static IReadOnlyDictionary<IMethod, int> FindDeadMethods(ICodeBase codeBase)
    {
        static bool CanBeConsideredDead(IMethod m) =>
            !m.IsPublic &&
            !m.IsPubliclyVisible &&
            !m.IsGeneratedByCompiler &&
            !(m.ParentType?.IsGeneratedByCompiler ?? false) &&
            !m.IsEntryPoint &&
            !m.IsExplicitInterfaceImpl &&
            !m.IsClassConstructor &&
            !m.IsFinalizer &&
            !m.IsVirtual &&
            !m.IsAbstract &&
            !(m.IsConstructor && m.IsProtected) &&
            !m.IsEventAdder &&
            !m.IsEventRemover &&
            !m.HasAttribute("IsNotDeadCode") &&
            !m.HasAttribute("IsNotDeadCodeAttribute") &&
            !m.FullName.Contains(".Resources.", StringComparison.Ordinal);

        var initiallyUnused = codeBase.Application.Methods
            .Where(m => m.NbMethodsCallingMe == 0 && CanBeConsideredDead(m));

        return initiallyUnused.FillIterative(deadSoFar =>
        {
            var deadSet = deadSoFar.ToHashSet();
            return codeBase.Application.Methods
                .Where(m => !deadSet.Contains(m) &&
                            CanBeConsideredDead(m) &&
                            m.MethodsCallingMe.Count > 0 &&
                            m.MethodsCallingMe.All(c => deadSet.Contains(c)));
        });
    }

    public static IReadOnlyList<IField> FindDeadFields(ICodeBase codeBase)
    {
        var deadMethodSet = FindDeadMethods(codeBase).Keys.ToHashSet();
        return codeBase.Application.Fields
            .Where(f =>
                (f.NbMethodsUsingMe == 0 || f.MethodsUsingMe.All(m => deadMethodSet.Contains(m))) &&
                !f.IsPublic &&
                !f.IsPubliclyVisible &&
                !f.IsGeneratedByCompiler &&
                !(f.ParentType?.IsGeneratedByCompiler ?? false) &&
                !f.IsLiteral &&
                !f.IsEnumValue &&
                !f.IsEventDelegateObject &&
                f.Name != "value__" &&
                !f.HasAttribute("IsNotDeadCode") &&
                !f.HasAttribute("IsNotDeadCodeAttribute"))
            .ToList();
    }
}
