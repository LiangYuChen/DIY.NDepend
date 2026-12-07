namespace DIY.NDepend.Core.CodeModel;

public interface ICodeElement
{
    string Name { get; }
    string SimpleName { get; }
    string FullName { get; }
    bool IsThirdParty { get; }
    bool IsAssembly { get; }
    bool IsNamespace { get; }
    bool IsType { get; }
    bool IsMethod { get; }
    bool IsField { get; }
    bool IsMember { get; }
    bool IsCodeContainer { get; }
    bool IsGeneratedByCompiler { get; }
    bool SourceFileDeclAvailable { get; }
    IReadOnlyList<ISourceDecl> SourceDecls { get; }
    ICodeBase? ParentCodeBase { get; }

    IAssembly? AsAssembly { get; }
    INamespace? AsNamespace { get; }
    IType? AsType { get; }
    IMethod? AsMethod { get; }
    IField? AsField { get; }
}

public interface ICodeContainer : ICodeElement
{
    int NbLinesOfCode { get; }
    int NbLinesOfComment { get; }
    double PercentageComment { get; }
    int NbILInstructions { get; }
    bool CoverageDataAvailable { get; }
    int NbLinesOfCodeCovered { get; }
    int NbLinesOfCodeNotCovered { get; }
    double PercentageCoverage { get; }
}

public interface IAssembly : ICodeContainer
{
    string Version { get; }
    string TargetFramework { get; }
    string FilePath { get; }
    string? ProjectFilePath { get; }
    bool PdbFound { get; }
    IReadOnlyList<INamespace> ChildNamespaces { get; }
    IReadOnlyList<IType> ChildTypes { get; }
    IReadOnlyList<IMethod> ChildMethods { get; }
    IReadOnlyList<IField> ChildFields { get; }
    IReadOnlyList<IAssembly> AssembliesUsed { get; }
    IReadOnlyList<IAssembly> AssembliesUsingMe { get; }
    int NbNamespaces { get; }
    int NbTypes { get; }
    int NbMethods { get; }
    int NbFields { get; }
    int NbTypesUsed { get; }
    int NbTypesUsingMe { get; }
    int AfferentCoupling { get; }
    int EfferentCoupling { get; }
    double Abstractness { get; }
    double Instability { get; }
    double DistFromMainSeq { get; }
    double NormDistFromMainSeq { get; }
    double RelationalCohesion { get; }
    int? Level { get; }
    bool ContainsNamespaceDependencyCycle { get; }
    bool IsUsing(IAssembly other);
    bool IsUsedBy(IAssembly other);
}

public interface INamespace : ICodeContainer
{
    IAssembly ParentAssembly { get; }
    IReadOnlyList<IType> ChildTypes { get; }
    IReadOnlyList<IMethod> ChildMethods { get; }
    IReadOnlyList<IField> ChildFields { get; }
    IReadOnlyList<INamespace> NamespacesUsed { get; }
    IReadOnlyList<INamespace> NamespacesUsingMe { get; }
    int NbTypes { get; }
    int NbMethods { get; }
    int NbFields { get; }
    int NbNamespacesUsed { get; }
    int NbNamespacesUsingMe { get; }
    int? Level { get; }
    bool IsPublic { get; }
    bool IsInternal { get; }
    bool CouldBeInternal { get; }
    bool ContainsTypeDependencyCycle { get; }
    bool IsUsing(INamespace other);
    bool IsUsedBy(INamespace other);
}

public interface IMember : ICodeElement
{
    Visibility Visibility { get; }
    bool IsPublic { get; }
    bool IsInternal { get; }
    bool IsProtected { get; }
    bool IsPrivate { get; }
    bool IsProtectedOrInternal { get; }
    bool IsProtectedAndInternal { get; }
    bool IsPubliclyVisible { get; }
    bool IsStatic { get; }
    bool IsObsolete { get; }
    Visibility OptimalVisibility { get; }
    bool CouldBeInternal { get; }
    bool CouldBePrivate { get; }
    IAssembly ParentAssembly { get; }
    INamespace ParentNamespace { get; }
    IType? ParentType { get; }
    IReadOnlyList<string> Attributes { get; }
    IReadOnlyList<SuppressMessageInfo> SuppressMessages { get; }
    bool HasAttribute(string attributeFullNameOrShortName);
}

public interface IType : IMember, ICodeContainer
{
    IType? BaseClass { get; }
    IReadOnlyList<IType> BaseClasses { get; }
    IReadOnlyList<IType> InterfacesImplemented { get; }
    IReadOnlyList<IType> DerivedTypes { get; }
    IReadOnlyList<IType> DirectDerivedTypes { get; }
    IReadOnlyList<IType> NestedTypes { get; }
    IType? OuterType { get; }
    IReadOnlyList<IMethod> Methods { get; }
    IReadOnlyList<IMethod> Constructors { get; }
    IReadOnlyList<IMethod> MethodsAndConstructors { get; }
    IReadOnlyList<IMethod> InstanceMethods { get; }
    IReadOnlyList<IMethod> StaticMethods { get; }
    IReadOnlyList<IField> Fields { get; }
    IReadOnlyList<IField> InstanceFields { get; }
    IReadOnlyList<IField> StaticFields { get; }
    IReadOnlyList<IType> TypesUsed { get; }
    IReadOnlyList<IType> TypesUsingMe { get; }
    int NbMethods { get; }
    int NbFields { get; }
    int NbInterfacesImplemented { get; }
    int NbTypesUsed { get; }
    int NbTypesUsingMe { get; }
    int NbChildren { get; }
    int DepthOfInheritance { get; }
    int CyclomaticComplexity { get; }
    int ILCyclomaticComplexity { get; }
    double LCOM { get; }
    double LCOMHS { get; }
    double Rank { get; }
    int? Level { get; }
    int SizeOfInst { get; }
    bool IsClass { get; }
    bool IsInterface { get; }
    bool IsStructure { get; }
    bool IsEnumeration { get; }
    bool IsDelegate { get; }
    bool IsRecord { get; }
    bool IsAbstract { get; }
    bool IsSealed { get; }
    bool IsGeneric { get; }
    bool IsNested { get; }
    bool IsImmutable { get; }
    bool IsExceptionClass { get; }
    bool IsAttributeClass { get; }
    bool HasFinalizer { get; }
    bool ContainsMethodDependencyCycle { get; }
    bool IsUsingBoxing { get; }
    bool IsUsingUnboxing { get; }
    bool IsUsingPointers { get; }
    bool IsUsingPinning { get; }

