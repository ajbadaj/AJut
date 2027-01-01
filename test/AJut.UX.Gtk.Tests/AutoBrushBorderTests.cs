namespace AJut.UX.Tests
{
    using System;
    using AJut.UX.Controls;
    using AJut.UX.Helpers;
    using AJut.UX.Theming;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>AutoBrushBorder's derived color reaching what is in it, the content it hosts, and the size it takes</summary>
    [TestClass]
    [OSCondition(OperatingSystems.Linux)]
    public class AutoBrushBorderTests
    {
        private static readonly ColorArgb kDark = new ColorArgb(0xFF, 0x20, 0x00, 0x00);
        private static readonly ColorArgb kLight = new ColorArgb(0xFF, 0xFF, 0xF0, 0xC0);
        private static readonly ColorArgb kOwnForeground = new ColorArgb(0x80, 0x12, 0x34, 0x56);

        private ErrorLog m_errors;
        private TestWindow m_window;
        private AutoBrushBorder m_border;

        [TestInitialize]
        public void Setup () => m_errors = new ErrorLog();

        [TestCleanup]
        public void Teardown ()
        {
            GtkTestThread.Run(() =>
            {
                m_window?.Dispose();
                ThemedColors.UnloadTheme();
                ThemedColors.ChosenIsDark = null;
            });
            m_errors.AssertIsClean();
        }

        [TestMethod]
        [DataRow(false, DisplayName = "Unthemed")]
        [DataRow(true, DisplayName = "Themed")]
        public void BackgroundColor_Changed_ContentTakesWhatReadsOnIt (bool isThemed) => GtkTestThread.Run(() =>
        {
            LoadTheme(isThemed);
            this.Show(border => border.Text = "Pill");
            Gtk.Label label = m_border.TextLabel;

            Assert.AreEqual(Derive(ThemedColors.Get("SystemAccentColor")), ReadColor(label), "The accent, until one is set");
            m_border.BackgroundColor = kDark;
            Assert.AreEqual(Derive(kDark), ReadColor(label));
            m_border.BackgroundColor = kLight;
            Assert.AreEqual(Derive(kLight), ReadColor(label));

            // Nothing to derive from, both ways of having nothing
            m_border.BackgroundColor = null;
            Assert.AreEqual(ThemedColors.Get("ButtonForeground"), ReadColor(label));
            m_border.Foreground = kOwnForeground;
            Assert.AreEqual(kOwnForeground, ReadColor(label));
            m_border.BackgroundColor = default(ColorArgb);
            Assert.AreEqual(kOwnForeground, ReadColor(label));
            m_border.Foreground = null;
            Assert.AreEqual(ThemedColors.Get("ButtonForeground"), ReadColor(label));
        });

        [TestMethod]
        public void ThemeOrDarkChanged_WhileShowing_DefaultsFollow () => GtkTestThread.Run(() =>
        {
            this.Show(border =>
            {
                border.Text = "Pill";
                border.BackgroundColor = null;
            });

            ThemedColors.ChosenIsDark = true;
            Assert.AreEqual(ThemedColors.Get("ButtonForeground"), ReadColor(m_border.TextLabel));
            ThemedColors.LoadTheme();
            Assert.AreEqual(ThemedColors.Get("ButtonForeground"), ReadColor(m_border.TextLabel));
            ThemedColors.ChosenIsDark = false;
            Assert.AreEqual(ThemedColors.Get("ButtonForeground"), ReadColor(m_border.TextLabel));
        });

        [TestMethod]
        public void ThemeChanged_WhileOutOfTheWindow_IsPickedUpOnTheWayBack () => GtkTestThread.Run(() =>
        {
            this.Show(border =>
            {
                border.Text = "Pill";
                border.BackgroundColor = null;
            });
            m_window.Remove(m_border);
            ThemedColors.ChosenIsDark = true;
            ThemedColors.LoadTheme();
            m_window.Add(m_border);

            Assert.AreEqual(ThemedColors.Get("ButtonForeground"), ReadColor(m_border.TextLabel));
        });

        [TestMethod]
        [DataRow(false, DisplayName = "Unthemed")]
        [DataRow(true, DisplayName = "Themed")]
        public void Content_AddedToLaterAndNested_EachIsReadableOnWhatItIsOn (bool isThemed) => GtkTestThread.Run(() =>
        {
            LoadTheme(isThemed);
            Gtk.Box box = Gtk.Box.New(Gtk.Orientation.Horizontal, 0);
            AutoBrushBorder inner = AutoBrushBorder.New();
            inner.BackgroundColor = kLight;
            inner.Text = "Inner";
            box.Append(inner);
            this.Show(border =>
            {
                border.BackgroundColor = kDark;
                border.Content = box;
            });

            Gtk.Label late = Gtk.Label.New("Late");
            Gtk.Image icon = Gtk.Image.NewFromIconName("object-select-symbolic");
            box.Append(late);
            box.Append(icon);

            Assert.AreEqual(Derive(kDark), ReadColor(late));
            Assert.AreEqual(Derive(kDark), ReadColor(icon));
            Assert.AreEqual(Derive(kLight), ReadColor(inner.TextLabel));
            m_border.SetSensitive(false);
            Assert.AreEqual(Derive(kDark), ReadColor(late), "Disabled, GTK's gray would be lost on it");
            Assert.AreEqual(Derive(kLight), ReadColor(inner.TextLabel));
        });

        [TestMethod]
        public void ManyColors_InTurnAndTogether_EachHasItsOwn () => GtkTestThread.Run(() =>
        {
            AutoBrushBorder other = AutoBrushBorder.New();
            other.Text = "Other";
            other.BackgroundColor = null;
            other.Foreground = kOwnForeground;
            this.Show(border =>
            {
                border.Text = "Pill";
                border.BackgroundColor = null;
            });
            m_window.Add(other);

            for (byte step = 0; step < 20; ++step)
            {
                var color = new ColorArgb(0xFF, step, 0x40, 0x80);
                m_border.Foreground = color;
                Assert.AreEqual(color, ReadColor(m_border.TextLabel));
                Assert.AreEqual(kOwnForeground, ReadColor(other.TextLabel));
            }

            other.Foreground = m_border.Foreground;
            m_border.Foreground = kOwnForeground;
            Assert.AreEqual(kOwnForeground, ReadColor(m_border.TextLabel));
            Assert.AreEqual(new ColorArgb(0xFF, 19, 0x40, 0x80), ReadColor(other.TextLabel));
        });

        [TestMethod]
        public void TextAndContent_EachReplacesTheOther () => GtkTestThread.Run(() =>
        {
            AutoBrushBorder border = AutoBrushBorder.New();
            Assert.IsNull(border.Text);
            Assert.IsNull(border.Content);

            border.Text = "One";
            Gtk.Label first = border.TextLabel;
            border.Text = "Two";
            Assert.AreSame(first, border.TextLabel);
            Assert.AreSame(first, border.Content);
            Assert.AreEqual("Two", border.Text);

            Gtk.Label own = Gtk.Label.New("Own");
            border.Content = own;
            Assert.IsNull(first.GetParent());
            Assert.IsNull(border.Text, "A label that is not the border's own");
            Assert.IsNull(border.TextLabel);

            border.Text = "Three";
            Assert.IsNull(own.GetParent());
            Assert.AreEqual("Three", border.Text);

            border.Content.Unparent();
            Assert.IsNull(border.Content, "Taken out by someone else");
            Assert.IsNull(border.Text);
        });

        [TestMethod]
        [DataRow(false, DisplayName = "Unthemed")]
        [DataRow(true, DisplayName = "Themed")]
        public void ButtonInIt_GetsThePaddingAndItsClicks (bool isThemed)
        {
            int clicks = 0;
            AJutButton button = GtkTestThread.Run(() =>
            {
                LoadTheme(isThemed);
                AJutButton button = AJutButton.New();
                button.Title = "In a pill";
                button.Clicked += (sender, e) => ++clicks;
                this.Show(border =>
                {
                    border.BackgroundColor = kDark;
                    border.Content = button;
                });
                return button;
            });

            HiddenPointer.Click(button);
            GtkTestThread.WaitUntil(() => clicks == 1, "the button in the border clicked");
            GtkTestThread.Run(() =>
            {
                m_border.Padding = new AJutButton.ButtonPadding(10, 1, 20, 2);
                m_border.BorderThickness = 3.0;
            });
            GtkTestThread.WaitUntil(
                () => (m_border.GetWidth() == button.GetWidth() + 36) && (m_border.GetHeight() == button.GetHeight() + 9),
                "the border grew by its padding and thickness"
            );
        }

        [TestMethod]
        public void AutoBrushBorder_RecoloredThenTakenOutOfTheWindow_IsLetGo ()
        {
            CollectionCheck.IsLetGo(_Make, border => GtkTestThread.Run(() =>
            {
                border.BackgroundColor = kLight;
                border.BackgroundColor = null;
                border.Foreground = kOwnForeground;
                ThemedColors.LoadTheme();
            }));

            AutoBrushBorder _Make ()
            {
                AutoBrushBorder border = AutoBrushBorder.New();
                border.Text = "Pill";
                return border;
            }
        }

        // ===========[ Helper Methods ]===================================
        private static void LoadTheme (bool isThemed)
        {
            if (isThemed)
            {
                ThemedColors.LoadTheme();
            }
        }

        private void Show (Action<AutoBrushBorder> style)
        {
            m_border = AutoBrushBorder.New();
            style(m_border);
            m_window = new TestWindow(m_border);
        }

        private static ColorArgb Derive (ColorArgb background)
        {
            Assert.IsTrue(AutoBrushBorderRules.TryDerive(new[] { background }, out SurfaceStateColors derived));
            return derived.Foreground;
        }

        // The color GTK draws a widget's text or symbolic icon in
        private static ColorArgb ReadColor (Gtk.Widget widget)
        {
            widget.GetColor(out Gdk.RGBA color);
            using (color)
            {
                return color.ToColorArgb();
            }
        }
    }
}
