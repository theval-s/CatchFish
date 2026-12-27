using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>One-handed alternative to the second touch. The entire fuel gauge accepts a press.</summary>
public sealed class DrillButton : MonoBehaviour
{
    [SerializeField] private Image icon;
    [SerializeField] private Image fill;
    [SerializeField] private TMP_Text caption;
    private HookTools _tools;
    private int _lastPercent = -1;

    public bool Visible => gameObject.activeInHierarchy;
    public bool Contains(Vector2 position) => Visible &&
        RectTransformUtility.RectangleContainsScreenPoint((RectTransform)transform, position);

    public void Init(HookTools tools, EquipmentArt art)
    {
        _tools = tools;
        icon.sprite = art.Get(tools.Drill.Id);
        Show(true, false);
    }

    public void Show(bool descending, bool drilling)
    {
        var visible = descending && _tools.Drill.Value > 0f;
        if (visible != gameObject.activeSelf) gameObject.SetActive(visible);
        if (!visible) return;

        var remaining = _tools.Fuel / _tools.Drill.Value;
        fill.fillAmount = remaining;
        fill.color = drilling ? new Color32(255, 195, 86, 255) : new Color32(125, 233, 185, 255);
        var percent = Mathf.CeilToInt(100f * remaining);
        if (percent == _lastPercent) return;
        _lastPercent = percent;
        caption.text = percent == 0 ? "EMPTY" : $"DRILL  {percent}%";
        icon.color = percent == 0 ? Color.gray : Color.white;
    }
}
