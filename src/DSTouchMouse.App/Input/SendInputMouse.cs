using DSTouchMouse.Core.Gestures;

namespace DSTouchMouse.App.Input;

public sealed class SendInputMouse
{
    private const int StackBatchCapacity = 16;

    private readonly IMouseInputSender _sender;

    public SendInputMouse(IMouseInputSender? sender = null)
    {
        _sender = sender ?? Win32SendInputSender.Instance;
    }

    public uint ApplyActions(ReadOnlySpan<GestureAction> actions)
    {
        if (actions.IsEmpty)
        {
            return 0;
        }

        Span<NativeInput> batch = stackalloc NativeInput[StackBatchCapacity];
        int batchCount = 0;
        uint totalSent = 0;

        for (int i = 0; i < actions.Length; i++)
        {
            if (TryMapAction(actions[i], out NativeInput mapped))
            {
                batch[batchCount++] = mapped;
                if (batchCount == batch.Length)
                {
                    totalSent += _sender.Send(batch.Slice(0, batchCount));
                    batchCount = 0;
                }
            }
        }

        if (batchCount > 0)
        {
            totalSent += _sender.Send(batch.Slice(0, batchCount));
        }

        return totalSent;
    }

    private static bool TryMapAction(GestureAction action, out NativeInput input)
    {
        switch (action.Kind)
        {
            case GestureActionKind.Move:
                if (action.DeltaX == 0 && action.DeltaY == 0)
                {
                    input = default;
                    return false;
                }

                input = NativeInput.CreateMouse(action.DeltaX, action.DeltaY, 0, MouseEventFlags.Move);
                return true;

            case GestureActionKind.ButtonDown:
                uint downFlag = action.Button == MouseButton.Right
                    ? MouseEventFlags.RightDown
                    : MouseEventFlags.LeftDown;
                input = NativeInput.CreateMouse(0, 0, 0, downFlag);
                return true;

            case GestureActionKind.ButtonUp:
                uint upFlag = action.Button == MouseButton.Right
                    ? MouseEventFlags.RightUp
                    : MouseEventFlags.LeftUp;
                input = NativeInput.CreateMouse(0, 0, 0, upFlag);
                return true;

            case GestureActionKind.VerticalScroll:
                if (action.WheelDelta == 0)
                {
                    input = default;
                    return false;
                }

                input = NativeInput.CreateMouse(0, 0, unchecked((uint)action.WheelDelta), MouseEventFlags.Wheel);
                return true;

            case GestureActionKind.HorizontalScroll:
                if (action.WheelDelta == 0)
                {
                    input = default;
                    return false;
                }

                input = NativeInput.CreateMouse(0, 0, unchecked((uint)action.WheelDelta), MouseEventFlags.HWheel);
                return true;

            case GestureActionKind.ToggleRequested:
            case GestureActionKind.VirtualKeyboardToggleRequested:
            case GestureActionKind.PsButtonPressed:
            default:
                input = default;
                return false;
        }
    }
}
