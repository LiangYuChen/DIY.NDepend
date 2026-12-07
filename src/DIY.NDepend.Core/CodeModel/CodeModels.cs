namespace DIY.NDepend.Core.CodeModel;

public abstract class CodeElementBase : ICodeElement
{
    public required string Name { get; init; }
    public virtual string SimpleName => Name;
    public required string FullName { get; init; }
    public bool IsThirdParty { get; set; }
    public virtual bool IsAssembly => false;
    public virtual bool IsNamespace => false;
    public virtual bool IsType => false;
    public virtual bool IsMethod => false;
    public virtual bool IsField => false;
    public virtual bool IsMember => false;
    public virtual bool IsCodeContainer => false;
    public bool IsGeneratedByCompiler { get; set; }
    public bool SourceFileDeclAvailable => SourceDeclsList.Count > 0;
    public List<ISourceDecl> SourceDeclsList { get; } = [];
    public IReadOnlyList<ISourceDecl> SourceDecls => SourceDeclsList;
    public ICodeBase? ParentCodeBase { get; set; }

    public IAssembly? AsAssembly => this as IAssembly;
    public INamespace? AsNamespace => this as INamespace;
    public IType? AsType => this as IType;
    public IMethod? AsMethod => this as IMethod;
    public IField? AsField => this as IField;

    public override string ToString() => FullName;
}

public sealed class AssemblyModel : CodeElementBase, IAssembly
{
    public override bool IsAssembly => true;
    public override bool IsCodeContainer => true;

    public string Version { get; set; } = "1.0.0.0";
    public string TargetFramework { get; set; } = string.Empty;
    public string FilePath { get; set; } = string.Empty;
    public string? ProjectFilePath { get; set; }
    public bool PdbFound { get; set; }

    public List<NamespaceModel> NamespacesList { get; } = [];
    public IReadOnlyList<INamespace> ChildNamespaces => NamespacesList;
    public IReadOnlyList<IType> ChildTypes => NamespacesList.SelectMany(n => n.TypesList).ToList();
    public IReadOnlyList<IMethod> ChildMethods => NamespacesList.SelectMany(n => n.TypesList).SelectMany(t => t.MethodsList).ToList();
    public IReadOnlyList<IField> ChildFields => NamespacesList.SelectMany(n => n.TypesList).SelectMany(t => t.FieldsList).ToList();

    public List<IAssembly> AssembliesUsedList { get; } = [];
    public List<IAssembly> AssembliesUsingMeList { get; } = [];
    public List<string> RawReferencedAssemblyNames { get; } = [];
    public IReadOnlyList<IAssembly> AssembliesUsed => AssembliesUsedList;
    public IReadOnlyList<IAssembly> AssembliesUsingMe => AssembliesUsingMeList;

    public int NbNamespaces => NamespacesList.Count;
    public int NbTypes => NamespacesList.Sum(n => n.TypesList.Count);
    public int NbMethods => NamespacesList.Sum(n => n.TypesList.Sum(t => t.MethodsList.Count));
    public int NbFields => NamespacesList.Sum(n => n.TypesList.Sum(t => t.FieldsList.Count));

    public int NbTypesUsed { get; set; }
    public int NbTypesUsingMe { get; set; }
    public int AfferentCoupling => AssembliesUsingMeList.Count;
    public int EfferentCoupling => AssembliesUsedList.Count;
    public double Abstractness { get; set; }
    public double Instability { get; set; }
    public double DistFromMainSeq { get; set; }
    public double NormDistFromMainSeq { get; set; }
    public double RelationalCohesion { get; set; }
    public int? Level { get; set; }
    public bool ContainsNamespaceDependencyCycle { get; set; }

    public int NbLinesOfCode => NamespacesList.Sum(n => n.NbLinesOfCode);
    public int NbLinesOfComment => NamespacesList.Sum(n => n.NbLinesOfComment);
    public double PercentageComment => NbLinesOfCode + NbLinesOfComment == 0 ? 0.0 : Math.Round(100.0 * NbLinesOfComment / (NbLinesOfCode + NbLinesOfComment), 2);
    public int NbILInstructions => NamespacesList.Sum(n => n.NbILInstructions);

