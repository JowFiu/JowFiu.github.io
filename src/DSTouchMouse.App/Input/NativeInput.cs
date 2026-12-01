using System.Runtime.InteropServices;

namespace DSTouchMouse.App.Input;

public static class MouseEventFlags
{
    public const uint InputMouse = 0;

    public const uint Move = 0x0001;
    public const uint LeftDown = 0x0002;
    public const uint LeftUp = 0x0004;
    public const uint RightDown = 0x0008;
    public const uint RightUp = 0x0010;
    public const uint Wheel = 0x0800;
    public const uint HWheel = 0x1000;
    public const uint Absolute = 0x8000;
}

public static class KeyboardEventFlags
{
    public const uint InputKeyboard = 1;

    public const uint ExtendedKey = 0x0001;
    public const uint KeyUp = 0x0002;
}

[StructLayout(LayoutKind.Sequential)]
public struct NativeInput
{
    public uint Type;
    public NativeInputUnion Union;

    public static NativeInput CreateMouse(int dx, int dy, uint mouseData, uint flags) =>
        new()
        {
            Type = MouseEventFlags.InputMouse,
            Union = new NativeInputUnion
            {
                Mouse = new MouseInput
                {
                    Dx = dx,
                    Dy = dy,
                    MouseData = mouseData,
                    Flags = flags,
                    Time = 0,
                    ExtraInfo = 0,
                },
            },
        };

    public static NativeInput CreateKeyboard(ushort virtualKey, ushort scanCode, uint flags) =>
        new()
        {
            Type = KeyboardEventFlags.InputKeyboard,
            Union = new NativeInputUnion
            {
                Keyboard = new KeyboardInput
                {
                    VirtualKey = virtualKey,
                    ScanCode = scanCode,
                    Flags = flags,
                    Time = 0,
                    ExtraInfo = 0,
                },
            },
        };
}

[StructLayout(LayoutKind.Explicit)]
public struct NativeInputUnion
{
    [FieldOffset(0)]
    public MouseInput Mouse;

    [FieldOffset(0)]
    public KeyboardInput Keyboard;

    [FieldOffset(0)]
    public HardwareInput Hardware;
}

[StructLayout(LayoutKind.Sequential)]
public struct MouseInput
{
    public int Dx;
    public int Dy;
    public uint MouseData;
    public uint Flags;
    public uint Time;
    public nint ExtraInfo;
}

[StructLayout(LayoutKind.Sequential)]
public struct KeyboardInput
{
    public ushort VirtualKey;
    public ushort ScanCode;
    public uint Flags;
    public uint Time;
    public nint ExtraInfo;
}

[StructLayout(LayoutKind.Sequential)]
public struct HardwareInput
{
    public uint Message;
    public ushort ParamL;
    public ushort ParamH;
}
