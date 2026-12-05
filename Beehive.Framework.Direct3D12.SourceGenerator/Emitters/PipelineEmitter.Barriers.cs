using System.Collections.Immutable;
using Beehive.Framework.SourceGenerator.Shared.Graph;
using Beehive.Framework.SourceGenerator.Shared.Models;
using Nrk.SourceGenerator.Common.Extensions;

namespace Beehive.Framework.Direct3D12.SourceGenerator.Emitters;

public static partial class PipelineEmitter
{
    [Flags]
    private enum BarrierState
    {
        Common = 0,
        RenderTarget = 1 << 0,
        DepthWrite = 1 << 1,
        PixelShaderResource = 1 << 2,
        NonPixelShaderResource = 1 << 3,
        UnorderedAccess = 1 << 4
    }

    private const BarrierState ShaderResourceStates =
        BarrierState.PixelShaderResource | BarrierState.NonPixelShaderResource;

    private sealed class BarrierResource(string key, string expression)
    {
        public string Key { get; } = key;
        public string Expression { get; } = expression;
    }

    private sealed class BarrierTransition(BarrierResource resource, BarrierState stateBefore, BarrierState stateAfter)
    {
        public BarrierResource Resource { get; } = resource;
        public BarrierState StateBefore { get; } = stateBefore;
        public BarrierState StateAfter { get; } = stateAfter;
    }

    private sealed class PassBarrierPlan(string passId, ImmutableArray<BarrierTransition> barriers)
    {
        public string PassId { get; } = passId;
        public ImmutableArray<BarrierTransition> Barriers { get; } = barriers;
    }