    public bool CoverageDataAvailable => NamespacesList.Any(n => n.CoverageDataAvailable);
    public int NbLinesOfCodeCovered => NamespacesList.Sum(n => n.NbLinesOfCodeCovered);
    public int NbLinesOfCodeNotCovered => NamespacesList.Sum(n => n.NbLinesOfCodeNotCovered);
    public double PercentageCoverage => NbLinesOfCodeCovered + NbLinesOfCodeNotCovered == 0 ? 0.0 : Math.Round(100.0 * NbLinesOfCodeCovered / (NbLinesOfCodeCovered + NbLinesOfCodeNotCovered), 2);

    public bool IsUsing(IAssembly other) => AssembliesUsedList.Contains(other);
    public bool IsUsedBy(IAssembly other) => AssembliesUsingMeList.Contains(other);
}

public sealed class NamespaceModel : CodeElementBase, INamespace
{
    public override bool IsNamespace => true;
    public override bool IsCodeContainer => true;

    public required AssemblyModel ParentAssemblyModel { get; init; }
    public IAssembly ParentAssembly => ParentAssemblyModel;

    public List<TypeModel> TypesList { get; } = [];
    public IReadOnlyList<IType> ChildTypes => TypesList;
    public IReadOnlyList<IMethod> ChildMethods => TypesList.SelectMany(t => t.MethodsList).ToList();
    public IReadOnlyList<IField> ChildFields => TypesList.SelectMany(t => t.FieldsList).ToList();

    public List<INamespace> NamespacesUsedList { get; } = [];
    public List<INamespace> NamespacesUsingMeList { get; } = [];
    public IReadOnlyList<INamespace> NamespacesUsed => NamespacesUsedList;
    public IReadOnlyList<INamespace> NamespacesUsingMe => NamespacesUsingMeList;

    public int NbTypes => TypesList.Count;
    public int NbMethods => TypesList.Sum(t => t.MethodsList.Count);
    public int NbFields => TypesList.Sum(t => t.FieldsList.Count);
    public int NbNamespacesUsed => NamespacesUsedList.Count;
    public int NbNamespacesUsingMe => NamespacesUsingMeList.Count;
    public int? Level { get; set; }
    public bool IsPublic => TypesList.Any(t => t.IsPublic);
    public bool IsInternal => !IsPublic;
    public bool CouldBeInternal { get; set; }
    public bool ContainsTypeDependencyCycle { get; set; }

    public int NbLinesOfCode => TypesList.Sum(t => t.NbLinesOfCode);
    public int NbLinesOfComment => TypesList.Sum(t => t.NbLinesOfComment);
    public double PercentageComment => NbLinesOfCode + NbLinesOfComment == 0 ? 0.0 : Math.Round(100.0 * NbLinesOfComment / (NbLinesOfCode + NbLinesOfComment), 2);
    public int NbILInstructions => TypesList.Sum(t => t.NbILInstructions);

    public bool CoverageDataAvailable => TypesList.Any(t => t.CoverageDataAvailable);
    public int NbLinesOfCodeCovered => TypesList.Sum(t => t.NbLinesOfCodeCovered);
    public int NbLinesOfCodeNotCovered => TypesList.Sum(t => t.NbLinesOfCodeNotCovered);
    public double PercentageCoverage => NbLinesOfCodeCovered + NbLinesOfCodeNotCovered == 0 ? 0.0 : Math.Round(100.0 * NbLinesOfCodeCovered / (NbLinesOfCodeCovered + NbLinesOfCodeNotCovered), 2);

    public bool IsUsing(INamespace other) => NamespacesUsedList.Contains(other);
    public bool IsUsedBy(INamespace other) => NamespacesUsingMeList.Contains(other);
}

public sealed class TypeModel : CodeElementBase, IType
{
    public override bool IsType => true;
    public override bool IsMember => true;
    public override bool IsCodeContainer => true;

    public override string SimpleName
    {
        get
        {
            var idx = Name.IndexOf('`');
            return idx > 0 ? Name[..idx] : Name;
        }
    }

