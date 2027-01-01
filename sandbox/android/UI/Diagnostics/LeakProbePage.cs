namespace AJutShowRoomAndroid
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Runtime.CompilerServices;
    using System.Threading.Tasks;
    using AJut.UX.CodeBinding;
    using AJut.UX.Controls;
    using Android.Content;
    using Android.Views;
    using Android.Widget;

    /// <summary>
    /// How many of a control stay alive once they leave the page and are dropped without Dispose, as the AppKit showroom's
    /// Leak Probe checks for one. Each probe shows ten of a control on this page one after another, lets each lay out and
    /// draw, takes it out and drops it. Then it collects with pauses between passes, so Android has let go of the views and
    /// any deferred work (a frame callback, a posted message) has run before the last pass looks. Each pass collects on both
    /// sides of the bridge: a managed collect, then a Java one, then a managed one again, since a view's managed peer only
    /// goes once its Java view is unreachable. A new probe is one line in <see cref="kProbes"/>.
    /// </summary>
    /// <remarks>
    /// One control alone can't tell a leak from Android holding on for a while: the input method can keep the last text field
    /// it served until another one takes the focus. So the probe counts three times: once the controls are out, again a while
    /// later, and again once another text field has the focus. A leak keeps about as many as were made through all three. What
    /// only needed time is gone by the second, and what the input method kept is one control at most, gone by the third.
    /// </remarks>
    public sealed class LeakProbePage : ShowroomPage
    {
        private const int kMade = 10;
        private const int kPasses = 4;
        private const int kPauseMilliseconds = 150;
        private const int kShownMilliseconds = 300;

        private static readonly Probe[] kProbes =
        {
            new Probe("Probe a PageStack, with dots", "PageStack", MakePageStack, BeforeTakingOut: StartPageStackTransition),
            new Probe("Probe a DateTimeEditIngressControl, date and time", "DateTimeEditIngressControl", MakeDateTime),
            new Probe("Probe a DateTimeEditIngressControl, with the focus", "DateTimeEditIngressControl, with the focus", MakeDateTime, OnceShown: FocusDateTime),
            new Probe("Probe a NumericEditor, with the focus", "NumericEditor, with the focus", MakeNumericEditor, OnceShown: FocusNumericEditor),
        };

        private FrameLayout? m_probeArea;
        private TextView? m_result;
        private bool m_isProbing;

        // ===========[ Properties ]===================================
        public override string Title => "Leak Probe";

        public override int LayoutId => Resource.Layout.page_leak_probe;

        // ===========[ Public Interface Methods ]===================================
        public override void Bind (View root, MainActivity host, BindingSet binder)
        {
            m_probeArea = root.FindViewById<FrameLayout>(Resource.Id.leak_probe_area)!;
            m_result = root.FindViewById<TextView>(Resource.Id.leak_probe_result)!;
            var buttons = root.FindViewById<LinearLayout>(Resource.Id.leak_probe_buttons)!;
            foreach (Probe probe in kProbes)
            {
                var button = new Button(host) { Text = probe.Title };
                buttons.AddView(button);
                binder.OnClick(button, () => _ = this.ProbeAsync(probe));
            }
        }

        public override void Unbind ()
        {
            m_probeArea = null;
            m_result = null;
        }

        // ===========[ Helper Methods ]===================================
        private async Task ProbeAsync (Probe probe)
        {
            if (m_isProbing || (m_probeArea == null) || (m_result == null))
            {
                return;
            }

            m_isProbing = true;
            FrameLayout area = m_probeArea;
            TextView result = m_result;

            // 1. Each on the page long enough to lay out, draw and settle, then taken out, with whatever it does as it goes
            //    already going
            var made = new List<WeakReference>();
            for (int index = 0; index < kMade; ++index)
            {
                result.Text = $"{probe.Name}: showing {index + 1} of {kMade}";
                made.Add(Show(probe, area));
                await Task.Delay(kPauseMilliseconds);
                OnceShown(probe, made[index]);
                await Task.Delay(kShownMilliseconds);
                TakeOut(probe, made[index], area);
            }

            // 2. Collected with pauses, so the frame callbacks and messages they left have run, and counted
            result.Text = $"{probe.Name}: collecting";
            await CollectAsync();
            int afterTakenOut = CountAlive(made);

            // 3. The same again, for what only needed time
            await CollectAsync();
            int afterAWhile = CountAlive(made);

            // 4. And with another text field in the focus, for what the input method kept
            AddFocusedTextField(area);
            await CollectAsync();
            int afterFocusMoved = CountAlive(made);
            area.RemoveAllViews();

            result.Text = $"{probe.Name}: {kMade} made\n"
                + $"Still alive once taken out: {afterTakenOut}\n"
                + $"Still alive a while later: {afterAWhile}\n"
                + $"Still alive once another text field had the focus: {afterFocusMoved}";
            m_isProbing = false;
        }

        private static async Task CollectAsync ()
        {
            for (int pass = 0; pass < kPasses; ++pass)
            {
                await Task.Delay(kPauseMilliseconds);
                GC.Collect();
                GC.WaitForPendingFinalizers();
                Java.Lang.Runtime.GetRuntime()?.Gc();
                GC.Collect();
            }
        }

        private static int CountAlive (List<WeakReference> made) => made.Count(shown => shown.IsAlive);

        // Each of these is kept out of line, so no reference to a control is left behind in the caller while it collects
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static WeakReference Show (Probe probe, FrameLayout area)
        {
            View probed = probe.Make(area.Context!);
            area.AddView(probed, new FrameLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.MatchParent));
            return new WeakReference(probed);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void OnceShown (Probe probe, WeakReference shown)
        {
            if (shown.Target is View probed)
            {
                probe.OnceShown?.Invoke(probed);
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void TakeOut (Probe probe, WeakReference shown, FrameLayout area)
        {
            if (shown.Target is View probed)
            {
                probe.BeforeTakingOut?.Invoke(probed);
            }

            area.RemoveAllViews();
        }

        private static void AddFocusedTextField (FrameLayout area)
        {
            var field = new EditText(area.Context!) { Text = "Another text field" };
            area.AddView(field, new FrameLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));
            field.RequestFocus();
        }

        private static View MakePageStack (Context context)
        {
            const int kPageCount = 12;
            const int kShownPage = 6;

            var stack = new PageStack(context) { ShowDots = true, DotReach = 2, ShowPageCount = true };
            for (int index = 0; index < kPageCount; ++index)
            {
                stack.Children.Add(new Button(context) { Text = $"Page {index + 1}" });
            }

            stack.SelectedIndex = kShownPage;
            return stack;
        }

        private static View MakeDateTime (Context context)
        {
            return new DateTimeEditIngressControl(context) { IncludeTime = true, EditDateTime = DateTime.Now };
        }

        private static View MakeNumericEditor (Context context) => new NumericEditor(context) { Value = 1 };

        // Taken out mid transition, so the frame callback it was stepping on has to be let go of too
        private static void StartPageStackTransition (View probed)
        {
            if (probed is PageStack stack)
            {
                stack.SelectedIndex = stack.SelectedIndex + 1;
            }
        }

        private static void FocusDateTime (View probed) => (probed as DateTimeEditIngressControl)?.TextField.RequestFocus();

        private static void FocusNumericEditor (View probed) => (probed as NumericEditor)?.Field.RequestFocus();

        // ===========[ Subclasses/structs ]===================================
        /// <summary>
        /// One probe: its button's title, the name it reports under, how to make the control, and anything to do to it once it
        /// is on the page and just before it is taken out
        /// </summary>
        private sealed record Probe (string Title, string Name, Func<Context, View> Make, Action<View>? OnceShown = null, Action<View>? BeforeTakingOut = null);
    }
}
