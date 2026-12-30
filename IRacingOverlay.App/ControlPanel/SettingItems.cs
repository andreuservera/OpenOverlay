using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using IRacingOverlay.App.About;
using IRacingOverlay.App.Diagnostics;
using IRacingOverlay.App.Overlay;
using IRacingOverlay.App.ViewModels;

namespace IRacingOverlay.App.ControlPanel;

/// <summary>
/// A single configurable option, independent of how it is drawn. Each concrete kind pairs a value
/// with the callback that writes it through to the live options object and its store — the control
/// panel never reaches into a widget directly, and the widget never learns that a control panel
/// exists.
///
/// The rendering side is one implicit DataTemplate per concrete type in ControlPanelTheme.xaml, so
/// adding a new kind of control to the entire application is exactly two things: a class here and a
/// template there. Adding a new *option* to an existing widget is one line in ControlPanelSchema.
/// </summary>
public abstract class SettingItem : INotifyPropertyChanged
{
    protected SettingItem(string label, string? hint)
    {
        Label = label;
        _hint = hint;
    }

    public string Label { get; }

    private string? _hint;

    /// <summary>One sentence explaining what the option changes, shown under the label. Optional:
    /// self-evident settings are better off without a line of text repeating their own name. Settable
    /// for a hint that states the current value ("M · 100 % of the standard size").</summary>
    public string? Hint
    {
        get => _hint;
        internal set
        {
            if (_hint == value)
            {
                return;
            }

            _hint = value;
            OnPropertyChanged();
        }
    }

    /// <summary>A sentence shown on hover instead of under the label: what helps now and then, but isn't
    /// needed to know what the option is.</summary>
    public string? Tip { get; init; }

    /// <summary>Where the setting lives ("Standings › Columns › "), stamped when its page is built.</summary>
    internal string TracePath { get; set; } = "";

    private bool _isHighlighted;

    /// <summary>Lit for a moment after a search result leads here, so the eye lands on the row the
    /// search was for rather than somewhere near it.</summary>
    public bool IsHighlighted
    {
        get => _isHighlighted;
        set
        {
            if (_isHighlighted == value)
            {
                return;
            }

            _isHighlighted = value;
            OnPropertyChanged();
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>The same setting as it comes, built from untouched options, when the page knows it:
    /// what <see cref="IsModified"/> compares with and a section's Reset puts back.</summary>
    internal SettingItem? Default { get; set; }

    /// <summary>Differs from how it came: its section then offers Reset.</summary>
    public bool IsModified => Default is not null && SettingDefaults.KeyOf(this) != SettingDefaults.KeyOf(Default);

    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        // Any change to what the setting holds may make it differ from its default, or stop differing.
        if (propertyName is not (nameof(IsModified) or nameof(IsHighlighted) or nameof(Hint)) && Default is not null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsModified)));
        }
    }

    /// <summary>Records a change in the activity trail, before it is applied, so a change that fails is still on record.</summary>
    protected void Trace(string value) => AppLog.Activity("Settings", $"{TracePath}{Label}: {value}");
}

/// <summary>An on/off option, drawn as a switch.</summary>
public sealed class ToggleSetting : SettingItem
{
    private readonly Action<bool> _apply;
    private bool _value;

    public ToggleSetting(string label, string? hint, bool value, Action<bool> apply)
        : base(label, hint)
    {
        _value = value;
        _apply = apply;
    }

    public bool Value
    {
        get => _value;
        set
        {
            if (_value == value)
            {
                return;
            }

            _value = value;
            OnPropertyChanged();
            Trace(value ? "on" : "off");
            _apply(value);
        }
    }
}

/// <summary>One of a short list of named alternatives, drawn as a dropdown.</summary>
public sealed class ChoiceSetting : SettingItem
{
    private readonly Action<int> _apply;
    private int _selectedIndex;

    public ChoiceSetting(string label, string? hint, IReadOnlyList<string> options, int selectedIndex, Action<int> apply)
        : base(label, hint)
    {
        Options = options;
        _selectedIndex = Math.Clamp(selectedIndex, 0, Math.Max(0, options.Count - 1));
        _apply = apply;
    }

    public IReadOnlyList<string> Options { get; }

    public int SelectedIndex
    {
        get => _selectedIndex;
        set
        {
            // A ComboBox reports -1 while its ItemsSource is being swapped; treating that as a real
            // choice would write a garbage value straight into the store.
            if (value < 0 || _selectedIndex == value)
            {
                return;
            }

            _selectedIndex = value;
            OnPropertyChanged();
            Trace(value < Options.Count ? Options[value] : value.ToString(CultureInfo.InvariantCulture));
            _apply(value);
        }
    }
}

