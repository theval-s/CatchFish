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
    [Tooltip("Scale this scene layer to the sprite's pixel dimensions, growing upwards from its original floor position.")]
    [SerializeField] private bool sizeWithSprite;

    private HomeSkinCatalog _skins;
    private HomeApartmentVisuals _apartmentVisuals;
    private Vector2 _baseAnchorMin;
    private Vector2 _baseAnchorMax;
    private Vector2 _baseSpriteSize;

    public string ObjectId => objectId;

    public event Action Clicked;

    public void SetSkin(HomeSkinCatalog skins, string id)
    {
        _skins = skins;
        objectId = id;
        _apartmentVisuals = GetComponent<HomeApartmentVisuals>();
        if (sizeWithSprite && _baseSpriteSize == Vector2.zero && picture.sprite != null)
        {
            _baseAnchorMin = picture.rectTransform.anchorMin;
            _baseAnchorMax = picture.rectTransform.anchorMax;
            _baseSpriteSize = picture.sprite.rect.size;
        }
    }

    public void Show(string title, string levelLine, int level)
    {
        if (nameText != null)
        {
            nameText.text = title;
        }
        if (levelText != null)
        {
            levelText.text = levelLine;
        }
        if (_skins != null)
        {
            picture.sprite = _skins.GetSprite(objectId, level);
            picture.color = _skins.GetColor(objectId);
            ResizeSpriteLayer();
            // Transparent pixels must not steal clicks from other layers.
            if (picture.raycastTarget && picture.sprite != null && picture.sprite.texture.isReadable)
            {
                picture.alphaHitTestMinimumThreshold = 0.15f;
            }
        }
        if (_apartmentVisuals != null)
        {
            _apartmentVisuals.ShowLevel(level);
        }
    }

    private void ResizeSpriteLayer()
    {
        if (!sizeWithSprite || _baseSpriteSize == Vector2.zero || picture.sprite == null)
        {
            return;
        }

        var size = picture.sprite.rect.size;
        var ratio = new Vector2(size.x / _baseSpriteSize.x, size.y / _baseSpriteSize.y);
        var extra = Vector2.Scale(_baseAnchorMax - _baseAnchorMin, ratio - Vector2.one);
        // Keep the layer centered horizontally and the feet at the original floor height.
        picture.rectTransform.anchorMin = _baseAnchorMin - new Vector2(extra.x * 0.5f, 0f);
        picture.rectTransform.anchorMax = _baseAnchorMax + new Vector2(extra.x * 0.5f, extra.y);
    }

    // Button OnClick
    public void Click() => Clicked?.Invoke();
}
