namespace AJut.UX.Controls
{
    using System;
    using System.Runtime.InteropServices;
    using AJut;

    // ===========[ CustomWidget ]===============================================
    // The base for every AJut widget that measures, lays out and draws itself. A widget overrides
    // the methods here the way a C control fills in GTK's virtual functions.
    //
    // Why it exists: GTK calls a widget class's measure, size_allocate, snapshot, contains and
    // get_request_mode through a table of function pointers (GtkWidgetClass), and GirCore has no
    // call for putting a C# method in it (https://github.com/gircore/gir.core/issues/182). The
    // code GirCore generates for a [Subclass] does hand over the table as the class is set up, in
    // CompositeTemplateClassInit, a hook meant for GTK's composite templates. This class uses the
    // hook to write in five functions of its own, and each looks up the C# object and calls the
    // method below. GObject copies a class's table to every class derived from it, so only this
    // class has to do it.
    //
    // Deriving: write the base class twice, [Subclass<CustomWidget>] and ": CustomWidget". GirCore's
    // generator adds the base to the class by itself, but it can't see what it generated for a
    // base in the same project. It then takes the class for one that isn't a widget, and leaves
    // out the call that takes ownership of the new object (g_object_ref_sink). The object ends up
    // one reference short and is freed while C# still holds it: "g_object_remove_toggle_ref:
    // assertion 'G_IS_OBJECT (object)' failed". With the base written out, any depth works.
    //
    // Children: add one with SetParent(this), place it in OnSizeAllocate with Allocate, and draw it
    // in OnSnapshot with SnapshotChild. They are let go when the widget goes.
    //
    // Everything is in logical pixels. GTK scales for the display.
    [GObject.Subclass<Gtk.Widget>]
    public unsafe partial class CustomWidget : Gtk.Widget
    {
        private bool m_shouldAimPointer;

        // ===========[ Setup/Construction/Teardown ]===========================
        static partial void CompositeTemplateClassInit (IntPtr cls, IntPtr clsData)
        {
            FinalizerGate.EnsureStarted();

            // The table below is GTK 4's public layout, which it can only add to at the padding. Writing to it at the wrong
            //  offset would damage memory and say nothing, so its size is checked against what GTK has. A mismatch leaves
            //  the widget blank, with the reason in the log.
            GObject.Functions.TypeQuery(Gtk.Widget.GetGType(), out GObject.TypeQuery widgetType);
            if (widgetType.ClassSize != sizeof(WidgetClass))
            {
                Logger.LogError($"[CustomWidget] GTK's widget class is {widgetType.ClassSize} bytes and AJut knows it as {sizeof(WidgetClass)}, so AJut's own widgets can't draw with this GTK");
                return;
            }

            var widgetClass = (WidgetClass*)cls;
            widgetClass->Measure = &NativeMeasure;
            widgetClass->SizeAllocate = &NativeSizeAllocate;
            widgetClass->Snapshot = &NativeSnapshot;
            widgetClass->Contains = &NativeContains;
            widgetClass->GetRequestMode = &NativeGetRequestMode;
        }

        // A widget has to let go of its children before it goes, or GTK warns that it was finalized with children left. This is
        //  done on the native pointers: when only the C# half kept the widget, that half is already gone by now.
        static partial void CompositeTemplateDispose (IntPtr instance)
        {
            IntPtr child = Gtk.Internal.Widget.GetFirstChild(instance);
            while (child != IntPtr.Zero)
            {
                Gtk.Internal.Widget.Unparent(child);
                child = Gtk.Internal.Widget.GetFirstChild(instance);
            }
        }

        // ===========[ Public Interface Methods ]==============================
        /// <summary>
        /// How much room the widget wants along <paramref name="orientation"/>. <paramref name="forSize"/> is the size it will
        /// have the other way, or -1 when that isn't settled, which is always the case unless <see cref="OnGetRequestMode"/> asks for it.
        /// </summary>
        protected virtual void OnMeasure (Gtk.Orientation orientation, int forSize, out int minimum, out int natural)
        {
            minimum = 0;
            natural = 0;
        }