/// <summary>Same data as <see cref="ChoiceSetting"/>, drawn as a segmented control instead. Used
/// where seeing the whole range at once is part of the information — the XS…XL size ladder.</summary>
public sealed class SegmentedSetting : SettingItem
{
    private readonly Action<int> _apply;
    private int _selectedIndex;

    public SegmentedSetting(string label, string? hint, IReadOnlyList<string> options, int selectedIndex, Action<int> apply)
        : base(label, hint)
    {
        Options = options;
        _selectedIndex = Math.Clamp(selectedIndex, 0, Math.Max(0, options.Count - 1));
        _apply = apply;
    }

    public IReadOnlyList<string> Options { get; }

    public int SelectedIndex
    {
        get => _selectedIndex;
        set
        {
            if (value < 0 || _selectedIndex == value)
            {
                return;
            }

            _selectedIndex = value;
            OnPropertyChanged();
            Trace(value < Options.Count ? Options[value] : value.ToString(CultureInfo.InvariantCulture));
            _apply(value);
        }
    }

    /// <summary>Reflects a change made somewhere else (the widget's own +/- control) back into the
    /// selector without re-firing the callback that would write it straight back out again.</summary>
    public void SyncTo(int index)
    {
        if (index < 0 || _selectedIndex == index)
        {
            return;
        }

        _selectedIndex = index;
        OnPropertyChanged(nameof(SelectedIndex));
    }
}

/// <summary>A number with a stepper. Typed input is deliberately lenient: an entry is only applied
/// once it parses inside the allowed range, so an empty box or a half-typed "1." on the way to
/// "1.5" leaves the previous value alone rather than being rewritten under the user.</summary>
public sealed class NumberSetting : SettingItem
{
    private readonly Action<double> _apply;
    private double _value;
    private string _text;

    public NumberSetting(
        string label,
        string? hint,
        double value,
        double minimum,
        double maximum,
        double step,
        string format,
        string? unit,
        Action<double> apply)
        : base(label, hint)
    {
        Minimum = minimum;
        Maximum = maximum;
        Step = step;
        Format = format;
        Unit = unit;
        _value = Math.Clamp(value, minimum, maximum);
        _text = _value.ToString(format, CultureInfo.InvariantCulture);
        _apply = apply;

        IncrementCommand = new RelayCommand(() => Nudge(+1));
        DecrementCommand = new RelayCommand(() => Nudge(-1));
    }

    public double Minimum { get; }
    public double Maximum { get; }
    public double Step { get; }
    public string Format { get; }
    public string? Unit { get; }

    public ICommand IncrementCommand { get; }
    public ICommand DecrementCommand { get; }

    public double Value
    {
        get => _value;
        private set
        {
            var clamped = Math.Clamp(value, Minimum, Maximum);
            if (_value.Equals(clamped))
            {
                return;
            }

            _value = clamped;
            OnPropertyChanged();
            Trace(clamped.ToString(Format, CultureInfo.InvariantCulture) + (Unit is null ? "" : " " + Unit));
            _apply(clamped);
        }
    }

    /// <summary>What the box actually contains. Kept separate from <see cref="Value"/> so mid-typing
    /// states survive: the text is whatever was typed, the value only tracks it once it's valid.</summary>
    public string Text
    {
        get => _text;
        set
        {
            if (_text == value)
            {
                return;
            }

            _text = value;
            OnPropertyChanged();

            // Both separators accepted: the box shows invariant formatting, but a user on a
            // comma-decimal locale will reasonably type a comma.
            var normalized = value.Replace(',', '.');
            if (double.TryParse(normalized, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed) &&
                parsed >= Minimum && parsed <= Maximum)
            {
                Value = parsed;
            }
        }
    }

    private void Nudge(int direction)
    {
        var next = Math.Clamp(Value + (direction * Step), Minimum, Maximum);
        Value = next;
        SetText(next.ToString(Format, CultureInfo.InvariantCulture));
    }

    private void SetText(string text)
    {
        _text = text;
        OnPropertyChanged(nameof(Text));
    }
}

/// <summary>A continuous value with a slider and a live percentage readout. Right whenever the
/// question is "how much" rather than "which one" — the answer is judged by looking at the result,
/// not by picking a number, so the control has to be draggable while the preview updates.</summary>
public sealed class SliderSetting : SettingItem
{
    private readonly Action<double> _apply;
    private readonly Func<double, string>? _format;
    private double _value;

