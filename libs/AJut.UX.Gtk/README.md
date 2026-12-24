# AJut.UX.Gtk
C# / GTK 4 (Linux) / dotnet 10 utility library, created by AJ Badarni

## Greetings
I hope you enjoy using ajut.ux. AJut is short for AJ Utilities, (pronounced like the dipping sauce Au Jus). This is the Linux sibling of AJut.UX.WinUI3, AJut.UX.Wpf, and AJut.UX.AppKit: GTK 4 widgets over the same models AJut.UX already holds, so a control behaves the same on every stack and only the view is rewritten per toolkit. GTK is reached through the [GirCore](https://gircore.github.io/) bindings.

## What is in here
- **App setup:** `ApplicationUtilities.RunOnetimeSetup` for the app data folder, logging and unhandled exceptions, on the same config every AJut stack takes.
- **Theming:** the AJut palette on GTK. Every control looks sane with no theme loaded (the colors of GTK's own built in theme), and adopts the AJut light or dark palette when one is. GTK's own widgets take it too. `AppThemeManager` picks light, dark, or whatever the desktop has.
- **Binding:** `BindingSet` on GTK widgets: text, labels, check boxes, switches, sliders, drop-downs, visibility, enabled state, and commands.
- **ThemedWindow:** a window with AJut's title bar, with room in it for content of your own.
- **ThemedView:** a panel with a background and border from the palette, or in a color or gradient of your own, to put behind GTK's own boxes and labels.
- **Controls:** GTK widgets for the AJut controls, each sitting on the toolkit-independent logic in AJut.UX.

## What an app needs
GTK 4.20 or later, which is the `libgtk-4-1` package on Ubuntu and Debian. It is tested with GTK 4.22.

## Starting an app
```cs
Gtk.Application app = Gtk.Application.New("com.example.Thing", Gio.ApplicationFlags.DefaultFlags);
app.OnActivate += this.OnActivate;
return app.RunWithSynchronizationContext(null);

private void OnActivate (Gio.Application sender, EventArgs e)
{
    ApplicationUtilities.RunOnetimeSetup(new ApplicationSetupConfig("Thing"));
    ThemedColors.LoadTheme();
    m_themeManager = new AppThemeManager();

    ThemedWindow window = ThemedWindow.New();
    window.Title = "Thing";
    window.WindowContents = Gtk.Label.New("Hello");
    ((Gtk.Application)sender).AddWindow(window);
    window.Present();
}
```

## Making it look like your app
Set a palette key to a color of your own, light and dark, and every AJut control and GTK widget that uses the key follows. The highlight comes in shades, each a key of its own:

```cs
ThemedColors.SetThemedColor("AJut_Color_PrimaryHighlight", light, dark);
ThemedColors.SetThemedColor("AJut_Color_PrimaryHighlightBright", lightBright, darkBright);
// and the same with Dark, Desat, and Tint after it. ThemedColors.RemoveThemedColor goes back to AJut's.
```

Some things only a stylesheet can set, such as the color of a label's text. Add rules of your own in GTK's CSS, with any palette key as a color. They follow every theme change, and win over AJut's:

```cs
AppStylesheet.Add("label.warning { color: var(--ajut-AJut_Brush_PrimaryHighlight); }");
label.AddCssClass("warning");
```

They stay until you dispose what `Add` returns. A mistake in them never throws: GTK skips what it can't read, and it goes to the log and to the stylesheet's `Errors`.

Without the AJut theme there is no palette. `ThemedColors.SetUnthemedDefault` says what a key is then, and is how you add a key of your own.

## Handling a widget's signals
GTK keeps whatever handles its signals, so a page or a control that puts a plain handler on a widget inside it is never collected. Go through `WeakRelay` instead, with a static method that is given the page:

```cs
m_save.OnClicked += WeakRelay.For<SettingsPage, Gtk.Button>(this, OnSaveClicked);

private static void OnSaveClicked (SettingsPage page, Gtk.Button sender) => page.Save();
```

Use `WeakRelay.ForEvent` for an event of an AJut control, such as `AJutButton.Clicked`. Something else has to hold the page, such as a field in your window.

## Making a control
GirCore makes objects through a static method rather than a constructor, so an AJut control is made the way a GTK one is:

```cs
AJutButton save = AJutButton.New();
save.Title = "Save";
save.Clicked += this.OnSaveClicked;
```

To derive from one, name the base class twice, in the attribute and after the colon:

```cs
[GObject.Subclass<AJutButton>]
public partial class SaveButton : AJutButton
{
    public static new SaveButton New () => NewWithProperties([]);
    partial void Initialize () => this.Title = "Save";
}
```

## Licensing
This software uses an MIT License, see LICENSE - terms and conditions contained therein.

## Final Message
I hope you find use in the greater ajut libraries!

Thanks!
-AJ
