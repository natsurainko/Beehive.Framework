using Beehive.Framework.SourceGenerator.Shared.Models;

namespace Beehive.Framework.SourceGenerator.Shared.Graph;

/// <summary>
/// A contiguous descriptor range belonging to a single binding type.
/// Resources keep their binding order; <see cref="Count"/> is derived from them.
/// </summary>
public sealed class DescriptorTableRange(ShaderBindingType bindingType, int rangeBaseRegister)
{
    public ShaderBindingType BindingType { get; } = bindingType;

    public int RangeBaseRegister { get; } = rangeBaseRegister;

    public List<string> Resources { get; } = [];

    public int Count => Resources.Count;
}

/// <summary>
/// A root signature parameter. Root descriptors use <see cref="RootDescriptor"/>,
/// while the merged descriptor table uses <see cref="TableRange"/>.
/// </summary>
public sealed class DescriptorParameter
{
    public int ParameterIndex { get; set; }

    public string? BaseResource { get; set; }

    public ShaderStage[] ShaderStages { get; set; } = [];

    public (ShaderBindingType BindingType, int RootBaseRegister)? RootDescriptor { get; set; }

    public List<DescriptorTableRange> TableRange { get; } = [];
}

/// <summary>
/// Pass-wide descriptor layout shared by the C# root-signature emitter and the HLSL binding emitter.
/// </summary>
/// <remarks>
/// Per binding type, root descriptors always occupy the first registers and table descriptors follow:
/// root: 0 .. R-1, table: R .. R+T-1. Samplers are not part of the descriptor heap and are therefore
/// excluded from this layout.
/// </remarks>
public sealed class DescriptorLayout
{
    private DescriptorLayout(DescriptorParameter[] rootParameters, DescriptorParameter tableParameter)
    {
        RootParameters = rootParameters;
        TableParameter = tableParameter;
    }

    public IReadOnlyList<DescriptorParameter> RootParameters { get; }

    public DescriptorParameter TableParameter { get; }

    public int ParameterCount => RootParameters.Count + (TableParameter.TableRange.Count > 0 ? 1 : 0);

    public static DescriptorLayout Build(RenderPassModel model)
    {
        List<(ShaderBindingType, string)> orderedBindings = [];
        HashSet<(ShaderBindingType, string)> seenBindings = [];
        HashSet<(ShaderBindingType, string)> rootBindings = [];
        Dictionary<(ShaderBindingType, string), HashSet<ShaderStage>> bindingStages = [];

        foreach (var stageModel in model.Shaders.Items)
        {
            if (stageModel.Bindings is null) continue;
            foreach (var bindingModel in stageModel.Bindings.Items)
            {
                if (bindingModel.BindingType == ShaderBindingType.Sampler) continue;

                var key = (bindingModel.BindingType, bindingModel.Resource);
                if (seenBindings.Add(key)) orderedBindings.Add(key);

                if (bindingStages.TryGetValue(key, out HashSet<ShaderStage>? stages))
                    stages.Add(stageModel.Stage);
                else
                    bindingStages.Add(key, [stageModel.Stage]);

                // ConstantBuffer has multi-frame buffering, so it can't be put into a static DescriptorTable.
                if (bindingModel.BindingType == ShaderBindingType.ConstantBuffer) rootBindings.Add(key);
            }
        }

        ShaderBindingType[] allBindingTypes = (ShaderBindingType[])Enum.GetValues(typeof(ShaderBindingType));

        // Root descriptors always occupy the first registers of their type; table descriptors follow:
        // root: 0 .. R-1, table: R .. R+T-1.
        Dictionary<ShaderBindingType, int> rootBindingCounts = allBindingTypes.ToDictionary(k => k, _ => 0);
        foreach (var key in orderedBindings)
        {
            if (rootBindings.Contains(key))
                rootBindingCounts[key.Item1]++;
        }

        Dictionary<ShaderBindingType, int> rootRegisterSlots = allBindingTypes.ToDictionary(k => k, _ => 0);

        List<DescriptorParameter> rootParameters = [];
        DescriptorParameter tableParameter = new();
        HashSet<ShaderStage> tableStages = [];

        foreach (var key in orderedBindings)
        {
            ShaderBindingType bindingType = key.Item1;
            string resourceName = key.Item2;

            if (rootBindings.Contains(key))
            {
                int rootRegister = rootRegisterSlots[bindingType]++;

                rootParameters.Add(new DescriptorParameter
                {
                    ParameterIndex = rootParameters.Count,
                    BaseResource = resourceName,
                    ShaderStages = [.. bindingStages[key]],
                    RootDescriptor = (bindingType, rootRegister)
                });
                continue;
            }

            int tableBaseRegister = rootBindingCounts[bindingType];

            foreach (var stage in bindingStages[key])
                tableStages.Add(stage);

            DescriptorTableRange? range = null;
            foreach (var tableRange in tableParameter.TableRange)
            {
                if (tableRange.BindingType == bindingType)
                {
                    range = tableRange;
                    break;
                }
            }

            if (range == null)
            {
                range = new DescriptorTableRange(bindingType, tableBaseRegister);
                tableParameter.TableRange.Add(range);
            }

            range.Resources.Add(resourceName);
        }

        tableParameter.ShaderStages = [.. tableStages];
        tableParameter.ParameterIndex = rootParameters.Count;

        return new DescriptorLayout([.. rootParameters], tableParameter);
    }

    public bool TryGetRegister(ShaderBindingType bindingType, string resource, out int register)
    {
        foreach (var parameter in RootParameters)
        {
            if (parameter.RootDescriptor is not { } rootDescriptor) continue;
            if (rootDescriptor.BindingType != bindingType) continue;
            if (parameter.BaseResource != resource) continue;

            register = rootDescriptor.RootBaseRegister;
            return true;
        }

        foreach (var range in TableParameter.TableRange)
        {
            if (range.BindingType != bindingType) continue;

            int index = range.Resources.IndexOf(resource);
            if (index < 0) continue;

            register = range.RangeBaseRegister + index;
            return true;
        }

        register = -1;
        return false;
    }
}