    public required AssemblyModel ParentAssemblyModel { get; init; }
    public required NamespaceModel ParentNamespaceModel { get; init; }
    public IAssembly ParentAssembly => ParentAssemblyModel;
    public INamespace ParentNamespace => ParentNamespaceModel;
    public IType? ParentType => OuterType;

    public Visibility Visibility { get; set; } = Visibility.Internal;
    public bool IsPublic => Visibility == Visibility.Public;
    public bool IsInternal => Visibility == Visibility.Internal;
    public bool IsProtected => Visibility == Visibility.Protected;
    public bool IsPrivate => Visibility == Visibility.Private;
    public bool IsProtectedOrInternal => Visibility == Visibility.ProtectedOrInternal;
    public bool IsProtectedAndInternal => Visibility == Visibility.ProtectedAndInternal;
    public bool IsPubliclyVisible => Visibility is Visibility.Public or Visibility.Protected or Visibility.ProtectedOrInternal
        && (OuterType is null || OuterType.IsPubliclyVisible);
    public bool IsStatic { get; set; }
    public bool IsObsolete { get; set; }
    public Visibility OptimalVisibility { get; set; } = Visibility.Internal;
    public bool CouldBeInternal { get; set; }
    public bool CouldBePrivate { get; set; }

    public List<string> AttributesList { get; } = [];
    public IReadOnlyList<string> Attributes => AttributesList;
    public List<SuppressMessageInfo> SuppressMessagesList { get; } = [];
    public IReadOnlyList<SuppressMessageInfo> SuppressMessages => SuppressMessagesList;

    public string? BaseTypeFullName { get; set; }
    public IType? BaseClass { get; set; }
    public List<IType> BaseClassesList { get; } = [];
    public IReadOnlyList<IType> BaseClasses => BaseClassesList;
    public List<string> RawInterfaceFullNames { get; } = [];
    public List<IType> InterfacesImplementedList { get; } = [];
    public IReadOnlyList<IType> InterfacesImplemented => InterfacesImplementedList;
    public List<IType> DerivedTypesList { get; } = [];
    public IReadOnlyList<IType> DerivedTypes => DerivedTypesList;
    public List<IType> DirectDerivedTypesList { get; } = [];
    public IReadOnlyList<IType> DirectDerivedTypes => DirectDerivedTypesList;
    public List<IType> NestedTypesList { get; } = [];
    public IReadOnlyList<IType> NestedTypes => NestedTypesList;
    public IType? OuterType { get; set; }
    public string? OuterTypeFullName { get; set; }

    public List<MethodModel> MethodsList { get; } = [];
    public IReadOnlyList<IMethod> Methods => MethodsList.Where(m => !m.IsConstructor && !m.IsClassConstructor).ToList();
    public IReadOnlyList<IMethod> Constructors => MethodsList.Where(m => m.IsConstructor || m.IsClassConstructor).ToList();
    public IReadOnlyList<IMethod> MethodsAndConstructors => MethodsList;
    public IReadOnlyList<IMethod> InstanceMethods => MethodsList.Where(m => !m.IsStatic && !m.IsConstructor && !m.IsClassConstructor).ToList();
    public IReadOnlyList<IMethod> StaticMethods => MethodsList.Where(m => m.IsStatic && !m.IsClassConstructor).ToList();

    public List<FieldModel> FieldsList { get; } = [];
    public IReadOnlyList<IField> Fields => FieldsList;
    public IReadOnlyList<IField> InstanceFields => FieldsList.Where(f => !f.IsStatic).ToList();
    public IReadOnlyList<IField> StaticFields => FieldsList.Where(f => f.IsStatic).ToList();

    public List<IType> TypesUsedList { get; } = [];
    public List<IType> TypesUsingMeList { get; } = [];
    public List<string> RawTypeDependencies { get; } = [];
    public HashSet<TypeModel> SourceTypeDependencies { get; } = [];
    public IReadOnlyList<IType> TypesUsed => TypesUsedList;
    public IReadOnlyList<IType> TypesUsingMe => TypesUsingMeList;

