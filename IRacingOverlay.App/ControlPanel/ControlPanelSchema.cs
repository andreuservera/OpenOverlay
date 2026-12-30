using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows.Input;
using IRacingOverlay.App.Diagnostics;
using IRacingOverlay.App.Layouts;
using IRacingOverlay.App.Overlay;
using IRacingOverlay.App.ViewModels;
using IRacingOverlay.App.Widgets;

namespace IRacingOverlay.App.ControlPanel;

/// <summary>
/// What each page offers, in one file.
///
/// This is the extension point the rest of the design exists to protect. Adding an option to a
/// widget is a single line here; adding a widget is an entry in <see cref="WidgetCatalog"/>, a
/// factory case, and — only if it has settings of its own — one case below. No XAML, no new handler,
/// no new field, and nothing to remember to add to a loop somewhere else.
///
/// Every page ends with the same POSITION &amp; VISIBILITY group (and, where a widget has one, an
/// ADVANCED note after it). Consistency across widgets was an explicit goal: wherever you are, size
/// and auto-hide are in the same place, and they look the same.
/// </summary>
public sealed partial class ControlPanelViewModel
{
    /// <summary>The widget pages' settings act on the shared live options and save as they always
    /// have, header nudges included.</summary>
    private WidgetSettingsContext IndividualSettings => new(
        StandingsOptions,
        RelativeOptions,
        FuelCalculatorOptions,
        FlagOptions,
        CockpitOptions,
        WeatherOptions,
        TrackInfoOptions,
        DeltaOptions,
        PedalTraceOptions,
        RadarOptions,
        SaveToStores: true,
        TableHeaderChanged: table => TableHeaderChanged?.Invoke(table));

    // Set while pages are built only to be searched: their settings are read and thrown away, so
    // nothing that wires a live setting up (hotkey rows, the dashboard button) may happen then.
    private bool _buildingIndex;

    private void BuildSettings(NavItem item)
    {
        item.Settings.Clear();
        foreach (var group in BuildGroups(item))
        {
            group.Scope = item.Key;
            // Names every change in the activity trail after where the user made it.
            var path = $"{item.Title} › {CultureInfo.InvariantCulture.TextInfo.ToTitleCase(group.Title.ToLowerInvariant())} › ";
            foreach (var setting in group.Items)
            {
                setting.TracePath = path;
                if (setting is ChipGroupSetting chips)
                {
                    foreach (var chip in chips.Chips)
                    {
                        chip.TracePath = $"{path}{chips.Label} › ";
                    }
                }
                else if (setting is ReorderListSetting columns)
                {
                    foreach (var chip in columns.Items.SelectMany(column => new[] { column.Visible, column.Companion }).OfType<ChipSetting>())
                    {
                        chip.TracePath = $"{path}{columns.Label} › ";
                    }
                }
            }

            item.Settings.Add(group);
        }
    }

    private IEnumerable<SettingsGroup> BuildGroups(NavItem item)
    {
        if (item.Widget is not { } slot)
        {
            return item.Key switch
            {
                HomePageKey => HomePage(),
                LayoutsPageKey => LayoutsPage(),
                GeneralPageKey => GeneralPage(),
                HotkeysPageKey => HotkeyGroups(),
                DiagnosticsPageKey => [DiagnosticsGroup(), .. ProblemsGroup(), ReplayGroup()],
                HelpPageKey => HelpPage(),
                _ => [],
            };
        }

        return WidgetPage(slot);
    }

