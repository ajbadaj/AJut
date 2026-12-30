namespace AJut.UX.AttachedProperties
{
    using System;
    using System.Collections.Generic;
    using System.Drawing.Imaging;
    using System.IO;
    using System.Linq;
    using System.Net;
    using System.Reflection;
    using System.Windows;
    using System.Windows.Media.Imaging;
    using System.Windows.Threading;
    using AJut.IO;
    using ImageControl = System.Windows.Controls.Image;
    using ImageStorage = System.Drawing.Image;

    public static class Gif
    {
        // =============[ Fields ]================
        private static readonly APUtilsRegistrationHelper APUtils = new APUtilsRegistrationHelper(typeof(Gif));

        // =============[ Properties User Changes ]================
        //public static DependencyProperty PathProperty = APUtils.Register(GetPath, SetPath, null, HandlePathChanged, CoerceUtils.CallbackForUri);
        public static DependencyProperty PathProperty = APUtils.Register(GetPath, SetPath, HandlePathChanged);
        public static Uri GetPath (DependencyObject obj) => (Uri)obj.GetValue(PathProperty);
        public static void SetPath (DependencyObject obj, Uri value) => obj.SetValue(PathProperty, value);

        public static DependencyProperty IsPlayingProperty = APUtils.Register(GetIsPlaying, SetIsPlaying, HandleIsPlayingChanged);
        public static bool GetIsPlaying (DependencyObject obj) => (bool)obj.GetValue(IsPlayingProperty);
        public static void SetIsPlaying (DependencyObject obj, bool value) => obj.SetValue(IsPlayingProperty, value);

        public static DependencyProperty OverrideIsLoopingProperty = APUtils.Register(GetOverrideIsLooping, SetOverrideIsLooping);
        public static bool GetOverrideIsLooping (DependencyObject obj) => (bool)obj.GetValue(OverrideIsLoopingProperty);
        public static void SetOverrideIsLooping (DependencyObject obj, bool value) => obj.SetValue(OverrideIsLoopingProperty, value);

        public static DependencyProperty OverrideFrameDelayMSProperty = APUtils.Register(GetOverrideFrameDelayMS, SetOverrideFrameDelayMS);
        public static int GetOverrideFrameDelayMS (DependencyObject obj) => (int)obj.GetValue(OverrideFrameDelayMSProperty);
        public static void SetOverrideFrameDelayMS (DependencyObject obj, int value) => obj.SetValue(OverrideFrameDelayMSProperty, value);

        public static DependencyProperty ShowTransparencyProperty = APUtils.Register(GetShowTransparency, SetShowTransparency);
        public static bool GetShowTransparency (DependencyObject obj) => (bool)obj.GetValue(ShowTransparencyProperty);
        public static void SetShowTransparency (DependencyObject obj, bool value) => obj.SetValue(ShowTransparencyProperty, value);

        public static DependencyProperty CurrentFrameIndexProperty = APUtils.Register(GetCurrentFrameIndex, SetCurrentFrameIndex, HandleCurrentFrameIndexChanged);
        public static int GetCurrentFrameIndex (DependencyObject obj) => (int)obj.GetValue(CurrentFrameIndexProperty);
        public static void SetCurrentFrameIndex (DependencyObject obj, int value) => obj.SetValue(CurrentFrameIndexProperty, value);

        // =============[ Read Only Properties ]================
        private static DependencyPropertyKey InfoPropertyKey = APUtils.RegisterReadOnly(GetInfo, SetInfo);
        public static DependencyProperty InfoProperty = InfoPropertyKey.DependencyProperty;
        public static GifInfoCache GetInfo (DependencyObject obj) => (GifInfoCache)obj.GetValue(InfoProperty);
        internal static void SetInfo (DependencyObject obj, GifInfoCache value) => obj.SetValue(InfoPropertyKey, value);

        private static DependencyPropertyKey FrameUpdateTimerPropertyKey = APUtils.RegisterReadOnly(GetFrameUpdateTimer, SetFrameUpdateTimer, HandleFrameUpdateTimerChanged);
        public static DependencyProperty FrameUpdateTimerProperty = FrameUpdateTimerPropertyKey.DependencyProperty;
        public static DispatcherTimer GetFrameUpdateTimer (DependencyObject obj) => (DispatcherTimer)obj.GetValue(FrameUpdateTimerProperty);
        internal static void SetFrameUpdateTimer (DependencyObject obj, DispatcherTimer value) => obj.SetValue(FrameUpdateTimerPropertyKey, value);

        private static readonly DependencyProperty HasLeftTheScreenProperty = APUtils.Register(GetHasLeftTheScreen, SetHasLeftTheScreen);
        private static bool GetHasLeftTheScreen (DependencyObject obj) => (bool)obj.GetValue(HasLeftTheScreenProperty);
        private static void SetHasLeftTheScreen (DependencyObject obj, bool value) => obj.SetValue(HasLeftTheScreenProperty, value);

        // =============[ Private Update Handlers ]================
        private static async void HandlePathChanged (DependencyObject d, DependencyPropertyChangedEventArgs<Uri> e)
        {
            if (!(d is ImageControl) || e.HasOldValue)
            {
                ClearGifInfo(d);
            }

            WatchForLeavingTheScreen(d, e.HasNewValue);
            if (!e.HasNewValue)
            {
                return;
            }

            Stream imageStream = null;
            try
            {
                SetCurrentFrameIndex(d, -1);

                using Stream localStream = FileHelpers.GetStreamFromLocalFileUri(e.NewValue);
                if (localStream != null)
                {
                    SetInfo(d, new GifInfoCache(ImageStorage.FromStream(localStream)));
                }
                else
                {
                    using Stream remoteStream = await FileHelpers.GetStreamForRemoteFileUri(e.NewValue);
                    if (remoteStream != null)
                    {
                        SetInfo(d, new GifInfoCache(ImageStorage.FromStream(remoteStream)));
                    }
                    else
                    {
                        SetInfo(d, null);
                    }
                }

                SetCurrentFrameIndex(d, 0);
                ResetTimer(d, start: GetIsPlaying(d));
            }
            catch (Exception exception)
            {
                Logger.LogError(exception);
                ClearGifInfo(d);
            }
            finally
            {
                if (imageStream != null)
                {
                    imageStream.Close();
                    imageStream.Dispose();
                    imageStream = null;
                }
            }
        }

        private static void HandleFrameUpdateTimerChanged (DependencyObject d, DependencyPropertyChangedEventArgs<DispatcherTimer> e)
        {
            var timer = GetFrameUpdateTimer(d);
            if (e.OldValue != null)
            {
                e.OldValue.Stop();
                e.OldValue.Tick -= _OnUpdateTimerTick;
            }
            if (e.NewValue != null)
            {
                e.NewValue.Tick -= _OnUpdateTimerTick;
                e.NewValue.Tick += _OnUpdateTimerTick;
            }

            void _OnUpdateTimerTick (object _sender, EventArgs _e)
            {
                SetCurrentFrameIndex(d, GetCurrentFrameIndex(d) + 1);
                ResetTimer(d, start: true);
            }
        }

        // A running timer is held by the dispatcher, and holds the element through its tick, so one left running keeps an element
        //  nobody can see alive for good. It runs only while the element is loaded, or hasn't been yet.
        private static void WatchForLeavingTheScreen (DependencyObject d, bool watch)
        {
            if (!(d is FrameworkElement element))
            {
                return;
            }

            element.Loaded -= HandleElementLoaded;
            element.Unloaded -= HandleElementUnloaded;
            if (watch)
            {
                element.Loaded += HandleElementLoaded;
                element.Unloaded += HandleElementUnloaded;
            }
            else
            {
                SetHasLeftTheScreen(element, false);
            }
        }

        private static void HandleElementLoaded (object sender, RoutedEventArgs e)
        {
            var element = (FrameworkElement)sender;
            SetHasLeftTheScreen(element, false);
            if (GetIsPlaying(element))
            {
                ResetTimer(element, start: true);
            }
        }

        private static void HandleElementUnloaded (object sender, RoutedEventArgs e)
        {
            var element = (FrameworkElement)sender;
            SetHasLeftTheScreen(element, true);
            GetFrameUpdateTimer(element)?.Stop();
        }

        private static void HandleCurrentFrameIndexChanged (DependencyObject d, DependencyPropertyChangedEventArgs<int> e)
        {
            GifInfoCache info = GetInfo(d);
            if (info == null)
            {
                return;
            }

            if (e.NewValue >= info.Frames.Count)
            {
                if (IsLooping(d, info))
                {
                    SetCurrentFrameIndex(d, 0);
                    return;
                }
                else
                {
                    SetCurrentFrameIndex(d, info.Frames.Count - 1);
                    SetIsPlaying(d, false);
                    return;
                }
            }

            if (e.NewValue >= 0 && d is ImageControl imageControl)
            {
                imageControl.Source = info.Frames[e.NewValue].ImageSource;
            }
        }

        private static void HandleIsPlayingChanged (DependencyObject d, DependencyPropertyChangedEventArgs<bool> e)
        {
            // Is it now being asked to play again?
            if (e.NewValue)
            {
                var info = GetInfo(d);
                if (info == null)
                {
                    return;
                }

                // If we got to the end and we are showing a non-looping gif, then restart
                if (!IsLooping(d, info) && GetCurrentFrameIndex(d) >= info.Frames.Count - 1)
                {
                    SetCurrentFrameIndex(d, 0);
                }
            }

            ResetTimer(d, e.NewValue);
        }

        // ==================[ Utilities ]========================
        private static bool IsLooping (DependencyObject d, GifInfoCache info) => d.IsSetLocally(OverrideIsLoopingProperty) ? GetOverrideIsLooping(d) : info.IsLooping;
        private static void ClearGifInfo (DependencyObject d)
        {
            SetIsPlaying(d, false);
            SetFrameUpdateTimer(d, null);
            SetInfo(d, null);
        }

        private static void ResetTimer (DependencyObject d, bool start = false)
        {
            var currentTimer = GetFrameUpdateTimer(d);
            currentTimer?.Stop();

            var info = GetInfo(d);
            if (info == null)
            {
                return;
            }

            int frameIndex = GetCurrentFrameIndex(d);
            var newInterval = TimeSpan.FromMilliseconds(
                d.IsSetLocally(OverrideFrameDelayMSProperty)
                ? GetOverrideFrameDelayMS(d)
                : info.Frames[frameIndex].DelayToNextMS
            );

            if (currentTimer == null)
            {
                currentTimer = new DispatcherTimer(DispatcherPriority.Normal, d.Dispatcher);
                SetFrameUpdateTimer(d, currentTimer);
            }

            if (currentTimer.Interval != newInterval)
            {
                currentTimer.Interval = newInterval;
            }

            if (start && !GetHasLeftTheScreen(d))
            {
                currentTimer.Start();
            }
        }
    }

    // TODO: Consider making this it's own gif library, some possibility of read\write apps later would be nice
    public class GifInfoCache
    {
        private const int kIsLooping = 20737;

        public List<GifFrame> Frames { get; }
        public bool IsLooping { get; }
        public int SourcePixelWidth { get; }
        public int SourcePixelHeight { get; }

        public GifInfoCache (ImageStorage image)
        {
            var frameDimension = new FrameDimension(image.FrameDimensionsList[0]);
            image.SelectActiveFrame(frameDimension, 0);

            this.IsLooping = BitConverter.ToInt16(image.GetPropertyItem(kIsLooping).Value, 0) != 1;
            this.SourcePixelWidth = image.Width;
            this.SourcePixelHeight = image.Height;

            int frameCount = image.GetFrameCount(frameDimension);
            this.Frames = new List<GifFrame>(frameCount);
            for (int frameIndex = 0; frameIndex < frameCount; ++frameIndex)
            {
                image.SelectActiveFrame(frameDimension, frameIndex);
                this.Frames.Add(new GifFrame(this, image, frameIndex));
            }
        }
    }
    public class GifFrame
    {
        private const int kFrameDelayProperty = 20736;
        private const int kFrameDelayUnitMS = 10;
        private const int kFallbackDelayMS = 100;

        public BitmapImage ImageSource { get; set; }
        public int DelayToNextMS { get; set; }
        public int FrameIndex { get; set; }

        public GifFrame (GifInfoCache info, ImageStorage image, int frameIndex)
        {
            this.ImageSource = ImageUtils.GetImageSourceFrom(image);

            // The property holds every frame's delay, one int after another. A frame with none takes the first frame's.
            this.DelayToNextMS = BitConverter.ToInt32(image.GetPropertyItem(kFrameDelayProperty).Value, frameIndex * sizeof(int)) * kFrameDelayUnitMS;
            if (this.DelayToNextMS == 0)
            {
                this.DelayToNextMS = info.Frames.Count > 0 ? info.Frames[0].DelayToNextMS : kFallbackDelayMS;
            }

            this.FrameIndex = frameIndex;
        }
    }
}
