namespace AJut.UX.Controls
{
    using System.ComponentModel;
    using AJut.UX.Docking;
    using Microsoft.UI.Xaml;
    using Microsoft.UI.Xaml.Controls;

    // ===========[ DockPanelTitle ]==============================================
    /// <summary>
    /// A docked panel's title, in its zone's header or on its tab: its TitleContent through its TitleTemplate, or as text when
    /// it has none, with its TooltipContent and TooltipTemplate as the tooltip. Follows the panel as any of them change.
    /// </summary>
    /// <remarks>
    /// The panel's adapter outlives the title, since a zone rebuilds its header and tabs with every change to it, so the title
    /// only follows the adapter while it is in use: DockZone calls <see cref="Release"/> as it rebuilds, and a title that
    /// leaves the window with its zone lets go as it unloads.
    /// </remarks>
    internal sealed partial class DockPanelTitle : ContentPresenter
    {
        private readonly DockingContentAdapterModel m_adapter;
        private readonly string m_untitledText;
        private readonly FrameworkElement m_tooltipOwner;
        private readonly TextBlock m_text = new TextBlock { VerticalAlignment = VerticalAlignment.Center };
        private bool m_isReleased;

        // ===========[ Setup/Construction/Teardown ]==========================
        /// <param name="adapter">The panel to title</param>
        /// <param name="untitledText">What to show while the panel has no title</param>
        /// <param name="tooltipOwner">What shows the tooltip when the pointer is over it, or null for the title itself</param>
        public DockPanelTitle (DockingContentAdapterModel adapter, string untitledText, FrameworkElement tooltipOwner = null)
        {
            m_adapter = adapter;
            m_untitledText = untitledText;
            m_tooltipOwner = tooltipOwner ?? this;
            this.VerticalAlignment = VerticalAlignment.Center;

            this.Loaded += this.OnLoaded;
            this.Unloaded += this.OnUnloaded;
            this.Follow();
        }

        /// <summary>Stops following the panel for good</summary>
        public void Release ()
        {
            m_isReleased = true;
            this.Loaded -= this.OnLoaded;
            this.Unloaded -= this.OnUnloaded;
            m_adapter.PropertyChanged -= this.OnAdapterPropertyChanged;
            this.Content = null;
        }

        // ===========[ Helper Methods ]=======================================
        private void Follow ()
        {
            m_adapter.PropertyChanged -= this.OnAdapterPropertyChanged;
            m_adapter.PropertyChanged += this.OnAdapterPropertyChanged;
            this.ShowTitle();
            this.ShowTooltip();
        }

        private void ShowTitle ()
        {
            // Text goes in a TextBlock rather than straight into the presenter, so it takes an app's TextBlock style. The
            //  content is cleared first so the new template is never given the old content.
            var template = m_adapter.TitleTemplate as DataTemplate;
            this.Content = null;
            this.ContentTemplate = template;
            if (template != null)
            {
                this.Content = m_adapter.TitleContent;
            }
            else
            {
                m_text.Text = m_adapter.TitleContent?.ToString() ?? m_untitledText;
                this.Content = m_text;
            }
        }

        private void ShowTooltip ()
        {
            var template = m_adapter.TooltipTemplate as DataTemplate;
            ToolTip tooltip = m_adapter.TooltipContent != null
                ? new ToolTip { Content = m_adapter.TooltipContent, ContentTemplate = template }
                : null;
            ToolTipService.SetToolTip(m_tooltipOwner, tooltip);
        }

        private void OnLoaded (object sender, RoutedEventArgs e)
        {
            if (!m_isReleased)
            {
                this.Follow();
            }
        }

        // WinUI can raise Unloaded after the Loaded of a move within the window, so this asks where the title is now
        private void OnUnloaded (object sender, RoutedEventArgs e)
        {
            if (!this.IsLoaded)
            {
                m_adapter.PropertyChanged -= this.OnAdapterPropertyChanged;
            }
        }

        private void OnAdapterPropertyChanged (object sender, PropertyChangedEventArgs e)
        {
            switch (e.PropertyName)
            {
                case nameof(DockingContentAdapterModel.TitleContent):
                case nameof(DockingContentAdapterModel.TitleTemplate):
                    this.ShowTitle();
                    break;

                case nameof(DockingContentAdapterModel.TooltipContent):
                case nameof(DockingContentAdapterModel.TooltipTemplate):
                    this.ShowTooltip();
                    break;
            }
        }
    }
}
