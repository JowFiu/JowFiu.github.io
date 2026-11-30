using System.Drawing.Drawing2D;
using DSTouchMouse.Core.Protocol;

namespace DSTouchMouse.App.UI;

internal sealed class TouchpadVisualizerPanel : Control
{
    private bool _isConnected;
    private TouchPoint _touch0;
    private TouchPoint _touch1;
    private bool _touchpadClick;

    public TouchpadVisualizerPanel()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
        MinimumSize = new Size(320, 180);
        Size = new Size(480, 270);
    }

    public void UpdateState(bool isConnected, TouchPoint touch0, TouchPoint touch1, bool touchpadClick)
    {
        if (_isConnected == isConnected &&
            _touch0 == touch0 &&
            _touch1 == touch1 &&
            _touchpadClick == touchpadClick)
        {
            return;
        }

        _isConnected = isConnected;
        _touch0 = touch0;
        _touch1 = touch1;
        _touchpadClick = touchpadClick;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);

        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(BackColor);

        Rectangle padRect = ComputeScaledPadBounds(ClientRectangle);

        Color surfaceColor = _touchpadClick
            ? Color.FromArgb(30, 58, 95)
            : Color.FromArgb(24, 32, 46);
        Color borderColor = _touchpadClick
            ? Color.FromArgb(56, 189, 248)
            : Color.FromArgb(71, 85, 105);

        using (var surfaceBrush = new SolidBrush(surfaceColor))
        using (var borderPen = new Pen(borderColor, _touchpadClick ? 2.5f : 1.5f))
        {
            g.FillRectangle(surfaceBrush, padRect);
            g.DrawRectangle(borderPen, padRect);
        }

        // Linha divisória central (X = 960) indicando zona esquerda / direita
        float midX = padRect.Left + (padRect.Width * (DualSenseConstants.TouchpadMidpointX / (float)DualSenseConstants.TouchpadWidth));
        using (var midPen = new Pen(Color.FromArgb(90, 148, 163, 184), 1f) { DashStyle = DashStyle.Dash })
        {
            g.DrawLine(midPen, midX, padRect.Top + 4, midX, padRect.Bottom - 4);
        }

        using var zoneFont = new Font(Font.FontFamily, 8f, FontStyle.Regular);
        using var zoneBrush = new SolidBrush(Color.FromArgb(140, 203, 213, 225));
        g.DrawString("Clique Esq. (0..959)", zoneFont, zoneBrush, padRect.Left + 8, padRect.Top + 6);
        g.DrawString("Clique Dir. (960..1919)", zoneFont, zoneBrush, midX + 8, padRect.Top + 6);
        g.DrawString("1920 × 1080", zoneFont, zoneBrush, padRect.Right - 72, padRect.Bottom - 18);

        if (!_isConnected)
        {
            DrawCenteredHint(g, padRect, "Controle desconectado");
            return;
        }

        if (!_touch0.IsActive && !_touch1.IsActive)
        {
            DrawCenteredHint(g, padRect, "Toque no touchpad do controle");
            return;
        }

        if (_touch0.IsActive)
        {
            DrawTouchPoint(g, padRect, _touch0, "T0", Color.FromArgb(56, 189, 248));
        }

        if (_touch1.IsActive)
        {
            DrawTouchPoint(g, padRect, _touch1, "T1", Color.FromArgb(74, 222, 128));
        }
    }

    private void DrawCenteredHint(Graphics g, Rectangle padRect, string message)
    {
        using var brush = new SolidBrush(Color.FromArgb(148, 163, 184));
        using var format = new StringFormat
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Center,
        };
        g.DrawString(message, Font, brush, padRect, format);
    }

    private void DrawTouchPoint(Graphics g, Rectangle padRect, TouchPoint point, string prefix, Color color)
    {
        float normX = Math.Clamp(point.X / (float)DualSenseConstants.MaxTouchX, 0f, 1f);
        float normY = Math.Clamp(point.Y / (float)DualSenseConstants.MaxTouchY, 0f, 1f);

        float cx = padRect.Left + (normX * padRect.Width);
        float cy = padRect.Top + (normY * padRect.Height);

        const float outerRadius = 11f;
        const float innerRadius = 4f;

        using (var haloBrush = new SolidBrush(Color.FromArgb(65, color)))
        using (var ringPen = new Pen(color, 2f))
        using (var centerBrush = new SolidBrush(Color.White))
        {
            g.FillEllipse(haloBrush, cx - outerRadius, cy - outerRadius, outerRadius * 2, outerRadius * 2);
            g.DrawEllipse(ringPen, cx - outerRadius, cy - outerRadius, outerRadius * 2, outerRadius * 2);
            g.FillEllipse(centerBrush, cx - innerRadius, cy - innerRadius, innerRadius * 2, innerRadius * 2);
        }

        string label = $"{prefix} ID:{point.TrackingId} ({point.X},{point.Y})";
        using var labelFont = new Font(Font.FontFamily, 8.25f, FontStyle.Bold);
        SizeF textSize = g.MeasureString(label, labelFont);

        float lx = cx + 14f;
        if (lx + textSize.Width > padRect.Right - 4)
        {
            lx = cx - 14f - textSize.Width;
        }

        float ly = cy - (textSize.Height / 2f);
        ly = Math.Clamp(ly, padRect.Top + 4, padRect.Bottom - textSize.Height - 4);

        using var labelBg = new SolidBrush(Color.FromArgb(190, 15, 23, 42));
        using var labelBrush = new SolidBrush(color);
        g.FillRectangle(labelBg, lx - 2, ly - 1, textSize.Width + 4, textSize.Height + 2);
        g.DrawString(label, labelFont, labelBrush, lx, ly);
    }

    private static Rectangle ComputeScaledPadBounds(Rectangle client)
    {
        const int margin = 4;
        int availW = Math.Max(1, client.Width - (margin * 2));
        int availH = Math.Max(1, client.Height - (margin * 2));

        double aspect = DualSenseConstants.TouchpadWidth / (double)DualSenseConstants.TouchpadHeight;
        int width = availW;
        int height = (int)Math.Round(width / aspect);

        if (height > availH)
        {
            height = availH;
            width = (int)Math.Round(height * aspect);
        }

        int x = client.Left + ((client.Width - width) / 2);
        int y = client.Top + ((client.Height - height) / 2);
        return new Rectangle(x, y, Math.Max(1, width), Math.Max(1, height));
    }
}
