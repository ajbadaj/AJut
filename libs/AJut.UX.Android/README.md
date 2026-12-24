# AJut.UX.Android
C# / Android Views / dotnet 10 utility library, created by AJ Badarni

## Greetings
I hope you enjoy using ajut.ux. AJut is short for AJ Utilities, (pronounced like the dipping sauce Au Jus). AJut.UX.Android is the Android Views sibling of AJut.UX.WinUI3 and AJut.UX.Wpf: the same controls, built over the same shared models in AJut.UX, so the behavior you know from the desktop stacks carries over to a phone. It starts with the controls that make sense on a phone.

## NuGet Reference

### Adding the Package
Add a `PackageReference` in your `.csproj` (the app targets `net10.0-android`, API 26 or later):
```xml
<PackageReference Include="AJut.UX.Android" Version="..." />
```

### Using the controls in a layout
Every control has a registered name, and takes its settings as layout attributes in the `app` namespace:
```xml
<LinearLayout xmlns:android="http://schemas.android.com/apk/res/android"
    xmlns:app="http://schemas.android.com/apk/res-auto"
    android:layout_width="match_parent"
    android:layout_height="wrap_content">

    <ajut.ux.controls.AutoBrushButton
        android:layout_width="wrap_content"
        android:layout_height="wrap_content"
        android:text="Save"
        app:ajutPropagatedAccentColor="#0D83D8" />

    <ajut.ux.controls.ColorEditIngressControl
        android:layout_width="120dp"
        android:layout_height="32dp"
        app:ajutEditColor="#FF2ECC71" />
</LinearLayout>
```

### Binding to your models
Android layouts have no binding to a C# property, so a `BindingSet` (from AJut.UX, in the `AJut.UX.CodeBinding` namespace) does it in code, with this package adding the Android views to it in the same namespace. Make one per page on the main thread, route every hookup through it, and dispose it when the page goes away, which undoes everything it hooked up:
```cs
using AJut.UX.CodeBinding;

m_bindings = new BindingSet();
m_bindings.BindText(nameField, settings, nameof(Settings.Name), () => settings.Name, v => settings.Name = v);
m_bindings.BindChecked(autoSave, settings, nameof(Settings.AutoSave), () => settings.AutoSave, v => settings.AutoSave = v);
m_bindings.BindEditColor(accentSwatch, settings, nameof(Settings.Accent), () => settings.Accent, v => settings.Accent = v);
m_bindings.BindCommand(saveButton, settings.SaveCommand);

// When the page is torn down
m_bindings.Dispose();
```
A model can raise PropertyChanged from any thread; the view is always updated on the main thread.

### Light and dark
With no theme set up, every control uses plain defaults that follow the app's night mode, so it looks right in light and in dark.

To let the user pick light, dark, or the device's own setting, make one `AppThemeManager` for the app and hand it each activity as the activity attaches:

```csharp
protected override void AttachBaseContext (Context? @base)
{
    base.AttachBaseContext(@base);
    MyApp.AppTheme.ApplyTo(this);
}
```

`MyApp.AppTheme` here is the app's one `AppThemeManager`, made from any context of the app before the first activity attaches. Setting its `ThemeConfiguration` saves the choice and recreates each activity it changes, the same way Android handles any configuration change.

Android's own widgets can take the AJut look too. `Theme.AJut` is an activity theme with the AJut accent and control colors in light and dark (`[Activity(Theme = "@style/Theme.AJut")]`), for an app that always runs the AJut theme. `StockControlTint.Apply(view)` gives every `CheckBox`, `RadioButton`, `Switch`, `Spinner`, plain `Button`, and `EditText` under a view the AJut palette at runtime, following the AJut theme on or off; `AppThemeManager` runs it on each activity it themes as the activity starts, so only views added after that need it. A button or text field whose background you set to a flat color, a shape, or nothing keeps it, and so does one you had already colored with `android:backgroundTint`. A borderless button, or one with a ripple of your own, can't be told from a plain one and is given AJut's face. A `MaterialButton` with a fill of its own, which an AppCompat activity with a Material Components theme makes of every `<Button>` in a layout, keeps Google's look.

Applied again, it paints what it painted before in the palette of the moment, and leaves anything you have changed since. So an activity that handles a light or dark switch itself (`configChanges="uiMode"`) calls it from `OnConfigurationChanged`, and a list that colors a row as it binds it sets that color both ways, since `Apply` won't put AJut's back.

### Your app's own colors
`ThemeColors.SetThemedColor` puts a color of your own in place of one of AJut's, for light and for dark, on AJut's controls and on the stock widgets `StockControlTint` covers. Anything that leads to the key follows it. Set your colors as the app starts, before the first view is made:

```cs
ThemeColors.IsThemeLoaded = true;
ThemeColors.SetThemedColor(ThemedColor.FromArgb("AJut_Color_PrimaryHighlight", light: 0xFF7A3FC0, dark: 0xFF8E5BD6));
```

The highlight's shades aren't worked out from each other, so a brand color is set on each of them:
* `AJut_Color_PrimaryHighlight`, and the same name with `Bright`, `Dark`, `Desat`, and `Tint` after it.
* `AJut_Color_ListSelection`, `AJut_Color_ListSelectionBackground`, and `AJut_Color_TreeSelection`, for selected rows.
* `AJut_Brush_ButtonBackgroundPressed`, if you use the touch palettes.

To change a color while the app is showing, set it and call `Recreate` on the activity.

The colors in `Theme.AJut` are Android resources, which dialogs, menus, and selected text take. Declare `ajut_accent`, `ajut_control_normal`, and `ajut_text_selection` in your app's own `values` and `values-night`, and yours are used.

## Licensing
This software uses an MIT License, see LICENSE - terms and conditions contained therein.

## Thanks
As a matter of attribution, several of these utilities I have refined some with a friend, Ian Good. Thanks Ian!

## Final Message
I hope you are able to find ajut.ux.android useful!

Thanks!
-AJ
