using System.Runtime.InteropServices;

namespace DSTouchMouse.App.Input;

public sealed partial class Win32SendInputSender : IMouseInputSender
{
    private static readonly int NativeInputSize = Marshal.SizeOf<NativeInput>();

    public static Win32SendInputSender Instance { get; } = new();

    private Win32SendInputSender()
    {
    }

    public uint Send(ReadOnlySpan<NativeInput> inputs)
    {
        if (inputs.IsEmpty)
        {
            return 0;
        }

        return SendInput((uint)inputs.Length, ref MemoryMarshal.GetReference(inputs), NativeInputSize);
    }

    [LibraryImport("user32.dll", SetLastError = true)]
    private static partial uint SendInput(uint cInputs, ref NativeInput pInputs, int cbSize);
}
