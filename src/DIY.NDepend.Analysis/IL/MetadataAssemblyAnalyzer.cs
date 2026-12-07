using System.Collections.Immutable;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using DIY.NDepend.Core.CodeModel;

namespace DIY.NDepend.Analysis.IL;

public sealed class MetadataAssemblyAnalyzer
{
    private readonly SignatureTypeNameProvider _typeProvider = new();
    private readonly AttributeTypeProvider _attrTypeProvider = new();

    public AssemblyModel AnalyzeAssembly(
        string assemblyFilePath,
        bool isThirdParty = false,
        string? projectFilePath = null,
        string? targetFrameworkOverride = null,
        List<AnalysisLogEntry>? logs = null)
    {
        var fullPath = Path.GetFullPath(assemblyFilePath);
        using var fs = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var peReader = new PEReader(fs);

        if (!peReader.HasMetadata)
        {
            throw new InvalidOperationException($"Assembly '{fullPath}' does not contain .NET metadata.");
        }

        var reader = peReader.GetMetadataReader();
        var asmDef = reader.GetAssemblyDefinition();
        var asmName = reader.GetString(asmDef.Name);
        var asmVersion = asmDef.Version.ToString();

        var (pdbReader, pdbProvider) = TryOpenPdb(peReader, fullPath);
        using var _ = pdbProvider;

        var assemblyModel = new AssemblyModel
        {
            Name = asmName,
            FullName = asmName,
            Version = asmVersion,
            FilePath = fullPath,
            ProjectFilePath = projectFilePath,
            IsThirdParty = isThirdParty,
            PdbFound = pdbReader is not null
        };

        // Assembly attributes (e.g. TargetFrameworkAttribute)
        var targetFramework = targetFrameworkOverride ?? string.Empty;
        foreach (var attrHandle in asmDef.GetCustomAttributes())
        {
            var (attrName, args) = DecodeAttribute(reader, attrHandle);
            if (attrName is "System.Runtime.Versioning.TargetFrameworkAttribute" or "TargetFrameworkAttribute" &&
                args.Count > 0 && !string.IsNullOrWhiteSpace(args[0]))
            {
                if (string.IsNullOrWhiteSpace(targetFramework))
                {
                    targetFramework = FormatTargetFrameworkDisplay(args[0]!);
                }
            }
        }
        assemblyModel.TargetFramework = targetFramework;

        // Referenced assemblies
        foreach (var asmRefHandle in reader.AssemblyReferences)
        {
            var asmRef = reader.GetAssemblyReference(asmRefHandle);
            var refName = reader.GetString(asmRef.Name);
            if (!string.IsNullOrWhiteSpace(refName) && !assemblyModel.RawReferencedAssemblyNames.Contains(refName))
            {
                assemblyModel.RawReferencedAssemblyNames.Add(refName);
            }
        }

        var entryPointToken = peReader.PEHeaders.CorHeader?.EntryPointTokenOrRelativeVirtualAddress ?? 0;
        var namespacesByName = new Dictionary<string, NamespaceModel>(StringComparer.Ordinal);

        NamespaceModel GetOrCreateNamespace(string nsName)
        {
            var normalized = string.IsNullOrEmpty(nsName) ? "(global)" : nsName;
            if (!namespacesByName.TryGetValue(normalized, out var ns))
            {
                ns = new NamespaceModel
                {
                    Name = normalized,
                    FullName = normalized,
                    IsThirdParty = isThirdParty,
                    ParentAssemblyModel = assemblyModel
                };
                namespacesByName[normalized] = ns;
                assemblyModel.NamespacesList.Add(ns);
            }
            return ns;
        }

        // First pass: map all TypeDefinitions -> FullName so nested types resolve accurately
        var typeDefFullNames = new Dictionary<TypeDefinitionHandle, string>();
        foreach (var tdHandle in reader.TypeDefinitions)
        {
            var td = reader.GetTypeDefinition(tdHandle);
            var name = reader.GetString(td.Name);
            if (name == "<Module>") continue;
            typeDefFullNames[tdHandle] = GetFullTypeName(reader, tdHandle);
        }

        var typesByHandle = new Dictionary<TypeDefinitionHandle, TypeModel>();

        foreach (var tdHandle in reader.TypeDefinitions)
        {
            var td = reader.GetTypeDefinition(tdHandle);
            var rawName = reader.GetString(td.Name);
            if (rawName == "<Module>") continue;

            var fullTypeName = typeDefFullNames[tdHandle];
            var nsName = GetRootNamespace(reader, tdHandle);
            var nsModel = GetOrCreateNamespace(nsName);

            var attrs = td.Attributes;
            var visibility = MapTypeVisibility(attrs);
            var isInterface = (attrs & TypeAttributes.ClassSemanticsMask) == TypeAttributes.Interface;
            var isAbstract = (attrs & TypeAttributes.Abstract) != 0;
            var isSealed = (attrs & TypeAttributes.Sealed) != 0;
            var baseFullName = td.BaseType.IsNil ? null : ResolveTypeName(reader, td.BaseType);
            var isValueType = baseFullName is "System.ValueType" or "System.Enum";
            var isEnum = baseFullName == "System.Enum";
            var isDelegate = baseFullName is "System.MulticastDelegate" or "System.Delegate";
            var isStruct = isValueType && !isEnum;
            var isClass = !isInterface && !isValueType && !isDelegate;
            var isStatic = isClass && isAbstract && isSealed;

            var typeModel = new TypeModel
            {
                Name = rawName,
                FullName = fullTypeName,
                IsThirdParty = isThirdParty,
                ParentAssemblyModel = assemblyModel,
                ParentNamespaceModel = nsModel,
                Visibility = visibility,
                BaseTypeFullName = baseFullName,
                IsInterface = isInterface,
                IsClass = isClass,
                IsStructure = isStruct,
                IsEnumeration = isEnum,
                IsDelegate = isDelegate,
                IsAbstract = isAbstract && !isStatic,
                IsSealed = isSealed && !isStatic,
                IsStatic = isStatic,
                IsGeneric = td.GetGenericParameters().Count > 0,
                IsGeneratedByCompiler = rawName.StartsWith("<", StringComparison.Ordinal) || rawName.Contains("<>", StringComparison.Ordinal)
            };

            if (td.IsNested)
            {
                var declaringHandle = td.GetDeclaringType();
                if (typeDefFullNames.TryGetValue(declaringHandle, out var outerFullName))
                {
                    typeModel.OuterTypeFullName = outerFullName;
                }
            }

            if (isStruct)
            {
                var layout = td.GetLayout();
                if (layout.Size > 0) typeModel.SizeOfInst = layout.Size;
            }

            // Interfaces implemented
            foreach (var ifaceHandle in td.GetInterfaceImplementations())
            {
                var ifaceImpl = reader.GetInterfaceImplementation(ifaceHandle);
                var ifaceName = ResolveTypeName(reader, ifaceImpl.Interface);
                if (!string.IsNullOrEmpty(ifaceName))
                {
                    typeModel.RawInterfaceFullNames.Add(ifaceName);
                    typeModel.RawTypeDependencies.Add(ifaceName);
                }
            }

            // Custom attributes on type
            foreach (var attrHandle in td.GetCustomAttributes())
            {
                var (attrName, args, namedArgs) = DecodeAttributeDetailed(reader, attrHandle);
                if (string.IsNullOrEmpty(attrName)) continue;
                typeModel.AttributesList.Add(attrName);
                typeModel.RawTypeDependencies.Add(attrName);

                if (attrName.EndsWith("CompilerGeneratedAttribute", StringComparison.Ordinal))
                    typeModel.IsGeneratedByCompiler = true;
                else if (attrName.EndsWith("ObsoleteAttribute", StringComparison.Ordinal))
                    typeModel.IsObsolete = true;
                else if (attrName.EndsWith("SuppressMessageAttribute", StringComparison.Ordinal) && args.Count >= 2)
                {
                    typeModel.SuppressMessagesList.Add(new SuppressMessageInfo(
                        args[1] ?? string.Empty,
                        args[0],
                        namedArgs.GetValueOrDefault("Scope"),
                        namedArgs.GetValueOrDefault("Target"),
                        namedArgs.GetValueOrDefault("Justification")));
                }
            }

            // Detect record via compiler-synthesized <Clone>$ method or EqualityContract
            // Detect exception & attribute classes via base name
            typeModel.IsExceptionClass = baseFullName is not null &&
                (baseFullName == "System.Exception" || baseFullName.EndsWith("Exception", StringComparison.Ordinal));
            typeModel.IsAttributeClass = baseFullName is not null &&
                (baseFullName == "System.Attribute" || baseFullName.EndsWith("Attribute", StringComparison.Ordinal));

            // Fields
            foreach (var fieldHandle in td.GetFields())
            {
                var fd = reader.GetFieldDefinition(fieldHandle);
                var fieldName = reader.GetString(fd.Name);
                var fieldTypeName = DecodeFieldSignature(reader, fd);
                var fAttrs = fd.Attributes;

                var fieldModel = new FieldModel
                {
                    Name = fieldName,
                    FullName = $"{fullTypeName}.{fieldName}",
                    IsThirdParty = isThirdParty,
                    ParentTypeModel = typeModel,
                    FieldTypeName = fieldTypeName,
                    Visibility = MapFieldVisibility(fAttrs),
                    IsStatic = (fAttrs & FieldAttributes.Static) != 0,
                    IsInitOnly = (fAttrs & FieldAttributes.InitOnly) != 0,
                    IsLiteral = (fAttrs & FieldAttributes.Literal) != 0,
                    IsEnumValue = isEnum && fieldName != "value__",
                    IsGeneratedByCompiler = typeModel.IsGeneratedByCompiler || fieldName.StartsWith("<", StringComparison.Ordinal)
                };

                foreach (var attrHandle in fd.GetCustomAttributes())
                {
                    var (attrName, _, _) = DecodeAttributeDetailed(reader, attrHandle);
                    if (string.IsNullOrEmpty(attrName)) continue;
                    fieldModel.AttributesList.Add(attrName);
                    if (attrName.EndsWith("CompilerGeneratedAttribute", StringComparison.Ordinal))
                        fieldModel.IsGeneratedByCompiler = true;
                    else if (attrName.EndsWith("ObsoleteAttribute", StringComparison.Ordinal))
                        fieldModel.IsObsolete = true;
                }

                if (!string.IsNullOrEmpty(fieldTypeName))
                {
                    typeModel.RawTypeDependencies.Add(StripGenericAndArray(fieldTypeName));
                }

                typeModel.FieldsList.Add(fieldModel);
            }

            // Check property & event accessors
            var propertyMethods = new Dictionary<MethodDefinitionHandle, (bool IsGetter, bool IsSetter, bool IsInit)>();
            foreach (var propHandle in td.GetProperties())
            {
                var prop = reader.GetPropertyDefinition(propHandle);
                var accessors = prop.GetAccessors();
                if (!accessors.Getter.IsNil) propertyMethods[accessors.Getter] = (true, false, false);
                if (!accessors.Setter.IsNil)
                {
                    var setterDef = reader.GetMethodDefinition(accessors.Setter);
                    var isInit = IsInitOnlySetter(reader, setterDef);
                    propertyMethods[accessors.Setter] = (false, true, isInit);
                }
            }

            var eventAdders = new HashSet<MethodDefinitionHandle>();
            var eventRemovers = new HashSet<MethodDefinitionHandle>();
            foreach (var evtHandle in td.GetEvents())
            {
                var evt = reader.GetEventDefinition(evtHandle);
                var accessors = evt.GetAccessors();
                if (!accessors.Adder.IsNil) eventAdders.Add(accessors.Adder);
                if (!accessors.Remover.IsNil) eventRemovers.Add(accessors.Remover);
            }

            // Methods
            foreach (var methodHandle in td.GetMethods())
            {
                var md = reader.GetMethodDefinition(methodHandle);
                var methodName = reader.GetString(md.Name);
                var mAttrs = md.Attributes;
                var sigInfo = DecodeMethodSignature(reader, md);
                var methodSig = $"{fullTypeName}.{methodName}({string.Join(",", sigInfo.Parameters)})";
                var isStaticMethod = (mAttrs & MethodAttributes.Static) != 0;
                var isCtor = methodName == ".ctor";
                var isCCtor = methodName == ".cctor";
                var isExplicitIface = (mAttrs & MethodAttributes.Private) != 0 && methodName.Contains('.', StringComparison.Ordinal) && !isCtor && !isCCtor;
                var isEntryPoint = entryPointToken != 0 && MetadataTokens.GetToken(methodHandle) == entryPointToken;

                if (methodName == "<Clone>$")
                {
                    typeModel.IsRecord = true;
                }

                var methodModel = new MethodModel
                {
                    Name = methodName,
                    FullName = $"{fullTypeName}.{methodName}",
                    Signature = methodSig,
                    IsThirdParty = isThirdParty,
                    ParentTypeModel = typeModel,
                    ReturnTypeName = StripGenericAndArray(sigInfo.ReturnType),
                    Visibility = MapMethodVisibility(mAttrs),
                    IsStatic = isStaticMethod,
                    IsConstructor = isCtor,
                    IsClassConstructor = isCCtor,
                    IsFinalizer = methodName == "Finalize" && (mAttrs & MethodAttributes.Family) != 0 && sigInfo.Parameters.Count == 0,
                    IsVirtual = (mAttrs & MethodAttributes.Virtual) != 0,
                    IsAbstract = (mAttrs & MethodAttributes.Abstract) != 0,
                    IsFinal = (mAttrs & MethodAttributes.Final) != 0,
                    IsNewSlot = (mAttrs & MethodAttributes.NewSlot) != 0,
                    IsPInvokeImpl = (mAttrs & MethodAttributes.PinvokeImpl) != 0,
                    IsOperator = (mAttrs & MethodAttributes.SpecialName) != 0 && methodName.StartsWith("op_", StringComparison.Ordinal),
                    IsExplicitInterfaceImpl = isExplicitIface,
                    IsEntryPoint = isEntryPoint,
                    IsGeneric = md.GetGenericParameters().Count > 0,
                    IsGeneratedByCompiler = typeModel.IsGeneratedByCompiler ||
                                            methodName.StartsWith("<", StringComparison.Ordinal) ||
                                            methodName == "<Clone>$"
                };

                methodModel.ParameterTypeNamesList.AddRange(sigInfo.Parameters);
                if (methodModel.IsFinalizer) typeModel.HasFinalizer = true;

                if (propertyMethods.TryGetValue(methodHandle, out var propKind))
                {
                    methodModel.IsPropertyGetter = propKind.IsGetter;
                    methodModel.IsPropertySetter = propKind.IsSetter;
                    methodModel.IsPropertyInit = propKind.IsInit;
                }
                if (eventAdders.Contains(methodHandle)) methodModel.IsEventAdder = true;
                if (eventRemovers.Contains(methodHandle)) methodModel.IsEventRemover = true;

                // Type dependencies from signature
                if (!string.IsNullOrEmpty(sigInfo.ReturnType) && sigInfo.ReturnType != "System.Void")
                    methodModel.RawTypeDependencies.Add(StripGenericAndArray(sigInfo.ReturnType));
                foreach (var pType in sigInfo.Parameters)
                    methodModel.RawTypeDependencies.Add(StripGenericAndArray(pType));

                // Custom attributes on method
                foreach (var attrHandle in md.GetCustomAttributes())
                {
                    var (attrName, args, namedArgs) = DecodeAttributeDetailed(reader, attrHandle);
                    if (string.IsNullOrEmpty(attrName)) continue;
                    methodModel.AttributesList.Add(attrName);
                    methodModel.RawTypeDependencies.Add(attrName);

                    if (attrName.EndsWith("CompilerGeneratedAttribute", StringComparison.Ordinal))
                        methodModel.IsGeneratedByCompiler = true;
                    else if (attrName.EndsWith("ObsoleteAttribute", StringComparison.Ordinal))
                        methodModel.IsObsolete = true;
                    else if (attrName.EndsWith("ExtensionAttribute", StringComparison.Ordinal))
                        methodModel.IsExtensionMethod = true;
                    else if (attrName.EndsWith("AsyncStateMachineAttribute", StringComparison.Ordinal))
                    {
                        methodModel.IsAsync = true;
                        if (args.Count > 0 && !string.IsNullOrEmpty(args[0]))
                        {
                            methodModel.StateMachineTypeFullName = args[0];
                        }
                    }
                    else if (attrName.EndsWith("IteratorStateMachineAttribute", StringComparison.Ordinal))
                    {
                        if (args.Count > 0 && !string.IsNullOrEmpty(args[0]))
                        {
                            methodModel.StateMachineTypeFullName = args[0];
                        }
                    }
                    else if (attrName.EndsWith("SuppressMessageAttribute", StringComparison.Ordinal) && args.Count >= 2)
                    {
                        methodModel.SuppressMessagesList.Add(new SuppressMessageInfo(
                            args[1] ?? string.Empty,
                            args[0],
                            namedArgs.GetValueOrDefault("Scope"),
                            namedArgs.GetValueOrDefault("Target"),
                            namedArgs.GetValueOrDefault("Justification")));
                    }
                }

                // Decode IL body if present
                if (md.RelativeVirtualAddress != 0)
                {
                    try
                    {
                        var body = peReader.GetMethodBody(md.RelativeVirtualAddress);
                        var ilMetrics = IlMethodBodyDecoder.Decode(body, reader, !isStaticMethod);
                        methodModel.NbILInstructions = ilMetrics.NbILInstructions;
                        methodModel.ILCyclomaticComplexity = ilMetrics.ILCyclomaticComplexity;
                        methodModel.CyclomaticComplexity = ilMetrics.ILCyclomaticComplexity; // Baseline until Roslyn overrides
                        methodModel.ILNestingDepth = ilMetrics.ILNestingDepth;
                        methodModel.NbVariables = ilMetrics.NbVariables;
                        methodModel.IsUsingBoxing = ilMetrics.IsUsingBoxing;
                        methodModel.IsUsingUnboxing = ilMetrics.IsUsingUnboxing;
                        methodModel.IsUsingPointers = ilMetrics.IsUsingPointers;
                        methodModel.IsUsingPinning = ilMetrics.IsUsingPinning;
                        methodModel.AccessThis = ilMetrics.AccessThis;

                        foreach (var called in ilMetrics.CalledMethods)
                        {
                            var sig = ResolveMethodSignature(reader, called);
                            if (!string.IsNullOrEmpty(sig)) methodModel.RawCalledMethodSignatures.Add(sig);
                            var declType = ResolveMethodDeclaringType(reader, called);
                            if (!string.IsNullOrEmpty(declType)) methodModel.RawTypeDependencies.Add(StripGenericAndArray(declType));
                        }

                        foreach (var inst in ilMetrics.InstantiatedTypes)
                        {
                            var declType = ResolveMethodDeclaringType(reader, inst);
                            if (!string.IsNullOrEmpty(declType))
                            {
                                var clean = StripGenericAndArray(declType);
                                methodModel.RawInstantiatedTypes.Add(clean);
                                methodModel.RawTypeDependencies.Add(clean);
                            }
                        }

                        foreach (var fld in ilMetrics.ReadFields)
                        {
                            var fName = ResolveFieldFullName(reader, fld);
                            if (!string.IsNullOrEmpty(fName)) methodModel.RawFieldsRead.Add(fName);
                        }

                        foreach (var fld in ilMetrics.WrittenFields)
                        {
                            var fName = ResolveFieldFullName(reader, fld);
                            if (!string.IsNullOrEmpty(fName)) methodModel.RawFieldsAssigned.Add(fName);
                        }

                        foreach (var refType in ilMetrics.ReferencedTypes)
                        {
                            var tName = ResolveTypeName(reader, refType);
                            if (!string.IsNullOrEmpty(tName)) methodModel.RawTypeDependencies.Add(StripGenericAndArray(tName));
                        }
                    }
                    catch (Exception ex)
                    {
                        logs?.Add(new AnalysisLogEntry(AnalysisLogSeverity.Warning, $"Failed to decode IL for {methodSig}: {ex.Message}", nameof(MetadataAssemblyAnalyzer)));
                    }
                }

                // PDB sequence points -> SourceDecl + fallback LOC
                if (pdbReader is not null)
                {
                    PopulatePdbSequencePoints(pdbReader, methodHandle, methodModel);
                }

                typeModel.MethodsList.Add(methodModel);
            }

            // Fallback type LOC if no Roslyn source runs (e.g. standalone DLL)
            typeModel.NbLinesOfCode = Math.Max(1, typeModel.MethodsList.Sum(m => m.NbLinesOfCode));
            typeModel.CyclomaticComplexity = Math.Max(1, typeModel.MethodsList.Sum(m => m.CyclomaticComplexity));

            // Estimate struct SizeOfInst if not explicitly laid out
            if (isStruct && typeModel.SizeOfInst == 0)
            {
                typeModel.SizeOfInst = EstimateStructSize(typeModel);
            }

            nsModel.TypesList.Add(typeModel);
            typesByHandle[tdHandle] = typeModel;
        }

        // Remove empty "(global)" namespace if nothing inside
        assemblyModel.NamespacesList.RemoveAll(n => n.TypesList.Count == 0);
        return assemblyModel;
    }

