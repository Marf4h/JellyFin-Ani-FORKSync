// Modified by Marf4h (JellyFin-Ani-FORKSync) on 2026-12-29 (GPL-3.0-only)
using jellyfin_ani_sync.Helpers;
using MediaBrowser.Controller;
using MediaBrowser.Controller.Plugins;
using Microsoft.Extensions.DependencyInjection;

namespace jellyfin_ani_sync;

public class PluginServiceRegistrator : IPluginServiceRegistrator
{
    public void RegisterServices(IServiceCollection serviceCollection, IServerApplicationHost applicationHost)
    {
        serviceCollection.AddHostedService<SessionServerEntry>();
        serviceCollection.AddHostedService<UserDataServerEntry>();
        serviceCollection.AddHostedService<FileTransformationHostedService>();
    }
}