    public int NbMethods => MethodsList.Count(m => !m.IsConstructor && !m.IsClassConstructor);
    public int NbFields => FieldsList.Count;
    public int NbInterfacesImplemented => InterfacesImplementedList.Count;
    public int NbTypesUsed => TypesUsedList.Count;
    public int NbTypesUsingMe => TypesUsingMeList.Count;
    public int NbChildren => DerivedTypesList.Count;
    public int DepthOfInheritance { get; set; }

    public int NbLinesOfCode { get; set; }
    public int NbLinesOfComment { get; set; }
    public double PercentageComment => NbLinesOfCode + NbLinesOfComment == 0 ? 0.0 : Math.Round(100.0 * NbLinesOfComment / (NbLinesOfCode + NbLinesOfComment), 2);
    public int NbILInstructions => MethodsList.Sum(m => m.NbILInstructions);
    public int CyclomaticComplexity { get; set; }
    public int ILCyclomaticComplexity => MethodsList.Sum(m => m.ILCyclomaticComplexity);
    public double LCOM { get; set; }
    public double LCOMHS { get; set; }
    public double Rank { get; set; }
    public int? Level { get; set; }
    public int SizeOfInst { get; set; }

    public bool IsClass { get; set; }
    public bool IsInterface { get; set; }
    public bool IsStructure { get; set; }
    public bool IsEnumeration { get; set; }
    public bool IsDelegate { get; set; }
    public bool IsRecord { get; set; }
    public bool IsAbstract { get; set; }
    public bool IsSealed { get; set; }
    public bool IsGeneric { get; set; }
    public bool IsNested => OuterType is not null || !string.IsNullOrEmpty(OuterTypeFullName);
    public bool IsImmutable { get; set; }
    public bool IsExceptionClass { get; set; }
    public bool IsAttributeClass { get; set; }
    public bool HasFinalizer { get; set; }
    public bool ContainsMethodDependencyCycle { get; set; }
    public bool IsUsingBoxing => MethodsList.Any(m => m.IsUsingBoxing);
    public bool IsUsingUnboxing => MethodsList.Any(m => m.IsUsingUnboxing);
    public bool IsUsingPointers => MethodsList.Any(m => m.IsUsingPointers);
    public bool IsUsingPinning => MethodsList.Any(m => m.IsUsingPinning);

    public bool CoverageDataAvailable => MethodsList.Any(m => m.CoverageDataAvailable);
    public int NbLinesOfCodeCovered => MethodsList.Sum(m => m.NbLinesOfCodeCovered);
    public int NbLinesOfCodeNotCovered => MethodsList.Sum(m => m.NbLinesOfCodeNotCovered);
    public double PercentageCoverage => NbLinesOfCodeCovered + NbLinesOfCodeNotCovered == 0 ? 0.0 : Math.Round(100.0 * NbLinesOfCodeCovered / (NbLinesOfCodeCovered + NbLinesOfCodeNotCovered), 2);

    public bool HasAttribute(string attributeFullNameOrShortName)
        => AttributesList.Any(a => a.Equals(attributeFullNameOrShortName, StringComparison.Ordinal)
            || a.EndsWith("." + attributeFullNameOrShortName, StringComparison.Ordinal)
            || a.Equals(attributeFullNameOrShortName + "Attribute", StringComparison.Ordinal)
            || a.EndsWith("." + attributeFullNameOrShortName + "Attribute", StringComparison.Ordinal));

    public bool DeriveFrom(IType baseType)
        => BaseClassesList.Contains(baseType) || (BaseTypeFullName is not null && BaseTypeFullName == baseType.FullName);

    public bool DeriveFrom(string baseTypeFullName)
        => BaseClassesList.Any(b => b.FullName == baseTypeFullName || b.Name == baseTypeFullName)
           || string.Equals(BaseTypeFullName, baseTypeFullName, StringComparison.Ordinal);

    public bool Implement(IType interfaceType)
        => InterfacesImplementedList.Contains(interfaceType) || RawInterfaceFullNames.Contains(interfaceType.FullName);