    private static int EstimateStructSize(TypeModel type)
    {
        var total = 0;
        foreach (var f in type.InstanceFields)
        {
            total += f.FieldTypeName switch
            {
                "System.Boolean" or "System.Byte" or "System.SByte" => 1,
                "System.Int16" or "System.UInt16" or "System.Char" => 2,
                "System.Int32" or "System.UInt32" or "System.Single" => 4,
                "System.Int64" or "System.UInt64" or "System.Double" or "System.DateTime" or "System.TimeSpan" => 8,
                "System.Decimal" or "System.Guid" => 16,
                _ => 8
            };
        }
        return total;
    }

    private static void PopulatePdbSequencePoints(MetadataReader pdbReader, MethodDefinitionHandle methodHandle, MethodModel method)
    {
        try
        {
            var debugHandle = methodHandle.ToDebugInformationHandle();
            var debugInfo = pdbReader.GetMethodDebugInformation(debugHandle);
            string? docPath = null;
            var minLine = int.MaxValue;
            var maxLine = 0;
            var distinctLines = new HashSet<int>();

            foreach (var sp in debugInfo.GetSequencePoints())
            {
                if (sp.IsHidden) continue;
                if (docPath is null && !sp.Document.IsNil)
                {
                    var doc = pdbReader.GetDocument(sp.Document);
                    docPath = pdbReader.GetString(doc.Name);
                }
                distinctLines.Add(sp.StartLine);
                if (sp.StartLine < minLine) minLine = sp.StartLine;
                if (sp.EndLine > maxLine) maxLine = sp.EndLine;
            }

            if (docPath is not null && minLine != int.MaxValue)
            {
                method.SourceDeclsList.Add(new SourceDecl(docPath, minLine, maxLine));
                if (method.NbLinesOfCode == 0)
                {
                    method.NbLinesOfCode = Math.Max(1, distinctLines.Count);
                }
            }
        }
        catch
        {
            // Ignore malformed PDB debug info
        }
    }

