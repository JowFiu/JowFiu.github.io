using DSTouchMouse.Core.Configuration;
using DSTouchMouse.Core.Protocol;

namespace DSTouchMouse.Core.Gestures;

public sealed class GestureEngine
{
    public const int MaxActionsPerFrame = 8;

    private const double BasePointerScale = 0.45;
    private const double AccelerationReferenceSpeed = 800.0;
    private const double MaxAccelerationSpeedRatio = 2.0;
    private const int JitterThresholdSquared = 2 * 2;

    private const int TapMaxDurationMs = 180;
    private const int TwoFingerArrivalMaxDiffMs = 100;
    private const int TapDragWindowMs = 250;
    private const int TapMovementThreshold = 30;
    private const int TapMovementThresholdSquared = TapMovementThreshold * TapMovementThreshold;

    private const double ScrollUnitsPerWheelDelta = 60.0;
    private const int WheelDeltaStep = 120;
    private const int PsTapMaxDurationMs = 450;

    private Settings _settings;
    private bool _paused;
    private bool _pendingPauseRelease;

    // Emitted button state (authoritative guard against stuck or duplicate buttons)
    private bool _emittedLeftDown;
    private bool _emittedRightDown;

    // Physical click tracking
    private bool _prevTouchpadClick;
    private bool _hasPhysicalHeldButton;
    private MouseButton _physicalHeldButton;
    private bool _suppressPhysicalClickUntilRelease;

    // Last observed raw touches (tracked even while paused for safe unpause)
    private bool _lastRawTouch0Active;
    private byte _lastRawTouch0Id;
    private bool _lastRawTouch1Active;
    private byte _lastRawTouch1Id;

    // Touches already down when unpausing (ignored until lifted)
    private bool _ignoreTouch0UntilLift;
    private byte _ignoredTouch0Id;
    private bool _ignoreTouch1UntilLift;
    private byte _ignoredTouch1Id;

    // Virtual keyboard shortcut tracking (R1 + L1 + Square + Cross)
    private bool _lastRawVirtualKeyboardChordHeld;
    private bool _virtualKeyboardComboLatched;

    // PS button quick-tap tracking (suppresses long holds and combos)
    private bool _psDown;
    private TimeSpan _psDownTime;
    private bool _psSuppressed;

    // Active touch-cycle state
    private bool _cycleActive;
    private bool _hadTwoFingersInCycle;
    private bool _physicalClickInCycle;
    private bool _toggleInCycle;
    private bool _scrolledInCycle;
    private bool _twoFingerTapEligible;
    private bool _twoFingerExceededMovement;
    private TimeSpan _firstFingerDownTime;

    // 1-finger cursor reference & subpixel accumulator
    private bool _hasSingleRef;
    private byte _singleRefId;
    private ushort _singleRefX;
    private ushort _singleRefY;
    private TimeSpan _singleRefTimestamp;
    private double _subpixelX;
    private double _subpixelY;

    // 1-finger tap tracking
    private bool _hasSingleStart;
    private byte _singleStartId;
    private ushort _singleStartX;
    private ushort _singleStartY;
    private TimeSpan _singleStartTime;
    private int _singleMaxDistSq;

    // 2-finger scroll reference & tap start tracking
    private bool _hasTwoFingerRef;
    private byte _twoRef0Id;
    private ushort _twoRef0X;
    private ushort _twoRef0Y;
    private byte _twoRef1Id;
    private ushort _twoRef1X;
    private ushort _twoRef1Y;

    private bool _hasTwoStart;
    private byte _twoStart0Id;
    private ushort _twoStart0X;
    private ushort _twoStart0Y;
    private byte _twoStart1Id;
    private ushort _twoStart1X;
    private ushort _twoStart1Y;

    private double _scrollAccumX;
    private double _scrollAccumY;

    // TapDrag tracking
    private bool _hasTapDragWindow;
    private TimeSpan _lastTapClickTime;
    private bool _tapDragCandidate;
    private bool _tapDragActive;

    public GestureEngine(Settings? settings = null)
    {
        _settings = (settings ?? Settings.Default).Normalize();
    }

    public Settings Settings => _settings;

