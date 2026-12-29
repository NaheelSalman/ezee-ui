using System;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;

namespace EzeeUI.Wpf
{
    public class EzeeButton : Button
    {
        public EzeeButton() { SetResourceReference(StyleProperty, "EzeeUI.Button"); }
        public static readonly DependencyProperty IsPrimaryProperty = DependencyProperty.Register(nameof(IsPrimary), typeof(bool), typeof(EzeeButton), new PropertyMetadata(false));
        public bool IsPrimary { get => (bool)GetValue(IsPrimaryProperty); set => SetValue(IsPrimaryProperty, value); }
    }

    public class EzeeTextBox : TextBox
    {
        public EzeeTextBox() { SetResourceReference(StyleProperty, "EzeeUI.TextBox"); }
    }

    public class EzeeComboBox : ComboBox
    {
        public EzeeComboBox() { SetResourceReference(StyleProperty, "EzeeUI.ComboBox"); }
    }

    /// <summary>Native CheckBox semantics, styled as a switch. Space toggles the value.</summary>
    public class EzeeSwitch : CheckBox
    {
        public EzeeSwitch() { SetResourceReference(StyleProperty, "EzeeUI.Switch"); IsThreeState = false; }
    }

    /// <summary>Bounded integer editor with native text input, increment/decrement buttons and Up/Down keys.</summary>
    public sealed class EzeeNumberBox : UserControl
    {
        readonly TextBox _input;
        readonly Button _minus, _plus;
        bool _syncing;
        bool _ready;

        public EzeeNumberBox()
        {
            var row = new DockPanel();
            _minus = new EzeeButton { Content = "−", MinWidth = 36, Margin = new Thickness(5, 0, 0, 0), Padding = new Thickness(8, 4, 8, 4) };
            _plus = new EzeeButton { Content = "+", MinWidth = 36, Margin = new Thickness(5, 0, 0, 0), Padding = new Thickness(8, 4, 8, 4) };
            AutomationProperties.SetName(_minus, "Decrease number"); AutomationProperties.SetName(_plus, "Increase number");
            _minus.Click += (_, __) => Change(-1); _plus.Click += (_, __) => Change(1);
            DockPanel.SetDock(_plus, Dock.Right); row.Children.Add(_plus);
            DockPanel.SetDock(_minus, Dock.Right); row.Children.Add(_minus);
            _input = new EzeeTextBox { HorizontalContentAlignment = HorizontalAlignment.Right, MinWidth = 55 };
            _input.SetBinding(AutomationProperties.NameProperty, new Binding(nameof(InputLabel)) { Source = this });
            _input.TextChanged += (_, __) =>
            {
                if (_syncing || !TryRead(out var value)) return;
                if (value >= Minimum && value <= Maximum)
                    SetCurrentValue(ValueProperty, value);
            };
            _input.LostKeyboardFocus += (_, __) => CommitText();
            _input.PreviewKeyDown += (_, e) =>
            {
                if (e.Key == Key.Up || e.Key == Key.Down) { Change(e.Key == Key.Up ? 1 : -1); e.Handled = true; }
                else if (e.Key == Key.Enter) { CommitText(); e.Handled = true; }
                else if (e.Key == Key.Escape) { Sync(); e.Handled = true; }
            };
            row.Children.Add(_input); Content = row; _ready = true; Sync();
        }

        public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(nameof(Value), typeof(int), typeof(EzeeNumberBox), new FrameworkPropertyMetadata(0, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, Updated, CoerceValue));
        public static readonly DependencyProperty MinimumProperty = DependencyProperty.Register(nameof(Minimum), typeof(int), typeof(EzeeNumberBox), new FrameworkPropertyMetadata(int.MinValue, BoundsChanged, CoerceMinimum));
        public static readonly DependencyProperty MaximumProperty = DependencyProperty.Register(nameof(Maximum), typeof(int), typeof(EzeeNumberBox), new FrameworkPropertyMetadata(int.MaxValue, BoundsChanged, CoerceMaximum));
        public static readonly DependencyProperty StepProperty = DependencyProperty.Register(nameof(Step), typeof(int), typeof(EzeeNumberBox), new PropertyMetadata(1, Updated), value => (int)value > 0);
        public static readonly DependencyProperty InputLabelProperty = DependencyProperty.Register(nameof(InputLabel), typeof(string), typeof(EzeeNumberBox), new PropertyMetadata("Numeric input"));
        public int Value { get => (int)GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
        public int Minimum { get => (int)GetValue(MinimumProperty); set => SetValue(MinimumProperty, value); }
        public int Maximum { get => (int)GetValue(MaximumProperty); set => SetValue(MaximumProperty, value); }
        public int Step { get => (int)GetValue(StepProperty); set => SetValue(StepProperty, value); }
        public string InputLabel { get => (string)GetValue(InputLabelProperty); set => SetValue(InputLabelProperty, value); }

        static object CoerceMinimum(DependencyObject sender, object value) => Math.Min((int)value, ((EzeeNumberBox)sender).Maximum);
        static object CoerceMaximum(DependencyObject sender, object value) => Math.Max((int)value, ((EzeeNumberBox)sender).Minimum);
        static object CoerceValue(DependencyObject sender, object value)
        {
            var box = (EzeeNumberBox)sender;
            return Math.Max(box.Minimum, Math.Min(box.Maximum, (int)value));
        }
        static void BoundsChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
        {
            var box = (EzeeNumberBox)sender;
            // Re-apply the opposite bound's original requested value when this bound changes.
            if (e.Property == MinimumProperty) box.CoerceValue(MaximumProperty);
            else box.CoerceValue(MinimumProperty);
            box.CoerceValue(ValueProperty);
            box.Sync();
        }
        static void Updated(DependencyObject sender, DependencyPropertyChangedEventArgs e) => ((EzeeNumberBox)sender).Sync();
        bool TryRead(out int value) => int.TryParse(_input.Text, NumberStyles.Integer, CultureInfo.CurrentCulture, out value);
        void CommitText()
        {
            if (TryRead(out var value)) SetCurrentValue(ValueProperty, Math.Max(Minimum, Math.Min(Maximum, value)));
            Sync();
        }
        void Change(int direction)
        {
            CommitText();
            var candidate = (long)Value + (long)direction * Step;
            SetCurrentValue(ValueProperty, (int)Math.Max(Minimum, Math.Min(Maximum, candidate)));
            Sync();
        }
        void Sync()
        {
            if (!_ready) return;
            _syncing = true;
            try
            {
                // Preserve the caret during the normal typing of the same numeric value.
                if (!TryRead(out var entered) || entered != Value || !_input.IsKeyboardFocused)
                    _input.Text = Value.ToString(CultureInfo.CurrentCulture);
                _minus.IsEnabled = Value > Minimum;
                _plus.IsEnabled = Value < Maximum;
            }
            finally { _syncing = false; }
        }
    }
}
