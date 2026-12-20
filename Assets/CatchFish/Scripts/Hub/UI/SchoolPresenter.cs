using System;
using VContainer.Unity;

/// <summary>
/// Lists the school's classes, hires tutors and recruits students. While a class works, fetches the
/// profile once a minute so the laundered rubles and reputation keep moving.
/// </summary>
public class SchoolPresenter : IStartable, ITickable, IDisposable
{
    private static readonly TimeSpan RefreshInterval = TimeSpan.FromMinutes(1);

    private readonly SchoolView _view;
    private readonly SchoolService _school;
    private readonly ResourceService _resources;
    private readonly ConfigService _config;
    private readonly ServerTimeService _time;
    private DateTime _nextRefresh;

    public SchoolPresenter(SchoolView view, SchoolService school, ResourceService resources, ConfigService config,
        ServerTimeService time)
    {
        _view = view;
        _school = school;
        _resources = resources;
        _config = config;
        _time = time;
    }

    public void Start()
    {
        if (!_config.IsSchoolEnabled)
        {
            return;
        }

        _view.Opened += OnOpened;
        _view.ClassOpened += Refresh;
        _view.HireClicked += OnHire;
        _view.StudentClicked += OnAddStudent;
        _school.Changed += Refresh;
        _resources.Changed += Refresh;
        _nextRefresh = _time.Now + RefreshInterval;
        Refresh();
    }

    public void Dispose()
    {
        _view.Opened -= OnOpened;
        _view.ClassOpened -= Refresh;
        _view.HireClicked -= OnHire;
        _view.StudentClicked -= OnAddStudent;
        _school.Changed -= Refresh;
        _resources.Changed -= Refresh;
    }

    public void Tick()
    {
        if (!_config.IsSchoolEnabled)
        {
            return;
        }

        if (_school.IsWorking && _time.Now >= _nextRefresh)
        {
            FetchPayout();
        }
    }

    private void OnOpened() => FetchPayout();

    private void FetchPayout()
    {
        _nextRefresh = _time.Now + RefreshInterval;
        _ = _school.RefreshAsync();
    }

    private void OnHire(string id)
    {
        foreach (var data in _school.Classes)
        {
            if (data.Id == id)
            {
                _ = _school.TryHireAsync(data);
                return;
            }
        }
    }

    private void OnAddStudent(string id)
    {
        foreach (var data in _school.Classes)
        {
            if (data.Id == id)
            {
                _ = _school.TryAddStudentAsync(data);
                return;
            }
        }
    }

    // Refresh stable door labels and monitor without interrupting an entrance animation.
    private void Refresh()
    {
        _view.ShowSummary(_school.LaunderPerMinute, _school.RepPerMinute);

        foreach (var data in _school.Classes)
        {
            var title = CourseTitle(data);
            _view.ShowCourse(data.Id, title);
            if (_view.SelectedClassId != data.Id)
            {
                continue;
            }

            var state = _school.Get(data);
            var info = state.HasTutor
                ? $"Ученики: {state.Students}/{data.MaxStudents}\n" +
                  $"Отмывание: {data.LaunderAt(state.Students)} DR/мин, репутация +{data.RepAt(state.Students)}/мин"
                : $"Нет преподавателя. С преподавателем: {data.LaunderBase} DR/мин, +{data.LaunderPerStudent} за ученика";
            _view.ShowClass(title, info,
                state.HasTutor ? null : $"Нанять преподавателя: {Price(data.TutorCost)}",
                _school.CanHire(data), !state.HasTutor ? null
                    : _school.IsFull(data) ? "Класс заполнен"
                    : $"Добавить ученика: {Price(_school.NextStudentCost(data))}",
                _school.CanAddStudent(data), state.HasTutor, state.Students, data.MaxStudents,
                state.HasTutor ? data.LaunderAt(state.Students) : 0,
                state.HasTutor ? data.RepAt(state.Students) : 0);
        }
    }

    private static string CourseTitle(SchoolClassData data)
    {
        switch (data.Id)
        {
            case "python": return "Python 33";
            case "networks": return "NetSec";
            case "carding": return "Кардинг";
            default: return data.Title;
        }
    }

    private string Price(System.Collections.Generic.IReadOnlyDictionary<string, int> amounts) =>
        ResourceNames.Price(amounts, _config).Replace("free", "бесплатно").Replace(" gems", " алм.");
}