    bool DeriveFrom(IType baseType);
    bool DeriveFrom(string baseTypeFullName);
    bool Implement(IType interfaceType);
    bool Implement(string interfaceFullName);
    bool IsUsing(IType other);
    bool IsUsedBy(IType other);
}

public interface IMethod : IMember, ICodeContainer
{
    string Signature { get; }
    string ReturnTypeName { get; }
    IType? ReturnType { get; }
    IReadOnlyList<string> ParameterTypeNames { get; }
    int NbParameters { get; }
    int NbVariables { get; }
    int NbOverloads { get; }
    IReadOnlyList<IMethod> MethodsCalled { get; }
    IReadOnlyList<IMethod> MethodsCallingMe { get; }
    IReadOnlyList<IType> TypesUsed { get; }
    IReadOnlyList<IField> FieldsUsed { get; }
    IReadOnlyList<IField> FieldsAssigned { get; }
    IReadOnlyList<IField> FieldsReadButNotAssigned { get; }
    int NbMethodsCalled { get; }
    int NbMethodsCallingMe { get; }
    bool IsConstructor { get; }
    bool IsClassConstructor { get; }
    bool IsFinalizer { get; }
    bool IsVirtual { get; }
    bool IsAbstract { get; }
    bool IsFinal { get; }
    bool IsNewSlot { get; }
    bool IsAsync { get; }
    bool IsExtensionMethod { get; }
    bool IsPropertyGetter { get; }
    bool IsPropertySetter { get; }
    bool IsPropertyInit { get; }
    bool IsEventAdder { get; }
    bool IsEventRemover { get; }
    bool IsOperator { get; }
    bool IsPInvokeImpl { get; }
    bool IsExplicitInterfaceImpl { get; }
    bool IsEntryPoint { get; }
    bool IsGeneric { get; }
    bool AccessThis { get; }
    bool ChangesObjectState { get; }
    bool ChangesTypeState { get; }
    bool ReadsMutableObjectState { get; }
    bool ReadsImmutableObjectState { get; }
    int CyclomaticComplexity { get; }
    int ILCyclomaticComplexity { get; }
    int ILNestingDepth { get; }
    int SourceNestingDepth { get; }
    double Rank { get; }
    double PercentageBranchCoverage { get; }
    bool IsUsingBoxing { get; }
    bool IsUsingUnboxing { get; }
    bool IsUsingPointers { get; }
    bool IsUsingPinning { get; }

    bool IsUsing(IMethod other);
    bool IsUsedBy(IMethod other);
    bool IsUsingType(IType type);
    bool AssignField(IField field);
    bool CreateA(IType type);
}

public interface IField : IMember
{
    string FieldTypeName { get; }
    IType? FieldType { get; }
    bool IsInitOnly { get; }
    bool IsLiteral { get; }
    bool IsEnumValue { get; }
    bool IsEventDelegateObject { get; }
    bool IsImmutable { get; }
    int SizeOfInst { get; }
    IReadOnlyList<IMethod> MethodsUsingMe { get; }
    IReadOnlyList<IMethod> MethodsAssigningMe { get; }
    IReadOnlyList<IMethod> MethodsReadingMeButNotAssigningMe { get; }
    int NbMethodsUsingMe { get; }
}

public interface ICodeBaseView
{
    IReadOnlyList<IAssembly> Assemblies { get; }
    IReadOnlyList<INamespace> Namespaces { get; }
    IReadOnlyList<IType> Types { get; }
    IReadOnlyList<IMethod> Methods { get; }
    IReadOnlyList<IField> Fields { get; }
}

public interface ICodeBase
{
    string TargetPath { get; }
    DateTimeOffset AnalyzedAt { get; }
    string SdkVersion { get; }
    ICodeBaseView Application { get; }
    ICodeBaseView ThirdParty { get; }
    ICodeBaseView JustMyCode { get; }
    IReadOnlyList<IAssembly> Assemblies { get; }
    IReadOnlyList<INamespace> Namespaces { get; }
    IReadOnlyList<IType> Types { get; }
    IReadOnlyList<IMethod> Methods { get; }
    IReadOnlyList<IField> Fields { get; }
    IReadOnlyList<string> SourceFiles { get; }
    IReadOnlyList<AnalysisLogEntry> AnalysisLogs { get; }
    IReadOnlyList<IAssembly> BuildOrder { get; }
    IReadOnlyList<IReadOnlyList<IAssembly>> AssemblyCycles { get; }
    IReadOnlyList<IReadOnlyList<INamespace>> NamespaceCycles { get; }
    IReadOnlyList<IReadOnlyList<IType>> TypeCycles { get; }
    bool CoverageDataAvailable { get; }
}
