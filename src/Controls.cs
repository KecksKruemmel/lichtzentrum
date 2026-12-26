using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

static class Hit
{
    public static T Place<T>(T control, string name, double x, double y, double width, double height, string tip = null) where T : Control
    {
        control.Width = width;
        control.Height = height;
        control.Template = null;
        control.FocusVisualStyle = null;
        control.Cursor = Cursors.Hand;
        if (tip != null)
        {
            var bubble = new ToolTip { Content = Sprache.T(tip), Background = Ton.Karte, Foreground = Ton.Bright, BorderBrush = Ton.Rand, Padding = new Thickness(9, 5, 9, 6) };
            bubble.Opened += (s, e) => bubble.Content = Sprache.T(tip);
            control.ToolTip = bubble;
        }
        AutomationProperties.SetName(control, Name(name));
        Canvas.SetLeft(control, x);
        Canvas.SetTop(control, y);
        return control;
    }

    static string Name(string name)
    {
        string whole = Sprache.T(name);
        int cut = name.IndexOf(' ');
        return whole != name || cut < 0 ? whole : Sprache.T(name.Substring(0, cut)) + " " + Sprache.T(name.Substring(cut + 1));
    }

    public static void Draw(DrawingContext d, Control control, double radius)
    {
        bool keys = control.IsKeyboardFocused && InputManager.Current.MostRecentInputDevice is KeyboardDevice;
        d.DrawRoundedRectangle(Brushes.Transparent, keys ? Ton.Tastatur : null, new Rect(0, 0, control.ActualWidth, control.ActualHeight), radius, radius);
    }
}

sealed class Dial : Slider
{
    public Action<DrawingContext> Paint;
    readonly bool endless;
    double grab;

    public Dial(double from, double to, double step, bool endless)
    {
        Minimum = from;
        Maximum = to;
        SmallChange = step;
        LargeChange = step * 5;
        this.endless = endless;
        IsMoveToPointEnabled = false;
    }

    void Turn(double by)
    {
        double span = Maximum - Minimum, v = Value + by;
        Value = endless ? Minimum + ((v - Minimum) % span + span) % span : v;
    }

    double Angle(MouseEventArgs e)
    {
        Point p = e.GetPosition(this);
        return Math.Atan2(p.X - ActualWidth / 2, ActualHeight / 2 - p.Y) * 180 / Math.PI;
    }

    protected override void OnPreviewMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        Focus();
        CaptureMouse();
        grab = Angle(e);
        Point p = e.GetPosition(this);
        if (endless && Math.Sqrt(Math.Pow(p.X - ActualWidth / 2, 2) + Math.Pow(p.Y - ActualHeight / 2, 2)) > 100) Turn(grab - Value);
        e.Handled = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (!IsMouseCaptured) return;
        double now = Angle(e), by = (now - grab + 540) % 360 - 180;
        grab = now;
        Turn(by * (Maximum - Minimum) / (endless ? 360 : 270));
    }

    protected override void OnPreviewMouseLeftButtonUp(MouseButtonEventArgs e) { ReleaseMouseCapture(); e.Handled = true; }
    protected override void OnMouseWheel(MouseWheelEventArgs e) { Turn(SmallChange * e.Delta / 60.0); e.Handled = true; }
    protected override void OnIncreaseSmall() { Turn(SmallChange); }
    protected override void OnDecreaseSmall() { Turn(-SmallChange); }
    protected override void OnIncreaseLarge() { Turn(LargeChange); }
    protected override void OnDecreaseLarge() { Turn(-LargeChange); }
    protected override void OnIsKeyboardFocusedChanged(DependencyPropertyChangedEventArgs e) { base.OnIsKeyboardFocusedChanged(e); InvalidateVisual(); }
    protected override void OnRender(DrawingContext d) { Hit.Draw(d, this, ActualWidth / 2); if (Paint != null) Paint(d); }
}

sealed class Lever : ToggleButton
{
    public Action<DrawingContext> Paint;
    public event Action<bool> Switched;

    protected override void OnToggle() { base.OnToggle(); if (Switched != null) Switched(IsChecked == true); }
    protected override void OnIsKeyboardFocusedChanged(DependencyPropertyChangedEventArgs e) { base.OnIsKeyboardFocusedChanged(e); InvalidateVisual(); }
    protected override void OnRender(DrawingContext d) { Hit.Draw(d, this, 8); if (Paint != null) Paint(d); }
}

sealed class Pad : Button
{
    readonly DispatcherTimer hold = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(550) };
    bool held;
    public double Corner;
    public Action<DrawingContext> Paint;
    public event Action Long;

    public Pad() { hold.Tick += (s, e) => { hold.Stop(); held = true; if (Long != null) Long(); }; }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        held = false;
        if (Long != null) hold.Start();
        base.OnMouseLeftButtonDown(e);
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) { hold.Stop(); base.OnMouseLeftButtonUp(e); }
    protected override void OnMouseRightButtonUp(MouseButtonEventArgs e) { if (Long != null) Long(); }
    protected override void OnClick() { if (!held) base.OnClick(); held = false; }
    protected override void OnIsKeyboardFocusedChanged(DependencyPropertyChangedEventArgs e) { base.OnIsKeyboardFocusedChanged(e); InvalidateVisual(); }
    protected override void OnRender(DrawingContext d)
    {
        if (Paint != null) Paint(d);
        Hit.Draw(d, this, Corner > 0 ? Corner : ActualWidth / 2);
    }
}
