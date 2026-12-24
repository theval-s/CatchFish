using System.Collections.Generic;
using System.Threading.Tasks;

/// <summary>
/// The gem shop: packs of resources the player buys with gems. The server checks and conducts the
/// purchase; this mirrors its rule in <see cref="CanBuy"/> to grey out what the player can't afford.
/// </summary>
public class ShopService
{
    private readonly IApiClient _api;
    private readonly ConfigService _config;
    private readonly ProfileSyncService _profile;
    private readonly ResourceService _resources;

    public ShopService(IApiClient api, ConfigService config, ProfileSyncService profile, ResourceService resources)
    {
        _api = api;
        _config = config;
        _profile = profile;
        _resources = resources;
    }

    /// <summary>All packs from the config, in the order the shop shows them.</summary>
    public IReadOnlyList<ShopPack> Packs => _config.Config.Shop;

    /// <summary>The server's rule for buying a pack: the feature is on, the pack exists and the gems cover it.</summary>
    public bool CanBuy(string packId)
    {
        if (!_config.IsShopEnabled)
        {
            return false;
        }

        var pack = _config.GetShopPack(packId);
        return pack != null && _resources.Has(ResourceIds.Gems, pack.Gems);
    }

    public async Task<bool> TryBuyAsync(string packId)
    {
        if (!CanBuy(packId) || !await _profile.TryApplyAsync(_api.BuyShopPackAsync(packId)))
        {
            return false;
        }

        return true;
    }
}
