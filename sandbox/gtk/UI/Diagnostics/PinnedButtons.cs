namespace AJutShowRoomGtk.UI.Diagnostics
{
    using System;
    using AJut.UX.Controls;

    /// <summary>An AJutButton that always looks to be in one state, whatever the pointer does. Every AJut button draws from CurrentState.</summary>
    [GObject.Subclass<AJutButton>]
    internal partial class PinnedButton : AJutButton
    {
        private eManagedButtonState m_state;

        public static PinnedButton New (eManagedButtonState state)
        {
            PinnedButton button = NewWithProperties(Array.Empty<GObject.ConstructArgument>());
            button.m_state = state;
            return button;
        }

        public override eManagedButtonState CurrentState => m_state;
    }

    /// <summary>A docking toolbar's add button that always looks to be in one state</summary>
    [GObject.Subclass<DockPanelAddButton>]
    internal partial class PinnedDockPanelAddButton : DockPanelAddButton
    {
        private eManagedButtonState m_state;

        public static PinnedDockPanelAddButton New (eManagedButtonState state)
        {
            PinnedDockPanelAddButton button = NewWithProperties(Array.Empty<GObject.ConstructArgument>());
            button.m_state = state;
            return button;
        }

        public override eManagedButtonState CurrentState => m_state;
    }

    /// <summary>A docking toolbar's show and hide toggle that always looks to be in one state</summary>
    [GObject.Subclass<DockPanelShowHideToggleButton>]
    internal partial class PinnedDockPanelToggleButton : DockPanelShowHideToggleButton
    {
        private eManagedButtonState m_state;

        public static PinnedDockPanelToggleButton New (eManagedButtonState state)
        {
            PinnedDockPanelToggleButton button = NewWithProperties(Array.Empty<GObject.ConstructArgument>());
            button.m_state = state;
            return button;
        }

        public override eManagedButtonState CurrentState => m_state;
    }

    /// <summary>An AJutToggleButton that always looks to be in one state</summary>
    [GObject.Subclass<AJutToggleButton>]
    internal partial class PinnedToggleButton : AJutToggleButton
    {
        private eManagedButtonState m_state;

        public static PinnedToggleButton New (eManagedButtonState state)
        {
            PinnedToggleButton button = NewWithProperties(Array.Empty<GObject.ConstructArgument>());
            button.m_state = state;
            return button;
        }

        public override eManagedButtonState CurrentState => m_state;
    }
}
