namespace GymTracker.App.Controls;

/// <summary>Selector de opciones en fila (periodo, métrica). La opción elegida va rellena del color de acento.</summary>
public sealed class SegmentedControl : ContentView
{
    public static readonly BindableProperty ItemsProperty = BindableProperty.Create(
        nameof(Items), typeof(IList<string>), typeof(SegmentedControl), null, propertyChanged: (b, _, _) => ((SegmentedControl)b).Build());

    public static readonly BindableProperty SelectedIndexProperty = BindableProperty.Create(
        nameof(SelectedIndex), typeof(int), typeof(SegmentedControl), 0, BindingMode.TwoWay,
        propertyChanged: (b, _, _) => ((SegmentedControl)b).Paint());

    public IList<string>? Items { get => (IList<string>?)GetValue(ItemsProperty); set => SetValue(ItemsProperty, value); }
    public int SelectedIndex { get => (int)GetValue(SelectedIndexProperty); set => SetValue(SelectedIndexProperty, value); }

    private readonly Grid _grid = new() { ColumnSpacing = 6 };

    public SegmentedControl() => Content = _grid;

    private void Build()
    {
        _grid.Children.Clear();
        _grid.ColumnDefinitions.Clear();
        var items = Items ?? [];
        for (var i = 0; i < items.Count; i++)
        {
            var index = i;
            _grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            var button = new Button
            {
                Text = items[i],
                FontSize = 13,
                Padding = new Thickness(4, 0),
                MinimumHeightRequest = 40,
                CornerRadius = 20,
                BorderWidth = 1,
            };
            button.Clicked += (_, _) => SelectedIndex = index;
            SemanticProperties.SetDescription(button, items[i]);
            _grid.Add(button, i);
        }
        Paint();
    }

    private void Paint()
    {
        var primaryLight = Color.FromArgb("#C2185B");
        var primaryDark = Color.FromArgb("#F48FB1");
        for (var i = 0; i < _grid.Children.Count; i++)
        {
            if (_grid.Children[i] is not Button button) continue;
            var on = i == SelectedIndex;
            button.SetAppThemeColor(Button.BorderColorProperty, primaryLight, primaryDark);
            if (on)
            {
                button.SetAppThemeColor(Button.BackgroundColorProperty, primaryLight, primaryDark);
                button.SetAppThemeColor(Button.TextColorProperty, Colors.White, Color.FromArgb("#242424"));
            }
            else
            {
                button.SetAppThemeColor(Button.BackgroundColorProperty, Colors.Transparent, Colors.Transparent);
                button.SetAppThemeColor(Button.TextColorProperty, primaryLight, primaryDark);
            }
            // El color no es el único indicador: la opción elegida lleva una marca (sección 9, accesibilidad).
            var label = Items is { } items && i < items.Count ? items[i] : button.Text;
            button.Text = on ? "✓ " + label : label;
        }
    }
}
