using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using EzeeUI.Core;

namespace EzeeUI.Wpf
{
    /// <summary>Native DataGrid with useful auto-column and virtualization defaults. Use explicit columns for advanced rendering.</summary>
    public class EzeeDataGrid : DataGrid
    {
        public EzeeDataGrid()
        {
            AutoGenerateColumns = true;
            IsReadOnly = true;
            CanUserAddRows = false;
            CanUserDeleteRows = false;
            EnableRowVirtualization = true;
            EnableColumnVirtualization = true;
            VirtualizingPanel.SetIsVirtualizing(this, true);
            VirtualizingPanel.SetVirtualizationMode(this, VirtualizationMode.Recycling);
            ScrollViewer.SetCanContentScroll(this, true);
            SetResourceReference(StyleProperty, "EzeeUI.DataGrid");
            AutoGeneratingColumn += ConfigureColumn;
        }
        public static readonly DependencyProperty HiddenColumnsProperty =
            DependencyProperty.Register(nameof(HiddenColumns), typeof(IEnumerable<string>), typeof(EzeeDataGrid),
                new PropertyMetadata(null, OnHiddenColumnsChanged));
        /// <summary>Names to omit when native columns are generated. Assign a new collection to refresh hidden names. Does not affect explicit custom columns.</summary>
        public IEnumerable<string> HiddenColumns
        {
            get => (IEnumerable<string>)GetValue(HiddenColumnsProperty);
            set => SetValue(HiddenColumnsProperty, value);
        }
        public static readonly DependencyProperty HumanizeHeadersProperty =
            DependencyProperty.Register(nameof(HumanizeHeaders), typeof(bool), typeof(EzeeDataGrid),
                new PropertyMetadata(true, OnHiddenColumnsChanged));
        public bool HumanizeHeaders { get => (bool)GetValue(HumanizeHeadersProperty); set => SetValue(HumanizeHeadersProperty, value); }
        private static void OnHiddenColumnsChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
        {
            var grid = (EzeeDataGrid)sender;
            if (!grid.AutoGenerateColumns || grid.ItemsSource == null) return;
            // Native DataGrid removes/regenerates only the auto-generated columns. Explicit columns are retained.
            grid.SetCurrentValue(AutoGenerateColumnsProperty, false);
            grid.SetCurrentValue(AutoGenerateColumnsProperty, true);
        }
        private void ConfigureColumn(object sender, DataGridAutoGeneratingColumnEventArgs e)
        {
            if (!GridColumnDefaults.ShouldInfer(e.PropertyName, e.PropertyType)
                || (HiddenColumns != null && HiddenColumns.Contains(e.PropertyName, StringComparer.OrdinalIgnoreCase)))
            {
                e.Cancel = true;
                return;
            }
            if (HumanizeHeaders && (e.Column.Header == null || string.Equals(e.Column.Header.ToString(), e.PropertyName, StringComparison.Ordinal)))
                e.Column.Header = GridColumnDefaults.Humanize(e.PropertyName);
        }
    }
}
