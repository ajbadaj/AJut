namespace AJutShowRoomGtk.UI.ContentFlows
{
    using System;
    using System.Diagnostics.CodeAnalysis;
    using System.Linq;
    using AJut.TypeManagement;
    using AJut.UX.Controls;
    using AJut.UX.Docking;
    using AJut.UX.PropertyInteraction;

    /// <summary>
    /// The docking framework demo. The DockingManager is rooted to the showroom window, with registered panel types and layout save and
    /// load. Drag a panel by its header or its tab: onto one of the arrows it docks there, anywhere else it opens in a window of its
    /// own, and Escape puts it back where it was.
    /// </summary>
    public sealed class DockingFrameworkPage : ShowroomPage
    {
        private const int kDockAreaHeight = 460;
        private static readonly eTearoffWindowTitleStyle[] kTitleStyles = Enum.GetValues<eTearoffWindowTitleStyle>();

        private readonly Gtk.Box m_dockArea = Gtk.Box.New(Gtk.Orientation.Vertical, 0);
        private readonly Gtk.DropDown m_titleStyle = Gtk.DropDown.NewFromStrings(kTitleStyles.Select(s => s.ToString()).ToArray());
        private readonly DockPanelToolbarView m_toolbar = DockPanelToolbarView.New();
        private readonly PopupMenuButton m_fileMenu = PopupMenuButton.New();
        private DockingManager m_docking;
        private DockZoneView m_rootZone;

        // ===========[ Setup/Construction/Teardown ]===========================
        public DockingFrameworkPage ()
            : base("Docking Framework", "Panels in tabs and splits. Drag one by its header or its tab: let it go on one of the arrows to dock it there, or anywhere else to open it in a window of its own. Escape during a drag puts it back where it was. A tear-off docks back by its panel's header. Its title bar only moves the window. The toolbar at the right adds another panel, and shows or hides the single instance one.")
        {
            // 1. The strip across the top: the File menu, and the panel toolbar at the right
            m_fileMenu.ButtonContent = "File";
            m_fileMenu.IsGhost = true;
            m_fileMenu.MenuItems.Add(new PopupMenuItem("Save Layout", new ActionCommand(this.SaveLayout)));
            m_fileMenu.MenuItems.Add(new PopupMenuItem("Reload Layout", new ActionCommand(this.ReloadLayout)));
            m_fileMenu.MenuItems.Add(new PopupMenuItem("Reset Layout", new ActionCommand(this.ResetLayout)));
            m_fileMenu.MenuItems.Add(PopupMenuItem.CreateSeparator());
            m_fileMenu.MenuItems.Add(new PopupMenuItem("Set All Values (test)", new ActionCommand(this.SetAllValues)));
            Gtk.Box commands = Gtk.Box.New(Gtk.Orientation.Horizontal, 8);
            commands.Append(m_fileMenu);
            m_toolbar.SetHexpand(true);
            m_toolbar.SetHalign(Gtk.Align.End);
            commands.Append(m_toolbar);
            this.AddDemo(commands, Gtk.Align.Fill);

            // 2. An option of the manager's
            m_titleStyle.SetSelected((uint)Array.IndexOf(kTitleStyles, eTearoffWindowTitleStyle.Summary));
            m_titleStyle.OnNotify += this.OnTitleStyleChanged;
            this.AddLabeledDemo("Tear-off title", m_titleStyle);

            // 3. The dock
            m_dockArea.SetSizeRequest(-1, kDockAreaHeight);
            this.AddDemo(m_dockArea, Gtk.Align.Fill);
            m_dockArea.OnRealize += this.OnDockAreaRealized;

            // A layout names each panel, and each panel's state, by its [TypeId], and a load finds the type by looking that id up in the
            //  TypeIdRegistrar, which only knows the ids it is given. A save reads the attribute itself, so without these a layout saves
            //  fine and then loads with no panels in it.
            RegisterTypeIdOf<ShowRoomPanel>();
            RegisterTypeIdOf<SingleInstanceShowRoomPanel>();
            RegisterTypeIdOf<HiddenInfraShowRoomPanel>();
            RegisterTypeIdOf<ShowRoomPanelState>();

            this.AddCode(
@"// A layout load finds each panel type, and its state type, by its [TypeId]
TypeIdRegistrar.RegisterTypeId<MyPanel>(TypeIdRegistrar.GetTypeIdFor<MyPanel>());

var docking = new DockingManager(mainWindow, ""MyDock"");
docking.RegisterDisplayFactory<MyPanel>(MyPanel.New);
docking.RegisterDisplayFactory<MyOnlyPanel>(new DockPanelRegistrationRules { SingleInstanceOnly = true }, MyOnlyPanel.New);

DockZoneView rootZone = docking.CreateRootDockZone();
dockArea.Append(rootZone);

// A button to add each kind of panel, or to show and hide the only one there can be
toolbar.DockingManager = docking;

docking.DockNewPanel<MyPanel>(rootZone.ViewModel);

docking.SaveDockLayoutToPersistentStorage();
docking.ReloadDockLayoutFromPersistentStorage();

// When the app is done with it
toolbar.DockingManager = null;
docking.Dispose();"
            );
        }

        protected override void OnTeardown ()
        {
            m_fileMenu.MenuItems.Clear();
            m_titleStyle.OnNotify -= this.OnTitleStyleChanged;
            m_dockArea.OnRealize -= this.OnDockAreaRealized;
            this.ReleaseDocking();
        }

        // ===========[ Events ]================================================
        // The manager is rooted to a window, so it is built once the page is in one
        private void OnDockAreaRealized (Gtk.Widget sender, EventArgs e)
        {
            if (m_docking == null)
            {
                this.BuildDocking();
            }
        }

        private void OnTitleStyleChanged (GObject.Object sender, GObject.Object.NotifySignalArgs e)
        {
            if (m_docking != null && e.Pspec.GetName() == "selected")
            {
                m_docking.TearoffWindowTitleStyle = this.ReadTitleStyle();
            }
        }

        // ===========[ Helper Methods ]========================================
        private static void RegisterTypeIdOf<T> () => TypeIdRegistrar.RegisterTypeId<T>(TypeIdRegistrar.GetTypeIdFor<T>());

        private eTearoffWindowTitleStyle ReadTitleStyle () => kTitleStyles[m_titleStyle.GetSelected()];

        private void SaveLayout () => m_docking?.SaveDockLayoutToPersistentStorage();

        [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "Every panel type a layout here can name is registered with RegisterDisplayFactory in BuildDocking, which is what the warning asks for.")]
        private void ReloadLayout () => m_docking?.ReloadDockLayoutFromPersistentStorage();

        // Back to the panels the page starts with. The saved layout is left as it is.
        private void ResetLayout ()
        {
            this.ReleaseDocking();
            this.BuildDocking();
        }

        private void SetAllValues ()
        {
            double value = Random.Shared.NextDouble();
            foreach (ShowRoomPanel panel in (m_docking?.EnumerateDisplays() ?? Array.Empty<IDockableDisplayElement>()).OfType<ShowRoomPanel>())
            {
                panel.Value = value;
            }
        }

        private void BuildDocking ()
        {
            if (m_dockArea.GetRoot() is not Gtk.Window window)
            {
                return;
            }

            m_docking = new DockingManager(window, "ShowRoomDock") { TearoffWindowTitleStyle = this.ReadTitleStyle() };
            m_docking.RegisterDisplayFactory<ShowRoomPanel>(ShowRoomPanel.New);
            m_docking.RegisterDisplayFactory<SingleInstanceShowRoomPanel>(
                new DockPanelRegistrationRules
                {
                    SingleInstanceOnly = true,
                    GuaranteedOnStart = true,
                    SpawnWidth = 200,
                    SpawnHeight = 500,
                },
                SingleInstanceShowRoomPanel.New
            );
            m_docking.RegisterDisplayFactory<HiddenInfraShowRoomPanel>(
                new DockPanelRegistrationRules
                {
                    SingleInstanceOnly = true,
                    IsHiddenFromToolbar = true,
                    IsHiddenFromMenu = true,
                },
                HiddenInfraShowRoomPanel.New
            );
            m_docking.UISyncVM.RegisterPanelDisplayOverride<SingleInstanceShowRoomPanel>("Single Inst");

            m_rootZone = m_docking.CreateRootDockZone();
            m_dockArea.Append(m_rootZone);
            m_toolbar.DockingManager = m_docking;
            m_docking.DockNewPanel<ShowRoomPanel>(m_rootZone.ViewModel).Label = "Panel A";
            m_docking.DockNewPanel<ShowRoomPanel>(m_rootZone.ViewModel).Label = "Panel B";

            // Always in the layout, never in the toolbar or menu
            m_docking.DockNewPanel<HiddenInfraShowRoomPanel>(m_rootZone.ViewModel);
        }

        private void ReleaseDocking ()
        {
            m_toolbar.DockingManager = null;
            m_docking?.Dispose();
            m_docking = null;
            if (m_rootZone != null)
            {
                m_dockArea.Remove(m_rootZone);
                m_rootZone = null;
            }
        }
    }
}
