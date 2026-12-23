using System;
using VContainer.Unity;

/// <summary>Shows the nickname, checks a new one as it's typed, and saves it through the backend.</summary>
public class NicknamePresenter : IStartable, IDisposable
{
    private readonly NicknameView _view;
    private readonly NicknameService _nickname;
    private bool _saving;

    public NicknamePresenter(NicknameView view, NicknameService nickname)
    {
        _view = view;
        _nickname = nickname;
    }

    public void Start()
    {
        _view.SetMaxLength(NicknameService.MaxLength);
        _view.Opened += Reset;
        _view.InputChanged += OnInputChanged;
        _view.SaveClicked += OnSave;
        _nickname.Changed += Reset;
        Reset();
    }

    public void Dispose()
    {
        _view.Opened -= Reset;
        _view.InputChanged -= OnInputChanged;
        _view.SaveClicked -= OnSave;
        _nickname.Changed -= Reset;
    }

    // Shows the saved nickname and starts the field from it.
    private void Reset()
    {
        _view.ShowCurrent($"Nickname: {_nickname.Current}");
        _view.SetInput(_nickname.Current);
        _view.ShowMessage(null);
        _view.SetSaveInteractable(false);
    }

    private void OnInputChanged(string text)
    {
        // Nothing to complain about while the field still holds the current nickname.
        _view.ShowMessage(text.Trim(' ') == _nickname.Current ? null : NicknameService.Validate(text));
        _view.SetSaveInteractable(!_saving && _nickname.CanChange(text));
    }

    private async void OnSave(string text)
    {
        if (_saving || !_nickname.CanChange(text))
        {
            return;
        }

        _saving = true;
        _view.SetSaveInteractable(false);
        var saved = await _nickname.TryChangeAsync(text);
        _saving = false;

        // On success NicknameService.Changed has already reset the row.
        if (!saved)
        {
            _view.ShowMessage("Couldn't save the nickname. Try again.");
            _view.SetSaveInteractable(_nickname.CanChange(text));
        }
    }
}
