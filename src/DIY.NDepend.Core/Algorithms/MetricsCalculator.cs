using DIY.NDepend.Core.CodeModel;

namespace DIY.NDepend.Core.Algorithms;

public static class MetricsCalculator
{
    public static void ComputeAll(CodeBaseModel codeBase)
    {
        ResolveCrossReferences(codeBase);
        PropagateStateMachineAndClosureDependencies(codeBase);
        ComputeTypeHierarchyAndCohesion(codeBase);
        ComputeMethodPropertiesAndVisibility(codeBase);
        ComputeNamespaceDependenciesAndLevels(codeBase);
        ComputeAssemblyMetricsAndBuildOrder(codeBase);
        ComputePageRanks(codeBase);
        codeBase.RebuildViews();
    }

    private static void ResolveCrossReferences(CodeBaseModel codeBase)
    {
        var assembliesByName = new Dictionary<string, AssemblyModel>(StringComparer.OrdinalIgnoreCase);
        foreach (var asm in codeBase.AssembliesList)
        {
            assembliesByName.TryAdd(asm.Name, asm);
            asm.AssembliesUsedList.Clear();
            asm.AssembliesUsingMeList.Clear();
        }

        var typesByFullName = new Dictionary<string, TypeModel>(StringComparer.Ordinal);
        foreach (var type in codeBase.AssembliesList.SelectMany(a => a.NamespacesList).SelectMany(n => n.TypesList))
        {
            typesByFullName.TryAdd(type.FullName, type);
            type.TypesUsedList.Clear();
            type.TypesUsingMeList.Clear();
            type.InterfacesImplementedList.Clear();
            type.DerivedTypesList.Clear();
            type.DirectDerivedTypesList.Clear();
            type.BaseClassesList.Clear();
            type.NestedTypesList.Clear();
        }

        var methodsBySignature = new Dictionary<string, List<MethodModel>>(StringComparer.Ordinal);
        var fieldsByFullName = new Dictionary<string, FieldModel>(StringComparer.Ordinal);
        foreach (var type in typesByFullName.Values)
        {
            foreach (var m in type.MethodsList)
            {
                m.MethodsCalledList.Clear();
                m.MethodsCallingMeList.Clear();
                m.TypesUsedList.Clear();
                m.FieldsUsedList.Clear();
                m.FieldsAssignedList.Clear();
                m.FieldsReadButNotAssignedList.Clear();

                if (!methodsBySignature.TryGetValue(m.Signature, out var list))
                {
                    list = [];
                    methodsBySignature[m.Signature] = list;
                }
                list.Add(m);
            }

            foreach (var f in type.FieldsList)
            {
                f.MethodsUsingMeList.Clear();
                f.MethodsAssigningMeList.Clear();
                f.MethodsReadingMeButNotAssigningMeList.Clear();
                fieldsByFullName.TryAdd(f.FullName, f);
            }
        }

        // Resolve nested types, base types, interfaces
        foreach (var type in typesByFullName.Values)
        {
            if (type.OuterTypeFullName is not null && typesByFullName.TryGetValue(type.OuterTypeFullName, out var outer))
            {
                type.OuterType = outer;
                outer.NestedTypesList.Add(type);
            }

            if (type.BaseTypeFullName is not null && typesByFullName.TryGetValue(type.BaseTypeFullName, out var baseType))
            {
                type.BaseClass = baseType;
                baseType.DirectDerivedTypesList.Add(type);
            }

            foreach (var ifaceName in type.RawInterfaceFullNames.Distinct(StringComparer.Ordinal))
            {
                if (typesByFullName.TryGetValue(ifaceName, out var ifaceType))
                {
                    type.InterfacesImplementedList.Add(ifaceType);
                }
            }
        }

        // Resolve methods -> called methods, fields, return types, types used
        foreach (var type in typesByFullName.Values)
        {
            var typeUsedSet = new HashSet<IType>();
            if (type.BaseClass is not null && !ReferenceEquals(type.BaseClass, type))
            {
                typeUsedSet.Add(type.BaseClass);
            }
            foreach (var iface in type.InterfacesImplementedList)
            {
                if (!ReferenceEquals(iface, type)) typeUsedSet.Add(iface);
            }

            foreach (var method in type.MethodsList)
            {
                if (typesByFullName.TryGetValue(method.ReturnTypeName, out var retType))
                {
                    method.ReturnType = retType;
                    if (!ReferenceEquals(retType, type)) typeUsedSet.Add(retType);
                }

                var methodCalledSet = new HashSet<IMethod>();
                var methodTypeUsedSet = new HashSet<IType>();
                var fieldsReadSet = new HashSet<IField>();
                var fieldsAssignedSet = new HashSet<IField>();

                foreach (var calleeSig in method.RawCalledMethodSignatures)
                {
                    if (methodsBySignature.TryGetValue(calleeSig, out var matches))
                    {
                        foreach (var targetMethod in matches)
                        {
                            if (!ReferenceEquals(targetMethod, method) && methodCalledSet.Add(targetMethod))
                            {
                                method.MethodsCalledList.Add(targetMethod);
                                targetMethod.MethodsCallingMeList.Add(method);
                            }
                            if (!ReferenceEquals(targetMethod.ParentTypeModel, type))
                            {
                                methodTypeUsedSet.Add(targetMethod.ParentTypeModel);
                                typeUsedSet.Add(targetMethod.ParentTypeModel);
                            }
                        }
                    }
                }

                foreach (var rawType in method.RawTypeDependencies)
                {
                    if (typesByFullName.TryGetValue(rawType, out var depType))
                    {
                        methodTypeUsedSet.Add(depType);
                        if (!ReferenceEquals(depType, type))
                        {
                            typeUsedSet.Add(depType);
                        }
                    }
                }

                foreach (var fieldFullName in method.RawFieldsAssigned)
                {
                    if (fieldsByFullName.TryGetValue(fieldFullName, out var fld))
                    {
                        if (fieldsAssignedSet.Add(fld))
                        {
                            method.FieldsAssignedList.Add(fld);
                            fld.MethodsAssigningMeList.Add(method);
                            if (!fld.MethodsUsingMeList.Contains(method)) fld.MethodsUsingMeList.Add(method);
                        }
                        if (!ReferenceEquals(fld.ParentTypeModel, type))
                        {
                            methodTypeUsedSet.Add(fld.ParentTypeModel);
                            typeUsedSet.Add(fld.ParentTypeModel);
                        }
                    }
                }

                foreach (var fieldFullName in method.RawFieldsRead)
                {
                    if (fieldsByFullName.TryGetValue(fieldFullName, out var fld))
                    {
                        fieldsReadSet.Add(fld);
                        if (!fld.MethodsUsingMeList.Contains(method)) fld.MethodsUsingMeList.Add(method);
                        if (!ReferenceEquals(fld.ParentTypeModel, type))
                        {
                            methodTypeUsedSet.Add(fld.ParentTypeModel);
                            typeUsedSet.Add(fld.ParentTypeModel);
                        }
                    }
                }

                foreach (var fld in fieldsReadSet.Union(fieldsAssignedSet))
                {
                    method.FieldsUsedList.Add(fld);
                    if (!fieldsAssignedSet.Contains(fld))
                    {
                        method.FieldsReadButNotAssignedList.Add(fld);
                        if (fld is FieldModel fm)
                        {
                            fm.MethodsReadingMeButNotAssigningMeList.Add(method);
                        }
                    }
                }

                method.TypesUsedList.AddRange(methodTypeUsedSet);
            }

            foreach (var fld in type.FieldsList)
            {
                if (typesByFullName.TryGetValue(fld.FieldTypeName, out var ft))
                {
                    fld.FieldType = ft;
                    if (!ReferenceEquals(ft, type)) typeUsedSet.Add(ft);
                }
            }

            foreach (var rawType in type.RawTypeDependencies)
            {
                if (typesByFullName.TryGetValue(rawType, out var depType) && !ReferenceEquals(depType, type))
                {
                    typeUsedSet.Add(depType);
                }
            }

            foreach (var used in typeUsedSet)
            {
                type.TypesUsedList.Add(used);
                if (used is TypeModel usedModel && !usedModel.TypesUsingMeList.Contains(type))
                {
                    usedModel.TypesUsingMeList.Add(type);
                }
            }
        }

        foreach (var type in codeBase.AssembliesList.SelectMany(a => a.NamespacesList).SelectMany(n => n.TypesList))
        {
            foreach (var used in type.SourceTypeDependencies)
            {
                if (!type.TypesUsedList.Contains(used)) type.TypesUsedList.Add(used);
                if (!used.TypesUsingMeList.Contains(type)) used.TypesUsingMeList.Add(type);
            }
        }

        // Resolve assembly references (from both raw assembly references and resolved type usages)
        foreach (var asm in codeBase.AssembliesList)
        {
            var usedSet = new HashSet<AssemblyModel>();
            foreach (var rawAsm in asm.RawReferencedAssemblyNames)
            {
                if (assembliesByName.TryGetValue(rawAsm, out var dep) && !ReferenceEquals(dep, asm))
                {
                    usedSet.Add(dep);
                }
            }

            foreach (var type in asm.NamespacesList.SelectMany(n => n.TypesList))
            {
                foreach (var usedType in type.TypesUsedList)
                {
                    if (usedType.ParentAssembly is AssemblyModel depAsm && !ReferenceEquals(depAsm, asm))
                    {
                        usedSet.Add(depAsm);
                    }
                }
            }

            foreach (var depAsm in usedSet)
            {
                asm.AssembliesUsedList.Add(depAsm);
                if (!depAsm.AssembliesUsingMeList.Contains(asm))
                {
                    depAsm.AssembliesUsingMeList.Add(asm);
                }
            }
        }
    }

