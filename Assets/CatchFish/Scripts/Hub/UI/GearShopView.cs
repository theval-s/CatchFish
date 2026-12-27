using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Display case, category tabs, selection strip and price ticket in the equipment shop.</summary>
public class GearShopView : MonoBehaviour
{
    [SerializeField] private EquipmentArt art;
    [SerializeField] private Image illustration;
    [SerializeField] private Image[] tabs;
    [SerializeField] private Image[] frames;
    [SerializeField] private Image[] icons;
    [SerializeField] private TMP_Text[] tags;
    [SerializeField] private TMP_Text title;
    [SerializeField] private TMP_Text description;
    [SerializeField] private TMP_Text statistics;
    [SerializeField] private TMP_Text comparison;
    [SerializeField] private TMP_Text balance;
    [SerializeField] private TMP_Text actionLabel;
    [SerializeField] private Button action;

    private static readonly Color Selected = new Color32(239, 177, 80, 255);
    private static readonly Color Normal = new Color32(49, 80, 82, 255);
    private static readonly Color Ink = new Color32(35, 35, 57, 255);

    public event Action<int> CategorySelected;
    public event Action<int> ItemSelected;
    public event Action<int> Browsed;
    public event Action ActionClicked;

    public void ShowShelf(int category, int count)
    {
        for (var i = 0; i < tabs.Length; i++)
        {
            tabs[i].color = i == category ? Selected : Normal;
            tabs[i].GetComponentInChildren<TMP_Text>(true).color = i == category ? Ink : Color.white;
        }

        for (var i = 0; i < frames.Length; i++)
        {
            frames[i].gameObject.SetActive(i < count);
        }
    }

    public void ShowItem(int index, string id, string tag, bool selected)
    {
        icons[index].sprite = art.Get(id);
        frames[index].color = selected ? Selected : Normal;
        tags[index].color = selected ? Ink : Color.white;
        tags[index].text = tag;
    }

    public void ShowDetails(EquipmentItem item, string stats, string current, int cash, string label, bool enabledAction)
    {
        illustration.sprite = art.Get(item.Id);
        // All seven spools share a canvas so their increasing size survives aspect fitting.
        illustration.rectTransform.localScale = Vector3.one * (item.Slot == EquipmentSlots.Line ? 1.15f : 1f);
        title.text = item.Title;
        description.text = item.Description;
        statistics.text = stats;
        comparison.text = current;
        balance.text = $"{NumberFormat.Short(cash)} DR";
        actionLabel.text = label;
        action.interactable = enabledAction;
    }

    public void SelectShelf(int index) => CategorySelected?.Invoke(index);
    public void SelectItem(int index) => ItemSelected?.Invoke(index);
    public void Browse(int delta) => Browsed?.Invoke(delta);
    public void BuyOrEquip() => ActionClicked?.Invoke();
}
