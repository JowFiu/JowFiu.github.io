namespace DSTouchMouse.Core.Gestures;

public readonly record struct GestureAction(
    GestureActionKind Kind,
    int DeltaX = 0,
    int DeltaY = 0,
    MouseButton Button = MouseButton.Left,
    int WheelDelta = 0)
{
    public static GestureAction Move(int deltaX, int deltaY) =>
        new(GestureActionKind.Move, DeltaX: deltaX, DeltaY: deltaY);

    public static GestureAction ButtonDown(MouseButton button) =>
        new(GestureActionKind.ButtonDown, Button: button);

    public static GestureAction ButtonUp(MouseButton button) =>
        new(GestureActionKind.ButtonUp, Button: button);

    public static GestureAction VerticalScroll(int wheelDelta) =>
        new(GestureActionKind.VerticalScroll, WheelDelta: wheelDelta);

    public static GestureAction HorizontalScroll(int wheelDelta) =>
        new(GestureActionKind.HorizontalScroll, WheelDelta: wheelDelta);

    public static GestureAction ToggleRequested() =>
        new(GestureActionKind.ToggleRequested);

    public static GestureAction VirtualKeyboardToggleRequested() =>
        new(GestureActionKind.VirtualKeyboardToggleRequested);

    public static GestureAction PsButtonPressed() =>
        new(GestureActionKind.PsButtonPressed);
}
