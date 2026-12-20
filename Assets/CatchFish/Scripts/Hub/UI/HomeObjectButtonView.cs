using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>A clickable home object layer or fallback card. Clicking opens its upgrade popup.</summary>
public class HomeObjectButtonView : MonoBehaviour
{
    [SerializeField] private Image picture;
    [SerializeField] private TMP_Text nameText;
    [SerializeField] private TMP_Text levelText;
    [SerializeField] private string objectId;

    private HomeSkinCatalog _skins;
    private HomeApartmentVisuals _apartmentVisuals;

    public string ObjectId => objectId;

    public event Action Clicked;

    public void SetSkin(HomeSkinCatalog skins, string id)
    {
        _skins = skins;
        objectId = id;
        _apartmentVisuals = GetComponent<HomeApartmentVisuals>();
    }

    public void Show(string title, string levelLine, int level)
    {
        if (nameText != null)
            nameText.text = title;
        if (levelText != null)
            levelText.text = levelLine;
        if (_skins != null)
        {
            picture.sprite = _skins.GetSprite(objectId, level);
            picture.color = _skins.GetColor(objectId);
            // Transparent pixels must not steal clicks from other layers.
            if (picture.raycastTarget && picture.sprite != null && picture.sprite.texture.isReadable)
                picture.alphaHitTestMinimumThreshold = 0.15f;
        }
        if (_apartmentVisuals != null)
            _apartmentVisuals.ShowLevel(level);
    }

    // Button OnClick
    public void Click() => Clicked?.Invoke();
}
