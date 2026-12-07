using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace Uce;

// Cover the native bar while keeping the grid and list's own scroll and keyboard behavior.
internal sealed class LibraryScrollBar : Control
{
    private const int MouseWheelMessage = 0x020A;
    private const int ListScroll = 0x1014;
    private readonly Control target;
    private readonly Action<int> scrollTo;
    private readonly ScrollWindow window;
    private (int Minimum, int Maximum, int Page, int Position) state;
    private int? dragOffset;
    private bool hovered;

    internal LibraryScrollBar(Control target, Action<int> scrollTo)
    {
        this.target = target;
        this.scrollTo = scrollTo;
        window = new ScrollWindow(this);
        BackColor = AceTheme.Base;
        AccessibleName = "Derulează biblioteca";
        AccessibleRole = AccessibleRole.ScrollBar;
        TabStop = false;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        SetStyle(ControlStyles.Selectable, false);

        target.HandleCreated += TargetHandleCreated;
        target.HandleDestroyed += TargetHandleDestroyed;
        target.VisibleChanged += TargetChanged;
        target.LocationChanged += TargetChanged;
        target.SizeChanged += TargetChanged;
        Visible = false;
        if (target.IsHandleCreated)
            TargetHandleCreated(target, EventArgs.Empty);
    }

    private Rectangle Track => Rectangle.Inflate(ClientRectangle, 0, -4);
    private Rectangle Thumb
    {
        get
        {
            var track = Track;
            var range = state.Maximum - state.Minimum;
            if (range <= 0 || track.Height <= 0)
                return Rectangle.Empty;
            var height = Math.Clamp((int)(track.Height * (double)state.Page / (range + (double)state.Page)),
                Math.Min(28, track.Height), track.Height);
            var offset = (int)Math.Round((track.Height - height) * (double)(state.Position - state.Minimum) / range);
            return new Rectangle(track.X, track.Y + offset, track.Width, height);
        }
    }

    internal void UpdateFromTarget()
    {
        int width = target.Width - target.ClientSize.Width;
        if (!target.IsHandleCreated || !target.Visible || width <= 0 || target.ClientSize.Height < 12)
        {
            Visible = false;
            return;
        }

        var info = new ScrollInfo { Size = Marshal.SizeOf<ScrollInfo>(), Mask = 0x07 };
        if (!GetScrollInfo(target.Handle, 1, ref info) || info.Page <= 0)
        {
            Visible = false;
            return;
        }

        var maximum = info.Maximum - info.Page + 1;
        var previous = state;
        state = (info.Minimum, maximum, info.Page, info.Position);
        Bounds = new Rectangle(target.Left + target.ClientSize.Width, target.Top, width, target.ClientSize.Height);
        Visible = maximum > info.Minimum;
        if (state != previous)
            Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        PaintLine(Track, AceTheme.Surface);
        PaintLine(Thumb, dragOffset.HasValue || hovered ? AceTheme.Blue : AceTheme.Overlay);

        void PaintLine(Rectangle bounds, Color color)
        {
            if (bounds.Height < 2)
                return;
            var width = Math.Min(6, bounds.Height / 2);
            using var pen = new Pen(color, width) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            var center = bounds.Left + bounds.Width / 2f;
            e.Graphics.DrawLine(pen, center, bounds.Top + width / 2f, center, bounds.Bottom - width / 2f);
        }
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left)
            return;
        var thumb = Thumb;
        if (thumb.Contains(e.Location))
        {
            dragOffset = e.Y - thumb.Top;
            Capture = true;
            Invalidate();
        }
        else
        {
            ChangePosition(state.Position + (e.Y < thumb.Top ? -state.Page : state.Page));
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var travel = Track.Height - Thumb.Height;
        if (dragOffset is not { } offset || travel <= 0)
            return;
        var fraction = Math.Clamp((e.Y - offset - Track.Top) / (double)travel, 0, 1);
        ChangePosition(state.Minimum + (int)Math.Round((state.Maximum - state.Minimum) * fraction));
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.Button == MouseButtons.Left && dragOffset.HasValue)
            Capture = false;
    }

    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        base.OnMouseCaptureChanged(e);
        if (!Capture)
        {
            dragOffset = null;
            Invalidate();
        }
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        hovered = true;
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        hovered = false;
        Invalidate();
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        var point = PointToScreen(e.Location);
        SendMessage(target.Handle, MouseWheelMessage, e.Delta << 16, (point.X & 0xFFFF) | (point.Y << 16));
        if (e is HandledMouseEventArgs handled)
            handled.Handled = true;
    }

    private void ChangePosition(int value)
    {
        if (state.Maximum <= state.Minimum)
            return;
        scrollTo(Math.Clamp(value, state.Minimum, state.Maximum));
        UpdateFromTarget();
    }

    internal static void ScrollList(ListView list, int position)
    {
        if (list.TopItem is { } top)
            SendMessage(list.Handle, ListScroll, 0, (position - top.Index) * top.Bounds.Height);
    }

    private void TargetHandleCreated(object? sender, EventArgs e) => window.AssignHandle(target.Handle);
    private void TargetHandleDestroyed(object? sender, EventArgs e) => window.ReleaseHandle();
    private void TargetChanged(object? sender, EventArgs e) => UpdateFromTarget();

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            target.HandleCreated -= TargetHandleCreated;
            target.HandleDestroyed -= TargetHandleDestroyed;
            target.VisibleChanged -= TargetChanged;
            target.LocationChanged -= TargetChanged;
            target.SizeChanged -= TargetChanged;
            window.ReleaseHandle();
        }
        base.Dispose(disposing);
    }

    private sealed class ScrollWindow(LibraryScrollBar bar) : NativeWindow
    {
        protected override void WndProc(ref Message message)
        {
            base.WndProc(ref message);
            if (message.Msg is 0x000F or 0x007D or 0x0115 or MouseWheelMessage or ListScroll) // paint, style or scroll
                bar.UpdateFromTarget();
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ScrollInfo
    {
        internal int Size, Mask, Minimum, Maximum, Page, Position, TrackPosition;
    }

    [DllImport("user32.dll")]
    private static extern bool GetScrollInfo(nint window, int bar, ref ScrollInfo info);

    [DllImport("user32.dll", EntryPoint = "SendMessageW")]
    private static extern nint SendMessage(nint window, int message, nint wParam, nint lParam);
}
