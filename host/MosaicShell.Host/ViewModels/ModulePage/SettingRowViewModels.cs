using System.Collections.ObjectModel;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MosaicShell.Core.Capabilities.BuiltIn;
using MosaicShell.Core.HostPlatform;
using MosaicShell.Core.Modules.Settings;
using MosaicShell.Core.Modules.Tessera;
using MosaicShell.Core.Services;
using MosaicShell.Host.Input;

namespace MosaicShell.Host.ViewModels.ModulePage
{
    /// <summary>
    /// One row of a module page, drawn from its <see cref="SettingRow"/>. A change goes to the page, which saves it
    /// (after the row kind's pause) and runs what follows; the row then shows the value as saved.
    /// </summary>
    public abstract partial class SettingRowViewModel(ModulePageViewModel page, SettingRow row, SettingAvailability availability)
        : ObservableObject
    {
        private bool _loading;

        public SettingRow Row { get; } = row;

        public string Key => Row.Key;

        public string Label => Row.Label;

        public string Description => Row.Description ?? "";

        public bool HasDescription => !string.IsNullOrEmpty(Row.Description);

        /// <summary>Said before a change that only shows after a restart.</summary>
        public string Note => ModuleSettingsApplyPolicy.BeforeChangeNote(Row.Apply) ?? "";

        public bool HasNote => Note.Length > 0;

        /// <summary>False when the desktop cannot do it, or when the other settings make no use of it: greyed out.</summary>
        public bool IsAvailable => availability.IsAvailable && WhyUnused is null;

        public string UnavailableReason => availability.Reason ?? WhyUnused ?? "";

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsAvailable), nameof(UnavailableReason))]
        private string? _whyUnused;

        [ObservableProperty] private bool _isVisible = true;

        protected ModulePageViewModel Page { get; } = page;

        /// <summary>Shows <paramref name="value"/> without treating it as a change.</summary>
        internal void Load(object value)
        {
            _loading = true;
            try
            {
                Apply(value);
            }
            finally
            {
                _loading = false;
            }
        }

        protected abstract void Apply(object value);

        protected void Changed(object value)
        {
            if (!_loading)
            {
                Page.Commit(this, value);
            }
        }
    }

    public sealed partial class ToggleRowViewModel(ModulePageViewModel page, SettingRow row, SettingAvailability availability)
        : SettingRowViewModel(page, row, availability)
    {
        [ObservableProperty] private bool _value;

        protected override void Apply(object value)
        {
            Value = (bool)value;
        }

        partial void OnValueChanged(bool value)
        {
            Changed(value);
        }
    }

    /// <summary>One entry of a choice's list. One that does not go with the other settings is greyed out and says why.</summary>
    public sealed partial class ChoiceOptionViewModel(SettingOption option) : ObservableObject
    {
        public string Value => option.Value;

        public string Label => WhyNot is null ? option.Label : $"{option.Label} ({WhyNot})";

        public bool IsUsable => WhyNot is null;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(Label), nameof(IsUsable))]
        private string? _whyNot;
    }

    /// <summary>A choice or a style: one of the row's options.</summary>
    public sealed partial class ChoiceRowViewModel(ModulePageViewModel page, SettingRow row, SettingAvailability availability)
        : SettingRowViewModel(page, row, availability)
    {
        public IReadOnlyList<ChoiceOptionViewModel> Options { get; } = [.. row.Options.Select(o => new ChoiceOptionViewModel(o))];

        [ObservableProperty] private ChoiceOptionViewModel? _selected;

        protected override void Apply(object value)
        {
            string id = (string)value;
            Selected = Options.FirstOrDefault(o => o.Value.Equals(id, StringComparison.OrdinalIgnoreCase)) ?? Options.FirstOrDefault();
        }

        partial void OnSelectedChanged(ChoiceOptionViewModel? value)
        {
            if (value is not null)
            {
                Changed(value.Value);
            }
        }
    }

    public sealed partial class NumberRowViewModel(ModulePageViewModel page, SettingRow row, SettingAvailability availability)
        : SettingRowViewModel(page, row, availability)
    {
        public double Minimum => Row.Min ?? 0;

        public double Maximum => Row.Max ?? 100;

        public double Step => Row.Step ?? 1;

        public string Unit => Row.Unit ?? "";

        [ObservableProperty] private double _value;

        /// <summary>The value as the slider shows it: decimals only when the step has them (3.5 s, but 90 s).</summary>
        public string ValueText => $"{Value.ToString(Step % 1 == 0 ? "0" : "0.0#", System.Globalization.CultureInfo.CurrentCulture)} {Unit}".Trim();

        protected override void Apply(object value)
        {
            Value = (double)value;
        }

        partial void OnValueChanged(double value)
        {
            OnPropertyChanged(nameof(ValueText));
            Changed(value);
        }
    }

    /// <summary>A colour, set with hue, saturation and brightness sliders or typed as <c>#RRGGBB</c>.</summary>
    public sealed partial class ColorRowViewModel(ModulePageViewModel page, SettingRow row, SettingAvailability availability)
        : SettingRowViewModel(page, row, availability)
    {
        private bool _syncing;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(Swatch))]
        private Color _color;

        [ObservableProperty] private string _hex = "";
        [ObservableProperty] private double _hue;
        [ObservableProperty] private double _saturation;
        [ObservableProperty] private double _brightness;

        public IBrush Swatch => new ImmutableSolidColorBrush(Color);

        protected override void Apply(object value)
        {
            // The colour as saved is the one shown: the sliders keep a hue that a grey cannot hold.
            string saved = (string)value;
            if (saved != HexOf(Color) || Hex.Length == 0)
            {
                Show(Color.Parse(saved), moveSliders: true);
            }

            Hex = saved;
        }

        partial void OnHexChanged(string value)
        {
            string typed = TesseraAccentColor.NormalizeOrEmpty(value);
            if (!_syncing && typed.Length > 0 && typed != HexOf(Color))
            {
                Show(Color.Parse(typed), moveSliders: true);
                Changed(typed);
            }
        }

        partial void OnHueChanged(double value)
        {
            TakeSliders();
        }

        partial void OnSaturationChanged(double value)
        {
            TakeSliders();
        }

        partial void OnBrightnessChanged(double value)
        {
            TakeSliders();
        }

        private void TakeSliders()
        {
            if (_syncing)
            {
                return;
            }

            Show(new HsvColor(1, Hue, Saturation / 100, Brightness / 100).ToRgb(), moveSliders: false);
            _syncing = true;
            Hex = HexOf(Color);
            _syncing = false;
            Changed(Hex);
        }

        private void Show(Color color, bool moveSliders)
        {
            Color = color;
            if (moveSliders)
            {
                HsvColor hsv = color.ToHsv();
                _syncing = true;
                Hue = hsv.H;
                Saturation = hsv.S * 100;
                Brightness = hsv.V * 100;
                _syncing = false;
            }
        }

        private static string HexOf(Color color)
        {
            return $"#{color.R:X2}{color.G:X2}{color.B:X2}";
        }
    }

    /// <summary>Takes the next key press as a shortcut, for one row or for one entry of a list.</summary>
    /// <param name="page">Hands its key presses to the one that listens.</param>
    /// <param name="idleHint">What to say while it does not listen.</param>
    /// <param name="chosen">Called with the shortcut.</param>
    public sealed partial class ShortcutListener(ModulePageViewModel page, string idleHint, Action<string> chosen) : ObservableObject
    {
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(Hint))]
        private bool _isCapturing;

        /// <summary>What was wrong with the last try, while it listens.</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(Hint))]
        private string? _refusal;

        /// <summary>Where the shortcut in use does not work; empty when it always does.</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(Hint))]
        private string _limit = "";

        /// <summary>Called with the shortcut in use.</summary>
        public void ShowLimitOf(string gesture)
        {
            Limit = page.Hotkeys.TakesFromSystem.Contains(gesture) ? HostPlatformText.Current.TakenShortcut(gesture) : "";
        }

        public string Hint => !IsCapturing ? $"{idleHint} {Limit}".Trim() : Refusal ?? "Press the shortcut now. Esc cancels.";

        [RelayCommand]
        private void Begin()
        {
            page.CapturingHotkey?.Cancel();
            IsCapturing = true;
            Refusal = null;
            page.CapturingHotkey = this;
            foreach (string gesture in page.Hotkeys.TakesFromSystem)
            {
                _ = HotkeyGestureParser.TryParse(gesture, out ModifierKeys modifiers, out int key);
                _ = page.Hotkeys.Register(HeardAs(gesture), modifiers, key, () => Dispatcher.UIThread.Post(() => Hear(gesture)));
            }
        }

        private static string HeardAs(string gesture)
        {
            return "capture:" + gesture;
        }

        private void Hear(string gesture)
        {
            if (IsCapturing)
            {
                Capture(gesture);
            }
        }

        [RelayCommand]
        public void Cancel()
        {
            if (IsCapturing)
            {
                IsCapturing = false;
                page.CapturingHotkey = null;
                foreach (string gesture in page.Hotkeys.TakesFromSystem)
                {
                    page.Hotkeys.Unregister(HeardAs(gesture));
                }
            }
        }

        /// <summary>Takes a key press while capturing; true when the press was used.</summary>
        public bool TryCapture(KeyEventArgs e)
        {
            if (!IsCapturing)
            {
                return false;
            }

            if (e.Key == Avalonia.Input.Key.Escape)
            {
                Cancel();
                e.Handled = true;
                return true;
            }

            if (!HotkeyCapture.TryFormat(e, out string gesture))
            {
                return false;
            }

            e.Handled = true;
            Capture(gesture);
            return true;
        }

        /// <summary>Uses <paramref name="gesture"/> as the new shortcut unless the OS keeps it.</summary>
        public void Capture(string gesture)
        {
            if (HotkeyGestureParser.IsLikelyOsReserved(gesture))
            {
                Refusal = HostPlatformText.Current.ReservedShortcut(gesture);
                return;
            }

            Cancel();
            chosen(gesture);
        }
    }

    public sealed partial class HotkeyRowViewModel : SettingRowViewModel
    {
        public HotkeyRowViewModel(ModulePageViewModel page, SettingRow row, SettingAvailability availability)
            : base(page, row, availability)
        {
            Listener = new ShortcutListener(page, "Choose Change, then press the new shortcut.", Use);
        }

        public ShortcutListener Listener { get; }

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(GestureText), nameof(CanClear))]
        private string _gesture = "";

        public string GestureText => Gesture.Length > 0 ? Gesture : "None";

        partial void OnGestureChanged(string value)
        {
            Listener.ShowLimitOf(value);
        }

        public bool CanClear => Row.CanBeEmpty && Gesture.Length > 0;

        [RelayCommand]
        private void Clear()
        {
            Listener.Cancel();
            Use("");
        }

        private void Use(string gesture)
        {
            Gesture = gesture;
            Changed(gesture);
        }

        protected override void Apply(object value)
        {
            Gesture = (string)value;
        }
    }

    /// <summary>A list of texts picked from the launch targets (Inlay's pins).</summary>
    public sealed partial class PictureRowViewModel(ModulePageViewModel page, SettingRow row, SettingAvailability availability)
        : SettingRowViewModel(page, row, availability)
    {
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(FileName), nameof(HasPicture))]
        private string _path = "";

        public string FileName => HasPicture ? System.IO.Path.GetFileName(Path) : "None";

        public bool HasPicture => Path.Length > 0;

        protected override void Apply(object value)
        {
            Path = (string)value;
        }

        public void Choose(string path)
        {
            Path = path;
            Changed(path);
        }

        [RelayCommand]
        private void Remove()
        {
            Choose("");
        }
    }

    public sealed partial class TextListRowViewModel(ModulePageViewModel page, SettingRow row, SettingAvailability availability)
        : SettingRowViewModel(page, row, availability)
    {
        public ObservableCollection<string> Items { get; } = [];

        public IReadOnlyList<string> Choices => Page.LaunchTargetLabels;

        [ObservableProperty] private string _query = "";

        public bool IsEmpty => Items.Count == 0;

        protected override void Apply(object value)
        {
            Items.Clear();
            foreach (string item in (IReadOnlyList<string>)value)
            {
                Items.Add(item);
            }

            OnPropertyChanged(nameof(IsEmpty));
        }

        [RelayCommand]
        private void Add()
        {
            if (!Page.TryResolveLaunchTarget(Query, out string item, out _)
                || Items.Contains(item, StringComparer.OrdinalIgnoreCase))
            {
                return;
            }

            Items.Add(item);
            Query = "";
            Push();
        }

        [RelayCommand]
        private void Remove(string? item)
        {
            if (item is not null && Items.Remove(item))
            {
                Push();
            }
        }

        private void Push()
        {
            OnPropertyChanged(nameof(IsEmpty));
            Changed((IReadOnlyList<string>)[.. Items]);
        }
    }

    /// <summary>One entry of a list of named targets.</summary>
    public sealed partial class ActionItemViewModel : ObservableObject
    {
        private readonly Action _changed;

        public ActionItemViewModel(ModulePageViewModel page, SettingPair pair, bool canHaveShortcut, Action changed)
        {
            (Pair, CanHaveShortcut, _changed) = (pair, canHaveShortcut, changed);
            Listener = new ShortcutListener(page, "", Use);
        }

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasShortcut), nameof(ShortcutText))]
        private SettingPair _pair;

        public bool CanHaveShortcut { get; }

        public ShortcutListener Listener { get; }

        public bool HasShortcut => !string.IsNullOrEmpty(Pair.Shortcut);

        public string ShortcutText => HasShortcut ? Pair.Shortcut! : "Add shortcut";

        [RelayCommand]
        private void ClearShortcut()
        {
            Listener.Cancel();
            Use("");
        }

        private void Use(string gesture)
        {
            Pair = Pair with { Shortcut = gesture };
            _changed();
        }
    }

    /// <summary>A list of named targets (Chord's actions).</summary>
    public sealed partial class ActionListRowViewModel(ModulePageViewModel page, SettingRow row, SettingAvailability availability)
        : SettingRowViewModel(page, row, availability)
    {
        public ObservableCollection<ActionItemViewModel> Items { get; } = [];

        public IReadOnlyList<string> Choices => Page.LaunchTargetLabels;

        [ObservableProperty] private string _name = "";
        [ObservableProperty] private string _query = "";

        public bool IsEmpty => Items.Count == 0;

        private ActionItemViewModel Item(SettingPair pair)
        {
            return new ActionItemViewModel(Page, pair, Row.HasShortcuts, Push);
        }

        protected override void Apply(object value)
        {
            IReadOnlyList<SettingPair> pairs = (IReadOnlyList<SettingPair>)value;
            if (Items.Select(i => i.Pair).SequenceEqual(pairs))
            {
                // The same entries: one of them may be waiting for its shortcut.
                return;
            }

            Items.Clear();
            foreach (SettingPair pair in pairs)
            {
                Items.Add(Item(pair));
            }

            OnPropertyChanged(nameof(IsEmpty));
        }

        [RelayCommand]
        private void Add()
        {
            if (!Page.TryResolveLaunchTarget(Query, out string target, out string display))
            {
                return;
            }

            Items.Add(Item(new SettingPair(string.IsNullOrWhiteSpace(Name) ? display : Name.Trim(), target, Row.HasShortcuts ? "" : null)));
            Name = "";
            Query = "";
            Push();
        }

        [RelayCommand]
        private void Remove(ActionItemViewModel? item)
        {
            if (item is not null && Items.Remove(item))
            {
                item.Listener.Cancel();
                Push();
            }
        }

        private void Push()
        {
            OnPropertyChanged(nameof(IsEmpty));
            Changed((IReadOnlyList<SettingPair>)[.. Items.Select(i => i.Pair)]);
        }
    }

    /// <summary>
    /// A custom slot: a control the Hub supplies for a <see cref="SettingKind.Custom"/> row. It has no value of its
    /// own; its control saves through <see cref="Commit"/>, which changes only the fields it owns.
    /// </summary>
    public class CustomRowViewModel(ModulePageViewModel page, SettingRow row, SettingAvailability availability)
        : SettingRowViewModel(page, row, availability)
    {
        protected override void Apply(object value)
        {
        }

        /// <summary>Saves <paramref name="change"/> to the settings, after <paramref name="debounceMs"/> of quiet.</summary>
        public void Commit(Action<object> change, int debounceMs)
        {
            Page.CommitCustom(this, change, debounceMs);
        }
    }
}
