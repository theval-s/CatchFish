using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>Builds the gem shop UI (ShopView popup, gems-counter button, item prefab) in the hub scene.</summary>
public static class GemShopSetup
{
    private const string ScenePath = "Assets/CatchFish/Scenes/Hub.unity";
    private const string ItemPrefabPath = "Assets/CatchFish/Prefabs/Hub/ShopPackItem.prefab";
    private const string GearItemPrefabPath = "Assets/CatchFish/Prefabs/Hub/GearUpgradeItem.prefab";

    private const System.Reflection.BindingFlags PrivateInstance =
        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;

    public static void Setup()
    {
        var scene = EditorSceneManager.OpenScene(ScenePath);
        var itemPrefab = CreateItemPrefab();

        var currencyBar = Object.FindAnyObjectByType<CurrencyBarView>();
        if (currencyBar == null)
        {
            Debug.LogError("GemShopSetup: CurrencyBarView not found in " + ScenePath);
            return;
        }

        var gemsRow = currencyBar.transform.Find("Gems");
        if (gemsRow == null)
        {
            Debug.LogError("GemShopSetup: 'Gems' row not found under the currency bar");
            return;
        }

        // Clean re-run: drop a previous shop object if the script already ran.
        var canvas = currencyBar.GetComponentInParent<Canvas>().transform;
        var old = canvas.Find("Shop");
        if (old != null)
        {
            Object.DestroyImmediate(old.gameObject);
        }

        var oldButton = gemsRow.Find("Shop Open Button");
        while (oldButton != null)
        {
            Object.DestroyImmediate(oldButton.gameObject);
            oldButton = gemsRow.Find("Shop Open Button");
        }

        var shop = new GameObject("Shop", typeof(RectTransform));
        var shopRect = (RectTransform)shop.transform;
        shopRect.SetParent(canvas, false);
        shopRect.anchorMin = new Vector2(0.5f, 0.5f);
        shopRect.anchorMax = new Vector2(0.5f, 0.5f);
        shopRect.pivot = new Vector2(0.5f, 0.5f);
        shopRect.anchoredPosition = Vector2.zero;
        shopRect.sizeDelta = Vector2.zero;
        var view = shop.AddComponent<ShopView>();

        var popupItems = CreatePopup(shopRect, view);
        var openButton = CreateOpenButton((RectTransform)gemsRow, view);
        SetPrivate(view, "popup", shopRect.Find("Popup").gameObject);
        SetPrivate(view, "openButton", openButton);
        SetPrivate(view, "itemPrefab", itemPrefab);
        SetPrivate(view, "itemContainer", popupItems);

        var hubScope = Object.FindAnyObjectByType<HubScope>();
        if (hubScope == null)
        {
            Debug.LogError("GemShopSetup: HubScope not found in " + ScenePath);
            return;
        }

        var serialized = new SerializedObject(hubScope);
        serialized.FindProperty("shop").objectReferenceValue = view;
        serialized.ApplyModifiedPropertiesWithoutUndo();

        EditorUtility.SetDirty(view);
        EditorUtility.SetDirty(hubScope);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log("GemShopSetup: done");
    }

    private static void SetPrivate(object target, string field, object value) =>
        target.GetType().GetField(field, PrivateInstance).SetValue(target, value);

    private static ShopPackItemView CreateItemPrefab()
    {
        var source = AssetDatabase.LoadAssetAtPath<GameObject>(GearItemPrefabPath);
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(source);
        Object.DestroyImmediate(instance.GetComponent<GearUpgradeItemView>());

        var item = instance.AddComponent<ShopPackItemView>();
        SetPrivate(item, "button", instance.GetComponent<Button>());
        SetPrivate(item, "label", instance.GetComponentInChildren<TextMeshProUGUI>());
        var button = instance.GetComponent<Button>();
        button.onClick.RemoveAllListeners();
        UnityEventTools.AddPersistentListener(button.onClick, item.Buy);

        var prefab = PrefabUtility.SaveAsPrefabAsset(instance, ItemPrefabPath);
        Object.DestroyImmediate(instance);
        return prefab.GetComponent<ShopPackItemView>();
    }

