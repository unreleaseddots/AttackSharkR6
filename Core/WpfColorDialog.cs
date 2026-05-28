using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace AttackSharkR6.Core;

public static class WpfColorDialog
{
    public static Color? Show(Color initial, Window? owner = null)
    {
        byte r = initial.R, g = initial.G, b = initial.B;
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));

        Slider MakeSlider(byte val)
        {
            var s = new Slider
            {
                Minimum = 0, Maximum = 255, Value = val,
                TickFrequency = 1, IsSnapToTickEnabled = true,
                Margin = new Thickness(0, 0, 0, 4)
            };
            return s;
        }

        var slR = MakeSlider(r);
        var slG = MakeSlider(g);
        var slB = MakeSlider(b);

        var preview = new Border
        {
            Width = 56, Height = 56, CornerRadius = new CornerRadius(8),
            Background = brush, HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 0, 0, 14)
        };

        void Refresh()
        {
            r = (byte)slR.Value; g = (byte)slG.Value; b = (byte)slB.Value;
            brush.Color = Color.FromRgb(r, g, b);
        }

        slR.ValueChanged += (_, _) => Refresh();
        slG.ValueChanged += (_, _) => Refresh();
        slB.ValueChanged += (_, _) => Refresh();

        Color? result = null;
        var win = new Window
        {
            Title = "Cor do Stage", Width = 260, Height = 250, SizeToContent = SizeToContent.Height,
            WindowStyle = WindowStyle.ToolWindow, ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, Owner = owner,
            Background = new SolidColorBrush(Color.FromRgb(0x0D, 0x0D, 0x1B))
        };

        TextBlock Lbl(string t) => new()
        {
            Text = t, Foreground = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8)),
            FontSize = 11, Margin = new Thickness(0, 6, 0, 2)
        };

        var ok     = new Button { Content = "OK",       Width = 80, IsDefault = true,
                                  Margin = new Thickness(0, 0, 8, 0) };
        var cancel = new Button { Content = "Cancelar", Width = 80, IsCancel = true };
        ok.Click     += (_, _) => { result = Color.FromRgb(r, g, b); win.Close(); };
        cancel.Click += (_, _) => win.Close();

        var btns = new StackPanel
        {
            Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 12, 0, 0)
        };
        btns.Children.Add(ok);
        btns.Children.Add(cancel);

        var sp = new StackPanel { Margin = new Thickness(16) };
        sp.Children.Add(preview);
        sp.Children.Add(Lbl("R")); sp.Children.Add(slR);
        sp.Children.Add(Lbl("G")); sp.Children.Add(slG);
        sp.Children.Add(Lbl("B")); sp.Children.Add(slB);
        sp.Children.Add(btns);

        win.Content = sp;
        win.ShowDialog();
        return result;
    }
}