    public bool Implement(string interfaceFullName)
        => InterfacesImplementedList.Any(i => i.FullName == interfaceFullName || i.Name == interfaceFullName)
           || RawInterfaceFullNames.Any(r => r == interfaceFullName || r.EndsWith("." + interfaceFullName, StringComparison.Ordinal));

    public bool IsUsing(IType other) => TypesUsedList.Contains(other);
    public bool IsUsedBy(IType other) => TypesUsingMeList.Contains(other);
}

public sealed class MethodModel : CodeElementBase, IMethod
{
    public override bool IsMethod => true;
    public override bool IsMember => true;
    public override bool IsCodeContainer => true;

    public required TypeModel ParentTypeModel { get; init; }
    public IAssembly ParentAssembly => ParentTypeModel.ParentAssembly;
    public INamespace ParentNamespace => ParentTypeModel.ParentNamespace;
    public IType? ParentType => ParentTypeModel;

    public required string Signature { get; init; }
    public string ReturnTypeName { get; set; } = "System.Void";
    public IType? ReturnType { get; set; }
    public List<string> ParameterTypeNamesList { get; } = [];
    public IReadOnlyList<string> ParameterTypeNames => ParameterTypeNamesList;

    public Visibility Visibility { get; set; } = Visibility.Private;
    public bool IsPublic => Visibility == Visibility.Public;
    public bool IsInternal => Visibility == Visibility.Internal;
    public bool IsProtected => Visibility == Visibility.Protected;
    public bool IsPrivate => Visibility == Visibility.Private;
    public bool IsProtectedOrInternal => Visibility == Visibility.ProtectedOrInternal;
    public bool IsProtectedAndInternal => Visibility == Visibility.ProtectedAndInternal;
    public bool IsPubliclyVisible => Visibility is Visibility.Public or Visibility.Protected or Visibility.ProtectedOrInternal
        && ParentTypeModel.IsPubliclyVisible;
    public bool IsStatic { get; set; }
    public bool IsObsolete { get; set; }
    public Visibility OptimalVisibility { get; set; } = Visibility.Private;
    public bool CouldBeInternal { get; set; }
    public bool CouldBePrivate { get; set; }

    public List<string> AttributesList { get; } = [];
    public IReadOnlyList<string> Attributes => AttributesList;
    public List<SuppressMessageInfo> SuppressMessagesList { get; } = [];
    public IReadOnlyList<SuppressMessageInfo> SuppressMessages => SuppressMessagesList;

    public int NbParameters => ParameterTypeNamesList.Count;
    public int NbVariables { get; set; }
    public int NbOverloads { get; set; } = 1;

    public List<IMethod> MethodsCalledList { get; } = [];
    public List<IMethod> MethodsCallingMeList { get; } = [];
    public List<string> RawCalledMethodSignatures { get; } = [];
    public List<IType> TypesUsedList { get; } = [];
    public List<string> RawTypeDependencies { get; } = [];
    public List<IField> FieldsUsedList { get; } = [];
    public List<IField> FieldsAssignedList { get; } = [];
    public List<IField> FieldsReadButNotAssignedList { get; } = [];
    public List<string> RawFieldsRead { get; } = [];
    public List<string> RawFieldsAssigned { get; } = [];
    public List<string> RawInstantiatedTypes { get; } = [];

    public IReadOnlyList<IMethod> MethodsCalled => MethodsCalledList;
    public IReadOnlyList<IMethod> MethodsCallingMe => MethodsCallingMeList;
    public IReadOnlyList<IType> TypesUsed => TypesUsedList;
    public IReadOnlyList<IField> FieldsUsed => FieldsUsedList;
    public IReadOnlyList<IField> FieldsAssigned => FieldsAssignedList;
    public IReadOnlyList<IField> FieldsReadButNotAssigned => FieldsReadButNotAssignedList;

    public int NbMethodsCalled => MethodsCalledList.Count;
    public int NbMethodsCallingMe => MethodsCallingMeList.Count;

