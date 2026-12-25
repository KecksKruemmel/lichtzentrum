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

sealed class Choice : RadioButton
{
    protected override void OnIsKeyboardFocusedChanged(DependencyPropertyChangedEventArgs e) { base.OnIsKeyboardFocusedChanged(e); InvalidateVisual(); }
    protected override void OnRender(DrawingContext d) { Hit.Draw(d, this, 8); }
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

sealed class Digits : FrameworkElement
{
    const int CardW = 42, CardH = 56, Step = 47;
    const string Signs = "0123456789ABCDEF :%MIN";
    const double FlipTime = 0.055;
    static readonly BitmapSource sheet = Art.Load("ziffern", true);
    static readonly ImageSource[] upper = Cut(0), lower = Cut(CardH / 2);
    static readonly Brush[] shade = Enumerable.Range(0, 33).Select(i => { var b = new SolidColorBrush(Color.FromArgb((byte)(i * 7), 0, 0, 0)); b.Freeze(); return (Brush)b; }).ToArray();
    static readonly Brush mark = new SolidColorBrush(Color.FromRgb(255, 190, 155));
    readonly int[] now = new int[6], target = new int[6], next = new int[6];
    readonly double[] turn = new double[6];
    bool direct;
    public int Caret = -1;
    public string Hex = "000000";

    static ImageSource[] Cut(int y) { return Enumerable.Range(0, Signs.Length).Select(i => (ImageSource)new CroppedBitmap(sheet, new Int32Rect(i * CardW, y, CardW, CardH / 2))).ToArray(); }

    public void Aim(string text, bool straight)
    {
        direct = straight;
        for (int i = 0; i < 6; i++) target[i] = Signs.IndexOf(text[i]);
    }

    int Following(int i) { return direct || now[i] > 15 || target[i] > 15 ? target[i] : (now[i] + 1) % 16; }

    public void Jump() { target.CopyTo(now, 0); Array.Clear(turn, 0, 6); InvalidateVisual(); }

    public bool Advance(double step)
    {
        bool moving = false;
        for (int i = 0; i < 6; i++)
        {
            if (target[i] == now[i] && turn[i] == 0) continue;
            moving = true;
            if (turn[i] == 0) next[i] = Following(i);
            int left = next[i] == target[i] ? 1 : (target[i] - now[i] + 16) % 16;
            turn[i] += step / (left > 4 ? FlipTime * 0.55 : left > 1 ? FlipTime : FlipTime * 2.4);
            while (turn[i] >= 1)
            {
                now[i] = next[i];
                turn[i] = now[i] == target[i] ? 0 : turn[i] - 1;
                next[i] = Following(i);
            }
        }
        if (moving) InvalidateVisual();
        return moving;
    }

    protected override void OnRender(DrawingContext d)
    {
        const double half = CardH / 2;
        for (int i = 0; i < 6; i++)
        {
            double x = i * Step, t = turn[i];
            int coming = next[i];
            d.DrawImage(upper[t > 0 ? coming : now[i]], new Rect(x, 0, CardW, half));
            d.DrawImage(lower[now[i]], new Rect(x, half, CardW, half));
            if (t > 0)
            {
                double angle = t * t * Math.PI, fold = Math.Abs(Math.Cos(angle)), size = half * fold;
                bool falling = angle < Math.PI / 2;
                d.DrawRectangle(shade[(int)(18 * (falling ? fold : 0))], null, new Rect(x, 0, CardW, half));
                d.DrawRectangle(shade[(int)(16 * (falling ? 1 - fold : fold))], null, new Rect(x, half, CardW, half));
                var leaf = falling ? new Rect(x, half - size, CardW, size) : new Rect(x, half, CardW, size);
                d.DrawImage(falling ? upper[now[i]] : lower[coming], leaf);
                d.DrawRectangle(shade[(int)(20 * (1 - fold))], null, leaf);
            }
            if (Caret == i) d.DrawRoundedRectangle(mark, null, new Rect(x + 9, CardH + 2.5, CardW - 18, 2), 1, 1);
        }
    }
}

sealed class HexField : TextBox
{
    static readonly ControlTemplate empty = (ControlTemplate)System.Windows.Markup.XamlReader.Parse("<ControlTemplate TargetType='TextBox' xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'><ScrollViewer x:Name='PART_ContentHost' Opacity='0'/></ControlTemplate>");
    readonly Digits digits;
    public event Action<string> Entered;
    public event Action<int, int> Rolled;

    public HexField(Digits digits)
    {
        this.digits = digits;
        MaxLength = 7;
        CharacterCasing = CharacterCasing.Upper;
        ContextMenu = null;
    }

    public void Fill() { Template = empty; }

    public string Wanted { get { return IsKeyboardFocusWithin && Text.Length > 0 ? (Clean + digits.Hex.Substring(Clean.Length)).Substring(0, 6) : null; } }
    string Clean { get { string s = new string(Text.Where(Uri.IsHexDigit).ToArray()); return s.Length > 6 ? s.Substring(0, 6) : s; } }

    protected override void OnGotKeyboardFocus(KeyboardFocusChangedEventArgs e) { base.OnGotKeyboardFocus(e); Text = digits.Hex; SelectAll(); Mark(); }
    protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e) { base.OnLostKeyboardFocus(e); Text = ""; digits.Caret = -1; digits.InvalidateVisual(); }
    protected override void OnPreviewMouseLeftButtonDown(MouseButtonEventArgs e) { Focus(); SelectAll(); e.Handled = true; }
    protected override void OnSelectionChanged(RoutedEventArgs e) { base.OnSelectionChanged(e); Mark(); }
    protected override void OnMouseWheel(MouseWheelEventArgs e) { if (Rolled != null) Rolled(Math.Min(5, (int)(e.GetPosition(this).X / ActualWidth * 6)), Math.Sign(e.Delta)); e.Handled = true; }
    protected override void OnRender(DrawingContext d) { d.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, ActualWidth, ActualHeight)); }

    protected override void OnTextChanged(TextChangedEventArgs e)
    {
        base.OnTextChanged(e);
        if (IsKeyboardFocusWithin && Clean.Length == 6 && Clean != digits.Hex && Entered != null) Entered(Clean);
    }

    void Mark()
    {
        digits.Caret = IsKeyboardFocusWithin ? Math.Min(5, SelectionStart) : -1;
        digits.InvalidateVisual();
    }
}
