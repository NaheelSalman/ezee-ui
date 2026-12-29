using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using EzeeUI.Core;

namespace EzeeUI.Wpf
{
    internal static class GridDialogTheme
    {
        internal static void Apply(Window dialog, Window owner)
        {
            var dark = owner?.TryFindResource("EzeeUI.Canvas") is SolidColorBrush brush && brush.Color.R < 100;
            dialog.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("pack://application:,,,/EzeeUI.Wpf;component/Themes/" + (dark ? "Dark" : "Light") + ".xaml") });
            dialog.SetResourceReference(Control.BackgroundProperty, "EzeeUI.Canvas");
            dialog.SetResourceReference(Control.ForegroundProperty, "EzeeUI.Text");
            dialog.FontFamily = new FontFamily("Segoe UI"); dialog.FontSize = 14;
            if (owner != null) dialog.Owner = owner;
            dialog.WindowStartupLocation = owner == null ? WindowStartupLocation.CenterScreen : WindowStartupLocation.CenterOwner;
        }
        internal static TextBlock Text(string value, double size = 13, bool emphasis = false)
        {
            var text = new TextBlock { Text = value, FontSize = size, TextWrapping = TextWrapping.Wrap, FontWeight = emphasis ? FontWeights.SemiBold : FontWeights.Normal, Margin = new Thickness(0, 0, 0, 5) };
            text.SetResourceReference(TextBlock.ForegroundProperty, "EzeeUI.Text");
            return text;
        }
        internal static EzeeButton Button(string label, RoutedEventHandler handler, bool primary = false)
        {
            var button = new EzeeButton { Content = label, IsPrimary = primary, Margin = new Thickness(4, 0, 0, 0) };
            button.Click += handler;
            return button;
        }
    }

    /// <summary>Native filter form. Only the explicitly permitted operators for the selected scalar type are offered.</summary>
    public sealed class GridFilterDialog : Window
    {
        readonly WpfGridField[] _fields;
        readonly List<GridFilter> _active;
        readonly EzeeComboBox _field = new(), _operator = new();
        readonly StackPanel _values = new() { Margin = new Thickness(0, 8, 0, 8) };
        readonly ListBox _list = new() { MinHeight = 95, MaxHeight = 125 };
        readonly TextBlock _status = GridDialogTheme.Text("", 12);
        readonly EzeeButton _add, _remove;
        readonly EzeeButton _apply;
        readonly List<Control> _editors = new();
        public IReadOnlyList<GridFilter> Result { get; private set; }

        public GridFilterDialog(IEnumerable<WpfGridField> fields, IEnumerable<GridFilter> initial, Window owner = null)
        {
            _fields = (fields ?? throw new ArgumentNullException(nameof(fields))).Where(f => f.Kind.HasValue && f.Operators.Count > 0).ToArray();
            _active = (initial ?? Enumerable.Empty<GridFilter>()).Where(f => _fields.Any(x => x.Allows(f))).ToList();
            Result = Array.AsReadOnly(_active.ToArray());
            Title = "Column filters"; Width = 560; MinWidth = 460; SizeToContent = SizeToContent.Height; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false;
            GridDialogTheme.Apply(this, owner);
            var root = new StackPanel { Margin = new Thickness(22) };
            root.Children.Add(GridDialogTheme.Text("Filter columns", 23, true));
            root.Children.Add(GridDialogTheme.Text("All active filters are combined with AND. Add/update each filter, then Apply. Value editors follow the column data type."));
            root.Children.Add(GridDialogTheme.Text("Active filters", 13, true));
            _list.SetResourceReference(Control.BackgroundProperty, "EzeeUI.Surface");
            _list.SetResourceReference(Control.ForegroundProperty, "EzeeUI.Text");
            _list.SetResourceReference(Control.BorderBrushProperty, "EzeeUI.Border");
            AutomationProperties.SetName(_list, "Active column filters");
            root.Children.Add(_list);
            _list.SelectionChanged += (_, __) => SelectExisting();
            var removeRow = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 6, 0, 8) };
            _remove = GridDialogTheme.Button("Remove selected", (_, __) =>
            {
                if (_list.SelectedIndex >= 0 && _list.SelectedIndex < _active.Count) { _active.RemoveAt(_list.SelectedIndex); RefreshActive(); }
            });
            removeRow.Children.Add(_remove);
            removeRow.Children.Add(GridDialogTheme.Button("Clear all", (_, __) => { _active.Clear(); RefreshActive(); }));
            root.Children.Add(removeRow);
            root.Children.Add(GridDialogTheme.Text("Column", 13, true));
            _field.ItemsSource = _fields; _field.DisplayMemberPath = nameof(WpfGridField.Label);
            AutomationProperties.SetName(_field, "Column to filter");
            _field.SelectionChanged += (_, __) => SetOperators();
            root.Children.Add(_field);
            root.Children.Add(GridDialogTheme.Text("Operator", 13, true));
            _operator.DisplayMemberPath = "Label"; _operator.SelectedValuePath = "Value";
            AutomationProperties.SetName(_operator, "Filter operator");
            _operator.SelectionChanged += (_, __) => SetEditors();
            root.Children.Add(_operator);
            root.Children.Add(_values);
            _add = GridDialogTheme.Button("Add / update filter", (_, __) => AddCurrent());
            _add.HorizontalAlignment = HorizontalAlignment.Right;
            root.Children.Add(_add);
            root.Children.Add(_status);
            var actions = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
            var cancel = GridDialogTheme.Button("Cancel", (_, __) => DialogResult = false); cancel.IsCancel = true;
            actions.Children.Add(cancel);
            _apply = GridDialogTheme.Button("Apply filters", (_, __) => { Result = new GridQuery(filters: _active).Filters; DialogResult = true; }, true);
            actions.Children.Add(_apply); root.Children.Add(actions);
            Content = root;
            RefreshActive(); _field.SelectedIndex = _fields.Length == 0 ? -1 : 0; _add.IsEnabled = _fields.Length > 0;
        }

        sealed class OperatorChoice
        {
            public OperatorChoice(GridFilterOperator value) { Value = value; Label = LabelOf(value); }
            public GridFilterOperator Value { get; }
            public string Label { get; }
        }
        static string LabelOf(GridFilterOperator op)
        {
            switch (op)
            {
                case GridFilterOperator.GreaterOrEqual: return "Greater than or equal";
                case GridFilterOperator.LessOrEqual: return "Less than or equal";
                case GridFilterOperator.IsNull: return "Is empty / null";
                case GridFilterOperator.IsNotNull: return "Is not null";
                default: return GridColumnDefaults.Humanize(op.ToString());
            }
        }
        void SetOperators()
        {
            var field = _field.SelectedItem as WpfGridField;
            _operator.ItemsSource = field?.Operators.Select(x => new OperatorChoice(x)).ToArray();
            _operator.SelectedIndex = field == null ? -1 : 0;
            SetEditors();
        }
        void SetEditors()
        {
            _editors.Clear(); _values.Children.Clear();
            var field = _field.SelectedItem as WpfGridField;
            if (field == null || !(_operator.SelectedValue is GridFilterOperator op) || op == GridFilterOperator.IsNull || op == GridFilterOperator.IsNotNull) return;
            var count = op == GridFilterOperator.Between ? 2 : 1;
            for (var i = 0; i < count; i++)
            {
                var name = count == 1 ? "Value" : i == 0 ? "From" : "Through";
                _values.Children.Add(GridDialogTheme.Text(name, 13, true));
                Control editor;
                if (field.Kind == GridValueKind.Date)
                    editor = new DatePicker { Margin = new Thickness(0, 0, 0, 7), Foreground = Brushes.Black, Background = Brushes.White };
                else if (field.Kind == GridValueKind.Boolean)
                    editor = new EzeeComboBox { ItemsSource = new[] { "true", "false" }, SelectedIndex = 0, Margin = new Thickness(0, 0, 0, 7) };
                else
                    editor = new EzeeTextBox { MaxLength = 512, Margin = new Thickness(0, 0, 0, 7) };
                AutomationProperties.SetName(editor, field.Label + " " + name);
                _editors.Add(editor); _values.Children.Add(editor);
            }
            if (field.Kind == GridValueKind.Number) _values.Children.Add(GridDialogTheme.Text("Enter a decimal number; grouping separators are not required.", 11));
        }
        string ReadValue(Control editor, GridValueKind kind)
        {
            if (kind == GridValueKind.Date)
            {
                var date = (editor as DatePicker)?.SelectedDate;
                if (!date.HasValue) throw new ArgumentException("Select a valid date.");
                return date.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            }
            if (kind == GridValueKind.Boolean) return (editor as ComboBox)?.SelectedItem as string;
            var text = ((TextBox)editor).Text;
            if (kind == GridValueKind.Number)
            {
                const NumberStyles styles = NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint;
                if (!decimal.TryParse(text, styles, CultureInfo.CurrentCulture, out var number) && !decimal.TryParse(text, styles, CultureInfo.InvariantCulture, out number))
                    throw new ArgumentException("Enter a valid decimal number.");
                return number.ToString(CultureInfo.InvariantCulture);
            }
            return text;
        }
        void AddCurrent()
        {
            try
            {
                if (!(_field.SelectedItem is WpfGridField field) || !field.Kind.HasValue || !(_operator.SelectedValue is GridFilterOperator op)) return;
                var filter = new GridFilter(field.Key, field.Kind.Value, op,
                    _editors.Count > 0 ? ReadValue(_editors[0], field.Kind.Value) : null,
                    _editors.Count > 1 ? ReadValue(_editors[1], field.Kind.Value) : null);
                if (!field.Allows(filter)) throw new ArgumentException("Operator not authorized.");
                var next = _active.Where(f => f.ColumnKey != filter.ColumnKey).Concat(new[] { filter }).ToArray();
                new GridQuery(filters: next);
                _active.Clear(); _active.AddRange(next);
                RefreshActive();
                _status.Text = "Filter staged. Apply to refresh the grid.";
            }
            catch (ArgumentException ex) { _status.Text = ex.Message; }
        }
        void SelectExisting()
        {
            if (_list.SelectedIndex < 0 || _list.SelectedIndex >= _active.Count) return;
            var filter = _active[_list.SelectedIndex];
            _field.SelectedItem = _fields.First(x => x.Key == filter.ColumnKey);
            _operator.SelectedValue = filter.Operation;
            string[] values = { filter.Value, filter.SecondValue };
            for (var i = 0; i < _editors.Count; i++)
            {
                if (_editors[i] is DatePicker date)
                { if (DateTime.TryParseExact(values[i], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var value)) date.SelectedDate = value; }
                else if (_editors[i] is ComboBox combo) combo.SelectedItem = values[i];
                else if (_editors[i] is TextBox input) input.Text = values[i] ?? "";
            }
        }
        void RefreshActive()
        {
            _list.ItemsSource = _active.Select(f =>
                _fields.First(x => x.Key == f.ColumnKey).Label + " • " + LabelOf(f.Operation) +
                (f.Value == null ? "" : " • " + f.Value) + (f.SecondValue == null ? "" : " — " + f.SecondValue)).ToArray();
            _remove.IsEnabled = _active.Count > 0;
        }
    }
}
