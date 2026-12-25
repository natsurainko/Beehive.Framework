using System.Reflection;
using System.Runtime.InteropServices;

namespace Beehive.Framework.BuildTasks.Tasks;

// The SPIRV-Cross C API exposes the HLSL semantics and lets us assign actual
// Metal resource slots without relying on the formatting of generated MSL.
internal sealed class MetalSpirvCross : IDisposable
{
    internal enum ResourceType
    {
        UniformBuffer = 1,
        StorageBuffer = 2,
        StageInput = 3,
        StageOutput = 4,
        StorageImage = 6,
        SeparateImage = 10,
        SeparateSampler = 11
    }

    internal enum Decoration
    {
        Location = 30,
        Binding = 33,
        DescriptorSet = 34,
        UserSemantic = 5635
    }

    internal enum ExecutionModel
    {
        Vertex = 0,
        Fragment = 4,
        Compute = 5
    }

    [StructLayout(LayoutKind.Sequential)]
    internal readonly struct Resource
    {
        public readonly uint Id;
        private readonly uint _baseTypeId;
        public readonly uint TypeId;
        private readonly IntPtr _name;
        public string Name => Marshal.PtrToStringAnsi(_name) ?? $"SPIR-V id {Id}";
    }

    private const uint LocalSize = 17; // SpvExecutionModeLocalSize
    private const uint MslVersion = 0x8000000 | 17; // SPVC_COMPILER_OPTION_MSL_VERSION
    private const uint MslDecorationBinding = 0x8000000 | 49; // SPVC_COMPILER_OPTION_MSL_ENABLE_DECORATION_BINDING

    private readonly IntPtr _context;
    private readonly IntPtr _compiler;
    private readonly IntPtr _resources;
    private readonly string _entryPoint;
    private readonly ExecutionModel _model;