    private static void PropagateStateMachineAndClosureDependencies(CodeBaseModel codeBase)
    {
        foreach (var asm in codeBase.AssembliesList)
        {
            var typesByFullName = new Dictionary<string, TypeModel>(StringComparer.Ordinal);
            foreach (var t in asm.NamespacesList.SelectMany(n => n.TypesList))
            {
                typesByFullName.TryAdd(t.FullName, t);
            }

            foreach (var type in typesByFullName.Values)
            {
                foreach (var method in type.MethodsList)
                {
                    if (string.IsNullOrEmpty(method.StateMachineTypeFullName)) continue;
                    if (!typesByFullName.TryGetValue(method.StateMachineTypeFullName, out var smType)) continue;

                    smType.IsGeneratedByCompiler = true;
                    var moveNext = smType.MethodsList.FirstOrDefault(m => m.Name == "MoveNext");
                    if (moveNext is null) continue;

                    // Attribute IL metrics and dependencies from MoveNext back to the declaring async/iterator method
                    method.NbILInstructions += moveNext.NbILInstructions;
                    method.ILCyclomaticComplexity = Math.Max(method.ILCyclomaticComplexity, moveNext.ILCyclomaticComplexity);
                    method.ILNestingDepth = Math.Max(method.ILNestingDepth, moveNext.ILNestingDepth);
                    method.IsUsingBoxing |= moveNext.IsUsingBoxing;
                    method.IsUsingUnboxing |= moveNext.IsUsingUnboxing;
                    method.IsUsingPointers |= moveNext.IsUsingPointers;
                    method.IsUsingPinning |= moveNext.IsUsingPinning;

                    foreach (var callee in moveNext.MethodsCalledList)
                    {
                        if (ReferenceEquals(callee, method) || ReferenceEquals(callee.ParentType, smType)) continue;
                        if (!method.MethodsCalledList.Contains(callee))
                        {
                            method.MethodsCalledList.Add(callee);
                            if (callee is MethodModel cm && !cm.MethodsCallingMeList.Contains(method))
                            {
                                cm.MethodsCallingMeList.Add(method);
                            }
                        }
                    }

                    foreach (var depType in moveNext.TypesUsedList)
                    {
                        if (ReferenceEquals(depType, smType) || ReferenceEquals(depType, type)) continue;
                        if (!method.TypesUsedList.Contains(depType)) method.TypesUsedList.Add(depType);
                        if (!type.TypesUsedList.Contains(depType))
                        {
                            type.TypesUsedList.Add(depType);
                            if (depType is TypeModel tm && !tm.TypesUsingMeList.Contains(type))
                            {
                                tm.TypesUsingMeList.Add(type);
                            }
                        }
                        if (depType.ParentAssembly is AssemblyModel depAsm &&
                            !ReferenceEquals(depAsm, type.ParentAssemblyModel) &&
                            !type.ParentAssemblyModel.AssembliesUsedList.Contains(depAsm))
                        {
                            type.ParentAssemblyModel.AssembliesUsedList.Add(depAsm);
                            depAsm.AssembliesUsingMeList.Add(type.ParentAssemblyModel);
                        }
                    }

                    foreach (var fld in moveNext.FieldsUsedList)
                    {
                        if (ReferenceEquals(fld.ParentType, smType)) continue;
                        if (!method.FieldsUsedList.Contains(fld)) method.FieldsUsedList.Add(fld);
                        if (fld is FieldModel fm && !fm.MethodsUsingMeList.Contains(method)) fm.MethodsUsingMeList.Add(method);
                    }

                    foreach (var fld in moveNext.FieldsAssignedList)
                    {
                        if (ReferenceEquals(fld.ParentType, smType)) continue;
                        if (!method.FieldsAssignedList.Contains(fld)) method.FieldsAssignedList.Add(fld);
                        if (fld is FieldModel fm && !fm.MethodsAssigningMeList.Contains(method)) fm.MethodsAssigningMeList.Add(method);
                    }
                }
            }
        }
    }

