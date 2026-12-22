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
        _view.ShowCourses(_school.Classes);

        foreach (var data in _school.Classes)
        {
            var title = data.Title;
            if (_view.SelectedClassId != data.Id)
            {
                continue;
            }

            var state = _school.Get(data);
            var info = state.HasTutor
                ? $"Students: {state.Students}/{data.MaxStudents}\n" +
                  $"Laundering: {data.LaunderAt(state.Students)} DR/min, reputation +{data.RepAt(state.Students)}/min"
                : $"No tutor. With a tutor: {data.LaunderBase} DR/min, +{data.LaunderPerStudent} per student";
            _view.ShowClass(title, info,
                state.HasTutor ? null : $"Hire tutor: {ResourceNames.Price(data.TutorCost, _config)}",
                _school.CanHire(data), !state.HasTutor ? null
                    : _school.IsFull(data) ? "Class full"
                    : $"Add student: {ResourceNames.Price(_school.NextStudentCost(data), _config)}",
                _school.CanAddStudent(data), state.HasTutor, state.Students, data.MaxStudents,
                state.HasTutor ? data.LaunderAt(state.Students) : 0,
                state.HasTutor ? data.RepAt(state.Students) : 0);
        }
    }

}
