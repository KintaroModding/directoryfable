using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace DirectoryFable.Views;

/// <summary>
/// Picks any color: hue and saturation in the color field, brightness on the bar, or typed in as #RRGGBB, RGB or HSV.
/// The color is kept as hue / saturation / brightness, so the marks stay put on gray and black.
/// </summary>
public partial class ColorPickerDialog : Window
{
    private double _hue;        // 0..360
    private double _saturation; // 0..1
    private double _value;      // 0..1 (brightness)
    private bool _updating;
    private bool _hsvMode;

    private ColorPickerDialog(string title, Color start)
    {
        InitializeComponent();
        DirectoryFable.Shell.DarkMode.PrepareWindow(this); // No white flash when it comes up.
        Title = title;
        (_hue, _saturation, _value) = ToHsv(start);
        ShowLabels();
        ShowColor(fromHex: false, fromNumbers: false);
        Loaded += (_, _) =>
        {
            HexBox.Focus();
            HexBox.SelectAll();
        };
    }

    /// <summary>The chosen color as "#RRGGBB", or null when cancelled.</summary>
    public static string? Ask(Window? owner, string title, string startHex)
    {
        var start = TryHex(startHex) ?? Colors.White;
        var dialog = new ColorPickerDialog(title, start) { Owner = owner };
        return dialog.ShowDialog() == true ? ToHex(dialog.Current) : null;
    }

    private Color Current => FromHsv(_hue, _saturation, _value);

    private void Ok_Click(object sender, RoutedEventArgs e) => DialogResult = true;

    // ---------- Field and bar (mouse) ----------

    private void Field_MouseDown(object sender, MouseButtonEventArgs e)
    {
        Field.CaptureMouse();
        PickInField(e.GetPosition(Field));
    }

    private void Field_MouseMove(object sender, MouseEventArgs e)
    {
        if (Field.IsMouseCaptured)
            PickInField(e.GetPosition(Field));
    }

    private void Bar_MouseDown(object sender, MouseButtonEventArgs e)
    {
        Bar.CaptureMouse();
        PickOnBar(e.GetPosition(Bar));
    }

    private void Bar_MouseMove(object sender, MouseEventArgs e)
    {
        if (Bar.IsMouseCaptured)
            PickOnBar(e.GetPosition(Bar));
    }

    private void Drag_MouseUp(object sender, MouseButtonEventArgs e) => ((UIElement)sender).ReleaseMouseCapture();

    /// <summary>The wheel moves the brightness in steps of 2 %.</summary>
    private void Bar_MouseWheel(object sender, MouseWheelEventArgs e)
    {
        _value = Math.Clamp(Math.Round(_value * 50 + Math.Sign(e.Delta)) / 50, 0, 1);
        ShowColor(fromHex: false, fromNumbers: false);
        e.Handled = true;
    }

    private void PickInField(Point p)
    {
        _hue = Math.Clamp(p.X / Field.ActualWidth, 0, 1) * 360;
        if (_hue >= 360)
            _hue = 0;
        _saturation = 1 - Math.Clamp(p.Y / Field.ActualHeight, 0, 1);
        ShowColor(fromHex: false, fromNumbers: false);
    }

    private void PickOnBar(Point p)
    {
        _value = 1 - Math.Clamp(p.Y / Bar.ActualHeight, 0, 1);
        ShowColor(fromHex: false, fromNumbers: false);
    }

    // ---------- Typed in ----------