    /// <summary>
    /// Every widget page in the same order, whatever the widget: CONTENT (what it shows), APPEARANCE
    /// (how it looks), BEHAVIOR (how it decides), POSITION &amp; VISIBILITY, then ADVANCED, folded.
    /// A section with nothing in it for this widget is simply not there. Once learnt on one widget,
    /// the order holds on all twelve.
    /// </summary>
    private IEnumerable<SettingsGroup> WidgetPage(WidgetSlot slot)
    {
        // The widget's own settings come from WidgetSettings, shared with the layout editor; this
        // page adds what belongs to the individual widget alone around them.
        var own = WidgetSettings.For(slot.Key, IndividualSettings);
        var advanced = own.FirstOrDefault(group => group.Title == WidgetSettings.Advanced)
            ?? new SettingsGroup(WidgetSettings.Advanced) { CollapsedByDefault = true };
        if (slot.Key is WidgetCatalog.Cockpit or WidgetCatalog.PedalTrace)
        {
            advanced.Items.Add(RefreshRateLink());
        }

        List<SettingsGroup> groups = [];
        // While a layout controls this widget, the page says so before anything else.
        if (LayoutNotice(slot.Key) is { } notice)
        {
            groups.Add(notice);
        }

        groups.AddRange(own.Where(group => group.Title != WidgetSettings.Advanced));
        groups.Add(Placement(slot));
        if (advanced.Items.Count > 0)
        {
            groups.Add(advanced);
        }

        // The same page built from untouched options: each row learns how it came, so a changed one
        // shows it and its section can be reset.
        var defaults = WidgetSettings.For(slot.Key, DefaultSettings)
            .Append(PlacementDefaults(slot.Descriptor))
            .ToDictionary(group => group.Title);
        foreach (var group in groups)
        {
            if (defaults.TryGetValue(group.Title, out var original))
            {
                group.AttachDefaults(original);
            }
        }

        return groups;
    }

    /// <summary>Settings over fresh options, saved nowhere: what every widget page compares with.</summary>
    private static WidgetSettingsContext DefaultSettings => new(
        new DriverTableOptions(DriverTable.Standings),
        new DriverTableOptions(DriverTable.Relative),
        new FuelCalculatorOptions(),
        new FlagOptions(),
        new CockpitOptions(),
        new WeatherOptions(),
        new TrackInfoOptions(),
        new DeltaOptions(),
        new PedalTraceOptions(),
        new RadarOptions(),
        SaveToStores: false);

    /// <summary>POSITION &amp; VISIBILITY as every widget starts, row for row as <see cref="Placement"/>
    /// builds it.</summary>
    private static SettingsGroup PlacementDefaults(WidgetDescriptor descriptor) => new SettingsGroup(WidgetSettings.PositionAndVisibility)
        .With(
        [
            SizeRow(WidgetScale.Default, _ => { }),
            new SliderSetting(Loc.T("placement.opacity"), null, WidgetOpacityStore.Default, 0, 1, 0.01, _ => { }),
            .. descriptor.HasHeader ? [new ToggleSetting(Loc.T("placement.showHeader"), null, descriptor.HeaderByDefault, _ => { })] : Array.Empty<SettingItem>(),
            new ToggleSetting(Loc.T("placement.hideOutsideCar"), null, false, _ => { }),
        ]);

    // ===== Shared =====

    /// <summary>Size and auto-hide: the two things every widget has, laid out identically on every
    /// page so they can be changed without reading anything.</summary>
    private SettingsGroup Placement(WidgetSlot slot) => new SettingsGroup(
        WidgetSettings.PositionAndVisibility)
        .With(
        [
            SizeRow(slot),
            new SliderSetting(
                Loc.T("placement.opacity"),
                null,
                slot.Opacity,
                0,
                1,
                0.01,
                value => slot.Opacity = value),
            .. slot.Descriptor.HasHeader
                ? [new ToggleSetting(
                    Loc.T("placement.showHeader"),
                    null,
                    slot.ShowHeader,
                    value => slot.ShowHeader = value)
                {
                    Tip = Loc.T("placement.showHeader.hint"),
                }]
                : Array.Empty<SettingItem>(),
            new ToggleSetting(
                Loc.T("placement.hideOutsideCar"),
                null,
                slot.HideOutsideCar,
                value => slot.HideOutsideCar = value)
            {
                Tip = Loc.T("placement.hideOutsideCar.hint"),
            },
            new ActionSetting(
                Loc.T("placement.applyAll"),
                null,
                Loc.T("placement.applyAll.button"),
                () => ApplyPlacementToAll(slot))
            {
                Tip = Loc.F("placement.applyAll.hint", Loc.T("placement.hideOutsideCar")),
            },
        ]);

