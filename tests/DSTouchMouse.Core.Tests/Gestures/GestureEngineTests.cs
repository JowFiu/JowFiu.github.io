using DSTouchMouse.Core.Configuration;
using DSTouchMouse.Core.Gestures;
using DSTouchMouse.Core.Protocol;
using Xunit;

namespace DSTouchMouse.Core.Tests.Gestures;

public sealed class GestureEngineTests
{
    private static TimeSpan Ms(double milliseconds) => TimeSpan.FromMilliseconds(milliseconds);

    private static TouchPoint Finger(byte id, ushort x, ushort y) => new(true, id, x, y);

    [Theory]
    [InlineData(1.0, 100, 45)]
    [InlineData(0.2, 100, 9)]
    [InlineData(3.0, 100, 135)]
    public void OneFingerDrag_ScalesByBaseFactorAndSensitivity(double sensitivity, ushort deltaX, int expectedPixels)
    {
        var engine = new GestureEngine(Settings.Default with { Sensitivity = sensitivity });
        Span<GestureAction> actions = stackalloc GestureAction[GestureEngine.MaxActionsPerFrame];

        Assert.Equal(0, engine.ProcessFrame(new TouchFrame(Ms(0), Finger(1, 500, 500), TouchPoint.Inactive), actions));

        int count = engine.ProcessFrame(
            new TouchFrame(Ms(16), Finger(1, (ushort)(500 + deltaX), 500), TouchPoint.Inactive),
            actions);

        Assert.Equal(1, count);
        Assert.Equal(GestureAction.Move(expectedPixels, 0), actions[0]);
    }

    [Fact]
    public void OneFingerDrag_SubpixelAccumulator_PreservesFractionalPixels()
    {
        var engine = new GestureEngine(Settings.Default with { Sensitivity = 1.0 });
        Span<GestureAction> actions = stackalloc GestureAction[GestureEngine.MaxActionsPerFrame];

        engine.ProcessFrame(new TouchFrame(Ms(0), Finger(1, 500, 500), TouchPoint.Inactive), actions);

        // 2 units * 0.45 = 0.90 -> 0 pixels emitted, 0.90 accumulated
        int count1 = engine.ProcessFrame(new TouchFrame(Ms(8), Finger(1, 502, 500), TouchPoint.Inactive), actions);
        Assert.Equal(0, count1);

        // Another 2 units * 0.45 = 0.90 -> total 1.80 -> 1 pixel emitted, 0.80 left
        int count2 = engine.ProcessFrame(new TouchFrame(Ms(16), Finger(1, 504, 500), TouchPoint.Inactive), actions);
        Assert.Equal(1, count2);
        Assert.Equal(GestureAction.Move(1, 0), actions[0]);

        // Another 2 units * 0.45 = 0.90 -> total 1.70 -> 1 pixel emitted, 0.70 left
        int count3 = engine.ProcessFrame(new TouchFrame(Ms(24), Finger(1, 506, 500), TouchPoint.Inactive), actions);
        Assert.Equal(1, count3);
        Assert.Equal(GestureAction.Move(1, 0), actions[0]);
    }

    [Fact]
    public void OneFingerDrag_OptionalAcceleration_OffByDefaultAndCappedAtTwoTimes()
    {
        Span<GestureAction> actions = stackalloc GestureAction[GestureEngine.MaxActionsPerFrame];

        // Default Acceleration = 0.0 -> fast swipe has no extra boost
        var noAccelEngine = new GestureEngine(Settings.Default);
        noAccelEngine.ProcessFrame(new TouchFrame(Ms(0), Finger(1, 200, 500), TouchPoint.Inactive), actions);
        int noAccelCount = noAccelEngine.ProcessFrame(new TouchFrame(Ms(10), Finger(1, 300, 500), TouchPoint.Inactive), actions);
        Assert.Equal(1, noAccelCount);
        Assert.Equal(GestureAction.Move(45, 0), actions[0]);

        // Acceleration = 1.0 at speed = 800 units/s (40 units in 50 ms) -> factor = 1 + 1 * (800/800) = 2.0
        // 40 * 0.45 * 2.0 = 36 pixels
        var accelEngine = new GestureEngine(Settings.Default with { Acceleration = 1.0 });
        accelEngine.ProcessFrame(new TouchFrame(Ms(0), Finger(1, 200, 500), TouchPoint.Inactive), actions);
        int accelCount = accelEngine.ProcessFrame(new TouchFrame(Ms(50), Finger(1, 240, 500), TouchPoint.Inactive), actions);
        Assert.Equal(1, accelCount);
        Assert.Equal(GestureAction.Move(36, 0), actions[0]);

        // Very high speed: 100 units in 10 ms = 10,000 units/s -> ratio capped at 2.0 -> factor = 1 + 1 * 2 = 3.0
        // 100 * 0.45 * 3.0 = 135 pixels
        var capEngine = new GestureEngine(Settings.Default with { Acceleration = 1.0 });
        capEngine.ProcessFrame(new TouchFrame(Ms(0), Finger(1, 200, 500), TouchPoint.Inactive), actions);
        int capCount = capEngine.ProcessFrame(new TouchFrame(Ms(10), Finger(1, 300, 500), TouchPoint.Inactive), actions);
        Assert.Equal(1, capCount);
        Assert.Equal(GestureAction.Move(135, 0), actions[0]);
    }

    [Fact]
    public void JitterFilter_IgnoresDeltasSmallerThanTwoUnits()
    {
        var engine = new GestureEngine(Settings.Default with { Sensitivity = 3.0 });
        Span<GestureAction> actions = stackalloc GestureAction[GestureEngine.MaxActionsPerFrame];

        engine.ProcessFrame(new TouchFrame(Ms(0), Finger(1, 500, 500), TouchPoint.Inactive), actions);

        // 1 unit horizontal, 1 unit vertical (distance sqrt(2) < 2), and back to origin -> ignored
        Assert.Equal(0, engine.ProcessFrame(new TouchFrame(Ms(4), Finger(1, 501, 500), TouchPoint.Inactive), actions));
        Assert.Equal(0, engine.ProcessFrame(new TouchFrame(Ms(8), Finger(1, 501, 501), TouchPoint.Inactive), actions));
        Assert.Equal(0, engine.ProcessFrame(new TouchFrame(Ms(12), Finger(1, 500, 500), TouchPoint.Inactive), actions));
        Assert.Equal(0, engine.ProcessFrame(new TouchFrame(Ms(16), Finger(1, 499, 500), TouchPoint.Inactive), actions));

        // 2 units delta -> processed (2 * 0.45 * 3.0 = 2.7 -> Move(2, 0))
        int count = engine.ProcessFrame(new TouchFrame(Ms(20), Finger(1, 502, 500), TouchPoint.Inactive), actions);
        Assert.Equal(1, count);
        Assert.Equal(GestureAction.Move(2, 0), actions[0]);
    }