    private static void ComputeTypeHierarchyAndCohesion(CodeBaseModel codeBase)
    {
        var allTypes = codeBase.AssembliesList.SelectMany(a => a.NamespacesList).SelectMany(n => n.TypesList).ToList();

        // BaseClasses chain & DepthOfInheritance
        foreach (var type in allTypes)
        {
            var visited = new HashSet<IType>();
            var cur = type.BaseClass;
            while (cur is not null && visited.Add(cur))
            {
                type.BaseClassesList.Add(cur);
                if (cur is TypeModel bm && !bm.DerivedTypesList.Contains(type))
                {
                    bm.DerivedTypesList.Add(type);
                }
                cur = cur.BaseClass;
            }
            type.DepthOfInheritance = type.BaseClassesList.Count;
            var topClass = type.BaseClassesList.Count > 0 ? type.BaseClassesList[^1] as TypeModel : type;
            if (type.IsClass &&
                topClass is not null &&
                !string.Equals(topClass.FullName, "System.Object", StringComparison.Ordinal) &&
                !string.IsNullOrEmpty(topClass.BaseTypeFullName) &&
                topClass.BaseClass is null)
            {
                // Root external base class (e.g., System.Object) is not loaded -> include it in DIT
                type.DepthOfInheritance++;
            }
        }

        // LCOM & LCOMHS (Henderson-Sellers)
        foreach (var type in allTypes)
        {
            var methods = type.InstanceMethods.Where(m => !m.IsGeneratedByCompiler && !m.IsAbstract).ToList();
            var fields = type.InstanceFields.Where(f => !f.IsGeneratedByCompiler && !f.IsEventDelegateObject).ToList();
            var mCount = methods.Count;
            var aCount = fields.Count;

            if (mCount <= 1 || aCount == 0)
            {
                type.LCOM = 0;
                type.LCOMHS = 0;
            }
            else
            {
                // LCOMHS = (1 - (sum(mA)/a)/m) / (1 - 1/m)
                double sumFieldAccesses = 0;
                var fieldSet = new HashSet<IField>(fields);
                foreach (var fld in fields)
                {
                    var countUsing = methods.Count(m => m.FieldsUsed.Contains(fld));
                    sumFieldAccesses += countUsing;
                }
                var avgAccessPerField = sumFieldAccesses / aCount;
                var lcomHs = (1.0 - avgAccessPerField / mCount) / (1.0 - 1.0 / mCount);
                type.LCOMHS = Math.Round(Math.Clamp(lcomHs, 0.0, 2.0), 3);

                // Standard Chidamber & Kemerer LCOM: P - Q where P = pairs sharing no fields, Q = pairs sharing >= 1 field
                int p = 0, q = 0;
                var methodFieldSets = methods.Select(m => m.FieldsUsed.Where(f => fieldSet.Contains(f)).ToHashSet()).ToList();
                for (var i = 0; i < mCount; i++)
                {
                    for (var j = i + 1; j < mCount; j++)
                    {
                        if (methodFieldSets[i].Overlaps(methodFieldSets[j])) q++;
                        else p++;
                    }
                }
                type.LCOM = Math.Max(0, p - q);
            }

            // IsImmutable: struct or class where all instance fields are readonly/immutable (and not compiler-generated)
            if (!type.IsInterface && !type.IsEnumeration && !type.IsDelegate)
            {
                var instanceFields = type.InstanceFields.ToList();
                type.IsImmutable = instanceFields.Count > 0 && instanceFields.All(f => f.IsImmutable);
            }

            // Type visibility reduction
            if (type.IsPublic && !type.IsNested && !type.IsThirdParty && !type.IsGeneratedByCompiler)
            {
                var usedExternally = type.TypesUsingMeList.Any(u => !ReferenceEquals(u.ParentAssembly, type.ParentAssembly));
                var hasDerivedExternal = type.DerivedTypesList.Any(d => !ReferenceEquals(d.ParentAssembly, type.ParentAssembly));
                var hasExternalMethodCaller = type.MethodsList.Any(m =>
                    m.MethodsCallingMeList.Any(c => !ReferenceEquals(c.ParentAssembly, type.ParentAssembly)));
                type.CouldBeInternal = !usedExternally && !hasDerivedExternal && !hasExternalMethodCaller && type.MethodsList.All(m => !m.IsEntryPoint);
                type.OptimalVisibility = type.CouldBeInternal ? Visibility.Internal : type.Visibility;
            }
            else
            {
                type.OptimalVisibility = type.Visibility;
            }

            // Method dependency cycle inside type
            var methodCycles = TarjanScc.FindCycles(type.MethodsList.Cast<IMethod>(), m => m.MethodsCalled.Where(c => ReferenceEquals(c.ParentType, type)));
            type.ContainsMethodDependencyCycle = methodCycles.Count > 0;
        }

        // Type cycles across Application types & topological levels
        var appTypes = codeBase.AssembliesList.Where(a => !a.IsThirdParty)
            .SelectMany(a => a.NamespacesList)
            .SelectMany(n => n.TypesList)
            .Where(t => !t.IsGeneratedByCompiler)
            .Cast<IType>()
            .ToList();

        var typeCycles = TarjanScc.FindCycles(appTypes, t => t.TypesUsed);
        codeBase.TypeCyclesList.Clear();
        codeBase.TypeCyclesList.AddRange(typeCycles);

        var (typeLevels, _, _) = TarjanScc.ComputeLevelsAndBuildOrder(appTypes, t => t.TypesUsed);
        foreach (var (t, lvl) in typeLevels)
        {
            if (t is TypeModel tm) tm.Level = lvl;
        }
    }

