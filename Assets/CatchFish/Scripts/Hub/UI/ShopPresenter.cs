using System;
using System.Collections.Generic;
using VContainer.Unity;

/// <summary>Fills the gem shop from the config and buys packs with gems.</summary>
public class ShopPresenter : IStartable, IDisposable
{
    private readonly ShopView _view;
    private readonly ConfigService _config;
    private readonly ShopService _shop;
    private readonly ResourceService _resources;
    private readonly FishingService _fishing;
    private readonly Dictionary<string, ShopPackItemView> _items = new Dictionary<string, ShopPackItemView>();

    public ShopPresenter(ShopView view, ConfigService config, ShopService shop, ResourceService resources,
        FishingService fishing)
    {
        _view = view;
        _config = config;
        _shop = shop;
        _resources = resources;
        _fishing = fishing;
    }

    public void Start()
    {
        // Not in the view's Awake: the popup is the view's own object, so Awake would run on the first Open and close it again.
        _view.Close();

        // Before the first run the hub offers nothing but fishing, and a turned-off shop stays hidden.
        var open = _config.IsShopEnabled && !_fishing.IsFirstRun;
        _view.SetOpenInteractable(open);
        if (!open)
        {
            return;
        }

        foreach (var pack in _shop.Packs)
        {
            var packId = pack.Id;
            var item = _view.AddItem();
            item.BuyClicked += () => _ = _shop.TryBuyAsync(packId);
            _items[packId] = item;
        }

        _resources.Changed += Refresh;
        Refresh();
    }

    public void Dispose() => _resources.Changed -= Refresh;

    private void Refresh()
    {
        foreach (var pair in _items)
        {
            var packId = pair.Key;
            var pack = _config.GetShopPack(packId);
            var price = ResourceNames.Price(pack.Rewards, _config);
            pair.Value.Show($"{pack.Title}: {price} for {pack.Gems} gems", _shop.CanBuy(packId));
        }
    }
}
