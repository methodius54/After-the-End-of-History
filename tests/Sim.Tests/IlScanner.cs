using System.Reflection;
using System.Reflection.Emit;

namespace Sim.Tests;

/// <summary>
/// Scans compiled IL (the .NET equivalent of Java bytecode) for determinism violations that
/// the banned-API analyzer cannot see: any float, double or decimal type or float instruction,
/// and any foreach over a Dictionary or HashSet (whose iteration order is not guaranteed).
/// </summary>
/// <remarks>
/// Test-only code. It uses reflection freely, because it runs outside the sim.
///
/// Known limit: unordered iteration is caught only when GetEnumerator is called on the
/// concrete Dictionary/HashSet type. Enumerating one through IEnumerable&lt;T&gt;, LINQ,
/// CopyTo or a constructor such as new List&lt;T&gt;(dictionary) is NOT caught. Don't pass
/// these collections anywhere they could be enumerated; code review must cover this.
/// </remarks>
internal static class IlScanner
{
    private const BindingFlags AllDeclared =
        BindingFlags.Public | BindingFlags.NonPublic |
        BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

    // Lookup tables from opcode byte(s) to OpCode, built from the OpCodes class.
    private static readonly OpCode[] OneByteOps = new OpCode[0x100];
    private static readonly OpCode[] TwoByteOps = new OpCode[0x100];

    // Instructions that only exist to load, store or convert float32/float64 values.
    private static readonly HashSet<short> FloatOps = new()
    {
        OpCodes.Ldc_R4.Value, OpCodes.Ldc_R8.Value,
        OpCodes.Conv_R4.Value, OpCodes.Conv_R8.Value, OpCodes.Conv_R_Un.Value,
        OpCodes.Ldind_R4.Value, OpCodes.Ldind_R8.Value,
        OpCodes.Stind_R4.Value, OpCodes.Stind_R8.Value,
        OpCodes.Ldelem_R4.Value, OpCodes.Ldelem_R8.Value,
        OpCodes.Stelem_R4.Value, OpCodes.Stelem_R8.Value,
        OpCodes.Ckfinite.Value,
    };

    // Collections whose enumeration order must never drive sim logic.
    private static readonly Type[] UnorderedCollections =
    {
        typeof(Dictionary<,>), typeof(Dictionary<,>.KeyCollection), typeof(Dictionary<,>.ValueCollection),
        typeof(HashSet<>),
    };

    static IlScanner()
    {
        foreach (var field in typeof(OpCodes).GetFields(BindingFlags.Public | BindingFlags.Static))
        {
            var op = (OpCode)field.GetValue(null)!;
            ushort value = (ushort)op.Value;
            if (op.Size == 1)
                OneByteOps[value] = op;
            else
                TwoByteOps[value & 0xFF] = op;
        }
    }

    /// <summary>All violations in every type of the assembly, including compiler-generated ones.</summary>
    public static List<string> Scan(Assembly assembly)
    {
        var violations = new List<string>();
        foreach (var type in assembly.GetTypes())
        {
            if (!type.IsNested)
                ScanType(type, violations); // nested types are reached by recursion
        }
        return violations;
    }

    /// <summary>All violations in one type and the types nested inside it.</summary>
    public static List<string> Scan(Type type)
    {
        var violations = new List<string>();
        ScanType(type, violations);
        return violations;
    }

    private static void ScanType(Type type, List<string> violations)
    {
        foreach (var field in type.GetFields(AllDeclared))
        {
            if (IsFloating(field.FieldType))
                violations.Add($"{type.FullName}.{field.Name}: field of floating-point type {field.FieldType}");
        }

        foreach (var method in type.GetMethods(AllDeclared))
            ScanMethod(method, method.ReturnType, violations);
        foreach (var ctor in type.GetConstructors(AllDeclared))
            ScanMethod(ctor, typeof(void), violations);

        foreach (var nested in type.GetNestedTypes(AllDeclared))
            ScanType(nested, violations);
    }

    private static void ScanMethod(MethodBase method, Type returnType, List<string> violations)
    {
        string where = $"{method.DeclaringType?.FullName}.{method.Name}";

        if (IsFloating(returnType))
            violations.Add($"{where}: returns floating-point type {returnType}");
        foreach (var parameter in method.GetParameters())
        {
            if (IsFloating(parameter.ParameterType))
                violations.Add($"{where}: parameter '{parameter.Name}' of floating-point type {parameter.ParameterType}");
        }

        var body = method.GetMethodBody();
        if (body == null)
            return; // abstract or extern: no IL

        foreach (var local in body.LocalVariables)
        {
            if (IsFloating(local.LocalType))
                violations.Add($"{where}: local variable of floating-point type {local.LocalType}");
        }

        byte[]? il = body.GetILAsByteArray();
        if (il != null)
            ScanIl(method, il, where, violations);
    }

