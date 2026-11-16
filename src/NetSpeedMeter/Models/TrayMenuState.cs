namespace NetSpeedMeter.Models;

public sealed record TrayMenuState(
    bool IsOverlayVisible,
    bool IsPositionLocked,
    bool IsClickThrough,
    bool IsStartWithWindowsEnabled);
