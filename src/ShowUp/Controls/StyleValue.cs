namespace ShowUp.Controls;

internal static class StyleValue
{
    /// <summary>
    /// Takes back a value set from code, so the element's own <see cref="FrameworkElement.Style"/> counts again. Uno brings the style's
    /// theme resource back in the app's theme instead of the element's (unoplatform/uno#25313), even when nothing was set; putting
    /// the style on again gets the right one.
    /// </summary>
    public static void Restore(this FrameworkElement element, DependencyProperty property)
    {
        if (element.ReadLocalValue(property) == DependencyProperty.UnsetValue)
        {
            return;
        }

        element.ClearValue(property);
#if !WINDOWS
        var style = element.Style;
        element.Style = null;
        element.Style = style;
#endif
    }
}
