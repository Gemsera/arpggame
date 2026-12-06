using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game.Dev
{
    /// <summary>The kinds of console line, each with its own colour (DevConsole.uss).</summary>
    public enum DevLineKind
    {
        Sent,
        Ok,
        Error,
        Info,
    }

    /// <summary>
    /// The dev console's UI from DevConsole.uxml (an instance in CombatHud.uxml): a scrolling log and a one-line text
    /// field. Raises <see cref="Submitted"/> on Enter and <see cref="HistoryUp"/> / <see cref="HistoryDown"/> on the arrow
    /// keys; never lets a backquote into the field (it's the toggle key). Keeps at most <see cref="MaxLines"/> log lines.
    /// </summary>
    public sealed class DevConsoleView
    {
        public const int MaxLines = 200;

        private const string LineClass = "dev-line";

        private readonly VisualElement _panel;
        private readonly ScrollView _log;
        private readonly TextField _input;

        public event Action<string> Submitted;
        public event Action HistoryUp;
        public event Action HistoryDown;

        private DevConsoleView(VisualElement panel, ScrollView log, TextField input)
        {
            _panel = panel;
            _log = log;
            _input = input;
            _input.RegisterCallback<KeyDownEvent>(OnKeyDown, TrickleDown.TrickleDown);
            _input.RegisterValueChangedCallback(OnValueChanged);
        }

        /// <summary>The view, or null (with an error) when the root is missing one of the named elements.</summary>
        public static DevConsoleView TryCreate(VisualElement root)
        {
            if (root == null)
                return null;
            var panel = root.Q<VisualElement>("dev-console-panel");
            var log = root.Q<ScrollView>("dev-console-log");
            var input = root.Q<TextField>("dev-console-input");
            if (panel == null || log == null || input == null)
            {
                Debug.LogError("[Dev] The dev console instance is missing elements (dev-console-panel, dev-console-log, " +
                               "dev-console-input). Is it DevConsole.uxml?");
                return null;
            }
            return new DevConsoleView(panel, log, input);
        }

        /// <summary>The panel that takes clicks, for picking.</summary>
        public VisualElement Panel => _panel;

        public bool IsOpen { get; private set; }

        public string Text
        {
            get => _input.value ?? "";
            set
            {
                string text = StripBackquotes(value ?? "");
                _input.SetValueWithoutNotify(text);
                _input.SelectRange(text.Length, text.Length); // caret at the end, as after typing
            }
        }

        public void SetOpen(bool open)
        {
            if (open == IsOpen)
                return;
            IsOpen = open;
            _panel.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
            if (open)
                FocusInput();
            else
                _input.Blur();
        }

        /// <summary>Gives the text field the keyboard (next UI update, once it is displayed).</summary>
        public void FocusInput() => _input.schedule.Execute(() => { if (IsOpen) _input.Focus(); });

        /// <summary>True when nothing in the panel's UI has the keyboard (the player clicked elsewhere).</summary>
        public bool NothingFocused => _input.focusController == null || _input.focusController.focusedElement == null;

        public void Append(string text, DevLineKind kind)
        {
            var line = new Label(text ?? "");
            line.AddToClassList(LineClass);
            line.AddToClassList(LineClass + "--" + kind.ToString().ToLowerInvariant());
            line.enableRichText = false;
            _log.Add(line);
            while (_log.contentContainer.childCount > MaxLines)
                _log.contentContainer.RemoveAt(0);
            _log.schedule.Execute(() => _log.ScrollTo(line)); // after layout, so the new line has its size
        }

        private void OnKeyDown(KeyDownEvent evt)
        {
            switch (evt.keyCode)
            {
                case KeyCode.Return:
                case KeyCode.KeypadEnter:
                    Submitted?.Invoke(Text);
                    evt.StopPropagation();
                    FocusInput();
                    return;
                case KeyCode.UpArrow:
                    HistoryUp?.Invoke();
                    evt.StopPropagation();
                    return;
                case KeyCode.DownArrow:
                    HistoryDown?.Invoke();
                    evt.StopPropagation();
                    return;
            }
            if (evt.character == '`' || evt.keyCode == KeyCode.BackQuote)
                evt.StopPropagation();
        }

        private void OnValueChanged(ChangeEvent<string> evt)
        {
            string clean = StripBackquotes(evt.newValue ?? "");
            if (clean != evt.newValue)
                _input.SetValueWithoutNotify(clean);
        }

        private static string StripBackquotes(string text) => text.IndexOf('`') < 0 ? text : text.Replace("`", "");
    }
}
