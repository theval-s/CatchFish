using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Animates the classroom entrances and hosts the selected class view.</summary>
public sealed class SchoolCorridorView : MonoBehaviour
{
    [Serializable]
    private sealed class Door
    {
        public Image icon;
        [NonSerialized] public string courseId;
        public RectTransform aperture;
        public RectTransform leftLeaf;
        public RectTransform rightLeaf;
        public Button button;
        public TMP_Text title;

        [NonSerialized] public bool Available;

        public void SetOpen(float amount)
        {
            // Both leaves slide into the wall; the aperture's mask hides them outside the frame.
            var offset = amount * 0.5f;
            leftLeaf.anchorMin = new Vector2(-offset, 0f);
            leftLeaf.anchorMax = new Vector2(0.5f - offset, 1f);
            rightLeaf.anchorMin = new Vector2(0.5f + offset, 0f);
            rightLeaf.anchorMax = new Vector2(1f + offset, 1f);
        }
    }

    [SerializeField] private RectTransform viewport;
    [SerializeField] private RectTransform corridor;
    [SerializeField] private SchoolSkinCatalog skins;
    [SerializeField] private Door[] doors;
    [SerializeField] private Button previousPage;
    [SerializeField] private Button nextPage;
    [SerializeField] private TMP_Text launderingText;
    [SerializeField] private TMP_Text reputationText;
    [SerializeField] private Image fade;
    [SerializeField] private GameObject classroom;
    [SerializeField] private SchoolClassroomView classroomView;
    [SerializeField] private RectTransform classCardContainer;
    [SerializeField] private SchoolClassItemView itemPrefab;
    [Header("Entrance animation")]
    [SerializeField, Min(0.01f)] private float doorOpenSeconds = 0.48f;
    [SerializeField, Min(0.01f)] private float zoomSeconds = 0.65f;
    [SerializeField, Min(0.01f)] private float revealSeconds = 0.22f;

    private SchoolClassItemView _classItem;
    private bool _transitioning;
    private IReadOnlyList<SchoolClassData> _courses = Array.Empty<SchoolClassData>();
    private int _page;

    public event Action ClassOpened;
    public event Action<string> HireClicked;
    public event Action<string> StudentClicked;

    public string SelectedClassId { get; private set; }

    private void OnDisable()
    {
        StopAllCoroutines();
        // During scene teardown, the child UI objects may already have been destroyed.
        if (viewport != null && classroom != null && corridor != null && fade != null)
        {
            ResetCorridor();
        }
    }

    public void ShowSummary(int laundering, int reputation)
    {
        launderingText.text = $"{NumberFormat.Short(laundering)} DR/min";
        reputationText.text = $"+{NumberFormat.Short(reputation)}/min";
    }

    public void ShowCourses(IReadOnlyList<SchoolClassData> courses)
    {
        _courses = courses;
        _page = Mathf.Min(_page, Mathf.Max(0, (courses.Count - 1) / doors.Length));
        UpdateDoors();
    }

    public void PreviousPage() => ChangePage(-1);
    public void NextPage() => ChangePage(1);

    private void ChangePage(int direction)
    {
        if (_transitioning || SelectedClassId != null)
        {
            return;
        }

        _page = Mathf.Clamp(_page + direction, 0, Mathf.Max(0, (_courses.Count - 1) / doors.Length));
        UpdateDoors();
    }

    private void UpdateDoors()
    {
        for (var i = 0; i < doors.Length; i++)
        {
            var door = doors[i];
            var courseIndex = _page * doors.Length + i;
            door.Available = courseIndex < _courses.Count;
            var course = door.Available ? _courses[courseIndex] : null;
            door.courseId = course?.Id;
            door.title.text = course?.Title ?? "";
            var skin = course != null && skins != null ? skins.Find(course.Id) : null;
            door.icon.sprite = skin != null ? skin.doorIcon : null;
            door.icon.enabled = door.icon.sprite != null;
            door.button.interactable = door.Available && !_transitioning && SelectedClassId == null;
        }
        UpdatePageButtons();
    }

