using VContainer;
using VContainer.Unity;

/// <summary>DI scope of the Bootstrap scene: only runs <see cref="BootstrapFlow"/>.</summary>
public class BootstrapScope : LifetimeScope
{
    protected override void Configure(IContainerBuilder builder)
    {
#if UNITY_EDITOR
        if (OfflinePreview.Mode != PreviewMode.None)
        {
            builder.RegisterEntryPoint<OfflinePreview>();
            return;
        }
#endif
        builder.RegisterEntryPoint<BootstrapFlow>();
    }
}