    internal MetalSpirvCross(byte[] spirv, string entryPoint, ExecutionModel model)
    {
        if (spirv.Length < 20 || spirv.Length % 4 != 0)
            throw new InvalidDataException("DXC did not produce a SPIR-V module.");

        _entryPoint = entryPoint;
        _model = model;
        if (spvc_context_create(out _context) != 0)
            throw new InvalidOperationException("Cannot create a SPIRV-Cross context.");

        try
        {
            Check(spvc_context_parse_spirv(_context, spirv, (UIntPtr)(uint)(spirv.Length / 4), out var parsed));
            // SPVC_BACKEND_MSL and SPVC_CAPTURE_MODE_TAKE_OWNERSHIP.
            Check(spvc_context_create_compiler(_context, 3, parsed, 1, out _compiler));
            Check(spvc_compiler_set_entry_point(_compiler, entryPoint, model));
            Check(spvc_compiler_create_shader_resources(_compiler, out _resources));
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    internal IEnumerable<Resource> Resources(ResourceType type)
    {
        Check(spvc_resources_get_resource_list_for_type(_resources, type, out var data, out var count));
        int length = checked((int)count.ToUInt64());
        int stride = Marshal.SizeOf<Resource>();
        for (int i = 0; i < length; i++)
            yield return Marshal.PtrToStructure<Resource>(IntPtr.Add(data, checked(i * stride)));
    }

    internal uint Get(Resource resource, Decoration decoration)
    {
        if (spvc_compiler_has_decoration(_compiler, resource.Id, decoration) == 0)
            throw new InvalidDataException($"{resource.Name}: missing SPIR-V {decoration} decoration.");
        return spvc_compiler_get_decoration(_compiler, resource.Id, decoration);
    }

    internal void Set(Resource resource, Decoration decoration, uint value)
        => spvc_compiler_set_decoration(_compiler, resource.Id, decoration, value);

    internal string Semantic(Resource resource)
    {
        var name = Marshal.PtrToStringAnsi(spvc_compiler_get_decoration_string(_compiler, resource.Id, Decoration.UserSemantic));
        if (string.IsNullOrEmpty(name)) throw new InvalidDataException($"{resource.Name}: missing HLSL semantic.");
        string semantic = name.ToUpperInvariant();
        string prefix = semantic.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9');
        var suffix = semantic.Substring(prefix.Length).TrimStart('0');
        return prefix + (suffix.Length == 0 ? "0" : suffix);
    }

    internal bool IsArray(Resource resource)
        => spvc_type_get_num_array_dimensions(spvc_compiler_get_type_handle(_compiler, resource.TypeId)) != 0;

    internal (uint X, uint Y, uint Z) GetThreadgroupSize() => (
        spvc_compiler_get_execution_mode_argument_by_index(_compiler, LocalSize, 0),
        spvc_compiler_get_execution_mode_argument_by_index(_compiler, LocalSize, 1),
        spvc_compiler_get_execution_mode_argument_by_index(_compiler, LocalSize, 2));

    internal (string Source, string EntryPoint) Compile()
    {
        Check(spvc_compiler_create_compiler_options(_compiler, out var options));
        Check(spvc_compiler_options_set_uint(options, MslVersion, MetalShaderAbi.MslVersion));
        Check(spvc_compiler_options_set_bool(options, MslDecorationBinding, 1));
        Check(spvc_compiler_install_compiler_options(_compiler, options));
        Check(spvc_compiler_compile(_compiler, out var source));
        if (spvc_compiler_msl_needs_buffer_size_buffer(_compiler) != 0)
            throw new NotSupportedException("Metal shaders cannot query a structured buffer's length.");

        return (Marshal.PtrToStringAnsi(source)!,
            Marshal.PtrToStringAnsi(spvc_compiler_get_cleansed_entry_point_name(_compiler, _entryPoint, _model))!);
    }

    private void Check(int result)
    {
        if (result != 0)
            throw new InvalidOperationException($"SPIRV-Cross ({result}): {Marshal.PtrToStringAnsi(spvc_context_get_last_error_string(_context))}");
    }

    public void Dispose() => spvc_context_destroy(_context);

    private const string Library = "libspirv-cross-c-shared.dylib";

    internal static void LoadLibrary(string path) => NativeLibraryResolver.Load(path);

    // This task assembly targets netstandard2.0, while MSBuild hosts it on .NET.
    // Resolve NativeLibrary through the host so an SDK path can be passed explicitly.
    private static class NativeLibraryResolver
    {
        private delegate IntPtr Resolve(string name, Assembly assembly, DllImportSearchPath? searchPath);
        private delegate IntPtr LoadNative(string path);
        private static readonly object Gate = new();
        private static IntPtr _library;
        private static string? _path;

        public static void Load(string path)
        {
            lock (Gate)
            {
                if (_library != IntPtr.Zero)
                {
                    if (_path != path) throw new InvalidOperationException($"MSBuild already loaded SPIRV-Cross from '{_path}'. Restart the build host to use '{path}'.");
                    return;
                }

                var nativeLibrary = typeof(object).Assembly.GetType("System.Runtime.InteropServices.NativeLibrary", throwOnError: true)!;
                var load = (LoadNative)nativeLibrary.GetMethod("Load", [typeof(string)])!.CreateDelegate(typeof(LoadNative));
                var setter = nativeLibrary.GetMethod("SetDllImportResolver")!;
                Resolve resolve = (name, _, _) => name == Library ? _library : IntPtr.Zero;
                var resolver = Delegate.CreateDelegate(setter.GetParameters()[1].ParameterType, resolve.Target, resolve.Method);
                _library = load(path);
                _path = path;
                setter.Invoke(null, [typeof(MetalSpirvCross).Assembly, resolver]);
            }
        }
    }

    [DllImport(Library)] private static extern int spvc_context_create(out IntPtr context);
    [DllImport(Library)] private static extern void spvc_context_destroy(IntPtr context);
    [DllImport(Library)] private static extern IntPtr spvc_context_get_last_error_string(IntPtr context);
    [DllImport(Library)] private static extern int spvc_context_parse_spirv(IntPtr context, byte[] words, UIntPtr wordCount, out IntPtr parsed);
    [DllImport(Library)] private static extern int spvc_context_create_compiler(IntPtr context, int backend, IntPtr parsed, int mode, out IntPtr compiler);
    [DllImport(Library)] private static extern int spvc_compiler_set_entry_point(IntPtr compiler, string name, ExecutionModel model);
    [DllImport(Library)] private static extern IntPtr spvc_compiler_get_cleansed_entry_point_name(IntPtr compiler, string name, ExecutionModel model);
    [DllImport(Library)] private static extern int spvc_compiler_create_shader_resources(IntPtr compiler, out IntPtr resources);
    [DllImport(Library)] private static extern int spvc_resources_get_resource_list_for_type(IntPtr resources, ResourceType type, out IntPtr list, out UIntPtr count);
    [DllImport(Library)] private static extern byte spvc_compiler_has_decoration(IntPtr compiler, uint id, Decoration decoration);
    [DllImport(Library)] private static extern uint spvc_compiler_get_decoration(IntPtr compiler, uint id, Decoration decoration);
    [DllImport(Library)] private static extern IntPtr spvc_compiler_get_decoration_string(IntPtr compiler, uint id, Decoration decoration);
    [DllImport(Library)] private static extern void spvc_compiler_set_decoration(IntPtr compiler, uint id, Decoration decoration, uint value);
    [DllImport(Library)] private static extern IntPtr spvc_compiler_get_type_handle(IntPtr compiler, uint id);
    [DllImport(Library)] private static extern uint spvc_type_get_num_array_dimensions(IntPtr type);
    [DllImport(Library)] private static extern uint spvc_compiler_get_execution_mode_argument_by_index(IntPtr compiler, uint mode, uint index);
    [DllImport(Library)] private static extern int spvc_compiler_create_compiler_options(IntPtr compiler, out IntPtr options);
    [DllImport(Library)] private static extern int spvc_compiler_options_set_uint(IntPtr options, uint option, uint value);
    [DllImport(Library)] private static extern int spvc_compiler_options_set_bool(IntPtr options, uint option, byte value);
    [DllImport(Library)] private static extern int spvc_compiler_install_compiler_options(IntPtr compiler, IntPtr options);
    [DllImport(Library)] private static extern int spvc_compiler_compile(IntPtr compiler, out IntPtr source);
    [DllImport(Library)] private static extern byte spvc_compiler_msl_needs_buffer_size_buffer(IntPtr compiler);
}
