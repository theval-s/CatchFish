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

        // The shop is a clone of the tackle panel's window, so the design matches.
        // The panel is inactive in the scene, so inactive objects must be included.
        var tackle = Object.FindAnyObjectByType<GearShopView>(FindObjectsInactive.Include);
        var shop = Object.Instantiate(tackle.gameObject, canvas);
        shop.name = "Shop";
        Object.DestroyImmediate(shop.GetComponent<GearShopView>());
        var view = shop.AddComponent<ShopView>();

        var popupItems = StyleShopWindow(shop.transform, view);
        var openButton = CreateOpenButton((RectTransform)gemsRow, view);
        FixEnergyClose();
        SetPrivate(view, "popup", shop);
        SetPrivate(view, "openButton", openButton);
        SetPrivate(view, "itemPrefab", itemPrefab);
        SetPrivate(view, "itemContainer", popupItems);
        shop.SetActive(false);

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

    /// <summary>Retitles the cloned tackle window, empties its list and points its cross at the shop.</summary>
    private static RectTransform StyleShopWindow(Transform shop, ShopView view)
    {
        var window = shop.transform.Find("Window");
        var items = window.Find("Items");
        for (var i = items.childCount - 1; i >= 0; i--)
        {
            Object.DestroyImmediate(items.GetChild(i).gameObject);
        }

        window.Find("Title").GetComponent<TextMeshProUGUI>().text = "Gem Shop";
        var subtitle = window.Find("Subtitle");
        if (subtitle != null)
        {
            subtitle.GetComponent<TextMeshProUGUI>().text = "Paid with gems";
        }

        var close = window.Find("Close Button").GetComponent<Button>();
        var serialized = new SerializedObject(close);
        serialized.FindProperty("m_OnClick.m_PersistentCalls.m_Calls").ClearArray();
        serialized.ApplyModifiedPropertiesWithoutUndo();
        UnityEventTools.AddPersistentListener(close.onClick, view.Close);

        return (RectTransform)items;
    }

    /// <summary>The energy popup's cross was wired to another view's Close, so it closed nothing.</summary>
    private static void FixEnergyClose()
    {
        var energy = Object.FindAnyObjectByType<EnergyView>(FindObjectsInactive.Include);
        var popup = ((GameObject)GetPrivate(energy, "popup")).transform;
        foreach (var button in energy.GetComponentsInChildren<Button>(true))
        {
            if (!button.transform.IsChildOf(popup) || !CallsMethod(button, "Close"))
            {
                continue;
            }

            var serialized = new SerializedObject(button);
            var calls = serialized.FindProperty("m_OnClick.m_PersistentCalls.m_Calls");
            for (var i = 0; i < calls.arraySize; i++)
            {
                calls.GetArrayElementAtIndex(i).FindPropertyRelative("m_Target").objectReferenceValue = energy;
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(button);
        }
    }

    private static bool CallsMethod(Button button, string method)
    {
        var serialized = new SerializedObject(button);
        var calls = serialized.FindProperty("m_OnClick.m_PersistentCalls.m_Calls");
        for (var i = 0; i < calls.arraySize; i++)
        {
            if (calls.GetArrayElementAtIndex(i).FindPropertyRelative("m_MethodName").stringValue == method)
            {
                return true;
            }
        }

        return false;
    }

    private static object GetPrivate(object target, string field) =>
        target.GetType().GetField(field, PrivateInstance).GetValue(target);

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


}
