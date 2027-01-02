namespace AJut.UX.Docking
{
    using System;
    using System.Collections.Generic;
    using AJut.UX.Controls;
    using AJut.UX.Theming;

    // ===========[ DockDrag ]===================================================
    /// <summary>
    /// One docking drag, from the threshold to the moment it is over. It runs GTK's own drag and drop, which works the same on X11 and
    /// Wayland, feeds the shared <see cref="DockDragSession{TZone, TWidget, TWindow}"/> what the pointer is over, and works out from
    /// what GTK says how the drag ended (<see cref="DockDragOutcome"/>). The docking manager does what follows from that.
    /// </summary>
    /// <remarks>
    /// A small picture of its title follows the pointer, rather than a window of its own as on the other stacks, which can't be done
    /// where an app may not place its windows. The docking manager takes what is dragged out of its zone as the drag starts
    /// (<see cref="Lift"/>). A whole tearoff window stays where it is, faded, since it is its surface that GTK runs the drag from.
    /// </remarks>
    internal sealed class DockDrag : IDockDragSessionHost<DockZoneView, DockDropOverlayView.InsertionWidget, Gtk.Window>
    {
        /// <summary>The type a docking drag carries, which only AJut's docking windows take</summary>
        public const string kContentType = "application/x-ajut-dock-panel";

        // GNOME's compositor takes a drop of this over the empty desktop, where it would otherwise look like the drag was refused
        private const string kDesktopDropType = "application/x-rootwindow-drop";

        // A whole tearoff fades to this where it is
        private const double kSourceOpacity = 0.65;

        // The rate the shared session counts its ticks at
        private const uint kTickMilliseconds = 16;

        private readonly DockDragSession<DockZoneView, DockDropOverlayView.InsertionWidget, Gtk.Window> m_session;
        private readonly DockDragOutcome m_outcome;
        private readonly Action<DockDrag> m_onOver;
        private readonly Gtk.Widget m_dimmed;
        private readonly IDockingManager m_manager;
        private DragHold m_hold;
        private Gtk.Widget m_picture;
        private Gtk.Window m_pointerWindow;
        private DockPoint? m_pointer;
        private double m_opacityBeforeFlash = 1.0;
        private bool m_isOver;

        // ===========[ Setup/Construction/Teardown ]===================================
        /// <param name="subject">What is dragged</param>
        /// <param name="dimmed">What to fade while it is, or null for nothing</param>
        /// <param name="onOver">Told once, on the main loop, after the drag is over. Read <see cref="Outcome"/> and the drop from it.</param>
        public DockDrag (Subject subject, Gtk.Widget dimmed, Action<DockDrag> onOver)
        {
            this.Dragged = subject;
            m_dimmed = dimmed;
            m_onOver = onOver;

            // A zone that folds away as it is dragged no longer knows its manager
            m_manager = subject.Zone.Manager;
            m_session = new DockDragSession<DockZoneView, DockDropOverlayView.InsertionWidget, Gtk.Window>(this);
            m_outcome = new DockDragOutcome(WindowPlacement.Current.CanPlaceWindows);
        }

        /// <summary>Starts it. False when GTK would not, such as when the button has already come up.</summary>
        public bool Begin (Gtk.GestureDrag gesture)
        {
            Gdk.Surface surface = this.Dragged.SourceWindow.GetSurface();
            Gdk.Device device = gesture.GetDevice();
            if ((surface == null) || (device == null))
            {
                return false;
            }

            gesture.GetOffset(out double offsetX, out double offsetY);
            Gdk.Drag drag = Gdk.Drag.Begin(surface, device, MakeContent(), Gdk.DragAction.Move, offsetX, offsetY);
            if (drag == null)
            {
                return false;
            }

            PromptSignalArgs.Connect(drag, "drop-performed", WeakRelay.For<DockDrag, Gdk.Drag, PromptSignalArgs>(this, OnDropPerformed));
            PromptSignalArgs.Connect(drag, "dnd-finished", WeakRelay.For<DockDrag, Gdk.Drag, PromptSignalArgs>(this, OnFinished));
            PromptSignalArgs.Connect(drag, "cancel", WeakRelay.For<DockDrag, Gdk.Drag, PromptSignalArgs>(this, OnCanceled));

            // After those, so that how it ended is known before it is let go
            m_hold = new DragHold(drag);

            m_picture = MakePicture(this.Dragged.Title);

            // The drag owns what holds the picture. Kept until the garbage collector finds it, this hold on it would be the last, long after
            //  the drag's own surface has gone, and GTK says it was misused when it takes the picture apart without one.
            using (Gtk.DragIcon icon = Gtk.DragIcon.GetForDrag(drag))
            {
                icon.SetChild(m_picture);
            }

            m_dimmed?.SetOpacity(kSourceOpacity);
            GLib.Functions.TimeoutAdd(GLib.Constants.PRIORITY_DEFAULT, kTickMilliseconds, this.OnTick);
            return true;
        }

        // ===========[ Events ]===================================
        private static void OnDropPerformed (DockDrag self, Gdk.Drag sender, PromptSignalArgs e) => self.m_outcome.DropPerformed();

        private static void OnFinished (DockDrag self, Gdk.Drag sender, PromptSignalArgs e)
        {
            self.m_outcome.Finished();
            self.EndIfDecided();
        }

        private static void OnCanceled (DockDrag self, Gdk.Drag sender, PromptSignalArgs e)
        {
            self.m_outcome.Canceled(e[0].GetEnum<Gdk.DragCancelReason>());
            self.EndIfDecided();
        }

        // An exception let out of a timeout ends the app
        private bool OnTick ()
        {
            if (m_isOver)
            {
                return GLib.Constants.SOURCE_REMOVE;
            }

            try
            {
                this.UpdateSession();
            }
            catch (Exception exc)
            {
                Logger.LogError("[DockDrag] Could not follow the pointer", exc);
            }

            return GLib.Constants.SOURCE_CONTINUE;
        }

        // ===========[ Properties ]===================================
        /// <summary>What is dragged</summary>
        public Subject Dragged { get; }

        /// <summary>What was dragged, once it is out of its zone, in a zone of its own that is in no window. Null until then, and for a whole tearoff.</summary>
        public DockZoneViewModel Lifted { get; private set; }

        /// <summary>Where <see cref="Lifted"/> was, for a drag that is called off</summary>
        public DockDragOrigin Origin { get; private set; }

        /// <summary>How big the zone it was in was, for a window of its own</summary>
        public DockZoneSize LiftedSize { get; private set; }

        /// <summary>How it ended</summary>
        public eDockDragOutcome Outcome => m_outcome.Outcome;

        /// <summary>For <see cref="eDockDragOutcome.Dock"/>, the zone it was dropped on</summary>
        public DockZoneViewModel DropZone { get; private set; }

        /// <summary>For <see cref="eDockDragOutcome.Dock"/>, which side of the zone, or its tabs</summary>
        public eDockInsertionDirection DropDirection { get; private set; }

        /// <summary>For <see cref="eDockDragOutcome.Dock"/>, the window it was dropped in</summary>
        public Gtk.Window DropWindow { get; private set; }

        /// <summary>Where the pointer was as it ended, in the screen's pixels, or null where that can't be known</summary>
        public DockPoint? ReleasedAt { get; private set; }

        // ===========[ Public Interface Methods ]===================================
        /// <summary>What is dragged was taken out of its zone</summary>
        public void Lift (DockZoneViewModel lifted, DockDragOrigin origin, DockZoneSize size)
        {
            this.Lifted = lifted;
            this.Origin = origin;
            this.LiftedSize = size;
        }

        /// <summary>It came over one of the docking windows, which GTK makes a new drop of each time. That is kept until the drag is over.</summary>
        public void Enter (Gdk.Drop drop) => m_hold.Keep(drop);

        /// <summary>The pointer moved to a point in one of the docking windows</summary>
        public void MoveTo (Gtk.Window window, double x, double y)
        {
            m_pointerWindow = window;
            m_pointer = new DockPoint(x, y);
            m_outcome.IsOverDockingWindow = true;
        }

        /// <summary>The pointer left a docking window. One it had already moved on from can say so late.</summary>
        public void Leave (Gtk.Window window)
        {
            if (m_pointerWindow == window)
            {
                m_pointerWindow = null;
                m_pointer = null;
                m_outcome.IsOverDockingWindow = false;
            }
        }

        /// <summary>It was let go at a point in one of the docking windows</summary>
        public void DropAt (Gtk.Window window, double x, double y)
        {
            // Twice: a drag that came straight here has not had the zone's overlay showing yet, and there is a widget to be on only once it
            //  has. For any other the second changes nothing.
            this.MoveTo(window, x, y);
            this.UpdateSession();
            this.UpdateSession();
            this.DropWindow = window;
            this.DropZone = m_session.DropTarget?.ViewModel;
            if (m_session.EngagedWidget != null)
            {
                this.DropDirection = m_session.EngagedWidget.Direction;
            }

            m_outcome.TakeDrop(isOnWidget: (this.DropZone != null) && (m_session.EngagedWidget != null));
            this.EndIfDecided();
        }

        /// <summary>Calls it off, such as when Escape was pressed. GTK can carry on with its own part until the button comes up.</summary>
        public void CallOff ()
        {
            if (!m_isOver)
            {
                m_outcome.CallOff();
                this.EndIfDecided();
            }
        }

        /// <summary>Calls it off because a new press shows that it is long over, though GTK never said so</summary>
        public void CallOffUnfinished ()
        {
            this.CallOff();
            m_hold?.LetGo();
        }

        // ===========[ IDockDragSessionHost Implementations ]===================================
        public void ShowDropTarget (DockZoneView zone, bool isTarget) => zone.ShowDropOverlay(isTarget);
        public void EngageWidget (DockDropOverlayView.InsertionWidget widget, bool isEngaged) => widget.IsEngaged = isEngaged;

        // There is no window following the pointer to see through
        public void DimDragSource (bool isDimmed)
        {
        }

        public void BeginHoverFlash (Gtk.Window window) => m_opacityBeforeFlash = window.GetChild()?.GetOpacity() ?? 1.0;
        public void SetHoverFlashOpacity (Gtk.Window window, double opacity) => window.GetChild()?.SetOpacity(m_opacityBeforeFlash * opacity);
        public void EndHoverFlash (Gtk.Window window) => window.GetChild()?.SetOpacity(m_opacityBeforeFlash);

        // A desktop can leave it where it is
        public void RaiseHoverWindow (Gtk.Window window) => window.Present();

        // ===========[ Helper Methods ]===================================
        private void UpdateSession ()
        {
            if ((m_pointerWindow == null) || !m_pointer.HasValue)
            {
                m_session.Update(null, null, null);
                return;
            }

            // What is under the pointer: the innermost zone there, and the widget of its overlay, if that is showing
            DockZoneView zone = this.FindZoneAt(m_pointerWindow, m_pointer.Value, out DockPoint inZone);
            Gtk.Window hoverWindow = m_pointerWindow.GetIsActive() ? null : m_pointerWindow;
            m_session.Update(zone, zone?.FindDropWidget(inZone), hoverWindow);
        }

        private DockZoneView FindZoneAt (Gtk.Window window, DockPoint point, out DockPoint inZone)
        {
            inZone = default;
            Gtk.Widget widget = window.Pick(point.X, point.Y, Gtk.PickFlags.Insensitive);
            while ((widget != null) && ((widget is not DockZoneView candidate) || (candidate.ViewModel.Manager != m_manager)))
            {
                widget = widget.GetParent();
            }

            if (widget is not DockZoneView zone)
            {
                return null;
            }

            using (Graphene.Point inWindow = SnapshotXT.MakePoint(point.X, point.Y))
            {
                if (window.ComputePoint(zone, inWindow, out Graphene.Point found))
                {
                    using (found)
                    {
                        inZone = new DockPoint(found.X, found.Y);
                    }
                }
            }

            return zone;
        }

        // What follows changes the dock tree, and with it the very widgets GTK is in the middle of telling about the drag, so it waits
        //  for the main loop
        private void EndIfDecided ()
        {
            if (m_isOver || (m_outcome.Outcome == eDockDragOutcome.Undecided))
            {
                return;
            }

            m_isOver = true;
            this.ReleasedAt = WindowPlacement.Current.TryGetPointer(out DockPoint pointer) ? pointer : null;
            m_session.End();
            m_dimmed?.SetOpacity(1.0);

            // After Escape GTK carries on with its drag until the button comes up, with nothing left to show for it
            m_picture.SetVisible(false);
            GLib.Functions.IdleAdd(GLib.Constants.PRIORITY_DEFAULT, _TellManager);

            bool _TellManager ()
            {
                try
                {
                    m_onOver(this);
                }
                catch (Exception exc)
                {
                    Logger.LogError("[DockDrag] Could not finish a docking drag", exc);
                }

                return GLib.Constants.SOURCE_REMOVE;
            }
        }

        // The bytes are only a token. What is dragged never leaves this process, and is kept here.
        private static Gdk.ContentProvider MakeContent ()
        {
            Gdk.ContentProvider panel = _Make(kContentType);

            // Only where there is no other way to tell. X11 has a desktop drop of its own by this name, and after one GTK never says that
            //  the drag is over.
            return WindowPlacement.Current.CanPlaceWindows ? panel : ContentProviderNative.Combine(panel, _Make(kDesktopDropType));

            Gdk.ContentProvider _Make (string contentType)
            {
                using (GLib.Bytes token = GLib.Bytes.New(new byte[] { 1 }))
                {
                    return Gdk.ContentProvider.NewForBytes(contentType, token);
                }
            }
        }

        private static Gtk.Widget MakePicture (string title)
        {
            const int kRoomAround = 8;
            const int kLongestTitle = 40;

            Gtk.Label label = Gtk.Label.New(title);
            label.SetEllipsize(Pango.EllipsizeMode.End);
            label.SetMaxWidthChars(kLongestTitle);
            label.SetMarginStart(kRoomAround);
            label.SetMarginEnd(kRoomAround);
            label.SetMarginTop(kRoomAround / 2);
            label.SetMarginBottom(kRoomAround / 2);

            ThemedView picture = ThemedView.New();
            picture.BackgroundColorKey = AJutThemeKeys.DockZone_DragGhostBackground;
            picture.BorderColorKey = AJutThemeKeys.DockZone_DragGhostBorderBrush;
            picture.BorderThickness = DockZoneView.kEdgeThickness;
            picture.Child = label;
            return picture;
        }

        // ===========[ Subclasses/structs ]===================================
        /// <summary>
        /// The app's own hold on GTK's drag and on its drops, let go once GTK is done with the drag. The surface of the picture that follows
        /// the pointer is only destroyed with the last hold on the drag, and until it is, a desktop can go on showing the picture: WSL's does,
        /// in front of the window it was dropped on. Left to the garbage collector, that is until whenever it next runs.
        /// </summary>
        /// <remarks>
        /// <para>
        /// Gdk.Drag.Begin hands over a hold of the app's own, and GTK keeps another for as long as it needs the drag. It gives that up in
        /// gdk_drag_drop_done, which X11 and Wayland both call right after they tell of dnd-finished or cancel. Gtk.DragSource lets go at the
        /// same point: see drag_end in https://gitlab.gnome.org/GNOME/gtk/-/blob/4.22.4/gtk/gtkdragsource.c
        /// </para>
        /// <para>
        /// The drops have to last as long as the drag. On Wayland GTK destroys the desktop's offer along with a drop, and Weston, which WSL's
        /// desktop is built on, takes the end of the offer it last made for the end of the whole drag. A drop let go as the pointer leaves its
        /// window would cancel the drag there, between one window and the next: see destroy_data_offer in
        /// https://gitlab.freedesktop.org/wayland/weston/-/blob/9.0/libweston/data-device.c
        /// </para>
        /// <para>
        /// Its handlers hold it, and so the drag, in place of the docking drag: one that was called off can be collected, with the dock it
        /// was in, while the button is still down. They go with GTK's drag, so nothing takes them off.
        /// </para>
        /// </remarks>
        private sealed class DragHold
        {
            private readonly List<Gdk.Drop> m_drops = new List<Gdk.Drop>();
            private Gdk.Drag m_drag;

            public DragHold (Gdk.Drag drag)
            {
                m_drag = drag;
                PromptSignalArgs.Connect(drag, "dnd-finished", this.OnEnded);
                PromptSignalArgs.Connect(drag, "cancel", this.OnEnded);
            }

            private void OnEnded (Gdk.Drag sender, PromptSignalArgs e) => this.LetGo();

            public void Keep (Gdk.Drop drop) => m_drops.Add(drop);

            /// <summary>Lets go on the main loop's next pass, since GTK can be in the middle of telling the drag's handlers something</summary>
            public void LetGo ()
            {
                Gdk.Drag drag = m_drag;
                m_drag = null;
                if (drag != null)
                {
                    GLib.Functions.IdleAdd(GLib.Constants.PRIORITY_DEFAULT, _Dispose);
                }

                bool _Dispose ()
                {
                    foreach (Gdk.Drop drop in m_drops)
                    {
                        drop.Dispose();
                    }

                    m_drops.Clear();
                    drag.Dispose();
                    return GLib.Constants.SOURCE_REMOVE;
                }
            }
        }

        /// <summary>What a docking drag moves</summary>
        /// <param name="Zone">The zone it is in, or is</param>
        /// <param name="Panel">The one panel of the zone that moves, or null for the whole zone</param>
        /// <param name="SourceWindow">The window it is dragged from</param>
        /// <param name="IsWholeTearoff">Whether it is everything in a tearoff window, so the window itself is what moves</param>
        /// <param name="PressInZone">Where in the zone the press was, or null when that has no bearing on where a new window goes</param>
        /// <param name="Title">What the picture that follows the pointer says</param>
        public sealed record Subject (
            DockZoneViewModel Zone,
            DockingContentAdapterModel Panel,
            Gtk.Window SourceWindow,
            bool IsWholeTearoff,
            DockPoint? PressInZone,
            string Title
        );
    }
}
