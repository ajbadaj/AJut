namespace AJut.UX.Controls
{
    using System;
    using System.Diagnostics;
    using AJut.UX.Helpers;
    using AJut.UX.Theming;

    // ===========[ PageStackDot ]===============================================
    // One dot in a PageStack's strip: filled in the dot color, or the current dot color for the shown page. An edge dot (more pages
    // past the range) is smaller and faded, and grows to full size under the pointer, still faded. A change of kind or of the
    // pointer eases its size and fade over a short, even step, moved along by the stack's own animation. A new dot takes its first
    // look at once. It is not a Tab stop, and finds its stack by its parents, so it never keeps one.
    [GObject.Subclass<ManagedButton>]
    internal partial class PageStackDot : ManagedButton
    {
        private ePageStackDotKind m_kind;
        private bool m_hasLook;
        private bool m_isEasing;
        private long m_easeStartTimestamp;
        private Look m_look;
        private Look m_fromLook;
        private Look m_toLook;

        // ===========[ Setup/Construction/Teardown ]===========================
        public static PageStackDot New () => NewWithProperties(Array.Empty<GObject.ConstructArgument>());

        partial void Initialize ()
        {
            this.SetFocusable(false);
        }

        // ===========[ Properties ]============================================
        /// <summary>The page clicking this dot goes to</summary>
        public int PageIndex { get; set; }

        // The dots are in a viewport of the stack's
        private PageStack Owner => this.GetParent()?.GetParent() as PageStack;

        // ===========[ Public Interface Methods ]==============================
        /// <summary>Sets what the dot stands for, easing to its look for that unless it is new</summary>
        public void SetKind (ePageStackDotKind kind)
        {
            m_kind = kind;
            this.UpdateLook();
            this.QueueDraw();
        }

        /// <summary>Moves an ease along for the time gone by: true while it is still easing</summary>
        public bool StepLook ()
        {
            if (!m_isEasing)
            {
                return false;
            }

            double progress = Math.Min(1.0, Stopwatch.GetElapsedTime(m_easeStartTimestamp).TotalSeconds / MobileLook.PageStack.DotEaseSeconds);
            m_look = new Look(
                m_fromLook.Scale + ((m_toLook.Scale - m_fromLook.Scale) * progress),
                m_fromLook.Fade + ((m_toLook.Fade - m_fromLook.Fade) * progress)
            );
            m_isEasing = progress < 1.0;
            this.QueueDraw();
            return m_isEasing;
        }

        /// <summary>Ends an ease at the look it was going to</summary>
        public void LandLook ()
        {
            m_isEasing = false;
            m_look = m_toLook;
            this.QueueDraw();
        }

        protected override void OnSnapshot (Gtk.Snapshot snapshot)
        {
            PageStack owner = this.Owner;
            if (owner == null)
            {
                return;
            }

            double size = owner.DotSize * m_look.Scale;
            double opacity = this.CurrentState switch
            {
                eManagedButtonState.PointerOver or eManagedButtonState.Pressed => MobileLook.PageStack.DotPressedOpacity,
                eManagedButtonState.Disabled => MobileLook.PageStack.DotDisabledOpacity,
                _ => MobileLook.PageStack.DotOpacity,
            };

            using (Graphene.Point corner = SnapshotXT.MakePoint((this.GetWidth() - size) / 2.0, (this.GetHeight() - size) / 2.0))
            {
                snapshot.Save();
                snapshot.Translate(corner);
                snapshot.PushOpacity(opacity * m_look.Fade);
                ColorArgb fill = ThemedColors.Get(m_kind == ePageStackDotKind.Current ? owner.CurrentDotColorKey : owner.DotColorKey);
                snapshot.AppendRoundedSurface(size, size, size / 2.0, fill, default, 0.0);
                snapshot.Pop();
                snapshot.Restore();
            }
        }

        // ===========[ Helper Methods ]========================================
        protected override void OnClick ()
        {
            this.Owner?.GoTo(this.PageIndex);
            base.OnClick();
        }

        private protected override void OnLooksChanged ()
        {
            this.UpdateLook();
            base.OnLooksChanged();
        }

        // Aims the dot at its kind's look, with the pointer taken into account for an edge dot
        private void UpdateLook ()
        {
            bool isEdge = (m_kind == ePageStackDotKind.BackEdge) || (m_kind == ePageStackDotKind.ForwardEdge);
            bool isPointerOver = (this.CurrentState == eManagedButtonState.PointerOver) || (this.CurrentState == eManagedButtonState.Pressed);
            var look = new Look(
                (isEdge && !isPointerOver) ? MobileLook.PageStack.EdgeDotScale : 1.0,
                isEdge ? MobileLook.PageStack.EdgeDotFade : 1.0
            );
            if (m_hasLook && (look == m_toLook))
            {
                return;
            }

            bool isNew = !m_hasLook;
            m_hasLook = true;
            m_toLook = look;
            m_fromLook = m_look;
            m_easeStartTimestamp = Stopwatch.GetTimestamp();
            m_isEasing = true;
            if (isNew || (this.Owner?.StartAnimating() != true))
            {
                this.LandLook();
            }
        }

        // ===========[ Subclasses/structs ]====================================
        /// <param name="Scale">The dot's size, next to a full size dot</param>
        /// <param name="Fade">How opaque it is, on top of its state's opacity</param>
        private readonly record struct Look (double Scale, double Fade);
    }
}