    private RelayCommand? _resetWidget;
    private bool _isWidgetMenuOpen;

    /// <summary>The ⋯ menu in a widget page's header.</summary>
    public bool IsWidgetMenuOpen
    {
        get => _isWidgetMenuOpen;
        set
        {
            if (_isWidgetMenuOpen == value)
            {
                return;
            }

            _isWidgetMenuOpen = value;
            OnPropertyChanged();
            if (value)
            {
                // Read as the menu opens, so it lists the layouts as they are now.
                OnPropertyChanged(nameof(WidgetCopyTargets));
                OnPropertyChanged(nameof(HasWidgetCopyTargets));
            }
        }
    }

    /// <summary>Puts the open widget back as it came: its options, size, opacity and auto-hide. Where
    /// it sits on screen stays — that has its own reset, for every widget at once, on General. Undo
    /// puts back what it had.</summary>
    public ICommand ResetWidgetCommand => _resetWidget ??= new RelayCommand(() =>
    {
        IsWidgetMenuOpen = false;
        if (SelectedWidget is not { } slot)
        {
            return;
        }

        var codec = CreateConfigCodecs()[slot.Key];
        var before = (Config: codec.Read(), slot.Scale, slot.Opacity, slot.ShowHeader, slot.HideOutsideCar);
        AppLog.Activity("Control Panel", $"{slot.Descriptor.LogName} reset to defaults");
        codec.Apply(WidgetDefaults.ConfigOf(slot.Key));
        slot.Scale = WidgetScale.Default;
        slot.Opacity = WidgetOpacityStore.Default;
        slot.ShowHeader = slot.Descriptor.HeaderByDefault;
        slot.HideOutsideCar = false;
        RebuildPage();

        ShowToast(Loc.F("widgetMenu.resetToast", slot.Descriptor.Name), () =>
        {
            CreateConfigCodecs()[slot.Key].Apply(before.Config);
            slot.Scale = before.Scale;
            slot.Opacity = before.Opacity;
            slot.ShowHeader = before.ShowHeader;
            slot.HideOutsideCar = before.HideOutsideCar;
            RebuildPage();
        });
    });

    /// <summary>The ⋯ menu's "copy to a layout": every saved layout that has this widget in it. The
    /// open one is said to be open — while it is, this widget is showing that layout's settings, so
    /// copying into it keeps the changes made since it opened, which closing it would otherwise undo.</summary>
    public IReadOnlyList<MenuEntry> WidgetCopyTargets => SelectedWidget is not { } slot
        ? []
        : LayoutStore.List()
            .Where(layout => layout.Contains(slot.Key))
            .Select(layout => new MenuEntry(
                layout.Id == LayoutStore.Open?.LayoutId ? Loc.F("widgetMenu.openNow", layout.Name) : layout.Name,
                new RelayCommand(() => CopyWidgetToLayout(slot, layout.Id))))
            .ToList();

    public bool HasWidgetCopyTargets => WidgetCopyTargets.Count > 0;

    /// <summary>Gives the layout's copy of this widget the options this widget has now. Size,
    /// opacity and place in the layout are the layout's own, and stay.</summary>
    private void CopyWidgetToLayout(WidgetSlot slot, Guid layoutId)
    {
        IsWidgetMenuOpen = false;
        if (LayoutStore.Get(layoutId) is not { } layout || layout.Widgets.FirstOrDefault(widget => widget.Type == slot.Key) is not { } entry)
        {
            return;
        }

        var before = (System.Text.Json.Nodes.JsonObject)entry.Config.DeepClone();
        entry.Config = CreateConfigCodecs()[slot.Key].Read();
        LayoutStore.Save(layout);
        AppLog.Activity("Layouts", $"{slot.Descriptor.LogName} settings copied to \"{layout.Name}\"");
        ReapplyIfOpen(layoutId);
        RefreshLayoutsPage();

        ShowToast(Loc.F("widgetMenu.copiedToast", slot.Descriptor.Name, layout.Name), () =>
        {
            if (LayoutStore.Get(layoutId) is { } current && current.Widgets.FirstOrDefault(widget => widget.Type == slot.Key) is { } restored)
            {
                restored.Config = before;
                LayoutStore.Save(current);
                ReapplyIfOpen(layoutId);
                RefreshLayoutsPage();
            }
        });
    }