    [Fact]
    public void NewFingerOrTrackingIdChange_ResetsReferenceWithoutCursorJump()
    {
        var engine = new GestureEngine(Settings.Default);
        Span<GestureAction> actions = stackalloc GestureAction[GestureEngine.MaxActionsPerFrame];

        Assert.Equal(0, engine.ProcessFrame(new TouchFrame(Ms(0), Finger(1, 100, 100), TouchPoint.Inactive), actions));
        Assert.Equal(1, engine.ProcessFrame(new TouchFrame(Ms(10), Finger(1, 120, 100), TouchPoint.Inactive), actions));
        Assert.Equal(GestureAction.Move(9, 0), actions[0]);

        // Tracking ID changes to 2 far across touchpad -> zero jump
        Assert.Equal(0, engine.ProcessFrame(new TouchFrame(Ms(20), Finger(2, 1500, 900), TouchPoint.Inactive), actions));

        // Subsequent movement uses new reference (1500, 900)
        Assert.Equal(1, engine.ProcessFrame(new TouchFrame(Ms(30), Finger(2, 1520, 900), TouchPoint.Inactive), actions));
        Assert.Equal(GestureAction.Move(9, 0), actions[0]);
    }

    [Fact]
    public void TransitionTwoFingersToSingleTouch1_ResetsReferenceWithoutJump()
    {
        var engine = new GestureEngine(Settings.Default);
        Span<GestureAction> actions = stackalloc GestureAction[GestureEngine.MaxActionsPerFrame];

        engine.ProcessFrame(new TouchFrame(Ms(0), Finger(1, 300, 500), Finger(2, 1200, 500)), actions);
        engine.ProcessFrame(new TouchFrame(Ms(200), Finger(1, 300, 500), Finger(2, 1200, 500)), actions);

        // Touch0 lifts, only Touch1 remains active -> zero jump
        Assert.Equal(0, engine.ProcessFrame(new TouchFrame(Ms(220), TouchPoint.Inactive, Finger(2, 1200, 500)), actions));

        // Moving Touch1 moves cursor smoothly from 1200
        int count = engine.ProcessFrame(new TouchFrame(Ms(240), TouchPoint.Inactive, Finger(2, 1220, 500)), actions);
        Assert.Equal(1, count);
        Assert.Equal(GestureAction.Move(9, 0), actions[0]);
    }

    [Fact]
    public void QuickTap_Within180MsAndLessThan30Units_EmitsLeftClickImmediatelyOnRelease()
    {
        var engine = new GestureEngine(Settings.Default);
        Span<GestureAction> actions = stackalloc GestureAction[GestureEngine.MaxActionsPerFrame];

        Assert.Equal(0, engine.ProcessFrame(new TouchFrame(Ms(0), Finger(1, 500, 500), TouchPoint.Inactive), actions));
        engine.ProcessFrame(new TouchFrame(Ms(100), Finger(1, 515, 510), TouchPoint.Inactive), actions);

        int count = engine.ProcessFrame(new TouchFrame(Ms(180), TouchPoint.Inactive, TouchPoint.Inactive), actions);

        Assert.Equal(2, count);
        Assert.Equal(GestureAction.ButtonDown(MouseButton.Left), actions[0]);
        Assert.Equal(GestureAction.ButtonUp(MouseButton.Left), actions[1]);
    }

    [Fact]
    public void QuickTap_ExceedingDurationOrDistanceOrDisabled_DoesNotEmitClick()
    {
        Span<GestureAction> actions = stackalloc GestureAction[GestureEngine.MaxActionsPerFrame];

        // Duration > 180 ms
        var slowEngine = new GestureEngine(Settings.Default);
        slowEngine.ProcessFrame(new TouchFrame(Ms(0), Finger(1, 500, 500), TouchPoint.Inactive), actions);
        Assert.Equal(0, slowEngine.ProcessFrame(new TouchFrame(Ms(181), TouchPoint.Inactive, TouchPoint.Inactive), actions));

        // Distance == 30 units (must be < 30)
        var movedEngine = new GestureEngine(Settings.Default);
        movedEngine.ProcessFrame(new TouchFrame(Ms(0), Finger(1, 500, 500), TouchPoint.Inactive), actions);
        movedEngine.ProcessFrame(new TouchFrame(Ms(50), Finger(1, 530, 500), TouchPoint.Inactive), actions);
        Assert.Equal(0, movedEngine.ProcessFrame(new TouchFrame(Ms(100), TouchPoint.Inactive, TouchPoint.Inactive), actions));

        // TapToClick = false
        var disabledEngine = new GestureEngine(Settings.Default with { TapToClick = false });
        disabledEngine.ProcessFrame(new TouchFrame(Ms(0), Finger(1, 500, 500), TouchPoint.Inactive), actions);
        Assert.Equal(0, disabledEngine.ProcessFrame(new TouchFrame(Ms(60), TouchPoint.Inactive, TouchPoint.Inactive), actions));
    }

    [Fact]
    public void TwoFingerTap_WithinArrivalAndDurationAndDistance_EmitsRightClick()
    {
        var engine = new GestureEngine(Settings.Default);
        Span<GestureAction> actions = stackalloc GestureAction[GestureEngine.MaxActionsPerFrame];

        // First finger at 0 ms, second at 80 ms (<= 100 ms diff)
        Assert.Equal(0, engine.ProcessFrame(new TouchFrame(Ms(0), Finger(1, 500, 500), TouchPoint.Inactive), actions));
        Assert.Equal(0, engine.ProcessFrame(new TouchFrame(Ms(80), Finger(1, 505, 500), Finger(2, 700, 500)), actions));

        // Staggered release: first finger lifts at 140 ms, second at 170 ms (<= 180 ms)
        Assert.Equal(0, engine.ProcessFrame(new TouchFrame(Ms(140), TouchPoint.Inactive, Finger(2, 705, 500)), actions));
        int count = engine.ProcessFrame(new TouchFrame(Ms(170), TouchPoint.Inactive, TouchPoint.Inactive), actions);

        Assert.Equal(2, count);
        Assert.Equal(GestureAction.ButtonDown(MouseButton.Right), actions[0]);
        Assert.Equal(GestureAction.ButtonUp(MouseButton.Right), actions[1]);
    }