    private static (MetadataReader? Reader, IDisposable? Provider) TryOpenPdb(PEReader peReader, string assemblyPath)
    {
        try
        {
            foreach (var entry in peReader.ReadDebugDirectory())
            {
                if (entry.Type == DebugDirectoryEntryType.EmbeddedPortablePdb)
                {
                    var provider = peReader.ReadEmbeddedPortablePdbDebugDirectoryData(entry);
                    return (provider.GetMetadataReader(), provider);
                }
            }

            var pdbPath = Path.ChangeExtension(assemblyPath, ".pdb");
            if (File.Exists(pdbPath))
            {
                var fs = File.OpenRead(pdbPath);
                // Portable PDB starts with "BSJB" (0x42 0x53 0x4A 0x42)
                Span<byte> magic = stackalloc byte[4];
                if (fs.Read(magic) == 4 && magic[0] == 0x42 && magic[1] == 0x53 && magic[2] == 0x4A && magic[3] == 0x42)
                {
                    fs.Position = 0;
                    var provider = MetadataReaderProvider.FromPortablePdbStream(fs, MetadataStreamOptions.Default);
                    return (provider.GetMetadataReader(), provider);
                }
                fs.Dispose();
            }
        }
        catch
        {
            // Fallback gracefully without PDB
        }
        return (null, null);
    }