    private static void ComputeMethodPropertiesAndVisibility(CodeBaseModel codeBase)
    {
        foreach (var type in codeBase.AssembliesList.SelectMany(a => a.NamespacesList).SelectMany(n => n.TypesList))
        {
            var overloadsByName = type.MethodsList.GroupBy(m => m.Name, StringComparer.Ordinal)
                .ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal);

            foreach (var m in type.MethodsList)
            {
                if (overloadsByName.TryGetValue(m.Name, out var count))
                {
                    m.NbOverloads = count;
                }

                if (type.IsThirdParty || m.IsGeneratedByCompiler || m.IsConstructor || m.IsClassConstructor ||
                    m.IsVirtual || m.IsAbstract || m.IsExplicitInterfaceImpl || m.IsEntryPoint)
                {
                    m.OptimalVisibility = m.Visibility;
                    continue;
                }

                var callersOutsideType = m.MethodsCallingMeList.Any(c => !ReferenceEquals(c.ParentType, type));
                var callersOutsideAsm = m.MethodsCallingMeList.Any(c => !ReferenceEquals(c.ParentAssembly, type.ParentAssembly));

                if (m.Visibility != Visibility.Private && !callersOutsideType)
                {
                    m.CouldBePrivate = !m.IsPublic || type.CouldBeInternal;
                }

                if (m.IsPublic && !callersOutsideAsm && !m.CouldBePrivate)
                {
                    m.CouldBeInternal = true;
                }

                m.OptimalVisibility = m.CouldBePrivate
                    ? Visibility.Private
                    : m.CouldBeInternal
                        ? Visibility.Internal
                        : m.Visibility;
            }
        }
    }

    private static void ComputeNamespaceDependenciesAndLevels(CodeBaseModel codeBase)
    {
        var allNamespaces = codeBase.AssembliesList.SelectMany(a => a.NamespacesList).ToList();
        foreach (var ns in allNamespaces)
        {
            ns.NamespacesUsedList.Clear();
            ns.NamespacesUsingMeList.Clear();
        }

        foreach (var ns in allNamespaces)
        {
            var usedSet = new HashSet<INamespace>();
            foreach (var type in ns.TypesList)
            {
                foreach (var depType in type.TypesUsedList)
                {
                    if (!ReferenceEquals(depType.ParentNamespace, ns))
                    {
                        usedSet.Add(depType.ParentNamespace);
                    }
                }
            }

            foreach (var depNs in usedSet)
            {
                ns.NamespacesUsedList.Add(depNs);
                if (depNs is NamespaceModel depModel && !depModel.NamespacesUsingMeList.Contains(ns))
                {
                    depModel.NamespacesUsingMeList.Add(ns);
                }
            }

            // Type cycle inside namespace
            var nsTypeCycles = TarjanScc.FindCycles(ns.TypesList.Cast<IType>(), t => t.TypesUsed.Where(u => ReferenceEquals(u.ParentNamespace, ns)));
            ns.ContainsTypeDependencyCycle = nsTypeCycles.Count > 0;
            ns.CouldBeInternal = !ns.ParentAssembly.IsThirdParty && ns.TypesList.Count > 0 && ns.TypesList.All(t => !t.IsPublic || t.CouldBeInternal);
        }

        var appNamespaces = codeBase.AssembliesList.Where(a => !a.IsThirdParty)
            .SelectMany(a => a.NamespacesList)
            .Cast<INamespace>()
            .ToList();

        var nsCycles = TarjanScc.FindCycles(appNamespaces, n => n.NamespacesUsed);
        codeBase.NamespaceCyclesList.Clear();
        codeBase.NamespaceCyclesList.AddRange(nsCycles);

        var (nsLevels, _, _) = TarjanScc.ComputeLevelsAndBuildOrder(appNamespaces, n => n.NamespacesUsed);
        foreach (var (n, lvl) in nsLevels)
        {
            if (n is NamespaceModel nm) nm.Level = lvl;
        }
    }

    private static void ComputeAssemblyMetricsAndBuildOrder(CodeBaseModel codeBase)
    {
        foreach (var asm in codeBase.AssembliesList)
        {
            var types = asm.NamespacesList.SelectMany(n => n.TypesList).Where(t => !t.IsGeneratedByCompiler).ToList();
            var nbTypes = types.Count;
            var nbAbstract = types.Count(t => t.IsAbstract || t.IsInterface);
            var a = nbTypes == 0 ? 0.0 : (double)nbAbstract / nbTypes;

            // Type-level afferent/efferent coupling for assembly metrics
            var externalTypesUsed = new HashSet<IType>();
            var externalTypesUsingMe = new HashSet<IType>();
            var internalRelations = 0;

            foreach (var t in types)
            {
                foreach (var used in t.TypesUsedList)
                {
                    if (ReferenceEquals(used.ParentAssembly, asm)) internalRelations++;
                    else externalTypesUsed.Add(used);
                }
                foreach (var user in t.TypesUsingMeList)
                {
                    if (!ReferenceEquals(user.ParentAssembly, asm)) externalTypesUsingMe.Add(user);
                }
            }

            asm.NbTypesUsed = externalTypesUsed.Count;
            asm.NbTypesUsingMe = externalTypesUsingMe.Count;

            var ca = asm.AfferentCoupling;
            var ce = asm.EfferentCoupling;
            var instability = (ca + ce) == 0 ? 0.0 : (double)ce / (ca + ce);
            var normDist = Math.Abs(a + instability - 1.0);
            var dist = normDist / Math.Sqrt(2.0);
            var cohesion = nbTypes == 0 ? 0.0 : (double)(internalRelations + 1) / nbTypes;

            asm.Abstractness = Math.Round(a, 3);
            asm.Instability = Math.Round(instability, 3);
            asm.NormDistFromMainSeq = Math.Round(normDist, 3);
            asm.DistFromMainSeq = Math.Round(dist, 3);
            asm.RelationalCohesion = Math.Round(cohesion, 3);

            var asmNsCycles = TarjanScc.FindCycles(
                asm.NamespacesList.Cast<INamespace>(),
                n => n.NamespacesUsed.Where(u => ReferenceEquals(u.ParentAssembly, asm)));
            asm.ContainsNamespaceDependencyCycle = asmNsCycles.Count > 0;
        }

        var appAssemblies = codeBase.AssembliesList.Where(a => !a.IsThirdParty).Cast<IAssembly>().ToList();
        var asmCycles = TarjanScc.FindCycles(appAssemblies, a => a.AssembliesUsed);
        codeBase.AssemblyCyclesList.Clear();
        codeBase.AssemblyCyclesList.AddRange(asmCycles);

        var (asmLevels, buildOrder, _) = TarjanScc.ComputeLevelsAndBuildOrder(appAssemblies, a => a.AssembliesUsed);
        foreach (var (a, lvl) in asmLevels)
        {
            if (a is AssemblyModel am) am.Level = lvl;
        }

        codeBase.BuildOrderList.Clear();
        codeBase.BuildOrderList.AddRange(buildOrder);
    }

    private static void ComputePageRanks(CodeBaseModel codeBase)
    {
        var appTypes = codeBase.AssembliesList.Where(a => !a.IsThirdParty)
            .SelectMany(a => a.NamespacesList)
            .SelectMany(n => n.TypesList)
            .Where(t => !t.IsGeneratedByCompiler)
            .ToList();

        ComputePageRankCore(
            appTypes,
            t => t.TypesUsedList.OfType<TypeModel>().Where(u => !u.IsThirdParty && !u.IsGeneratedByCompiler),
            (t, r) => t.Rank = Math.Round(r, 4));

        var appMethods = appTypes.SelectMany(t => t.MethodsList).Where(m => !m.IsGeneratedByCompiler).ToList();
        ComputePageRankCore(
            appMethods,
            m => m.MethodsCalledList.OfType<MethodModel>().Where(u => !u.IsThirdParty && !u.IsGeneratedByCompiler),
            (m, r) => m.Rank = Math.Round(r, 4));
    }

    private static void ComputePageRankCore<T>(
        IReadOnlyList<T> nodes,
        Func<T, IEnumerable<T>> getOutgoing,
        Action<T, double> setRank)
        where T : class
    {
        var n = nodes.Count;
        if (n == 0) return;

        var indexMap = new Dictionary<T, int>(n);
        for (var i = 0; i < n; i++) indexMap[nodes[i]] = i;

        var outgoing = new int[n][];
        for (var i = 0; i < n; i++)
        {
            outgoing[i] = getOutgoing(nodes[i])
                .Where(t => indexMap.ContainsKey(t) && !ReferenceEquals(t, nodes[i]))
                .Select(t => indexMap[t])
                .Distinct()
                .ToArray();
        }

        const double damping = 0.85;
        var ranks = Enumerable.Repeat(1.0 / n, n).ToArray();
        var next = new double[n];

        for (var iter = 0; iter < 25; iter++)
        {
            Array.Fill(next, (1.0 - damping) / n);
            var danglingSum = 0.0;
            for (var i = 0; i < n; i++)
            {
                if (outgoing[i].Length == 0)
                {
                    danglingSum += ranks[i];
                }
                else
                {
                    var share = damping * ranks[i] / outgoing[i].Length;
                    foreach (var targetIdx in outgoing[i])
                    {
                        next[targetIdx] += share;
                    }
                }
            }

            if (danglingSum > 0)
            {
                var danglingShare = damping * danglingSum / n;
                for (var i = 0; i < n; i++) next[i] += danglingShare;
            }

            (ranks, next) = (next, ranks);
        }

        // Normalize so average rank is 1.0 (easy to read in reports)
        var avg = ranks.Average();
        for (var i = 0; i < n; i++)
        {
            setRank(nodes[i], avg > 0 ? ranks[i] / avg : 1.0);
        }
    }
}