    [Fact]
    public void TwoFingerTap_WithMovementOrLateSecondFingerOrTooLong_DoesNotEmitRightClick()
    {
        Span<GestureAction> actions = stackalloc GestureAction[GestureEngine.MaxActionsPerFrame];

        // Two fingers moving > 30 units -> scroll / no right click
        var moveEngine = new GestureEngine(Settings.Default);
        moveEngine.ProcessFrame(new TouchFrame(Ms(0), Finger(1, 500, 500), Finger(2, 700, 500)), actions);
        moveEngine.ProcessFrame(new TouchFrame(Ms(40), Finger(1, 500, 540), Finger(2, 700, 540)), actions);
        Assert.Equal(0, moveEngine.ProcessFrame(new TouchFrame(Ms(90), TouchPoint.Inactive, TouchPoint.Inactive), actions));

        // Second finger arrives > 100 ms after first
        var lateArrivalEngine = new GestureEngine(Settings.Default);
        lateArrivalEngine.ProcessFrame(new TouchFrame(Ms(0), Finger(1, 500, 500), TouchPoint.Inactive), actions);
        lateArrivalEngine.ProcessFrame(new TouchFrame(Ms(101), Finger(1, 500, 500), Finger(2, 700, 500)), actions);
        Assert.Equal(0, lateArrivalEngine.ProcessFrame(new TouchFrame(Ms(150), TouchPoint.Inactive, TouchPoint.Inactive), actions));

        // Released after > 180 ms
        var slowEngine = new GestureEngine(Settings.Default);
        slowEngine.ProcessFrame(new TouchFrame(Ms(0), Finger(1, 500, 500), Finger(2, 700, 500)), actions);
        Assert.Equal(0, slowEngine.ProcessFrame(new TouchFrame(Ms(185), TouchPoint.Inactive, TouchPoint.Inactive), actions));
    }

    [Fact]
    public void PhysicalClickDuringTouch_NeverGeneratesExtraTapClick()
    {
        var engine = new GestureEngine(Settings.Default);
        Span<GestureAction> actions = stackalloc GestureAction[GestureEngine.MaxActionsPerFrame];

        // Touch down on left half
        Assert.Equal(0, engine.ProcessFrame(new TouchFrame(Ms(0), Finger(1, 400, 500), TouchPoint.Inactive), actions));

        // Press physical click -> emits Left ButtonDown
        int downCount = engine.ProcessFrame(
            new TouchFrame(Ms(30), Finger(1, 400, 500), TouchPoint.Inactive, TouchpadClick: true),
            actions);
        Assert.Equal(1, downCount);
        Assert.Equal(GestureAction.ButtonDown(MouseButton.Left), actions[0]);

        // Release physical click -> emits Left ButtonUp
        int upCount = engine.ProcessFrame(
            new TouchFrame(Ms(80), Finger(1, 400, 500), TouchPoint.Inactive, TouchpadClick: false),
            actions);
        Assert.Equal(1, upCount);
        Assert.Equal(GestureAction.ButtonUp(MouseButton.Left), actions[0]);

        // Lift finger within 180 ms -> MUST NOT emit a second tap click!
        int liftCount = engine.ProcessFrame(
            new TouchFrame(Ms(110), TouchPoint.Inactive, TouchPoint.Inactive),
            actions);
        Assert.Equal(0, liftCount);
    }

    [Fact]
    public void TapDrag_SecondContactWithin250Ms_TriggeredByHoldOver180Ms_HoldsLeftAndReleasesOnLift()
    {
        var engine = new GestureEngine(Settings.Default);
        Span<GestureAction> actions = stackalloc GestureAction[GestureEngine.MaxActionsPerFrame];

        // First quick tap -> Left click at t = 80 ms
        engine.ProcessFrame(new TouchFrame(Ms(0), Finger(1, 500, 500), TouchPoint.Inactive), actions);
        int tapCount = engine.ProcessFrame(new TouchFrame(Ms(80), TouchPoint.Inactive, TouchPoint.Inactive), actions);
        Assert.Equal(2, tapCount);

        // Second finger touches at t = 250 ms (170 ms after tap <= 250 ms)
        Assert.Equal(0, engine.ProcessFrame(new TouchFrame(Ms(250), Finger(2, 500, 500), TouchPoint.Inactive), actions));

        // Held for 181 ms -> activates TapDrag, emits Left ButtonDown
        int dragStartCount = engine.ProcessFrame(new TouchFrame(Ms(431), Finger(2, 500, 500), TouchPoint.Inactive), actions);
        Assert.Equal(1, dragStartCount);
        Assert.Equal(GestureAction.ButtonDown(MouseButton.Left), actions[0]);

        // Moving finger drags cursor while button stays held
        int moveCount = engine.ProcessFrame(new TouchFrame(Ms(450), Finger(2, 600, 500), TouchPoint.Inactive), actions);
        Assert.Equal(1, moveCount);
        Assert.Equal(GestureAction.Move(45, 0), actions[0]);

        // Lifting finger releases Left ButtonUp (and emits no extra click)
        int liftCount = engine.ProcessFrame(new TouchFrame(Ms(480), TouchPoint.Inactive, TouchPoint.Inactive), actions);
        Assert.Equal(1, liftCount);
        Assert.Equal(GestureAction.ButtonUp(MouseButton.Left), actions[0]);
        Assert.False(engine.IsAnyButtonHeld);
    }

    [Fact]
    public void TapDrag_SecondContactWithin250Ms_TriggeredByMovementOver30Units_EmitsButtonDownBeforeMove()
    {
        var engine = new GestureEngine(Settings.Default);
        Span<GestureAction> actions = stackalloc GestureAction[GestureEngine.MaxActionsPerFrame];

        // Tap 1
        engine.ProcessFrame(new TouchFrame(Ms(0), Finger(1, 500, 500), TouchPoint.Inactive), actions);
        engine.ProcessFrame(new TouchFrame(Ms(60), TouchPoint.Inactive, TouchPoint.Inactive), actions);

        // Second finger down within 250 ms
        Assert.Equal(0, engine.ProcessFrame(new TouchFrame(Ms(160), Finger(2, 500, 500), TouchPoint.Inactive), actions));

        // Moves 40 units (> 30) -> emits ButtonDown(Left) THEN Move(18, 0)
        int dragCount = engine.ProcessFrame(new TouchFrame(Ms(180), Finger(2, 540, 500), TouchPoint.Inactive), actions);
        Assert.Equal(2, dragCount);
        Assert.Equal(GestureAction.ButtonDown(MouseButton.Left), actions[0]);
        Assert.Equal(GestureAction.Move(18, 0), actions[1]);

        // Release finger -> ButtonUp(Left)
        int liftCount = engine.ProcessFrame(new TouchFrame(Ms(210), TouchPoint.Inactive, TouchPoint.Inactive), actions);
        Assert.Equal(1, liftCount);
        Assert.Equal(GestureAction.ButtonUp(MouseButton.Left), actions[0]);
    }

