using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;

namespace Starflow;

// What a plugin's file says about one name it shares. Answers is object for one that gives nothing back.
public sealed record IpcShape(string Plugin, Type[] Sends, Type Answers);

// Reads, from a plugin's own file, which names it shares and with what types. Nothing in the file is loaded or run.
// Dalamud doesn't say what an event sends until somebody listens, and listening with the wrong types breaks the sender.
// No Dalamud types, so it can be tested.
public static class IpcShapes
{
    private const int CodeMax = 200_000;

    // By name. A type Starflow can't name is object, and an event with one of those can't be heard.
    public static Dictionary<string, IpcShape> Read(string file, string plugin)
    {
        var found = new Dictionary<string, IpcShape>(StringComparer.Ordinal);
        using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var pe = new PEReader(stream);
        if (!pe.HasMetadata) return found;
        var data = pe.GetMetadataReader();
        FromCalls(pe, data, plugin, found);
        FromMarks(data, plugin, found);
        return found;
    }

    // pluginInterface.GetIpcProvider<A, B, object>("Name")
    private static void FromCalls(PEReader pe, MetadataReader data, string plugin, Dictionary<string, IpcShape> found)
    {
        var doors = new Dictionary<int, Type[]>();
        for (var row = 1; row <= data.GetTableRowCount(TableIndex.MethodSpec); row++)
        {
            var handle = MetadataTokens.MethodSpecificationHandle(row);
            var spec = data.GetMethodSpecification(handle);
            if (spec.Method.Kind != HandleKind.MemberReference || data.GetString(data.GetMemberReference((MemberReferenceHandle)spec.Method).Name) != "GetIpcProvider") continue;
            try { doors[MetadataTokens.GetToken(handle)] = [.. spec.DecodeSignature(Names.Instance, null)]; }
            catch (BadImageFormatException) { /* not a shape to use */ }
        }
        if (doors.Count == 0) return;

        foreach (var handle in data.MethodDefinitions)
        {
            var method = data.GetMethodDefinition(handle);
            if (method.RelativeVirtualAddress == 0) continue;
            byte[]? code;
            try { code = pe.GetMethodBody(method.RelativeVirtualAddress).GetILBytes(); }
            catch (BadImageFormatException) { continue; }
            if (code is null || code.Length > CodeMax) continue;
            // Load a text, then call with it. A name put together while the plugin runs isn't known here, so it is left out.
            for (var i = 0; i + 9 < code.Length; i++)
            {
                if (code[i] != 0x72 || code[i + 5] is not (0x28 or 0x6F) || !doors.TryGetValue(BitConverter.ToInt32(code, i + 6), out var types)) continue;
                try { found[data.GetUserString(MetadataTokens.UserStringHandle(BitConverter.ToInt32(code, i + 1) & 0xFFFFFF))] = new IpcShape(plugin, types[..^1], types[^1]); }
                catch (Exception ex) when (ex is BadImageFormatException or ArgumentException) { /* not a name after all */ }
            }
        }
    }

    // [EzIPCEvent] Action<A, B> Name; with the plugin's name, or one given on the mark, in front.
    private static void FromMarks(MetadataReader data, string plugin, Dictionary<string, IpcShape> found)
    {
        foreach (var handle in data.FieldDefinitions)
        {
            var field = data.GetFieldDefinition(handle);
            foreach (var mark in field.GetCustomAttributes())
            {
                var attribute = data.GetCustomAttribute(mark);
                if (NameOf(data, attribute.Constructor) != "EzIPCEventAttribute") continue;
                try
                {
                    // A name of its own, then whether the plugin's name goes in front.
                    var given = data.GetBlobReader(attribute.Value);
                    given.ReadUInt16();
                    var name = given.ReadSerializedString() is { Length: > 0 } own ? own : data.GetString(field.Name);
                    found[given.ReadBoolean() ? $"{plugin}.{name}" : name] = new IpcShape(plugin, field.DecodeSignature(Sending.Instance, null) ?? [typeof(object)], typeof(object));
                }
                catch (BadImageFormatException) { /* another version of the mark */ }
            }
        }
    }

    private static string NameOf(MetadataReader data, EntityHandle constructor)
    {
        var owner = constructor.Kind == HandleKind.MethodDefinition ? data.GetMethodDefinition((MethodDefinitionHandle)constructor).GetDeclaringType()
            : constructor.Kind == HandleKind.MemberReference ? data.GetMemberReference((MemberReferenceHandle)constructor).Parent : default;
        return owner.Kind == HandleKind.TypeDefinition ? data.GetString(data.GetTypeDefinition((TypeDefinitionHandle)owner).Name)
            : owner.Kind == HandleKind.TypeReference ? data.GetString(data.GetTypeReference((TypeReferenceHandle)owner).Name) : string.Empty;
    }

    private static readonly Type[] Known =
    [
        typeof(Guid), typeof(List<>), typeof(Dictionary<,>), typeof(HashSet<>), typeof(IReadOnlyList<>), typeof(IReadOnlyDictionary<,>), typeof(Nullable<>), typeof(DateTime), typeof(TimeSpan),
        typeof(ValueTuple<,>), typeof(ValueTuple<,,>), typeof(ValueTuple<,,,>), typeof(ValueTuple<,,,,>), typeof(System.Numerics.Vector2), typeof(System.Numerics.Vector3), typeof(System.Numerics.Vector4),
    ];

