using DSTouchMouse.Core.Configuration;
using DSTouchMouse.Core.Gestures;
using DSTouchMouse.Core.Protocol;

namespace DSTouchMouse.Core.Capture;

public static class DscapReplayer
{
    public static DscapReplaySummary ReplayFile(
        string filePath,
        Settings? settings = null,
        bool applyToggleRequests = true)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        using FileStream stream = File.OpenRead(filePath);
        return Replay(stream, settings, applyToggleRequests);
    }

    public static DscapReplaySummary Replay(
        Stream stream,
        Settings? settings = null,
        bool applyToggleRequests = true)
    {
        ArgumentNullException.ThrowIfNull(stream);

        DscapHeader header = DscapReader.ReadHeader(stream);
        var engine = new GestureEngine(settings ?? Settings.Default);

        byte[] reportBuffer = new byte[DscapReader.MaxRecordLength];
        GestureAction[] actionBuffer = new GestureAction[GestureEngine.MaxActionsPerFrame];
        GestureAction[] pauseReleaseBuffer = new GestureAction[GestureEngine.MaxActionsPerFrame];

        int totalRecords = 0;
        int validReports = 0;
        int invalidCrc = 0;
        int simpleMode = 0;
        int otherErrors = 0;
        int emittedActions = 0;

        while (DscapReader.TryReadRecord(stream, reportBuffer, out long timestampMs, out int length))
        {
            totalRecords++;

            ReportParseStatus status = DualSenseReportParser.TryParse(
                reportBuffer.AsSpan(0, length),
                header.Connection,
                out DualSenseReport parsed);

            switch (status)
            {
                case ReportParseStatus.Success:
                    validReports++;
                    TouchFrame frame = parsed.ToTouchFrame(TimeSpan.FromMilliseconds(timestampMs));
                    int count = engine.ProcessFrame(in frame, actionBuffer);
                    emittedActions += count;

                    if (applyToggleRequests)
                    {
                        for (int i = 0; i < count; i++)
                        {
                            if (actionBuffer[i].Kind == GestureActionKind.ToggleRequested)
                            {
                                emittedActions += engine.SetPaused(!engine.Paused, pauseReleaseBuffer);
                            }
                        }
                    }

                    break;

                case ReportParseStatus.InvalidCrc:
                    invalidCrc++;
                    break;

                case ReportParseStatus.BluetoothSimpleMode:
                    simpleMode++;
                    break;

                default:
                    otherErrors++;
                    break;
            }
        }

        int resetReleased = engine.Reset(actionBuffer);
        emittedActions += resetReleased;

        return new DscapReplaySummary(
            header,
            totalRecords,
            validReports,
            invalidCrc,
            simpleMode,
            otherErrors,
            emittedActions,
            resetReleased,
            engine.IsAnyButtonHeld);
    }
}
