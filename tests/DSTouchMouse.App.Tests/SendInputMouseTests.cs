using System.Runtime.InteropServices;
using DSTouchMouse.App.Input;
using DSTouchMouse.Core.Configuration;
using DSTouchMouse.Core.Gestures;
using DSTouchMouse.Core.Protocol;
using Xunit;

namespace DSTouchMouse.App.Tests;

public sealed class SendInputMouseTests
{
    [Fact]
    public void NativeInput_SizeIs40BytesOn64BitWindows()
    {
        if (Environment.Is64BitProcess)
        {
            Assert.Equal(40, Marshal.SizeOf<NativeInput>());
        }
    }

    [Fact]
    public void ApplyActions_MapsRelativeMoveWithoutAbsoluteFlag()
    {
        var fake = new FakeMouseInputSender();
        var mouse = new SendInputMouse(fake);

        GestureAction[] actions = [GestureAction.Move(15, -8)];
        uint sent = mouse.ApplyActions(actions);

        Assert.Equal(1u, sent);
        Assert.Equal(1, fake.BatchCount);
        NativeInput input = Assert.Single(fake.RecordedInputs);
        Assert.Equal(MouseEventFlags.InputMouse, input.Type);
        Assert.Equal(MouseEventFlags.Move, input.Union.Mouse.Flags);
        Assert.Equal(0u, input.Union.Mouse.Flags & MouseEventFlags.Absolute);
        Assert.Equal(15, input.Union.Mouse.Dx);
        Assert.Equal(-8, input.Union.Mouse.Dy);
        Assert.Equal(0u, input.Union.Mouse.MouseData);
    }

    [Fact]
    public void ApplyActions_MapsLeftAndRightButtonsInOrder()
    {
        var fake = new FakeMouseInputSender();
        var mouse = new SendInputMouse(fake);

        GestureAction[] actions =
        [
            GestureAction.ButtonDown(MouseButton.Left),
            GestureAction.ButtonUp(MouseButton.Left),
            GestureAction.ButtonDown(MouseButton.Right),
            GestureAction.ButtonUp(MouseButton.Right),
        ];

        uint sent = mouse.ApplyActions(actions);

        Assert.Equal(4u, sent);
        Assert.Equal(1, fake.BatchCount);
        Assert.Equal(4, fake.RecordedInputs.Count);
        Assert.Equal(MouseEventFlags.LeftDown, fake.RecordedInputs[0].Union.Mouse.Flags);
        Assert.Equal(MouseEventFlags.LeftUp, fake.RecordedInputs[1].Union.Mouse.Flags);
        Assert.Equal(MouseEventFlags.RightDown, fake.RecordedInputs[2].Union.Mouse.Flags);
        Assert.Equal(MouseEventFlags.RightUp, fake.RecordedInputs[3].Union.Mouse.Flags);
    }

    [Fact]
    public void ApplyActions_MapsVerticalAndHorizontalScrollWithSignedWheelDelta()
    {
        var fake = new FakeMouseInputSender();
        var mouse = new SendInputMouse(fake);

        GestureAction[] actions =
        [
            GestureAction.VerticalScroll(-120),
            GestureAction.HorizontalScroll(120),
            GestureAction.HorizontalScroll(-240),
        ];

        uint sent = mouse.ApplyActions(actions);

        Assert.Equal(3u, sent);
        Assert.Equal(MouseEventFlags.Wheel, fake.RecordedInputs[0].Union.Mouse.Flags);
        Assert.Equal(unchecked((uint)-120), fake.RecordedInputs[0].Union.Mouse.MouseData);

        Assert.Equal(MouseEventFlags.HWheel, fake.RecordedInputs[1].Union.Mouse.Flags);
        Assert.Equal(120u, fake.RecordedInputs[1].Union.Mouse.MouseData);

        Assert.Equal(MouseEventFlags.HWheel, fake.RecordedInputs[2].Union.Mouse.Flags);
        Assert.Equal(unchecked((uint)-240), fake.RecordedInputs[2].Union.Mouse.MouseData);
    }