    public SliderSetting(
        string label,
        string? hint,
        double value,
        double minimum,
        double maximum,
        double step,
        Action<double> apply,
        Func<double, string>? format = null)
        : base(label, hint)
    {
        _format = format;
        Minimum = minimum;
        Maximum = maximum;
        Step = step;
        _value = Math.Clamp(value, minimum, maximum);
        _apply = apply;
        StepDownCommand = new RelayCommand(() => Value -= Step);
        StepUpCommand = new RelayCommand(() => Value += Step);
    }

    /// <summary>A − and a + either side of the slider, and the wheel over it, each a step at a time:
    /// for a value set to the unit (a widget's size) rather than judged by eye.</summary>
    public bool HasSteppers { get; init; }

    public ICommand StepDownCommand { get; }

    public ICommand StepUpCommand { get; }

    public double Minimum { get; }
    public double Maximum { get; }
    public double Step { get; }

    public double Value
    {
        get => _value;
        set
        {
            var clamped = Math.Clamp(value, Minimum, Maximum);
            if (_value.Equals(clamped))
            {
                return;
            }

            _value = clamped;
            OnPropertyChanged();
            OnPropertyChanged(nameof(Display));
            OnPropertyChanged(nameof(Text));
            _apply(clamped);
        }
    }

    /// <summary>The value beside the slider; a percentage unless the setting formats it itself.</summary>
    public string Display => _format?.Invoke(Value) ?? (Value * 100).ToString("0", CultureInfo.InvariantCulture) + "%";

    /// <summary>The value as a field to type in, for when the slider is too coarse to hit "73 %". Takes
    /// the number in whatever is typed ("73", "73%", "0,5"), as a percentage where the slider shows
    /// one; anything without a number, or out of range, comes back as the current value.</summary>
    public string Text
    {
        get => Display;
        set
        {
            var digits = new string(value.Where(c => char.IsDigit(c) || c is '.' or ',' or '-').ToArray()).Replace(',', '.');
            if (double.TryParse(digits, NumberStyles.Float, CultureInfo.InvariantCulture, out var number))
            {
                var typed = _format is null ? number / 100 : number;
                Value = Math.Round(typed / Step, MidpointRounding.AwayFromZero) * Step;
            }

            // Always shown back as the slider has it, so the field never holds what wasn't applied.
            OnPropertyChanged();
        }
    }
}

/// <summary>One toggle inside a <see cref="ChipGroupSetting"/>.</summary>
public sealed class ChipSetting : INotifyPropertyChanged
{
    private readonly Action<bool> _apply;
    private bool _value;

    public ChipSetting(string label, string? hint, bool value, Action<bool> apply)
    {
        Label = label;
        Hint = hint;
        _value = value;
        _apply = apply;
    }

    public string Label { get; }
    public string? Hint { get; }

    /// <summary>See <see cref="SettingItem.TracePath"/>; includes the chip group's own label.</summary>
    internal string TracePath { get; set; } = "";

    public bool Value
    {
        get => _value;
        set
        {
            if (_value == value)
            {
                return;
            }

            _value = value;
            OnPropertyChanged();
            AppLog.Activity("Settings", $"{TracePath}{Label}: {(value ? "on" : "off")}");
            _apply(value);
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}

/// <summary>A set of peer toggles — "which of these are on" — shown as one row and switch each, like
/// a reorder list without the grip: for elements whose order is the widget's own (flag types,
/// weather readouts, the fuel headline).</summary>
public sealed class ChipGroupSetting : SettingItem
{
    public ChipGroupSetting(string label, string? hint, IReadOnlyList<ChipSetting> chips)
        : base(label, hint)
    {
        Chips = chips;
        foreach (var chip in chips)
        {
            chip.PropertyChanged += (_, _) => OnPropertyChanged(nameof(Chips));
        }
    }

    public IReadOnlyList<ChipSetting> Chips { get; }
}

/// <summary>One entry in a <see cref="ReorderListSetting"/>: its show/hide switch and, for an entry
/// that carries a second part (a table's iRating and its delta, a licence and its points), that
/// part's switch too.</summary>
public sealed class ReorderListItem : INotifyPropertyChanged
{
    private bool _isDragging;

    public ReorderListItem(Enum key, ChipSetting visible, ChipSetting? companion = null)
    {
        Key = key;
        Visible = visible;
        Companion = companion;
    }

    /// <summary>What the entry stands for: a table column, a bar field.</summary>
    public Enum Key { get; }

    public ChipSetting Visible { get; }

    public ChipSetting? Companion { get; }

    /// <summary>The companion is a gain or loss, so its chip is led by the table's up and down arrows.</summary>
    public bool CompanionIsTrend { get; init; }

    public string Label => Visible.Label;

    /// <summary>True while the row is being dragged, so the list can lift it.</summary>
    public bool IsDragging
    {
        get => _isDragging;
        set
        {
            if (_isDragging != value)
            {
                _isDragging = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsDragging)));
            }
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}

/// <summary>
/// Things shown side by side (a table's columns, a bar's fields) as a list to reorder by dragging,
/// each row with its show/hide switch.
/// While a row is dragged only the list moves; the new order is applied once, on release, so a
/// drag is one change (one save, one undo step) however far it travels.
/// </summary>
public sealed class ReorderListSetting : SettingItem
{
    private readonly Action<IReadOnlyList<Enum>> _apply;
    private readonly IReadOnlyList<Enum>? _defaultOrder;
    private readonly Func<IReadOnlyList<Enum>, IEnumerable<Enum>>? _normalize;
    private IReadOnlyList<Enum> _applied;

