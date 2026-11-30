namespace DSTouchMouse.App.Input;

public interface IMouseInputSender
{
    uint Send(ReadOnlySpan<NativeInput> inputs);
}
