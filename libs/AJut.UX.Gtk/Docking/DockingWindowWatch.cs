namespace AJut.UX.Docking
{
    using System;
    using AJut.UX.Controls;

    // ===========[ DockingWindowWatch ]=========================================
    /// <summary>
    /// What the docking manager puts on each window with zones in it: a drop target for docking drags, the Escape key, and a look at
    /// every press. It holds the manager weakly, so a window the app keeps never keeps a manager it is done with.
    /// </summary>
    internal sealed class DockingWindowWatch : IDisposable
    {
        private readonly DockingManager m_manager;
        private readonly Gtk.Window m_window;
        private readonly Gtk.DropTargetAsync m_dropTarget;
        private readonly Gtk.EventControllerKey m_keys = Gtk.EventControllerKey.New();
        private readonly Gtk.GestureClick m_presses = Gtk.GestureClick.New();

        // ===========[ Setup/Construction/Teardown ]===================================
        public DockingWindowWatch (DockingManager manager, Gtk.Window window)
        {
            m_manager = manager;
            m_window = window;

            m_dropTarget = Gtk.DropTargetAsync.New(Gdk.ContentFormats.New(new[] { DockDrag.kContentType }), Gdk.DragAction.Move);

            // Each of these carries the drop, and a drop holds its drag, which has to go as soon as it is over. The drag itself says when.
            PromptSignalArgs.Connect(m_dropTarget, "accept", WeakRelay.For<DockingWindowWatch, Gtk.DropTargetAsync, PromptSignalArgs, bool>(this, OnAccept));
            PromptSignalArgs.Connect(m_dropTarget, "drag-enter", WeakRelay.For<DockingWindowWatch, Gtk.DropTargetAsync, PromptSignalArgs, Gdk.DragAction>(this, OnDragEnter));
            PromptSignalArgs.Connect(m_dropTarget, "drag-motion", WeakRelay.For<DockingWindowWatch, Gtk.DropTargetAsync, PromptSignalArgs, Gdk.DragAction>(this, OnDragMotion));
            PromptSignalArgs.Connect(m_dropTarget, "drag-leave", WeakRelay.For<DockingWindowWatch, Gtk.DropTargetAsync, PromptSignalArgs>(this, OnDragLeave));
            PromptSignalArgs.Connect(m_dropTarget, "drop", WeakRelay.For<DockingWindowWatch, Gtk.DropTargetAsync, PromptSignalArgs, bool>(this, OnDrop));
            window.AddController(m_dropTarget);

            // Capture, to hear both ahead of whatever in the window would take them
            m_keys.SetPropagationPhase(Gtk.PropagationPhase.Capture);
            m_keys.OnKeyPressed += WeakRelay.For<DockingWindowWatch, Gtk.EventControllerKey, Gtk.EventControllerKey.KeyPressedSignalArgs, bool>(this, OnKeyPressed);
            window.AddController(m_keys);

            m_presses.SetPropagationPhase(Gtk.PropagationPhase.Capture);
            m_presses.OnPressed += WeakRelay.For<DockingWindowWatch, Gtk.GestureClick, Gtk.GestureClick.PressedSignalArgs>(this, OnPressed);
            window.AddController(m_presses);
        }

        public void Dispose ()
        {
            m_window.RemoveController(m_dropTarget);
            m_window.RemoveController(m_keys);
            m_window.RemoveController(m_presses);
        }

        // ===========[ Events ]===================================
        private static bool OnAccept (DockingWindowWatch self, Gtk.DropTargetAsync sender, PromptSignalArgs e)
        {
            // Another manager's drag, and one that has been called off, are not for this one
            return self.m_manager.LiveDrag != null;
        }

        // Where a drag enters comes as 0, 0 wherever it really is, so nothing is made of it until it moves
        private static Gdk.DragAction OnDragEnter (DockingWindowWatch self, Gtk.DropTargetAsync sender, PromptSignalArgs e)
        {
            self.m_manager.LiveDrag?.Enter((Gdk.Drop)e[0].GetObject());
            return self.AnswerDrag();
        }

        private static Gdk.DragAction OnDragMotion (DockingWindowWatch self, Gtk.DropTargetAsync sender, PromptSignalArgs e)
        {
            self.m_manager.LiveDrag?.MoveTo(self.m_window, e[1].GetDouble(), e[2].GetDouble());
            return self.AnswerDrag();
        }

        private static void OnDragLeave (DockingWindowWatch self, Gtk.DropTargetAsync sender, PromptSignalArgs e) => self.m_manager.LiveDrag?.Leave(self.m_window);

        private static bool OnDrop (DockingWindowWatch self, Gtk.DropTargetAsync sender, PromptSignalArgs e)
        {
            // The one it came over the window with, which its drag keeps, so it is not for this to let go
            var drop = (Gdk.Drop)e[0].GetObject();
            DockDrag drag = self.m_manager.LiveDrag;
            if (drag == null)
            {
                // Called off since it came over the window, with Escape or by the app. On X11 it is dropped here all the same once the button
                //  comes up, and it is never over for GTK until it is told that nothing was done with it.
                drop.Finish(Gdk.DragAction.None);
                return true;
            }

            drag.DropAt(self.m_window, e[1].GetDouble(), e[2].GetDouble());
            drop.Finish(Gdk.DragAction.Move);
            return true;
        }

        private static bool OnKeyPressed (DockingWindowWatch self, Gtk.EventControllerKey sender, Gtk.EventControllerKey.KeyPressedSignalArgs e)
        {
            if ((e.Keyval != Gdk.Constants.KEY_Escape) || (self.m_manager.LiveDrag == null))
            {
                return false;
            }

            self.m_manager.LiveDrag.CallOff();
            return true;
        }

        // The pointer belongs to a drag for as long as it lasts, so a press here means one ended and GTK never said so. That has been
        //  seen of the desktop Windows shows Linux apps on.
        private static void OnPressed (DockingWindowWatch self, Gtk.GestureClick sender, Gtk.GestureClick.PressedSignalArgs e) => self.m_manager.LiveDrag?.CallOffUnfinished();

        // ===========[ Helper Methods ]===================================
        // The whole window takes it, on a zone's widgets or not, so where it was let go is always heard about
        private Gdk.DragAction AnswerDrag () => (m_manager.LiveDrag != null) ? Gdk.DragAction.Move : Gdk.DragAction.None;
    }
}
