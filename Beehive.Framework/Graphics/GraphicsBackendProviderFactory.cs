using Beehive.Framework.Hosting;

namespace Beehive.Framework.Graphics;

public sealed class GraphicsBackendProviderFactory(IEnumerable<IGraphicsBackendProvider> backendProviders, GameApplicationOptions applicationOptions)
{
    public IGraphicsBackendProvider GetBackendProvider()
    {
        var matches = backendProviders
            .Where(provider => provider.Backend == applicationOptions.GraphicsBackend)
            .ToArray();
        
        switch (matches.Length)
        {
            case 0:
                throw new InvalidOperationException($"No graphics backend provider is registered for '{applicationOptions.GraphicsBackend}'.");
            case > 1:
                throw new InvalidOperationException($"Multiple graphics backend providers are registered for '{applicationOptions.GraphicsBackend}'.");
        }

        return matches[0];
    }
}
