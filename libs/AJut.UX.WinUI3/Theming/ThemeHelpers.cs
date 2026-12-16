namespace AJut.UX.Theming
{
    using Microsoft.UI.Xaml;
    using Microsoft.UI.Xaml.Media;
    using System.Linq;
    using Windows.UI;

    public static class ThemeHelpers
    {
        /// <summary>
        /// Looks up a resource the way a ThemeResource reference on <paramref name="pointOfOrigin"/> would: through its resources
        /// and its visual parents', then the application's, reading theme dictionaries for the point of origin's
        /// <see cref="FrameworkElement.ActualTheme"/> the whole way up.
        /// </summary>
        public static bool TryFindThemedResource(this FrameworkElement pointOfOrigin, object resourceKey, out object foundResource)
        {
            return TryFindThemedResource(pointOfOrigin, pointOfOrigin.ActualTheme.ToString(), resourceKey, out foundResource);
        }

        public static bool TryFindThemedResource(string theme, object resourceKey, out object foundResource)
        {
            return TryFindThemedResource(null, theme, resourceKey, out foundResource);
        }

        public static bool TryFindThemedResource(object resourceKey, out object foundResource)
        {
            return TryFindThemedResource(null, Application.Current.RequestedTheme.ToString(), resourceKey, out foundResource);
        }

        internal static bool TryFindThemedResource(FrameworkElement pointOfOrigin, string theme, object resourceKey, out object foundResource)
        {
            // A key the AJut theme maps onto its palette is read through its alias when the theme asked for isn't the
            //  application's. Most of SystemColorAliasing.xaml's stock keys are StaticResource aliases onto the color base, a
            //  sibling dictionary the alias can't see as the file loads, so WinUI resolves each one the first time it is
            //  looked up and keeps that value. Looked up by a control, it resolves in the control's theme. Read from code
            //  (TryGetValue or the indexer, as the walk below does), there is no element to give it a theme, so it resolves
            //  in the application's theme, which AppThemeManager can't change from Windows'. In a Light app on Dark Windows
            //  that left the Light dictionary holding Dark's brush, and every control showed it from then on: the first
            //  AJutButton shown, reading its stock keys from here, turned every stock button's hover dark. A stock brush
            //  whose color is a {ThemeResource} isn't poisoned that way, but reading it from code still gives the
            //  application theme's color. Measured in the showroom, 2026-12-15 (AJU-232; the debug fact
            //  light-app-on-dark-windows-hovers).
            //
            //  So for those keys this reads the alias's target in the theme asked for: a palette key in the color base,
            //  which holds plain values that read right from code, and which an app's own palette overrides still reach.
            //  The alias's opacity comes from AJutThemeKeys, AJut.UX's mirror of the same map. In the application's own
            //  theme a read from code resolves right, so that path, and every key the mirror doesn't know, walks as before.
            //  What it gives up: an app that overrides one of these stock keys itself (not the palette key under it) isn't
            //  seen here while the theme differs from the application's, though its controls still show the override.
            if ((resourceKey is string key)
                && (theme != Application.Current.RequestedTheme.ToString())
                && AJutThemeKeys.TryGetAlias(key, out string paletteKey, out double aliasOpacity)
                && TryFindAliasTarget(pointOfOrigin, theme, key, paletteKey, aliasOpacity, out foundResource))
            {
                return true;
            }

            return FindByWalking(pointOfOrigin, theme, resourceKey, out foundResource);
        }

        private static bool TryFindAliasTarget (FrameworkElement pointOfOrigin, string theme, string key, string paletteKey, double aliasOpacity, out object foundResource)
        {
            const double kOpaque = 1.0;
            foundResource = null;

            // 1. Whether the key holds a color or a brush, read in the application's theme, where a read from code
            //  resolves right and so changes nothing
            if (!FindByWalking(null, Application.Current.RequestedTheme.ToString(), key, out object shape))
            {
                return false;
            }

            // 2. The target, in the theme asked for. It can be another mapped key, which takes this same path.
            if (!TryFindThemedResource(pointOfOrigin, theme, paletteKey, out object target))
            {
                return false;
            }

            Color? targetColor = target switch
            {
                Color color => color,
                SolidColorBrush solid => solid.Color,
                _ => null,
            };

            if (shape is Color)
            {
                if (targetColor == null)
                {
                    return false;
                }

                foundResource = targetColor.Value;
                return true;
            }

            if (shape is Brush)
            {
                if ((target is Brush targetBrush) && (aliasOpacity == kOpaque))
                {
                    foundResource = targetBrush;
                    return true;
                }

                if (targetColor == null)
                {
                    return false;
                }

                double targetOpacity = (target as SolidColorBrush)?.Opacity ?? kOpaque;
                foundResource = new SolidColorBrush(targetColor.Value) { Opacity = targetOpacity * aliasOpacity };
                return true;
            }

            return false;
        }

        private static bool FindByWalking(FrameworkElement currentPointOfOrigin, string theme, object resourceKey, out object foundResource)
        {
            // The theme is the original point of origin's for the whole walk, never re-read from the parents. That's how a
            // ThemeResource reference resolves: the element's ActualTheme (the nearest RequestedTheme above it, else the app's)
            // picks the theme dictionary in every resource dictionary on the way up, the application's included. See
            // https://learn.microsoft.com/windows/windows-app-sdk/api/winrt/microsoft.ui.xaml.frameworkelement.requestedtheme
            //
            // The parents can be on a different theme than the element. A window's content is the usual case: AppThemeManager
            // sets RequestedTheme on the content and on every parent it has at that moment, and at startup the content has no
            // parent yet, so the window's own root elements above it keep following the app's theme, which is the system's.
            // Reading the theme off each parent gave a window switched away from the system theme the system theme's values
            // as soon as the walk got past the content.

            // If point of origin is null, then we've reached the top and all there is left to do is check Application
            if (currentPointOfOrigin == null)
            {
                foundResource = _RecursivelySearchResourceDictionary(Application.Current.Resources);
                return foundResource != null;
            }
            else
            {
                foundResource = _RecursivelySearchResourceDictionary(currentPointOfOrigin.Resources);
                if (foundResource != null)
                {
                    return true;
                }

                return FindByWalking(currentPointOfOrigin.GetFirstParentOf<FrameworkElement>(), theme, resourceKey, out foundResource);
            }

            object _RecursivelySearchResourceDictionary(ResourceDictionary root)
            {
                // First search the merged dictionaries, bottom to top
                if (root.MergedDictionaries?.Count > 0)
                {
                    foreach (ResourceDictionary dictionary in root.MergedDictionaries.Reverse())
                    {
                        object found = _RecursivelySearchResourceDictionary(dictionary);
                        if (found != null)
                        {
                            return found;
                        }
                    }
                }

                // If we haven't found it there, then check the themed dictionaries
                if (root.ThemeDictionaries.TryGetValue(theme, out var themeDict) && themeDict is ResourceDictionary themedResourceDictionary)
                {
                    if (themedResourceDictionary.TryGetValue(resourceKey, out object found))
                    {
                        return found;
                    }
                }

                // Fallback to "Default"
                if (root.ThemeDictionaries.TryGetValue("Default", out var defaultDict) && defaultDict is ResourceDictionary defaultResourceDictionary)
                {
                    if (defaultResourceDictionary.TryGetValue(resourceKey, out object found))
                    {
                        return found;
                    }
                }

                // Now check in the dictionary itself
                return _GetValueOrNull(root);

                // Not using TryGetValue because it does some of it's own weird resourcing that isn't getting the themed results properly...
                object _GetValueOrNull(ResourceDictionary target)
                {
                    return target.Keys.Where(o => o.Equals(resourceKey)).Any() ? target[resourceKey] : null;
                }
            }
        }
    }
}
