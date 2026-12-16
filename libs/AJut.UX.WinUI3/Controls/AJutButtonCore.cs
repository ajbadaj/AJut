namespace AJut.UX.Controls
{
    using System;
    using System.Collections.Generic;
    using AJut.UX.Helpers;
    using AJut.UX.Theming;
    using Microsoft.UI;
    using Microsoft.UI.Content;
    using Microsoft.UI.Windowing;
    using Microsoft.UI.Xaml;
    using Microsoft.UI.Xaml.Controls;
    using Microsoft.UI.Xaml.Controls.Primitives;
    using Microsoft.UI.Xaml.Media;
    using Microsoft.UI.Xaml.Shapes;
    using Windows.Foundation;
    using Windows.UI;
    using Windows.UI.ViewManagement;
    using eButtonSlotRole = AJut.UX.Controls.ManagedButtonRules.eButtonSlotRole;
    using eSlotSource = AJut.UX.Controls.ManagedButtonRules.eSlotSource;
    using ThemeSettings = Microsoft.UI.System.ThemeSettings;

    /// <summary>
    /// The one place every WinUI3 AJut button shape resolves and paints its look. The shape stays its stock framework
    /// type, so clicking, checking, keyboard and automation are the framework's own; this keeps the look state on a
    /// <see cref="ManagedButtonLookState"/>, re-read from the button's own IsEnabled, IsPointerOver and IsPressed on every
    /// event that can move one, and paints the resolved brushes straight onto the template's parts.
    /// </summary>
    /// <remarks>
    /// Why paint from code: the stock templates drive their brushes through {ThemeResource} keys in VisualStateManager
    /// setters, which is what forces a per instance ResourceDictionary override to recolor one, and what makes a theme
    /// key unreachable from a binding. Here the template only lays out the parts, and nothing it shows is TemplateBound
    /// to a brush, since a TemplateBinding would clobber the painted value.
    ///
    /// Where a slot's brush comes from (<see cref="ManagedButtonRules.PickSlotSource"/>): set by hand (a local value: markup,
    /// code or a binding) wins; then the accent, for the slots it drives; then the slot's own value if a Style gave it one,
    /// since WinUI3 cannot tell a Style's value from the default style's, so a Style counts as a default and an accent wins
    /// over it; then the theme key <see cref="AJutButtonKeys"/> names for the look, looked up from the button so it follows
    /// the button's own theme. A ghost at rest paints its surface transparent, never null, so it still takes the pointer.
    ///
    /// The theme a key is looked up in is the button's ActualTheme, or HighContrast while Windows' high contrast is on,
    /// which is what a {ThemeResource} reference reads: ActualTheme stays Light or Dark under high contrast, and does not
    /// change when it is switched, so the high contrast switch is watched on its own, through the button's window, while
    /// the button is loaded (<see cref="HighContrastWatch"/> says why it is watched that way). Looked up
    /// brushes are kept per theme, and dropped when the button loads again or its theme changes, since a hover or press
    /// would otherwise walk the tree and every merged dictionary for each slot. The AJut theme manager takes a window
    /// through the other theme and back to switch palettes, so a palette switch clears them too.
    ///
    /// WinUI3 gives a control no window activation event of its own, and AJut has no way from an element to its Window,
    /// so the facts are re-read on the button's own pointer events, capture loss, IsEnabledChanged, Loaded, and every
    /// change to IsPressed or IsPointerOver. A press held while its window deactivates loses its capture, which re-reads.
    /// </remarks>
    internal sealed class AJutButtonCore
    {
        // One for the app, read only: high contrast is Windows' setting, not any one window's. Reading HighContrast works in
        //  a desktop app; its HighContrastChanged event does not (see HighContrastWatch).
        private static readonly AccessibilitySettings g_accessibilitySettings = new AccessibilitySettings();
        private static bool g_hasWarnedOfMissingKeys;

        private readonly Control m_owner;
        private readonly AJutButtonSlots m_slots;
        private readonly Func<eManagedButtonState, eManagedButtonState> m_coerceLookState;
        private readonly Action m_repaintOwner;
        private readonly ManagedButtonLookState m_looks = new ManagedButtonLookState();
        private readonly AutoBrushPalette m_palette = new AutoBrushPalette();
        private readonly Dictionary<string, Brush> m_themeBrushes = new Dictionary<string, Brush>();
        private string m_themeBrushesTheme;
        private Border m_surface;
        private Shape m_shape;
        private ContentPresenter m_content;
        private SolidColorBrush m_transparent;

        // The window whose high contrast watch this button joined, so it leaves exactly that one
        private WindowId? m_highContrastWindow;

        // ===========[ Setup/Construction/Teardown ]===================================
        /// <summary>Call from the shape's constructor, once its DefaultStyleKey is set</summary>
        /// <param name="owner">The button</param>
        /// <param name="slots">The button type's slot properties</param>
        /// <param name="coerceLookState">The button's say over the state it paints (its CoerceLookState), or null for none</param>
        /// <param name="repaintOwner">
        /// How the button repaints when its theme or foreground changes, for a shape that paints its own parts (the split
        /// button's halves); null for one that paints through <see cref="AttachTemplate"/>
        /// </param>
        public AJutButtonCore (Control owner, AJutButtonSlots slots, Func<eManagedButtonState, eManagedButtonState> coerceLookState = null, Action repaintOwner = null)
        {
            m_owner = owner;
            m_slots = slots;
            m_coerceLookState = coerceLookState;
            m_repaintOwner = repaintOwner ?? this.Repaint;
            m_palette.Rebuild(this.Accent);

            // Every one of these is the owner's own event or property, so each lives exactly as long as the owner (which
            //  holds this core) and needs no unsubscribe. The app wide high contrast watch is the one that does, on Unloaded.
            owner.IsEnabledChanged += this.Owner_OnIsEnabledChanged;
            owner.Loaded += this.Owner_OnLoaded;
            owner.Unloaded += this.Owner_OnUnloaded;
            owner.ActualThemeChanged += this.Owner_OnActualThemeChanged;
            owner.RegisterPropertyChangedCallback(Control.ForegroundProperty, this.OnOwnerForegroundChanged);
            owner.RegisterPropertyChangedCallback(Control.BorderThicknessProperty, this.OnOwnerBorderThicknessChanged);
            if (owner is ButtonBase)
            {
                owner.RegisterPropertyChangedCallback(ButtonBase.IsPressedProperty, this.OnOwnerFactChanged);
                owner.RegisterPropertyChangedCallback(ButtonBase.IsPointerOverProperty, this.OnOwnerFactChanged);
            }

            if (owner is ToggleButton)
            {
                owner.RegisterPropertyChangedCallback(ToggleButton.IsCheckedProperty, this.OnOwnerIsCheckedChanged);
            }
        }

        // ===========[ Events ]===================================
        private void Owner_OnIsEnabledChanged (object sender, DependencyPropertyChangedEventArgs e) => this.RefreshFacts();

        private void Owner_OnLoaded (object sender, RoutedEventArgs e)
        {
            // Theme keys are looked up from the button, so one in a new spot in the tree may find different brushes
            m_themeBrushes.Clear();
            this.RefreshFacts();
            m_repaintOwner();

            // A button can load again in another window (a docked panel torn off), so it moves to that window's watch
            WindowId? window = HighContrastWatch.WindowOf(m_owner);
            if (m_highContrastWindow != window)
            {
                this.LeaveHighContrastWatch();
                if (window.HasValue && HighContrastWatch.TryJoin(window.Value, this))
                {
                    m_highContrastWindow = window;
                }
            }
        }

        private void Owner_OnUnloaded (object sender, RoutedEventArgs e) => this.LeaveHighContrastWatch();

        private void Owner_OnActualThemeChanged (FrameworkElement sender, object args) => this.OnThemeChanged();

        // ThemeSettings does not say which thread it raises Changed on, so the repaint is queued to the button's own. It
        //  runs at once, so holding the core until then pins nothing worth guarding against.
        private void OnHighContrastChanged ()
        {
            m_owner.DispatcherQueue?.TryEnqueue(this.OnHighContrastChangedOnOwnerThread);
        }

        private void OnHighContrastChangedOnOwnerThread () => this.OnThemeChanged();

        private void OnOwnerFactChanged (DependencyObject sender, DependencyProperty property) => this.RefreshFacts();

        private void OnOwnerIsCheckedChanged (DependencyObject sender, DependencyProperty property) => this.Repaint();

        private void OnOwnerForegroundChanged (DependencyObject sender, DependencyProperty property) => m_repaintOwner();

        private void OnOwnerBorderThicknessChanged (DependencyObject sender, DependencyProperty property) => this.OnCustomShapeLayoutChanged();

        // ===========[ Properties ]===================================
        /// <summary>The look state the button paints: the one its facts settled in, as the button coerces it</summary>
        public eManagedButtonState State => m_coerceLookState?.Invoke(m_looks.State) ?? m_looks.State;

        /// <summary>Whether the button draws its custom shape rather than its box</summary>
        public bool HasCustomShape => (m_slots.CustomShape != null) && (m_owner.GetValue(m_slots.CustomShape) != null);

        /// <summary>
        /// The width the custom shape's outline is stroked at: its own thickness when set, and otherwise the largest side of
        /// the button's BorderThickness, so a shape is outlined as thick as the box would be bordered
        /// </summary>
        public double OutlineThickness
        {
            get
            {
                double own = m_slots.CustomShapeOutlineThickness == null ? double.NaN : (double)m_owner.GetValue(m_slots.CustomShapeOutlineThickness);
                if (!double.IsNaN(own))
                {
                    return Math.Max(0.0, own);
                }

                Thickness border = m_owner.BorderThickness;
                return Math.Max(Math.Max(border.Left, border.Right), Math.Max(border.Top, border.Bottom));
            }
        }

        private Color Accent => (Color)m_owner.GetValue(m_slots.PropagatedAccentColor);
        private bool IsGhost => (bool)m_owner.GetValue(m_slots.IsGhost);
        private bool IsSymbolColored => (bool)m_owner.GetValue(m_slots.IsSymbolColored);
        private bool IsCheckedSet => m_slots.IsToggle && ManagedButtonRules.IsCheckedSet((m_owner as ToggleButton)?.IsChecked);
        private SolidColorBrush Transparent => m_transparent ??= new SolidColorBrush(Colors.Transparent);
        private string ThemeName => g_accessibilitySettings.HighContrast ? "HighContrast" : m_owner.ActualTheme.ToString();

        // ===========[ Public Interface Methods ]===================================
        /// <summary>
        /// Takes the parts of a newly applied template and paints the state the button is in. Call from OnApplyTemplate
        /// after base.OnApplyTemplate. Any part may be null; a shape with no custom shape passes no shape.
        /// </summary>
        public void AttachTemplate (Border surface, Shape shape, ContentPresenter content)
        {
            m_surface = surface;
            m_shape = shape;
            m_content = content;
            this.UpdateOutlineThickness();
            this.RefreshFacts();
            this.Repaint();
        }

        /// <summary>Re-reads the button's three facts, and repaints if the look state moved</summary>
        public void RefreshFacts ()
        {
            if (m_owner is not ButtonBase button)
            {
                return;
            }

            if (m_looks.Refresh(m_owner.IsEnabled, button.IsPointerOver, button.IsPressed))
            {
                this.Repaint();
            }
        }

        /// <summary>Re-resolves and re-paints the current look. Call when anything a slot resolves from changes.</summary>
        public void Repaint ()
        {
            if ((m_surface == null) && (m_shape == null) && (m_content == null))
            {
                return;
            }

            eManagedButtonState state = this.State;
            ManagedSurfaceBrushes brushes = this.ResolveBrushes(state, this.IsCheckedSet);
            bool drawsShape = this.HasCustomShape && (m_shape != null);
            if (m_surface != null)
            {
                // Null rather than transparent when the shape draws instead, so the box takes no hits outside the shape
                m_surface.Background = drawsShape ? null : brushes.Background;
                m_surface.BorderBrush = drawsShape ? null : brushes.Border;
            }

            if (m_shape != null)
            {
                m_shape.Fill = drawsShape ? brushes.Background : null;
                m_shape.Stroke = drawsShape ? brushes.Border : null;
            }

            if (m_content != null)
            {
                m_content.Foreground = brushes.Foreground;

                // The state an AnimatedIcon in the content plays, which the stock Button's visual states set the same way
                AnimatedIcon.SetState(m_content, AnimatedIconStateFor(state));
            }
        }

        /// <summary>
        /// The brushes one look state draws with, ghosting included. Used by <see cref="Repaint"/>, and by a shape with more
        /// than one surface, such as the split button's halves, for each surface's own state.
        /// </summary>
        public ManagedSurfaceBrushes ResolveBrushes (eManagedButtonState state, bool isCheckedSet)
        {
            bool hasAccent = ManagedButtonRules.HasAccent(this.Accent.ToColorArgb());
            ManagedSurfaceBrushes derived = hasAccent ? m_palette.GetBrushes(state) : default;
            bool drawsSurface = ManagedButtonRules.DrawsSurface(state, isCheckedSet, this.IsGhost);
            eAJutButtonLook look = AJutButtonKeys.PickLook(this.IsSymbolColored, this.HasCustomShape);

            Brush background = drawsSurface
                ? this.ResolveSlot(look, state, isCheckedSet, eButtonSlotRole.Background, hasAccent, derived.Background, false)
                : this.Transparent;
            Brush border = drawsSurface
                ? this.ResolveSlot(look, state, isCheckedSet, eButtonSlotRole.Border, hasAccent, derived.Border, false)
                : this.Transparent;
            Brush foreground = this.ResolveSlot(look, state, isCheckedSet, eButtonSlotRole.Foreground, hasAccent, derived.Foreground, !drawsSurface);
            return new ManagedSurfaceBrushes(background, foreground, border);
        }

        /// <summary>
        /// The button's theme changed: drop the brushes looked up for the old one and repaint. The owner's ActualThemeChanged
        /// calls this, and so does <see cref="PopupTheming"/> through <see cref="IPaintsThemeFromCode"/> for a button in an
        /// open popup, where WinUI doesn't raise ActualThemeChanged.
        /// </summary>
        public void OnThemeChanged ()
        {
            m_themeBrushes.Clear();
            m_repaintOwner();
        }

        /// <summary>The accent changed: re-derive its palette and repaint</summary>
        public void OnAccentChanged ()
        {
            m_palette.Rebuild(this.Accent);
            this.Repaint();
        }

        /// <summary>The custom shape changed: it may now draw, or stop drawing, and its natural size changed</summary>
        public void OnCustomShapeChanged ()
        {
            this.Repaint();
            m_owner.InvalidateMeasure();
        }

        /// <summary>The outline thickness or the stretch changed</summary>
        public void OnCustomShapeLayoutChanged ()
        {
            this.UpdateOutlineThickness();
            m_owner.InvalidateMeasure();
        }

        /// <summary>
        /// What a button with a custom shape asks for: the shape's natural size plus its outline, and at least its content's,
        /// within what it was offered. With no shape, what the template measured. Call from MeasureOverride with base's result.
        /// </summary>
        /// <remarks>
        /// A stretched Path measures to whatever its parent offers (the unsized shape filling its whole row, AJU-190), so a
        /// button with a shape answers its own size here instead of passing that through. Width, Height and the min and max
        /// sizes still apply on top, since the framework applies them around MeasureOverride.
        /// </remarks>
        public Size MeasureCustomShape (Size availableSize, Size measured)
        {
            if (!this.HasCustomShape)
            {
                return measured;
            }

            var shape = (Geometry)m_owner.GetValue(m_slots.CustomShape);
            Rect bounds = shape.Bounds;
            PathBounds pathBounds = (bounds.IsEmpty || double.IsInfinity(bounds.Width) || double.IsInfinity(bounds.Height))
                ? PathBounds.Empty
                : new PathBounds(bounds.X, bounds.Y, bounds.Width, bounds.Height);

            // XAML's Stretch and AJut.UX's ePathStretch keep the same values
            var stretch = (ePathStretch)(int)(Stretch)m_owner.GetValue(m_slots.CustomShapeStretch);
            PathSize natural = PathFit.NaturalSize(pathBounds, stretch);
            double outline = this.OutlineThickness;
            Size content = m_content?.DesiredSize ?? default;

            double width = Math.Max(natural.Width + outline, content.Width);
            double height = Math.Max(natural.Height + outline, content.Height);
            return new Size(Math.Min(width, availableSize.Width), Math.Min(height, availableSize.Height));
        }

        private static string AnimatedIconStateFor (eManagedButtonState state)
        {
            return state switch
            {
                eManagedButtonState.PointerOver => "PointerOver",
                eManagedButtonState.Pressed => "Pressed",
                _ => "Normal",
            };
        }

        private Brush ResolveSlot (eAJutButtonLook look, eManagedButtonState state, bool isCheckedSet, eButtonSlotRole role, bool hasAccent, Brush derived, bool isGhostRestForeground)
        {
            DependencyProperty slot = m_slots.Get(state, isCheckedSet, role);
            bool isSetByHand = m_owner.ReadLocalValue(slot) != DependencyProperty.UnsetValue;
            switch (ManagedButtonRules.PickSlotSource(isSetByHand, hasAccent, m_slots.IsToggle, isCheckedSet, isGhostRestForeground))
            {
                case eSlotSource.HandSet:
                    return (Brush)m_owner.GetValue(slot);

                case eSlotSource.Accent:
                    return derived;

                case eSlotSource.OwnForeground:
                    return m_owner.Foreground is SolidColorBrush solid
                        ? ManagedButtonRules.GhostRestForeground(solid.Color.ToColorArgb(), state).ToBrush()
                        : m_owner.Foreground;
            }

            if (m_owner.GetValue(slot) is Brush styled)
            {
                return styled;
            }

            Brush themed = this.FindThemeBrush(AJutButtonKeys.For(look, m_slots.IsToggle, state, isCheckedSet, role));
            if ((themed == null) && (look != eAJutButtonLook.Standard))
            {
                themed = this.FindStockFallback(state, isCheckedSet, role);
            }

            return themed;
        }

        private Brush FindThemeBrush (string key)
        {
            string theme = this.ThemeName;
            if (m_themeBrushesTheme != theme)
            {
                m_themeBrushes.Clear();
                m_themeBrushesTheme = theme;
            }

            if (m_themeBrushes.TryGetValue(key, out Brush cached))
            {
                return cached;
            }

            Brush found = ThemeHelpers.TryFindThemedResource(m_owner, theme, key, out object resource) ? resource as Brush : null;
            m_themeBrushes[key] = found;
            return found;
        }

        // The symbol and custom shape keys are AJut's own, defined in AJut's resources, which a lookup from code reaches
        //  only once the app merges them into App.Resources (the AJut theme, or AJutCustomControlStylingDefaults.xaml unthemed); the library's
        //  Generic.xaml is out of reach of code. Without them a slot takes the stock look's key, so it still draws, and the
        //  miss is said once.
        private Brush FindStockFallback (eManagedButtonState state, bool isCheckedSet, eButtonSlotRole role)
        {
            if (!g_hasWarnedOfMissingKeys)
            {
                g_hasWarnedOfMissingKeys = true;
                Logger.LogInfo("[WARNING] AJut button theme keys were not found, so custom shape outlines and symbol colored buttons are drawn with the stock button colors. Load the AJut theme, or merge AJut.UX.WinUI3's Controls/AJutCustomControlStylingDefaults.xaml unthemed, into App.Resources.");
            }

            return this.FindThemeBrush(AJutButtonKeys.For(eAJutButtonLook.Standard, m_slots.IsToggle, state, isCheckedSet, role));
        }

        private void UpdateOutlineThickness ()
        {
            if (m_shape != null)
            {
                m_shape.StrokeThickness = this.OutlineThickness;
            }
        }

        private void LeaveHighContrastWatch ()
        {
            if (m_highContrastWindow.HasValue)
            {
                HighContrastWatch.Leave(m_highContrastWindow.Value, this);
                m_highContrastWindow = null;
            }
        }

        // ===========[ Subclasses/structs ]===================================
        /// <summary>
        /// Watches Windows' high contrast switch for every window AJut buttons are loaded in: one ThemeSettings per window,
        /// shared by every button loaded in it, made when the first one joins and let go when the last one leaves or the
        /// window is destroyed.
        /// </summary>
        /// <remarks>
        /// Why not AccessibilitySettings.HighContrastChanged: it is a UWP event, and in a desktop app subscribing to it throws
        /// COMException 0x80070490 (Element not found). The Windows App SDK's ThemeSettings spec says why: the event "relies
        /// on the CoreWindow object to handle the WM_THEMECHANGED message", and a desktop app has no CoreWindow
        /// (https://github.com/microsoft/WindowsAppSDK/blob/main/specs/themes/ThemeSettings.md). ThemeSettings is the
        /// replacement made for it, and it watches one top level window's WM_THEMECHANGED, which is why it is made from a
        /// WindowId and must be made on that window's thread. Reading AccessibilitySettings.HighContrast still works, so the
        /// theme name keeps reading it; only the change notification moved here.
        ///
        /// Lifetime, from the spec: Changed fires only while the ThemeSettings is referenced, and only until its window is
        /// destroyed. So each window's watch holds its ThemeSettings, and drops itself when its AppWindow is Destroying, which
        /// also lets go of any button that never got its Unloaded.
        ///
        /// When not to use this: a UWP app has a CoreWindow, so AccessibilitySettings.HighContrastChanged works there.
        /// </remarks>
        private static class HighContrastWatch
        {
            // Windows can sit on different UI threads, so the table is shared across them
            private static readonly object g_lock = new object();
            private static readonly Dictionary<WindowId, WindowWatch> g_byWindow = new Dictionary<WindowId, WindowWatch>();

            /// <summary>The top level window an element is loaded in, or null when it is in none (or not loaded)</summary>
            public static WindowId? WindowOf (FrameworkElement element)
            {
                // A WindowId of 0 names no window
                const ulong kNoWindow = 0;

                ContentIslandEnvironment environment = element.XamlRoot?.ContentIslandEnvironment;
                if (environment == null)
                {
                    return null;
                }

                WindowId window = environment.AppWindowId;
                return window.Value == kNoWindow ? null : window;
            }

            /// <summary>
            /// Adds the core to the window's watch, making the watch if it is the first. False if the window cannot be watched.
            /// </summary>
            public static bool TryJoin (WindowId window, AJutButtonCore core)
            {
                lock (g_lock)
                {
                    if (!g_byWindow.TryGetValue(window, out WindowWatch watch))
                    {
                        watch = WindowWatch.TryCreate(window);
                        if (watch == null)
                        {
                            return false;
                        }

                        g_byWindow.Add(window, watch);
                    }

                    watch.Cores.Add(core);
                    return true;
                }
            }

            /// <summary>Takes the core out of the window's watch, and lets the watch go once no core is left in it</summary>
            public static void Leave (WindowId window, AJutButtonCore core)
            {
                lock (g_lock)
                {
                    if (g_byWindow.TryGetValue(window, out WindowWatch watch)
                        && watch.Cores.Remove(core)
                        && (watch.Cores.Count == 0))
                    {
                        g_byWindow.Remove(window);
                        watch.Detach();
                    }
                }
            }

            private static void Drop (WindowWatch watch)
            {
                lock (g_lock)
                {
                    // Only this window's own entry, and only if it is still this watch
                    if (g_byWindow.TryGetValue(watch.Window, out WindowWatch current) && (current == watch))
                    {
                        g_byWindow.Remove(watch.Window);
                    }
                }

                watch.Detach();
            }

            private static AJutButtonCore[] SnapshotCores (WindowWatch watch)
            {
                lock (g_lock)
                {
                    var cores = new AJutButtonCore[watch.Cores.Count];
                    watch.Cores.CopyTo(cores);
                    return cores;
                }
            }

            /// <summary>One window's ThemeSettings, and the buttons loaded in that window</summary>
            private sealed class WindowWatch
            {
                private ThemeSettings m_settings;
                private AppWindow m_appWindow;

                private WindowWatch (WindowId window, ThemeSettings settings, AppWindow appWindow)
                {
                    this.Window = window;
                    m_settings = settings;
                    m_appWindow = appWindow;
                    m_settings.Changed += this.Settings_OnChanged;
                    if (m_appWindow != null)
                    {
                        m_appWindow.Destroying += this.AppWindow_OnDestroying;
                    }
                }

                /// <summary>
                /// The watch for one window, or null when Windows will not give one (logged). A button that cannot watch
                /// still paints; it only misses a high contrast switch until it loads again.
                /// </summary>
                public static WindowWatch TryCreate (WindowId window)
                {
                    try
                    {
                        return new WindowWatch(window, ThemeSettings.CreateForWindowId(window), AppWindow.GetFromWindowId(window));
                    }
                    catch (Exception exc)
                    {
                        Logger.LogError($"AJut buttons could not watch high contrast for window {window.Value}", exc);
                        return null;
                    }
                }

                /// <summary>Unhooks from the window and its ThemeSettings, and lets go of every button</summary>
                public void Detach ()
                {
                    if (m_settings != null)
                    {
                        m_settings.Changed -= this.Settings_OnChanged;
                        m_settings = null;
                    }

                    if (m_appWindow != null)
                    {
                        m_appWindow.Destroying -= this.AppWindow_OnDestroying;
                        m_appWindow = null;
                    }

                    lock (g_lock)
                    {
                        this.Cores.Clear();
                    }
                }

                private void Settings_OnChanged (ThemeSettings sender, object args)
                {
                    foreach (AJutButtonCore core in SnapshotCores(this))
                    {
                        core.OnHighContrastChanged();
                    }
                }

                private void AppWindow_OnDestroying (AppWindow sender, object args) => Drop(this);

                public WindowId Window { get; }
                public HashSet<AJutButtonCore> Cores { get; } = new HashSet<AJutButtonCore>();
            }
        }
    }
}
