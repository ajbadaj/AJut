namespace AJutShowRoomAppKit.UI.ContentFlows
{
    using System;
    using System.ComponentModel;
    using System.Diagnostics.CodeAnalysis;
    using System.Runtime.CompilerServices;
    using System.Threading.Tasks;
    using AJut;
    using AJut.TypeManagement;
    using AJut.UX;
    using AJut.UX.CodeBinding;
    using AJut.UX.Controls;
    using AJut.UX.Docking;
    using AJut.UX.PropertyInteraction;
    using AJut.UX.Theming;
    using AppKit;
    using CoreGraphics;

    /// <summary>
    /// The docking framework demo, the same as the WPF and WinUI3 showrooms': a strip across the top with the File menu and
    /// the panel toolbar, then Customizations, Leak Probes and Code tabs, then the dock zone. The DockingManager is rooted to
    /// the showroom window, with registered panel types and layout save and load. Panels drag out into tearoff windows by
    /// their header or tab, dock back by dropping on the arrows, and Escape during a drag puts things back.
    /// </summary>
    public sealed class DockingFrameworkPage : ShowroomPage
    {
        private const double kDockAreaHeight = 420.0;
        private const double kTabAreaHeight = 250.0;
        private const double kSplitterThickness = 4.0;
        private const string kCustomizationsTab = "Customizations";
        private const string kLeakProbesTab = "Leak Probes";
        private const string kCodeTab = "Code";

        private const string kDemoCode =
@"// A layout load finds each panel type, and its state type, by its [TypeId]
TypeIdRegistrar.RegisterTypeId<ShowRoomPanel>(TypeIdRegistrar.GetTypeIdFor<ShowRoomPanel>());

var docking = new DockingManager(hostWindow, ""ShowRoomDock"")
{
    TearoffWindowTitleStyle = eTearoffWindowTitleStyle.Summary,
    TearoffWindowTitleSummaryLimit = 2,
    FixedTearoffWindowTitle = ""Show Room"",
};

docking.RegisterDisplayFactory<ShowRoomPanel>();
docking.RegisterDisplayFactory<SingleInstanceShowRoomPanel>(new DockPanelRegistrationRules {
    SingleInstanceOnly = true,
    GuaranteedOnStart = true,
});

DockZoneView rootZone = docking.CreateRootDockZone();
dockArea.AddSubview(rootZone);
toolbar.DockingManager = docking;

var panel = docking.DockNewPanel<ShowRoomPanel>(docking.FindFirstAvailableDockZone());
panel.Label = ""Panel A"";

// When the page goes away
toolbar.DockingManager = null;
docking.Dispose();";

        private readonly BindingSet m_bindings = new BindingSet();
        private readonly DockingSettings m_settings = new DockingSettings();
        private readonly DockPanelToolbarView m_toolbar = new DockPanelToolbarView();
        private readonly ThemedView m_dockArea = new ThemedView();
        private readonly ShowroomCodeDisplay m_codeDisplay = new ShowroomCodeDisplay(kDemoCode);
        private readonly NSTextField m_dockingManagerProbeStatus = ShowroomStyle.Understated("(not run yet)");
        private readonly NSTextField m_windowManagerProbeStatus = ShowroomStyle.Understated("(not run yet)");
        private readonly NSTextField m_cycleProbeStatus = ShowroomStyle.Understated("(not run yet)");
        private readonly NSTextField m_panelsProbeStatus = ShowroomStyle.Understated("(not run yet)");
        private DockingManager m_dockingManager;
        private bool m_isProbing;

        // ===========[ Setup/Construction/Teardown ]===========================
        public DockingFrameworkPage ()
            : base("Docking Framework", null)
        {
            // 1. The strip across the top: the File menu, and the panel toolbar at the right
            var fileMenu = new PopupMenuButton { ButtonContent = "File", IsGhost = true };
            fileMenu.MenuItems.Add(new PopupMenuItem("Save Layout", new ActionCommand(this.SaveLayout)));
            fileMenu.MenuItems.Add(new PopupMenuItem("Reload Layout", new ActionCommand(this.LoadLayout)));
            fileMenu.MenuItems.Add(new PopupMenuItem("Reset Layout", new ActionCommand(this.ResetLayout)));
            fileMenu.MenuItems.Add(PopupMenuItem.CreateSeparator());
            fileMenu.MenuItems.Add(new PopupMenuItem("Set All Values (test)", new ActionCommand(this.SetAllValues)));

            var topStrip = new FillStack(NSUserInterfaceLayoutOrientation.Horizontal, spacing: 8.0);
            topStrip.Add(fileMenu, alignment: eFillStackCrossAlignment.Center);
            topStrip.Add(new NSView(), grows: true);
            topStrip.Add(m_toolbar, alignment: eFillStackCrossAlignment.Center);
            this.AddDemo(topStrip);

            // 2. The tabs, each showing only while its name is the one picked in the strip
            var tabStrip = new ToggleStrip { ItemsSource = new[] { kCustomizationsTab, kLeakProbesTab, kCodeTab } };
            m_bindings.BindSelectedItem(tabStrip, m_settings, nameof(DockingSettings.SelectedTab), this.ReadSelectedTab, this.WriteSelectedTab);
            this.AddDemo(tabStrip, eFillStackCrossAlignment.Start);

            var tabArea = new ThemedView();
            this.AddTab(tabArea, this.BuildCustomizationsTab(), this.IsCustomizationsTabHidden);
            this.AddTab(tabArea, this.BuildLeakProbesTab(), this.IsLeakProbesTabHidden);
            this.AddTab(tabArea, m_codeDisplay, this.IsCodeTabHidden);

            // 3. The dock zone, under a splitter that trades room between it and the tabs, as on the WPF and WinUI3 pages.
            //  The page scrolls, so the two keep a fixed height between them.
            double splitHeight = kTabAreaHeight + kSplitterThickness + kDockAreaHeight;
            var split = new ThemedSplitView(isVertical: false)
            {
                Thickness = kSplitterThickness,
                InitialSplitRatio = kTabAreaHeight / splitHeight,
                TranslatesAutoresizingMaskIntoConstraints = false,
            };
            split.HeightAnchor.ConstraintEqualTo((nfloat)splitHeight).Active = true;
            split.AddArrangedSubview(tabArea);
            split.AddArrangedSubview(m_dockArea);
            this.AddDemo(split);

            m_settings.PropertyChanged += this.OnSettingsPropertyChanged;

            // A layout names each panel, and each panel's state, by its [TypeId], and a load finds the type by looking
            //  that id up in the TypeIdRegistrar, which only knows the ids it is given. A save reads the attribute itself,
            //  so without these a layout saves fine and then loads with no panels in it. The WinUI3 and WPF showrooms
            //  register their whole assembly at startup; one type at a time is the form trimming keeps.
            RegisterTypeIdOf<ShowRoomPanel>();
            RegisterTypeIdOf<SingleInstanceShowRoomPanel>();
            RegisterTypeIdOf<HiddenInfraShowRoomPanel>();
            RegisterTypeIdOf<ShowRoomPanelState>();
        }

        // The manager is rooted to a window, so it is built when the page first lands in one
        public override void ViewDidMoveToWindow ()
        {
            base.ViewDidMoveToWindow();
            if ((this.Window != null) && (m_dockingManager == null))
            {
                this.BuildDocking(this.Window);
            }
        }

        // Dispose tears down the zone tree, closes the tearoffs and unhooks the root window, and the
        // toolbar lets go of the manager first, so nothing of the page outlives it
        protected override void OnTeardown ()
        {
            m_settings.PropertyChanged -= this.OnSettingsPropertyChanged;
            m_bindings.Dispose();
            m_codeDisplay.Teardown();
            m_toolbar.DockingManager = null;
            m_dockingManager?.Dispose();
            m_dockingManager = null;
        }

        // ===========[ Events ]================================================
        // The options live on the page, since the manager is rebuilt by Reset Layout, and each change goes to the manager
        private void OnSettingsPropertyChanged (object sender, PropertyChangedEventArgs e)
        {
            if (m_dockingManager == null)
            {
                return;
            }

            switch (e.PropertyName)
            {
                case nameof(DockingSettings.TitleStyle):
                    m_dockingManager.TearoffWindowTitleStyle = m_settings.TitleStyle;
                    break;

                case nameof(DockingSettings.FixedTitle):
                    m_dockingManager.FixedTearoffWindowTitle = m_settings.FixedTitle;
                    break;

                case nameof(DockingSettings.SummaryLimit):
                    m_dockingManager.TearoffWindowTitleSummaryLimit = m_settings.SummaryLimit;
                    break;
            }
        }

        // ===========[ Helper Methods ]========================================
        private void BuildDocking (NSWindow hostWindow)
        {
            m_dockingManager = new DockingManager(hostWindow, "ShowRoomDock")
            {
                TearoffWindowTitleStyle = m_settings.TitleStyle,
                TearoffWindowTitleSummaryLimit = m_settings.SummaryLimit,
                FixedTearoffWindowTitle = m_settings.FixedTitle,
            };

            m_dockingManager.RegisterDisplayFactory<ShowRoomPanel>();
            m_dockingManager.RegisterDisplayFactory<SingleInstanceShowRoomPanel>(new DockPanelRegistrationRules
            {
                SingleInstanceOnly = true,
                GuaranteedOnStart = true,
                SpawnWidth = 200,
                SpawnHeight = 500,
            });
            m_dockingManager.RegisterDisplayFactory<HiddenInfraShowRoomPanel>(new DockPanelRegistrationRules
            {
                SingleInstanceOnly = true,
                IsHiddenFromToolbar = true,
                IsHiddenFromMenu = true,
            });
            m_dockingManager.UISyncVM.RegisterPanelDisplayOverride<SingleInstanceShowRoomPanel>("Single Inst");

            DockZoneView rootZone = m_dockingManager.CreateRootDockZone();
            rootZone.TranslatesAutoresizingMaskIntoConstraints = false;
            m_dockArea.AddSubview(rootZone);
            PinToEdges(rootZone, m_dockArea);

            m_toolbar.DockingManager = m_dockingManager;

            DockZoneViewModel zone = m_dockingManager.FindFirstAvailableDockZone();
            if (zone != null)
            {
                m_dockingManager.DockNewPanel<ShowRoomPanel>(zone).Label = "Panel A";
                m_dockingManager.DockNewPanel<ShowRoomPanel>(zone).Label = "Panel B";

                // Always in the layout, never in the toolbar or menu
                m_dockingManager.DockNewPanel<HiddenInfraShowRoomPanel>(zone);
            }
        }

        private void AddTab (ThemedView tabArea, NSView tab, Func<bool> readIsHidden)
        {
            tab.TranslatesAutoresizingMaskIntoConstraints = false;
            tabArea.AddSubview(tab);
            PinToEdges(tab, tabArea);
            m_bindings.BindHidden(tab, m_settings, nameof(DockingSettings.SelectedTab), readIsHidden);
        }

        // The options on the left, and what they do on the right. macOS has no taskbar entry and no icon of its own for a
        //  window, so the taskbar and icon options the WPF and WinUI3 pages have are not here.
        private NSView BuildCustomizationsTab ()
        {
            const double kLabelWidth = 120.0;
            const double kEditorWidth = 200.0;

            var options = new FillStack(NSUserInterfaceLayoutOrientation.Vertical, spacing: 8.0);

            var titleStyle = new EnumComboBox();
            m_bindings.BindSelectedItem(titleStyle, m_settings, nameof(DockingSettings.TitleStyle), this.ReadTitleStyle, this.WriteTitleStyle);
            options.Add(MakeOptionRow("Tear-off Title:", titleStyle, kLabelWidth, kEditorWidth));

            var fixedTitle = new ThemedTextField();
            m_bindings.BindText(fixedTitle, m_settings, nameof(DockingSettings.FixedTitle), this.ReadFixedTitle, this.WriteFixedTitle);
            NSView fixedTitleRow = MakeOptionRow("Fixed Title:", fixedTitle, kLabelWidth, kEditorWidth);
            m_bindings.BindHidden(fixedTitleRow, m_settings, nameof(DockingSettings.TitleStyle), this.IsFixedTitleHidden);
            options.Add(fixedTitleRow);

            var summaryLimit = new NumericEditor { EnforceNumericType = typeof(int), Minimum = 1 };
            m_bindings.BindValue(summaryLimit, m_settings, nameof(DockingSettings.SummaryLimit), this.ReadSummaryLimit, this.WriteSummaryLimit);
            options.Add(MakeOptionRow("Summary Limit:", summaryLimit, kLabelWidth, kEditorWidth));

            var explanation = new FillStack(NSUserInterfaceLayoutOrientation.Vertical, spacing: 6.0);
            explanation.Add(ShowroomStyle.Body("A tear-off is the window a panel goes into when it's dragged out of the main window. Each option here is a property on the DockingManager, and a change applies to the tear-offs already open as well as new ones."));
            explanation.Add(ShowroomStyle.Body("Tear-off Title (TearoffWindowTitleStyle) is what each tear-off's own title strip shows, and what macOS calls it in Mission Control and to screen readers. Summary, the default, lists its panels' titles, and past the summary limit reads like 'Panel A +2'. First takes its first panel's title. Fixed gives every tear-off the fixed title (FixedTearoffWindowTitle), or the main window's title while that is empty."));
            explanation.Add(ShowroomStyle.Body("Summary Limit (TearoffWindowTitleSummaryLimit) is the most panel titles a Summary title lists by name, 2 by default."));
            explanation.Add(ShowroomStyle.Body("A tear-off belongs to the main window: it stays above it, goes into the Dock and comes back with it, and closes with it. A Mac window has no taskbar entry and no icon of its own, so WPF's and WinUI3's taskbar and icon options aren't here."));

            var explanationScroll = new NSScrollView
            {
                HasVerticalScroller = true,
                DrawsBackground = false,
                DocumentView = explanation,
            };
            explanation.TranslatesAutoresizingMaskIntoConstraints = false;
            NSClipView clip = explanationScroll.ContentView;
            NSLayoutConstraint.ActivateConstraints(new[]
            {
                explanation.TopAnchor.ConstraintEqualTo(clip.TopAnchor),
                explanation.LeadingAnchor.ConstraintEqualTo(clip.LeadingAnchor),
                explanation.WidthAnchor.ConstraintEqualTo(clip.WidthAnchor),
            });

            var tab = new FillStack(NSUserInterfaceLayoutOrientation.Horizontal, spacing: 20.0);
            tab.Add(options, alignment: eFillStackCrossAlignment.Start);
            tab.Add(explanationScroll, grows: true);
            return tab;
        }

        private NSView BuildLeakProbesTab ()
        {
            var tab = new FillStack(NSUserInterfaceLayoutOrientation.Vertical, spacing: 6.0);
            tab.Add(ShowroomStyle.Understated("Each probe builds a fresh manager against the showroom window, disposes it, and checks that it was collected. Collected means nothing pinned it past Dispose; still alive likely means a watch or handler was never let go of."));
            tab.Add(this.MakeProbeRow("Probe DockingManager", this.ProbeDockingManager, m_dockingManagerProbeStatus));
            tab.Add(this.MakeProbeRow("Probe WindowManager", this.ProbeWindowManager, m_windowManagerProbeStatus));
            tab.Add(this.MakeProbeRow("Probe x5 (open/close cycles)", this.ProbeCycles, m_cycleProbeStatus));
            tab.Add(this.MakeProbeRow("Probe with panels and a tearoff", this.ProbeWithPanels, m_panelsProbeStatus));
            return tab;
        }

        private NSView MakeProbeRow (string title, Action probe, NSTextField status)
        {
            const double kButtonWidth = 220.0;

            var button = new AJutButton { Title = title, TranslatesAutoresizingMaskIntoConstraints = false };
            button.WidthAnchor.ConstraintEqualTo((nfloat)kButtonWidth).Active = true;
            m_bindings.BindCommand(button, new ActionCommand(probe));

            var row = new FillStack(NSUserInterfaceLayoutOrientation.Horizontal, spacing: 8.0);
            row.Add(button, alignment: eFillStackCrossAlignment.Center);
            row.Add(status, grows: true, alignment: eFillStackCrossAlignment.Center);
            return row;
        }

        private static NSView MakeOptionRow (string label, NSView editor, double labelWidth, double editorWidth)
        {
            NSTextField labelField = ShowroomStyle.Body(label);
            labelField.TranslatesAutoresizingMaskIntoConstraints = false;
            labelField.WidthAnchor.ConstraintEqualTo((nfloat)labelWidth).Active = true;
            editor.TranslatesAutoresizingMaskIntoConstraints = false;
            editor.WidthAnchor.ConstraintEqualTo((nfloat)editorWidth).Active = true;

            var row = new FillStack(NSUserInterfaceLayoutOrientation.Horizontal, spacing: 8.0);
            row.Add(labelField, alignment: eFillStackCrossAlignment.Center);
            row.Add(editor, alignment: eFillStackCrossAlignment.Center);
            return row;
        }

        private static void PinToEdges (NSView view, NSView container)
        {
            NSLayoutConstraint.ActivateConstraints(new[]
            {
                view.TopAnchor.ConstraintEqualTo(container.TopAnchor),
                view.BottomAnchor.ConstraintEqualTo(container.BottomAnchor),
                view.LeadingAnchor.ConstraintEqualTo(container.LeadingAnchor),
                view.TrailingAnchor.ConstraintEqualTo(container.TrailingAnchor),
            });
        }

        private object ReadSelectedTab () => m_settings.SelectedTab;
        private void WriteSelectedTab (object value) => m_settings.SelectedTab = value as string ?? kCustomizationsTab;
        private bool IsCustomizationsTabHidden () => m_settings.SelectedTab != kCustomizationsTab;
        private bool IsLeakProbesTabHidden () => m_settings.SelectedTab != kLeakProbesTab;
        private bool IsCodeTabHidden () => m_settings.SelectedTab != kCodeTab;
        private object ReadTitleStyle () => m_settings.TitleStyle;
        private void WriteTitleStyle (object value) => m_settings.TitleStyle = (eTearoffWindowTitleStyle)value;
        private bool IsFixedTitleHidden () => m_settings.TitleStyle != eTearoffWindowTitleStyle.Fixed;
        private string ReadFixedTitle () => m_settings.FixedTitle;
        private void WriteFixedTitle (string value) => m_settings.FixedTitle = value ?? String.Empty;
        private object ReadSummaryLimit () => m_settings.SummaryLimit;
        private void WriteSummaryLimit (object value) => m_settings.SummaryLimit = Convert.ToInt32(value);

        private void SaveLayout ()
        {
            m_dockingManager?.SaveDockLayoutToPersistentStorage();
        }

        [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "Every panel type a layout here can name is registered with RegisterDisplayFactory<T> in BuildDocking, which is what the warning asks for.")]
        private void LoadLayout ()
        {
            m_dockingManager?.ReloadDockLayoutFromPersistentStorage();
        }

        // Back to the panels the page starts with. The manager is let go the way leaving the page lets it go (its tearoffs
        // close and its zone tree is torn down), and a new one is built in its place. The saved layout is left as it is.
        private void ResetLayout ()
        {
            if (this.Window == null)
            {
                return;
            }

            m_toolbar.DockingManager = null;
            m_dockingManager?.Dispose();
            m_dockingManager = null;
            foreach (NSView view in m_dockArea.Subviews)
            {
                view.RemoveFromSuperview();
            }

            this.BuildDocking(this.Window);
        }

        private static void RegisterTypeIdOf<T> () => TypeIdRegistrar.RegisterTypeId<T>(TypeIdRegistrar.GetTypeIdFor<T>());

        private void SetAllValues ()
        {
            if (m_dockingManager == null)
            {
                return;
            }

            double newValue = new Random().NextDouble();
            foreach (IDockableDisplayElement display in m_dockingManager.EnumerateDisplays())
            {
                if (display is ShowRoomPanel panel)
                {
                    panel.Value = newValue;
                }
            }
        }

        private void ProbeDockingManager () => _ = this.ProbeAsync(m_dockingManagerProbeStatus, 1, this.BuildAndDropDockingManager);
        private void ProbeWindowManager () => _ = this.ProbeAsync(m_windowManagerProbeStatus, 1, this.BuildAndDropWindowManager);
        private void ProbeCycles () => _ = this.ProbeAsync(m_cycleProbeStatus, 5, this.BuildAndDropDockingManager);
        private void ProbeWithPanels () => _ = this.ProbeAsync(m_panelsProbeStatus, 1, this.BuildAndDropDockingManagerWithPanels);

        // Builds and drops a manager per cycle, then collects, the way the Leak Probes page does: a pause between passes
        //  lets the run loop drain its autorelease pool, so AppKit has let go of the notification watches before a
        //  collection looks for the managers
        private async Task ProbeAsync (NSTextField status, int cycles, Func<NSWindow, WeakReference> buildAndDrop)
        {
            const int kPasses = 4;
            const int kPauseMilliseconds = 150;

            NSWindow root = this.Window;
            if (m_isProbing || (root == null))
            {
                return;
            }

            m_isProbing = true;
            status.StringValue = "running...";
            var dropped = new WeakReference[cycles];
            for (int cycle = 0; cycle < cycles; ++cycle)
            {
                dropped[cycle] = buildAndDrop(root);
            }

            for (int pass = 0; pass < kPasses; ++pass)
            {
                await Task.Delay(kPauseMilliseconds);
                GC.Collect();
                GC.WaitForPendingFinalizers();
                GC.Collect();
            }

            int collected = 0;
            foreach (WeakReference weak in dropped)
            {
                if (!weak.IsAlive)
                {
                    ++collected;
                }
            }

            status.StringValue = collected == cycles
                ? $"PASS - {collected}/{cycles} collected after Dispose"
                : $"FAIL - only {collected}/{cycles} collected after Dispose (something is still pinning it)";
            m_isProbing = false;
        }

        // Kept out of line, so the only strong reference to the manager is gone by the time the caller collects
        [MethodImpl(MethodImplOptions.NoInlining)]
        private WeakReference BuildAndDropDockingManager (NSWindow root)
        {
            var manager = new DockingManager(root, "leak-probe-" + Guid.NewGuid().ToString("N"));
            var weak = new WeakReference(manager);
            manager.Dispose();
            return weak;
        }

        // A panel docked in the root zone and another torn off, both still open when the manager is disposed: a panel the
        //  manager leaves behind can't keep it alive, and a panel that closes with it has to let go of its own bindings
        [MethodImpl(MethodImplOptions.NoInlining)]
        private WeakReference BuildAndDropDockingManagerWithPanels (NSWindow root)
        {
            const double kTearoffOffset = 40.0;
            const double kTearoffSize = 240.0;

            var manager = new DockingManager(root, "leak-probe-" + Guid.NewGuid().ToString("N"));
            manager.RegisterDisplayFactory<ShowRoomPanel>();
            DockZoneView rootZone = manager.CreateRootDockZone();
            manager.DockNewPanel<ShowRoomPanel>(rootZone.ViewModel).Label = "Probe A";
            ShowRoomPanel tornOff = manager.DockNewPanel<ShowRoomPanel>(rootZone.ViewModel);
            tornOff.Label = "Probe B";

            // Just inside the root's top-left corner, measured down from the top of the primary screen as DoTearoff takes it
            CGRect rootFrame = root.Frame;
            nfloat left = rootFrame.X + (nfloat)kTearoffOffset;
            nfloat top = NSScreen.Screens[0].Frame.Height - rootFrame.GetMaxY() + (nfloat)kTearoffOffset;
            var topLeft = new CGPoint(left, top);
            manager.DoTearoff(tornOff, topLeft, new CGSize((nfloat)kTearoffSize, (nfloat)kTearoffSize));

            var weak = new WeakReference(manager);
            manager.Dispose();
            return weak;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private WeakReference BuildAndDropWindowManager (NSWindow root)
        {
            var manager = new WindowManager(root);
            var weak = new WeakReference(manager);
            manager.Dispose();
            return weak;
        }

        // ===========[ Subclasses/structs ]====================================
        // The page's own copy of the options, which outlives each manager Reset Layout builds
        private sealed class DockingSettings : NotifyPropertyChanged
        {
            private eTearoffWindowTitleStyle m_titleStyle = eTearoffWindowTitleStyle.Summary;
            private string m_fixedTitle = "Show Room";
            private int m_summaryLimit = DockTearoffWindowTitle.kDefaultSummaryLimit;
            private string m_selectedTab = kCustomizationsTab;

            public eTearoffWindowTitleStyle TitleStyle
            {
                get => m_titleStyle;
                set => this.SetAndRaiseIfChanged(ref m_titleStyle, value);
            }

            public string FixedTitle
            {
                get => m_fixedTitle;
                set => this.SetAndRaiseIfChanged(ref m_fixedTitle, value);
            }

            public int SummaryLimit
            {
                get => m_summaryLimit;
                set => this.SetAndRaiseIfChanged(ref m_summaryLimit, value);
            }

            public string SelectedTab
            {
                get => m_selectedTab;
                set => this.SetAndRaiseIfChanged(ref m_selectedTab, value);
            }
        }
    }
}
