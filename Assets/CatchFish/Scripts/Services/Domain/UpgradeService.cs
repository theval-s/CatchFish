using System.Threading.Tasks;

/// <summary>The shop buys and equips an item in a single transaction.</summary>
public class UpgradeService
{
    private readonly IApiClient _api;
    private readonly ConfigService _config;
    private readonly ProfileSyncService _profile;

    public UpgradeService(IApiClient api, ConfigService config, ProfileSyncService profile)
    {
        _api = api;
        _config = config;
        _profile = profile;
    }

    public EquipmentState Gear => _profile.State.Equipment;

    public bool CanEquip(EquipmentItem item) => _config.IsShopEnabled && Gear.Get(item.Slot) != item &&
        (Gear.Owns(item.Id) || _profile.State.Player.DirtyRubles >= item.Price);

    public Task<bool> TryEquipAsync(EquipmentItem item) =>
        CanEquip(item) ? _profile.TryApplyAsync(_api.BuyGearAsync(item.Id)) : Task.FromResult(false);
}