    private static RectTransform CreatePopup(RectTransform shopRect, ShopView view)
    {
        var panel = new GameObject("Popup", typeof(RectTransform), typeof(Image));
        var panelRect = (RectTransform)panel.transform;
        panelRect.SetParent(shopRect, false);
        panelRect.anchorMin = new Vector2(0.5f, 0.5f);
        panelRect.anchorMax = new Vector2(0.5f, 0.5f);
        panelRect.pivot = new Vector2(0.5f, 0.5f);
        panelRect.anchoredPosition = Vector2.zero;
        panelRect.sizeDelta = new Vector2(760, 480);
        panel.GetComponent<Image>().color = new Color(0.95f, 0.92f, 0.85f, 0.98f);

        var layout = panel.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(24, 24, 20, 20);
        layout.spacing = 12;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        layout.childControlWidth = true;
        layout.childControlHeight = false;

        var title = CreateText(panelRect, "Title", "GEM SHOP", 36, TextAlignmentOptions.Center);
        title.gameObject.AddComponent<LayoutElement>().preferredHeight = 48;

        var items = new GameObject("Items", typeof(RectTransform));
        var itemsRect = (RectTransform)items.transform;
        itemsRect.SetParent(panelRect, false);
        var itemsLayout = items.AddComponent<VerticalLayoutGroup>();
        itemsLayout.spacing = 8;
        itemsLayout.childForceExpandWidth = true;
        itemsLayout.childForceExpandHeight = false;
        itemsLayout.childControlWidth = true;
        itemsLayout.childControlHeight = false;
        var itemsElement = items.AddComponent<LayoutElement>();
        itemsElement.flexibleHeight = 1;
        itemsElement.preferredHeight = 320;

        var close = CreateTextButton(panelRect, "Close Button", "Close", 140, 48);
        UnityEventTools.AddPersistentListener(close.onClick, view.Close);

        panel.SetActive(false);
        return itemsRect;
    }

    private static Button CreateOpenButton(RectTransform gemsRow, ShopView view)
    {
        var buttonObject = new GameObject("Shop Open Button", typeof(RectTransform), typeof(Image), typeof(Button));
        var rect = (RectTransform)buttonObject.transform;
        rect.SetParent(gemsRow, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        buttonObject.GetComponent<Image>().color = new Color(1, 1, 1, 0);
        var button = buttonObject.GetComponent<Button>();
        UnityEventTools.AddPersistentListener(button.onClick, view.Open);
        return button;
    }

    private static TextMeshProUGUI CreateText(Transform parent, string name, string text, int size,
        TextAlignmentOptions alignment)
    {
        var holder = new GameObject(name, typeof(RectTransform));
        var rect = (RectTransform)holder.transform;
        rect.SetParent(parent, false);
        var tmp = holder.AddComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = size;
        tmp.alignment = alignment;
        tmp.color = new Color(0.23f, 0.13f, 0.13f);
        return tmp;
    }

    private static Button CreateTextButton(Transform parent, string name, string text, float width, float height)
    {
        var holder = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        var rect = (RectTransform)holder.transform;
        rect.SetParent(parent, false);
        rect.sizeDelta = new Vector2(width, height);
        holder.GetComponent<Image>().color = new Color(0.8f, 0.75f, 0.65f);
        var label = CreateText(rect, "Label", text, 26, TextAlignmentOptions.Center);
        label.raycastTarget = false;
        var labelRect = (RectTransform)label.transform;
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = Vector2.zero;
        labelRect.offsetMax = Vector2.zero;
        holder.AddComponent<LayoutElement>().preferredHeight = height;
        return holder.GetComponent<Button>();
    }
}
