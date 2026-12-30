namespace AJut.UX
{
    using System;
    using System.Windows;
    using System.Windows.Input;

    /// <summary>
    /// The core mouse buttons that have first party support in windows (Primary, Secondary, and Middle)
    /// </summary>
    /// <remarks>
    /// Somebody who swaps their mouse buttons presses the physical right one as their primary, and Windows has already swapped
    /// the two by the time an app hears of a press. So WPF's <see cref="MouseButton.Left"/> is the primary button for everybody.
    /// </remarks>
    public enum eCoreMouseButton 
    {
        /// <summary>
        /// The Primary mouse button - the physical left button, or the right one if swapped. Either way WPF calls it <see cref="MouseButton.Left"/>.
        /// </summary>
        Primary,

        /// <summary>
        /// The Middle mouse button
        /// </summary>
        Middle,

        /// <summary>
        /// The Secondary mouse button - the physical right button, or the left one if swapped. Either way WPF calls it <see cref="MouseButton.Right"/>.
        /// </summary>
        Secondary,
    }

    /// <summary>
    /// Extensions for input mouse related evaluations.
    /// </summary>
    public static class MouseXT
    {
        public static MouseButton PrimaryButton => MouseButton.Left;
        public static MouseButton SecondaryButton => MouseButton.Right;

        /// <summary>
        /// Gets the event's button state for the primary mouse button (see <see cref="eCoreMouseButton.Primary"/>)
        /// </summary>
        public static MouseButtonState GetPrimaryButtonState (this MouseButtonEventArgs e)
        {
            return e.LeftButton;
        }

        /// <summary>
        /// Indicates if the event's <see cref="MouseButtonEventArgs.ChangedButton"/> is the primary mouse button (see <see cref="eCoreMouseButton.Primary"/>)
        /// </summary>
        public static bool IsTargetPrimary (this MouseButtonEventArgs e)
        {
            return e.ChangedButton == PrimaryButton;
        }

        /// <summary>
        /// Indicates if the event's <see cref="MouseButtonEventArgs.ChangedButton"/> is the secondary mouse button (see <see cref="eCoreMouseButton.Secondary"/>)
        /// </summary>
        public static bool IsTargetSecondary (this MouseButtonEventArgs e)
        {
            return e.ChangedButton == SecondaryButton;
        }

        /// <summary>
        /// Gets the button state for the primary mouse button of the given mouse (see <see cref="eCoreMouseButton.Primary"/>)
        /// </summary>
        public static MouseButtonState GetPrimaryButtonState (this MouseDevice mouse)
        {
            return mouse.LeftButton;
        }

        /// <summary>
        /// Gets the button state for the secondary mouse button of the given mouse (see <see cref="eCoreMouseButton.Secondary"/>)
        /// </summary>
        public static MouseButtonState GetSecondaryButtonState (this MouseDevice mouse)
        {
            return mouse.RightButton;
        }

        /// <summary>
        /// Gets the button state for the primary mouse button of the <see cref="Mouse.PrimaryDevice"/> mouse device (see <see cref="eCoreMouseButton.Primary"/>)
        /// </summary>
        public static MouseButtonState GetPrimaryButtonState ()
        {
            return Mouse.PrimaryDevice.GetPrimaryButtonState();
        }

        /// <summary>
        /// Gets the button state for the secondary mouse button of the <see cref="Mouse.PrimaryDevice"/> mouse device (see <see cref="eCoreMouseButton.Secondary"/>)
        /// </summary>
        public static MouseButtonState GetSecondaryButtonState ()
        {
            return Mouse.PrimaryDevice.GetSecondaryButtonState();
        }

        /// <summary>
        /// Gets the state of one of the core buttons (see <see cref="eCoreMouseButton"/>) for the given mouse device
        /// </summary>
        public static MouseButtonState GetButtonState(this MouseDevice mouse, eCoreMouseButton button)
        {
            switch (button)
            {
                case eCoreMouseButton.Primary:
                    return mouse.GetPrimaryButtonState();

                case eCoreMouseButton.Secondary:
                    return mouse.GetSecondaryButtonState();

                case eCoreMouseButton.Middle:
                    return mouse.MiddleButton;
            }

            throw new BadParametersException("MouseXT", new Parameter(nameof(button), "Was provided invalid enum", button.ToString()));
        }

        /// <summary>
        /// Gets the state of one of the core buttons (see <see cref="eCoreMouseButton"/>) for the <see cref="Mouse.PrimaryDevice"/> mouse device
        /// </summary>
        public static MouseButtonState GetButtonState (eCoreMouseButton button)
        {
            return Mouse.PrimaryDevice.GetButtonState(button);
        }
    }
}
