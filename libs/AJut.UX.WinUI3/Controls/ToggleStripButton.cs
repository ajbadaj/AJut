namespace AJut.UX.Controls
{
    using AJut.UX.Theming;
    using Microsoft.UI.Xaml;
    using Microsoft.UI.Xaml.Automation;
    using Microsoft.UI.Xaml.Automation.Peers;
    using Microsoft.UI.Xaml.Automation.Provider;
    using Microsoft.UI.Xaml.Controls;
    using Microsoft.UI.Xaml.Input;
    using Microsoft.UI.Xaml.Media;
    using DPUtils = AJut.UX.DPUtils<ToggleStripButton>;

    // ===========[ ToggleStripButton ]===========================================
    // A single selectable button within a ToggleStrip. Manages CommonStates VSM
    // transitions via IsSelected DP and pointer event overrides. All background
    // visuals are XAML-driven through ThemeResource keys; the one property set in
    // code is the content's text color over the highlight fills, which has to be
    // cleared again at rest (UpdateContentForeground).
    //
    // BorderThickness and CornerRadius are set by ToggleStrip code (index-aware,
    // structural assignments) before template application. They are pushed to
    // PART_Root manually in OnApplyTemplate because WinUI3 TemplateBinding does
    // not backfill pre-template local values.
    //
    // Template parts:
    //   PART_Root    - the root Border; carries BorderThickness/CornerRadius and
    //                  owns the CommonStates VSM background transitions.
    //   PART_Content - the content; takes the theme's highlight text over the
    //                  solid hover and pressed fills (set in code, see below).
    //
    // Template visual states (group: CommonStates):
    //   Normal             - unselected, resting
    //   PointerOver        - unselected, hovered
    //   Pressed            - unselected, pressed
    //   Checked            - selected, resting
    //   CheckedPointerOver - selected + hovered
    //   CheckedPressed     - selected + pressed

    [TemplatePart(Name = nameof(PART_Root), Type = typeof(Border))]
    [TemplatePart(Name = nameof(PART_Content), Type = typeof(ContentPresenter))]
    [TemplateVisualState(Name = "Normal",             GroupName = "CommonStates")]
    [TemplateVisualState(Name = "PointerOver",        GroupName = "CommonStates")]
    [TemplateVisualState(Name = "Pressed",            GroupName = "CommonStates")]
    [TemplateVisualState(Name = "Checked",            GroupName = "CommonStates")]
    [TemplateVisualState(Name = "CheckedPointerOver", GroupName = "CommonStates")]
    [TemplateVisualState(Name = "CheckedPressed",     GroupName = "CommonStates")]
    [TemplateVisualState(Name = "CheckedDisabled",    GroupName = "CommonStates")]
    public sealed class ToggleStripButton : ContentControl
    {
        // ===========[ Fields ]================================================
        private bool m_isPointerOver;
        private bool m_isPointerPressed;

        // ===========[ Construction ]==========================================
        public ToggleStripButton ()
        {
            this.DefaultStyleKey = typeof(ToggleStripButton);

            // BorderThickness and CornerRadius are index-aware structural values set by ToggleStrip
            // both before template application and again at runtime (as buttons move between the strip
            // and the overflow popup). TemplateBinding cannot backfill the pre-template values and the
            // VSM does not touch these, so push them to PART_Root whenever they change.
            this.RegisterPropertyChangedCallback(BorderThicknessProperty, this.OnStructuralStyleChanged);
            this.RegisterPropertyChangedCallback(CornerRadiusProperty, this.OnStructuralStyleChanged);

            // A disabled button gets no pointer events, so a pointer that was over it or pressing it when its strip was
            // disabled would otherwise leave it showing the highlight fill and text until the strip came back
            this.RegisterPropertyChangedCallback(IsEnabledProperty, this.OnIsEnabledChanged);
        }

        protected override void OnApplyTemplate ()
        {
            base.OnApplyTemplate();

            this.PART_Root = this.GetTemplateChild(nameof(PART_Root)) as Border;
            this.PART_Content = this.GetTemplateChild(nameof(PART_Content)) as ContentPresenter;
            this.PushStructuralStyleToRoot();
            this.UpdateVisualState(false);
        }

        // ===========[ Dependency Properties ]=================================
        public static readonly DependencyProperty IsSelectedProperty = DPUtils.Register(_ => _.IsSelected, (d, e) => d.OnIsSelectedChanged(e.OldValue, e.NewValue));
        public bool IsSelected
        {
            get => (bool)this.GetValue(IsSelectedProperty);
            set => this.SetValue(IsSelectedProperty, value);
        }

        // ===========[ Properties ]============================================
        /// <summary>The strip item this button shows; a tap asks it to change its selection, under the strip's rules.</summary>
        internal ToggleStripItem Item { get; set; }

        private Border PART_Root { get; set; }
        private ContentPresenter PART_Content { get; set; }

        // ===========[ Pointer event overrides ]===============================
        protected override void OnPointerEntered (PointerRoutedEventArgs e)
        {
            base.OnPointerEntered(e);
            m_isPointerOver = true;
            this.UpdateVisualState(true);
        }

        protected override void OnPointerExited (PointerRoutedEventArgs e)
        {
            base.OnPointerExited(e);
            m_isPointerOver = false;
            m_isPointerPressed = false;
            this.UpdateVisualState(true);
        }

        protected override void OnPointerPressed (PointerRoutedEventArgs e)
        {
            base.OnPointerPressed(e);
            m_isPointerPressed = true;
            this.UpdateVisualState(true);
        }

        protected override void OnPointerReleased (PointerRoutedEventArgs e)
        {
            base.OnPointerReleased(e);
            m_isPointerPressed = false;
            this.UpdateVisualState(true);
        }

        protected override void OnTapped (TappedRoutedEventArgs e)
        {
            base.OnTapped(e);
            this.ToggleSelection();
            e.Handled = true;
        }

        // Each choice is a Tab stop, and Space or Enter does what a tap does. A held key's repeats are ignored, so holding it
        // toggles once, as a held click does.
        protected override void OnKeyDown (KeyRoutedEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.Handled || e.KeyStatus.WasKeyDown)
            {
                return;
            }

            if ((e.Key == Windows.System.VirtualKey.Space) || (e.Key == Windows.System.VirtualKey.Enter))
            {
                this.ToggleSelection();
                e.Handled = true;
            }
        }

        // Each choice shows to UI Automation as a list item with SelectionItemPattern, so a screen reader or a script can
        // read whether it is selected and select it. Without a peer of its own, a choice showed only as its text.
        protected override AutomationPeer OnCreateAutomationPeer () => new ToggleStripButtonAutomationPeer(this);

        // ===========[ Private helpers ]=======================================
        // What a tap, Space or Enter does: the item changes its selection, and the button follows it through its binding, so
        // a change the item refuses leaves the button as it was. A button with no item flips itself.
        internal void ToggleSelection ()
        {
            if (this.Item != null)
            {
                this.Item.IsSelected = !this.Item.IsSelected;
            }
            else
            {
                this.IsSelected = !this.IsSelected;
            }
        }

        private void OnIsSelectedChanged (bool wasSelected, bool isSelected)
        {
            this.UpdateVisualState(true);

            // Only a peer something has asked for exists, and only that something is listening
            if (FrameworkElementAutomationPeer.FromElement(this) is AutomationPeer peer)
            {
                peer.RaisePropertyChangedEvent(SelectionItemPatternIdentifiers.IsSelectedProperty, wasSelected, isSelected);
                if (isSelected)
                {
                    peer.RaiseAutomationEvent(AutomationEvents.SelectionItemPatternOnElementSelected);
                }
            }
        }

        private void OnStructuralStyleChanged (DependencyObject sender, DependencyProperty dp) => this.PushStructuralStyleToRoot();

        private void OnIsEnabledChanged (DependencyObject sender, DependencyProperty dp)
        {
            if (!this.IsEnabled)
            {
                m_isPointerOver = false;
                m_isPointerPressed = false;
            }

            this.UpdateVisualState(false);
        }

        private void PushStructuralStyleToRoot ()
        {
            if (this.PART_Root != null)
            {
                this.PART_Root.BorderThickness = this.BorderThickness;
                this.PART_Root.CornerRadius = this.CornerRadius;
            }
        }

        private void UpdateVisualState (bool useTransitions)
        {
            string state;
            if (this.IsSelected)
            {
                // A disabled strip keeps its selection showing, muted, so it does not read as live
                state = !this.IsEnabled ? "CheckedDisabled" : (m_isPointerPressed ? "CheckedPressed" : (m_isPointerOver ? "CheckedPointerOver" : "Checked"));
            }
            else
            {
                state = m_isPointerPressed ? "Pressed" : m_isPointerOver ? "PointerOver" : "Normal";
            }

            VisualStateManager.GoToState(this, state, useTransitions);
            this.UpdateContentForeground(m_isPointerPressed || m_isPointerOver);
        }

        // Over the themed hover and pressed fills, which are the primary highlight's solid colors, the text takes the
        // theme's HighlightForeground, the light text that reads on them. This is done here rather than by the visual
        // states because at rest the text has to go back to inheriting the strip's Foreground, and a state setter can only
        // put a value in place, never take one away. With no AJut theme loaded the key isn't defined and the fills are
        // faint, so the text keeps inheriting.
        private void UpdateContentForeground (bool isOnHighlightFill)
        {
            if (this.PART_Content == null)
            {
                return;
            }

            if (isOnHighlightFill
                && this.TryFindThemedResource(AJutThemeKeys.ToggleStripButton_HighlightForeground, out object found)
                && (found is Brush highlightForeground))
            {
                this.PART_Content.Foreground = highlightForeground;
            }
            else
            {
                this.PART_Content.ClearValue(ContentPresenter.ForegroundProperty);
            }
        }

        // ===========[ Subclasses/structs ]====================================
        /// <summary>
        /// A ToggleStripButton to UI Automation: a list item with SelectionItemPattern, inside its strip. Selecting through
        /// it goes through the strip item the way a tap does, under the strip's rules, and counts as the user's change.
        /// </summary>
        public sealed class ToggleStripButtonAutomationPeer : FrameworkElementAutomationPeer, ISelectionItemProvider
        {
            public ToggleStripButtonAutomationPeer (ToggleStripButton owner)
                : base(owner)
            {
            }

            private ToggleStripButton Button => (ToggleStripButton)this.Owner;

            // ===========[ ISelectionItemProvider Implementations ]============
            public bool IsSelected => this.Button.Item?.IsSelected ?? this.Button.IsSelected;

            public IRawElementProviderSimple SelectionContainer
            {
                get
                {
                    AutomationPeer stripPeer = this.Button.Item?.Host is UIElement strip ? FrameworkElementAutomationPeer.CreatePeerForElement(strip) : null;
                    return stripPeer != null ? this.ProviderFromPeer(stripPeer) : null;
                }
            }

            public void AddToSelection () => this.SetSelected(true);

            public void RemoveFromSelection () => this.SetSelected(false);

            // UI Automation's Select deselects everything else, which a single-select strip does by itself. A multi-select
            // strip deselects the other items one at a time after selecting this one, so the last selected item is never
            // refused on the way. A None or All choice's pick is already the whole selection (All's is every item, lit
            // beside it), so nothing is deselected after one.
            public void Select ()
            {
                ToggleStripItem item = this.Button.Item;
                this.SetSelected(true);
                if ((item?.Host is ToggleStrip strip) && strip.AllowMultiSelect && (item.Choice == eToggleStripChoice.Item))
                {
                    foreach (ToggleStripItem other in strip.Items)
                    {
                        if ((other != item) && (other.Choice == eToggleStripChoice.Item) && other.IsSelected)
                        {
                            other.IsSelected = false;
                        }
                    }
                }
            }

            // ===========[ AutomationPeer Overrides ]==========================
            protected override object GetPatternCore (PatternInterface patternInterface)
            {
                return patternInterface == PatternInterface.SelectionItem ? this : base.GetPatternCore(patternInterface);
            }

            protected override AutomationControlType GetAutomationControlTypeCore () => AutomationControlType.ListItem;

            protected override string GetClassNameCore () => nameof(ToggleStripButton);

            // An item template can make content with no text of its own, so the item's name stands in for it
            protected override string GetNameCore ()
            {
                string name = base.GetNameCore();
                return string.IsNullOrEmpty(name) ? (this.Button.Item?.Name ?? string.Empty) : name;
            }

            // ===========[ Helper Methods ]====================================
            private void SetSelected (bool isSelected)
            {
                if (this.Button.Item != null)
                {
                    this.Button.Item.IsSelected = isSelected;
                }
                else
                {
                    this.Button.IsSelected = isSelected;
                }
            }
        }
    }
}