        /// <summary>The widget has been given this size. Place its children here, with <see cref="Gtk.Widget.Allocate"/>.</summary>
        protected virtual void OnSizeAllocate (int width, int height, int baseline)
        {
        }

        /// <summary>Draws the widget, its children included. The snapshot is only good for this call, so never keep it.</summary>
        protected virtual void OnSnapshot (Gtk.Snapshot snapshot)
        {
        }

        /// <summary>Whether a point is on the widget, for clicks and hover: anywhere in its box unless a subclass narrows it</summary>
        protected virtual bool OnContains (double x, double y)
        {
            return (x >= 0.0) && (y >= 0.0) && (x < this.GetWidth()) && (y < this.GetHeight());
        }

        /// <summary>Whether the widget's height depends on its width (wrapped content, say) or the other way around. Neither, by default.</summary>
        protected virtual Gtk.SizeRequestMode OnGetRequestMode () => Gtk.SizeRequestMode.ConstantSize;

        // ===========[ Helper Methods ]========================================
        /// <summary>
        /// Has GTK look again at what is under a pointer that hasn't moved. Call it when something new shows, or goes, in room the widget
        /// already has.
        /// </summary>
        /// <remarks>
        /// GTK gives a click to whatever was under the pointer when it last moved. It looks again by itself, but only when the window is
        /// laid out as a whole (gtk_window_native_layout), and new content in the same room doesn't ask for that. Without this the next
        /// click goes to what was there before, or nowhere. Asking costs little, since what hasn't changed isn't placed again.
        /// </remarks>
        private protected void AimPointerAgain ()
        {
            if (this.GetRoot() is Gtk.Widget window)
            {
                m_shouldAimPointer = true;
                this.QueueAllocate();
                window.QueueAllocate();
            }
        }

        /// <summary>Puts a child in its place, from the widget's top left corner, on whole pixels so that its text stays sharp</summary>
        private protected static void PlaceChild (Gtk.Widget child, double x, double y, double width, double height)
        {
            using (Graphene.Point topLeft = SnapshotXT.MakePoint(Math.Round(x), Math.Round(y)))
            {
                child.Allocate(Math.Max(0, (int)Math.Round(width)), Math.Max(0, (int)Math.Round(height)), -1, Gsk.Transform.New().Translate(topLeft));
            }
        }

        // GTK has noted to look under the pointer again, and does so before the next frame. With no compositor there may not be one for a
        //  while, so it is asked for.
        private void FinishAimingPointer ()
        {
            if (m_shouldAimPointer)
            {
                m_shouldAimPointer = false;
                this.GetFrameClock()?.RequestPhase(Gdk.FrameClockPhase.FlushEvents);
            }
        }

        // The five functions GTK calls. An exception can't be let out of one, since it would unwind through GTK's own frames
        //  and end the process, so each logs it and answers with something harmless.
        [UnmanagedCallersOnly]
        private static void NativeMeasure (IntPtr instance, int orientation, int forSize, int* minimum, int* natural, int* minimumBaseline, int* naturalBaseline)
        {
            const int kNoBaseline = -1;

            int wantedMinimum = 0;
            int wantedNatural = 0;
            try
            {
                Find(instance)?.OnMeasure((Gtk.Orientation)orientation, forSize, out wantedMinimum, out wantedNatural);
            }
            catch (Exception exc)
            {
                ReportFailure(nameof(OnMeasure), exc);
            }

            // GTK passes null for any answer it has no use for
            if (minimum != null)
            {
                *minimum = Math.Max(0, wantedMinimum);
            }

            if (natural != null)
            {
                *natural = Math.Max(Math.Max(0, wantedMinimum), wantedNatural);
            }

            if (minimumBaseline != null)
            {
                *minimumBaseline = kNoBaseline;
            }

            if (naturalBaseline != null)
            {
                *naturalBaseline = kNoBaseline;
            }
        }

        [UnmanagedCallersOnly]
        private static void NativeSizeAllocate (IntPtr instance, int width, int height, int baseline)
        {
            try
            {
                CustomWidget widget = Find(instance);
                widget?.OnSizeAllocate(width, height, baseline);
                widget?.FinishAimingPointer();
            }
            catch (Exception exc)
            {
                ReportFailure(nameof(OnSizeAllocate), exc);
            }
        }

