using System.Buffers.Binary;
using System.Reflection.Emit;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;

namespace DIY.NDepend.Analysis.IL;

public sealed class IlMethodMetrics
{
    public int NbILInstructions { get; set; }
    public int ILCyclomaticComplexity { get; set; } = 1;
    public int ILNestingDepth { get; set; }
    public int NbVariables { get; set; }
    public bool IsUsingBoxing { get; set; }
    public bool IsUsingUnboxing { get; set; }
    public bool IsUsingPointers { get; set; }
    public bool IsUsingPinning { get; set; }
    public bool AccessThis { get; set; }
    public List<EntityHandle> CalledMethods { get; } = [];
    public List<EntityHandle> ReadFields { get; } = [];
    public List<EntityHandle> WrittenFields { get; } = [];
    public List<EntityHandle> ReferencedTypes { get; } = [];
    public List<EntityHandle> InstantiatedTypes { get; } = [];
}

public static class IlMethodBodyDecoder
{
    public static IlMethodMetrics Decode(MethodBodyBlock body, MetadataReader? reader = null, bool isInstanceMethod = false)
    {
        var metrics = new IlMethodMetrics();

        // Count local variables from standalone signature if present
        if (reader is not null && !body.LocalSignature.IsNil)
        {
            try
            {
                var sig = reader.GetStandaloneSignature(body.LocalSignature);
                var blob = reader.GetBlobReader(sig.Signature);
                var header = blob.ReadSignatureHeader();
                if (header.Kind == SignatureKind.LocalVariables)
                {
                    metrics.NbVariables = blob.ReadCompressedInteger();
                }
            }
            catch
            {
                // Ignore malformed local signature
            }
        }

        // Exception handling regions give IL nesting depth baseline
        var maxRegionDepth = 0;
        var regions = body.ExceptionRegions;
        for (var i = 0; i < regions.Length; i++)
        {
            var r = regions[i];
            var depth = 1;
            for (var j = 0; j < regions.Length; j++)
            {
                if (i == j) continue;
                var outer = regions[j];
                if (outer.TryOffset <= r.TryOffset &&
                    outer.TryOffset + outer.TryLength >= r.TryOffset + r.TryLength &&
                    (outer.TryLength > r.TryLength || outer.HandlerLength > r.HandlerLength))
                {
                    depth++;
                }
            }
            if (depth > maxRegionDepth) maxRegionDepth = depth;
        }

        var ilBytes = body.GetILBytes();
        if (ilBytes is null || ilBytes.Length == 0)
        {
            metrics.ILNestingDepth = maxRegionDepth;
            return metrics;
        }

        var il = ilBytes.AsSpan();
        var offset = 0;
        var branchTargets = new HashSet<int>();
        var activeNestedBranches = 0;
        var maxBranchDepth = 0;

        while (offset < il.Length)
        {
            if (branchTargets.Remove(offset) && activeNestedBranches > 0)
            {
                activeNestedBranches--;
            }

            var opByte = il[offset++];
            OpCode op;
            if (opByte == 0xFE)
            {
                if (offset >= il.Length) break;
                op = OpCodeTable.MultiByteOpCodes[il[offset++]];
            }
            else
            {
                op = OpCodeTable.SingleByteOpCodes[opByte];
            }

            metrics.NbILInstructions++;

            // Track `this` access (ldarg.0 on instance methods)
            if (isInstanceMethod && op == OpCodes.Ldarg_0)
            {
                metrics.AccessThis = true;
            }

            // Detect boxing/unboxing/pointers/pinning
            if (op == OpCodes.Box) metrics.IsUsingBoxing = true;
            else if (op == OpCodes.Unbox || op == OpCodes.Unbox_Any) metrics.IsUsingUnboxing = true;
            else if (op == OpCodes.Localloc || op == OpCodes.Cpblk || op == OpCodes.Initblk ||
                     op == OpCodes.Ldind_I || op == OpCodes.Stind_I || op == OpCodes.Ldind_I1 ||
                     op == OpCodes.Ldind_I2 || op == OpCodes.Ldind_I4 || op == OpCodes.Ldind_I8 ||
                     op == OpCodes.Ldind_R4 || op == OpCodes.Ldind_R8 || op == OpCodes.Ldind_U1 ||
                     op == OpCodes.Ldind_U2 || op == OpCodes.Ldind_U4)
            {
                metrics.IsUsingPointers = true;
            }

            if (op == OpCodes.Volatile || op == OpCodes.Unaligned)
            {
                // Prefix instruction; check pinning via local signature or pinned var below
            }

            // Read operand according to OperandType
            switch (op.OperandType)
            {
                case OperandType.InlineNone:
                    break;

                case OperandType.ShortInlineBrTarget:
                {
                    if (offset >= il.Length) { offset = il.Length; break; }
                    var delta = unchecked((sbyte)il[offset++]);
                    var target = offset + delta;
                    if (op.FlowControl == FlowControl.Cond_Branch)
                    {
                        metrics.ILCyclomaticComplexity++;
                        if (target > offset && branchTargets.Add(target))
                        {
                            activeNestedBranches++;
                            if (activeNestedBranches > maxBranchDepth) maxBranchDepth = activeNestedBranches;
                        }
                    }
                    break;
                }

                case OperandType.InlineBrTarget:
                {
                    if (offset + 4 > il.Length) { offset = il.Length; break; }
                    var delta = BinaryPrimitives.ReadInt32LittleEndian(il.Slice(offset, 4));
                    offset += 4;
                    var target = offset + delta;
                    if (op.FlowControl == FlowControl.Cond_Branch)
                    {
                        metrics.ILCyclomaticComplexity++;
                        if (target > offset && branchTargets.Add(target))
                        {
                            activeNestedBranches++;
                            if (activeNestedBranches > maxBranchDepth) maxBranchDepth = activeNestedBranches;
                        }
                    }
                    break;
                }

                case OperandType.ShortInlineI:
                    if (isInstanceMethod && (op == OpCodes.Ldarg_S || op == OpCodes.Ldarga_S) && offset < il.Length && il[offset] == 0)
                    {
                        metrics.AccessThis = true;
                    }
                    offset += 1;
                    break;

                case OperandType.ShortInlineVar:
                    offset += 1;
                    break;

                case OperandType.InlineI:
                case OperandType.ShortInlineR:
                case OperandType.InlineString:
                case OperandType.InlineSig:
                    offset += 4;
                    break;

                case OperandType.InlineVar:
                    if (isInstanceMethod && (op == OpCodes.Ldarg || op == OpCodes.Ldarga) && offset + 2 <= il.Length &&
                        BinaryPrimitives.ReadUInt16LittleEndian(il.Slice(offset, 2)) == 0)
                    {
                        metrics.AccessThis = true;
                    }
                    offset += 2;
                    break;

                case OperandType.InlineI8:
                case OperandType.InlineR:
                    offset += 8;
                    break;

                case OperandType.InlineSwitch:
                {
                    if (offset + 4 > il.Length) { offset = il.Length; break; }
                    var count = BinaryPrimitives.ReadInt32LittleEndian(il.Slice(offset, 4));
                    offset += 4;
                    if (count > 0)
                    {
                        metrics.ILCyclomaticComplexity += count;
                        var bytesToSkip = count * 4;
                        offset = Math.Min(il.Length, offset + bytesToSkip);
                    }
                    break;
                }

                case OperandType.InlineMethod:
                {
                    if (offset + 4 > il.Length) { offset = il.Length; break; }
                    var token = BinaryPrimitives.ReadInt32LittleEndian(il.Slice(offset, 4));
                    offset += 4;
                    var handle = MetadataTokens.EntityHandle(token);
                    metrics.CalledMethods.Add(handle);
                    if (op == OpCodes.Newobj)
                    {
                        metrics.InstantiatedTypes.Add(handle);
                    }
                    break;
                }

                case OperandType.InlineField:
                {
                    if (offset + 4 > il.Length) { offset = il.Length; break; }
                    var token = BinaryPrimitives.ReadInt32LittleEndian(il.Slice(offset, 4));
                    offset += 4;
                    var handle = MetadataTokens.EntityHandle(token);
                    if (op == OpCodes.Stfld || op == OpCodes.Stsfld)
                    {
                        metrics.WrittenFields.Add(handle);
                    }
                    else
                    {
                        metrics.ReadFields.Add(handle);
                    }
                    break;
                }

                case OperandType.InlineType:
                {
                    if (offset + 4 > il.Length) { offset = il.Length; break; }
                    var token = BinaryPrimitives.ReadInt32LittleEndian(il.Slice(offset, 4));
                    offset += 4;
                    metrics.ReferencedTypes.Add(MetadataTokens.EntityHandle(token));
                    break;
                }

                case OperandType.InlineTok:
                {
                    if (offset + 4 > il.Length) { offset = il.Length; break; }
                    var token = BinaryPrimitives.ReadInt32LittleEndian(il.Slice(offset, 4));
                    offset += 4;
                    var handle = MetadataTokens.EntityHandle(token);
                    switch (handle.Kind)
                    {
                        case HandleKind.MethodDefinition:
                        case HandleKind.MethodSpecification:
                        case HandleKind.MemberReference:
                            metrics.CalledMethods.Add(handle);
                            break;
                        case HandleKind.FieldDefinition:
                            metrics.ReadFields.Add(handle);
                            break;
                        case HandleKind.TypeDefinition:
                        case HandleKind.TypeReference:
                        case HandleKind.TypeSpecification:
                            metrics.ReferencedTypes.Add(handle);
                            break;
                    }
                    break;
                }

                default:
                    break;
            }
        }

        // Check pinning in local variables signature blob (ELEMENT_TYPE_PINNED = 0x45)
        if (reader is not null && !body.LocalSignature.IsNil)
        {
            try
            {
                var sig = reader.GetStandaloneSignature(body.LocalSignature);
                var bytes = reader.GetBlobBytes(sig.Signature);
                if (bytes.Contains((byte)0x45))
                {
                    metrics.IsUsingPinning = true;
                }
            }
            catch
            {
                // Ignore
            }
        }

        metrics.ILNestingDepth = maxRegionDepth + maxBranchDepth;
        return metrics;
    }
}