    public void ShowClass(string title, string info, string hire, bool canHire, string student, bool canAdd,
        bool hasTutor, int students, int capacity, int laundering, int reputation)
    {
        if (_classItem == null)
        {
            _classItem = Instantiate(itemPrefab, classCardContainer);
            _classItem.HireClicked += () => HireClicked?.Invoke(SelectedClassId);
            _classItem.StudentClicked += () => StudentClicked?.Invoke(SelectedClassId);
        }

        _classItem.Show(title, info);
        _classItem.ShowHire(hire, canHire);
        _classItem.ShowStudent(student, canAdd);
        classroomView.Show(SelectedClassId, title, hasTutor, students, capacity, laundering, reputation);
    }

    // Buttons on the corridor prefab.
    public void EnterDoor(int index)
    {
        if (!isActiveAndEnabled || _transitioning || SelectedClassId != null || index < 0 || index >= doors.Length || !doors[index].Available)
        {
            return;
        }

        StartCoroutine(Enter(doors[index]));
    }

    public void ReturnToCorridor()
    {
        if (!_transitioning)
        {
            ResetCorridor();
        }
    }

    private IEnumerator Enter(Door door)
    {
        _transitioning = true;
        SetDoorsInteractable(false);
        fade.raycastTarget = true;

        yield return Animate(doorOpenSeconds, t => door.SetOpen(Smooth(t)));

        // The entire corridor is a single moving layer, clipped to the school panel.
        // Center the selected black aperture and enlarge it until it covers the viewport.
        Canvas.ForceUpdateCanvases();
        var target = corridor.InverseTransformPoint(door.aperture.TransformPoint(door.aperture.rect.center));
        var size = door.aperture.rect.size;
        var viewSize = viewport.rect.size;
        var zoom = Mathf.Max(viewSize.x / Mathf.Max(size.x, 1f), viewSize.y / Mathf.Max(size.y, 1f)) * 1.12f;
        yield return Animate(zoomSeconds, t =>
        {
            var eased = Smooth(t);
            var scale = Mathf.Exp(Mathf.Log(zoom) * eased);
            corridor.localScale = new Vector3(scale, scale, 1f);
            corridor.anchoredPosition = -new Vector2(target.x, target.y) * (eased * scale);
            SetFade(Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.70f, 1f, t)));
        });

        SelectedClassId = door.courseId;
        viewport.gameObject.SetActive(false);
        classroom.SetActive(true);
        ClassOpened?.Invoke();

        yield return Animate(revealSeconds, t => SetFade(1f - Smooth(t)));
        fade.raycastTarget = false;
        _transitioning = false;
    }

    private void ResetCorridor()
    {
        _transitioning = false;
        SelectedClassId = null;
        classroom.SetActive(false);
        viewport.gameObject.SetActive(true);
        corridor.localScale = Vector3.one;
        corridor.anchoredPosition = Vector2.zero;
        foreach (var door in doors)
        {
            door.SetOpen(0f);
        }
        SetDoorsInteractable(true);
        SetFade(0f);
        fade.raycastTarget = false;
    }

    private void SetDoorsInteractable(bool enabled)
    {
        foreach (var door in doors)
        {
            door.button.interactable = enabled && door.Available;
        }
        UpdatePageButtons();
    }

    private void UpdatePageButtons()
    {
        var hasPages = _courses.Count > doors.Length;
        var enabled = !_transitioning && SelectedClassId == null;
        previousPage.gameObject.SetActive(hasPages);
        nextPage.gameObject.SetActive(hasPages);
        previousPage.interactable = enabled && _page > 0;
        nextPage.interactable = enabled && (_page + 1) * doors.Length < _courses.Count;
    }

    private void SetFade(float alpha) => fade.color = new Color(0f, 0f, 0f, alpha);

    private static float Smooth(float t) => t * t * (3f - 2f * t);

    private static IEnumerator Animate(float duration, Action<float> update)
    {
        for (var elapsed = 0f; elapsed < duration; elapsed += Time.unscaledDeltaTime)
        {
            update(Mathf.Clamp01(elapsed / duration));
            yield return null;
        }
        update(1f);
    }
}