        [UnmanagedCallersOnly]
        private static void NativeSnapshot (IntPtr instance, IntPtr snapshotPointer)
        {
            try
            {
                CustomWidget widget = Find(instance);
                if (widget == null)
                {
                    return;
                }

                // One snapshot is passed down a whole tree of widgets, and they share one C# object for it. Whichever made it
                //  disposes it, so a frame leaves nothing behind for the garbage collector to finish.
                bool isShared = GObject.Internal.InstanceCache.TryGetObject(snapshotPointer, out _);
                var snapshot = (Gtk.Snapshot)GObject.Internal.InstanceWrapper.WrapHandle<Gtk.Snapshot>(snapshotPointer, false);
                try
                {
                    widget.OnSnapshot(snapshot);
                }
                finally
                {
                    if (!isShared)
                    {
                        snapshot.Dispose();
                    }
                }
            }
            catch (Exception exc)
            {
                ReportFailure(nameof(OnSnapshot), exc);
            }
        }

        [UnmanagedCallersOnly]
        private static int NativeContains (IntPtr instance, double x, double y)
        {
            try
            {
                return (Find(instance)?.OnContains(x, y) == true) ? 1 : 0;
            }
            catch (Exception exc)
            {
                ReportFailure(nameof(OnContains), exc);
                return 0;
            }
        }

        [UnmanagedCallersOnly]
        private static int NativeGetRequestMode (IntPtr instance)
        {
            try
            {
                return (int)(Find(instance)?.OnGetRequestMode() ?? Gtk.SizeRequestMode.ConstantSize);
            }
            catch (Exception exc)
            {
                ReportFailure(nameof(OnGetRequestMode), exc);
                return (int)Gtk.SizeRequestMode.ConstantSize;
            }
        }

        // Null while the widget is on its way out, when GTK can still ask about one whose C# half is gone
        private static CustomWidget Find (IntPtr instance)
        {
            return GObject.Internal.InstanceCache.TryGetObject(instance, out GObject.Object found) ? found as CustomWidget : null;
        }

        private static void ReportFailure (string method, Exception exc)
        {
            Logger.LogError($"[CustomWidget] {method} threw, and GTK carries on without it", exc);
        }

        // ===========[ Subclasses/structs ]====================================
        // GtkWidgetClass, field for field: https://gitlab.gnome.org/GNOME/gtk/-/blob/main/gtk/gtkwidget.h
        [StructLayout(LayoutKind.Sequential)]
        private struct WidgetClass
        {
            private const int kPaddingCount = 8;

            // GInitiallyUnownedClass, which is GObjectClass under another name
            public GObject.Internal.ObjectClassUnmanaged Parent;
            public IntPtr Show;
            public IntPtr Hide;
            public IntPtr Map;
            public IntPtr Unmap;
            public IntPtr Realize;
            public IntPtr Unrealize;
            public IntPtr Root;
            public IntPtr Unroot;
            public delegate* unmanaged<IntPtr, int, int, int, void> SizeAllocate;
            public IntPtr StateFlagsChanged;
            public IntPtr DirectionChanged;
            public delegate* unmanaged<IntPtr, int> GetRequestMode;
            public delegate* unmanaged<IntPtr, int, int, int*, int*, int*, int*, void> Measure;
            public IntPtr MnemonicActivate;
            public IntPtr GrabFocus;
            public IntPtr Focus;
            public IntPtr SetFocusChild;
            public IntPtr MoveFocus;
            public IntPtr KeynavFailed;
            public IntPtr QueryTooltip;
            public IntPtr ComputeExpand;
            public IntPtr CssChanged;
            public IntPtr SystemSettingChanged;
            public delegate* unmanaged<IntPtr, IntPtr, void> Snapshot;
            public delegate* unmanaged<IntPtr, double, double, int> Contains;
            public IntPtr Private;
            public fixed long Padding[kPaddingCount];
        }
    }
}