    private static Visibility MapTypeVisibility(TypeAttributes attrs) => (attrs & TypeAttributes.VisibilityMask) switch
    {
        TypeAttributes.Public or TypeAttributes.NestedPublic => Visibility.Public,
        TypeAttributes.NotPublic or TypeAttributes.NestedAssembly => Visibility.Internal,
        TypeAttributes.NestedFamORAssem => Visibility.ProtectedOrInternal,
        TypeAttributes.NestedFamily => Visibility.Protected,
        TypeAttributes.NestedFamANDAssem => Visibility.ProtectedAndInternal,
        _ => Visibility.Private
    };

    private static Visibility MapMethodVisibility(MethodAttributes attrs) => (attrs & MethodAttributes.MemberAccessMask) switch
    {
        MethodAttributes.Public => Visibility.Public,
        MethodAttributes.Assembly => Visibility.Internal,
        MethodAttributes.FamORAssem => Visibility.ProtectedOrInternal,
        MethodAttributes.Family => Visibility.Protected,
        MethodAttributes.FamANDAssem => Visibility.ProtectedAndInternal,
        _ => Visibility.Private
    };

    private static Visibility MapFieldVisibility(FieldAttributes attrs) => (attrs & FieldAttributes.FieldAccessMask) switch
    {
        FieldAttributes.Public => Visibility.Public,
        FieldAttributes.Assembly => Visibility.Internal,
        FieldAttributes.FamORAssem => Visibility.ProtectedOrInternal,
        FieldAttributes.Family => Visibility.Protected,
        FieldAttributes.FamANDAssem => Visibility.ProtectedAndInternal,
        _ => Visibility.Private
    };

