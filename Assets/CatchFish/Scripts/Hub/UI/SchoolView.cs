using System;
using UnityEngine;

/// <summary>Hosts the School corridor and forwards its interactions to the presenter.</summary>
public class SchoolView : MonoBehaviour
{
    [SerializeField] private SchoolCorridorView corridorPrefab;
    private SchoolCorridorView _corridor;

    public event Action Opened;
    public event Action ClassOpened;
    public event Action<string> HireClicked;
    public event Action<string> StudentClicked;

    public string SelectedClassId => _corridor != null ? _corridor.SelectedClassId : null;

    private void OnEnable()
    {
        EnsureCorridor();
        Opened?.Invoke();
    }

    public void ShowSummary(int laundering, int reputation)
    {
        EnsureCorridor();
        _corridor.ShowSummary(laundering, reputation);
    }

    public void ShowCourses(System.Collections.Generic.IReadOnlyList<SchoolClassData> courses)
    {
        EnsureCorridor();
        _corridor.ShowCourses(courses);
    }

    public void ShowClass(string title, string info, string hire, bool canHire, string student, bool canAdd,
        bool hasTutor, int students, int capacity, int laundering, int reputation)
    {
        _corridor.ShowClass(title, info, hire, canHire, student, canAdd, hasTutor, students, capacity, laundering, reputation);
    }

    private void EnsureCorridor()
    {
        if (_corridor != null)
        {
            return;
        }

        _corridor = Instantiate(corridorPrefab, transform, false);
        _corridor.ClassOpened += () => ClassOpened?.Invoke();
        _corridor.HireClicked += id => HireClicked?.Invoke(id);
        _corridor.StudentClicked += id => StudentClicked?.Invoke(id);
    }
}
