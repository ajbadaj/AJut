# The AJut Libraries
C# / dotnet 10 / wpf, winui3, macOS, iOS, android & linux - utility libraries, created by AJ Badarni
<!-- nuget package table -->
| | |
|-|-|
|AJut.Core|[![NuGet version (AJut.Core)](https://img.shields.io/nuget/v/AJut.Core.svg?style=flat-square)](https://www.nuget.org/packages/AJut.Core/) [![MIT License](https://img.shields.io/badge/license-MIT-green.svg?style=flat-square)](/LICENSE)|
|AJut.UX|[![NuGet version (AJut.UX)](https://img.shields.io/nuget/v/AJut.UX.svg?style=flat-square)](https://www.nuget.org/packages/AJut.UX/) [![MIT License](https://img.shields.io/badge/license-MIT-green.svg?style=flat-square)](/LICENSE)|
|AJut.UX.Wpf|[![NuGet version (AJut.UX.Wpf)](https://img.shields.io/nuget/v/AJut.UX.Wpf.svg?style=flat-square)](https://www.nuget.org/packages/AJut.UX.Wpf/) [![MIT License](https://img.shields.io/badge/license-MIT-green.svg?style=flat-square)](/LICENSE)|
|AJut.UX.WinUI3|[![NuGet version (AJut.UX.WinUI3)](https://img.shields.io/nuget/v/AJut.UX.WinUI3.svg?style=flat-square)](https://www.nuget.org/packages/AJut.UX.WinUI3/) [![MIT License](https://img.shields.io/badge/license-MIT-green.svg?style=flat-square)](/LICENSE)|
|AJut.UX.AppKit|[![NuGet version (AJut.UX.AppKit)](https://img.shields.io/nuget/v/AJut.UX.AppKit.svg?style=flat-square)](https://www.nuget.org/packages/AJut.UX.AppKit/) [![MIT License](https://img.shields.io/badge/license-MIT-green.svg?style=flat-square)](/LICENSE)|
|AJut.UX.UIKit|[![NuGet version (AJut.UX.UIKit)](https://img.shields.io/nuget/v/AJut.UX.UIKit.svg?style=flat-square)](https://www.nuget.org/packages/AJut.UX.UIKit/) [![MIT License](https://img.shields.io/badge/license-MIT-green.svg?style=flat-square)](/LICENSE)|
|AJut.UX.Android|[![NuGet version (AJut.UX.Android)](https://img.shields.io/nuget/v/AJut.UX.Android.svg?style=flat-square)](https://www.nuget.org/packages/AJut.UX.Android/) [![MIT License](https://img.shields.io/badge/license-MIT-green.svg?style=flat-square)](/LICENSE)|
|AJut.UX.Gtk|[![NuGet version (AJut.UX.Gtk)](https://img.shields.io/nuget/v/AJut.UX.Gtk.svg?style=flat-square)](https://www.nuget.org/packages/AJut.UX.Gtk/) [![MIT License](https://img.shields.io/badge/license-MIT-green.svg?style=flat-square)](/LICENSE)|

## Greetings
I hope you enjoy this library. AJut is short for AJ Utilities, (pronounced like the dipping sauce Au Jus).

AJut ships as eight NuGet packages. **`AJut.Core`** is pure C#: data structures, math, algorithms, and utilities, and any logic that could work outside a UI. **`AJut.UX`** holds what the UI libraries share, with no UI framework dependency of its own: the property grid model, flat tree, docking models, selection, and the parts of a control that are the same on every stack. Each UI stack then has its own library: **`AJut.UX.Wpf`**, **`AJut.UX.WinUI3`**, **`AJut.UX.AppKit`** (macOS), **`AJut.UX.UIKit`** (iOS), **`AJut.UX.Android`**, and **`AJut.UX.Gtk`** (Linux). Each of those builds on AJut.UX, which builds on AJut.Core, so a reference to one UI library brings its whole chain along.

The libraries are intended to be effectively standalone project enhancers. They are controls, utilities, and paradigms I've built dating back to when I first got into C# and refined over the years.

The goal was to provide a simple project reference that will allow you to build and innovate without having to start completely from scratch or to have to bring in many many libraries to get things done.

Many of these utilities are my takes on ideas that *aren't* new - and yet those ideas have to be rewritten everywhere we develop... and I find that a shame. Other ideas and controls in here are of my own innovation! The unique difference is that everything is in support of how I like to develop, and I hope you will enjoy doing things the AJut way too!

## Licensing
This software uses an MIT License, see [LICENSE](/LICENSE) - terms and conditions contained therein.

## Thanks
As a matter of attribution, several of these utilities I have refined some with a friend, [Ian Good](https://github.com/IGood). Thanks Ian!

## AJson V2

`AJut.Core` ships AJson V2 in `AJut.Text.AJson`. V2 keeps the same shape and entry points as V1 but drops the editing-tracker overhead, replaces per-call heap allocations with pooled buffers, and adds a Roslyn source generator for trimming-friendly compile-time-emitted serialization helpers.

AJson V1 (`AJut.Text.AJson.Legacy`) is gone as of AJut 2.0. To move across, change `using AJut.Text.AJson.Legacy;` to `using AJut.Text.AJson;` and rename `JsonInterpretterSettings` to `JsonInterpreterSettings`. Everything else keeps its shape.

### Source generator (`[OptimizeAJson]`)

For a faster, trim-safe path on a type, decorate it with `[OptimizeAJson]`:

```cs
[OptimizeAJson]
public class WireMessage
{
    public string Kind { get; set; }
    public int SequenceNumber { get; set; }
    public byte[] Payload { get; set; }
}
```

The Roslyn generator (bundled with `AJut.Core`'s nupkg, no separate package) emits a compile-time serialization helper per opted-in type and registers it into a dispatch table at module init. `JsonHelper.BuildJsonForObject<T>` and `BuildObjectForJson<T>` route opted-in types through the generated path; unannotated types fall back to reflection.

For a referenced library full of pure-data types you do not control, opt in the whole assembly:

```cs
[assembly: OptimizeAJson(typeof(SomeMarkerTypeFromTheTargetLibrary))]
```

The marker is just a compile-time pointer at the assembly to walk. Generator emits one helper per public type in that assembly.

### Trimming

Source-generated types survive `<TrimMode>full</TrimMode>` cleanly because the emitted code references each property by name (the trimmer keeps them).

Reflection-only types under aggressive trim need either:
- `[OptimizeAJson]` (recommended), or
- `[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties | DynamicallyAccessedMemberTypes.PublicParameterlessConstructor)]` on the holder so the trimmer keeps the relevant members.

The reflection path's public entry points (`JsonHelper.BuildObjectForJson<T>`, `BuildObjectForJson(Type, ...)`) carry the necessary `DynamicallyAccessedMembers` annotations so consumer-side type holders propagate trim safety automatically when annotated.

## Final Message
I hope you are able to find AJut useful!

Thanks!
> AJ