    /// <param name="defaultOrder">The order the list comes in, for "Reset order"; null hides it.</param>
    /// <param name="normalize">Puts an order the widget wouldn't use as given into the one it would,
    /// so the list always shows the widget's.</param>
    public ReorderListSetting(
        string label,
        string? hint,
        IEnumerable<ReorderListItem> items,
        Action<IReadOnlyList<Enum>> apply,
        IEnumerable<Enum>? defaultOrder = null,
        Func<IReadOnlyList<Enum>, IEnumerable<Enum>>? normalize = null)
        : base(label, hint)
    {
        _normalize = normalize;
        Items = new ObservableCollection<ReorderListItem>(items);
        _applied = Order;
        _apply = apply;
        _defaultOrder = defaultOrder?.ToList();
        foreach (var item in Items)
        {
            item.Visible.PropertyChanged += (_, _) =>
            {
                Split();
                OnPropertyChanged(nameof(Items));
            };
            if (item.Companion is { } companion)
            {
                companion.PropertyChanged += (_, _) => OnPropertyChanged(nameof(Items));
            }
        }

        Split();
        ShowAllCommand = new RelayCommand(() => SetAll(true));
        HideAllCommand = new RelayCommand(() => SetAll(false));
        ResetOrderCommand = new RelayCommand(ResetOrder);
    }

    /// <summary>Every entry, shown or not, in the order the widget uses.</summary>
    public ObservableCollection<ReorderListItem> Items { get; }

    /// <summary>The entries shown, in order: the list that is dragged.</summary>
    public ObservableCollection<ReorderListItem> VisibleItems { get; } = [];

    /// <summary>The entries switched off, apart, so the order above reads as the widget's.</summary>
    public ObservableCollection<ReorderListItem> HiddenItems { get; } = [];

    public ICommand ShowAllCommand { get; }

    public ICommand HideAllCommand { get; }

    public ICommand ResetOrderCommand { get; }

    public bool CanResetOrder => _defaultOrder is not null;

    private IReadOnlyList<Enum> Order => Items.Select(item => item.Key).ToList();

    /// <summary>Moves a row in the list only, as a drag passes over the others.</summary>
    public void MoveLive(int from, int to)
    {
        if (from == to || from < 0 || to < 0 || from >= Items.Count || to >= Items.Count)
        {
            return;
        }

        Items.Move(from, to);
        Split();
    }

    /// <summary>As <see cref="MoveLive"/>, counting only the rows shown: the dragged row takes the
    /// place of the shown row it is over, wherever hidden ones sit between them.</summary>
    public void MoveVisibleLive(int from, int to)
    {
        if (from == to || from < 0 || to < 0 || from >= VisibleItems.Count || to >= VisibleItems.Count)
        {
            return;
        }

        MoveLive(Items.IndexOf(VisibleItems[from]), Items.IndexOf(VisibleItems[to]));
    }

    /// <summary>Applies the list's order if it differs from the last one applied.</summary>
    public void CommitOrder()
    {
        if (_normalize is not null)
        {
            Arrange(_normalize(Order).ToList());
        }

        var order = Order;
        if (order.SequenceEqual(_applied))
        {
            return;
        }

        _applied = order;
        Trace(string.Join(", ", Items.Select(item => item.Label)));
        _apply(order);
        OnPropertyChanged(nameof(Items));
    }

    /// <summary>A move and its commit in one step.</summary>
    public void Move(int from, int to)
    {
        MoveLive(from, to);
        CommitOrder();
    }

    /// <summary>Puts the entries in <paramref name="order"/>; any it doesn't name keep their place at the end.</summary>
    public void SetOrder(IEnumerable<Enum> order)
    {
        Arrange(order.ToList());
        CommitOrder();
    }