    /// <summary>This widget's size, opacity and auto-hide, given to every widget. Undo puts each
    /// one's own back.</summary>
    private void ApplyPlacementToAll(WidgetSlot source)
    {
        var before = _slots.Values.Select(slot => (Slot: slot, slot.Scale, slot.Opacity, slot.ShowHeader, slot.HideOutsideCar)).ToList();
        foreach (var slot in _slots.Values)
        {
            slot.Scale = source.Scale;
            slot.Opacity = source.Opacity;
            // Only between widgets that have a header; a bar's "off" says nothing about the rest.
            if (source.Descriptor.HasHeader && slot.Descriptor.HasHeader)
            {
                slot.ShowHeader = source.ShowHeader;
            }

            slot.HideOutsideCar = source.HideOutsideCar;
        }

        AppLog.Activity("Control Panel", $"{source.Descriptor.LogName}'s size, opacity and auto-hide applied to every widget");
        ShowToast(Loc.F("placement.appliedToast", source.Descriptor.Name), () =>
        {
            foreach (var (slot, scale, opacity, header, hide) in before)
            {
                slot.Scale = scale;
                slot.Opacity = opacity;
                slot.ShowHeader = header;
                slot.HideOutsideCar = hide;
            }

            RebuildPage();
        });
    }

    /// <summary>Builds the open page again from current state.</summary>
    private void RebuildPage()
    {
        if (_selected is { } page)
        {
            BuildSettings(page);
        }
    }

    /// <summary>The size ladder, with what the level means in numbers under it.</summary>
    private static SliderSetting SizeRow(WidgetSlot slot) => SizeRow(slot.Scale, scale => slot.Scale = scale);

    /// <summary>A widget's size as a percentage of the standard size, to the percent.</summary>
    private static SliderSetting SizeRow(WidgetScale scale, Action<WidgetScale> apply) => new(
        Loc.T("placement.size"),
        null,
        scale.Percent,
        WidgetScale.MinPercent,
        WidgetScale.MaxPercent,
        1,
        percent => apply(new WidgetScale((int)Math.Round(percent))),
        percent => new WidgetScale((int)Math.Round(percent)).Label) { HasSteppers = true };

    /// <summary>The fast displays' refresh rate is one setting for all of them, on the General
    /// page; the widgets that use it point there rather than offering a second copy of it.</summary>
    private ActionSetting RefreshRateLink() => new(
        Loc.T("refreshLink.label"),
        null,
        Loc.T("refreshLink.button"),
        () =>
        {
            Navigate(GeneralPageKey);
            RevealSetting(PerformanceGroupTitle, RefreshRateLabel);
        })
    {
        Tip = Loc.T("refreshLink.hint"),
    };

    // ===== Application pages =====

    /// <summary>The application as a whole: its window, its units, how hard it works, and the
    /// overlays all at once. Hotkeys and diagnostics have their own pages beside it.</summary>
    private IEnumerable<SettingsGroup> GeneralPage() =>
    [
        new SettingsGroup(Loc.T("general.window"))
            .With(
                CloseBehaviorSetting(),
                new SegmentedSetting(
                    Loc.T("general.interfaceSize"),
                    null,
                    InterfaceScaleStore.Steps.Select(step => string.Create(CultureInfo.InvariantCulture, $"{step * 100:0} %")).ToList(),
                    Array.IndexOf(InterfaceScaleStore.Steps, InterfaceScale),
                    index => InterfaceScale = InterfaceScaleStore.Steps[index])
                {
                    Tip = Loc.T("general.interfaceSize.hint"),
                },
                new ActionSetting(
                    Loc.T("general.configFolder"),
                    null,
                    Loc.T("common.openFolder"),
                    OpenConfigFolder)),
        LanguageGroup(),
        .. UnitsGroups(),
        PerformanceGroup(),
        new SettingsGroup(Loc.T("general.overlays"))
            .With(
                new ActionSetting(
                    Loc.T("general.resetPositions"),
                    null,
                    Loc.T("general.resetPositions"),
                    ResetPositionsWithUndo) { Tip = Loc.T("general.resetPositions.hint"), IsDestructive = true },
                new ActionSetting(
                    Loc.T("general.restartOverlays"),
                    null,
                    Loc.T("general.restartOverlays.button"),
                    RestartOverlays)
                {
                    Tip = Loc.T("general.restartOverlays.hint"),
                }),
    ];