    public bool Paused
    {
        get => _paused;
        set
        {
            if (_paused == value)
            {
                return;
            }

            _paused = value;
            if (value)
            {
                _pendingPauseRelease = true;
            }
            else
            {
                _pendingPauseRelease = false;
                ArmIgnoreCurrentTouchesOnResume();
            }
        }
    }

    public bool IsAnyButtonHeld => _emittedLeftDown || _emittedRightDown;

    public void UpdateSettings(Settings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        _settings = settings.Normalize();
    }

    public int SetPaused(bool paused, Span<GestureAction> output)
    {
        if (_paused == paused)
        {
            return 0;
        }

        _paused = paused;
        int count = 0;

        if (paused)
        {
            _pendingPauseRelease = false;
            ReleaseAllButtons(output, ref count);
            ClearGestureAndTapState();
            _hasPhysicalHeldButton = false;
            _suppressPhysicalClickUntilRelease = false;
            if (_psDown)
            {
                _psSuppressed = true;
            }
        }
        else
        {
            _pendingPauseRelease = false;
            ArmIgnoreCurrentTouchesOnResume();
        }

        return count;
    }

    public int Reset(Span<GestureAction> output)
    {
        int count = 0;
        ReleaseAllButtons(output, ref count);
        ClearGestureAndTapState();

        _pendingPauseRelease = false;
        _prevTouchpadClick = false;
        _hasPhysicalHeldButton = false;
        _suppressPhysicalClickUntilRelease = false;

        _lastRawTouch0Active = false;
        _lastRawTouch0Id = 0;
        _lastRawTouch1Active = false;
        _lastRawTouch1Id = 0;

        _ignoreTouch0UntilLift = false;
        _ignoredTouch0Id = 0;
        _ignoreTouch1UntilLift = false;
        _ignoredTouch1Id = 0;

        _lastRawVirtualKeyboardChordHeld = false;
        _virtualKeyboardComboLatched = false;

        _psDown = false;
        _psDownTime = TimeSpan.Zero;
        _psSuppressed = false;

        return count;
    }

