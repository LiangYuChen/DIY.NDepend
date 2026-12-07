using DIY.NDepend.Core.Issues;

namespace DIY.NDepend.CQLinq;

public static class BuiltInRulesCatalog
{
    public static IReadOnlyList<RuleDefinition> All { get; } = CreateRules();

    private static List<RuleDefinition> CreateRules()
    {
        var rawQueries = new[]
        {
            // 1. Code Quality & Complexity
            """
            // <Id>ND1001</Id>
            // <Name>Methods too complex (Cyclomatic Complexity > 15)</Name>
            // <Category>Code Quality & Complexity</Category>
            // <Description>Methods with high Cyclomatic Complexity are hard to understand, test, and maintain.</Description>
            // <HowToFix>Decompose complex conditional logic into smaller cohesive helper methods or strategy objects.</HowToFix>
            warnif count > 0
            from m in JustMyCode.Methods
            where m.CyclomaticComplexity > 15
            orderby m.CyclomaticComplexity descending
            select new {
                m,
                m.CyclomaticComplexity,
                m.NbLinesOfCode,
                Debt = (15 + (m.CyclomaticComplexity - 15) * 5).ToDebt(),
                AnnualInterest = (m.CyclomaticComplexity * 2).ToAnnualInterest(),
                Severity = m.CyclomaticComplexity > 30 ? Severity.Critical : Severity.High,
                Explanation = $"CyclomaticComplexity = {m.CyclomaticComplexity} (> 15)"
            }
            """,
            """
            // <Id>ND1002</Id>
            // <Name>Methods too big (LOC > 40)</Name>
            // <Category>Code Quality & Complexity</Category>
            // <Description>Long methods often mix multiple responsibilities and hinder readability.</Description>
            // <HowToFix>Extract logical blocks into well-named private methods or separate collaborator classes.</HowToFix>
            warnif count > 0
            from m in JustMyCode.Methods
            where m.NbLinesOfCode > 40
            orderby m.NbLinesOfCode descending
            select new {
                m,
                m.NbLinesOfCode,
                m.CyclomaticComplexity,
                Debt = (10 + (m.NbLinesOfCode - 40) * 1.5).ToDebt(),
                AnnualInterest = (m.NbLinesOfCode / 2.0).ToAnnualInterest(),
                Severity = m.NbLinesOfCode > 100 ? Severity.High : Severity.Medium,
                Explanation = $"NbLinesOfCode = {m.NbLinesOfCode} (> 40)"
            }
            """,
            """
            // <Id>ND1003</Id>
            // <Name>Methods with too many parameters (> 6)</Name>
            // <Category>Code Quality & Complexity</Category>
            // <Description>Methods taking more than 6 parameters are error-prone at call sites.</Description>
            // <HowToFix>Group related parameters into a dedicated parameter object or record.</HowToFix>
            warnif count > 0
            from m in JustMyCode.Methods
            where m.NbParameters > 6 && !m.IsConstructor
            orderby m.NbParameters descending
            select new {
                m,
                m.NbParameters,
                Debt = (15 + (m.NbParameters - 6) * 5).ToDebt(),
                AnnualInterest = (m.NbParameters * 2).ToAnnualInterest(),
                Severity = Severity.Medium,
                Explanation = $"NbParameters = {m.NbParameters} (> 6)"
            }
            """,
            """
            // <Id>ND1004</Id>
            // <Name>Methods with too many local variables (> 15)</Name>
            // <Category>Code Quality & Complexity</Category>
            // <Description>Too many local variables indicate a method is tracking excessive state.</Description>
            // <HowToFix>Split the method into smaller single-purpose steps.</HowToFix>
            warnif count > 0
            from m in JustMyCode.Methods
            where m.NbVariables > 15
            orderby m.NbVariables descending
            select new {
                m,
                m.NbVariables,
                Debt = (10 + (m.NbVariables - 15) * 3).ToDebt(),
                AnnualInterest = m.NbVariables.ToAnnualInterest(),
                Severity = Severity.Medium,
                Explanation = $"NbVariables = {m.NbVariables} (> 15)"
            }
            """,
            """
            // <Id>ND1005</Id>
            // <Name>Methods with deep nesting (> 4)</Name>
            // <Category>Code Quality & Complexity</Category>
            // <Description>Deeply nested loops and conditionals dramatically increase cognitive load.</Description>
            // <HowToFix>Use early returns (guard clauses) and extract inner blocks into helper methods.</HowToFix>
            warnif count > 0
            from m in JustMyCode.Methods
            where m.SourceNestingDepth > 4
            orderby m.SourceNestingDepth descending
            select new {
                m,
                m.SourceNestingDepth,
                m.ILNestingDepth,
                Debt = (12 + (m.SourceNestingDepth - 4) * 6).ToDebt(),
                AnnualInterest = (m.SourceNestingDepth * 3).ToAnnualInterest(),
                Severity = m.SourceNestingDepth > 6 ? Severity.High : Severity.Medium,
                Explanation = $"SourceNestingDepth = {m.SourceNestingDepth} (> 4)"
            }
            """,
            """
            // <Id>ND1006</Id>
            // <Name>Types too big (LOC > 300 or Methods > 25)</Name>
            // <Category>Code Quality & Complexity</Category>
            // <Description>Large types typically violate the Single Responsibility Principle (God classes).</Description>
            // <HowToFix>Identify cohesive subsets of methods/fields and extract dedicated services or models.</HowToFix>
            warnif count > 0
            from t in JustMyCode.Types
            where t.NbLinesOfCode > 300 || t.NbMethods > 25
            orderby t.NbLinesOfCode descending
            select new {
                t,
                t.NbLinesOfCode,
                t.NbMethods,
                Debt = (30 + Math.Max(0, t.NbLinesOfCode - 300) * 0.5).ToDebt(),
                AnnualInterest = (t.NbMethods * 2).ToAnnualInterest(),
                Severity = t.NbLinesOfCode > 600 ? Severity.Critical : Severity.High,
                Explanation = $"LOC = {t.NbLinesOfCode}, Methods = {t.NbMethods}"
            }
            """,
            """
            // <Id>ND1007</Id>
            // <Name>Types with poor cohesion (LCOMHS > 0.8)</Name>
            // <Category>Code Quality & Complexity</Category>
            // <Description>High Henderson-Sellers LCOM indicates a class whose methods operate on disjoint field sets.</Description>
            // <HowToFix>Split the class along independent state responsibilities.</HowToFix>
            warnif count > 0
            from t in JustMyCode.Types
            where t.IsClass && t.LCOMHS > 0.8 && t.NbFields >= 4 && t.NbMethods >= 8
            orderby t.LCOMHS descending
            select new {
                t,
                t.LCOMHS,
                t.LCOM,
                t.NbMethods,
                t.NbFields,
                Debt = 45.ToDebt(),
                AnnualInterest = 20.ToAnnualInterest(),
                Severity = Severity.Medium,
                Explanation = $"LCOMHS = {t.LCOMHS:F2} (> 0.80) across {t.NbMethods} methods and {t.NbFields} fields"
            }
            """,
            """
            // <Id>ND1008</Id>
            // <Name>Methods with too many overloads (> 6)</Name>
            // <Category>Code Quality & Complexity</Category>
            // <Description>Excessive overloads complicate API discovery and overload resolution.</Description>
            // <HowToFix>Consolidate overloads using optional parameters or an options object.</HowToFix>
            warnif count > 0
            from t in JustMyCode.Types
            from m in t.Methods
            where m.NbOverloads > 6
            group m by new { t, m.Name, m.NbOverloads } into g
            let firstMethod = g.First()
            select new {
                firstMethod,
                g.Key.NbOverloads,
                Debt = 20.ToDebt(),
                AnnualInterest = 8.ToAnnualInterest(),
                Severity = Severity.Low,
                Explanation = $"Method '{g.Key.Name}' has {g.Key.NbOverloads} overloads (> 6)"
            }
            """,
            """
            // <Id>ND1009</Id>
            // <Name>Methods with high IL Cyclomatic Complexity (> 25)</Name>
            // <Category>Code Quality & Complexity</Category>
            // <Description>High IL branching complexity increases JIT overhead and hidden control-flow paths.</Description>
            // <HowToFix>Simplify branching expressions and state transitions.</HowToFix>
            warnif count > 0
            from m in JustMyCode.Methods
            where m.ILCyclomaticComplexity > 25 && m.CyclomaticComplexity <= 15
            orderby m.ILCyclomaticComplexity descending
            select new {
                m,
                m.ILCyclomaticComplexity,
                Debt = 20.ToDebt(),
                AnnualInterest = 8.ToAnnualInterest(),
                Severity = Severity.Medium,
                Explanation = $"ILCyclomaticComplexity = {m.ILCyclomaticComplexity} (> 25)"
            }
            """,

            // 2. Architecture & Dependencies
            """
            // <Id>ND2001</Id>
            // <Name>Avoid assembly dependency cycles</Name>
            // <Category>Architecture & Dependencies</Category>
            // <IsCritical>true</IsCritical>
            // <Description>Circular dependencies between assemblies prevent layered builds and clean modularization.</Description>
            // <HowToFix>Invert the unwanted dependency using interfaces in a lower-level abstraction assembly.</HowToFix>
            warnif count > 0
            from a in CodeBase.AssemblyCycles.SelectMany(c => c).Distinct()
            select new {
                a,
                a.EfferentCoupling,
                a.AfferentCoupling,
                Debt = 120.ToDebt(),
                AnnualInterest = 60.ToAnnualInterest(),
                Severity = Severity.Blocker,
                Explanation = $"Assembly '{a.Name}' participates in an assembly dependency cycle"
            }
            """,
            """
            // <Id>ND2002</Id>
            // <Name>Avoid namespace dependency cycles</Name>
            // <Category>Architecture & Dependencies</Category>
            // <IsCritical>true</IsCritical>
            // <Description>Namespace dependency cycles signal blurred architectural boundaries inside or across assemblies.</Description>
            // <HowToFix>Re-organize types or introduce abstractions so dependencies form a strict DAG.</HowToFix>
            warnif count > 0
            from n in CodeBase.NamespaceCycles.SelectMany(c => c).Distinct()
            select new {
                n,
                n.NbNamespacesUsed,
                n.NbNamespacesUsingMe,
                Debt = 45.ToDebt(),
                AnnualInterest = 20.ToAnnualInterest(),
                Severity = Severity.Critical,
                Explanation = $"Namespace '{n.FullName}' participates in a namespace dependency cycle"
            }
            """,
            """
            // <Id>ND2003</Id>
            // <Name>Avoid mutually dependent namespaces</Name>
            // <Category>Architecture & Dependencies</Category>
            // <Description>Two namespaces directly depending on each other create tight bidirectional coupling.</Description>
            // <HowToFix>Break the direct cycle by moving shared contracts into a dedicated Contracts/Abstractions namespace.</HowToFix>
            warnif count > 0
            from n1 in JustMyCode.Namespaces
            from n2 in n1.NamespacesUsed
            where !n2.IsThirdParty && n2.IsUsing(n1) && string.CompareOrdinal(n1.FullName, n2.FullName) < 0
            select new {
                n1,
                Other = n2.FullName,
                Debt = 30.ToDebt(),
                AnnualInterest = 15.ToAnnualInterest(),
                Severity = Severity.High,
                Explanation = $"'{n1.FullName}' and '{n2.FullName}' are mutually dependent"
            }
            """,
            """
            // <Id>ND2004</Id>
            // <Name>Avoid type dependency cycles</Name>
            // <Category>Architecture & Dependencies</Category>
            // <Description>Cyclic dependencies among types increase coupling and complicate unit testing in isolation.</Description>
            // <HowToFix>Break type cycles with interfaces, events, or domain mediators.</HowToFix>
            warnif count > 0
            from t in CodeBase.TypeCycles.SelectMany(c => c).Distinct()
            where !t.IsGeneratedByCompiler
            select new {
                t,
                t.NbTypesUsed,
                t.NbTypesUsingMe,
                Debt = 25.ToDebt(),
                AnnualInterest = 10.ToAnnualInterest(),
                Severity = Severity.Medium,
                Explanation = $"Type '{t.Name}' participates in a type dependency cycle"
            }
            """,
            """
            // <Id>ND2005</Id>
            // <Name>Types with too many outgoing dependencies (> 25)</Name>
            // <Category>Architecture & Dependencies</Category>
            // <Description>Types depending on too many other types are fragile and hard to maintain.</Description>
            // <HowToFix>Apply Facade, Mediator, or decompose the class into smaller collaborators.</HowToFix>
            warnif count > 0
            from t in JustMyCode.Types
            where t.NbTypesUsed > 25
            orderby t.NbTypesUsed descending
            select new {
                t,
                t.NbTypesUsed,
                Debt = (20 + (t.NbTypesUsed - 25) * 2).ToDebt(),
                AnnualInterest = t.NbTypesUsed.ToAnnualInterest(),
                Severity = Severity.Medium,
                Explanation = $"NbTypesUsed = {t.NbTypesUsed} (> 25)"
            }
            """,
            """
            // <Id>ND2006</Id>
            // <Name>Assemblies in Zone of Pain (A < 0.2 and I < 0.2)</Name>
            // <Category>Architecture & Dependencies</Category>
            // <Description>Assemblies that are both highly concrete and heavily depended upon are rigid and painful to change.</Description>
            // <HowToFix>Introduce interfaces or abstract base types to raise Abstractness near the Main Sequence.</HowToFix>
            warnif count > 0
            from a in Application.Assemblies
            where a.NbTypes >= 5 && a.Abstractness < 0.2 && a.Instability < 0.2 && a.NormDistFromMainSeq > 0.6
            select new {
                a,
                a.Abstractness,
                a.Instability,
                a.NormDistFromMainSeq,
                Debt = 60.ToDebt(),
                AnnualInterest = 25.ToAnnualInterest(),
                Severity = Severity.High,
                Explanation = $"Zone of Pain: A={a.Abstractness:F2}, I={a.Instability:F2}, Dn={a.NormDistFromMainSeq:F2}"
            }
            """,
            """
            // <Id>ND2007</Id>
            // <Name>Assemblies in Zone of Uselessness (A > 0.8 and I > 0.8)</Name>
            // <Category>Architecture & Dependencies</Category>
            // <Description>Assemblies that are overly abstract yet have no incoming dependents indicate dead abstractions.</Description>
            // <HowToFix>Remove unused abstractions or merge them closer to consumers.</HowToFix>
            warnif count > 0
            from a in Application.Assemblies
            where a.NbTypes >= 5 && a.Abstractness > 0.8 && a.Instability > 0.8 && a.NormDistFromMainSeq > 0.6
            select new {
                a,
                a.Abstractness,
                a.Instability,
                a.NormDistFromMainSeq,
                Debt = 30.ToDebt(),
                AnnualInterest = 10.ToAnnualInterest(),
                Severity = Severity.Medium,
                Explanation = $"Zone of Uselessness: A={a.Abstractness:F2}, I={a.Instability:F2}, Dn={a.NormDistFromMainSeq:F2}"
            }
            """,
            """
            // <Id>ND2008</Id>
            // <Name>Avoid Hub / God-coupled types (Ca > 15 and Ce > 15)</Name>
            // <Category>Architecture & Dependencies</Category>
            // <Description>Types with both high afferent and high efferent coupling act as architectural bottlenecks.</Description>
            // <HowToFix>Split into smaller focused abstractions.</HowToFix>
            warnif count > 0
            from t in JustMyCode.Types
            where t.NbTypesUsed > 15 && t.NbTypesUsingMe > 15
            select new {
                t,
                t.NbTypesUsed,
                t.NbTypesUsingMe,
                Debt = 35.ToDebt(),
                AnnualInterest = 15.ToAnnualInterest(),
                Severity = Severity.High,
                Explanation = $"High bidirectional coupling: Uses={t.NbTypesUsed}, UsedBy={t.NbTypesUsingMe}"
            }
            """,

            // 3. Object-Oriented Design
            """
            // <Id>ND3001</Id>
            // <Name>Base class should not use its derivatives</Name>
            // <Category>Object-Oriented Design</Category>
            // <Description>A base class referencing its derived classes creates an inheritance dependency cycle.</Description>
            // <HowToFix>Use virtual/abstract template methods instead of referencing concrete subclasses.</HowToFix>
            warnif count > 0
            from t in JustMyCode.Types
            where t.IsClass && t.DerivedTypes.Any(d => t.IsUsing(d))
            select new {
                t,
                Debt = 40.ToDebt(),
                AnnualInterest = 15.ToAnnualInterest(),
                Severity = Severity.High,
                Explanation = $"Base class '{t.Name}' directly references one of its derived types"
            }
            """,
            """
            // <Id>ND3002</Id>
            // <Name>Avoid empty marker interfaces</Name>
            // <Category>Object-Oriented Design</Category>
            // <Description>Empty interfaces without members are better modeled with custom attributes.</Description>
            // <HowToFix>Replace marker interfaces with a custom Attribute class unless used for generic constraints.</HowToFix>
            warnif count > 0
            from t in JustMyCode.Types
            where t.IsInterface && t.NbMethods == 0 && t.NbFields == 0 && t.InterfacesImplemented.Count == 0
            select new {
                t,
                Debt = 15.ToDebt(),
                AnnualInterest = 5.ToAnnualInterest(),
                Severity = Severity.Low,
                Explanation = $"Interface '{t.Name}' declares no members"
            }
            """,
            """
            // <Id>ND3003</Id>
            // <Name>Inheritance tree too deep (DIT > 4)</Name>
            // <Category>Object-Oriented Design</Category>
            // <Description>Deep inheritance hierarchies obscure behavior and increase fragility.</Description>
            // <HowToFix>Prefer composition over deep class inheritance.</HowToFix>
            warnif count > 0
            from t in JustMyCode.Types
            where t.IsClass && t.DepthOfInheritance > 4
            orderby t.DepthOfInheritance descending
            select new {
                t,
                t.DepthOfInheritance,
                Debt = 25.ToDebt(),
                AnnualInterest = 10.ToAnnualInterest(),
                Severity = Severity.Medium,
                Explanation = $"DepthOfInheritance = {t.DepthOfInheritance} (> 4)"
            }
            """,
            """
            // <Id>ND3004</Id>
            // <Name>Structures should be immutable</Name>
            // <Category>Object-Oriented Design</Category>
            // <Description>Mutable value types cause subtle copy-by-value bugs when passed around or stored in collections.</Description>
            // <HowToFix>Mark the struct as readonly and make all instance fields readonly.</HowToFix>
            warnif count > 0
            from t in JustMyCode.Types
            where t.IsStructure && !t.IsImmutable && t.InstanceFields.Any()
            select new {
                t,
                MutableFields = t.InstanceFields.Count(f => !f.IsImmutable),
                Debt = 20.ToDebt(),
                AnnualInterest = 10.ToAnnualInterest(),
                Severity = Severity.High,
                Explanation = $"Struct '{t.Name}' has mutable instance fields"
            }
            """,
            """
            // <Id>ND3005</Id>
            // <Name>Abstract classes should not have public constructors</Name>
            // <Category>Object-Oriented Design</Category>
            // <Description>Public constructors on abstract classes mislead readers because abstract classes cannot be instantiated directly.</Description>
            // <HowToFix>Change the constructor visibility from public to protected.</HowToFix>
            warnif count > 0
            from t in JustMyCode.Types
            where t.IsAbstract && !t.IsInterface && t.Constructors.Any(c => c.IsPublic)
            select new {
                t,
                Debt = 5.ToDebt(),
                AnnualInterest = 2.ToAnnualInterest(),
                Severity = Severity.Low,
                Explanation = $"Abstract class '{t.Name}' exposes a public constructor"
            }
            """,
            """
            // <Id>ND3006</Id>
            // <Name>Avoid public instance fields</Name>
            // <Category>Object-Oriented Design</Category>
            // <Description>Public instance fields break encapsulation and prevent validation or binary-compatible evolution.</Description>
            // <HowToFix>Replace public instance fields with properties.</HowToFix>
            warnif count > 0
            from f in JustMyCode.Fields
            where f.IsPublic && !f.IsStatic && !f.IsLiteral && !f.IsEnumValue
            select new {
                f,
                Debt = 10.ToDebt(),
                AnnualInterest = 5.ToAnnualInterest(),
                Severity = Severity.Medium,
                Explanation = $"Public instance field '{f.FullName}' breaks encapsulation"
            }
            """,
            """
            // <Id>ND3007</Id>
            // <Name>Types with finalizer should implement IDisposable</Name>
            // <Category>Object-Oriented Design</Category>
            // <Description>Types holding unmanaged resources requiring finalization should support deterministic disposal.</Description>
            // <HowToFix>Implement IDisposable and call GC.SuppressFinalize(this) in Dispose().</HowToFix>
            warnif count > 0
            from t in JustMyCode.Types
            where t.HasFinalizer && !t.Implement("System.IDisposable")
            select new {
                t,
                Debt = 30.ToDebt(),
                AnnualInterest = 15.ToAnnualInterest(),
                Severity = Severity.High,
                Explanation = $"Type '{t.Name}' defines a finalizer without implementing IDisposable"
            }
            """,
            """
            // <Id>ND3008</Id>
            // <Name>Avoid non-private mutable static fields</Name>
            // <Category>Object-Oriented Design</Category>
            // <Description>Accessible mutable static fields introduce global mutable state and thread-safety hazards.</Description>
            // <HowToFix>Make the field readonly, private, or encapsulate via dependency-injected state.</HowToFix>
            warnif count > 0
            from f in JustMyCode.Fields
            where f.IsStatic && !f.IsPrivate && !f.IsImmutable && !f.IsLiteral && !f.IsEnumValue
            select new {
                f,
                Debt = 15.ToDebt(),
                AnnualInterest = 8.ToAnnualInterest(),
                Severity = Severity.Medium,
                Explanation = $"Non-private mutable static field '{f.FullName}'"
            }
            """,

            // 4. Dead Code
            """
            // <Id>ND4001</Id>
            // <Name>Potentially dead types</Name>
            // <Category>Dead Code</Category>
            // <Description>Non-public types that are never used (or only used by other dead types) increase maintenance burden.</Description>
            // <HowToFix>Delete unused types or mark reflection-invoked types with [IsNotDeadCode].</HowToFix>
            warnif count > 0
            from kv in DeadTypes()
            select new {
                kv.Key,
                Depth = kv.Value,
                Debt = 15.ToDebt(),
                AnnualInterest = 5.ToAnnualInterest(),
                Severity = Severity.Medium,
                Explanation = kv.Value == 0 ? "Type is never used" : $"Type is only used by dead types (depth {kv.Value})"
            }
            """,
            """
            // <Id>ND4002</Id>
            // <Name>Potentially dead methods</Name>
            // <Category>Dead Code</Category>
            // <Description>Non-public methods with zero live callers clutter the codebase.</Description>
            // <HowToFix>Remove dead methods if not invoked dynamically.</HowToFix>
            warnif count > 0
            from kv in DeadMethods()
            where !kv.Key.IsPropertyGetter && !kv.Key.IsPropertySetter && !kv.Key.IsPropertyInit
            select new {
                kv.Key,
                Depth = kv.Value,
                Debt = 10.ToDebt(),
                AnnualInterest = 4.ToAnnualInterest(),
                Severity = Severity.Low,
                Explanation = kv.Value == 0 ? "Method has no callers" : $"Method is only called by dead methods (depth {kv.Value})"
            }
            """,
            """
            // <Id>ND4003</Id>
            // <Name>Potentially dead fields</Name>
            // <Category>Dead Code</Category>
            // <Description>Non-public fields that are never read or assigned consume memory and confuse readers.</Description>
            // <HowToFix>Remove unused fields.</HowToFix>
            warnif count > 0
            from f in DeadFields()
            select new {
                f,
                Debt = 5.ToDebt(),
                AnnualInterest = 2.ToAnnualInterest(),
                Severity = Severity.Low,
                Explanation = $"Field '{f.FullName}' is never used"
            }
            """,

            // 5. Visibility & Encapsulation
            """
            // <Id>ND5001</Id>
            // <Name>Types that could have internal visibility</Name>
            // <Category>Visibility & Encapsulation</Category>
            // <Description>Public types never used outside their defining assembly needlessly expand the public API surface.</Description>
            // <HowToFix>Change visibility to internal if not part of the intended public contract.</HowToFix>
            warnif count > 0
            from t in JustMyCode.Types
            where t.CouldBeInternal
            select new {
                t,
                Debt = 5.ToDebt(),
                AnnualInterest = 1.ToAnnualInterest(),
                Severity = Severity.Low,
                Explanation = $"Public type '{t.Name}' is only used inside '{t.ParentAssembly.Name}'"
            }
            """,
            """
            // <Id>ND5002</Id>
            // <Name>Methods that could be declared private</Name>
            // <Category>Visibility & Encapsulation</Category>
            // <Description>Non-private methods only called within their own declaring type weaken encapsulation.</Description>
            // <HowToFix>Restrict method visibility to private.</HowToFix>
            warnif count > 0
            from m in JustMyCode.Methods
            where m.CouldBePrivate && !m.IsPropertyGetter && !m.IsPropertySetter && !m.IsPropertyInit
            select new {
                m,
                Debt = 5.ToDebt(),
                AnnualInterest = 1.ToAnnualInterest(),
                Severity = Severity.Low,
                Explanation = $"Method '{m.Name}' has no external callers and could be private"
            }
            """,
            """
            // <Id>ND5003</Id>
            // <Name>Methods that could be declared internal</Name>
            // <Category>Visibility & Encapsulation</Category>
            // <Description>Public methods never referenced outside their assembly expose unnecessary public surface.</Description>
            // <HowToFix>Reduce visibility to internal if not part of the public API.</HowToFix>
            warnif count > 0
            from m in JustMyCode.Methods
            where m.CouldBeInternal && !m.IsPropertyGetter && !m.IsPropertySetter && !m.IsPropertyInit
            select new {
                m,
                Debt = 5.ToDebt(),
                AnnualInterest = 1.ToAnnualInterest(),
                Severity = Severity.Low,
                Explanation = $"Public method '{m.Name}' is not called outside '{m.ParentAssembly.Name}'"
            }
            """,

            // 6. Naming Conventions
            """
            // <Id>ND6001</Id>
            // <Name>Interface names must begin with 'I'</Name>
            // <Category>Naming Conventions</Category>
            // <Description>.NET Framework Design Guidelines require interfaces to begin with a capital 'I'.</Description>
            // <HowToFix>Rename the interface to start with 'I' followed by a capital letter.</HowToFix>
            warnif count > 0
            from t in JustMyCode.Types
            where t.IsInterface && (!t.SimpleName.StartsWith("I") || (t.SimpleName.Length > 1 && !char.IsUpper(t.SimpleName[1])))
            select new {
                t,
                Debt = 10.ToDebt(),
                AnnualInterest = 2.ToAnnualInterest(),
                Severity = Severity.Medium,
                Explanation = $"Interface '{t.SimpleName}' does not follow the 'I...' naming convention"
            }
            """,
            """
            // <Id>ND6002</Id>
            // <Name>Exception classes should end with 'Exception'</Name>
            // <Category>Naming Conventions</Category>
            // <Description>Classes deriving from System.Exception should have names ending in 'Exception'.</Description>
            // <HowToFix>Append 'Exception' to the class name.</HowToFix>
            warnif count > 0
            from t in JustMyCode.Types
            where t.IsExceptionClass && !t.SimpleName.EndsWith("Exception", StringComparison.Ordinal)
            select new {
                t,
                Debt = 10.ToDebt(),
                AnnualInterest = 2.ToAnnualInterest(),
                Severity = Severity.Medium,
                Explanation = $"Exception type '{t.SimpleName}' does not end with 'Exception'"
            }
            """,
            """
            // <Id>ND6003</Id>
            // <Name>Attribute classes should end with 'Attribute'</Name>
            // <Category>Naming Conventions</Category>
            // <Description>Classes deriving from System.Attribute should end with 'Attribute'.</Description>
            // <HowToFix>Append 'Attribute' to the class name.</HowToFix>
            warnif count > 0
            from t in JustMyCode.Types
            where t.IsAttributeClass && !t.SimpleName.EndsWith("Attribute", StringComparison.Ordinal)
            select new {
                t,
                Debt = 10.ToDebt(),
                AnnualInterest = 2.ToAnnualInterest(),
                Severity = Severity.Medium,
                Explanation = $"Attribute type '{t.SimpleName}' does not end with 'Attribute'"
            }
            """,
            """
            // <Id>ND6004</Id>
            // <Name>Async methods should end with 'Async'</Name>
            // <Category>Naming Conventions</Category>
            // <Description>Asynchronous methods should end with the 'Async' suffix by .NET TAP conventions.</Description>
            // <HowToFix>Rename the method to end with 'Async'.</HowToFix>
            warnif count > 0
            from m in JustMyCode.Methods
            where m.IsAsync && !m.IsEntryPoint && !m.IsExplicitInterfaceImpl && !m.Name.EndsWith("Async", StringComparison.Ordinal) && m.Name != "<Main>$"
            select new {
                m,
                Debt = 5.ToDebt(),
                AnnualInterest = 1.ToAnnualInterest(),
                Severity = Severity.Low,
                Explanation = $"Async method '{m.Name}' does not end with 'Async'"
            }
            """,
            """
            // <Id>ND6005</Id>
            // <Name>Avoid very short type names (<= 2 chars)</Name>
            // <Category>Naming Conventions</Category>
            // <Description>Overly short type names obscure intent.</Description>
            // <HowToFix>Give the type a descriptive name.</HowToFix>
            warnif count > 0
            from t in JustMyCode.Types
            where t.SimpleName.Length <= 2 && !t.IsGeneric
            select new {
                t,
                Debt = 10.ToDebt(),
                AnnualInterest = 2.ToAnnualInterest(),
                Severity = Severity.Low,
                Explanation = $"Type name '{t.SimpleName}' is too short"
            }
            """,
            """
            // <Id>ND6006</Id>
            // <Name>Public types must start with an uppercase letter</Name>
            // <Category>Naming Conventions</Category>
            // <Description>PascalCase is standard for all public .NET types.</Description>
            // <HowToFix>Capitalize the first character of the type name.</HowToFix>
            warnif count > 0
            from t in JustMyCode.Types
            where t.IsPublic && t.SimpleName.Length > 0 && char.IsLower(t.SimpleName[0])
            select new {
                t,
                Debt = 5.ToDebt(),
                AnnualInterest = 1.ToAnnualInterest(),
                Severity = Severity.Medium,
                Explanation = $"Public type '{t.SimpleName}' starts with a lowercase character"
            }
            """,

            // 7. Performance & Code Smells
            """
            // <Id>ND7001</Id>
            // <Name>Avoid value-type boxing in methods</Name>
            // <Category>Performance & Code Smells</Category>
            // <Description>Boxing allocates on the managed heap and triggers GC pressure.</Description>
            // <HowToFix>Use generic overloads, typed interfaces, or string interpolation improvements to eliminate boxing.</HowToFix>
            warnif count > 0
            from m in JustMyCode.Methods
            where m.IsUsingBoxing
            select new {
                m,
                Debt = 10.ToDebt(),
                AnnualInterest = 4.ToAnnualInterest(),
                Severity = Severity.Low,
                Explanation = $"Method '{m.Name}' performs IL boxing"
            }
            """,
            """
            // <Id>ND7002</Id>
            // <Name>Avoid unboxing conversions in methods</Name>
            // <Category>Performance & Code Smells</Category>
            // <Description>Unboxing requires runtime type checks and often pairs with unnecessary heap allocations.</Description>
            // <HowToFix>Prefer strongly typed generics instead of System.Object.</HowToFix>
            warnif count > 0
            from m in JustMyCode.Methods
            where m.IsUsingUnboxing
            select new {
                m,
                Debt = 10.ToDebt(),
                AnnualInterest = 4.ToAnnualInterest(),
                Severity = Severity.Low,
                Explanation = $"Method '{m.Name}' performs IL unboxing"
            }
            """,
            """
            // <Id>ND7003</Id>
            // <Name>Avoid large structures (SizeOfInst > 32 bytes)</Name>
            // <Category>Performance & Code Smells</Category>
            // <Description>Large structs incur expensive stack/argument copying when passed by value.</Description>
            // <HowToFix>Convert to a class/record class or pass with 'in'/'ref readonly'.</HowToFix>
            warnif count > 0
            from t in JustMyCode.Types
            where t.IsStructure && t.SizeOfInst > 32
            orderby t.SizeOfInst descending
            select new {
                t,
                t.SizeOfInst,
                Debt = 20.ToDebt(),
                AnnualInterest = 8.ToAnnualInterest(),
                Severity = Severity.Medium,
                Explanation = $"Struct '{t.Name}' estimated instance size is {t.SizeOfInst} bytes (> 32)"
            }
            """,
            """
            // <Id>ND7004</Id>
            // <Name>Methods with too many IL instructions (> 200)</Name>
            // <Category>Performance & Code Smells</Category>
            // <Description>Oversized IL methods frequently fail JIT inlining thresholds.</Description>
            // <HowToFix>Extract cohesive sub-routines so hot paths remain inlineable.</HowToFix>
            warnif count > 0
            from m in JustMyCode.Methods
            where m.NbILInstructions > 200
            orderby m.NbILInstructions descending
            select new {
                m,
                m.NbILInstructions,
                Debt = 20.ToDebt(),
                AnnualInterest = 6.ToAnnualInterest(),
                Severity = Severity.Medium,
                Explanation = $"NbILInstructions = {m.NbILInstructions} (> 200)"
            }
            """,
            """
            // <Id>ND7005</Id>
            // <Name>Instance methods that could be static</Name>
            // <Category>Performance & Code Smells</Category>
            // <Description>Non-virtual instance methods that never access 'this' signal utility behavior and add hidden 'this' overhead.</Description>
            // <HowToFix>Mark the method static.</HowToFix>
            warnif count > 0
            from m in JustMyCode.Methods
            where !m.IsStatic && !m.IsConstructor && !m.IsVirtual && !m.IsAbstract && !m.IsExplicitInterfaceImpl && !m.AccessThis && m.NbILInstructions > 0 && !m.IsPropertyGetter && !m.IsPropertySetter && !m.IsPropertyInit
            select new {
                m,
                Debt = 5.ToDebt(),
                AnnualInterest = 1.ToAnnualInterest(),
                Severity = Severity.Low,
                Explanation = $"Instance method '{m.Name}' never accesses 'this'"
            }
            """,
            """
            // <Id>ND7006</Id>
            // <Name>Avoid obsolete types still used</Name>
            // <Category>Performance & Code Smells</Category>
            // <Description>Types marked [Obsolete] that still have active dependents slow down deprecation cleanup.</Description>
            // <HowToFix>Migrate callers away from the obsolete type or remove it.</HowToFix>
            warnif count > 0
            from t in JustMyCode.Types
            where t.IsObsolete && t.NbTypesUsingMe > 0
            select new {
                t,
                t.NbTypesUsingMe,
                Debt = 15.ToDebt(),
                AnnualInterest = 5.ToAnnualInterest(),
                Severity = Severity.Medium,
                Explanation = $"Obsolete type '{t.Name}' is still used by {t.NbTypesUsingMe} type(s)"
            }
            """,

            // 8. Evolution / Baseline Diff & Coverage
            """
            // <Id>ND8001</Id>
            // <Name>API Breaking Change: Public types removed since baseline</Name>
            // <Category>Evolution & Coverage</Category>
            // <IsCritical>true</IsCritical>
            // <Description>Removing or renaming publicly visible types breaks binary and source compatibility for consumers.</Description>
            // <HowToFix>Restore the public type or deprecate via [Obsolete] across a major release cycle.</HowToFix>
            warnif count > 0
            from oldT in PublicTypesRemoved()
            where IsBaselineAvailable
            select new {
                Name = oldT.FullName,
                Assembly = oldT.AssemblyName,
                Debt = 60.ToDebt(),
                AnnualInterest = 30.ToAnnualInterest(),
                Severity = Severity.Blocker,
                Explanation = $"Public type '{oldT.FullName}' was removed since baseline"
            }
            """,
            """
            // <Id>ND8002</Id>
            // <Name>API Breaking Change: Public methods removed since baseline</Name>
            // <Category>Evolution & Coverage</Category>
            // <IsCritical>true</IsCritical>
            // <Description>Removing publicly visible methods breaks downstream consumers.</Description>
            // <HowToFix>Restore the method signature or provide a compatibility forwarding overload.</HowToFix>
            warnif count > 0
            from oldM in PublicMethodsRemoved()
            where IsBaselineAvailable
            select new {
                Name = oldM.Signature,
                Debt = 45.ToDebt(),
                AnnualInterest = 20.ToAnnualInterest(),
                Severity = Severity.Critical,
                Explanation = $"Public method '{oldM.Signature}' was removed since baseline"
            }
            """,
            """
            // <Id>ND8003</Id>
            // <Name>New complex methods introduced since baseline</Name>
            // <Category>Evolution & Coverage</Category>
            // <Description>Newly added methods with Cyclomatic Complexity > 10 introduce fresh technical debt.</Description>
            // <HowToFix>Refactor complex newly-added methods before merging.</HowToFix>
            warnif count > 0
            from m in JustMyCode.Methods
            where IsBaselineAvailable && WasAdded(m) && m.CyclomaticComplexity > 10
            select new {
                m,
                m.CyclomaticComplexity,
                Debt = 25.ToDebt(),
                AnnualInterest = 10.ToAnnualInterest(),
                Severity = Severity.High,
                Explanation = $"New method '{m.Name}' has CyclomaticComplexity = {m.CyclomaticComplexity} (> 10)"
            }
            """,
            """
            // <Id>ND8004</Id>
            // <Name>Methods with low test coverage (< 60%)</Name>
            // <Category>Evolution & Coverage</Category>
            // <Description>Non-trivial methods with less than 60% line coverage carry high regression risk.</Description>
            // <HowToFix>Add unit tests covering missing branches and error paths.</HowToFix>
            warnif count > 0
            from m in JustMyCode.Methods
            where IsCoverageAvailable && m.CoverageDataAvailable && m.NbLinesOfCode >= 5 && m.PercentageCoverage < 60.0
            orderby m.PercentageCoverage ascending
            select new {
                m,
                m.PercentageCoverage,
                m.NbLinesOfCodeCovered,
                m.NbLinesOfCodeNotCovered,
                Debt = 20.ToDebt(),
                AnnualInterest = 10.ToAnnualInterest(),
                Severity = m.PercentageCoverage < 25 ? Severity.High : Severity.Medium,
                Explanation = $"Coverage = {m.PercentageCoverage:F1}% (< 60%)"
            }
            """,
            """
            // <Id>ND8005</Id>
            // <Name>Complex methods poorly covered by tests (CC > 10 & Coverage < 80%)</Name>
            // <Category>Evolution & Coverage</Category>
            // <Description>High-complexity code without strong test coverage is a prime source of production bugs.</Description>
            // <HowToFix>Prioritize adding tests or simplifying branching in this method.</HowToFix>
            warnif count > 0
            from m in JustMyCode.Methods
            where IsCoverageAvailable && m.CoverageDataAvailable && m.CyclomaticComplexity > 10 && m.PercentageCoverage < 80.0
            select new {
                m,
                m.CyclomaticComplexity,
                m.PercentageCoverage,
                Debt = 30.ToDebt(),
                AnnualInterest = 15.ToAnnualInterest(),
                Severity = Severity.Critical,
                Explanation = $"Complex method (CC={m.CyclomaticComplexity}) has only {m.PercentageCoverage:F1}% coverage"
            }
            """,
            """
            // <Id>ND8006</Id>
            // <Name>Large complex types with low comment percentage (< 5%)</Name>
            // <Category>Evolution & Coverage</Category>
            // <Description>Complex components lacking explanatory comments or XML documentation are harder to onboard onto.</Description>
            // <HowToFix>Document public APIs and non-obvious invariants.</HowToFix>
            warnif count > 0
            from t in JustMyCode.Types
            where t.NbLinesOfCode > 80 && t.CyclomaticComplexity > 15 && t.PercentageComment < 5.0
            select new {
                t,
                t.NbLinesOfCode,
                t.CyclomaticComplexity,
                t.PercentageComment,
                Debt = 15.ToDebt(),
                AnnualInterest = 5.ToAnnualInterest(),
                Severity = Severity.Low,
                Explanation = $"Large complex type (LOC={t.NbLinesOfCode}, CC={t.CyclomaticComplexity}) has {t.PercentageComment:F1}% comments"
            }
            """
        };

        var rules = new List<RuleDefinition>(rawQueries.Length);
        foreach (var raw in rawQueries)
        {
            var parsed = CqlinqPreprocessor.Parse(raw);
            rules.Add(new RuleDefinition
            {
                Id = parsed.Id ?? $"ND{rules.Count + 1:0000}",
                Name = parsed.Name ?? "Unnamed Rule",
                Category = parsed.Category ?? "General",
                Description = parsed.Description ?? string.Empty,
                HowToFix = parsed.HowToFix ?? string.Empty,
                IsCritical = parsed.IsCritical,
                QueryString = raw,
                WarnIfCondition = parsed.WarnIfCondition ?? "count > 0",
                ReliesOnDiff = raw.Contains("IsBaselineAvailable", StringComparison.Ordinal) ||
                               raw.Contains("PublicTypesRemoved", StringComparison.Ordinal) ||
                               raw.Contains("PublicMethodsRemoved", StringComparison.Ordinal) ||
                               raw.Contains("WasAdded", StringComparison.Ordinal)
            });
        }

        return rules;
    }
}
