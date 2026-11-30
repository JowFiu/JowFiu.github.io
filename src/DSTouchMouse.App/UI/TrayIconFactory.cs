using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace DSTouchMouse.App.UI;

public enum TrayIconState
{
    Active = 0,
    Paused = 1,
    Disconnected = 2,
}

public static partial class TrayIconFactory
{
    public static Icon CreateIcon(TrayIconState state)
    {
        const int size = 32;
        using var bitmap = new Bitmap(size, size);
        using Graphics g = Graphics.FromImage(bitmap);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Color.Transparent);

        Color fillColor = state switch
        {
            TrayIconState.Active => Color.FromArgb(22, 163, 74),       // Verde ativo
            TrayIconState.Paused => Color.FromArgb(217, 119, 6),       // Âmbar pausado
            _ => Color.FromArgb(100, 116, 139),                        // Cinza desconectado
        };

        using (GraphicsPath padPath = CreateRoundedRectangle(new Rectangle(2, 6, 28, 20), 5))
        using (var fillBrush = new SolidBrush(fillColor))
        using (var borderPen = new Pen(Color.White, 2f))
        {
            g.FillPath(fillBrush, padPath);
            g.DrawPath(borderPen, padPath);
        }

        switch (state)
        {
            case TrayIconState.Active:
                // Ponto de toque + linha central sutil
                using (var dotBrush = new SolidBrush(Color.White))
                {
                    g.FillEllipse(dotBrush, 12, 12, 8, 8);
                }

                break;

            case TrayIconState.Paused:
                // Barras de pausa "||"
                using (var barBrush = new SolidBrush(Color.White))
                {
                    g.FillRectangle(barBrush, 11, 11, 3.5f, 10f);
                    g.FillRectangle(barBrush, 17.5f, 11, 3.5f, 10f);
                }

                break;

            case TrayIconState.Disconnected:
                // Traço diagonal indicando desconectado
                using (var slashPen = new Pen(Color.White, 2.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                {
                    g.DrawLine(slashPen, 10, 21, 22, 11);
                }

                break;
        }

        nint hIcon = bitmap.GetHicon();
        try
        {
            using Icon temp = Icon.FromHandle(hIcon);
            return (Icon)temp.Clone();
        }
        finally
        {
            DestroyIcon(hIcon);
        }
    }

    private static GraphicsPath CreateRoundedRectangle(Rectangle bounds, int radius)
    {
        int diameter = radius * 2;
        var path = new GraphicsPath();
        path.AddArc(bounds.X, bounds.Y, diameter, diameter, 180, 90);
        path.AddArc(bounds.Right - diameter, bounds.Y, diameter, diameter, 270, 90);
        path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();
        return path;
    }

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DestroyIcon(nint hIcon);
}
