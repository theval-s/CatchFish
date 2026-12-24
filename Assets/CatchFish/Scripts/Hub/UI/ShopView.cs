using UnityEngine;
using UnityEngine.UI;

/// <summary>The gem shop: a transparent button over the gems counter in the currency bar opens the popup.</summary>
public class ShopView : MonoBehaviour
{
    [SerializeField] private Button openButton;
    [SerializeField] private GameObject popup;
    [SerializeField] private ShopPackItemView itemPrefab;
    [SerializeField] private Transform itemContainer;

    private void Awake() => Close();

    public ShopPackItemView AddItem() => Instantiate(itemPrefab, itemContainer);

    public void SetOpenInteractable(bool interactable) => openButton.interactable = interactable;

    // Button OnClick methods below.

    public void Open() => popup.SetActive(true);

    public void Close() => popup.SetActive(false);
}
