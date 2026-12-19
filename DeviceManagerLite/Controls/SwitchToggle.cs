using System.Windows.Controls.Primitives;

namespace DeviceManagerLite.Controls;

/// <summary>
/// An on/off/mixed switch (true = on, false = off, null = mixed).
/// Clicking it does NOT flip the visual state by itself: it only fires Click/Command.
/// The view model decides what actually happens (confirmation, pnputil, ...) and the
/// switch then animates to match the real device state. That is why a cancelled
/// confirmation can never leave a switch showing the wrong position.
/// </summary>
public sealed class SwitchToggle : ToggleButton
{
    public SwitchToggle()
    {
        IsThreeState = true;
    }

    protected override void OnToggle()
    {
        // Intentionally empty - state is driven entirely by the IsChecked binding.
    }
}