    private static (ImmutableArray<PassBarrierPlan> Plans, ImmutableArray<BarrierTransition> NextFrameBarriers,
        ImmutableDictionary<string, ImmutableDictionary<string, BarrierState>> PassInitialStates,
        ImmutableDictionary<string, BarrierState> PipelineInitialStates) BuildBarrierPlans(
        ImmutableDictionary<string, RenderPassModel> definitions,
        ImmutableArray<RenderPassNode> nodes,
        ImmutableDictionary<string, RenderResourceModel> resourcesById)
    {
        Dictionary<string, IReadOnlyDictionary<string, ResourceReference>> lookups = new(StringComparer.Ordinal);
        Dictionary<string, RenderPassInstanceModel> instances = new(StringComparer.Ordinal);

        foreach (var node in nodes)
        {
            if (!definitions.TryGetValue(node.Id, out var definition)) continue;

            lookups[node.Id] = ResourceReference.BuildLookup(definition);
            instances[node.Id] = node.Pass;
        }

        // Local resources exported through outputs are addressable by their output property.
        Dictionary<(string PassId, string ResourceName), string> exportedOutputs = new();

        foreach (var node in nodes)
        {
            if (!definitions.TryGetValue(node.Id, out var definition)) continue;

            foreach (var output in definition.Outputs.Items)
            {
                if (!lookups[node.Id].TryGetValue(output.Resource, out var reference)) continue;
                if (!reference.IsResource) continue;
                if (reference.Kind is not (ResourceKind.Texture2D or ResourceKind.Texture2DArray)) continue;

                exportedOutputs[(node.Id, reference.Name)] = output.Name;
            }
        }

        Dictionary<string, BarrierResource?> owners = new(StringComparer.Ordinal);

        // Resolves a pass declaration to the resource that owns the underlying GPU resource.
        BarrierResource? ResolveOwner(string passId, string declarationName, HashSet<string> visited)
        {
            string cacheKey = $"{passId}/{declarationName}";
            if (owners.TryGetValue(cacheKey, out var cached)) return cached;
            if (!visited.Add(cacheKey)) return null;
            if (!definitions.TryGetValue(passId, out var definition)) return null;
            if (!lookups[passId].TryGetValue(declarationName, out var reference)) return null;

            BarrierResource? owner = null;

            if (reference.IsResource)
            {
                if (reference.Kind is ResourceKind.Texture2D or ResourceKind.Texture2DArray)
                {
                    // Only exported resources are addressable from the pipeline. A resource
                    // that is not exported references a member that is never generated, so
                    // the invariant violation surfaces as a compile error; the analyzer will
                    // require parameters that reference another pass to use exported outputs.
                    string expression = exportedOutputs.TryGetValue((passId, reference.Name), out string? outputName)
                        ? $"{passId.ToFieldName()}.{outputName}.GetResource()"
                        : $"{passId.ToFieldName()}.GetBarrierResource{reference.Name}().GetResource()";

                    owner = new BarrierResource($"pass:{passId}:{reference.Name}", expression);
                }
            }
            else if (instances.TryGetValue(passId, out var instance))
            {
                var binding = instance.Bindings.ResourceBindings.FirstOrDefault(item => item.Name == reference.Name);

                if (binding?.Resource is { } pipelineResource &&
                    resourcesById.TryGetValue(pipelineResource, out var resourceModel))
                {
                    owner = resourceModel switch
                    {
                        Texture2DResourceModel or Texture2DArrayResourceModel => new BarrierResource(
                            $"pipeline:{pipelineResource}",
                            $"{pipelineResource.ToFieldName()}.GetResource()"),
                        StructuredBufferResourceModel or RWStructuredBufferResourceModel => new BarrierResource(
                            $"pipeline:{pipelineResource}",
                            $"{pipelineResource.ToFieldName()}.GetRenderBuffer().GetResource()"),
                        _ => null
                    };
                }
                else if (binding is { SourcePass: { } sourcePass, Output: { } output })
                {
                    var sourceDefinition = definitions[sourcePass];
                    var sourceOutput = sourceDefinition.Outputs.Items.FirstOrDefault(item => item.Name == output);

                    if (sourceOutput is not null)
                        owner = ResolveOwner(sourcePass, sourceOutput.Resource, visited);
                }
            }

            owners[cacheKey] = owner;
            return owner;
        }

        Dictionary<string, Dictionary<string, BarrierState>> passStates = new(StringComparer.Ordinal);
        Dictionary<string, BarrierResource> barrierResources = new(StringComparer.Ordinal);

        // Collects the states each pass requires for the resources it uses.
        foreach (var node in nodes)
        {
            if (!definitions.TryGetValue(node.Id, out var definition)) continue;

            var states = new Dictionary<string, BarrierState>(StringComparer.Ordinal);
            passStates[node.Id] = states;

            void AddState(BarrierResource? resource, BarrierState state)
            {
                if (resource is null) return;

                barrierResources[resource.Key] = resource;

                if (states.TryGetValue(resource.Key, out var existing))
                {
                    if (existing == state) return;

                    if ((existing & ShaderResourceStates) != 0 && (state & ShaderResourceStates) != 0)
                    {
                        states[resource.Key] = existing | state;
                        return;
                    }

                    throw new InvalidOperationException(
                        $"Pass '{node.Id}' uses resource '{resource.Key}' in conflicting states {existing} and {state}.");
                }

                states[resource.Key] = state;
            }

            foreach (var target in definition.Targets.Items)
            {
                AddState(
                    ResolveOwner(node.Id, target.Resource, []),
                    target is ColorTargetModel ? BarrierState.RenderTarget : BarrierState.DepthWrite);
            }

            foreach (var stage in definition.Shaders.Items)
            {
                if (stage.Bindings is null) continue;

                foreach (var binding in stage.Bindings.Items)
                {
                    BarrierState state = binding.BindingType switch
                    {
                        ShaderBindingType.ShaderResource => stage.Stage == ShaderStage.Pixel
                            ? BarrierState.PixelShaderResource
                            : BarrierState.NonPixelShaderResource,
                        ShaderBindingType.UnorderedAccess => BarrierState.UnorderedAccess,
                        _ => BarrierState.Common
                    };

                    if (state == BarrierState.Common) continue;

                    AddState(ResolveOwner(node.Id, binding.Resource, []), state);
                }
            }
        }

        // The state of the first use of each resource; the frame ends by returning to it,
        // so the next frame starts in the state its first pass needs.
        Dictionary<string, BarrierState> firstStates = new(StringComparer.Ordinal);

        foreach (var node in nodes)
        {
            if (!passStates.TryGetValue(node.Id, out var states)) continue;

            foreach (var pair in states)
            {
                if (!firstStates.ContainsKey(pair.Key))
                    firstStates[pair.Key] = pair.Value;
            }
        }

        // Builds the per-pass transition slices and the final slice that prepares the next frame.
        Dictionary<string, BarrierState> currentStates = new(StringComparer.Ordinal);
        List<PassBarrierPlan> plans = [];
        List<BarrierTransition> nextFrameBarriers = [];

        foreach (var node in nodes)
        {
            List<BarrierTransition> transitions = [];

            if (passStates.TryGetValue(node.Id, out var states))
            {
                foreach (var pair in states)
                {
                    if (!barrierResources.TryGetValue(pair.Key, out var resource)) continue;

                    BarrierState stateBefore = currentStates.TryGetValue(pair.Key, out var value)
                        ? value
                        : BarrierState.Common;

                    if (stateBefore == pair.Value) continue;

                    // D3D12 implicitly promotes resources from COMMON on first use.
                    if (stateBefore != BarrierState.Common)
                        transitions.Add(new BarrierTransition(resource, stateBefore, pair.Value));

                    currentStates[pair.Key] = pair.Value;
                }
            }

            plans.Add(new PassBarrierPlan(node.Id, [.. transitions]));
        }

        foreach (var pair in currentStates)
        {
            if (!barrierResources.TryGetValue(pair.Key, out var resource)) continue;

            BarrierState nextState = firstStates.TryGetValue(pair.Key, out var firstState)
                ? firstState
                : BarrierState.Common;

            if (pair.Value == nextState) continue;

            nextFrameBarriers.Add(new BarrierTransition(resource, pair.Value, nextState));
        }

        // Local textures are created directly in the state their first use requires, so the
        // first use (including clears, which are not implicitly promoted) is valid.
        var initialStates = ImmutableDictionary.CreateBuilder<string, ImmutableDictionary<string, BarrierState>>(StringComparer.Ordinal);

        foreach (var node in nodes)
        {
            if (!definitions.TryGetValue(node.Id, out var definition)) continue;

            var passStatesBuilder = ImmutableDictionary.CreateBuilder<string, BarrierState>(StringComparer.Ordinal);

            foreach (var resource in definition.Resources.Items)
            {
                if (resource is not (Texture2DResourceModel or Texture2DArrayResourceModel)) continue;

                BarrierState state = firstStates.TryGetValue($"pass:{node.Id}:{resource.Id}", out var firstState)
                    ? firstState
                    : BarrierState.Common;

                passStatesBuilder[resource.Id] = state;
            }

            initialStates[node.Id] = passStatesBuilder.ToImmutable();
        }

        // Pipeline textures are created in the state their first use requires as well.
        var pipelineInitialStates = ImmutableDictionary.CreateBuilder<string, BarrierState>(StringComparer.Ordinal);

        foreach (var resource in resourcesById.Values)
        {
            if (resource is not (Texture2DResourceModel or Texture2DArrayResourceModel)) continue;

            pipelineInitialStates[resource.Id] = firstStates.TryGetValue($"pipeline:{resource.Id}", out var state)
                ? state
                : BarrierState.Common;
        }

        return ([.. plans], [.. nextFrameBarriers], initialStates.ToImmutable(), pipelineInitialStates.ToImmutable());
    }

    private static string FormatBarrierState(BarrierState state)
    {
        if (state == BarrierState.Common)
            return "ResourceStates.Common";

        List<string> parts = [];

        if ((state & BarrierState.RenderTarget) != 0) parts.Add("ResourceStates.RenderTarget");
        if ((state & BarrierState.DepthWrite) != 0) parts.Add("ResourceStates.DepthWrite");
        if ((state & BarrierState.PixelShaderResource) != 0) parts.Add("ResourceStates.PixelShaderResource");
        if ((state & BarrierState.NonPixelShaderResource) != 0) parts.Add("ResourceStates.NonPixelShaderResource");
        if ((state & BarrierState.UnorderedAccess) != 0) parts.Add("ResourceStates.UnorderedAccess");

        return string.Join(" | ", parts);
    }

    private static string BuildBarrierAssignment(int index, BarrierTransition transition) =>
        $"_passBarriers[{index}] = D3D12ResourceBarrier.Transition({transition.Resource.Expression}, " +
        $"{FormatBarrierState(transition.StateBefore)}, {FormatBarrierState(transition.StateAfter)});";
}