    public int ProcessFrame(in TouchFrame frame, Span<GestureAction> output)
    {
        int count = 0;

        // Track raw touch and chord state on every frame so unpausing knows what was already held.
        _lastRawTouch0Active = frame.Touch0.IsActive;
        _lastRawTouch0Id = frame.Touch0.TrackingId;
        _lastRawTouch1Active = frame.Touch1.IsActive;
        _lastRawTouch1Id = frame.Touch1.TrackingId;

        bool vkAllHeld = frame.L1Button && frame.R1Button && frame.SquareButton && frame.CrossButton;
        bool vkAnyHeld = frame.L1Button || frame.R1Button || frame.SquareButton || frame.CrossButton;
        _lastRawVirtualKeyboardChordHeld = vkAllHeld;
        if (!vkAnyHeld)
        {
            _virtualKeyboardComboLatched = false;
        }

        bool clickPressedNow = frame.TouchpadClick;
        bool clickRisingEdge = clickPressedNow && !_prevTouchpadClick;
        bool clickFallingEdge = !clickPressedNow && _prevTouchpadClick;
        _prevTouchpadClick = clickPressedNow;

        if (_pendingPauseRelease)
        {
            _pendingPauseRelease = false;
            ReleaseAllButtons(output, ref count);
            ClearGestureAndTapState();
            _hasPhysicalHeldButton = false;
            _suppressPhysicalClickUntilRelease = false;
            if (_psDown)
            {
                _psSuppressed = true;
            }
        }

        bool psRisingEdge = frame.PsButton && !_psDown;
        bool psFallingEdge = !frame.PsButton && _psDown;
        bool emitPsButtonPressed = false;

        if (psRisingEdge)
        {
            _psDown = true;
            _psDownTime = frame.Timestamp;
            _psSuppressed = _paused || clickPressedNow || vkAllHeld;
        }
        else if (frame.PsButton && _psDown)
        {
            if (_paused || clickPressedNow || vkAllHeld ||
                (frame.Timestamp - _psDownTime).TotalMilliseconds > PsTapMaxDurationMs)
            {
                _psSuppressed = true;
            }
        }
        else if (psFallingEdge)
        {
            double heldMs = (frame.Timestamp - _psDownTime).TotalMilliseconds;
            bool wasSuppressed = _psSuppressed;
            _psDown = false;
            _psSuppressed = false;

            if (!wasSuppressed &&
                !_paused &&
                _settings.PsButtonAction != PsButtonActionMode.Off &&
                heldMs >= 0 &&
                heldMs <= PsTapMaxDurationMs)
            {
                emitPsButtonPressed = true;
            }
        }

        // Toggle combo works even while Paused == true, and suppresses physical click / tap.
        if (clickRisingEdge && IsToggleModifierHeld(in frame))
        {
            Emit(output, ref count, GestureAction.ToggleRequested());
            _suppressPhysicalClickUntilRelease = true;
            _hasTapDragWindow = false;
            _tapDragCandidate = false;
            if (_psDown)
            {
                _psSuppressed = true;
            }

            if (_cycleActive)
            {
                _toggleInCycle = true;
            }

            if (frame.Touch0.IsActive)
            {
                _ignoreTouch0UntilLift = true;
                _ignoredTouch0Id = frame.Touch0.TrackingId;
            }

            if (frame.Touch1.IsActive)
            {
                _ignoreTouch1UntilLift = true;
                _ignoredTouch1Id = frame.Touch1.TrackingId;
            }

            return count;
        }

        if (_paused)
        {
            if (clickFallingEdge)
            {
                _suppressPhysicalClickUntilRelease = false;
            }

            return count;
        }

        if (vkAllHeld && !_virtualKeyboardComboLatched)
        {
            _virtualKeyboardComboLatched = true;
            if (_settings.VirtualKeyboardShortcut)
            {
                Emit(output, ref count, GestureAction.VirtualKeyboardToggleRequested());
            }
        }

        if (emitPsButtonPressed)
        {
            Emit(output, ref count, GestureAction.PsButtonPressed());
        }

        // Filter out fingers that were already resting on the touchpad when unpausing.
        TouchPoint touch0 = FilterResumedTouch(frame.Touch0, ref _ignoreTouch0UntilLift, _ignoredTouch0Id);
        TouchPoint touch1 = FilterResumedTouch(frame.Touch1, ref _ignoreTouch1UntilLift, _ignoredTouch1Id);

        int activeCount = (touch0.IsActive ? 1 : 0) + (touch1.IsActive ? 1 : 0);

        // Handle physical touchpad click transitions (unless suppressed by toggle combo or resume).
        if (clickPressedNow && !_suppressPhysicalClickUntilRelease)
        {
            if (clickRisingEdge)
            {
                if (_cycleActive || activeCount > 0)
                {
                    _physicalClickInCycle = true;
                }

                _tapDragCandidate = false;
                MouseButton button = DeterminePhysicalClickButton(touch0, touch1);
                _hasPhysicalHeldButton = true;
                _physicalHeldButton = button;
                EmitButtonDownIfNeeded(button, output, ref count);
            }
            else if (activeCount > 0)
            {
                _physicalClickInCycle = true;
            }
        }
        else if (clickFallingEdge)
        {
            if (_suppressPhysicalClickUntilRelease)
            {
                _suppressPhysicalClickUntilRelease = false;
            }
            else if (_hasPhysicalHeldButton)
            {
                MouseButton released = _physicalHeldButton;
                _hasPhysicalHeldButton = false;
                EmitButtonUpIfNotNeeded(released, output, ref count);
            }
        }

        // Process touch gestures (0, 1, or 2 active fingers).
        if (activeCount == 0)
        {
            HandleNoTouches(frame.Timestamp, output, ref count);
        }
        else if (activeCount == 1)
        {
            TouchPoint single = touch0.IsActive ? touch0 : touch1;
            HandleSingleTouch(frame.Timestamp, single, clickPressedNow && !_suppressPhysicalClickUntilRelease, output, ref count);
        }
        else
        {
            HandleTwoTouches(frame.Timestamp, touch0, touch1, clickPressedNow && !_suppressPhysicalClickUntilRelease, output, ref count);
        }

        return count;
    }