    public bool IsConstructor { get; set; }
    public bool IsClassConstructor { get; set; }
    public bool IsFinalizer { get; set; }
    public bool IsVirtual { get; set; }
    public bool IsAbstract { get; set; }
    public bool IsFinal { get; set; }
    public bool IsNewSlot { get; set; }
    public bool IsAsync { get; set; }
    public bool IsExtensionMethod { get; set; }
    public bool IsPropertyGetter { get; set; }
    public bool IsPropertySetter { get; set; }
    public bool IsPropertyInit { get; set; }
    public bool IsEventAdder { get; set; }
    public bool IsEventRemover { get; set; }
    public bool IsOperator { get; set; }
    public bool IsPInvokeImpl { get; set; }
    public bool IsExplicitInterfaceImpl { get; set; }
    public bool IsEntryPoint { get; set; }
    public bool IsGeneric { get; set; }
    public bool AccessThis { get; set; }

    public bool ChangesObjectState => FieldsAssignedList.Any(f => !f.IsStatic);
    public bool ChangesTypeState => FieldsAssignedList.Any(f => f.IsStatic);
    public bool ReadsMutableObjectState => FieldsUsedList.Any(f => !f.IsStatic && !f.IsImmutable);
    public bool ReadsImmutableObjectState => FieldsUsedList.Any(f => !f.IsStatic && f.IsImmutable);

    public int NbLinesOfCode { get; set; }
    public int NbLinesOfComment { get; set; }
    public double PercentageComment => NbLinesOfCode + NbLinesOfComment == 0 ? 0.0 : Math.Round(100.0 * NbLinesOfComment / (NbLinesOfCode + NbLinesOfComment), 2);
    public int NbILInstructions { get; set; }
    public int CyclomaticComplexity { get; set; } = 1;
    public int ILCyclomaticComplexity { get; set; } = 1;
    public int ILNestingDepth { get; set; }
    public int SourceNestingDepth { get; set; }
    public double Rank { get; set; }

    public bool CoverageDataAvailable { get; set; }
    public int NbLinesOfCodeCovered { get; set; }
    public int NbLinesOfCodeNotCovered { get; set; }
    public double PercentageCoverage => !CoverageDataAvailable || NbLinesOfCodeCovered + NbLinesOfCodeNotCovered == 0
        ? 0.0
        : Math.Round(100.0 * NbLinesOfCodeCovered / (NbLinesOfCodeCovered + NbLinesOfCodeNotCovered), 2);
    public double PercentageBranchCoverage { get; set; }

    public bool IsUsingBoxing { get; set; }
    public bool IsUsingUnboxing { get; set; }
    public bool IsUsingPointers { get; set; }
    public bool IsUsingPinning { get; set; }

    public string? StateMachineTypeFullName { get; set; }

    public bool HasAttribute(string attributeFullNameOrShortName)
        => AttributesList.Any(a => a.Equals(attributeFullNameOrShortName, StringComparison.Ordinal)
            || a.EndsWith("." + attributeFullNameOrShortName, StringComparison.Ordinal)
            || a.Equals(attributeFullNameOrShortName + "Attribute", StringComparison.Ordinal)
            || a.EndsWith("." + attributeFullNameOrShortName + "Attribute", StringComparison.Ordinal));

    public bool IsUsing(IMethod other) => MethodsCalledList.Contains(other);
    public bool IsUsedBy(IMethod other) => MethodsCallingMeList.Contains(other);
    public bool IsUsingType(IType type) => TypesUsedList.Contains(type);
    public bool AssignField(IField field) => FieldsAssignedList.Contains(field);
    public bool CreateA(IType type) => RawInstantiatedTypes.Contains(type.FullName) || RawInstantiatedTypes.Contains(type.Name);
}

public sealed class FieldModel : CodeElementBase, IField
{
    public override bool IsField => true;
    public override bool IsMember => true;

    public required TypeModel ParentTypeModel { get; init; }
    public IAssembly ParentAssembly => ParentTypeModel.ParentAssembly;
    public INamespace ParentNamespace => ParentTypeModel.ParentNamespace;
    public IType? ParentType => ParentTypeModel;

