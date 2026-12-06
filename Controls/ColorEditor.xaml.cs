using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace CloudmoreEMH.Controls;

public sealed partial class ColorEditor : UserControl
{
    private bool _updating;

    public ColorEditor()
    {
        InitializeComponent();
    }

    public event Action<Color>? ColorChanged;

    public Color SelectedColor { get; private set; } = Colors.White;

    public void SetColor(Color color, bool notify = false)
    {
        _updating = true;
        SelectedColor = color;
        RSlider.Value = color.R;
        GSlider.Value = color.G;
        BSlider.Value = color.B;
        UpdateVisuals();
        _updating = false;
        if (notify) ColorChanged?.Invoke(color);
    }

    private void Slider_ValueChanged(object sender, RangeBaseValueChangedEventArgs e)
    {
        if (_updating || PreviewBorder is null) return;
        SelectedColor = Color.FromArgb(255, (byte)Math.Round(RSlider.Value), (byte)Math.Round(GSlider.Value), (byte)Math.Round(BSlider.Value));
        UpdateVisuals();
        ColorChanged?.Invoke(SelectedColor);
    }

    private void UpdateVisuals()
    {
        var color = SelectedColor;
        PreviewBorder.Background = new SolidColorBrush(color);
        var foreground = (0.299 * color.R + 0.587 * color.G + 0.114 * color.B) / 255.0 > 0.62
            ? Color.FromArgb(255, 21, 31, 46)
            : Colors.White;
        PreviewText.Foreground = new SolidColorBrush(foreground);
        HexText.Text = $"#{color.R:X2}{color.G:X2}{color.B:X2}";
        RValue.Text = color.R.ToString();
        GValue.Text = color.G.ToString();
        BValue.Text = color.B.ToString();
    }
}