    private void HandleNoTouches(TimeSpan timestamp, Span<GestureAction> output, ref int count)
    {
        if (!_cycleActive)
        {
            return;
        }

        bool suppressTap = _physicalClickInCycle || _toggleInCycle;

        if (_tapDragActive)
        {
            _tapDragActive = false;
            EmitButtonUpIfNotNeeded(MouseButton.Left, output, ref count);
            _hasTapDragWindow = false;
        }
        else if (!suppressTap && _settings.TapToClick)
        {
            if (_hadTwoFingersInCycle)
            {
                double elapsedMs = (timestamp - _firstFingerDownTime).TotalMilliseconds;
                if (_twoFingerTapEligible &&
                    !_twoFingerExceededMovement &&
                    !_scrolledInCycle &&
                    elapsedMs >= 0 &&
                    elapsedMs <= TapMaxDurationMs)
                {
                    EmitTapClick(MouseButton.Right, output, ref count);
                }

                _hasTapDragWindow = false;
            }
            else if (_hasSingleStart)
            {
                double elapsedMs = (timestamp - _singleStartTime).TotalMilliseconds;
                if (elapsedMs >= 0 &&
                    elapsedMs <= TapMaxDurationMs &&
                    _singleMaxDistSq < TapMovementThresholdSquared)
                {
                    EmitTapClick(MouseButton.Left, output, ref count);
                    if (_settings.TapDrag)
                    {
                        _hasTapDragWindow = true;
                        _lastTapClickTime = timestamp;
                    }
                    else
                    {
                        _hasTapDragWindow = false;
                    }
                }
                else
                {
                    _hasTapDragWindow = false;
                }
            }
        }
        else
        {
            _hasTapDragWindow = false;
        }

        ClearActiveCycleState();
    }

    private void HandleSingleTouch(
        TimeSpan timestamp,
        TouchPoint finger,
        bool physicalClickActive,
        Span<GestureAction> output,
        ref int count)
    {
        if (!_cycleActive)
        {
            _cycleActive = true;
            _hadTwoFingersInCycle = false;
            _physicalClickInCycle = physicalClickActive;
            _toggleInCycle = false;
            _scrolledInCycle = false;
            _twoFingerTapEligible = false;
            _twoFingerExceededMovement = false;
            _firstFingerDownTime = timestamp;

            StartSingleFingerTracking(timestamp, finger);

            if (!physicalClickActive &&
                _settings.TapToClick &&
                _settings.TapDrag &&
                _hasTapDragWindow)
            {
                double sinceTapMs = (timestamp - _lastTapClickTime).TotalMilliseconds;
                _hasTapDragWindow = false;
                _tapDragCandidate = sinceTapMs >= 0 && sinceTapMs <= TapDragWindowMs;
            }
            else
            {
                _hasTapDragWindow = false;
                _tapDragCandidate = false;
            }

            return;
        }

        if (physicalClickActive)
        {
            _physicalClickInCycle = true;
            _tapDragCandidate = false;
        }

        // Transitioning back from 2 fingers to 1 finger: reset reference so cursor never jumps.
        if (_hasTwoFingerRef)
        {
            _hasTwoFingerRef = false;
            _scrollAccumX = 0;
            _scrollAccumY = 0;
            UpdateTwoFingerSingleRemainingDisplacement(finger);
            ResetSingleReference(timestamp, finger);
            return;
        }

        // Different tracking ID while single finger active: new finger touched down -> zero reference.
        if (!_hasSingleRef || _singleRefId != finger.TrackingId)
        {
            if (_tapDragActive)
            {
                _tapDragActive = false;
                EmitButtonUpIfNotNeeded(MouseButton.Left, output, ref count);
            }

            _tapDragCandidate = false;
            StartSingleFingerTracking(timestamp, finger);
            return;
        }

        if (_hadTwoFingersInCycle && _twoFingerTapEligible && !_twoFingerExceededMovement)
        {
            UpdateTwoFingerSingleRemainingDisplacement(finger);
            if (!_twoFingerExceededMovement &&
                (timestamp - _firstFingerDownTime).TotalMilliseconds <= TapMaxDurationMs)
            {
                return;
            }
        }

        // Update maximum displacement from start of single-finger touch.
        if (_hasSingleStart && _singleStartId == finger.TrackingId)
        {
            int startDx = finger.X - _singleStartX;
            int startDy = finger.Y - _singleStartY;
            int startDistSq = (startDx * startDx) + (startDy * startDy);
            if (startDistSq > _singleMaxDistSq)
            {
                _singleMaxDistSq = startDistSq;
            }
        }

        // Check TapDrag activation BEFORE emitting cursor movement so ButtonDown precedes Move.
        if (_tapDragCandidate)
        {
            double heldMs = (timestamp - _singleStartTime).TotalMilliseconds;
            bool exceededTime = heldMs > TapMaxDurationMs;
            bool exceededDistance = _singleMaxDistSq > TapMovementThresholdSquared;

            if (exceededTime || exceededDistance)
            {
                _tapDragCandidate = false;
                _tapDragActive = true;
                EmitButtonDownIfNeeded(MouseButton.Left, output, ref count);
            }
            else
            {
                // Keep cursor steady while awaiting quick double-tap vs TapDrag decision.
                return;
            }
        }

        int dx = finger.X - _singleRefX;
        int dy = finger.Y - _singleRefY;
        int deltaDistSq = (dx * dx) + (dy * dy);

        // Jitter filter: ignore deltas smaller than 2 touchpad units.
        if (deltaDistSq < JitterThresholdSquared)
        {
            return;
        }

        double dtSeconds = (timestamp - _singleRefTimestamp).TotalSeconds;
        double accelFactor = 1.0;

        if (_settings.Acceleration > 0.0 && dtSeconds > 0.0)
        {
            double speedUnitsPerSec = Math.Sqrt(deltaDistSq) / dtSeconds;
            double speedRatio = Math.Min(speedUnitsPerSec / AccelerationReferenceSpeed, MaxAccelerationSpeedRatio);
            accelFactor = 1.0 + (_settings.Acceleration * speedRatio);
        }

        double scale = BasePointerScale * _settings.Sensitivity * accelFactor;
        _subpixelX += dx * scale;
        _subpixelY += dy * scale;

        int moveX = (int)Math.Truncate(_subpixelX);
        int moveY = (int)Math.Truncate(_subpixelY);
        _subpixelX -= moveX;
        _subpixelY -= moveY;

        _singleRefX = finger.X;
        _singleRefY = finger.Y;
        _singleRefTimestamp = timestamp;

        if (moveX != 0 || moveY != 0)
        {
            Emit(output, ref count, GestureAction.Move(moveX, moveY));
        }
    }

