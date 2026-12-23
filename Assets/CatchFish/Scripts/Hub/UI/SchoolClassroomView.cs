using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Shows the selected course, its teacher and the students actually enrolled in it.</summary>
public sealed class SchoolClassroomView : MonoBehaviour
{
    [Serializable]
    private sealed class Seat
    {
        public RectTransform root;
        public Image student;
    }

    [SerializeField] private TMP_Text boardTitle;
    [SerializeField] private TMP_Text boardTopic;
    [SerializeField] private TMP_Text boardStatus;
    [SerializeField] private Image teacher;
    [SerializeField] private SchoolSkinCatalog skins;
    [SerializeField] private Sprite[] studentSprites;
    [SerializeField] private Seat[] seats;
    [SerializeField] private GameObject managementPanel;

    private readonly List<Seat> _seatPool = new List<Seat>();
    private readonly Dictionary<string, Sprite[]> _classRosters = new Dictionary<string, Sprite[]>();
    private readonly System.Random _rosterRandom = new System.Random();

    private void OnDisable()
    {
        if (managementPanel != null)
        {
            managementPanel.SetActive(false);
        }
    }

    public void Show(string id, string title, bool hasTutor, int students, int capacity, int laundering, int reputation)
    {
        boardTitle.text = title;
        var skin = skins != null ? skins.Find(id) : null;
        teacher.sprite = skin != null ? skin.teacher : null;
        boardTopic.text = skin != null ? skin.boardTopic : title;

        teacher.gameObject.SetActive(hasTutor && teacher.sprite != null);
        boardStatus.text = hasTutor
            ? $"Students: {students}/{capacity}\n{NumberFormat.Short(laundering)} DR/min  вЂў  +{NumberFormat.Short(reputation)}/min"
            : $"Students: {students}/{capacity}\nNo tutor";
        UpdateSeats(id, students, capacity);
    }

    // Board and popup buttons on the SchoolCorridor prefab.
    public void OpenManagement() => managementPanel.SetActive(true);
    public void CloseManagement() => managementPanel.SetActive(false);

    private Sprite[] GetRoster(string id)
    {
        if (_classRosters.TryGetValue(id, out var roster))
        {
            return roster;
        }

        // Shuffle independently for each course, without replacement. Keep the order when
        // recruitment or resource changes refresh the display.
        roster = (Sprite[])studentSprites.Clone();
        for (var i = roster.Length - 1; i > 0; i--)
        {
            var j = _rosterRandom.Next(i + 1);
            (roster[i], roster[j]) = (roster[j], roster[i]);
        }
        _classRosters.Add(id, roster);
        return roster;
    }

    private void UpdateSeats(string id, int students, int capacity)
    {
        var count = Mathf.Max(0, capacity);
        EnsureSeatCount(count);
        var roster = GetRoster(id);
        var enrolled = Mathf.Clamp(students, 0, count);
        var columns = Mathf.Max(1, Mathf.CeilToInt(count / 2f));
        for (var i = 0; i < _seatPool.Count; i++)
        {
            var seat = _seatPool[i];
            var visible = i < count;
            seat.root.gameObject.SetActive(visible);
            if (!visible)
            {
                seat.student.gameObject.SetActive(false);
                continue;
            }

            // Arrange six-seat and eight-seat rooms symmetrically, with larger foreground desks.
            var row = i / columns;
            var rowCount = Mathf.Min(columns, count - row * columns);
            var column = i % columns;
            var scale = Mathf.Min(1f, 4f / columns);
            var spacing = (row == 0 ? 0.226f : 0.245f) * scale;
            var width = (row == 0 ? 0.216f : 0.238f) * scale;
            var center = 0.5f + (column - (rowCount - 1) * 0.5f) * spacing;
            var bottom = row == 0 ? 0.275f : 0.105f;
            var height = row == 0 ? 0.178f : 0.208f;
            seat.root.anchorMin = new Vector2(center - width * 0.5f, bottom);
            seat.root.anchorMax = new Vector2(center + width * 0.5f, bottom + height);
            seat.root.anchoredPosition = Vector2.zero;
            seat.root.sizeDelta = Vector2.zero;
            if (i < enrolled)
            {
                seat.student.sprite = roster.Length > 0 ? roster[i % roster.Length] : null;
            }
            seat.student.gameObject.SetActive(i < enrolled && roster.Length > 0);
        }
    }
    private void EnsureSeatCount(int count)
    {
        if (_seatPool.Count == 0)
        {
            _seatPool.AddRange(seats);
        }

        if (seats.Length == 0)
        {
            return;
        }

        var template = seats[0];
        var studentIndex = template.student.transform.GetSiblingIndex();
        while (_seatPool.Count < count)
        {
            var root = Instantiate(template.root, template.root.parent, false);
            root.SetSiblingIndex(template.root.GetSiblingIndex() + _seatPool.Count);
            var student = root.GetChild(studentIndex).GetComponent<Image>();
            _seatPool.Add(new Seat { root = root, student = student });
        }
    }
}
