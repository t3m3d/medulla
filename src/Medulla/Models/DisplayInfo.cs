namespace Medulla.Models;

public sealed record DisplayInfo(
    long Handle,
    string DeviceName,
    int Left,
    int Top,
    int Right,
    int Bottom,
    uint DpiX,
    uint DpiY,
    bool IsPrimary)
{
    public int Width => Right - Left;

    public int Height => Bottom - Top;
}
