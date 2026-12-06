using Avalonia;
using Avalonia.Media;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Game_Catalog.Services
{
    /// <summary>
    /// Scale of the whole interface, on top of the system scaling. Every window wraps its content in a
    /// LayoutTransformControl that takes the transform from the app resources, and popups inherit it
    /// from the control they open at, so a change applies everywhere at once, without a restart.
    /// </summary>
    public static class UiScale
    {
        /// <summary> Scales the user can choose, from the smallest to the largest. </summary>
        public static IReadOnlyList<double> Steps { get; } = [0.9, 1.0, 1.1, 1.25, 1.5];

        /// <summary> Resource with the scale transform of window contents. </summary>
        public const string TransformKey = "UiScaleTransform";

        // The system window buttons and the title bar are not scaled, so the space the pages keep
        // for them is divided by the scale to stay the same on screen.
        private const double CaptionButtonsWidth = 140;
        private const double TitleBarHeight = 56;

        /// <summary> The current scale: 1 is 100 %. </summary>
        public static double Current { get; private set; } = 1.0;

        /// <summary> Raised after the scale changes. </summary>
        public static event Action? Changed;

        /// <summary> Applies a scale without saving it, e.g. the saved one on start. Unknown values fall back to 100 %. </summary>
        public static void Apply(double scale)
        {
            Current = Steps.Contains(scale) ? scale : 1.0;

            if (Application.Current is not { } app)
                return;
            app.Resources[TransformKey] = new ScaleTransform(Current, Current);
            app.Resources["CaptionButtonsInset"] = new Thickness(0, 0, CaptionButtonsWidth / Current, 0);
            app.Resources["FilterPanelMargin"] = new Thickness(0, TitleBarHeight / Current, 8, 8);
        }

        /// <summary> Applies a scale, saves it and tells the open views. </summary>
        public static void Set(double scale)
        {
            Apply(scale);
            SettingsService.Current.UiScale = Current;
            SettingsService.Save();
            Changed?.Invoke();
        }

        /// <summary> The next larger scale; stays at the largest. </summary>
        public static void StepUp() => Set(Steps.FirstOrDefault(s => s > Current, Current));

        /// <summary> The next smaller scale; stays at the smallest. </summary>
        public static void StepDown() => Set(Steps.LastOrDefault(s => s < Current, Current));

        /// <summary> Back to 100 %. </summary>
        public static void Reset() => Set(1.0);
    }
}