    private void HexBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_updating || TryHex(HexBox.Text) is not { } color)
            return;
        TakeRgb(color);
        ShowColor(fromHex: true, fromNumbers: false);
    }

    private void ModeBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (Box1 is null) // Still loading.
            return;
        _hsvMode = ModeBox.SelectedIndex == 1;
        ShowLabels();
        ShowColor(fromHex: false, fromNumbers: false);
    }

    private void NumberBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_updating)
            return;
        if (!TryNumber(Box1, out int a) || !TryNumber(Box2, out int b) || !TryNumber(Box3, out int c))
            return;
        if (_hsvMode)
        {
            if (a > 360 || b > 100 || c > 100)
                return;
            _hue = a % 360;
            _saturation = b / 100.0;
            _value = c / 100.0;
        }
        else
        {
            if (a > 255 || b > 255 || c > 255)
                return;
            TakeRgb(Color.FromRgb((byte)a, (byte)b, (byte)c));
        }
        ShowColor(fromHex: false, fromNumbers: true);
    }

    /// <summary>A box left with a half-typed or wrong value shows the color's own value again.</summary>
    private void Box_LostFocus(object sender, KeyboardFocusChangedEventArgs e) => ShowColor(fromHex: false, fromNumbers: false);

    private static bool TryNumber(TextBox box, out int value) =>
        int.TryParse(box.Text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out value);

    /// <summary>Takes a typed RGB color; on gray the hue stays, on black hue and saturation stay.</summary>
    private void TakeRgb(Color color)
    {
        var (h, s, v) = ToHsv(color);
        if (v > 0)
        {
            if (s > 0)
                _hue = h;
            _saturation = s;
        }
        _value = v;
    }

    // ---------- Showing ----------

    private void ShowLabels()
    {
        Label1.Text = _hsvMode ? "Hue" : "Red";
        Label2.Text = _hsvMode ? "Saturation" : "Green";
        Label3.Text = _hsvMode ? "Value" : "Blue";
    }

    /// <summary>Shows the color everywhere except in the box it was typed into (the caret stays where it is).</summary>
    private void ShowColor(bool fromHex, bool fromNumbers)
    {
        var color = Current;
        _updating = true;
        try
        {
            Sample.Background = new SolidColorBrush(color);
            BarTop.Color = FromHsv(_hue, _saturation, 1);
            Canvas.SetLeft(FieldMarker, _hue / 360 * Field.Width - FieldMarker.Width / 2);
            Canvas.SetTop(FieldMarker, (1 - _saturation) * Field.Height - FieldMarker.Height / 2);
            Canvas.SetTop(BarThumb, (1 - _value) * Bar.Height - BarThumb.Height / 2);
            if (!fromHex)
                HexBox.Text = ToHex(color);
            if (!fromNumbers)
            {
                if (_hsvMode)
                {
                    Box1.Text = ((int)Math.Round(_hue) % 360).ToString(CultureInfo.InvariantCulture);
                    Box2.Text = ((int)Math.Round(_saturation * 100)).ToString(CultureInfo.InvariantCulture);
                    Box3.Text = ((int)Math.Round(_value * 100)).ToString(CultureInfo.InvariantCulture);
                }
                else
                {
                    Box1.Text = color.R.ToString(CultureInfo.InvariantCulture);
                    Box2.Text = color.G.ToString(CultureInfo.InvariantCulture);
                    Box3.Text = color.B.ToString(CultureInfo.InvariantCulture);
                }
            }
        }
        finally
        {
            _updating = false;
        }
    }

    // ---------- Color math ----------

    /// <summary>"#RRGGBB" or "RRGGBB" (spaces around are fine); null for anything else.</summary>
    internal static Color? TryHex(string? text)
    {
        string t = (text ?? "").Trim().TrimStart('#');
        if (t.Length != 6 || !int.TryParse(t, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int rgb))
            return null;
        return Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
    }

    internal static string ToHex(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";

    internal static Color FromHsv(double hue, double saturation, double value)
    {
        double h = (hue % 360 + 360) % 360 / 60;
        double c = value * saturation;
        double x = c * (1 - Math.Abs(h % 2 - 1));
        double m = value - c;
        var (r, g, b) = h switch
        {
            < 1 => (c, x, 0d),
            < 2 => (x, c, 0d),
            < 3 => (0d, c, x),
            < 4 => (0d, x, c),
            < 5 => (x, 0d, c),
            _ => (c, 0d, x),
        };
        return Color.FromRgb(ToByte(r + m), ToByte(g + m), ToByte(b + m));
    }

    internal static (double Hue, double Saturation, double Value) ToHsv(Color color)
    {
        double r = color.R / 255.0, g = color.G / 255.0, b = color.B / 255.0;
        double max = Math.Max(r, Math.Max(g, b));
        double delta = max - Math.Min(r, Math.Min(g, b));
        double hue = delta == 0 ? 0
            : max == r ? 60 * ((g - b) / delta % 6)
            : max == g ? 60 * ((b - r) / delta + 2)
            : 60 * ((r - g) / delta + 4);
        if (hue < 0)
            hue += 360;
        return (hue, max == 0 ? 0 : delta / max, max);
    }

    private static byte ToByte(double d) => (byte)Math.Round(Math.Clamp(d, 0, 1) * 255);
}
