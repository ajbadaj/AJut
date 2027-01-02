namespace AJut.UX.Controls
{
    using System;
    using AJut.UX.Helpers;
    using AJut.UX.Theming;

    // ===========[ ColorEditIngressControl ]====================================
    // A color swatch that opens the color picker when clicked, the GTK counterpart of the WinUI3
    // control of the same name. EditColor is AJut.UX's ColorArgb, as on every non-XAML stack, so it is
    // also the editor a PropertyGrid uses for the "ColorArgb" editor key.
    //
    // The picker is GTK's own color dialog, which belongs to the swatch's window. The window goes on
    // working while it is open, and a click elsewhere in the window leaves it open. Clicking the swatch
    // again closes it and opens a new one in front. A swatch taken out of its window, or made read-only,
    // closes the dialog with nothing chosen.
    //
    // The dialog gives its color once, when it is accepted, so EditColor changes and UserEditComplete is
    // raised then, one right after the other. The other stacks' pickers also show each color on the way
    // there, and GTK's has no way to say what it is at.
    //
    // The border shows the AJut highlight while the swatch has the dialog open. Under the pointer, and
    // while the dialog is open, the swatch takes the edit overlay the other stacks' take: a dim and a
    // dog-ear in its corner. A color that can be seen through lies on a checkerboard.
    [GObject.Subclass<ManagedButton>]
    public partial class ColorEditIngressControl : ManagedButton, IUserEditNotifier
    {
        private const int kDefaultSize = 24;

        private static readonly ColorArgb kDefaultColor = new ColorArgb(byte.MaxValue, byte.MaxValue, byte.MaxValue, byte.MaxValue);

        private ColorArgb m_editColor = kDefaultColor;
        private bool m_isReadOnly;
        private Gio.Cancellable m_openDialog;

        // ===========[ Setup/Construction/Teardown ]===========================
        /// <summary>Makes a swatch, white to begin with</summary>
        public static ColorEditIngressControl New () => NewWithProperties(Array.Empty<GObject.ConstructArgument>());

        partial void Initialize ()
        {
            this.SetAccessibleHasPopup();
            this.SayColor();
            this.OnUnrealize += this.OnOwnUnrealize;
        }

        // ===========[ Events ]================================================
        /// <summary>Raised whenever <see cref="EditColor"/> changes, by a pick or from code</summary>
        public event EventHandler<EventArgs> EditColorChanged;

        /// <summary>Raised once per edit, when the dialog is accepted, if the color changed. Old and new values are ColorArgb.</summary>
        public event EventHandler<UserEditAppliedEventArgs> UserEditComplete;

        private void OnOwnUnrealize (Gtk.Widget sender, EventArgs e) => this.CloseDialog();

        // ===========[ Properties ]============================================
        /// <summary>The color being edited</summary>
        public ColorArgb EditColor
        {
            get => m_editColor;
            set
            {
                if (m_editColor == value)
                {
                    return;
                }

                m_editColor = value;
                this.SayColor();
                this.QueueDraw();
                this.EditColorChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        /// <summary>Shows the color without letting it be opened for editing</summary>
        public bool IsReadOnly
        {
            get => m_isReadOnly;
            set
            {
                m_isReadOnly = value;
                this.SetFocusable(!value);
                if (value)
                {
                    this.CloseDialog();
                }

                this.QueueDraw();
            }
        }

        /// <summary>True while this swatch has the color dialog open</summary>
        public bool ShowEditDisplay => m_openDialog != null;

        // ===========[ Public Interface Methods ]==============================
        protected override void OnMeasure (Gtk.Orientation orientation, int forSize, out int minimum, out int natural)
        {
            minimum = kDefaultSize;
            natural = kDefaultSize;
        }

        protected override void OnSnapshot (Gtk.Snapshot snapshot)
        {
            const double kCornerRadius = 3.0;
            const double kBorderThickness = 1.0;
            const double kWellInset = 2.0;

            int width = this.GetWidth();
            int height = this.GetHeight();
            string borderKey = this.ShowEditDisplay
                ? AJutThemeKeys.ColorEditIngressControl_HighlightBorderBrush
                : AJutThemeKeys.ColorEditIngressControl_NormalBorderBrush;
            snapshot.AppendRoundedSurface(width, height, kCornerRadius, default, ThemedColors.Get(borderKey), kBorderThickness);

            using (Graphene.Rect well = SnapshotXT.MakeRect(kWellInset, kWellInset, Math.Max(0.0, width - (2.0 * kWellInset)), Math.Max(0.0, height - (2.0 * kWellInset))))
            {
                if (m_editColor.A != byte.MaxValue)
                {
                    DrawCheckerboard(snapshot, well);
                }

                AppendColor(snapshot, m_editColor, well);
                bool isPointedAt = this.CurrentState is eManagedButtonState.PointerOver or eManagedButtonState.Pressed;
                if (this.ShowEditDisplay || (isPointedAt && !m_isReadOnly))
                {
                    DrawEditOverlay(snapshot, well);
                }
            }

            if (this.HasVisibleFocus())
            {
                snapshot.AppendFocusVisual(width, height);
            }
        }

        // ===========[ Helper Methods ]========================================
        /// <summary>A click opens the dialog before <see cref="ManagedButton.Clicked"/> is raised</summary>
        protected override void OnClick ()
        {
            if (!m_isReadOnly)
            {
                this.OpenDialog();
            }

            base.OnClick();
        }

        private void OpenDialog ()
        {
            if (!(this.GetRoot() is Gtk.Window window))
            {
                return;
            }

            // The dialog isn't modal, since a desktop can put the window in front of it, and a window that waited for a dialog nobody can
            //  see would look like it hung. WSL is one that can. Windows isn't told that the dialog belongs to the window, so a click on the
            //  window brings the window in front. WSL's compositor then makes the window's dialog the active one, and has Windows put it back
            //  in front (activate and rdp_rail_sync_window_zorder, in microsoft/weston-mirror). That can look like the dialog closing and
            //  opening again. It is the same dialog, and nothing here has closed it.
            //
            // One that is open already may still be out of sight, and there is no way to ask every desktop to raise it, so a new one takes
            //  its place.
            this.CloseDialog();

            // Each dialog has its own cancellable, which is also how an answer is told from one that comes after its dialog was given up on
            Gio.Cancellable session = Gio.Cancellable.New();
            m_openDialog = session;
            this.QueueDraw();
            Gtk.ColorDialog dialog = Gtk.ColorDialog.New();
            dialog.SetModal(false);
            dialog.ChooseColor(window, m_editColor, session, _OnClosed);

            void _OnClosed (ColorArgb? chosen)
            {
                if (m_openDialog != session)
                {
                    return;
                }

                m_openDialog = null;
                this.QueueDraw();
                ColorArgb before = m_editColor;
                if ((chosen != null) && (chosen.Value != before))
                {
                    this.EditColor = chosen.Value;
                    this.UserEditComplete?.Invoke(this, new UserEditAppliedEventArgs(before, chosen.Value));
                }
            }
        }

        private void CloseDialog ()
        {
            Gio.Cancellable session = m_openDialog;
            if (session != null)
            {
                m_openDialog = null;
                session.Cancel();
            }
        }

        private void SayColor ()
        {
            this.SetAccessibleName($"Color {AJutColorHelper.GetSmallestHexString(m_editColor.A, m_editColor.R, m_editColor.G, m_editColor.B)}");
        }

        private static void AppendColor (Gtk.Snapshot snapshot, ColorArgb color, Graphene.Rect box)
        {
            using (Gdk.RGBA rgba = color.ToRgba())
            {
                snapshot.AppendColor(rgba, box);
            }
        }

        private static void DrawCheckerboard (Gtk.Snapshot snapshot, Graphene.Rect box)
        {
            const double kSquare = 4.0;
            const double kPattern = 2.0 * kSquare;
            var light = new ColorArgb(0xFF, 0xFF, 0xFF, 0xFF);
            var dark = new ColorArgb(0xFF, 0xC0, 0xC0, 0xC0);

            // Two squares of each, repeated over the box
            using (Graphene.Rect pattern = SnapshotXT.MakeRect(0.0, 0.0, kPattern, kPattern))
            using (Graphene.Rect topLeft = SnapshotXT.MakeRect(0.0, 0.0, kSquare, kSquare))
            using (Graphene.Rect bottomRight = SnapshotXT.MakeRect(kSquare, kSquare, kSquare, kSquare))
            {
                snapshot.PushRepeat(box, pattern);
                AppendColor(snapshot, light, pattern);
                AppendColor(snapshot, dark, topLeft);
                AppendColor(snapshot, dark, bottomRight);
                snapshot.Pop();
            }
        }

        // The edit overlay over the swatch, in WinUI3's literal colors: a dim over the whole swatch and a dog-ear in its bottom right
        //  corner, edged along its foot with a light line
        private static void DrawEditOverlay (Gtk.Snapshot snapshot, Graphene.Rect box)
        {
            const double kDogEarMax = 24.0;
            const double kFootLineHeight = 1.0;
            var dim = new ColorArgb(0x60, 0x00, 0x00, 0x00);
            var dogEarFill = new ColorArgb(0x33, 0x50, 0x50, 0x50);
            var dogEarEdge = new ColorArgb(0x3F, 0xFF, 0xFF, 0xFF);

            AppendColor(snapshot, dim, box);

            float dogEar = (float)Math.Min(kDogEarMax, Math.Min(box.GetWidth(), box.GetHeight()));
            float right = box.GetX() + box.GetWidth();
            float bottom = box.GetY() + box.GetHeight();
            using (Gsk.PathBuilder builder = Gsk.PathBuilder.New())
            {
                builder.MoveTo(right - dogEar, bottom);
                builder.LineTo(right, bottom);
                builder.LineTo(right, bottom - dogEar);
                builder.Close();
                using (Gsk.Path corner = builder.ToPath())
                {
                    snapshot.AppendSurface(corner, Gsk.FillRule.Winding, dogEarFill, default, 0.0);
                }
            }

            using (Graphene.Rect foot = SnapshotXT.MakeRect(right - dogEar, bottom - kFootLineHeight, dogEar, kFootLineHeight))
            {
                AppendColor(snapshot, dogEarEdge, foot);
            }
        }
    }
}
