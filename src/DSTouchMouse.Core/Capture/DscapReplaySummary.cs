namespace DSTouchMouse.Core.Capture;

public readonly record struct DscapReplaySummary(
    DscapHeader Header,
    int TotalRecords,
    int ValidReports,
    int InvalidCrcReports,
    int SimpleModeReports,
    int OtherParseErrors,
    int EmittedActions,
    int ResetReleasedButtons,
    bool AnyButtonStillHeld);