    private static bool IsInitOnlySetter(MetadataReader reader, MethodDefinition setterDef)
    {
        try
        {
            var blob = reader.GetBlobReader(setterDef.Signature);
            var header = blob.ReadSignatureHeader();
            if (header.IsGeneric) blob.ReadCompressedInteger();
            blob.ReadCompressedInteger(); // param count
            // Check raw signature bytes for modreq(System.Runtime.CompilerServices.IsExternalInit)
            var bytes = reader.GetBlobBytes(setterDef.Signature);
            foreach (var handle in reader.TypeReferences)
            {
                var tr = reader.GetTypeReference(handle);
                if (reader.GetString(tr.Name) == "IsExternalInit")
                {
                    // Quick check: scan method spec/modreq if IsExternalInit is referenced
                    return bytes.Length > 3 && bytes[2] == 0x1F; // ELEMENT_TYPE_CMOD_REQD
                }
            }
        }
        catch { }
        return false;
    }

    private static string GetFullTypeName(MetadataReader reader, TypeDefinitionHandle handle)
    {
        var td = reader.GetTypeDefinition(handle);
        var name = reader.GetString(td.Name);
        if (td.IsNested)
        {
            var outer = GetFullTypeName(reader, td.GetDeclaringType());
            return $"{outer}.{name}";
        }
        var ns = reader.GetString(td.Namespace);
        return string.IsNullOrEmpty(ns) ? name : $"{ns}.{name}";
    }

