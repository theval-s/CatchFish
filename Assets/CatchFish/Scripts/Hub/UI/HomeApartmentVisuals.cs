using UnityEngine;
using UnityEngine.UI;

/// <summary>Changes room-dependent furnishings and ambience with the apartment's actual upgrade level.
/// The family, hit targets and background-cover geometry remain the same.</summary>
public sealed class HomeApartmentVisuals : MonoBehaviour
{
    [SerializeField] private Image couch;
    [SerializeField] private Sprite[] couchByLevel;
    [SerializeField] private GameObject[] khrushchyovkaAmbience;
    [Tooltip("One root per upgraded room, starting with Renovated (level 1).")]
    [SerializeField] private GameObject[] upgradedAmbience;

    private int _shownLevel = -1;

    public void ShowLevel(int level)
    {
        var visualLevel = Mathf.Clamp(level, 0, upgradedAmbience.Length);
        if (_shownLevel == visualLevel)
        {
            return;
        }

        _shownLevel = visualLevel;
        foreach (var layer in khrushchyovkaAmbience)
        {
            if (layer != null)
            {
                layer.SetActive(visualLevel == 0);
            }
        }

        for (var i = 0; i < upgradedAmbience.Length; i++)
        {
            if (upgradedAmbience[i] != null)
            {
                upgradedAmbience[i].SetActive(visualLevel == i + 1);
            }
        }

        if (couch == null || couchByLevel == null || couchByLevel.Length == 0)
        {
            return;
        }

        // Same fallback convention as HomeSkinCatalog, and preserve the original hit-test silhouette.
        for (var i = Mathf.Min(visualLevel, couchByLevel.Length - 1); i >= 0; i--)
        {
            if (couchByLevel[i] == null)
            {
                continue;
            }
            couch.sprite = couchByLevel[i];
            couch.alphaHitTestMinimumThreshold = couch.sprite.texture.isReadable ? 0.15f : 0f;
            break;
        }
    }
}
