using TMPro;
using UnityEngine;

/// <summary>Corner HUD and depth gauge during a run, plus the "+$12" popups where fish are shot.</summary>
public class FishingHudView : MonoBehaviour
{
    [SerializeField] private GameObject panel;
    [SerializeField] private TMP_Text phaseText;
    [SerializeField] private TMP_Text depthText;
    [SerializeField] private TMP_Text hitsText;
    [SerializeField] private TMP_Text catchText;
    [SerializeField] private TMP_Text earnedText;

    [Header("Depth gauge")]
    [SerializeField] private GameObject depthGauge;
    [SerializeField] private RectTransform depthFill;
    [SerializeField] private RectTransform depthMarker;
    [SerializeField] private TMP_Text depthMarkerText;
    [SerializeField] private TMP_Text maxDepthText;

    [Header("Shot popups")]
    [SerializeField] private ShotPopup popupPrefab;
    [SerializeField] private RectTransform popupLayer;

    private Camera _camera;

    private void Awake() => _camera = Camera.main;

    public void SetVisible(bool visible) => panel.SetActive(visible);

    public void Show(string phase, float depth, float maxDepth, int hitsLeft, int caught, int capacity, int earned)
    {
        phaseText.text = phase;
        depthText.text = $"Depth: {depth:0} / {maxDepth:0} m";
        hitsText.text = $"Hits left: {hitsLeft}";
        catchText.text = $"On hook: {caught} / {capacity}";
        earnedText.text = $"Earned: {earned} DR";
    }

    /// <summary>The marker slides from the surface at the top of the gauge to the end of the line at the bottom.</summary>
    public void ShowDepthGauge(float depth, float maxDepth)
    {
        var height = 1f - Mathf.InverseLerp(0f, maxDepth, depth);
        depthFill.anchorMin = new Vector2(depthFill.anchorMin.x, height);
        depthMarker.anchorMin = new Vector2(depthMarker.anchorMin.x, height);
        depthMarker.anchorMax = new Vector2(depthMarker.anchorMax.x, height);
        depthMarkerText.text = $"{depth:0} m";
        maxDepthText.text = $"{maxDepth:0} m";
        depthGauge.SetActive(true);
    }

    public void HideDepthGauge() => depthGauge.SetActive(false);

    public void ShowPopup(Vector2 worldPosition, string text)
    {
        var popup = Instantiate(popupPrefab, popupLayer);
        popup.transform.position = _camera.WorldToScreenPoint(worldPosition);
        popup.Show(text);
    }
}
