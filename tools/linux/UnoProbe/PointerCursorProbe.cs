using Microsoft.UI.Input;
using Microsoft.UI.Xaml;

namespace Starward.Helpers;

/// <summary>
/// Build-only attached-property surface for original XAML dependency comparisons.
/// It preserves the property shape but deliberately does not set a native cursor.
/// </summary>
public static class PointerCursor
{
    public static readonly DependencyProperty CursorShapeProperty = DependencyProperty.RegisterAttached(
        "CursorShape",
        typeof(InputSystemCursorShape),
        typeof(PointerCursor),
        new PropertyMetadata(InputSystemCursorShape.Arrow));

    public static void SetCursorShape(UIElement element, InputSystemCursorShape value) =>
        element.SetValue(CursorShapeProperty, value);

    public static InputSystemCursorShape GetCursorShape(UIElement element) =>
        (InputSystemCursorShape)element.GetValue(CursorShapeProperty);
}