    [Fact]
    public void TapDrag_DisabledOrWindowExpiredAfter250Ms_DoesNotHoldButton()
    {
        Span<GestureAction> actions = stackalloc GestureAction[GestureEngine.MaxActionsPerFrame];

        // TapDrag = false
        var disabledEngine = new GestureEngine(Settings.Default with { TapDrag = false });
        disabledEngine.ProcessFrame(new TouchFrame(Ms(0), Finger(1, 500, 500), TouchPoint.Inactive), actions);
        disabledEngine.ProcessFrame(new TouchFrame(Ms(60), TouchPoint.Inactive, TouchPoint.Inactive), actions);
        disabledEngine.ProcessFrame(new TouchFrame(Ms(150), Finger(2, 500, 500), TouchPoint.Inactive), actions);
        int moveDisabled = disabledEngine.ProcessFrame(new TouchFrame(Ms(200), Finger(2, 560, 500), TouchPoint.Inactive), actions);
        Assert.Equal(1, moveDisabled);
        Assert.Equal(GestureActionKind.Move, actions[0].Kind);
        Assert.False(disabledEngine.IsAnyButtonHeld);

        // Window expired (> 250 ms after tap)
        var expiredEngine = new GestureEngine(Settings.Default with { TapDrag = true });
        expiredEngine.ProcessFrame(new TouchFrame(Ms(0), Finger(1, 500, 500), TouchPoint.Inactive), actions);
        expiredEngine.ProcessFrame(new TouchFrame(Ms(60), TouchPoint.Inactive, TouchPoint.Inactive), actions);
        expiredEngine.ProcessFrame(new TouchFrame(Ms(311), Finger(2, 500, 500), TouchPoint.Inactive), actions);
        int moveExpired = expiredEngine.ProcessFrame(new TouchFrame(Ms(350), Finger(2, 560, 500), TouchPoint.Inactive), actions);
        Assert.Equal(1, moveExpired);
        Assert.Equal(GestureActionKind.Move, actions[0].Kind);
        Assert.False(expiredEngine.IsAnyButtonHeld);
    }

    [Fact]
    public void PhysicalClickOnSameFrameAsTouch_NeverGeneratesExtraTapClick()
    {
        var engine = new GestureEngine(Settings.Default);
        Span<GestureAction> actions = stackalloc GestureAction[GestureEngine.MaxActionsPerFrame];

        int down = engine.ProcessFrame(
            new TouchFrame(Ms(0), Finger(1, 400, 500), TouchPoint.Inactive, TouchpadClick: true),
            actions);
        Assert.Equal(1, down);
        Assert.Equal(GestureAction.ButtonDown(MouseButton.Left), actions[0]);

        int up = engine.ProcessFrame(
            new TouchFrame(Ms(70), TouchPoint.Inactive, TouchPoint.Inactive, TouchpadClick: false),
            actions);
        Assert.Equal(1, up);
        Assert.Equal(GestureAction.ButtonUp(MouseButton.Left), actions[0]);
    }

    [Fact]
    public void TwoFingerTap_StaggeredLiftWithRemainingFingerMovingOver30Units_DoesNotEmitRightClick()
    {
        var engine = new GestureEngine(Settings.Default);
        Span<GestureAction> actions = stackalloc GestureAction[GestureEngine.MaxActionsPerFrame];

        engine.ProcessFrame(new TouchFrame(Ms(0), Finger(1, 500, 500), Finger(2, 700, 500)), actions);
        engine.ProcessFrame(new TouchFrame(Ms(60), TouchPoint.Inactive, Finger(2, 700, 500)), actions);
        engine.ProcessFrame(new TouchFrame(Ms(90), TouchPoint.Inactive, Finger(2, 745, 500)), actions);

        int liftCount = engine.ProcessFrame(new TouchFrame(Ms(120), TouchPoint.Inactive, TouchPoint.Inactive), actions);
        Assert.Equal(0, liftCount);
    }

    [Fact]
    public void DoubleClick_SecondQuickTapWithin250Ms_EmitsSecondLeftClick()
    {
        var engine = new GestureEngine(Settings.Default);
        Span<GestureAction> actions = stackalloc GestureAction[GestureEngine.MaxActionsPerFrame];

        // Tap 1
        engine.ProcessFrame(new TouchFrame(Ms(0), Finger(1, 500, 500), TouchPoint.Inactive), actions);
        int click1 = engine.ProcessFrame(new TouchFrame(Ms(70), TouchPoint.Inactive, TouchPoint.Inactive), actions);
        Assert.Equal(2, click1);
        Assert.Equal(GestureAction.ButtonDown(MouseButton.Left), actions[0]);
        Assert.Equal(GestureAction.ButtonUp(MouseButton.Left), actions[1]);

        // Tap 2 within 250 ms, released quickly (< 180 ms, < 30 units) -> normal double-click
        Assert.Equal(0, engine.ProcessFrame(new TouchFrame(Ms(170), Finger(2, 500, 500), TouchPoint.Inactive), actions));
        int click2 = engine.ProcessFrame(new TouchFrame(Ms(230), TouchPoint.Inactive, TouchPoint.Inactive), actions);
        Assert.Equal(2, click2);
        Assert.Equal(GestureAction.ButtonDown(MouseButton.Left), actions[0]);
        Assert.Equal(GestureAction.ButtonUp(MouseButton.Left), actions[1]);
        Assert.False(engine.IsAnyButtonHeld);
    }

    [Fact]
    public void PhysicalClickZone_LeftHalfRightHalf_AndDragAcrossCenterKeepsButton()
    {
        Span<GestureAction> actions = stackalloc GestureAction[GestureEngine.MaxActionsPerFrame];

        // RightClickZone = true -> X >= 960 is Right click, stays Right even if dragging into left half
        var engine = new GestureEngine(Settings.Default with { RightClickZone = true });
        int downRight = engine.ProcessFrame(
            new TouchFrame(Ms(0), Finger(1, 1200, 500), TouchPoint.Inactive, TouchpadClick: true),
            actions);
        Assert.Equal(1, downRight);
        Assert.Equal(GestureAction.ButtonDown(MouseButton.Right), actions[0]);

        // Drag into left half while holding click
        int dragCount = engine.ProcessFrame(
            new TouchFrame(Ms(20), Finger(1, 400, 500), TouchPoint.Inactive, TouchpadClick: true),
            actions);
        Assert.Equal(1, dragCount);
        Assert.Equal(GestureActionKind.Move, actions[0].Kind);

        // Release -> still releases Right button
        int upRight = engine.ProcessFrame(
            new TouchFrame(Ms(40), Finger(1, 400, 500), TouchPoint.Inactive, TouchpadClick: false),
            actions);
        Assert.Equal(1, upRight);
        Assert.Equal(GestureAction.ButtonUp(MouseButton.Right), actions[0]);

        // RightClickZone = false -> right half produces Left click
        var leftOnlyEngine = new GestureEngine(Settings.Default with { RightClickZone = false });
        int downLeft = leftOnlyEngine.ProcessFrame(
            new TouchFrame(Ms(0), Finger(1, 1500, 500), TouchPoint.Inactive, TouchpadClick: true),
            actions);
        Assert.Equal(1, downLeft);
        Assert.Equal(GestureAction.ButtonDown(MouseButton.Left), actions[0]);
    }