    private static string GetRootNamespace(MetadataReader reader, TypeDefinitionHandle handle)
    {
        var cur = handle;
        while (true)
        {
            var td = reader.GetTypeDefinition(cur);
            if (!td.IsNested)
            {
                var ns = reader.GetString(td.Namespace);
                return string.IsNullOrEmpty(ns) ? "(global)" : ns;
            }
            cur = td.GetDeclaringType();
        }
    }

    private string ResolveTypeName(MetadataReader reader, EntityHandle handle)
    {
        if (handle.IsNil) return string.Empty;
        switch (handle.Kind)
        {
            case HandleKind.TypeDefinition:
                return GetFullTypeName(reader, (TypeDefinitionHandle)handle);
            case HandleKind.TypeReference:
            {
                var tr = reader.GetTypeReference((TypeReferenceHandle)handle);
                var name = reader.GetString(tr.Name);
                if (tr.ResolutionScope.Kind == HandleKind.TypeReference)
                {
                    return $"{ResolveTypeName(reader, tr.ResolutionScope)}.{name}";
                }
                var ns = reader.GetString(tr.Namespace);
                return string.IsNullOrEmpty(ns) ? name : $"{ns}.{name}";
            }
            case HandleKind.TypeSpecification:
            {
                var ts = reader.GetTypeSpecification((TypeSpecificationHandle)handle);
                return ts.DecodeSignature(_typeProvider, null);
            }
            default:
                return string.Empty;
        }
    }

    private string DecodeFieldSignature(MetadataReader reader, FieldDefinition fd)
    {
        try
        {
            return fd.DecodeSignature(_typeProvider, null);
        }
        catch
        {
            return "System.Object";
        }
    }