    private void HandleTwoTouches(
        TimeSpan timestamp,
        TouchPoint touch0,
        TouchPoint touch1,
        bool physicalClickActive,
        Span<GestureAction> output,
        ref int count)
    {
        if (!_cycleActive)
        {
            _cycleActive = true;
            _hadTwoFingersInCycle = true;
            _physicalClickInCycle = physicalClickActive;
            _toggleInCycle = false;
            _scrolledInCycle = false;
            _firstFingerDownTime = timestamp;
            _twoFingerTapEligible = true;
            _twoFingerExceededMovement = false;
            _hasTapDragWindow = false;
            _tapDragCandidate = false;

            StartTwoFingerTracking(touch0, touch1, preserveFirstStartFromSingle: false);
            return;
        }

        if (physicalClickActive)
        {
            _physicalClickInCycle = true;
        }

        if (_tapDragCandidate)
        {
            _tapDragCandidate = false;
        }

        if (_tapDragActive)
        {
            _tapDragActive = false;
            EmitButtonUpIfNotNeeded(MouseButton.Left, output, ref count);
        }

        // Transitioning from 1 finger to 2 fingers within the same cycle.
        if (!_hasTwoFingerRef)
        {
            bool firstTimeEnteringTwoFingers = !_hadTwoFingersInCycle;
            _hadTwoFingersInCycle = true;
            _hasSingleRef = false;
            _subpixelX = 0;
            _subpixelY = 0;

            if (firstTimeEnteringTwoFingers)
            {
                double arrivalDiffMs = (timestamp - _firstFingerDownTime).TotalMilliseconds;
                _twoFingerTapEligible = arrivalDiffMs >= 0 && arrivalDiffMs <= TwoFingerArrivalMaxDiffMs;
                _twoFingerExceededMovement = _singleMaxDistSq > TapMovementThresholdSquared;
            }
            else
            {
                _twoFingerTapEligible = false;
            }

            StartTwoFingerTracking(touch0, touch1, preserveFirstStartFromSingle: firstTimeEnteringTwoFingers);
            return;
        }

        // Update 2-finger tap displacement check.
        if (_hasTwoStart)
        {
            if (touch0.TrackingId != _twoStart0Id || touch1.TrackingId != _twoStart1Id)
            {
                _twoFingerTapEligible = false;
            }
            else if (!_twoFingerExceededMovement)
            {
                int dist0Sq = DistanceSquared(touch0.X, touch0.Y, _twoStart0X, _twoStart0Y);
                int dist1Sq = DistanceSquared(touch1.X, touch1.Y, _twoStart1X, _twoStart1Y);
                if (dist0Sq > TapMovementThresholdSquared || dist1Sq > TapMovementThresholdSquared)
                {
                    _twoFingerExceededMovement = true;
                }
            }
        }

        // If either finger changed tracking ID, zero its reference to avoid jumps.
        int dx0 = 0;
        int dy0 = 0;
        if (touch0.TrackingId == _twoRef0Id)
        {
            dx0 = touch0.X - _twoRef0X;
            dy0 = touch0.Y - _twoRef0Y;
        }

        int dx1 = 0;
        int dy1 = 0;
        if (touch1.TrackingId == _twoRef1Id)
        {
            dx1 = touch1.X - _twoRef1X;
            dy1 = touch1.Y - _twoRef1Y;
        }

        _twoRef0Id = touch0.TrackingId;
        _twoRef0X = touch0.X;
        _twoRef0Y = touch0.Y;
        _twoRef1Id = touch1.TrackingId;
        _twoRef1X = touch1.X;
        _twoRef1Y = touch1.Y;

        double avgDx = (dx0 + dx1) * 0.5;
        double avgDy = (dy0 + dy1) * 0.5;

        double wheelPerTouchUnit = (WheelDeltaStep / ScrollUnitsPerWheelDelta) * _settings.ScrollSpeed;
        double verticalSign = _settings.ScrollInvert ? 1.0 : -1.0;
        double horizontalSign = _settings.ScrollInvert ? -1.0 : 1.0;

        _scrollAccumY += avgDy * verticalSign * wheelPerTouchUnit;
        _scrollAccumX += avgDx * horizontalSign * wheelPerTouchUnit;

        int verticalSteps = (int)(_scrollAccumY / WheelDeltaStep);
        if (verticalSteps != 0)
        {
            int wheelDeltaY = verticalSteps * WheelDeltaStep;
            _scrollAccumY -= wheelDeltaY;
            _scrolledInCycle = true;
            Emit(output, ref count, GestureAction.VerticalScroll(wheelDeltaY));
        }

        int horizontalSteps = (int)(_scrollAccumX / WheelDeltaStep);
        if (horizontalSteps != 0)
        {
            int wheelDeltaX = horizontalSteps * WheelDeltaStep;
            _scrollAccumX -= wheelDeltaX;
            _scrolledInCycle = true;
            Emit(output, ref count, GestureAction.HorizontalScroll(wheelDeltaX));
        }
    }

