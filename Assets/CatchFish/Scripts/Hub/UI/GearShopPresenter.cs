using System;
using System.Linq;
using VContainer.Unity;

/// <summary>Browses gear without changing the loadout until the player confirms a purchase or selection.</summary>
public class GearShopPresenter : IStartable, IDisposable
{
    private readonly GearShopView _view;
    private readonly UpgradeService _upgrades;
    private readonly ResourceService _resources;
    private EquipmentItem[] _shelf;
    private int _selected;
    private bool _saving;
    private bool _failed;

    public GearShopPresenter(GearShopView view, UpgradeService upgrades, ResourceService resources)
    {
        _view = view;
        _upgrades = upgrades;
        _resources = resources;
    }

    public void Start()
    {
        _view.CategorySelected += SelectShelf;
        _view.ItemSelected += Select;
        _view.Browsed += Browse;
        _view.ActionClicked += OnAction;
        _resources.Changed += Refresh;
        SelectShelf(0);
    }

    public void Dispose()
    {
        _view.CategorySelected -= SelectShelf;
        _view.ItemSelected -= Select;
        _view.Browsed -= Browse;
        _view.ActionClicked -= OnAction;
        _resources.Changed -= Refresh;
    }

    private void SelectShelf(int index)
    {
        var slot = EquipmentSlots.All[index];
        _shelf = EquipmentCatalog.Items.Where(item => item.Slot == slot).ToArray();
        _view.ShowShelf(index, _shelf.Length);
        Select(Array.IndexOf(_shelf, _upgrades.Gear.Get(slot)));
    }

    private void Browse(int delta) => Select((_selected + _shelf.Length + delta) % _shelf.Length);

    private void Select(int index)
    {
        _selected = index;
        _failed = false;
        Refresh();
    }

    private async void OnAction()
    {
        var item = _shelf[_selected];
        if (_saving || !_upgrades.CanEquip(item))
        {
            return;
        }

        _saving = true;
        _failed = !await _upgrades.TryEquipAsync(item);
        _saving = false;
        Refresh();
    }

    private void Refresh()
    {
        var selected = _shelf[_selected];
        var gear = _upgrades.Gear;
        var current = gear.Get(selected.Slot);
        for (var i = 0; i < _shelf.Length; i++)
        {
            var item = _shelf[i];
            var tag = current == item ? "IN USE" : gear.Owns(item.Id) ? "OWNED" : $"{item.Price} DR";
            _view.ShowItem(i, item.Id, tag, i == _selected);
        }

        var owned = gear.Owns(selected.Id);
        var cash = _resources.Get(ResourceIds.DirtyRubles);
        var text = current == selected ? "Equipped" : owned ? "Equip" : cash < selected.Price ?
            $"Need {selected.Price - cash} more DR" : $"Buy & equip   /   {selected.Price} DR";
        var comparison = current == selected ? "Currently equipped" : $"Equipped: {current.Title}\n{Stats(current)}";
        _view.ShowDetails(selected, Stats(selected), _failed ? "Could not save. Try again." : comparison,
            cash, text, !_saving && _upgrades.CanEquip(selected));
    }

    private static string Stats(EquipmentItem item)
    {
        switch (item.Slot)
        {
            case EquipmentSlots.Gun:
                if (!item.Automatic) return $"{item.Damage} dmg   /   Perfect accuracy   /   No tap cooldown";
                var accuracy = item.MaxSpread < 1f ? "Medium" : "Low";
                return $"{item.Damage} dmg   /   {item.ShotsPerSecond} shots/s   /   {accuracy} accuracy   /   Auto";
            case EquipmentSlots.Rod: return $"Steering speed: {item.Value * 100f:0}%";
            case EquipmentSlots.Line: return $"Maximum depth: {item.Value:0} m";
            case EquipmentSlots.Drill: return item.Value == 0 ? "Dodge fish to dive deeper" :
                $"{item.Value:0} s of fuel per run   /   {HookTools.DrillSpeed:0} m/s   /   No payout";
            case EquipmentSlots.Fan: return item.Value == 0 ? "No second chance" : "Automatic   /   One second chance per run";
            default: return $"Launch height: {item.Value * 100f:0}%";
        }
    }
}
