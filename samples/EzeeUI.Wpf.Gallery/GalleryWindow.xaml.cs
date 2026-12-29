using System;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using EzeeUI.Core;

namespace EzeeUI.Wpf.Gallery
{
    public partial class GalleryWindow : Window
    {
        static readonly string[] Customers = ["Aster Studio","Cedar & Co.","Maple Works","Orbit House","Northwind Labs","Oakline Group","Juniper Design","Bluebird Systems","Elm Supply","Rowan Market"];
        static readonly string[] Statuses = ["Paid","Pending","Shipped","Paid","Processing"];
        public string[] Regions { get; } = ["Dublin","Berlin","Lisbon","Oslo","Amsterdam"];
        public string[] HiddenColumns { get; } = ["InternalNote"];
        public ObservableCollection<OrderRow> Orders { get; }
        bool _themeReady;

        public GalleryWindow()
        {
            Orders = new ObservableCollection<OrderRow>(Enumerable.Range(1, 97).Select(i =>
                new OrderRow($"EZ-{1040+i}", Customers[(i-1)%Customers.Length], Regions[(i-1)%Regions.Length],
                    Statuses[(i-1)%Statuses.Length], 120m + ((i*127)%4300), new DateTime(2026,12,28).AddDays(-(i%18)), "SYNTHETIC-HIDDEN-MARKER")));
            InitializeComponent();
            DataContext = this;
            _themeReady = true;
            OrdersGrid.NativeGrid.ColumnWidth = new System.Windows.Controls.DataGridLength(1, System.Windows.Controls.DataGridLengthUnitType.Star);
            OrdersGrid.NativeGrid.MinColumnWidth = 54;
            OrdersGrid.NativeGrid.AutoGeneratingColumn += (_, e) =>
            {
                if (e.Column is System.Windows.Controls.DataGridTextColumn col && col.Binding is System.Windows.Data.Binding binding)
                {
                    if (e.PropertyName == nameof(OrderRow.CreatedDate)) binding.StringFormat = "dd MMM yyyy";
                    if (e.PropertyName == nameof(OrderRow.Total)) binding.StringFormat = "N0";
                    col.Width = new System.Windows.Controls.DataGridLength(e.PropertyName switch { nameof(OrderRow.Customer) => 1.45, nameof(OrderRow.CreatedDate) => 1.18, nameof(OrderRow.Total) => .68, _ => 1.0 }, System.Windows.Controls.DataGridLengthUnitType.Star);
                    col.MinWidth = e.PropertyName == nameof(OrderRow.Total) ? 54 : 68;
                    col.ElementStyle = new Style(typeof(System.Windows.Controls.TextBlock)) { Setters = { new Setter(System.Windows.Controls.TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis) } };
                }
            };
            OrdersGrid.Refresh();
        }

        void ThemeChanged(object sender, RoutedEventArgs e)
        {
            if (_themeReady) ApplyTheme(ThemeSwitch.IsChecked == true);
        }
        void ApplyTheme(bool dark)
        {
            var theme = dark ? "Dark" : "Light";
            Resources.MergedDictionaries[0] = new ResourceDictionary { Source = new Uri($"pack://application:,,,/EzeeUI.Wpf;component/Themes/{theme}.xaml", UriKind.Absolute) };
        }
        internal void SetDark(bool dark)
        {
            ThemeSwitch.IsChecked = dark;
            ApplyTheme(dark);
        }

        void SaveForm(object sender, RoutedEventArgs e)
        {
            FormMessage.Text = $"Preview saved in memory: {NameInput.Text}, {RegionInput.SelectedValue}, {IntervalInput.Value} min.";
        }
        void ResetForm(object sender, RoutedEventArgs e)
        {
            NameInput.Text = "Alex Morgan"; RegionInput.SelectedIndex = 0; IntervalInput.Value = 15; NotificationsInput.IsChecked = true;
            FormMessage.Text = "Preview only. No settings are written.";
        }

        static void Check(bool condition, string description)
        {
            if (!condition) throw new InvalidOperationException("Smoke assertion failed: " + description);
        }