    private (string ReturnType, List<string> Parameters) DecodeMethodSignature(MetadataReader reader, MethodDefinition md)
    {
        try
        {
            var sig = md.DecodeSignature(_typeProvider, null);
            return (sig.ReturnType, sig.ParameterTypes.ToList());
        }
        catch
        {
            return ("System.Void", []);
        }
    }

    private string ResolveMethodSignature(MetadataReader reader, EntityHandle handle)
    {
        try
        {
            switch (handle.Kind)
            {
                case HandleKind.MethodDefinition:
                {
                    var md = reader.GetMethodDefinition((MethodDefinitionHandle)handle);
                    var declType = GetFullTypeName(reader, md.GetDeclaringType());
                    var name = reader.GetString(md.Name);
                    var sig = md.DecodeSignature(_typeProvider, null);
                    return $"{declType}.{name}({string.Join(",", sig.ParameterTypes)})";
                }
                case HandleKind.MemberReference:
                {
                    var mr = reader.GetMemberReference((MemberReferenceHandle)handle);
                    var declType = StripGenericAndArray(ResolveTypeName(reader, mr.Parent));
                    var name = reader.GetString(mr.Name);
                    var sig = mr.DecodeMethodSignature(_typeProvider, null);
                    return $"{declType}.{name}({string.Join(",", sig.ParameterTypes)})";
                }
                case HandleKind.MethodSpecification:
                {
                    var ms = reader.GetMethodSpecification((MethodSpecificationHandle)handle);
                    return ResolveMethodSignature(reader, ms.Method);
                }
            }
        }
        catch { }
        return string.Empty;
    }

    private string ResolveMethodDeclaringType(MetadataReader reader, EntityHandle handle)
    {
        try
        {
            return handle.Kind switch
            {
                HandleKind.MethodDefinition => GetFullTypeName(reader, reader.GetMethodDefinition((MethodDefinitionHandle)handle).GetDeclaringType()),
                HandleKind.MemberReference => ResolveTypeName(reader, reader.GetMemberReference((MemberReferenceHandle)handle).Parent),
                HandleKind.MethodSpecification => ResolveMethodDeclaringType(reader, reader.GetMethodSpecification((MethodSpecificationHandle)handle).Method),
                _ => string.Empty
            };
        }
        catch
        {
            return string.Empty;
        }
    }

    private string ResolveFieldFullName(MetadataReader reader, EntityHandle handle)
    {
        try
        {
            switch (handle.Kind)
            {
                case HandleKind.FieldDefinition:
                {
                    var fd = reader.GetFieldDefinition((FieldDefinitionHandle)handle);
                    var declType = GetFullTypeName(reader, fd.GetDeclaringType());
                    return $"{declType}.{reader.GetString(fd.Name)}";
                }
                case HandleKind.MemberReference:
                {
                    var mr = reader.GetMemberReference((MemberReferenceHandle)handle);
                    var declType = StripGenericAndArray(ResolveTypeName(reader, mr.Parent));
                    return $"{declType}.{reader.GetString(mr.Name)}";
                }
            }
        }
        catch { }
        return string.Empty;
    }

    private (string Name, List<string?> FixedArgs) DecodeAttribute(MetadataReader reader, CustomAttributeHandle handle)
    {
        var (name, fixedArgs, _) = DecodeAttributeDetailed(reader, handle);
        return (name, fixedArgs);
    }

    private (string Name, List<string?> FixedArgs, Dictionary<string, string?> NamedArgs) DecodeAttributeDetailed(
        MetadataReader reader, CustomAttributeHandle handle)
    {
        var fixedArgs = new List<string?>();
        var namedArgs = new Dictionary<string, string?>(StringComparer.Ordinal);
        try
        {
            var attr = reader.GetCustomAttribute(handle);
            var attrTypeName = ResolveMethodDeclaringType(reader, attr.Constructor);
            try
            {
                var decoded = attr.DecodeValue(_attrTypeProvider);
                foreach (var fa in decoded.FixedArguments)
                {
                    fixedArgs.Add(fa.Value?.ToString());
                }
                foreach (var na in decoded.NamedArguments)
                {
                    if (!string.IsNullOrEmpty(na.Name))
                    {
                        namedArgs[na.Name] = na.Value?.ToString();
                    }
                }
            }
            catch
            {
                // Some custom attributes reference external enum/type blobs; name alone is still valuable
            }
            return (attrTypeName, fixedArgs, namedArgs);
        }
        catch
        {
            return (string.Empty, fixedArgs, namedArgs);
        }
    }

    private static string FormatTargetFrameworkDisplay(string rawAttrValue)
    {
        // ".NETCoreApp,Version=v9.0" -> "net9.0"
        if (rawAttrValue.StartsWith(".NETCoreApp,Version=v", StringComparison.OrdinalIgnoreCase))
        {
            var ver = rawAttrValue[".NETCoreApp,Version=v".Length..];
            return "net" + ver;
        }
        return rawAttrValue;
    }