    private void Arrange(List<Enum> wanted)
    {
        var sorted = Items.OrderBy(item => wanted.IndexOf(item.Key) is var index and >= 0 ? index : int.MaxValue).ToList();
        for (var i = 0; i < sorted.Count; i++)
        {
            var at = Items.IndexOf(sorted[i]);
            if (at != i)
            {
                Items.Move(at, i);
            }
        }

        Split();
    }

    private void ResetOrder()
    {
        if (_defaultOrder is not null)
        {
            SetOrder(_defaultOrder);
        }
    }

    private void SetAll(bool visible)
    {
        foreach (var item in Items)
        {
            item.Visible.Value = visible;
        }
    }

    /// <summary>Sorts the rows into shown and hidden, keeping the order, and touching only what moved.</summary>
    private void Split()
    {
        Sync(VisibleItems, Items.Where(item => item.Visible.Value).ToList());
        Sync(HiddenItems, Items.Where(item => !item.Visible.Value).ToList());
    }

    private static void Sync(ObservableCollection<ReorderListItem> target, IReadOnlyList<ReorderListItem> wanted)
    {
        for (var i = target.Count - 1; i >= 0; i--)
        {
            if (!wanted.Contains(target[i]))
            {
                target.RemoveAt(i);
            }
        }

        for (var i = 0; i < wanted.Count; i++)
        {
            var at = target.IndexOf(wanted[i]);
            if (at < 0)
            {
                target.Insert(i, wanted[i]);
            }
            else if (at != i)
            {
                target.Move(at, i);
            }
        }
    }
}

/// <summary>A row whose control is a button — something that happens rather than something that is
/// set. The caption is mutable so the button can state the action it will perform next.</summary>
public sealed class ActionSetting : SettingItem
{
    private string _buttonText;

    /// <param name="isEnabled">False for an action that can't run right now.</param>
    public ActionSetting(string label, string? hint, string buttonText, Action invoke, bool isEnabled = true)
        : base(label, hint)
    {
        _buttonText = buttonText;
        IsEnabled = isEnabled;
        InvokeCommand = new RelayCommand(() =>
        {
            Trace("run");
            invoke();
        });
    }

    public ICommand InvokeCommand { get; }

    public bool IsEnabled { get; }

    /// <summary>Removes or resets something for good: the button is drawn in red, and the action
    /// itself is expected to confirm first.</summary>
    public bool IsDestructive { get; init; }

    public string ButtonText
    {
        get => _buttonText;
        set
        {
            if (_buttonText == value)
            {
                return;
            }

            _buttonText = value;
            OnPropertyChanged();
        }
    }
}

/// <summary>
/// A global shortcut: the current combination as a click-to-record field, an enable switch and a
/// clear button. Validation and duplicate checks happen in the callback, which returns the reason a
/// combination was refused; the reason is shown on the row instead of silently ignoring the press.
/// </summary>
public sealed class HotkeySetting : SettingItem
{
    private readonly Func<Hotkey?, string?> _assign;
    private readonly Action<bool> _setEnabled;
    private readonly Action<bool> _recordingChanged;
    private Hotkey? _hotkey;
    private bool _enabled;
    private bool _isRecording;
    private ModifierKeys _heldModifiers;
    private string? _error;
    private string? _status;

    public HotkeySetting(
        string label,
        string? hint,
        Hotkey? hotkey,
        bool enabled,
        Func<Hotkey?, string?> assign,
        Action<bool> setEnabled,
        Action<bool> recordingChanged)
        : base(label, hint)
    {
        _hotkey = hotkey;
        _enabled = enabled;
        _assign = assign;
        _setEnabled = setEnabled;
        _recordingChanged = recordingChanged;
        ClearCommand = new RelayCommand(Clear);
    }

    public ICommand ClearCommand { get; }

    public bool Enabled
    {
        get => _enabled;
        set
        {
            if (_enabled == value)
            {
                return;
            }

            _enabled = value;
            OnPropertyChanged();
            Trace(value ? "enabled" : "disabled");
            _setEnabled(value);
        }
    }

    public bool IsRecording
    {
        get => _isRecording;
        private set
        {
            if (_isRecording == value)
            {
                return;
            }

            _isRecording = value;
            _heldModifiers = ModifierKeys.None;
            OnPropertyChanged();
            OnPropertyChanged(nameof(Display));
            _recordingChanged(value);
        }
    }

    public bool HasHotkey => _hotkey is not null;