    public string FieldTypeName { get; set; } = "System.Object";
    public IType? FieldType { get; set; }

    public Visibility Visibility { get; set; } = Visibility.Private;
    public bool IsPublic => Visibility == Visibility.Public;
    public bool IsInternal => Visibility == Visibility.Internal;
    public bool IsProtected => Visibility == Visibility.Protected;
    public bool IsPrivate => Visibility == Visibility.Private;
    public bool IsProtectedOrInternal => Visibility == Visibility.ProtectedOrInternal;
    public bool IsProtectedAndInternal => Visibility == Visibility.ProtectedAndInternal;
    public bool IsPubliclyVisible => Visibility is Visibility.Public or Visibility.Protected or Visibility.ProtectedOrInternal
        && ParentTypeModel.IsPubliclyVisible;
    public bool IsStatic { get; set; }
    public bool IsObsolete { get; set; }
    public Visibility OptimalVisibility { get; set; } = Visibility.Private;
    public bool CouldBeInternal { get; set; }
    public bool CouldBePrivate { get; set; }

    public List<string> AttributesList { get; } = [];
    public IReadOnlyList<string> Attributes => AttributesList;
    public List<SuppressMessageInfo> SuppressMessagesList { get; } = [];
    public IReadOnlyList<SuppressMessageInfo> SuppressMessages => SuppressMessagesList;

    public bool IsInitOnly { get; set; }
    public bool IsLiteral { get; set; }
    public bool IsEnumValue { get; set; }
    public bool IsEventDelegateObject { get; set; }
    public bool IsImmutable => IsInitOnly || IsLiteral || IsEnumValue;
    public int SizeOfInst { get; set; }

    public List<IMethod> MethodsUsingMeList { get; } = [];
    public List<IMethod> MethodsAssigningMeList { get; } = [];
    public List<IMethod> MethodsReadingMeButNotAssigningMeList { get; } = [];
    public IReadOnlyList<IMethod> MethodsUsingMe => MethodsUsingMeList;
    public IReadOnlyList<IMethod> MethodsAssigningMe => MethodsAssigningMeList;
    public IReadOnlyList<IMethod> MethodsReadingMeButNotAssigningMe => MethodsReadingMeButNotAssigningMeList;
    public int NbMethodsUsingMe => MethodsUsingMeList.Count;

    public bool HasAttribute(string attributeFullNameOrShortName)
        => AttributesList.Any(a => a.Equals(attributeFullNameOrShortName, StringComparison.Ordinal)
            || a.EndsWith("." + attributeFullNameOrShortName, StringComparison.Ordinal)
            || a.Equals(attributeFullNameOrShortName + "Attribute", StringComparison.Ordinal)
            || a.EndsWith("." + attributeFullNameOrShortName + "Attribute", StringComparison.Ordinal));
}

public sealed class CodeBaseViewModel : ICodeBaseView
{
    public IReadOnlyList<IAssembly> Assemblies { get; init; } = [];
    public IReadOnlyList<INamespace> Namespaces { get; init; } = [];
    public IReadOnlyList<IType> Types { get; init; } = [];
    public IReadOnlyList<IMethod> Methods { get; init; } = [];
    public IReadOnlyList<IField> Fields { get; init; } = [];
}

public sealed class CodeBaseModel : ICodeBase
{
    public string TargetPath { get; set; } = string.Empty;
    public DateTimeOffset AnalyzedAt { get; set; } = DateTimeOffset.UtcNow;
    public string SdkVersion { get; set; } = string.Empty;

    public List<AssemblyModel> AssembliesList { get; } = [];
    public List<string> SourceFilesList { get; } = [];
    public List<AnalysisLogEntry> AnalysisLogsList { get; } = [];

    public List<IAssembly> BuildOrderList { get; } = [];
    public List<IReadOnlyList<IAssembly>> AssemblyCyclesList { get; } = [];
    public List<IReadOnlyList<INamespace>> NamespaceCyclesList { get; } = [];
    public List<IReadOnlyList<IType>> TypeCyclesList { get; } = [];