    [Fact]
    public void TwoFingerScroll_VerticalAndHorizontal_AccumulatorInvertAndNoCursorMove()
    {
        Span<GestureAction> actions = stackalloc GestureAction[GestureEngine.MaxActionsPerFrame];

        // Default ScrollSpeed = 1.0, ScrollInvert = false
        var engine = new GestureEngine(Settings.Default);
        engine.ProcessFrame(new TouchFrame(Ms(0), Finger(1, 500, 300), Finger(2, 700, 300)), actions);

        // 6 incremental steps of +10 Y = +60 touchpad units -> 120 wheel delta down (-120) on step 6, zero Move
        int totalVertical = 0;
        for (int step = 1; step <= 6; step++)
        {
            ushort y = (ushort)(300 + (step * 10));
            int count = engine.ProcessFrame(new TouchFrame(Ms(step * 10), Finger(1, 500, y), Finger(2, 700, y)), actions);
            for (int i = 0; i < count; i++)
            {
                Assert.NotEqual(GestureActionKind.Move, actions[i].Kind);
                if (actions[i].Kind == GestureActionKind.VerticalScroll)
                {
                    totalVertical += actions[i].WheelDelta;
                }
            }
        }

        Assert.Equal(-120, totalVertical);

        // Horizontal right +60 units -> +120 HWHEEL
        int horizCount = engine.ProcessFrame(new TouchFrame(Ms(80), Finger(1, 560, 360), Finger(2, 760, 360)), actions);
        Assert.Equal(1, horizCount);
        Assert.Equal(GestureAction.HorizontalScroll(120), actions[0]);

        // ScrollInvert = true flips both axes, ScrollSpeed = 2.0 doubles rate (30 units -> 120 wheel)
        var invertedEngine = new GestureEngine(Settings.Default with { ScrollInvert = true, ScrollSpeed = 2.0 });
        invertedEngine.ProcessFrame(new TouchFrame(Ms(0), Finger(1, 500, 300), Finger(2, 700, 300)), actions);

        int invCount = invertedEngine.ProcessFrame(new TouchFrame(Ms(16), Finger(1, 530, 330), Finger(2, 730, 330)), actions);
        Assert.Equal(2, invCount);
        Assert.Equal(GestureAction.VerticalScroll(120), actions[0]);
        Assert.Equal(GestureAction.HorizontalScroll(-120), actions[1]);
    }

    [Theory]
    [InlineData(ToggleCombo.MuteClick, true, false, true)]
    [InlineData(ToggleCombo.MuteClick, false, true, false)]
    [InlineData(ToggleCombo.PsClick, false, true, true)]
    [InlineData(ToggleCombo.PsClick, true, false, false)]
    [InlineData(ToggleCombo.Off, true, true, false)]
    public void ToggleCombo_AllThreeModes_WorkAndEmitNoMouseClickWhenTriggered(
        ToggleCombo combo,
        bool muteHeld,
        bool psHeld,
        bool shouldToggle)
    {
        var engine = new GestureEngine(Settings.Default with { ToggleCombo = combo });
        Span<GestureAction> actions = stackalloc GestureAction[GestureEngine.MaxActionsPerFrame];

        // Modifier held + TouchpadClick pressed (with finger resting on touchpad)
        int pressCount = engine.ProcessFrame(
            new TouchFrame(Ms(0), Finger(1, 400, 500), TouchPoint.Inactive, PsButton: psHeld, TouchpadClick: true, MuteButton: muteHeld),
            actions);

        if (shouldToggle)
        {
            Assert.Equal(1, pressCount);
            Assert.Equal(GestureAction.ToggleRequested(), actions[0]);

            // Release modifier before click, then release click and lift finger -> zero mouse clicks emitted
            Assert.Equal(0, engine.ProcessFrame(
                new TouchFrame(Ms(20), Finger(1, 400, 500), TouchPoint.Inactive, TouchpadClick: true),
                actions));
            Assert.Equal(0, engine.ProcessFrame(
                new TouchFrame(Ms(40), Finger(1, 400, 500), TouchPoint.Inactive, TouchpadClick: false),
                actions));
            Assert.Equal(0, engine.ProcessFrame(
                new TouchFrame(Ms(60), TouchPoint.Inactive, TouchPoint.Inactive),
                actions));
            Assert.False(engine.IsAnyButtonHeld);
        }
        else
        {
            Assert.Equal(1, pressCount);
            Assert.Equal(GestureAction.ButtonDown(MouseButton.Left), actions[0]);
        }
    }

    [Fact]
    public void PausedMode_AllowsToggleComboOnly_AndIgnoresRestingFingerAfterResumeUntilLifted()
    {
        var engine = new GestureEngine(Settings.Default with { ToggleCombo = ToggleCombo.MuteClick });
        Span<GestureAction> actions = stackalloc GestureAction[GestureEngine.MaxActionsPerFrame];

        engine.SetPaused(true, actions);

        // Moving or clicking while paused produces nothing
        Assert.Equal(0, engine.ProcessFrame(new TouchFrame(Ms(0), Finger(1, 500, 500), TouchPoint.Inactive), actions));
        Assert.Equal(0, engine.ProcessFrame(new TouchFrame(Ms(20), Finger(1, 700, 500), TouchPoint.Inactive, TouchpadClick: true), actions));
        Assert.Equal(0, engine.ProcessFrame(new TouchFrame(Ms(40), Finger(1, 700, 500), TouchPoint.Inactive, TouchpadClick: false), actions));

        // Toggle combo STILL works while paused
        int toggleCount = engine.ProcessFrame(
            new TouchFrame(Ms(60), Finger(1, 700, 500), TouchPoint.Inactive, TouchpadClick: true, MuteButton: true),
            actions);
        Assert.Equal(1, toggleCount);
        Assert.Equal(GestureAction.ToggleRequested(), actions[0]);

        // Release combo while keeping finger 1 resting on touchpad
        Assert.Equal(0, engine.ProcessFrame(new TouchFrame(Ms(80), Finger(1, 700, 500), TouchPoint.Inactive), actions));

        // Resume while finger 1 is STILL touching -> finger 1 must be ignored until lifted!
        Assert.Equal(0, engine.SetPaused(false, actions));
        Assert.Equal(0, engine.ProcessFrame(new TouchFrame(Ms(100), Finger(1, 900, 500), TouchPoint.Inactive), actions));
        Assert.Equal(0, engine.ProcessFrame(new TouchFrame(Ms(120), TouchPoint.Inactive, TouchPoint.Inactive), actions));

        // After lifting, a fresh touch works normally
        Assert.Equal(0, engine.ProcessFrame(new TouchFrame(Ms(140), Finger(2, 500, 500), TouchPoint.Inactive), actions));
        int moveCount = engine.ProcessFrame(new TouchFrame(Ms(160), Finger(2, 520, 500), TouchPoint.Inactive), actions);
        Assert.Equal(1, moveCount);
        Assert.Equal(GestureAction.Move(9, 0), actions[0]);
    }

