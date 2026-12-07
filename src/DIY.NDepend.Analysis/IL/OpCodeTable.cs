using System.Reflection;
using System.Reflection.Emit;

namespace DIY.NDepend.Analysis.IL;

/// <summary>
/// Reflection-populated lookup tables for all ECMA-335 single-byte and 0xFE two-byte opcodes.
/// Avoids hardcoded manual operand-size tables that break or drift across CLR versions.
/// </summary>
public static class OpCodeTable
{
    public static readonly OpCode[] SingleByteOpCodes = new OpCode[256];
    public static readonly OpCode[] MultiByteOpCodes = new OpCode[256];

    static OpCodeTable()
    {
        foreach (var field in typeof(OpCodes).GetFields(BindingFlags.Public | BindingFlags.Static))
        {
            if (field.FieldType != typeof(OpCode)) continue;
            var op = (OpCode)field.GetValue(null)!;
            var val = unchecked((ushort)op.Value);
            if (val < 0x100)
            {
                SingleByteOpCodes[val] = op;
            }
            else if ((val & 0xFF00) == 0xFE00)
            {
                MultiByteOpCodes[val & 0xFF] = op;
            }
        }
    }
}
