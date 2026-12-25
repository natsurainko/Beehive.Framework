using Silk.NET.Direct3D12;

namespace Beehive.Framework.Direct3D12.Helpers;

public static class D3D12ResourceBarrier
{
    public static unsafe ResourceBarrier Transition(ID3D12Resource* resource, ResourceStates stateBefore,
        ResourceStates stateAfter, uint subresource = D3D12.ResourceBarrierAllSubresources) => new()
    {
        Type = ResourceBarrierType.Transition,
        Flags = ResourceBarrierFlags.None,
        Anonymous = new ResourceBarrierUnion
        {
            Transition = new ResourceTransitionBarrier
            {
                PResource = resource,
                Subresource = subresource,
                StateBefore = stateBefore,
                StateAfter = stateAfter
            }
        }
    };

    public static unsafe ResourceBarrier UnorderedAccess(ID3D12Resource* resource) => new()
    {
        Type = ResourceBarrierType.Uav,
        Flags = ResourceBarrierFlags.None,
        Anonymous = new ResourceBarrierUnion
        {
            UAV = new ResourceUavBarrier { PResource = resource }
        }
    };
}