    // Turns a type as written in the file into the real one. Anything else is object.
    private sealed class Names : ISignatureTypeProvider<Type, object?>
    {
        public static readonly Names Instance = new();

        public Type GetPrimitiveType(PrimitiveTypeCode code) => code switch
        {
            PrimitiveTypeCode.Boolean => typeof(bool), PrimitiveTypeCode.Byte => typeof(byte), PrimitiveTypeCode.SByte => typeof(sbyte), PrimitiveTypeCode.Char => typeof(char),
            PrimitiveTypeCode.Int16 => typeof(short), PrimitiveTypeCode.UInt16 => typeof(ushort), PrimitiveTypeCode.Int32 => typeof(int), PrimitiveTypeCode.UInt32 => typeof(uint),
            PrimitiveTypeCode.Int64 => typeof(long), PrimitiveTypeCode.UInt64 => typeof(ulong), PrimitiveTypeCode.Single => typeof(float), PrimitiveTypeCode.Double => typeof(double),
            PrimitiveTypeCode.IntPtr => typeof(nint), PrimitiveTypeCode.UIntPtr => typeof(nuint), PrimitiveTypeCode.String => typeof(string), _ => typeof(object),
        };

        public Type GetTypeFromReference(MetadataReader reader, TypeReferenceHandle handle, byte rawTypeKind)
        {
            var type = reader.GetTypeReference(handle);
            var name = reader.GetString(type.Name);
            var space = reader.GetString(type.Namespace);
            return Array.Find(Known, k => k.Name == name && k.Namespace == space) ?? typeof(object);
        }

        public Type GetTypeFromDefinition(MetadataReader reader, TypeDefinitionHandle handle, byte rawTypeKind) => typeof(object);
        public Type GetTypeFromSpecification(MetadataReader reader, object? context, TypeSpecificationHandle handle, byte rawTypeKind) => typeof(object);
        public Type GetGenericInstantiation(Type generic, ImmutableArray<Type> args) =>
            !generic.IsGenericTypeDefinition || args.Contains(typeof(object)) || generic.GetGenericArguments().Length != args.Length ? typeof(object) : generic.MakeGenericType([.. args]);
        public Type GetSZArrayType(Type element) => element == typeof(object) ? element : element.MakeArrayType();
        public Type GetArrayType(Type element, ArrayShape shape) => typeof(object);
        public Type GetByReferenceType(Type element) => typeof(object);
        public Type GetPointerType(Type element) => typeof(object);
        public Type GetPinnedType(Type element) => element;
        public Type GetModifiedType(Type modifier, Type unmodified, bool isRequired) => unmodified;
        public Type GetFunctionPointerType(MethodSignature<Type> signature) => typeof(object);
        public Type GetGenericMethodParameter(object? context, int index) => typeof(object);
        public Type GetGenericTypeParameter(object? context, int index) => typeof(object);
    }

    // The types inside an Action<...> field, or null when it is something else.
    private sealed class Sending : ISignatureTypeProvider<Type[]?, object?>
    {
        public static readonly Sending Instance = new();
        private static Type[]? One(Type type) => [type];

        public Type[]? GetGenericInstantiation(Type[]? generic, ImmutableArray<Type[]?> args)
        {
            var types = args.Select(a => a is [var one] ? one : typeof(object)).ToArray();
            if (generic is []) return types;
            return generic is [var open] ? One(Names.Instance.GetGenericInstantiation(open, [.. types])) : null;
        }

        // Blank stands for Action, with or without types behind it.
        public Type[]? GetTypeFromReference(MetadataReader reader, TypeReferenceHandle handle, byte rawTypeKind) =>
            reader.GetString(reader.GetTypeReference(handle).Name).Split('`')[0] == "Action" ? [] : One(Names.Instance.GetTypeFromReference(reader, handle, rawTypeKind));

        public Type[]? GetPrimitiveType(PrimitiveTypeCode code) => One(Names.Instance.GetPrimitiveType(code));
        public Type[]? GetTypeFromDefinition(MetadataReader reader, TypeDefinitionHandle handle, byte rawTypeKind) => One(typeof(object));
        public Type[]? GetTypeFromSpecification(MetadataReader reader, object? context, TypeSpecificationHandle handle, byte rawTypeKind) => One(typeof(object));
        public Type[]? GetSZArrayType(Type[]? element) => element is [var one] ? One(Names.Instance.GetSZArrayType(one)) : null;
        public Type[]? GetArrayType(Type[]? element, ArrayShape shape) => One(typeof(object));
        public Type[]? GetByReferenceType(Type[]? element) => One(typeof(object));
        public Type[]? GetPointerType(Type[]? element) => One(typeof(object));
        public Type[]? GetPinnedType(Type[]? element) => element;
        public Type[]? GetModifiedType(Type[]? modifier, Type[]? unmodified, bool isRequired) => unmodified;
        public Type[]? GetFunctionPointerType(MethodSignature<Type[]?> signature) => One(typeof(object));
        public Type[]? GetGenericMethodParameter(object? context, int index) => One(typeof(object));
        public Type[]? GetGenericTypeParameter(object? context, int index) => One(typeof(object));
    }
}
