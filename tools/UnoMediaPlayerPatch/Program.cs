using Mono.Cecil;
using Mono.Cecil.Cil;

if (args.Length != 1)
{
    throw new ArgumentException("Expected the Uno X11 media-player assembly path.");
}

string assemblyPath = Path.GetFullPath(args[0]);
if (!File.Exists(assemblyPath))
{
    throw new FileNotFoundException("Uno X11 media-player assembly was not found.", assemblyPath);
}

using DefaultAssemblyResolver resolver = new();
resolver.AddSearchDirectory(Path.GetDirectoryName(assemblyPath)!);
using AssemblyDefinition assembly = AssemblyDefinition.ReadAssembly(assemblyPath, new ReaderParameters
{
    AssemblyResolver = resolver,
    ReadWrite = false,
});

if (assembly.Name.HasPublicKey)
{
    throw new InvalidOperationException("Refusing to modify a strong-name-signed Uno media-player assembly.");
}

TypeDefinition extension = assembly.MainModule.GetTypes()
    .Single(type => type.FullName.EndsWith("SharedMediaPlayerExtension", StringComparison.Ordinal));
MethodDefinition endReached = extension.Methods
    .Single(method => method.Name.StartsWith("<OnEndReached>b__", StringComparison.Ordinal));
MethodDefinition naturalDuration = extension.Methods
    .Single(method => method.Name == "get_NaturalDuration");

bool sourceMrlPatched = PatchSourceMrl(endReached);
bool durationPatched = PatchNaturalDuration(assembly.MainModule, extension, naturalDuration, resolver);
if (!sourceMrlPatched && !durationPatched)
{
    Console.WriteLine("Uno X11 media-player loop fix is already applied.");
    return;
}

string temporaryPath = assemblyPath + ".patched";
try
{
    assembly.Write(temporaryPath);
    File.Move(temporaryPath, assemblyPath, overwrite: true);
}
finally
{
    if (File.Exists(temporaryPath)) File.Delete(temporaryPath);
}

Console.WriteLine("Applied Uno X11 media-player loop fix.");

static bool PatchSourceMrl(MethodDefinition method)
{
    Instruction[] instructions = method.Body.Instructions.ToArray();
    Instruction? trimStart = instructions.FirstOrDefault(instruction =>
        instruction.Operand is MethodReference reference && reference.Name == "TrimStart");
    if (trimStart is null)
    {
        return false;
    }

    int trimIndex = Array.IndexOf(instructions, trimStart);
    int startIndex = trimIndex - 3;
    int replaceIndex = Array.FindIndex(instructions, trimIndex + 1, instruction =>
        instruction.Operand is MethodReference reference && reference.Name == "Replace");
    int endIndex = replaceIndex < 0
        ? -1
        : Array.FindIndex(instructions, replaceIndex + 1, instruction => instruction.OpCode == OpCodes.Stloc_1);
    if (startIndex < 0 || replaceIndex < 0 || endIndex < 0
        || instructions[startIndex].OpCode != OpCodes.Ldloc_1
        || instructions[startIndex + 1].OpCode != OpCodes.Ldstr
        || !Equals(instructions[startIndex + 1].Operand, "file:///")
        || instructions[endIndex - 1].Operand is not MethodReference { Name: "Replace" })
    {
        throw new InvalidOperationException("Uno X11 OnEndReached IL no longer matches the expected media URL conversion.");
    }

    if (method.Body.ExceptionHandlers.Any(handler =>
        instructions.Skip(startIndex).Take(endIndex - startIndex + 1).Contains(handler.TryStart)
        || instructions.Skip(startIndex).Take(endIndex - startIndex + 1).Contains(handler.HandlerStart)))
    {
        throw new InvalidOperationException("Unexpected exception-handler boundary in Uno X11 media URL conversion.");
    }

    ILProcessor processor = method.Body.GetILProcessor();
    for (int index = startIndex; index <= endIndex; index++)
    {
        processor.Replace(instructions[index], processor.Create(OpCodes.Nop));
    }

    Instruction[] patchedInstructions = method.Body.Instructions.ToArray();
    Instruction mediaConstructor = patchedInstructions.Single(instruction =>
        instruction.OpCode == OpCodes.Newobj
        && instruction.Operand is MethodReference reference
        && reference.Name == ".ctor"
        && reference.DeclaringType.FullName.EndsWith(".Shared.Media", StringComparison.Ordinal)
        && reference.Parameters.Count == 4
        && reference.Parameters[2].ParameterType.FullName.EndsWith(".Shared.FromType", StringComparison.Ordinal));
    int constructorIndex = Array.IndexOf(patchedInstructions, mediaConstructor);
    Instruction locationKind = patchedInstructions[constructorIndex - 2];
    if (locationKind.OpCode != OpCodes.Ldc_I4_0)
    {
        throw new InvalidOperationException("Uno X11 media constructor no longer uses FromPath at the expected IL position.");
    }
    processor.Replace(locationKind, processor.Create(OpCodes.Ldc_I4_1));
    return true;
}

static bool PatchNaturalDuration(
    ModuleDefinition module,
    TypeDefinition extension,
    MethodDefinition getter,
    IAssemblyResolver resolver)
{
    if (getter.Body.Instructions.Any(instruction =>
        instruction.Operand is MethodReference reference && reference.Name == "get_Length"))
    {
        return false;
    }

    MethodDefinition playerGetter = extension.Methods.Single(method => method.Name == "get_VlcPlayer");
    AssemblyNameReference libVlcReference = module.AssemblyReferences
        .Single(reference => reference.Name.Contains("LibVLCSharp", StringComparison.Ordinal));
    using AssemblyDefinition libVlcAssembly = resolver.Resolve(libVlcReference);
    TypeDefinition libVlcPlayer = libVlcAssembly.MainModule.GetTypes()
        .Single(type => type.FullName.EndsWith(".Shared.MediaPlayer", StringComparison.Ordinal));
    MethodReference lengthGetter = module.ImportReference(libVlcPlayer.Methods.Single(method =>
        method.Name == "get_Length" && method.ReturnType.MetadataType == MetadataType.Int64));
    MethodReference fromMilliseconds = module.ImportReference(typeof(TimeSpan).GetMethod(
        nameof(TimeSpan.FromMilliseconds), [typeof(long)])
        ?? throw new MissingMethodException(nameof(TimeSpan.FromMilliseconds)));

    Instruction fallback = getter.Body.Instructions[0];
    ILProcessor processor = getter.Body.GetILProcessor();
    Instruction[] prefix =
    [
        processor.Create(OpCodes.Ldarg_0),
        processor.Create(OpCodes.Call, playerGetter),
        processor.Create(OpCodes.Callvirt, lengthGetter),
        processor.Create(OpCodes.Ldc_I4_0),
        processor.Create(OpCodes.Conv_I8),
        processor.Create(OpCodes.Ble, fallback),
        processor.Create(OpCodes.Ldarg_0),
        processor.Create(OpCodes.Call, playerGetter),
        processor.Create(OpCodes.Callvirt, lengthGetter),
        processor.Create(OpCodes.Call, fromMilliseconds),
        processor.Create(OpCodes.Ret),
    ];
    foreach (Instruction instruction in prefix)
    {
        processor.InsertBefore(fallback, instruction);
    }
    return true;
}