    private static void ScanIl(MethodBase method, byte[] il, string where, List<string> violations)
    {
        // Generic context, so tokens that refer to type parameters can be resolved.
        Type[]? typeArgs = method.DeclaringType is { IsGenericType: true } t ? t.GetGenericArguments() : null;
        Type[]? methodArgs = method.IsGenericMethod ? method.GetGenericArguments() : null;
        var module = method.Module;

        int i = 0;
        while (i < il.Length)
        {
            byte first = il[i++];
            OpCode op = first == 0xFE ? TwoByteOps[il[i++]] : OneByteOps[first];

            // An opcode missing from the table would make us misread every following byte.
            if (op.Name == null)
                throw new InvalidOperationException($"{where}: unknown IL opcode 0x{first:X2} at offset {i - 1}");

            if (FloatOps.Contains(op.Value))
                violations.Add($"{where}: floating-point instruction {op.Name}");

            switch (op.OperandType)
            {
                case OperandType.InlineNone:
                    break;
                case OperandType.ShortInlineBrTarget:
                case OperandType.ShortInlineI:
                case OperandType.ShortInlineVar:
                    i += 1;
                    break;
                case OperandType.InlineVar:
                    i += 2;
                    break;
                case OperandType.InlineI8:
                case OperandType.InlineR:
                    i += 8;
                    break;
                case OperandType.InlineSwitch:
                    int targets = BitConverter.ToInt32(il, i);
                    i += 4 + 4 * targets;
                    break;
                case OperandType.InlineMethod:
                    CheckCallee(module.ResolveMethod(BitConverter.ToInt32(il, i), typeArgs, methodArgs), where, violations);
                    i += 4;
                    break;
                case OperandType.InlineField:
                    var field = module.ResolveField(BitConverter.ToInt32(il, i), typeArgs, methodArgs);
                    if (field != null && IsFloating(field.FieldType))
                        violations.Add($"{where}: uses floating-point field {field.DeclaringType}.{field.Name}");
                    i += 4;
                    break;
                case OperandType.InlineType:
                    var type = module.ResolveType(BitConverter.ToInt32(il, i), typeArgs, methodArgs);
                    if (IsFloating(type))
                        violations.Add($"{where}: uses floating-point type {type}");
                    i += 4;
                    break;
                default: // InlineBrTarget, InlineI, InlineSig, InlineString, InlineTok, ShortInlineR: 4 bytes
                    i += 4;
                    break;
            }
        }
    }

    private static void CheckCallee(MethodBase? callee, string where, List<string> violations)
    {
        if (callee == null)
            return;

        string name = $"{callee.DeclaringType}.{callee.Name}";
        if (callee is MethodInfo info && IsFloating(info.ReturnType))
            violations.Add($"{where}: calls {name}, which returns a floating-point value");
        foreach (var parameter in callee.GetParameters())
        {
            if (IsFloating(parameter.ParameterType))
            {
                violations.Add($"{where}: calls {name}, which takes a floating-point value");
                break;
            }
        }

        var declaring = callee.DeclaringType;
        if (callee.Name == "GetEnumerator" && declaring != null)
        {
            var definition = declaring.IsGenericType ? declaring.GetGenericTypeDefinition() : declaring;
            if (Array.IndexOf(UnorderedCollections, definition) >= 0)
                violations.Add($"{where}: iterates {definition.Name}, whose order is not guaranteed");
        }
    }

    /// <summary>True if the type is float, double or decimal, or is built from one (array, pointer, ref, generic argument).</summary>
    private static bool IsFloating(Type type)
    {
        if (type.HasElementType)
            return IsFloating(type.GetElementType()!);
        // decimal is deterministic but still banned: all fractional values use Fixed (architecture rule 2).
        if (type == typeof(float) || type == typeof(double) || type == typeof(decimal))
            return true;
        if (type.IsGenericType && !type.IsGenericTypeDefinition)
        {
            foreach (var argument in type.GetGenericArguments())
            {
                if (IsFloating(argument))
                    return true;
            }
        }
        return false;
    }
}