        internal void RunSmoke()
        {
            UpdateLayout();
            Check(OrdersGrid.TotalCount == 97, "initial row count");
            Check(OrdersGrid.VisibleItems.Cast<OrderRow>().Count() == 8, "initial page size");
            Check(OrdersGrid.NativeGrid.Columns.Count == 6, "six automatically generated columns");
            Check(OrdersGrid.NativeGrid.Columns.All(c => c.SortMemberPath != nameof(OrderRow.InternalNote)), "hidden column absent");
            Check(OrdersGrid.NativeGrid.Columns.Any(c => string.Equals(c.Header?.ToString(), "Order Number", StringComparison.Ordinal)), "humanized header");
            OrdersGrid.GoToPage(99);
            Check(OrdersGrid.PageIndex == 12 && OrdersGrid.VisibleItems.Cast<OrderRow>().Count() == 1, "last-page clamp");
            OrdersGrid.SearchText = "Dublin";
            Check(OrdersGrid.PageIndex == 0 && OrdersGrid.TotalCount == Orders.Count(o => o.Region == "Dublin"), "filter before paging and reset page");
            OrdersGrid.SearchFields = new[] { nameof(OrderRow.Customer) };
            OrdersGrid.SearchText = "Dublin";
            Check(OrdersGrid.TotalCount == 0, "explicit search field allowlist");
            OrdersGrid.SearchFields = null;
            OrdersGrid.SearchText = "12/28/2026";
            Check(OrdersGrid.TotalCount == 0, "global search excludes dates and numerics");
            OrdersGrid.SearchText = "SYNTHETIC-HIDDEN-MARKER";
            Check(OrdersGrid.TotalCount == 0 && !OrdersGrid.VisibleItems.Cast<OrderRow>().Any(), "hidden fields not searchable");
            OrdersGrid.SearchText = "";
            OrdersGrid.SortBy(nameof(OrderRow.Total), SortDirection.Descending);
            var first = OrdersGrid.VisibleItems.Cast<OrderRow>().ToArray();
            Check(first[0].Total == Orders.Max(o => o.Total), "sort globally before paging");
            Check(first.SequenceEqual(first.OrderByDescending(o=>o.Total)), "descending order");
            OrdersGrid.GoToPage(2);
            OrdersGrid.PageSize = 25;
            Check(OrdersGrid.PageIndex == 0 && OrdersGrid.VisibleItems.Cast<OrderRow>().Count() == 25, "page size resets page");
            try { OrdersGrid.SortBy(nameof(OrderRow.InternalNote), SortDirection.Ascending); throw new InvalidOperationException("Hidden sort was accepted."); }
            catch (ArgumentException) { }
            var appended = new OrderRow("EZ-TEST","Test","Dublin","Paid",99,DateTime.Today,"hidden");
            Orders.Add(appended); Check(OrdersGrid.TotalCount == 98, "collection add notification");
            Orders.Remove(appended); Check(OrdersGrid.TotalCount == 97, "collection remove notification");
            RegionInput.ApplyTemplate();
            var popup = (System.Windows.Controls.Primitives.Popup)RegionInput.Template.FindName("PART_Popup", RegionInput);
            RegionInput.IsDropDownOpen = true; RegionInput.UpdateLayout();
            Check(popup.IsOpen, "native themed combo popup opens");
            RegionInput.SelectedIndex = 1; Check((string)RegionInput.SelectedItem == "Berlin", "native dropdown selection");
            RegionInput.IsDropDownOpen = false; Check(!popup.IsOpen, "native themed combo popup closes");
            RegionInput.SelectedIndex = 0;
            IntervalInput.Value = 999; Check(IntervalInput.Value == 250, "number maximum");
            IntervalInput.Value = -1; Check(IntervalInput.Value == 1, "number minimum");
            SetDark(true);
            Check(((SolidColorBrush)FindResource("EzeeUI.Canvas")).Color == (Color)ColorConverter.ConvertFromString("#101923"), "dark tokens");
            SetDark(false);
            Check(((SolidColorBrush)FindResource("EzeeUI.Canvas")).Color == (Color)ColorConverter.ConvertFromString("#F4F7FB"), "light tokens");
            OrdersGrid.SortBy(nameof(OrderRow.OrderNumber), SortDirection.Ascending);
            OrdersGrid.PageSize = 8;
            OrdersGrid.GoToPage(0);
            IntervalInput.Value = 15;
            UpdateLayout();
        }

        internal void SaveCapture(string path)
        {
            CaptureRoot.Measure(new Size(1288, 780));
            CaptureRoot.Arrange(new Rect(0, 0, 1288, 780));
            CaptureRoot.UpdateLayout();
            var width = (int)Math.Ceiling(CaptureRoot.ActualWidth);
            var height = (int)Math.Ceiling(CaptureRoot.ActualHeight);
            Check(width > 800 && height > 500, "window laid out");
            var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(CaptureRoot);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using var file = File.Create(path);
            encoder.Save(file);
        }
    }

    public sealed record OrderRow(string OrderNumber, string Customer, string Region, string Status, decimal Total, DateTime CreatedDate, string InternalNote);
}