    /// <summary>What the field shows: the live combination while recording, the saved one otherwise,
    /// and an invitation to add one when there is none.</summary>
    public string Display => _isRecording
        ? _heldModifiers == ModifierKeys.None ? Loc.T("hotkeys.field.press") : Hotkey.Describe(_heldModifiers, "…")
        : _hotkey?.Display ?? Loc.T("hotkeys.field.add");

    /// <summary>Why the last recorded combination was refused, or why Windows wouldn't register it.</summary>
    public string? Message => _error ?? _status;

    public bool HasError => Message is not null;

    public void BeginRecording()
    {
        SetError(null);
        IsRecording = true;
    }

    public void CancelRecording() => IsRecording = false;

    public void PreviewModifiers(ModifierKeys modifiers)
    {
        _heldModifiers = modifiers;
        OnPropertyChanged(nameof(Display));
    }

    public void Record(ModifierKeys modifiers, Key key)
    {
        var candidate = new Hotkey(modifiers, key);
        var problem = candidate.Problem ?? _assign(candidate);
        IsRecording = false;
        if (problem is not null)
        {
            Trace($"{candidate.Display} refused ({problem})");
            SetError(problem);
            return;
        }

        Trace(candidate.Display);
        SetHotkey(candidate);
        // A shortcut just recorded is one the user wants working; its switch only appears now.
        Enabled = true;
    }

    /// <summary>Set by the owner after registering with Windows: null when it went through.</summary>
    public void SetStatus(string? status)
    {
        _status = status;
        OnPropertyChanged(nameof(Message));
        OnPropertyChanged(nameof(HasError));
    }

    private void Clear()
    {
        Trace("cleared");
        _assign(null);
        SetError(null);
        SetHotkey(null);
    }

    private void SetHotkey(Hotkey? hotkey)
    {
        _hotkey = hotkey;
        OnPropertyChanged(nameof(Display));
        OnPropertyChanged(nameof(HasHotkey));
    }

    private void SetError(string? error)
    {
        _error = error;
        OnPropertyChanged(nameof(Message));
        OnPropertyChanged(nameof(HasError));
    }
}

/// <summary>A read-only fact — a version, a date — where a control would be. The value can change
/// while the page is open, as the update status does.</summary>
public sealed class InfoSetting : SettingItem
{
    private string _value;

    public InfoSetting(string label, string? hint, string value)
        : base(label, hint)
    {
        _value = value;
    }

    public string Value
    {
        get => _value;
        set
        {
            if (_value == value)
            {
                return;
            }

            _value = value;
            OnPropertyChanged();
        }
    }
}

/// <summary>One line of release notes, with the lines nested under it.</summary>
public sealed class BulletSetting : SettingItem
{
    public BulletSetting(ChangelogItem item)
        : base(item.Text, null)
    {
        Item = item;
    }

    public ChangelogItem Item { get; }
}

/// <summary>A heading and its lines inside a <see cref="ReleaseSetting"/>.</summary>
public sealed record NoteSection(string Heading, IReadOnlyList<ChangelogItem> Items, bool IsWarning = false);

/// <summary>One release in the changelog: a header row that expands to its changes, so a long
/// history reads as a list of versions until one is opened.</summary>
public sealed class ReleaseSetting : SettingItem
{
    private bool _isExpanded;

    public ReleaseSetting(string title, string? date, string? badge, string? summary, IReadOnlyList<NoteSection> sections, bool isExpanded)
        : base(title, null)
    {
        Date = date;
        Badge = badge;
        Summary = summary;
        Sections = sections;
        _isExpanded = isExpanded;
    }

    public string? Date { get; }

    /// <summary>"YOUR VERSION", "LATEST" and the like, or null.</summary>
    public string? Badge { get; }

    public string? Summary { get; }

    public IReadOnlyList<NoteSection> Sections { get; }

    public bool IsExpanded
    {
        get => _isExpanded;
        set
        {
            if (_isExpanded == value)
            {
                return;
            }

            _isExpanded = value;
            OnPropertyChanged();
            Trace(value ? "expanded" : "collapsed");
        }
    }
}

/// <summary>A titled block of related settings — the unit the configuration pane is built from.
/// It can be folded shut down to its title; whether it is outlives the group, which pages rebuild
/// freely, because it is kept per <see cref="Scope"/> and title in <see cref="CollapseStore"/>.</summary>
public sealed class SettingsGroup : INotifyPropertyChanged
{
    private bool _keepOpen;