    [Fact]
    public void NoStuckButtons_AfterResetDisconnectAndPause()
    {
        Span<GestureAction> actions = stackalloc GestureAction[GestureEngine.MaxActionsPerFrame];

        // 1. Reset while physical Right button is held
        var resetEngine = new GestureEngine(Settings.Default);
        resetEngine.ProcessFrame(new TouchFrame(Ms(0), Finger(1, 1400, 500), TouchPoint.Inactive, TouchpadClick: true), actions);
        Assert.True(resetEngine.IsAnyButtonHeld);

        int resetCount = resetEngine.Reset(actions);
        Assert.Equal(1, resetCount);
        Assert.Equal(GestureAction.ButtonUp(MouseButton.Right), actions[0]);
        Assert.False(resetEngine.IsAnyButtonHeld);
        Assert.Equal(0, resetEngine.Reset(actions));

        // 2. Disconnect (Reset) while TapDrag is active
        var tapDragEngine = new GestureEngine(Settings.Default);
        tapDragEngine.ProcessFrame(new TouchFrame(Ms(0), Finger(1, 500, 500), TouchPoint.Inactive), actions);
        tapDragEngine.ProcessFrame(new TouchFrame(Ms(60), TouchPoint.Inactive, TouchPoint.Inactive), actions);
        tapDragEngine.ProcessFrame(new TouchFrame(Ms(140), Finger(2, 500, 500), TouchPoint.Inactive), actions);
        tapDragEngine.ProcessFrame(new TouchFrame(Ms(160), Finger(2, 550, 500), TouchPoint.Inactive), actions);
        Assert.True(tapDragEngine.IsAnyButtonHeld);

        int disconnectCount = tapDragEngine.Reset(actions);
        Assert.Equal(1, disconnectCount);
        Assert.Equal(GestureAction.ButtonUp(MouseButton.Left), actions[0]);
        Assert.False(tapDragEngine.IsAnyButtonHeld);

        // 3. Pause via SetPaused while physical Left button is held
        var pauseEngine = new GestureEngine(Settings.Default);
        pauseEngine.ProcessFrame(new TouchFrame(Ms(0), Finger(1, 300, 500), TouchPoint.Inactive, TouchpadClick: true), actions);
        Assert.True(pauseEngine.IsAnyButtonHeld);

        int pauseCount = pauseEngine.SetPaused(true, actions);
        Assert.Equal(1, pauseCount);
        Assert.Equal(GestureAction.ButtonUp(MouseButton.Left), actions[0]);
        Assert.False(pauseEngine.IsAnyButtonHeld);

        // 4. Pause via Paused property setter releases button on next frame
        var propPauseEngine = new GestureEngine(Settings.Default);
        propPauseEngine.ProcessFrame(new TouchFrame(Ms(0), Finger(1, 300, 500), TouchPoint.Inactive, TouchpadClick: true), actions);
        propPauseEngine.Paused = true;

        int flushCount = propPauseEngine.ProcessFrame(
            new TouchFrame(Ms(10), Finger(1, 300, 500), TouchPoint.Inactive, TouchpadClick: true),
            actions);
        Assert.Equal(1, flushCount);
        Assert.Equal(GestureAction.ButtonUp(MouseButton.Left), actions[0]);
        Assert.False(propPauseEngine.IsAnyButtonHeld);
    }

    [Fact]
    public void VirtualKeyboardShortcut_StaggeredPressTriggersOnce_RequiresFullReleaseBeforeSecondToggle()
    {
        var engine = new GestureEngine(Settings.Default);
        Span<GestureAction> actions = stackalloc GestureAction[GestureEngine.MaxActionsPerFrame];

        // Staggered press: L1 -> L1+R1 -> L1+R1+Square -> all 4 (triggers open!)
        Assert.Equal(0, engine.ProcessFrame(new TouchFrame(Ms(0), TouchPoint.Inactive, TouchPoint.Inactive, L1Button: true), actions));
        Assert.Equal(0, engine.ProcessFrame(new TouchFrame(Ms(8), TouchPoint.Inactive, TouchPoint.Inactive, L1Button: true, R1Button: true), actions));
        Assert.Equal(0, engine.ProcessFrame(new TouchFrame(Ms(16), TouchPoint.Inactive, TouchPoint.Inactive, SquareButton: true, L1Button: true, R1Button: true), actions));

        int openCount = engine.ProcessFrame(
            new TouchFrame(Ms(24), TouchPoint.Inactive, TouchPoint.Inactive, SquareButton: true, CrossButton: true, L1Button: true, R1Button: true),
            actions);
        Assert.Equal(1, openCount);
        Assert.Equal(GestureAction.VirtualKeyboardToggleRequested(), actions[0]);

        // Holding all 4 buttons does not re-trigger
        Assert.Equal(0, engine.ProcessFrame(
            new TouchFrame(Ms(40), TouchPoint.Inactive, TouchPoint.Inactive, SquareButton: true, CrossButton: true, L1Button: true, R1Button: true),
            actions));

        // Partial release + bounce back to all 4 MUST NOT re-trigger
        Assert.Equal(0, engine.ProcessFrame(
            new TouchFrame(Ms(56), TouchPoint.Inactive, TouchPoint.Inactive, SquareButton: true, CrossButton: false, L1Button: true, R1Button: true),
            actions));
        Assert.Equal(0, engine.ProcessFrame(
            new TouchFrame(Ms(64), TouchPoint.Inactive, TouchPoint.Inactive, SquareButton: true, CrossButton: true, L1Button: true, R1Button: true),
            actions));

        // Partial release down to 1 button still does not re-arm
        Assert.Equal(0, engine.ProcessFrame(
            new TouchFrame(Ms(80), TouchPoint.Inactive, TouchPoint.Inactive, L1Button: true),
            actions));
        Assert.Equal(0, engine.ProcessFrame(
            new TouchFrame(Ms(88), TouchPoint.Inactive, TouchPoint.Inactive, SquareButton: true, CrossButton: true, L1Button: true, R1Button: true),
            actions));

        // Releasing ALL 4 buttons re-arms the shortcut
        Assert.Equal(0, engine.ProcessFrame(
            new TouchFrame(Ms(120), TouchPoint.Inactive, TouchPoint.Inactive),
            actions));

        // Pressing all 4 buttons again triggers toggle (close!)
        int closeCount = engine.ProcessFrame(
            new TouchFrame(Ms(200), TouchPoint.Inactive, TouchPoint.Inactive, SquareButton: true, CrossButton: true, L1Button: true, R1Button: true),
            actions);
        Assert.Equal(1, closeCount);
        Assert.Equal(GestureAction.VirtualKeyboardToggleRequested(), actions[0]);
        Assert.False(engine.IsAnyButtonHeld);
    }

