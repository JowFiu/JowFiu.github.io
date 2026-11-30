namespace DSTouchMouse.Core.Protocol;

public readonly record struct ControllerCandidate(
    string DevicePath,
    int VendorId,
    int ProductId,
    ConnectionType Connection)
{
    public string ModelName =>
        ProductId == DualSenseConstants.DualSenseEdgeProductId
            ? "DualSense Edge"
            : "DualSense";
}