    public SettingsGroup(string title, string? subtitle = null)
    {
        Title = title;
        Subtitle = subtitle;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Title { get; }
    public string? Subtitle { get; }

    /// <summary>A sentence about the group shown on hover over its heading.</summary>
    public string? Tip { get; init; }

    /// <summary>The page the group belongs to — a widget's type, so the control panel and the layout
    /// editor fold that widget's groups together.</summary>
    public string? Scope { get; set; }

    /// <summary>Shows the group open whatever was saved: set on search results, so a match is never
    /// hidden inside a folded group.</summary>
    public bool KeepOpen
    {
        get => _keepOpen;
        set
        {
            _keepOpen = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsCollapsed)));
        }
    }

    // Saved under the English heading, so a folded section stays folded in every language.
    public string CollapseKey => $"{Scope}/{Loc.ToEnglish(Title)}";

    /// <summary>A group with nothing in it (a notice) has nothing to fold.</summary>
    public bool IsCollapsible => Items.Count > 0;

    /// <summary>Starts folded until the user opens it (ADVANCED): what is stored for such a group is
    /// that it was opened, under its own key, so the two defaults never read each other's state.</summary>
    public bool CollapsedByDefault { get; init; }

    private string OpenedKey => $"+{CollapseKey}";

    public bool IsCollapsed
    {
        get => !KeepOpen && IsCollapsible && (CollapsedByDefault
            ? !CollapseStore.IsCollapsed(OpenedKey)
            : CollapseStore.IsCollapsed(CollapseKey));
        set
        {
            if (value == IsCollapsed || !IsCollapsible)
            {
                return;
            }

            KeepOpen = false;
            if (CollapsedByDefault)
            {
                CollapseStore.SetCollapsed(OpenedKey, !value);
            }
            else
            {
                CollapseStore.SetCollapsed(CollapseKey, value);
            }

            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsCollapsed)));
        }
    }

    /// <summary>Draws the title in the danger colour, for a block that asks for attention.</summary>
    public bool IsWarning { get; init; }

    public ObservableCollection<SettingItem> Items { get; } = [];

    /// <summary>Something in the section differs from how it came.</summary>
    public bool HasModified => Items.Any(item => item.IsModified);

    private RelayCommand? _reset;

    /// <summary>Puts every row of the section back as it came.</summary>
    public ICommand ResetCommand => _reset ??= new RelayCommand(() =>
    {
        foreach (var item in Items.Where(item => item.Default is not null))
        {
            SettingDefaults.Reset(item, item.Default!);
        }
    });

    /// <summary>Gives each row its default, matched by position in the same section built from
    /// untouched options, and starts following whether any row differs from it.</summary>
    internal void AttachDefaults(SettingsGroup defaults)
    {
        for (var i = 0; i < Items.Count && i < defaults.Items.Count; i++)
        {
            var (item, @default) = (Items[i], defaults.Items[i]);
            if (item.GetType() != @default.GetType() || item.Label != @default.Label || SettingDefaults.KeyOf(item) is null)
            {
                continue;
            }

            item.Default = @default;
            item.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(SettingItem.IsModified))
                {
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(HasModified)));
                }
            };
        }

        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(HasModified)));
    }

    public SettingsGroup With(params SettingItem[] items)
    {
        foreach (var item in items)
        {
            Items.Add(item);
        }

        return this;
    }
}

/// <summary>A command that takes its CommandParameter, for an action on one item of a list.</summary>
public sealed class ParameterCommand(Action<object?> execute) : ICommand
{
    public event EventHandler? CanExecuteChanged
    {
        add { }
        remove { }
    }

    public bool CanExecute(object? parameter) => true;

    public void Execute(object? parameter)
    {
        try
        {
            execute(parameter);
        }
        catch (Exception e) when (!ExceptionPolicy.IsFatal(e))
        {
            AppLog.Error("Control Panel", "Action failed", e);
        }
    }
}

/// <summary>Minimal parameterless command, so setting items can carry their own actions and every
/// template in the theme stays binding-only — no code-behind reaching into a data template.</summary>
public sealed class RelayCommand : ICommand
{
    private readonly Action _execute;

    public RelayCommand(Action execute) => _execute = execute;

    public event EventHandler? CanExecuteChanged
    {
        add { }
        remove { }
    }

    public bool CanExecute(object? parameter) => true;

    /// <summary>Contained, so a failing button (Explorer not starting, the clipboard held by another
    /// app) is a log line rather than an exception loose on the UI thread.</summary>
    public void Execute(object? parameter)
    {
        try
        {
            _execute();
        }
        catch (Exception e) when (!ExceptionPolicy.IsFatal(e))
        {
            AppLog.Error("Control Panel", "Action failed", e);
        }
    }
}