    [Theory]
    [InlineData(true, true, true, false)]
    [InlineData(true, true, false, true)]
    [InlineData(true, false, true, true)]
    [InlineData(false, true, true, true)]
    public void VirtualKeyboardShortcut_MissingAnyOfTheFourButtons_NeverTriggers(
        bool square,
        bool cross,
        bool l1,
        bool r1)
    {
        var engine = new GestureEngine(Settings.Default);
        Span<GestureAction> actions = stackalloc GestureAction[GestureEngine.MaxActionsPerFrame];

        int count = engine.ProcessFrame(
            new TouchFrame(
                Ms(0),
                TouchPoint.Inactive,
                TouchPoint.Inactive,
                SquareButton: square,
                CrossButton: cross,
                L1Button: l1,
                R1Button: r1),
            actions);

        Assert.Equal(0, count);
    }

    [Fact]
    public void VirtualKeyboardShortcut_SuppressedWhenDisabledOrPaused_AndDoesNotFireOnUnpauseWhileHeld()
    {
        Span<GestureAction> actions = stackalloc GestureAction[GestureEngine.MaxActionsPerFrame];

        // Disabled via Settings
        var disabledEngine = new GestureEngine(Settings.Default with { VirtualKeyboardShortcut = false });
        Assert.Equal(0, disabledEngine.ProcessFrame(
            new TouchFrame(Ms(0), TouchPoint.Inactive, TouchPoint.Inactive, SquareButton: true, CrossButton: true, L1Button: true, R1Button: true),
            actions));

        // Suppressed while paused, AND staying held across unpause must NOT trigger until released
        var pausedEngine = new GestureEngine(Settings.Default);
        pausedEngine.SetPaused(true, actions);

        Assert.Equal(0, pausedEngine.ProcessFrame(
            new TouchFrame(Ms(0), TouchPoint.Inactive, TouchPoint.Inactive, SquareButton: true, CrossButton: true, L1Button: true, R1Button: true),
            actions));

        pausedEngine.SetPaused(false, actions);

        // Still held right after unpause -> latched, no trigger
        Assert.Equal(0, pausedEngine.ProcessFrame(
            new TouchFrame(Ms(20), TouchPoint.Inactive, TouchPoint.Inactive, SquareButton: true, CrossButton: true, L1Button: true, R1Button: true),
            actions));

        // Release all 4 -> re-armed
        Assert.Equal(0, pausedEngine.ProcessFrame(
            new TouchFrame(Ms(40), TouchPoint.Inactive, TouchPoint.Inactive),
            actions));

        // Fresh press now triggers cleanly
        int count = pausedEngine.ProcessFrame(
            new TouchFrame(Ms(60), TouchPoint.Inactive, TouchPoint.Inactive, SquareButton: true, CrossButton: true, L1Button: true, R1Button: true),
            actions);
        Assert.Equal(1, count);
        Assert.Equal(GestureAction.VirtualKeyboardToggleRequested(), actions[0]);
    }

    [Fact]
    public void PsButtonQuickTap_EmitsPsButtonPressedOnReleaseUpTo450Ms()
    {
        var engine = new GestureEngine(Settings.Default);
        Span<GestureAction> actions = stackalloc GestureAction[GestureEngine.MaxActionsPerFrame];

        // Press PS at 0 ms -> does not emit yet (waits for release to distinguish quick tap from hold)
        Assert.Equal(0, engine.ProcessFrame(
            new TouchFrame(Ms(0), TouchPoint.Inactive, TouchPoint.Inactive, PsButton: true),
            actions));

        // Still held at 120 ms -> no action
        Assert.Equal(0, engine.ProcessFrame(
            new TouchFrame(Ms(120), TouchPoint.Inactive, TouchPoint.Inactive, PsButton: true),
            actions));

        // Released at 200 ms -> emits PsButtonPressed
        int count = engine.ProcessFrame(
            new TouchFrame(Ms(200), TouchPoint.Inactive, TouchPoint.Inactive, PsButton: false),
            actions);
        Assert.Equal(1, count);
        Assert.Equal(GestureAction.PsButtonPressed(), actions[0]);

        // Exact boundary 450 ms -> still emits
        Assert.Equal(0, engine.ProcessFrame(
            new TouchFrame(Ms(1000), TouchPoint.Inactive, TouchPoint.Inactive, PsButton: true),
            actions));
        count = engine.ProcessFrame(
            new TouchFrame(Ms(1450), TouchPoint.Inactive, TouchPoint.Inactive, PsButton: false),
            actions);
        Assert.Equal(1, count);
        Assert.Equal(GestureAction.PsButtonPressed(), actions[0]);
    }

    [Fact]
    public void PsButtonLongHold_Over450MsOrControllerPowerOffHold_NeverTriggers()
    {
        var engine = new GestureEngine(Settings.Default);
        Span<GestureAction> actions = stackalloc GestureAction[GestureEngine.MaxActionsPerFrame];

        // Slightly over threshold (451 ms)
        Assert.Equal(0, engine.ProcessFrame(
            new TouchFrame(Ms(0), TouchPoint.Inactive, TouchPoint.Inactive, PsButton: true),
            actions));
        Assert.Equal(0, engine.ProcessFrame(
            new TouchFrame(Ms(451), TouchPoint.Inactive, TouchPoint.Inactive, PsButton: false),
            actions));

        // 10-second Bluetooth power-off hold
        Assert.Equal(0, engine.ProcessFrame(
            new TouchFrame(Ms(2000), TouchPoint.Inactive, TouchPoint.Inactive, PsButton: true),
            actions));
        Assert.Equal(0, engine.ProcessFrame(
            new TouchFrame(Ms(6000), TouchPoint.Inactive, TouchPoint.Inactive, PsButton: true),
            actions));
        Assert.Equal(0, engine.ProcessFrame(
            new TouchFrame(Ms(12000), TouchPoint.Inactive, TouchPoint.Inactive, PsButton: false),
            actions));
    }