    private static string StripGenericAndArray(string typeName)
    {
        var idx = typeName.IndexOf('<');
        if (idx > 0) typeName = typeName[..idx];
        idx = typeName.IndexOf('[');
        if (idx > 0) typeName = typeName[..idx];
        return typeName.TrimEnd('&', '*');
    }

    private sealed class SignatureTypeNameProvider : ISignatureTypeProvider<string, object?>
    {
        public string GetPrimitiveType(PrimitiveTypeCode typeCode) => typeCode switch
        {
            PrimitiveTypeCode.Void => "System.Void",
            PrimitiveTypeCode.Boolean => "System.Boolean",
            PrimitiveTypeCode.Char => "System.Char",
            PrimitiveTypeCode.SByte => "System.SByte",
            PrimitiveTypeCode.Byte => "System.Byte",
            PrimitiveTypeCode.Int16 => "System.Int16",
            PrimitiveTypeCode.UInt16 => "System.UInt16",
            PrimitiveTypeCode.Int32 => "System.Int32",
            PrimitiveTypeCode.UInt32 => "System.UInt32",
            PrimitiveTypeCode.Int64 => "System.Int64",
            PrimitiveTypeCode.UInt64 => "System.UInt64",
            PrimitiveTypeCode.Single => "System.Single",
            PrimitiveTypeCode.Double => "System.Double",
            PrimitiveTypeCode.String => "System.String",
            PrimitiveTypeCode.IntPtr => "System.IntPtr",
            PrimitiveTypeCode.UIntPtr => "System.UIntPtr",
            PrimitiveTypeCode.Object => "System.Object",
            PrimitiveTypeCode.TypedReference => "System.TypedReference",
            _ => typeCode.ToString()
        };

        public string GetTypeFromDefinition(MetadataReader reader, TypeDefinitionHandle handle, byte rawTypeKind)
            => GetFullTypeName(reader, handle);

        public string GetTypeFromReference(MetadataReader reader, TypeReferenceHandle handle, byte rawTypeKind)
        {
            var tr = reader.GetTypeReference(handle);
            var name = reader.GetString(tr.Name);
            if (tr.ResolutionScope.Kind == HandleKind.TypeReference)
                return $"{GetTypeFromReference(reader, (TypeReferenceHandle)tr.ResolutionScope, 0)}.{name}";
            var ns = reader.GetString(tr.Namespace);
            return string.IsNullOrEmpty(ns) ? name : $"{ns}.{name}";
        }

        public string GetTypeFromSpecification(MetadataReader reader, object? genericContext, TypeSpecificationHandle handle, byte rawTypeKind)
            => reader.GetTypeSpecification(handle).DecodeSignature(this, genericContext);

        public string GetSZArrayType(string elementType) => elementType + "[]";
        public string GetArrayType(string elementType, ArrayShape shape) => elementType + "[" + new string(',', Math.Max(0, shape.Rank - 1)) + "]";
        public string GetByReferenceType(string elementType) => elementType + "&";
        public string GetPointerType(string elementType) => elementType + "*";
        public string GetPinnedType(string elementType) => elementType;
        public string GetGenericInstantiation(string genericType, ImmutableArray<string> typeArguments)
            => $"{genericType}<{string.Join(",", typeArguments)}>";
        public string GetGenericMethodParameter(object? genericContext, int index) => $"!!{index}";
        public string GetGenericTypeParameter(object? genericContext, int index) => $"!{index}";
        public string GetModifiedType(string modifier, string unmodifiedType, bool isRequired) => unmodifiedType;
        public string GetFunctionPointerType(MethodSignature<string> signature) => "fnptr";
    }

    private sealed class AttributeTypeProvider : ICustomAttributeTypeProvider<string>
    {
        public string GetPrimitiveType(PrimitiveTypeCode typeCode) => typeCode.ToString();
        public string GetSystemType() => "System.Type";
        public string GetSZArrayType(string elementType) => elementType + "[]";
        public string GetTypeFromDefinition(MetadataReader reader, TypeDefinitionHandle handle, byte rawTypeKind)
            => GetFullTypeName(reader, handle);
        public string GetTypeFromReference(MetadataReader reader, TypeReferenceHandle handle, byte rawTypeKind)
        {
            var tr = reader.GetTypeReference(handle);
            var ns = reader.GetString(tr.Namespace);
            var name = reader.GetString(tr.Name);
            return string.IsNullOrEmpty(ns) ? name : $"{ns}.{name}";
        }
        public string GetTypeFromSerializedName(string name)
        {
            var comma = name.IndexOf(',');
            return (comma > 0 ? name[..comma] : name).Replace('+', '.');
        }
        public PrimitiveTypeCode GetUnderlyingEnumType(string type) => PrimitiveTypeCode.Int32;
        public bool IsSystemType(string type) => type == "System.Type";
    }
}
