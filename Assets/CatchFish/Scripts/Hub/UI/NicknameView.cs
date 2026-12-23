using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>The nickname row in the account popup: the current nickname, a field to type a new one and Save.</summary>
public class NicknameView : MonoBehaviour
{
    [SerializeField] private TMP_Text currentText;
    [SerializeField] private TMP_InputField input;
    [SerializeField] private Button saveButton;
    [SerializeField] private TMP_Text messageText;

    /// <summary>Raised when the row is shown (the popup opened).</summary>
    public event Action Opened;
    public event Action<string> InputChanged;
    public event Action<string> SaveClicked;

    private void Awake() => input.onValueChanged.AddListener(OnInputChanged);

    private void OnDestroy() => input.onValueChanged.RemoveListener(OnInputChanged);

    private void OnEnable() => Opened?.Invoke();

    public void SetMaxLength(int length) => input.characterLimit = length;

    public void ShowCurrent(string nickname) => currentText.text = nickname;

    /// <summary>Replaces what's typed without raising <see cref="InputChanged"/>.</summary>
    public void SetInput(string text) => input.SetTextWithoutNotify(text);

    public void SetSaveInteractable(bool interactable) => saveButton.interactable = interactable;

    /// <summary>Null or empty hides the message.</summary>
    public void ShowMessage(string text)
    {
        messageText.gameObject.SetActive(!string.IsNullOrEmpty(text));
        messageText.text = text;
    }

    // Button OnClick
    public void Save() => SaveClicked?.Invoke(input.text);

    private void OnInputChanged(string text) => InputChanged?.Invoke(text);
}