    private void StartSingleFingerTracking(TimeSpan timestamp, TouchPoint finger)
    {
        _hasSingleStart = true;
        _singleStartId = finger.TrackingId;
        _singleStartX = finger.X;
        _singleStartY = finger.Y;
        _singleStartTime = timestamp;
        _singleMaxDistSq = 0;

        ResetSingleReference(timestamp, finger);
    }

    private void ResetSingleReference(TimeSpan timestamp, TouchPoint finger)
    {
        _hasSingleRef = true;
        _singleRefId = finger.TrackingId;
        _singleRefX = finger.X;
        _singleRefY = finger.Y;
        _singleRefTimestamp = timestamp;
        _subpixelX = 0;
        _subpixelY = 0;
    }

    private void StartTwoFingerTracking(TouchPoint touch0, TouchPoint touch1, bool preserveFirstStartFromSingle)
    {
        _hasTwoFingerRef = true;
        _twoRef0Id = touch0.TrackingId;
        _twoRef0X = touch0.X;
        _twoRef0Y = touch0.Y;
        _twoRef1Id = touch1.TrackingId;
        _twoRef1X = touch1.X;
        _twoRef1Y = touch1.Y;

        _hasTwoStart = true;
        _twoStart0Id = touch0.TrackingId;
        _twoStart1Id = touch1.TrackingId;

        if (preserveFirstStartFromSingle && _hasSingleStart && _singleStartId == touch0.TrackingId)
        {
            _twoStart0X = _singleStartX;
            _twoStart0Y = _singleStartY;
            _twoStart1X = touch1.X;
            _twoStart1Y = touch1.Y;
        }
        else if (preserveFirstStartFromSingle && _hasSingleStart && _singleStartId == touch1.TrackingId)
        {
            _twoStart0X = touch0.X;
            _twoStart0Y = touch0.Y;
            _twoStart1X = _singleStartX;
            _twoStart1Y = _singleStartY;
        }
        else
        {
            _twoStart0X = touch0.X;
            _twoStart0Y = touch0.Y;
            _twoStart1X = touch1.X;
            _twoStart1Y = touch1.Y;
        }

        _scrollAccumX = 0;
        _scrollAccumY = 0;
    }

