using UnityEngine;
using UnityEngine.UI;

/// <summary>Links the scene's individual apartment layers to home objects from the game config.</summary>
public class HomeView : MonoBehaviour
{
    [SerializeField] private HomeObjectButtonView itemPrefab;
    [SerializeField] private Transform itemContainer;
    [SerializeField] private HomeSkinCatalog skins;
    [SerializeField] private Button fishermanButton;
    [SerializeField] private Button couchButton;

    private void Awake()
    {
        SetSilhouetteHitTest(fishermanButton);
        SetSilhouetteHitTest(couchButton);
    }

    private static void SetSilhouetteHitTest(Button button)
    {
        if (button != null && button.targetGraphic is Image image &&
            image.sprite != null && image.sprite.texture.isReadable)
        {
            image.alphaHitTestMinimumThreshold = 0.15f;
        }
    }

    public void SetVisible(bool visible) => gameObject.SetActive(visible);

    public HomeObjectButtonView AddObject(string objectId)
    {
        foreach (var sceneItem in itemContainer.GetComponentsInChildren<HomeObjectButtonView>(true))
        {
            if (sceneItem.ObjectId == objectId)
            {
                sceneItem.SetSkin(skins, objectId);
                return sceneItem;
            }
        }

        // Keep support for additional home objects the server may introduce.
        var item = Instantiate(itemPrefab, itemContainer);
        item.SetSkin(skins, objectId);
        return item;
    }
}