/// <summary>
/// Where the session info sits around a driver table, drawn as the table itself: three slots above
/// the rows and three below, with chips ("SOF", "Air temp") dragged into them, and a tray of the
/// ones not shown. It replaces a dropdown per piece of info, which made the user build the picture
/// in their head from nine "Top left / Bottom center" choices.
///
/// A chip taken off the table keeps the slot it was in, so putting it back by any route other than
/// a drop (a layout, an older version) restores it where it was.
/// </summary>
public sealed class InfoBarSetting : SettingItem
{
    private readonly Func<TableInfoElement, bool> _isShown;
    private readonly Func<TableInfoElement, TableSlot> _slotOf;
    private readonly Action<TableInfoElement, bool, TableSlot> _apply;

    public InfoBarSetting(
        string label,
        string? hint,
        IReadOnlyList<InfoChip> chips,
        Func<TableInfoElement, bool> isShown,
        Func<TableInfoElement, TableSlot> slotOf,
        Action<TableInfoElement, bool, TableSlot> apply)
        : base(label, hint)
    {
        _isShown = isShown;
        _slotOf = slotOf;
        _apply = apply;
        Chips = chips;
        Top = [.. new[] { TableSlot.TopLeft, TableSlot.TopCenter, TableSlot.TopRight }.Select(slot => new InfoBarSlot(slot))];
        Bottom = [.. new[] { TableSlot.BottomLeft, TableSlot.BottomCenter, TableSlot.BottomRight }.Select(slot => new InfoBarSlot(slot))];
        Arrange();
    }

    /// <summary>Every piece of info, shown or not.</summary>
    public IReadOnlyList<InfoChip> Chips { get; }

    public IReadOnlyList<InfoBarSlot> Top { get; }

    public IReadOnlyList<InfoBarSlot> Bottom { get; }

    /// <summary>Whether a piece of info is on the table, and in which slot.</summary>
    internal (bool Shown, TableSlot Slot) PlacementOf(TableInfoElement element) => (_isShown(element), _slotOf(element));

    /// <summary>The info not on the table.</summary>
    public ObservableCollection<InfoChip> Available { get; } = [];

    public InfoBarSlot SlotFor(TableSlot slot) => Top.Concat(Bottom).First(candidate => candidate.Slot == slot);

    /// <summary>Puts a chip in a slot, or (null) takes it off the table.</summary>
    public void Move(InfoChip chip, TableSlot? target)
    {
        var shown = target is not null;
        if (shown == _isShown(chip.Element) && (!shown || target == _slotOf(chip.Element)))
        {
            return;
        }

        Trace(shown ? $"{chip.Label} → {SlotFor(target!.Value).Name}" : $"{chip.Label} hidden");
        _apply(chip.Element, shown, target ?? _slotOf(chip.Element));
        Arrange();
        OnPropertyChanged(nameof(Chips));
    }

    /// <summary>Puts a chip in the first slot with nothing in it, top row first; with every slot
    /// taken, beside what is already bottom right.</summary>
    public void Place(InfoChip chip) =>
        Move(chip, Top.Concat(Bottom).FirstOrDefault(slot => slot.Chips.Count == 0)?.Slot ?? TableSlot.BottomRight);

    private void Arrange()
    {
        Available.Clear();
        foreach (var slot in Top.Concat(Bottom))
        {
            slot.Chips.Clear();
        }

        foreach (var chip in Chips)
        {
            if (_isShown(chip.Element))
            {
                SlotFor(_slotOf(chip.Element)).Chips.Add(chip);
            }
            else
            {
                Available.Add(chip);
            }
        }
    }
}

/// <summary>One of the six places around a driver table that info can sit in.</summary>
public sealed class InfoBarSlot(TableSlot slot)
{
    public TableSlot Slot { get; } = slot;

    public string Name { get; } = slot switch
    {
        TableSlot.TopLeft => Loc.T("slot.topLeft"),
        TableSlot.TopCenter => Loc.T("slot.topCenter"),
        TableSlot.TopRight => Loc.T("slot.topRight"),
        TableSlot.BottomLeft => Loc.T("slot.bottomLeft"),
        TableSlot.BottomCenter => Loc.T("slot.bottomCenter"),
        _ => Loc.T("slot.bottomRight"),
    };

    public ObservableCollection<InfoChip> Chips { get; } = [];
}

/// <summary>A piece of session info as a chip: its short name, and what it is in full.</summary>
public sealed record InfoChip(TableInfoElement Element, string Label, string? Description = null)
{
    /// <summary>What the chip says on hover: what it shows, or its own name, which a narrow slot can cut.</summary>
    public string Tip => Description ?? Label;
}