    /// <summary>What closing the window does, explained for the option chosen rather than for both:
    /// telling someone who quits on close that the overlays keep running would be wrong.</summary>
    private static ChoiceSetting CloseBehaviorSetting()
    {
        static string HintFor(CloseBehavior behavior) =>
            Loc.T(behavior == CloseBehavior.Exit ? "general.closeBehavior.quit.hint" : "general.closeBehavior.tray.hint");

        ChoiceSetting? setting = null;
        setting = new ChoiceSetting(
            Loc.T("general.closeBehavior"),
            HintFor(TrayPreferencesStore.CloseBehavior),
            [Loc.T("general.closeBehavior.tray"), Loc.T("general.closeBehavior.quit")],
            (int)TrayPreferencesStore.CloseBehavior,
            index =>
            {
                TrayPreferencesStore.SaveCloseBehavior((CloseBehavior)index);
                setting!.Hint = HintFor((CloseBehavior)index);
            });
        return setting;
    }

    /// <summary>Every widget back to its default spot; undo puts each back where it was.</summary>
    private void ResetPositionsWithUndo()
    {
        var before = _slots.Values.Select(slot => (Slot: slot, Position: slot.SavedPosition)).ToList();
        ResetLayout();
        ShowToast(Loc.T("general.resetPositions.toast"), () =>
        {
            foreach (var (slot, position) in before)
            {
                if (position is { } at)
                {
                    slot.MoveTo(at.Left, at.Top);
                }
                else
                {
                    slot.ForgetPosition();
                }
            }
        });
    }

    /// <summary>Everything a bug report needs, one click away. The report masks the Windows user
    /// folder, so it can be pasted into a public issue as is.</summary>
    private static SettingsGroup DiagnosticsGroup()
    {
        ActionSetting? copy = null;
        copy = new ActionSetting(
            Loc.T("diagnostics.copy"),
            null,
            Loc.T("diagnostics.copy.button"),
            () =>
            {
                System.Windows.Clipboard.SetText(DiagnosticsReport.Build("Copied by the user"));
                copy!.ButtonText = Loc.T("diagnostics.copy.done");
            });

        var problems = AppLog.Problems();
        var errors = problems.Where(p => p.Level >= LogLevel.Error).Sum(p => p.Count);
        var warnings = problems.Where(p => p.Level == LogLevel.Warning).Sum(p => p.Count);
        return new SettingsGroup(
            Loc.T("diagnostics.thisRun"),
            Loc.F("diagnostics.thisRun.hint", AppInfo.RunId, Loc.Plural("diagnostics.errors", errors), Loc.Plural("diagnostics.warnings", warnings)))
            .With(
                copy,
                new ActionSetting(
                    Loc.T("diagnostics.export"),
                    Loc.T("diagnostics.export.hint"),
                    Loc.T("diagnostics.export.button"),
                    () => ShowInExplorer(DiagnosticsReport.Export())),
                new ActionSetting(
                    Loc.T("diagnostics.logFiles"),
                    Loc.T("diagnostics.logFiles.hint"),
                    Loc.T("common.openFolder"),
                    () =>
                    {
                        Directory.CreateDirectory(AppLog.LogDirectory);
                        Process.Start(new ProcessStartInfo("explorer.exe", $"\"{AppLog.LogDirectory}\"") { UseShellExecute = true });
                    }));
    }

    // The problems shown, newest first; the report and the log have every one.
    private const int ProblemsShown = 8;