    [Fact]
    public void PsButton_WhenUsedWithToggleComboPsClick_EmitsOnlyToggleRequested()
    {
        var engine = new GestureEngine(Settings.Default with { ToggleCombo = ToggleCombo.PsClick });
        Span<GestureAction> actions = stackalloc GestureAction[GestureEngine.MaxActionsPerFrame];

        // Hold PS
        Assert.Equal(0, engine.ProcessFrame(
            new TouchFrame(Ms(0), TouchPoint.Inactive, TouchPoint.Inactive, PsButton: true),
            actions));

        // Click touchpad while holding PS -> ToggleRequested
        int count = engine.ProcessFrame(
            new TouchFrame(Ms(80), TouchPoint.Inactive, TouchPoint.Inactive, TouchpadClick: true, PsButton: true),
            actions);
        Assert.Equal(1, count);
        Assert.Equal(GestureAction.ToggleRequested(), actions[0]);

        // Release both within 450 ms -> must NOT emit PsButtonPressed
        count = engine.ProcessFrame(
            new TouchFrame(Ms(160), TouchPoint.Inactive, TouchPoint.Inactive, TouchpadClick: false, PsButton: false),
            actions);
        Assert.Equal(0, count);
    }

    [Fact]
    public void PsButton_SuppressedWhenOffOrPausedOrHeldAcrossUnpause()
    {
        Span<GestureAction> actions = stackalloc GestureAction[GestureEngine.MaxActionsPerFrame];

        // Disabled via Settings
        var offEngine = new GestureEngine(Settings.Default with { PsButtonAction = PsButtonActionMode.Off });
        Assert.Equal(0, offEngine.ProcessFrame(
            new TouchFrame(Ms(0), TouchPoint.Inactive, TouchPoint.Inactive, PsButton: true),
            actions));
        Assert.Equal(0, offEngine.ProcessFrame(
            new TouchFrame(Ms(100), TouchPoint.Inactive, TouchPoint.Inactive, PsButton: false),
            actions));

        // Paused while pressing PS, then unpaused before release -> suppressed
        var pausedEngine = new GestureEngine(Settings.Default);
        pausedEngine.SetPaused(true, actions);

        Assert.Equal(0, pausedEngine.ProcessFrame(
            new TouchFrame(Ms(0), TouchPoint.Inactive, TouchPoint.Inactive, PsButton: true),
            actions));

        pausedEngine.SetPaused(false, actions);

        Assert.Equal(0, pausedEngine.ProcessFrame(
            new TouchFrame(Ms(100), TouchPoint.Inactive, TouchPoint.Inactive, PsButton: false),
            actions));

        // Fresh tap after unpause works cleanly
        Assert.Equal(0, pausedEngine.ProcessFrame(
            new TouchFrame(Ms(200), TouchPoint.Inactive, TouchPoint.Inactive, PsButton: true),
            actions));
        int count = pausedEngine.ProcessFrame(
            new TouchFrame(Ms(300), TouchPoint.Inactive, TouchPoint.Inactive, PsButton: false),
            actions);
        Assert.Equal(1, count);
        Assert.Equal(GestureAction.PsButtonPressed(), actions[0]);
    }

    [Fact]
    public void ProcessFrame_ZeroHeapAllocations_OverTenThousandFrames()
    {
        var engine = new GestureEngine(Settings.Default with { Acceleration = 0.5 });
        GestureAction[] buffer = new GestureAction[GestureEngine.MaxActionsPerFrame];

        // Warm up all code paths before measurement
        for (int i = 0; i < 50; i++)
        {
            RunVariedGestureCycle(engine, buffer, i * 100);
        }

        engine.Reset(buffer);

        long before = GC.GetAllocatedBytesForCurrentThread();
        int totalActions = 0;

        // 1,000 cycles x 10 frames/cycle = 10,000 frames
        for (int cycle = 0; cycle < 1_000; cycle++)
        {
            totalActions += RunVariedGestureCycle(engine, buffer, 100_000 + (cycle * 500));
        }

        long after = GC.GetAllocatedBytesForCurrentThread();

        Assert.True(totalActions > 0);
        Assert.Equal(0L, after - before);
    }

    private static int RunVariedGestureCycle(GestureEngine engine, Span<GestureAction> buffer, int baseMs)
    {
        int total = 0;
        byte id0 = (byte)((baseMs / 500) % 100);
        byte id1 = (byte)((id0 + 1) % 127);

        total += engine.ProcessFrame(new TouchFrame(Ms(baseMs), Finger(id0, 400, 400), TouchPoint.Inactive), buffer);
        total += engine.ProcessFrame(new TouchFrame(Ms(baseMs + 8), Finger(id0, 420, 410), TouchPoint.Inactive), buffer);
        total += engine.ProcessFrame(new TouchFrame(Ms(baseMs + 16), Finger(id0, 460, 420), TouchPoint.Inactive), buffer);
        total += engine.ProcessFrame(new TouchFrame(Ms(baseMs + 24), TouchPoint.Inactive, TouchPoint.Inactive, SquareButton: true, CrossButton: true, L1Button: true, R1Button: true), buffer);

        // Quick tap (and release chord) + quick PS button tap
        total += engine.ProcessFrame(new TouchFrame(Ms(baseMs + 32), Finger(id1, 500, 500), TouchPoint.Inactive, PsButton: true), buffer);
        total += engine.ProcessFrame(new TouchFrame(Ms(baseMs + 60), TouchPoint.Inactive, TouchPoint.Inactive, PsButton: false), buffer);

        // Two-finger scroll
        total += engine.ProcessFrame(new TouchFrame(Ms(baseMs + 350), Finger(id0, 500, 300), Finger(id1, 700, 300)), buffer);
        total += engine.ProcessFrame(new TouchFrame(Ms(baseMs + 366), Finger(id0, 500, 360), Finger(id1, 700, 360)), buffer);
        total += engine.ProcessFrame(new TouchFrame(Ms(baseMs + 382), Finger(id0, 560, 360), Finger(id1, 760, 360)), buffer);
        total += engine.ProcessFrame(new TouchFrame(Ms(baseMs + 400), TouchPoint.Inactive, TouchPoint.Inactive), buffer);

        return total;
    }
}
