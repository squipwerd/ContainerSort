using System;
using Il2CppScheduleOne;
using Il2CppScheduleOne.Platform;
using Il2CppScheduleOne.UI;
using Il2CppTMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Localization.Components;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace ContainerSort;

/// <summary>A copy of the menu's Done button, so it looks and scales the same. One per menu, reused on every opening.</summary>
internal sealed class SortButton
{
    private const string Label = "SORT";

    private readonly StorageMenu _menu;
    private readonly RectTransform _root;
    private readonly RectTransform _titleBackdrop;
    private readonly TextMeshProUGUI _text;
    private readonly UnityAction _clicked; // kept so it lives as long as the button
    private float _resetAt;
    private bool _shown;

    public SortButton(StorageMenu menu, Action onClick)
    {
        _menu = menu;
        // The menu is hidden at this point, so nothing on the copy has started running and parts can be removed cleanly.
        var copy = Object.Instantiate(menu.CloseButtonContainer.gameObject, menu.Container, false);
        copy.name = "ContainerSort Button";
        copy.SetActive(false);

        // Left in place, these would change our text back to Done, show the button when it should be hidden, and
        // add it to controller navigation.
        foreach (var c in copy.GetComponentsInChildren<LocalizeStringEvent>(true)) Object.DestroyImmediate(c);
        foreach (var c in copy.GetComponentsInChildren<PlatformConditionalActive>(true)) Object.DestroyImmediate(c);
        foreach (var c in copy.GetComponentsInChildren<UISelectable>(true)) Object.DestroyImmediate(c);

        _clicked = onClick;
        var button = copy.GetComponentInChildren<Button>(true);
        button.onClick = new Button.ButtonClickedEvent(); // drops the copied "close the menu" action
        button.onClick.AddListener(_clicked);

        _text = copy.GetComponentInChildren<TextMeshProUGUI>(true);
        _text.text = Label;
        _root = copy.GetComponent<RectTransform>();
        _titleBackdrop = menu.Container.Find("Shade")?.TryCast<RectTransform>();
    }

    public bool IsFor(StorageMenu menu) => _root != null && _menu != null && _menu.Pointer == menu.Pointer;

    /// <summary>Called every frame: shows the button when wanted, wherever the game shows Done (hidden on a controller).</summary>
    public void Update(bool show)
    {
        show = show && _menu.CloseButtonContainer.gameObject.activeSelf;
        if (show) Place();
        if (show && _resetAt > Time.unscaledTime) return; // still showing an answer
        if (_resetAt > 0f)
        {
            _text.text = Label;
            _resetAt = 0f;
        }
        if (show == _shown) return;
        _root.gameObject.SetActive(show);
        _shown = show;
    }

    /// <summary>Shows a short answer on the button for a moment.</summary>
    public void Say(string message)
    {
        _text.text = message;
        _resetAt = Time.unscaledTime + 1.5f;
    }

    private void Place()
    {
        var text = Math.Max(_menu.TitleLabel.preferredWidth, _menu.SubtitleLabel.preferredWidth);
        if (_titleBackdrop != null) text = Math.Max(text, _titleBackdrop.rect.width);
        var backdrop = 0f;
        for (var i = 0; i < _root.childCount; i++)
            backdrop = Math.Max(backdrop, _root.GetChild(i).Cast<RectTransform>().rect.width);

        var (x, y) = ButtonLayout.Place(text / 2f, _menu.TitleLabel.rectTransform.anchoredPosition.y,
            Math.Max(backdrop, _root.rect.width) / 2f, _menu.Container.rect.width / 2f);
        var position = new Vector2(x, y);
        if (_root.anchoredPosition != position) _root.anchoredPosition = position;
    }
}