    /// <summary>The warnings and errors this run, so the counts above can be read without exporting
    /// a report: each in the log's own (English) words, how often, when last, and the ref that finds
    /// it in the log file. Nothing when the run is clean.</summary>
    private static IEnumerable<SettingsGroup> ProblemsGroup()
    {
        var problems = AppLog.Problems()
            .Where(problem => problem.Level >= LogLevel.Warning)
            .OrderByDescending(problem => problem.LastUtc)
            .Take(ProblemsShown)
            .ToList();
        if (problems.Count == 0)
        {
            yield break;
        }

        var group = new SettingsGroup(Loc.T("diagnostics.problems"))
        {
            Tip = Loc.T("diagnostics.problems.hint"),
        };
        foreach (var problem in problems)
        {
            var detail = Loc.F("diagnostics.problem.detail", problem.Count, problem.LastUtc.ToLocalTime().ToString("T", CultureInfo.CurrentCulture));
            if (problem.LastRef is { } reference)
            {
                detail += $" · ref {reference}";
            }

            group.Items.Add(new InfoSetting(
                $"{problem.Source}: {problem.Message}",
                detail,
                Loc.T(problem.Level >= LogLevel.Error ? "diagnostics.level.error" : "diagnostics.level.warning")));
        }

        yield return group;
    }

    private static void ShowInExplorer(string path) =>
        Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{path}\"") { UseShellExecute = true });

    /// <summary>Opens the settings folder in Explorer, creating it first on a fresh install.</summary>
    public static void OpenConfigFolder()
    {
        Directory.CreateDirectory(TrayPreferencesStore.ConfigFolder);
        Process.Start(new ProcessStartInfo("explorer.exe", $"\"{TrayPreferencesStore.ConfigFolder}\"") { UseShellExecute = true });
    }

    /// <summary>Following Windows, or one of the languages this build has. Every text the window
    /// shows changes the moment one is picked.</summary>
    private static SettingsGroup LanguageGroup()
    {
        var preference = LanguagePreferenceStore.Get();
        var codes = Loc.Available.Select(language => language.Code).Prepend(Loc.Automatic).ToList();
        return new SettingsGroup(Loc.T("general.language"))
            .With(new ChoiceSetting(
                Loc.T("general.language.label"),
                null,
                Loc.Available.Select(language => language.NativeName).Prepend(Loc.T("general.language.auto")).ToList(),
                Math.Max(0, codes.IndexOf(preference)),
                index =>
                {
                    LanguagePreferenceStore.Save(codes[index]);
                    Loc.SetLanguage(codes[index]);
                }));
    }

    private IEnumerable<SettingsGroup> UnitsGroups() =>
    [
        new SettingsGroup(Loc.T("units.title"))
            .With(new SegmentedSetting(
                Loc.T("units.label"),
                Units.IRacingSetting is { } iracing
                    ? Loc.T(iracing == UnitSystem.Imperial ? "units.iracingImperial" : "units.iracingMetric")
                    : Loc.T("units.unknown"),
                [Loc.T("units.follow"), Loc.T("units.metric"), Loc.T("units.imperial")],
                (int)Units.Preference,
                index =>
                {
                    var preference = (UnitPreference)index;
                    UnitPreferenceStore.Save(preference);
                    Units.SetPreference(preference);
                })),
    ];

    private static string PerformanceGroupTitle => Loc.T("performance.title");
    private static string RefreshRateLabel => Loc.T("refreshLink.label");

    private SettingsGroup PerformanceGroup() =>
        new SettingsGroup(
            PerformanceGroupTitle)
            .With(new ChoiceSetting(
                RefreshRateLabel,
                null,
                [Loc.T("performance.refresh.60"), Loc.T("performance.refresh.30"), Loc.T("performance.refresh.15"), Loc.T("performance.refresh.10"), Loc.T("performance.refresh.5")],
                _criticalRefreshIndex,
                index =>
                {
                    _criticalRefreshIndex = index;
                    CriticalRefreshStore.Save(index);
                    CriticalRefreshChanged?.Invoke(CriticalRefreshIntervalMs);
                })
            {
                Tip = Loc.T("performance.refresh.hint"),
            });
}

/// <summary>An entry in a ⋯ menu.</summary>
public sealed record MenuEntry(string Label, ICommand Command);