    private void ArmIgnoreCurrentTouchesOnResume()
    {
        ClearGestureAndTapState();
        _hasPhysicalHeldButton = false;

        if (_lastRawTouch0Active)
        {
            _ignoreTouch0UntilLift = true;
            _ignoredTouch0Id = _lastRawTouch0Id;
        }
        else
        {
            _ignoreTouch0UntilLift = false;
        }

        if (_lastRawTouch1Active)
        {
            _ignoreTouch1UntilLift = true;
            _ignoredTouch1Id = _lastRawTouch1Id;
        }
        else
        {
            _ignoreTouch1UntilLift = false;
        }

        _suppressPhysicalClickUntilRelease = _prevTouchpadClick;
        _virtualKeyboardComboLatched = _lastRawVirtualKeyboardChordHeld;
        if (_psDown)
        {
            _psSuppressed = true;
        }
    }

    private static TouchPoint FilterResumedTouch(TouchPoint touch, ref bool ignoreUntilLift, byte ignoredId)
    {
        if (!ignoreUntilLift)
        {
            return touch;
        }

        if (!touch.IsActive || touch.TrackingId != ignoredId)
        {
            ignoreUntilLift = false;
            return touch;
        }

        return TouchPoint.Inactive;
    }

    private bool IsToggleModifierHeld(in TouchFrame frame) =>
        _settings.ToggleCombo switch
        {
            ToggleCombo.MuteClick => frame.MuteButton,
            ToggleCombo.PsClick => frame.PsButton,
            ToggleCombo.Off => false,
            _ => false,
        };

    private MouseButton DeterminePhysicalClickButton(TouchPoint touch0, TouchPoint touch1)
    {
        if (!_settings.RightClickZone)
        {
            return MouseButton.Left;
        }

        if (touch0.IsActive)
        {
            return touch0.X >= DualSenseConstants.TouchpadMidpointX ? MouseButton.Right : MouseButton.Left;
        }

        if (touch1.IsActive)
        {
            return touch1.X >= DualSenseConstants.TouchpadMidpointX ? MouseButton.Right : MouseButton.Left;
        }

        return MouseButton.Left;
    }

    private void EmitTapClick(MouseButton button, Span<GestureAction> output, ref int count)
    {
        bool alreadyHeld = button == MouseButton.Left ? _emittedLeftDown : _emittedRightDown;
        if (alreadyHeld)
        {
            return;
        }

        Emit(output, ref count, GestureAction.ButtonDown(button));
        Emit(output, ref count, GestureAction.ButtonUp(button));
    }

    private void EmitButtonDownIfNeeded(MouseButton button, Span<GestureAction> output, ref int count)
    {
        if (button == MouseButton.Left)
        {
            if (!_emittedLeftDown)
            {
                _emittedLeftDown = true;
                Emit(output, ref count, GestureAction.ButtonDown(MouseButton.Left));
            }
        }
        else if (!_emittedRightDown)
        {
            _emittedRightDown = true;
            Emit(output, ref count, GestureAction.ButtonDown(MouseButton.Right));
        }
    }

