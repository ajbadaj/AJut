namespace AJutShowRoomGtk.UI.Diagnostics
{
    using System;
    using System.Collections.Generic;
    using AJut.UX.Controls;
    using AJut.UX.Docking;
    using AJut.UX.Helpers;
    using AJut.UX.Theming;
    using AJutShowRoomGtk.UI.ContentFlows;
    using AJutShowRoomGtk.UI.Controls;

    /// <summary>
    /// Every control the AJut theme styles, in each state side by side and labeled, so a palette can be judged in one
    /// look: switch Dark, Light, System, the AJut theme and Touch in the theme bar and watch every state at once. The same
    /// sections as the other showrooms' Theme Tester.
    /// </summary>
    /// <remarks>
    /// There is one pointer, so pointer over and pressed are drawn by subclasses that pin CurrentState. Disabled is the real
    /// thing. GTK's own widgets can be told to look pointed at or pressed, so theirs are real too.
    /// </remarks>
    public sealed class ThemeTesterPage : ShowroomPage
    {
        private const string kNotchedShape = "M 0,0 20,20 40,0 150,0 150,100 100,90 0,100 Z";

        private readonly List<AJutButton> m_accented = new List<AJutButton>();
        private readonly List<DockZoneView> m_dockZones = new List<DockZoneView>();

        // ===========[ Setup/Construction/Teardown ]===========================
        public ThemeTesterPage ()
            : base("Theme Tester", "Every control the AJut theme styles, in each of its states side by side. Use the theme bar to switch the look, the AJut theme and Touch, and judge every state at once. The \"Rest\" samples are live: move over and press them too.")
        {
            // 1. AJut's buttons
            this.AddHeading("AJutButton");
            this.AddButtonStates("Button", _ => { });

            this.AddHeading("AJutButton, the theme's accent (SystemAccentColor) as its PropagatedAccentColor");
            this.AddButtonStates("Button", m_accented.Add);

            this.AddHeading("AJutToggleButton, checked");
            this.AddStates(
                new StateSample("Rest", MakeCheckedToggle(AJutToggleButton.New())),
                new StateSample("Pointer over", MakeCheckedToggle(PinnedToggleButton.New(eManagedButtonState.PointerOver))),
                new StateSample("Pressed", MakeCheckedToggle(PinnedToggleButton.New(eManagedButtonState.Pressed))),
                new StateSample("Disabled", Disabled(MakeCheckedToggle(AJutToggleButton.New())))
            );

            this.AddHeading("AJutButton, IsSymbolColored");
            this.AddButtonStates("Symbol", MakeSymbol);

            this.AddHeading("AJutButton, CustomShape outlined, with a title");
            this.AddButtonStates("Shape", MakeShape);

            // 2. GTK's own widgets, which the AJut theme restyles
            this.AddHeading("Button and ToggleButton");
            this.AddStates(
                new StateSample("Rest", Gtk.Button.NewWithLabel("Button")),
                new StateSample("Pointer over", InState(Gtk.Button.NewWithLabel("Button"), Gtk.StateFlags.Prelight)),
                new StateSample("Pressed", InState(Gtk.Button.NewWithLabel("Button"), Gtk.StateFlags.Active)),
                new StateSample("Checked", MakeStockToggle()),
                new StateSample("Disabled", Disabled(Gtk.Button.NewWithLabel("Button")))
            );

            this.AddHeading("Entry and SpinButton");
            this.AddStates(
                new StateSample("Rest", MakeEntry("Text")),
                new StateSample("Placeholder", MakeEntry(null)),
                new StateSample("Disabled", Disabled(MakeEntry("Text"))),
                new StateSample("SpinButton", MakeSpinner())
            );

            this.AddHeading("CheckButton");
            this.AddStates(
                new StateSample("Unchecked", MakeCheck(isChecked: false)),
                new StateSample("Checked", MakeCheck(isChecked: true)),
                new StateSample("Unchecked, disabled", Disabled(MakeCheck(isChecked: false))),
                new StateSample("Checked, disabled", Disabled(MakeCheck(isChecked: true)))
            );

            this.AddHeading("Switch");
            this.AddStates(
                new StateSample("Off", MakeSwitch(isOn: false)),
                new StateSample("On", MakeSwitch(isOn: true)),
                new StateSample("Off, disabled", Disabled(MakeSwitch(isOn: false))),
                new StateSample("On, disabled", Disabled(MakeSwitch(isOn: true)))
            );

            this.AddHeading("DropDown and Scale");
            this.AddStates(
                new StateSample("DropDown, open it", MakeDropDown()),
                new StateSample("Disabled", Disabled(MakeDropDown())),
                new StateSample("Scale", MakeSlider()),
                new StateSample("Disabled", Disabled(MakeSlider()))
            );

            // 3. AJut's other controls
            this.AddHeading("ToggleStrip");
            this.AddStates(
                new StateSample("Two picked", MakeStrip()),
                new StateSample("Disabled", Disabled(MakeStrip())),
                new StateSample("OverflowPopup", MakeNarrowStrip(eToggleStripOverflow.OverflowPopup)),
                new StateSample("Scroll", MakeNarrowStrip(eToggleStripOverflow.Scroll)),
                new StateSample("Scroll, disabled", Disabled(MakeNarrowStrip(eToggleStripOverflow.Scroll))),
                new StateSample("EnumToggleStrip, disabled", Disabled(MakeEnumStrip()))
            );
            this.AddText("A strip draws its own items, so move over them and press them for those looks.");

            this.AddHeading("NumericEditor");
            this.AddStates(
                new StateSample("Rest", MakeEditor(_ => { })),
                new StateSample("Out of bounds (0 to 10)", MakeEditor(ShowAnError)),
                new StateSample("Read-only", MakeEditor(editor => editor.IsReadOnly = true)),
                new StateSample("Disabled", Disabled(MakeEditor(_ => { }))),
                new StateSample("With a label", MakeEditor(editor => editor.Label = "Size"))
            );

            this.AddHeading("AutoBrushBorder");
            this.AddStates(
                new StateSample("The accent", AutoBrushPage.MakePill("Pill")),
                new StateSample("A dark color", AutoBrushPage.MakePill("Pill", new ColorArgb(0xFF, 0x8B, 0x00, 0x00))),
                new StateSample("A light color", AutoBrushPage.MakePill("Pill", new ColorArgb(0xFF, 0xFF, 0xD7, 0x00))),
                new StateSample("Disabled", Disabled(AutoBrushPage.MakePill("Pill", new ColorArgb(0xFF, 0x8B, 0x00, 0x00))))
            );

            this.AddHeading("PopupMenuButton");
            this.AddStates(
                new StateSample("Click it", MakeMenuButton()),
                new StateSample("Disabled", Disabled(MakeMenuButton()))
            );

            const int kTightToolbarWidth = 115;
            this.AddHeading("AJutToolbar");
            this.AddStates(
                new StateSample("Full size", MakeToolbar()),
                new StateSample("Small, with some hidden", ShowroomStyle.TightRoom(MakeToolbar(), kTightToolbarWidth, -1)),
                new StateSample("Disabled", Disabled(MakeToolbar()))
            );

            this.AddHeading("BumpStack");
            this.AddStates(
                new StateSample("At its start", MakeBumpStack(_ => { })),
                new StateSample("Bump it", MakeBumpStack(stack => stack.Orientation = Gtk.Orientation.Vertical)),
                new StateSample("Disabled", Disabled(MakeBumpStack(_ => { })))
            );

            this.AddHeading("PageStack");
            this.AddStates(
                new StateSample("On its first page", MakePageStack(_ => { })),
                new StateSample("In the middle", MakePageStack(stack => stack.SelectedIndex = 4)),
                new StateSample("Buttons not ghosts", MakePageStack(stack => stack.ProgressionButtonIsGhost = false)),
                new StateSample("Disabled", Disabled(MakePageStack(_ => { })))
            );

            this.AddHeading("Svg");
            this.AddStates(new StateSample("The same in every theme", SvgPage.MakeStar()));

            this.AddHeading("ColorEditIngressControl");
            this.AddStates(
                new StateSample("Click it", ColorEditIngressControlPage.MakeSwatch(new ColorArgb(0xFF, 0x18, 0x6E, 0x11))),
                new StateSample("Half see-through", ColorEditIngressControlPage.MakeSwatch(new ColorArgb(0x80, 0x18, 0x6E, 0x11))),
                new StateSample("Disabled", Disabled(ColorEditIngressControlPage.MakeSwatch(new ColorArgb(0xFF, 0x18, 0x6E, 0x11))))
            );

            this.AddHeading("PathSelectionControl");
            this.AddStates(
                new StateSample("Rest, click in it", PathSelectionControlPage.MakeFolder("/usr/share")),
                new StateSample("Invalid", PathSelectionControlPage.MakeFolder("/not/there")),
                new StateSample("Prompt", PathSelectionControlPage.MakeFolder(null)),
                new StateSample("Disabled", Disabled(PathSelectionControlPage.MakeFolder("/usr/share")))
            );

            this.AddHeading("BusyWait");
            this.AddStates(
                new StateSample("Spinning", MakeBusyWait(isOverlay: false, isSpinning: true)),
                new StateSample("Stopped", MakeBusyWait(isOverlay: false, isSpinning: false)),
                new StateSample("Overlay", MakeBusyWait(isOverlay: true, isSpinning: true))
            );

            this.AddHeading("EditableTextBlock");
            this.AddStates(
                new StateSample("Label, double-click to edit", MakeTextBlock(_ => { })),
                new StateSample("Empty, point to edit", MakeTextBlock(textBlock =>
                {
                    textBlock.Text = null;
                    textBlock.EditTextInstigatorAction = eEditTextInstigator.MouseOver;
                })),
                new StateSample("Read only", MakeTextBlock(textBlock => textBlock.IsReadOnly = true)),
                new StateSample("Disabled", Disabled(MakeTextBlock(_ => { })))
            );

            this.AddHeading("DateTimeEditIngressControl");
            this.AddStates(
                new StateSample("Date", MakeDateControl(_ => { })),
                new StateSample("Date and time", MakeDateControl(control => control.IncludeTime = true)),
                new StateSample("Empty, so invalid", MakeDateControl(control =>
                {
                    control.TreatEmptyAsInvalid = true;
                    control.EditDateTime = null;
                })),
                new StateSample("Read-only", MakeDateControl(control => control.IsReadOnly = true)),
                new StateSample("Disabled", Disabled(MakeDateControl(_ => { })))
            );

            // 4. Panels
            this.AddHeading("ThemedView");
            this.AddStates(
                new StateSample("A gradient, themed", MakePanel("AJut_Brush_PopOutControlBackground")),
                new StateSample("One color", MakePanel(ShowroomStyle.CodeBackground))
            );

            this.AddHeading("DockZoneView");
            this.AddStates(
                new StateSample("Tabs", this.MakeDockZone("Selected", "Point at this", "Another")),
                new StateSample("One panel", this.MakeDockZone("Only panel")),
                new StateSample("Empty, point at it", this.MakeDockZone())
            );

            this.AddHeading("Dock panel toolbar buttons");
            this.AddStates(
                new StateSample("Add, rest", MakeToolbarButton(DockPanelAddButton.New(), "Add Panel")),
                new StateSample("Add, pointer over", MakeToolbarButton(PinnedDockPanelAddButton.New(eManagedButtonState.PointerOver), "Add Panel")),
                new StateSample("Add, pressed", MakeToolbarButton(PinnedDockPanelAddButton.New(eManagedButtonState.Pressed), "Add Panel")),
                new StateSample("Toggle, off", MakeToolbarButton(DockPanelShowHideToggleButton.New(), "Panel")),
                new StateSample("Toggle, on", MakeCheckedPanelToggle(DockPanelShowHideToggleButton.New())),
                new StateSample("On, pointer over", MakeCheckedPanelToggle(PinnedDockPanelToggleButton.New(eManagedButtonState.PointerOver)))
            );

            this.AddHeading("ThemedSplitView");
            this.AddStates(
                new StateSample("Dividers", MakeSplit(isDividerFocused: false)),
                new StateSample("With the keyboard focus", MakeSplit(isDividerFocused: true))
            );

            this.AddHeading("AutoGrid");
            this.AddStates(
                new StateSample("Its border", MakeGrid(borderThickness: 2.0, hasResizers: false)),
                new StateSample("Resizers", MakeGrid(borderThickness: 0.0, hasResizers: true))
            );

            // 5. The tree and the property grid
            this.AddHeading("FlatTreeListView");
            this.AddText("The selection is grey until the tree has the keyboard. Move over rows and chevrons, and drag one.");
            this.AddStates(
                new StateSample("A row selected", MakeTree()),
                new StateSample("Disabled", Disabled(MakeTree()))
            );

            this.AddHeading("PropertyGrid");
            this.AddText("Click a name to see its row marked, and point at the end of one for the line that sizes the names.");
            this.AddStates(
                new StateSample("Rest", MakePropertyGrid(isReadOnly: false)),
                new StateSample("Read-only", MakePropertyGrid(isReadOnly: true))
            );

            // An accent is a color and not a key, so it is looked up again whenever the theme changes
            ThemedColors.ThemeLoadedChanged += this.OnThemeChanged;
            ThemedColors.UsesTouchVariantChanged += this.OnThemeChanged;
            ShowroomApp.ThemeManager.ThemeChanged += this.OnThemeChanged;
            this.OnThemeChanged(this, EventArgs.Empty);
        }

        protected override void OnTeardown ()
        {
            m_dockZones.ForEach(z => z.Teardown());
            ThemedColors.ThemeLoadedChanged -= this.OnThemeChanged;
            ThemedColors.UsesTouchVariantChanged -= this.OnThemeChanged;

            // Gone already when the page goes because the app is closing
            if (ShowroomApp.ThemeManager != null)
            {
                ShowroomApp.ThemeManager.ThemeChanged -= this.OnThemeChanged;
            }
        }

        // ===========[ Events ]================================================
        private void OnThemeChanged (object sender, EventArgs e)
        {
            ColorArgb accent = ThemedColors.Get("SystemAccentColor");
            foreach (AJutButton button in m_accented)
            {
                button.PropagatedAccentColor = accent;
            }
        }

        // ===========[ Helper Methods ]========================================
        /// <summary>A row of samples, each with what it is under it</summary>
        private void AddStates (params StateSample[] samples)
        {
            const int kSampleSpacing = 18;
            const int kCaptionSpacing = 6;

            Gtk.Box row = Gtk.Box.New(Gtk.Orientation.Horizontal, kSampleSpacing);
            foreach (StateSample sample in samples)
            {
                sample.Widget.SetHalign(Gtk.Align.Start);
                sample.Widget.SetValign(Gtk.Align.End);
                sample.Widget.SetVexpand(true);

                Gtk.Box column = Gtk.Box.New(Gtk.Orientation.Vertical, kCaptionSpacing);
                column.Append(sample.Widget);
                column.Append(ShowroomStyle.Understated(sample.Label));
                row.Append(column);
            }

            this.AddDemo(row);
        }

        private static NumericEditor MakeEditor (Action<NumericEditor> style)
        {
            NumericEditor editor = NumericEditor.New();
            editor.Value = 5;
            style(editor);
            return editor;
        }

        // As if it was typed: a value set from code is brought inside the bounds
        private static void ShowAnError (NumericEditor editor)
        {
            editor.Maximum = 10;
            editor.TextField.SetText("42");
        }

        private static PopupMenuButton MakeMenuButton ()
        {
            PopupMenuButton button = PopupMenuButton.New();
            button.ButtonContent = "Menu";
            button.MenuItems.Add(new PopupMenuItem("Plain"));
            button.MenuItems.Add(new PopupMenuItem("Disabled") { IsEnabled = false });
            button.MenuItems.Add(new PopupMenuItem("Checked") { IsCheckable = true, IsChecked = true });
            button.MenuItems.Add(new PopupMenuItem("Icon") { Icon = PathMarkup.Parse(kNotchedShape) });
            return button;
        }

        private static AJutToolbar MakeToolbar ()
        {
            AJutToolbarToggleButton toggle = AJutToolbarToggleButton.New();
            toggle.Icon = PathMarkup.Parse(kNotchedShape);
            toggle.Label = "On";
            toggle.IsChecked = true;
            AJutToolbarDropDownButton dropDown = AJutToolbarDropDownButton.New();
            dropDown.Label = "Menu";
            dropDown.MenuItems.Add(new PopupMenuItem("Plain"));
            AJutToolbarButton button = AJutToolbarButton.New();
            button.Icon = PathMarkup.Parse(kNotchedShape);
            button.Label = "Button";

            AJutToolbar toolbar = AJutToolbar.New();
            foreach (Gtk.Widget item in new Gtk.Widget[] { toggle, AJutToolbarSeparator.New(), button, dropDown })
            {
                toolbar.Items.Add(item);
            }

            return toolbar;
        }

        private static Gtk.Widget MakeBumpStack (Action<BumpStack> style)
        {
            const int kLength = 150;
            const int kDepth = 90;

            BumpStack stack = BumpStack.New();
            foreach (string text in new[] { "One", "Two", "Three", "Four", "Five" })
            {
                AJutButton button = AJutButton.New();
                button.Title = text;
                stack.Children.Add(button);
            }

            style(stack);
            bool isVertical = stack.Orientation == Gtk.Orientation.Vertical;
            return ShowroomStyle.TightRoom(stack, isVertical ? kDepth : kLength, isVertical ? kDepth : -1);
        }

        private static Gtk.Widget MakePageStack (Action<PageStack> style)
        {
            const int kWidth = 220;
            const int kHeight = 100;
            const int kPageCount = 9;

            PageStack stack = PageStack.New();
            stack.ShowDots = true;
            stack.DotReach = 2;
            stack.ShowPageCount = true;
            for (int index = 0; index < kPageCount; ++index)
            {
                stack.Children.Add(PageStackPage.MakePage($"Page {index + 1}", index));
            }

            style(stack);
            stack.SetSizeRequest(kWidth, kHeight);
            return stack;
        }

        private static ToggleStrip MakeStrip ()
        {
            ToggleStrip strip = ToggleStrip.New();
            strip.ItemsSource = new[] { "One", "Two", "Three", "Four", "Five", "Six" };
            strip.SelectedItem = "Two";
            return strip;
        }

        private static EnumToggleStrip MakeEnumStrip ()
        {
            EnumToggleStrip strip = EnumToggleStrip.New();
            strip.SelectedItem = eAppThemeConfiguration.Dark;
            return strip;
        }

        private static Gtk.Widget MakeNarrowStrip (eToggleStripOverflow overflow)
        {
            const int kNarrow = 150;

            ToggleStrip strip = MakeStrip();
            strip.OverflowBehavior = overflow;
            return ShowroomStyle.TightRoom(strip, kNarrow, -1);
        }

        /// <summary>One look of AJutButton in its four states</summary>
        private void AddButtonStates (string title, Action<AJutButton> style)
        {
            this.AddStates(
                new StateSample("Rest", _Style(AJutButton.New())),
                new StateSample("Pointer over", _Style(PinnedButton.New(eManagedButtonState.PointerOver))),
                new StateSample("Pressed", _Style(PinnedButton.New(eManagedButtonState.Pressed))),
                new StateSample("Disabled", Disabled(_Style(AJutButton.New())))
            );

            AJutButton _Style (AJutButton button)
            {
                button.Title = title;
                style(button);
                return button;
            }
        }

        private static void MakeSymbol (AJutButton button) => button.IsSymbolColored = true;

        private static void MakeShape (AJutButton button)
        {
            button.CustomShape = PathMarkup.Parse(kNotchedShape);
            button.CustomShapeStretch = ePathStretch.Fill;
            button.SetSizeRequest(120, 60);
        }

        private static AJutToggleButton MakeCheckedToggle (AJutToggleButton toggle)
        {
            toggle.Title = "Toggle";
            toggle.IsChecked = true;
            return toggle;
        }

        private static DockPanelToolbarButton MakeToolbarButton (DockPanelToolbarButton button, string title)
        {
            button.Title = title;
            return button;
        }

        private static DockPanelToolbarButton MakeCheckedPanelToggle (DockPanelShowHideToggleButton toggle)
        {
            toggle.IsChecked = true;
            return MakeToolbarButton(toggle, "Panel");
        }

        private static T Disabled<T> (T widget)
            where T : Gtk.Widget
        {
            widget.SetSensitive(false);
            return widget;
        }

        private static Gtk.Widget InState (Gtk.Widget widget, Gtk.StateFlags state)
        {
            // Out of the pointer's way, or moving over it and off again would take the state away
            widget.SetCanTarget(false);
            widget.SetStateFlags(state, false);
            return widget;
        }

        private static Gtk.Widget MakeStockToggle ()
        {
            Gtk.ToggleButton toggle = Gtk.ToggleButton.NewWithLabel("Toggle");
            toggle.SetActive(true);
            return toggle;
        }

        private static Gtk.Widget MakeEntry (string text)
        {
            Gtk.Entry entry = Gtk.Entry.New();
            entry.SetPlaceholderText("Type here");
            entry.SetText(text ?? String.Empty);
            return entry;
        }

        private static Gtk.Widget MakeSpinner ()
        {
            Gtk.SpinButton spinner = Gtk.SpinButton.NewWithRange(0, 100, 1);
            spinner.SetValue(42);
            return spinner;
        }

        private static Gtk.Widget MakeCheck (bool isChecked)
        {
            Gtk.CheckButton check = Gtk.CheckButton.NewWithLabel("Check");
            check.SetActive(isChecked);
            return check;
        }

        private static Gtk.Widget MakeSwitch (bool isOn)
        {
            Gtk.Switch toggle = Gtk.Switch.New();
            toggle.SetActive(isOn);
            return toggle;
        }

        private static Gtk.Widget MakeDropDown () => Gtk.DropDown.NewFromStrings(new[] { "January", "February", "March", "April" });

        private static Gtk.Widget MakeSlider ()
        {
            Gtk.Scale slider = Gtk.Scale.NewWithRange(Gtk.Orientation.Horizontal, 0, 100, 1);
            slider.SetValue(40);
            slider.SetSizeRequest(160, -1);
            return slider;
        }

        // A zone with no manager, which shows and selects its tabs but has nothing to drag them with
        private DockZoneView MakeDockZone (params string[] titles)
        {
            const int kLength = 240;
            const int kDepth = 140;

            var zone = new DockZoneViewModel(null);
            foreach (string title in titles)
            {
                ShowRoomPanel panel = ShowRoomPanel.New();
                panel.Setup(new DockingContentAdapterModel(null) { Display = panel });
                panel.Label = title;
                zone.AddDockedContent(panel);
            }

            zone.SelectedIndex = 0;
            DockZoneView view = DockZoneView.New(zone);
            view.SetHexpand(false);
            view.SetSizeRequest(kLength, kDepth);
            m_dockZones.Add(view);
            return view;
        }

        private static ThemedSplitView MakeSplit (bool isDividerFocused)
        {
            const int kLength = 180;
            const int kDepth = 60;

            ThemedSplitView split = ThemedSplitView.New();
            split.SetSizeRequest(kLength, kDepth);
            split.AddPane(Gtk.Label.New("One"));
            split.AddPane(Gtk.Label.New("Two"));
            if (isDividerFocused)
            {
                split.GetLastChild().SetStateFlags(Gtk.StateFlags.FocusVisible | Gtk.StateFlags.Focused, false);
            }

            return split;
        }

        private static BusyWait MakeBusyWait (bool isOverlay, bool isSpinning)
        {
            BusyWait busy = BusyWait.New();
            busy.Text = "Loading";
            busy.IsOverlay = isOverlay;
            busy.IsSpinning = isSpinning;
            return busy;
        }

        private static EditableTextBlock MakeTextBlock (Action<EditableTextBlock> style)
        {
            const int kLength = 150;

            EditableTextBlock textBlock = EditableTextBlock.New();
            textBlock.SetSizeRequest(kLength, -1);
            textBlock.Text = "Text";
            style(textBlock);
            return textBlock;
        }

        private static DateTimeEditIngressControl MakeDateControl (Action<DateTimeEditIngressControl> style)
        {
            DateTimeEditIngressControl control = DateTimeEditIngressControl.New();
            control.EditDateTime = new DateTime(2026, 11, 25, 14, 30, 0);
            style(control);
            return control;
        }

        private static AutoGrid MakeGrid (double borderThickness, bool hasResizers)
        {
            const int kLength = 180;
            const int kDepth = 90;

            AutoGrid grid = AutoGrid.New();
            grid.SetSizeRequest(kLength, kDepth);
            grid.FixedColumnCount = 2;
            grid.BorderThickness = new AJutButton.ButtonPadding(borderThickness, borderThickness, borderThickness, borderThickness);
            grid.AddColumnResizers = hasResizers;
            grid.AddRowResizers = hasResizers;
            foreach (string text in new[] { "One", "Two", "Three", "Four" })
            {
                grid.Append(Gtk.Label.New(text));
            }

            return grid;
        }

        private static Gtk.Widget MakeTree ()
        {
            const int kTreeWidth = 220;
            const int kTreeHeight = 150;

            FlatTreeListView tree = Controls.FlatTreeListControlPage.MakeTree(eFlatTreeSelectionMode.Single, kTreeHeight);
            tree.SetSizeRequest(kTreeWidth, kTreeHeight);
            tree.IsDragDropReorderEnabled = true;
            tree.SelectedItem = tree.Items[1];
            return tree;
        }

        private static Gtk.Widget MakePropertyGrid (bool isReadOnly)
        {
            const int kGridWidth = 420;
            const int kGridHeight = 300;

            PropertyGrid grid = Controls.PropertyGridPage.MakeGrid();
            grid.SetSizeRequest(kGridWidth, kGridHeight);
            grid.IsReadOnly = isReadOnly;
            return grid;
        }

        private static Gtk.Widget MakePanel (string backgroundKey)
        {
            const int kPanelPadding = 16;

            ThemedColors.SetUnthemedDefault("AJut_Brush_PopOutControlBackground", new ColorArgb(0xFF, 0xFB, 0xFA, 0xFA), new ColorArgb(0xFF, 0x3A, 0x3A, 0x3A));
            return ShowroomStyle.Card(backgroundKey, ShowroomStyle.Body("A label in a panel").WithMargin(kPanelPadding));
        }

        // ===========[ Subclasses/structs ]====================================
        private readonly record struct StateSample (string Label, Gtk.Widget Widget);
    }
}