    [Fact]
    public void ApplyActions_IgnoresToggleRequestedAndZeroDeltaActions()
    {
        var fake = new FakeMouseInputSender();
        var mouse = new SendInputMouse(fake);

        GestureAction[] actions =
        [
            GestureAction.ToggleRequested(),
            GestureAction.VirtualKeyboardToggleRequested(),
            GestureAction.PsButtonPressed(),
            GestureAction.Move(0, 0),
            GestureAction.VerticalScroll(0),
            GestureAction.HorizontalScroll(0),
        ];

        uint sent = mouse.ApplyActions(actions);

        Assert.Equal(0u, sent);
        Assert.Equal(0, fake.BatchCount);
        Assert.Empty(fake.RecordedInputs);
    }

    [Fact]
    public void NativeInput_CreateKeyboard_SetsExpectedTypeVirtualKeyScanCodeAndFlags()
    {
        NativeInput winDown = NativeInput.CreateKeyboard(0x5B, 0x5B, KeyboardEventFlags.ExtendedKey);
        NativeInput tabUp = NativeInput.CreateKeyboard(0x09, 0x0F, KeyboardEventFlags.KeyUp);

        Assert.Equal(KeyboardEventFlags.InputKeyboard, winDown.Type);
        Assert.Equal((ushort)0x5B, winDown.Union.Keyboard.VirtualKey);
        Assert.Equal((ushort)0x5B, winDown.Union.Keyboard.ScanCode);
        Assert.Equal(KeyboardEventFlags.ExtendedKey, winDown.Union.Keyboard.Flags);

        Assert.Equal(KeyboardEventFlags.InputKeyboard, tabUp.Type);
        Assert.Equal((ushort)0x09, tabUp.Union.Keyboard.VirtualKey);
        Assert.Equal((ushort)0x0F, tabUp.Union.Keyboard.ScanCode);
        Assert.Equal(KeyboardEventFlags.KeyUp, tabUp.Union.Keyboard.Flags);
    }

    [Fact]
    public void GestureEngineWiredToSendInputMouse_ReleasesHeldButtonOnResetAndPause()
    {
        var fake = new FakeMouseInputSender();
        var mouse = new SendInputMouse(fake);
        var engine = new GestureEngine(Settings.Default);
        Span<GestureAction> buffer = stackalloc GestureAction[GestureEngine.MaxActionsPerFrame];

        int downCount = engine.ProcessFrame(
            new TouchFrame(TimeSpan.Zero, new TouchPoint(true, 1, 1400, 500), TouchPoint.Inactive, TouchpadClick: true),
            buffer);
        mouse.ApplyActions(buffer.Slice(0, downCount));

        int resetCount = engine.Reset(buffer);
        mouse.ApplyActions(buffer.Slice(0, resetCount));

        Assert.Equal(2, fake.RecordedInputs.Count);
        Assert.Equal(MouseEventFlags.RightDown, fake.RecordedInputs[0].Union.Mouse.Flags);
        Assert.Equal(MouseEventFlags.RightUp, fake.RecordedInputs[1].Union.Mouse.Flags);
    }

    [Fact]
    public void ApplyActions_ZeroHeapAllocations_OverTenThousandCalls()
    {
        var noOp = new NoOpMouseInputSender();
        var mouse = new SendInputMouse(noOp);
        GestureAction[] actions =
        [
            GestureAction.Move(4, -3),
            GestureAction.VerticalScroll(-120),
        ];

        mouse.ApplyActions(actions);

        long before = GC.GetAllocatedBytesForCurrentThread();
        uint total = 0;

        for (int i = 0; i < 10_000; i++)
        {
            total += mouse.ApplyActions(actions);
        }

        long after = GC.GetAllocatedBytesForCurrentThread();

        Assert.Equal(20_000u, total);
        Assert.Equal(0L, after - before);
    }

    private sealed class FakeMouseInputSender : IMouseInputSender
    {
        public List<NativeInput> RecordedInputs { get; } = [];
        public int BatchCount { get; private set; }

        public uint Send(ReadOnlySpan<NativeInput> inputs)
        {
            BatchCount++;
            for (int i = 0; i < inputs.Length; i++)
            {
                RecordedInputs.Add(inputs[i]);
            }

            return (uint)inputs.Length;
        }
    }

    private sealed class NoOpMouseInputSender : IMouseInputSender
    {
        public uint Send(ReadOnlySpan<NativeInput> inputs) => (uint)inputs.Length;
    }
}