    private void EmitButtonUpIfNotNeeded(MouseButton button, Span<GestureAction> output, ref int count)
    {
        if (button == MouseButton.Left)
        {
            bool stillNeeded = _tapDragActive || (_hasPhysicalHeldButton && _physicalHeldButton == MouseButton.Left);
            if (_emittedLeftDown && !stillNeeded)
            {
                _emittedLeftDown = false;
                Emit(output, ref count, GestureAction.ButtonUp(MouseButton.Left));
            }
        }
        else
        {
            bool stillNeeded = _hasPhysicalHeldButton && _physicalHeldButton == MouseButton.Right;
            if (_emittedRightDown && !stillNeeded)
            {
                _emittedRightDown = false;
                Emit(output, ref count, GestureAction.ButtonUp(MouseButton.Right));
            }
        }
    }

    private void ReleaseAllButtons(Span<GestureAction> output, ref int count)
    {
        if (_emittedLeftDown)
        {
            _emittedLeftDown = false;
            Emit(output, ref count, GestureAction.ButtonUp(MouseButton.Left));
        }

        if (_emittedRightDown)
        {
            _emittedRightDown = false;
            Emit(output, ref count, GestureAction.ButtonUp(MouseButton.Right));
        }
    }

    private void ClearGestureAndTapState()
    {
        ClearActiveCycleState();
        _hasTapDragWindow = false;
        _lastTapClickTime = TimeSpan.Zero;
        _tapDragCandidate = false;
        _tapDragActive = false;
    }

    private void ClearActiveCycleState()
    {
        _cycleActive = false;
        _hadTwoFingersInCycle = false;
        _physicalClickInCycle = false;
        _toggleInCycle = false;
        _scrolledInCycle = false;
        _twoFingerTapEligible = false;
        _twoFingerExceededMovement = false;
        _firstFingerDownTime = TimeSpan.Zero;

        _hasSingleRef = false;
        _singleRefId = 0;
        _singleRefX = 0;
        _singleRefY = 0;
        _singleRefTimestamp = TimeSpan.Zero;
        _subpixelX = 0;
        _subpixelY = 0;

        _hasSingleStart = false;
        _singleStartId = 0;
        _singleStartX = 0;
        _singleStartY = 0;
        _singleStartTime = TimeSpan.Zero;
        _singleMaxDistSq = 0;

        _hasTwoFingerRef = false;
        _twoRef0Id = 0;
        _twoRef0X = 0;
        _twoRef0Y = 0;
        _twoRef1Id = 0;
        _twoRef1X = 0;
        _twoRef1Y = 0;

        _hasTwoStart = false;
        _twoStart0Id = 0;
        _twoStart0X = 0;
        _twoStart0Y = 0;
        _twoStart1Id = 0;
        _twoStart1X = 0;
        _twoStart1Y = 0;

        _scrollAccumX = 0;
        _scrollAccumY = 0;
    }

    private void UpdateTwoFingerSingleRemainingDisplacement(TouchPoint finger)
    {
        if (!_hasTwoStart || _twoFingerExceededMovement)
        {
            return;
        }

        if (finger.TrackingId == _twoStart0Id)
        {
            if (DistanceSquared(finger.X, finger.Y, _twoStart0X, _twoStart0Y) > TapMovementThresholdSquared)
            {
                _twoFingerExceededMovement = true;
            }
        }
        else if (finger.TrackingId == _twoStart1Id)
        {
            if (DistanceSquared(finger.X, finger.Y, _twoStart1X, _twoStart1Y) > TapMovementThresholdSquared)
            {
                _twoFingerExceededMovement = true;
            }
        }
        else
        {
            _twoFingerTapEligible = false;
        }
    }

    private static int DistanceSquared(ushort x1, ushort y1, ushort x2, ushort y2)
    {
        int dx = x1 - x2;
        int dy = y1 - y2;
        return (dx * dx) + (dy * dy);
    }

    private static void Emit(Span<GestureAction> output, ref int count, GestureAction action)
    {
        if ((uint)count >= (uint)output.Length)
        {
            throw new ArgumentException(
                $"Output action buffer is too small (minimum recommended length is {MaxActionsPerFrame}).",
                nameof(output));
        }

        output[count++] = action;
    }
}