    public ICodeBaseView Application { get; private set; } = new CodeBaseViewModel();
    public ICodeBaseView ThirdParty { get; private set; } = new CodeBaseViewModel();
    public ICodeBaseView JustMyCode { get; private set; } = new CodeBaseViewModel();

    public IReadOnlyList<IAssembly> Assemblies => AssembliesList;
    public IReadOnlyList<INamespace> Namespaces => AssembliesList.SelectMany(a => a.NamespacesList).ToList();
    public IReadOnlyList<IType> Types => AssembliesList.SelectMany(a => a.ChildTypes).ToList();
    public IReadOnlyList<IMethod> Methods => AssembliesList.SelectMany(a => a.ChildMethods).ToList();
    public IReadOnlyList<IField> Fields => AssembliesList.SelectMany(a => a.ChildFields).ToList();
    public IReadOnlyList<string> SourceFiles => SourceFilesList;
    public IReadOnlyList<AnalysisLogEntry> AnalysisLogs => AnalysisLogsList;
    public IReadOnlyList<IAssembly> BuildOrder => BuildOrderList;
    public IReadOnlyList<IReadOnlyList<IAssembly>> AssemblyCycles => AssemblyCyclesList;
    public IReadOnlyList<IReadOnlyList<INamespace>> NamespaceCycles => NamespaceCyclesList;
    public IReadOnlyList<IReadOnlyList<IType>> TypeCycles => TypeCyclesList;
    public bool CoverageDataAvailable => AssembliesList.Any(a => !a.IsThirdParty && a.CoverageDataAvailable);

    public void RebuildViews()
    {
        var appAssemblies = AssembliesList.Where(a => !a.IsThirdParty).Cast<IAssembly>().ToList();
        var appNamespaces = appAssemblies.SelectMany(a => a.ChildNamespaces).ToList();
        var appTypes = appAssemblies.SelectMany(a => a.ChildTypes).ToList();
        var appMethods = appAssemblies.SelectMany(a => a.ChildMethods).ToList();
        var appFields = appAssemblies.SelectMany(a => a.ChildFields).ToList();

        Application = new CodeBaseViewModel
        {
            Assemblies = appAssemblies,
            Namespaces = appNamespaces,
            Types = appTypes,
            Methods = appMethods,
            Fields = appFields
        };

        var thirdAssemblies = AssembliesList.Where(a => a.IsThirdParty).Cast<IAssembly>().ToList();
        ThirdParty = new CodeBaseViewModel
        {
            Assemblies = thirdAssemblies,
            Namespaces = thirdAssemblies.SelectMany(a => a.ChildNamespaces).ToList(),
            Types = thirdAssemblies.SelectMany(a => a.ChildTypes).ToList(),
            Methods = thirdAssemblies.SelectMany(a => a.ChildMethods).ToList(),
            Fields = thirdAssemblies.SelectMany(a => a.ChildFields).ToList()
        };

        var myTypes = appTypes.Where(t => !t.IsGeneratedByCompiler).ToList();
        var myMethods = appMethods.Where(m => !m.IsGeneratedByCompiler && !m.ParentType!.IsGeneratedByCompiler).ToList();
        var myFields = appFields.Where(f => !f.IsGeneratedByCompiler && !f.ParentType!.IsGeneratedByCompiler).ToList();
        var myNamespaces = appNamespaces.Where(n => n.ChildTypes.Any(t => !t.IsGeneratedByCompiler)).ToList();

        JustMyCode = new CodeBaseViewModel
        {
            Assemblies = appAssemblies,
            Namespaces = myNamespaces,
            Types = myTypes,
            Methods = myMethods,
            Fields = myFields
        };

        foreach (var asm in AssembliesList)
        {
            asm.ParentCodeBase = this;
            foreach (var ns in asm.NamespacesList)
            {
                ns.ParentCodeBase = this;
                foreach (var t in ns.TypesList)
                {
                    t.ParentCodeBase = this;
                    foreach (var m in t.MethodsList) m.ParentCodeBase = this;
                    foreach (var f in t.FieldsList) f.ParentCodeBase = this;
                }
            }
        }
    }
}
